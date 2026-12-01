#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// 由 Claude Code 编写（2026-11-30）：把界面字体从华文琥珀（STHUPO，随 Office 附带，不能打包进游戏发布）
// 和 TMP 默认的 LiberationSans 换成思源黑体（Source Han Sans CN 2.005R，SIL OFL，源文件和授权在 Assets/ArtRes/Font/SourceHanSans）。
// 做的事：生成动态 TMP 字体（Medium 为主，Bold 作粗体字重）；替换 Resources 下所有预制件里的字体和字体材质引用，
// 带描边等效果的材质预设按原参数为新字体重新生成；TMP 默认字体改为思源黑体；把华文琥珀生成的 DevConsoleFont
// 移出 Resources（Resources 里的资源不管有没有引用都会被打进包）。替换前后各渲染一组面板预览。
// 可以重复执行：已经换过的引用不会再动。报告和预览在 Temp/FontSwap/。
public static class FontSwapTool
{
    private const string RequestPath = "Temp/FontSwap.request";
    private const string ReportDir = "Temp/FontSwap";
    private const string SourceDir = "Assets/ArtRes/Font/SourceHanSans";
    private const string OutputDir = "Assets/Resources/Fonts";
    public const string MainFontPath = OutputDir + "/SourceHanSansCN-Medium SDF.asset";
    private const string BoldFontPath = OutputDir + "/SourceHanSansCN-Bold SDF.asset";
    private const string OldConsoleFontPath = "Assets/Resources/DevConsole/DevConsoleFont.asset";
    private const string RetiredDir = "Assets/ArtRes/Font/Retired";

    // 要被替换的字体：DevConsoleFont（华文琥珀）、STHUPO SDF 1（华文琥珀）、LiberationSans SDF（TMP 默认）
    private static readonly string[] OldFontGuids =
    {
        "02d8ee469fa66b14195a282c079d5103",
        "ec6790dbe208b94449bb27fba2837879",
        "8f586378b4e144a9851e7b34d9b748ee",
    };
    private const string SthupoTtfGuid = "d08ad40cde59ad34ab56315ee3f24715";

    private static readonly string[] PreviewPanels = { "GamePanel", "MissionPanel", "BagPanel", "DialoguePanel", "InteractPanel", "BuffPanel" };

    [InitializeOnLoadMethod]
    private static void Initialize() => EditorApplication.delayCall += RunPending;

    // 编译完成后，如果存在 Temp/FontSwap.request 就自动执行一次
    private static void RunPending()
    {
        if (!File.Exists(RequestPath)) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += RunPending;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(RequestPath);
        try
        {
            Run();
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(ReportDir + "/error.txt", error.ToString(), new UTF8Encoding(false));
            Debug.LogException(error);
        }
    }

    [MenuItem("Tools/AstralEchoes/Font/Switch UI Font To Source Han Sans")]
    public static void Run()
    {
        Directory.CreateDirectory(ReportDir);
        var report = new List<string> { DateTime.Now.ToString("O") };

        RenderPreviews("before", report);

        TMP_FontAsset main = GetOrCreateFont(SourceDir + "/SourceHanSansCN-Medium.otf", MainFontPath, report);
        TMP_FontAsset bold = GetOrCreateFont(SourceDir + "/SourceHanSansCN-Bold.otf", BoldFontPath, report);
        ApplyCompactMetrics(main, report);
        ApplyCompactMetrics(bold, report);
        TMP_FontWeightPair[] weights = main.fontWeightTable;
        if (weights != null && weights.Length > 7 && weights[7].regularTypeface != bold)
        {
            weights[7].regularTypeface = bold;
            EditorUtility.SetDirty(main);
            report.Add("主字体的粗体字重（700）指向 " + bold.name);
        }

        var oldFonts = new List<TMP_FontAsset>();
        foreach (string guid in OldFontGuids)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (font != null) oldFonts.Add(font);
        }
        var oldMaterials = new HashSet<Material>(oldFonts.Where(f => f.material != null).Select(f => f.material));
        var presets = new Dictionary<Material, Material>();

        int total = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int changed = 0;
            try
            {
                foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.font == null || !oldFonts.Contains(text.font)) continue;
                    if (PrefabUtility.IsPartOfPrefabInstance(text)) continue; // 嵌套的预制件在它自己的文件里改
                    Material oldMaterial = text.fontSharedMaterial;
                    bool isPreset = oldMaterial != null && !oldMaterials.Contains(oldMaterial);
                    text.font = main;
                    text.fontSharedMaterial = isPreset ? GetPreset(oldMaterial, main, presets, report) : main.material;
                    EditorUtility.SetDirty(text);
                    changed++;
                }
                changed += ReplaceOtherReferences(root, oldFonts, oldMaterials, main);
                if (changed > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            if (changed > 0) report.Add($"{path}：替换 {changed} 处");
            total += changed;
        }
        report.Add($"预制件共替换 {total} 处");

        // TMP 默认字体：之后新建的文本默认用它
        var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            SerializedProperty prop = so.FindProperty("m_defaultFontAsset");
            if (prop != null && prop.objectReferenceValue != main)
            {
                prop.objectReferenceValue = main;
                so.ApplyModifiedPropertiesWithoutUndo();
                report.Add("TMP 默认字体改为 " + main.name);
            }
        }

        // 华文琥珀生成的控制台字体在 Resources 里，移出去（保留文件和 GUID，方便需要时找回）
        if (File.Exists(OldConsoleFontPath))
        {
            EnsureFolder(RetiredDir);
            string target = RetiredDir + "/DevConsoleFont_STHUPO.asset";
            string error = AssetDatabase.MoveAsset(OldConsoleFontPath, target);
            report.Add(string.IsNullOrEmpty(error) ? $"已移出 Resources：{OldConsoleFontPath} → {target}" : "移动失败：" + error);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        ScanRemaining(report);
        RenderPreviews("after", report);
        File.WriteAllText(ReportDir + "/report.txt", string.Join("\n", report) + "\n", new UTF8Encoding(false));
        Debug.Log("[FontSwapTool] 完成，报告在 " + ReportDir + "/report.txt");
    }

    private static TMP_FontAsset GetOrCreateFont(string sourcePath, string assetPath, List<string> report)
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;
        Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
        if (source == null) throw new FileNotFoundException("找不到思源黑体源文件，先确认已导入：" + sourcePath);
        EnsureFolder(OutputDir);

        // 动态字体：用到哪个字就从源文件里生成哪个字，不用预先烘焙几千个汉字
        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        font.name = Path.GetFileNameWithoutExtension(assetPath);
        AssetDatabase.CreateAsset(font, assetPath);
        font.atlasTextures[0].name = font.name + " Atlas";
        AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
        font.material.name = font.name + " Material";
        AssetDatabase.AddObjectToAsset(font.material, font);

        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        report.Add($"生成动态字体：{assetPath}（采样 72，留白 8，图集 2048，多图集）");
        return font;
    }

    // 思源黑体的行高（1.45 倍字号）和上方留白（1.16 倍）比华文琥珀（行高 1.03 倍）大得多，原来按琥珀体排好的
    // 文本框会装不下，溢出模式为截断的文字会整行消失。按思源黑体汉字的实际字面（基线上 0.88、下 0.12）重设上下沿，
    // 行距取 1.1 倍字号。另外关掉"打包时清除动态数据"：避免打包时按字体文件重读这几个数值，导致只有 exe 里排版变样。
    private static void ApplyCompactMetrics(TMP_FontAsset font, List<string> report)
    {
        var so = new SerializedObject(font);
        SerializedProperty clear = so.FindProperty("m_ClearDynamicDataOnBuild");
        if (clear != null && clear.boolValue)
        {
            clear.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            report.Add($"{font.name}：关闭打包时清除动态数据");
        }

        FaceInfo face = font.faceInfo;
        float size = face.pointSize;
        float ascent = 0.88f * size;
        float descent = -0.12f * size;
        float line = 1.1f * size;
        if (Mathf.Approximately(face.ascentLine, ascent) && Mathf.Approximately(face.descentLine, descent) && Mathf.Approximately(face.lineHeight, line))
            return;
        report.Add($"{font.name}：行高 {face.lineHeight:F1} → {line:F1}，上沿 {face.ascentLine:F1} → {ascent:F1}，下沿 {face.descentLine:F1} → {descent:F1}");
        face.ascentLine = ascent;
        face.descentLine = descent;
        face.lineHeight = line;
        font.faceInfo = face;
        EditorUtility.SetDirty(font);
    }

    // 带描边等效果的材质预设：复制原预设的参数，换成新字体的图集
    private static Material GetPreset(Material oldPreset, TMP_FontAsset font, Dictionary<Material, Material> cache, List<string> report)
    {
        if (cache.TryGetValue(oldPreset, out Material cached)) return cached;
        int dash = oldPreset.name.LastIndexOf(" - ", StringComparison.Ordinal);
        string suffix = dash >= 0 ? oldPreset.name.Substring(dash + 3) : oldPreset.name;
        string path = $"{OutputDir}/{font.name} - {suffix}.mat";
        Material preset = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (preset == null)
        {
            preset = new Material(oldPreset) { name = font.name + " - " + suffix };
            preset.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            preset.SetFloat(ShaderUtilities.ID_TextureWidth, font.atlasWidth);
            preset.SetFloat(ShaderUtilities.ID_TextureHeight, font.atlasHeight);
            preset.SetFloat(ShaderUtilities.ID_GradientScale, font.atlasPadding + 1);
            AssetDatabase.CreateAsset(preset, path);
            report.Add($"按 {oldPreset.name} 的参数生成材质预设：{path}");
        }
        cache[oldPreset] = preset;
        return preset;
    }

    // TMP_Text 以外的组件里如果直接引用了旧字体或旧字体材质（例如控制台的 fontOverride），一起换掉
    private static int ReplaceOtherReferences(GameObject root, List<TMP_FontAsset> oldFonts, HashSet<Material> oldMaterials, TMP_FontAsset main)
    {
        int count = 0;
        foreach (Component component in root.GetComponentsInChildren<Component>(true))
        {
            if (component == null || component is TMP_Text || component is Transform) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(component)) continue;
            var so = new SerializedObject(component);
            SerializedProperty it = so.GetIterator();
            bool modified = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                UnityEngine.Object value = it.objectReferenceValue;
                if (value is TMP_FontAsset font && oldFonts.Contains(font))
                {
                    it.objectReferenceValue = main;
                    modified = true;
                    count++;
                }
                else if (value is Material material && oldMaterials.Contains(material))
                {
                    it.objectReferenceValue = main.material;
                    modified = true;
                    count++;
                }
            }
            if (modified) so.ApplyModifiedPropertiesWithoutUndo();
        }
        return count;
    }

    private static void ScanRemaining(List<string> report)
    {
        string[] needles = OldFontGuids.Concat(new[] { SthupoTtfGuid }).ToArray();
        var hits = new List<string>();
        foreach (string dir in new[] { "Assets/Resources", "Assets/Scenes" })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (string file in Directory.GetFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                if (!(file.EndsWith(".prefab") || file.EndsWith(".unity") || file.EndsWith(".asset") || file.EndsWith(".mat"))) continue;
                string text = File.ReadAllText(file);
                foreach (string guid in needles)
                    if (text.Contains(guid)) hits.Add($"{file.Replace('\\', '/')} 仍引用 {guid}");
            }
        }
        report.Add(hits.Count == 0 ? "检查：Resources 和 Scenes 下已经没有旧字体的引用" : "仍有旧字体引用：\n  " + string.Join("\n  ", hits));
    }

    private static void RenderPreviews(string tag, List<string> report)
    {
        foreach (string name in PreviewPanels)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/UI/{name}.prefab");
            if (prefab == null) continue;
            try
            {
                RenderPanel(prefab, $"{ReportDir}/{name}_{tag}.png", report);
            }
            catch (Exception error)
            {
                report.Add($"{name}_{tag} 渲染失败：{error.Message}");
            }
        }
    }

    private static void RenderPanel(GameObject prefab, string file, List<string> report)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        var rtex = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
        Camera cam = null;
        try
        {
            var camGo = new GameObject("PreviewCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, scene);
            cam = camGo.GetComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.30f, 0.36f, 0.42f, 1f); // 代替游戏画面
            cam.orthographic = true;
            cam.targetTexture = rtex;

            var canvasGo = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(canvasGo, scene);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0;

            var panel = (GameObject)UnityEngine.Object.Instantiate(prefab, canvasGo.transform, false);
            panel.SetActive(true);
            var group = panel.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            FillSamples(panel, prefab.name);

            Canvas.ForceUpdateCanvases();
            var overflow = new List<string>();
            foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(false))
            {
                text.ForceMeshUpdate(true, true);
                if (text.isTextOverflowing || text.isTextTruncated) overflow.Add(text.name + "「" + text.text + "」");
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rtex;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            report.Add($"{Path.GetFileName(file)}：" + (overflow.Count == 0 ? "文字都放得下" : "放不下：" + string.Join("，", overflow)));
        }
        finally
        {
            if (cam != null) cam.targetTexture = null; // 先解除绑定，避免释放 RenderTexture 时报错
            rtex.Release();
            UnityEngine.Object.DestroyImmediate(rtex);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // 预览时给运行时才填内容的文本放示例文字，方便看中文效果
    private static void FillSamples(GameObject panel, string name)
    {
        foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (name == "DialoguePanel" && text.name == "SpeakerName") text.text = "守桥人";
            if (name == "DialoguePanel" && text.name == "Context") text.text = "昨夜塔钟停在第二声。你就是那个进塔修钟的人吧？星渊的回响又开始了。";
            if (name == "BuffPanel" && text.name == "ChanceText") text.text = "剩余选择次数 1";
        }
        if (name != "BuffPanel") return;
        Transform list = panel.transform.Find("OptionList");
        var option = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/UI/BuffOption.prefab");
        if (list == null || option == null) return;
        string[,] cards = { { "星锋", "攻击力提升 50%，持续 20 秒。" }, { "星盾", "防御力提升 50%，持续 25 秒。" }, { "星息", "生命上限提升 50%，当前生命按比例同步变化。" } };
        for (int i = 0; i < 3; i++)
        {
            var card = (GameObject)UnityEngine.Object.Instantiate(option, list, false);
            Transform cardName = card.transform.Find("NameText");
            Transform cardDesc = card.transform.Find("DescText");
            if (cardName != null) cardName.GetComponent<TMP_Text>().text = cards[i, 0];
            if (cardDesc != null) cardDesc.GetComponent<TMP_Text>().text = cards[i, 1];
        }
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)list);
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
