using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 一名角色复用一组命中特效。用 UI 网格绘制闪光和火花，不依赖额外材质。
public sealed class GuardFeedback : Graphic
{
    private Transform player;
    private TextMeshProUGUI caption;
    private float elapsed; // 提示按玩家时间消退
    private bool parried;
    private float progress;

    public static GuardFeedback Create(Transform player)
    {
        GameObject root = new GameObject("Guard Feedback", typeof(Canvas));
        root.transform.SetParent(player, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2;
        GameObject flash = new GameObject("Impact", typeof(RectTransform));
        flash.transform.SetParent(root.transform, false);
        GuardFeedback effect = flash.AddComponent<GuardFeedback>();
        effect.player = player;
        effect.raycastTarget = false;
        effect.rectTransform.sizeDelta = new Vector2(360, 360);

        GameObject label = new GameObject("Result", typeof(RectTransform));
        label.transform.SetParent(flash.transform, false);
        TextMeshProUGUI text = label.AddComponent<TextMeshProUGUI>();
        text.font = Resources.Load<TMP_FontAsset>("Fonts/SourceHanSansCN-Medium SDF") ?? TMP_Settings.defaultFontAsset;
        text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.outlineColor = new Color32(21, 28, 48, 255);
        text.outlineWidth = 0.24f;
        text.rectTransform.sizeDelta = new Vector2(300, 56);
        effect.caption = text;
        return effect;
    }

    public void Show(HitOutcome outcome, int count)
    {
        elapsed = 0f;
        parried = outcome == HitOutcome.Parried;
        color = parried ? new Color(1f, 0.79f, 0.32f) : new Color(0.42f, 0.9f, 1f);
        caption.text = !parried ? "格挡" : count > 1 ? $"连续弹反 ×{count}" : "精准弹反";
        caption.fontSize = parried ? 30 : 24;
        gameObject.SetActive(true);
        LateUpdate();
    }

    private void LateUpdate()
    {
        progress = elapsed / (parried ? 0.68f : 0.46f);
        elapsed += TimeMgr.Instance.PlayerDeltaTime;
        Camera camera = Camera.main;
        if (progress >= 1f || !camera)
        {
            gameObject.SetActive(false);
            return;
        }
        Vector3 point = camera.WorldToScreenPoint(player.position + Vector3.up * 1.25f + player.forward * 0.55f);
        if (point.z <= 0f)
        {
            gameObject.SetActive(false);
            return;
        }
        rectTransform.position = new Vector3(point.x, point.y, 0f);
        rectTransform.localScale = Vector3.one * (Screen.height / 900f);
        caption.rectTransform.anchoredPosition = new Vector2(0, 116 + progress * 34);
        caption.color = new Color(color.r, color.g, color.b, Mathf.Clamp01((1f - progress) * 3f));
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        float fade = Mathf.Clamp01(1f - progress * 1.8f);
        if (fade <= 0f) return;
        int rays = parried ? 18 : 10;
        for (int i = 0; i < rays; i++)
        {
            float angle = i * 2.39996f;
            Vector2 axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 side = new Vector2(-axis.y, axis.x);
            float extent = (parried ? 148f : 92f) * (0.55f + 0.15f * (i % 4));
            Vector2 center = axis * (extent * (1f - fade * fade) + (i % 3) * 13f);
            Vector2 length = axis * (extent * fade * (i % 3 == 0 ? 0.74f : 0.14f));
            Vector2 width = side * (fade * (i % 3 == 0 ? 4f : 2f));
            Color tint = color;
            tint.a = fade;
            int index = mesh.currentVertCount;
            mesh.AddVert(center - length, tint, Vector2.zero);
            mesh.AddVert(center + width, new Color(1f, 1f, 1f, fade), Vector2.zero);
            mesh.AddVert(center + length, tint, Vector2.zero);
            mesh.AddVert(center - width, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
