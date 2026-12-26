using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

// 序列化默认值 0 使用粉白色，Inspector 顺序和着色器调色编号独立。
public enum DodgePalette { Blossom = 0, Violet = 1, Monochrome = 2, Ice = 3 }

// 时缓表现只对主相机生效。只在时缓中提交绘制，不修改场景 Volume 或相机镜头参数。
public sealed class PerfectDodgeEffect : MonoBehaviour
{
    private Material material; // 当前玩家独享，销毁时释放
    private DodgePass pass;
    private Vector3 origin; // 闪避起点，波纹从这里扩散
    private float duration;

    private void Awake()
    {
        Shader shader = Resources.Load<Shader>("GameData/PerfectDodge");
        if (!shader || !shader.isSupported) return;
        material = CoreUtils.CreateEngineMaterial(shader);
        pass = new DodgePass(material, 1 << gameObject.layer);
    }

    public void Play(DodgePalette palette, Vector3 position)
    {
        if (!material) return;
        origin = position;
        duration = TimeMgr.Instance.SlowRemaining;
        material.SetFloat("_Palette", palette switch
        {
            DodgePalette.Monochrome => 0f,
            DodgePalette.Violet => 1f,
            DodgePalette.Ice => 3f,
            _ => 2f
        });
        RenderPipelineManager.beginCameraRendering -= Render;
        RenderPipelineManager.beginCameraRendering += Render;
    }

    private void Render(ScriptableRenderContext context, Camera camera)
    {
        TimeMgr time = TimeMgr.Instance;
        if (!time.IsSlowing)
        {
            RenderPipelineManager.beginCameraRendering -= Render;
            return;
        }
        if (camera != Camera.main || !camera.TryGetComponent(out UniversalAdditionalCameraData data)) return;
        float elapsed = duration - time.SlowRemaining;
        // 此通道始终绘制到中间纹理。采用 GPU 投影以匹配其 Y 方向，避免波纹上下镜像。
        Matrix4x4 projection = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true);
        Vector4 clip = projection * camera.worldToCameraMatrix * new Vector4(origin.x, origin.y, origin.z, 1f);
        Vector2 point = clip.w > 0f
            ? new Vector2(clip.x, clip.y) * (0.5f / clip.w) + Vector2.one * 0.5f
            : Vector2.one * 0.5f;
        material.SetVector("_Dodge", new Vector4(point.x, point.y, elapsed, time.SlowRemaining));
        data.scriptableRenderer.EnqueuePass(pass);
    }

    private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Render;
    private void OnDestroy() => CoreUtils.Destroy(material);

    private sealed class DodgePass : ScriptableRenderPass
    {
        private static readonly int MaskId = Shader.PropertyToID("_DodgePlayerMask");
        private static readonly ShaderTagId[] Tags =
        {
            new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("UniversalGBuffer")
        };
        private readonly Material effect;
        private readonly int playerLayer;

        public DodgePass(Material material, int layer)
        {
            effect = material;
            playerLayer = layer;
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        private class MaskData { public RendererListHandle players; }
        private class ColorData { public TextureHandle source; public Material material; }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            TextureHandle source = resources.activeColorTexture;
            TextureDesc color = graph.GetTextureDesc(source);
            color.name = "Perfect dodge color";
            color.clearBuffer = false;
            TextureHandle output = graph.CreateTexture(color);

            // 复用相机深度，遮挡玩家的墙面不会被保留为彩色。
            TextureDesc maskDesc = color;
            maskDesc.name = "Visible player";
            maskDesc.colorFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm;
            maskDesc.clearBuffer = true;
            maskDesc.clearColor = Color.black;
            TextureHandle mask = graph.CreateTexture(maskDesc);
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Dodge player mask", out MaskData data))
            {
                RendererListDesc list = new RendererListDesc(Tags, frame.Get<UniversalRenderingData>().cullResults,
                    frame.Get<UniversalCameraData>().camera)
                {
                    renderQueueRange = RenderQueueRange.all, layerMask = playerLayer,
                    overrideMaterial = effect, overrideMaterialPassIndex = 0
                };
                data.players = graph.CreateRendererList(list);
                builder.UseRendererList(data.players);
                builder.SetRenderAttachment(mask, 0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetGlobalTextureAfterPass(mask, MaskId);
                builder.SetRenderFunc(static (MaskData pass, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(pass.players));
            }
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Dodge color and edges", out ColorData data))
            {
                data.source = source;
                data.material = effect;
                builder.UseTexture(source);
                builder.UseGlobalTexture(MaskId);
                builder.SetRenderAttachment(output, 0);
                builder.SetRenderFunc(static (ColorData pass, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, pass.source, new Vector4(1, 1, 0, 0), pass.material, 1));
            }
            resources.cameraColor = output;
        }
    }
}
