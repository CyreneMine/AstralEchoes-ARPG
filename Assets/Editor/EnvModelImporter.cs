#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 由 Claude Code 编写（2026-11-30）：导入 Codex 用 Blender 脚本做的场景物件（源文件在 G:\毕设\素材\建模\），
// 每个模型一个文件夹 Assets/ArtRes/Environment/<名字>/，里面放 FBX、两张烘焙贴图、材质和预制件。
// 做的事：设置模型导入（缩放 1、烘焙坐标轴转换，保证导入后不旋转）；法线贴图标成 Normal Map；
// 建 URP Lit 材质（颜色贴图 + 法线贴图），发光部件（水晶、灯窗、光带、碎片）用 _Shared 下的共享发光材质；
// 把 FBX 里的材质名重映射到这些材质；做成模型的预制件变体并加上碰撞体；渲染一张预览并核对尺寸。
// 碰撞体按 DemoSceneBuilder 里的白模来定，形状换成和模型贴合的盒子、圆柱或凸包，保证换模型后寻路和走位不变。
// FBX 和贴图由 Claude Code 先复制进对应文件夹，再写 Temp/EnvImport.request（每行一个模型名）触发；也可以用菜单。
public static class EnvModelImporter
{
    private const string RequestPath = "Temp/EnvImport.request";
    private const string ReportDir = "Logs/EnvImport"; // Temp 会在编辑器退出时清空
    private const string Root = "Assets/ArtRes/Environment";
    private const string SharedDir = Root + "/_Shared";
    private const string ColliderPrefix = "Collider_";

    // 发光部件用的材质名（FBX 里的名字）→ 共享材质
    private static readonly Dictionary<string, (string asset, Color color, float intensity)> GlowMaterials =
        new Dictionary<string, (string, Color, float)>
        {
            { "M_GlowCyan", ("M_Env_GlowCyan", new Color(0.45f, 0.85f, 1.00f), 3.0f) },
            { "M_GlowPurple", ("M_Env_GlowPurple", new Color(0.72f, 0.52f, 1.00f), 2.5f) },
            { "M_Lantern", ("M_Env_Lantern", new Color(1.00f, 0.74f, 0.40f), 2.5f) },
        };

    // 其余材质名都指向这个模型自己的烘焙材质
    private static readonly string[] BakedMaterialNames = { "M_Stone", "M_StoneDark", "M_DarkMetal", "M_Bronze", "M_Wood" };

    private enum Shape
    {
        Box,      // 根物体上的 BoxCollider
        Cylinder, // 子物体 Collider_xx，凸 MeshCollider 用内置圆柱网格
        Hull,     // 每个非发光网格加凸 MeshCollider（岩石这种不规则形状）
    }

    private readonly struct Col
    {
        public readonly Shape Shape;
        public readonly string Name;
        public readonly Vector3 Center;
        public readonly Vector3 Size;

        public Col(Shape shape, string name, Vector3 center, Vector3 size)
        {
            Shape = shape;
            Name = name;
            Center = center;
            Size = size;
        }
    }

    private static Col Box(Vector3 center, Vector3 size) => new Col(Shape.Box, null, center, size);

    // 圆柱：底面中心 (x, bottom, z)、上沿高度 top、直径 diameter
    private static Col Cylinder(string name, float x, float z, float bottom, float top, float diameter) =>
        new Col(Shape.Cylinder, name, new Vector3(x, (bottom + top) * 0.5f, z), new Vector3(diameter, top - bottom, diameter));

    private static readonly Col Hull = new Col(Shape.Hull, null, Vector3.zero, Vector3.zero);

    // 预期尺寸（宽 X × 高 Y × 深 Z，米，来自建模报告第二轮）和碰撞体。模型原点都在底面，正面朝 -Z。
    private static readonly Dictionary<string, (Vector3 size, Col[] colliders)> Specs =
        new Dictionary<string, (Vector3, Col[])>
        {
            // 白模 Pillar：柱身 0.8 × 2.6 × 0.8、顶盖 1 × 0.2 × 1；顶上的水晶不挡人
            {
                "SM_StoneLampPillar", (new Vector3(1.000f, 3.475f, 1.000f), new[]
                {
                    Box(new Vector3(0, 1.3f, 0), new Vector3(0.8f, 2.6f, 0.8f)),
                    Box(new Vector3(0, 2.7f, 0), new Vector3(1.0f, 0.2f, 1.0f)),
                })
            },
            // 白模 Lamp 只有灯杆有碰撞；模型的灯座是 Ø0.7 的圆盘，一起挡住，免得角色踩进灯座里
            {
                "SM_IronLamppost", (new Vector3(0.700f, 3.840f, 0.700f), new[]
                {
                    Cylinder("Base", 0, 0, 0f, 0.25f, 0.7f),
                    Cylinder("Pole", 0, 0, 0.25f, 3.15f, 0.25f),
                })
            },
            // 一段 = 起点立柱 + 两根 2.5 米横杆，沿 +X 拼接；最后一段的末端再放一根端柱
            {
                "SM_Fence_Segment", (new Vector3(2.620f, 1.100f, 0.240f), new[]
                {
                    Box(new Vector3(0, 0.55f, 0), new Vector3(0.24f, 1.1f, 0.24f)),
                    Box(new Vector3(1.25f, 0.5f, 0), new Vector3(2.5f, 0.18f, 0.1f)),
                    Box(new Vector3(1.25f, 0.9f, 0), new Vector3(2.5f, 0.18f, 0.1f)),
                })
            },
            {
                "SM_Fence_Post", (new Vector3(0.240f, 1.100f, 0.240f), new[]
                {
                    Box(new Vector3(0, 0.55f, 0), new Vector3(0.24f, 1.1f, 0.24f)),
                })
            },
            // 白模 BrokenPillar：柱基 1.8 × 0.4 × 1.8、柱身 1.3 见方；碎块在建模脚本里位于 (0.9, 0.3, -1.1)
            {
                "SM_BrokenPillar", (new Vector3(2.350f, 3.000f, 2.450f), new[]
                {
                    Box(new Vector3(0, 0.2f, 0), new Vector3(1.8f, 0.4f, 1.8f)),
                    Box(new Vector3(0, 1.5f, 0), new Vector3(1.3f, 3.0f, 1.3f)),
                    Box(new Vector3(0.9f, 0.3f, -1.1f), new Vector3(1.1f, 0.6f, 0.9f)),
                })
            },
            { "SM_Rock_A", (new Vector3(2.400f, 1.600f, 2.000f), new[] { Hull }) },
            { "SM_Rock_B", (new Vector3(3.000f, 2.600f, 3.000f), new[] { Hull }) },
            { "SM_Rock_C", (new Vector3(1.400f, 0.900f, 1.200f), new[] { Hull }) },
            // 白模是 0.4 × 1.2 × 2.2 的木箱（沿 Z 摆）；模型沿 X 摆，放进场景时转 90°
            {
                "SM_WeaponRack", (new Vector3(2.400f, 1.300f, 0.500f), new[]
                {
                    Box(new Vector3(0, 0.65f, 0), new Vector3(2.4f, 1.3f, 0.5f)),
                })
            },
            // 白模场地入口：门柱 1.2 × 5.5 × 1.2（中心 x = ±3.6）、门楣 8.4 × 0.8 × 1.4；模型多了 1.47 见方的柱础
            {
                "SM_ArenaGateway", (new Vector3(8.670f, 7.525f, 1.470f), new[]
                {
                    Box(new Vector3(-3.6f, 0.2f, 0), new Vector3(1.47f, 0.4f, 1.47f)),
                    Box(new Vector3(3.6f, 0.2f, 0), new Vector3(1.47f, 0.4f, 1.47f)),
                    Box(new Vector3(-3.6f, 2.75f, 0), new Vector3(1.2f, 5.5f, 1.2f)),
                    Box(new Vector3(3.6f, 2.75f, 0), new Vector3(1.2f, 5.5f, 1.2f)),
                    Box(new Vector3(0, 5.9f, 0), new Vector3(8.4f, 0.8f, 1.4f)),
                })
            },
            // 第二轮把石基加高到 1.0，金属台面 6.72 × 0.35 × 3.27 压在石基上；星核悬空不挡人
            {
                "SM_StarCoreAltar", (new Vector3(7.000f, 4.550f, 3.500f), new[]
                {
                    Box(new Vector3(0, 0.5f, 0), new Vector3(7.0f, 1.0f, 3.5f)),
                    Box(new Vector3(0, 1.175f, 0), new Vector3(6.72f, 0.35f, 3.27f)),
                })
            },
            // 白模刷怪装置：石底 Ø9、二层台 Ø6、中柱 Ø1.6 到 4.2（模型加了 0.25 的柱顶环）、四根短柱在半径 2.1 的 45° 方向
            {
                "SM_EchoSummoner", (new Vector3(9.000f, 7.650f, 9.000f), new[]
                {
                    Cylinder("Base", 0, 0, 0f, 0.5f, 9f),
                    Cylinder("Tier", 0, 0, 0.5f, 1.0f, 6f),
                    Cylinder("Column", 0, 0, 1.0f, 4.45f, 1.6f),
                    Box(new Vector3(1.485f, 1.7f, 1.485f), new Vector3(0.7f, 1.4f, 0.7f)),
                    Box(new Vector3(1.485f, 1.7f, -1.485f), new Vector3(0.7f, 1.4f, 0.7f)),
                    Box(new Vector3(-1.485f, 1.7f, 1.485f), new Vector3(0.7f, 1.4f, 0.7f)),
                    Box(new Vector3(-1.485f, 1.7f, -1.485f), new Vector3(0.7f, 1.4f, 0.7f)),
                })
            },
            // 第三轮（Antigravity）：围墙模块。碰撞体都按 3 米高、1 米厚的墙身，破损墙段也按完整墙身挡住，边界不留缺口
            {
                "SM_Wall_Segment", (new Vector3(3.000f, 3.180f, 1.100f), new[]
                {
                    Box(new Vector3(0, 1.5f, 0), new Vector3(3.0f, 3.0f, 1.0f)),
                })
            },
            {
                "SM_Wall_Pillar", (new Vector3(1.200f, 3.600f, 1.200f), new[]
                {
                    Box(new Vector3(0, 1.8f, 0), new Vector3(1.2f, 3.6f, 1.2f)),
                })
            },
            {
                "SM_Wall_Segment_Broken", (new Vector3(3.000f, 3.180f, 1.630f), new[]
                {
                    Box(new Vector3(0, 1.5f, 0), new Vector3(3.0f, 3.0f, 1.0f)),
                })
            },
        };

    // 新建材质时的颜色倍率。默认 0.82 压暗偏浅的烘焙石材；围墙贴图比石灯柱还亮约 6%，再多压一点
    private static readonly Color DefaultTint = new Color(0.82f, 0.82f, 0.84f, 1f);
    private static readonly Dictionary<string, Color> Tints = new Dictionary<string, Color>
    {
        { "SM_Wall_Segment", new Color(0.77f, 0.77f, 0.79f, 1f) },
        { "SM_Wall_Pillar", new Color(0.77f, 0.77f, 0.79f, 1f) },
        { "SM_Wall_Segment_Broken", new Color(0.77f, 0.77f, 0.79f, 1f) },
    };

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.delayCall += RunPending;
        // 编辑器开着、没有脚本改动时也能接到请求
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (File.Exists(RequestPath)) RunPending();
        };
    }

    private static void RunPending()
    {
        if (!File.Exists(RequestPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += RunPending;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        string[] names = File.ReadAllLines(RequestPath).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        File.Delete(RequestPath);
        try
        {
            AssetDatabase.Refresh(); // 编辑器在后台时不会自动导入新复制的文件
            Import(names);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(ReportDir + "/error.txt", error.ToString(), new UTF8Encoding(false));
            Debug.LogException(error);
        }
    }

    [MenuItem("Tools/AstralEchoes/Environment/Import All Environment Models")]
    private static void ImportAllFromMenu() => Import(Specs.Keys.ToArray());

    // 编辑器没开时用命令行跑：Unity.exe -batchmode -quit -projectPath <工程> -executeMethod EnvModelImporter.BatchImport
    public static void BatchImport()
    {
        string[] names = File.Exists(RequestPath)
            ? File.ReadAllLines(RequestPath).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray()
            : Specs.Keys.ToArray();
        if (File.Exists(RequestPath)) File.Delete(RequestPath);
        AssetDatabase.Refresh();
        Import(names);
    }

    public static void Import(string[] names)
    {
        Directory.CreateDirectory(ReportDir);
        var report = new List<string> { DateTime.Now.ToString("O") };
        Dictionary<string, Material> glow = EnsureGlowMaterials(report);
        foreach (string name in names)
        {
            try
            {
                ImportOne(name, glow, report);
            }
            catch (Exception error)
            {
                report.Add($"{name}：失败 {error.Message}");
                Debug.LogException(error);
            }
        }
        File.WriteAllText(ReportDir + "/report.txt", string.Join("\n", report) + "\n", new UTF8Encoding(false));
        Debug.Log("[EnvModelImporter] 完成，报告在 " + ReportDir + "/report.txt");
    }

    private static string FolderOf(string name) => $"{Root}/{name.Replace("SM_", "")}";

    private static void ImportOne(string name, Dictionary<string, Material> glow, List<string> report)
    {
        string dir = FolderOf(name);
        string fbxPath = $"{dir}/{name}.fbx";
        string basePath = $"{dir}/{name}_BaseColor.png";
        string normalPath = $"{dir}/{name}_Normal.png";
        if (AssetImporter.GetAtPath(fbxPath) == null) throw new FileNotFoundException("找不到 " + fbxPath);

        // 贴图
        int maxSize = SetupTexture(basePath, false);
        SetupTexture(normalPath, true);

        // 模型自己的烘焙材质
        EnsureFolder(dir + "/Materials");
        string matPath = $"{dir}/Materials/M_{name.Replace("SM_", "")}.mat";
        Material baked = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (baked == null)
        {
            baked = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(baked, matPath);
            // 烘焙出来的石材偏浅偏蓝，统一压一点；想调整整体明暗就改这个颜色（只在新建时设，之后手调的值不会被覆盖）
            baked.SetColor("_BaseColor", Tints.TryGetValue(name, out Color tint) ? tint : DefaultTint);
            baked.SetFloat("_Metallic", 0f);
            baked.SetFloat("_Smoothness", 0.25f);
        }
        baked.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
        baked.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        baked.SetFloat("_BumpScale", 1f);
        baked.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(baked);

        // 模型导入设置和材质重映射
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.bakeAxisConversion = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        foreach (string source in BakedMaterialNames)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source), baked);
        foreach (var pair in glow)
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
        importer.SaveAndReimport();
        AssetDatabase.SaveAssets();

        // 预制件变体：模型 + 碰撞体。已经有预制件时在原预制件上改，场景里已经摆好的实例不会断开
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        string prefabPath = $"{dir}/{name}.prefab";
        Col[] colliders = Specs.TryGetValue(name, out var spec) ? spec.colliders : Array.Empty<Col>();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                ApplyColliders(contents, colliders);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        else
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                instance.name = name;
                ApplyColliders(instance, colliders);
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // 核对：旋转、缩放、尺寸、材质
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Check(name, prefab, baked, glow.Values, report);
        report.Add($"    贴图最大 {maxSize}，预制件 {prefabPath}");
        Render(prefab, $"{ReportDir}/{name}.png");
    }

    private static void ApplyColliders(GameObject root, Col[] colliders)
    {
        // 先清掉上次加的
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform && t.name.StartsWith(ColliderPrefix)).ToList())
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        foreach (Collider old in root.GetComponentsInChildren<Collider>(true).ToList())
            UnityEngine.Object.DestroyImmediate(old);

        Mesh cylinder = null;
        foreach (Col col in colliders)
        {
            switch (col.Shape)
            {
                case Shape.Box:
                    var box = root.AddComponent<BoxCollider>();
                    box.center = col.Center;
                    box.size = col.Size;
                    break;
                case Shape.Cylinder:
                    if (cylinder == null) cylinder = BuiltinCylinder();
                    var go = new GameObject(ColliderPrefix + col.Name);
                    go.transform.SetParent(root.transform, false);
                    // 按网格自身大小换算缩放：内置资源里有两个圆柱（直径 1 和直径 2），不能写死
                    Bounds mb = cylinder.bounds;
                    var scale = new Vector3(col.Size.x / mb.size.x, col.Size.y / mb.size.y, col.Size.z / mb.size.z);
                    go.transform.localScale = scale;
                    go.transform.localPosition = col.Center - Vector3.Scale(mb.center, scale);
                    go.layer = root.layer;
                    go.isStatic = root.isStatic;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = cylinder;
                    mc.convex = true;
                    break;
                case Shape.Hull:
                    foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var renderer = filter.GetComponent<MeshRenderer>();
                        bool isGlow = renderer != null && renderer.sharedMaterials.Any(m => m != null && m.name.StartsWith("M_Env_"));
                        if (isGlow || filter.sharedMesh == null) continue;
                        var hull = filter.gameObject.AddComponent<MeshCollider>();
                        hull.sharedMesh = filter.sharedMesh;
                        hull.convex = true;
                    }
                    break;
            }
        }
    }

    private static Mesh BuiltinCylinder()
    {
        var builtin = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        if (builtin != null) return builtin;
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 退路：会把当前场景标成已修改
        Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
        UnityEngine.Object.DestroyImmediate(temp);
        return mesh;
    }

    private static void Check(string name, GameObject prefab, Material baked, IEnumerable<Material> glow, List<string> report)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            var transforms = instance.GetComponentsInChildren<Transform>(true).Where(t => !t.name.StartsWith(ColliderPrefix)).ToArray();
            bool rotationOk = transforms.All(t => Quaternion.Angle(t.localRotation, Quaternion.identity) < 0.01f);
            bool scaleOk = transforms.All(t => (t.localScale - Vector3.one).sqrMagnitude < 1e-6f);
            var mats = renderers.SelectMany(r => r.sharedMaterials).ToList();
            var allowed = new HashSet<Material>(glow) { baked };
            int missing = mats.Count(m => m == null);
            var stray = mats.Where(m => m != null && !allowed.Contains(m)).Select(m => m.name).Distinct().ToList();
            string names = string.Join("、", mats.Where(m => m != null).Select(m => m.name).Distinct());
            string sizeText = $"{bounds.size.x:F3} × {bounds.size.y:F3} × {bounds.size.z:F3}";
            bool hasSpec = Specs.TryGetValue(name, out var spec);
            string expect = hasSpec ? $"{spec.size.x:F3} × {spec.size.y:F3} × {spec.size.z:F3}" : "（无预期值）";
            bool sizeOk = !hasSpec || (bounds.size - spec.size).magnitude < 0.02f;

            Physics.SyncTransforms();
            var colliders = instance.GetComponentsInChildren<Collider>(true);
            string colText = string.Join("、", colliders.GroupBy(c => c.GetType().Name).Select(g => $"{g.Key}×{g.Count()}"));
            Bounds colBounds = colliders.Length > 0 ? colliders[0].bounds : new Bounds();
            foreach (Collider c in colliders) colBounds.Encapsulate(c.bounds);

            report.Add($"{name}：尺寸 {sizeText}（预期 {expect}）{(sizeOk ? "✓" : "✗")}；" +
                       $"旋转全为 0 {(rotationOk ? "✓" : "✗")}；缩放全为 1 {(scaleOk ? "✓" : "✗")}；子物体 {transforms.Length - 1} 个");
            report.Add($"    模型范围 min {V(bounds.min)} max {V(bounds.max)}");
            report.Add($"    碰撞体 {colText}，范围 min {V(colBounds.min)} max {V(colBounds.max)}");
            report.Add($"    材质 {names}{(missing > 0 ? $"，缺 {missing} 个" : "")}{(stray.Count > 0 ? "，未重映射：" + string.Join("、", stray) : "")}");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static string V(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";

    private static void Render(GameObject prefab, string file)
    {
        bool async = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false; // 否则材质会画成青灰色的占位色
        Scene scene = EditorSceneManager.NewPreviewScene();
        var rtex = new RenderTexture(1280, 1280, 24, RenderTextureFormat.ARGB32);
        Camera cam = null;
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var renderers = instance.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

            var lightGo = new GameObject("Key", typeof(Light));
            SceneManager.MoveGameObjectToScene(lightGo, scene);
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = new Color(0.85f, 0.9f, 1f);
            lightGo.transform.rotation = Quaternion.Euler(40f, -35f, 0f);

            var camGo = new GameObject("Cam", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, scene);
            cam = camGo.GetComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.13f, 0.22f);
            cam.fieldOfView = 30f;
            cam.targetTexture = rtex;
            float radius = bounds.extents.magnitude;
            // 从正面（-Z）偏右上方看
            Vector3 dir = Quaternion.Euler(18f, -35f, 0f) * Vector3.back;
            cam.transform.position = bounds.center + dir * radius / Mathf.Sin(15f * Mathf.Deg2Rad) * 1.1f;
            cam.transform.LookAt(bounds.center);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;

            for (int i = 0; i < 3; i++) cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rtex;
            var tex = new Texture2D(1280, 1280, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 1280), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
        finally
        {
            if (cam != null) cam.targetTexture = null;
            rtex.Release();
            UnityEngine.Object.DestroyImmediate(rtex);
            EditorSceneManager.ClosePreviewScene(scene);
            ShaderUtil.allowAsyncCompilation = async;
        }
    }

    private static Dictionary<string, Material> EnsureGlowMaterials(List<string> report)
    {
        EnsureFolder(SharedDir);
        var result = new Dictionary<string, Material>();
        foreach (var pair in GlowMaterials)
        {
            string path = $"{SharedDir}/{pair.Value.asset}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", pair.Value.color);
                mat.SetFloat("_Smoothness", 0.8f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", pair.Value.color * pair.Value.intensity); // HDR，配合 Bloom 发光
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                AssetDatabase.CreateAsset(mat, path);
                report.Add("新建共享发光材质 " + path);
            }
            result[pair.Key] = mat;
        }
        return result;
    }

    // 返回贴图尺寸。法线贴图标成 Normal Map；颜色贴图保持 sRGB。
    private static int SetupTexture(string path, bool normal)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException("找不到 " + path);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        int size = tex != null ? Mathf.Max(tex.width, tex.height) : 2048;
        bool changed = false;
        if (normal && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            changed = true;
        }
        if (!normal && !importer.sRGBTexture)
        {
            importer.sRGBTexture = true;
            changed = true;
        }
        if (importer.maxTextureSize < size)
        {
            importer.maxTextureSize = size;
            changed = true;
        }
        if (changed) importer.SaveAndReimport();
        return size;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif
