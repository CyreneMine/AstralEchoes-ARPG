using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 菜单界面布局工具（Claude Code 维护，2026-11-30；12-01 加入加载界面、死亡界面）
// 生成开始界面、ESC 暂停菜单、操作说明、设置、确认框、加载界面、死亡界面七个面板预制件到 Resources/UI，只搭 UI 物体：
// 不挂面板脚本、不写按钮逻辑，设置页的开关、下拉框、滑条也只是样式，不会实际生效。面板脚本由用户编写后挂到根物体上，再拖引用。
// 预制件名就是 UIManager.ShowPanel<T>() 要用的类名。坐标按设计稿的 1920×1080 线框坐标（本地素材目录 素材/界面设计/布局坐标_wireframes.py）。
// 预制件已存在时默认不覆盖：覆盖会丢掉用户挂的脚本和拖好的引用。Resources/UI 不在 Git 里，覆盖前先备份。
//
// 命令行：
//   Unity.exe -batchmode -projectPath <工程> -executeMethod MenuPanelSetup.BuildFromCommandLine [-overwrite] -quit
//   Unity.exe -batchmode -projectPath <工程> -executeMethod MenuPanelSetup.PreviewFromCommandLine -shotDir <目录> [-previewBg <游戏画面底图>] -quit
// 编辑器开着时：写 Temp/MenuUI.request 触发（每行一条，见文件末尾“请求文件”一节），结果写到 Logs/MenuUI/result.txt。
public static class MenuPanelSetup
{
    private const string UIDir = "Assets/Resources/UI/";
    private const string ArtDir = "Assets/ArtRes/UI/";
    // 设置面板叫 SettingPanel：和用户的面板脚本类名一致（11-30 由 SettingsPanel 改名）
    private static readonly string[] PanelNames = { "BeginPanel", "PausePanel", "ControlsPanel", "SettingPanel", "ConfirmPanel", "LoadingPanel", "DeathPanel" };

    private const int UILayer = 5;

    // 配色：与换皮后的其他面板一致（金 #DBBC7F、青 #9EE6FF、浅色文字 #ECE4D0）
    private static readonly Color TextMain = new Color32(0xEC, 0xE4, 0xD0, 0xFF);
    private static readonly Color TextSoft = new Color32(0xEC, 0xE4, 0xD0, 0xCC);
    private static readonly Color Gold = new Color32(0xDB, 0xBC, 0x7F, 0xFF);
    private static readonly Color GoldLine = new Color32(0xDB, 0xBC, 0x7F, 0xCC);
    private static readonly Color Cyan = new Color32(0x9E, 0xE6, 0xFF, 0xFF);
    private static readonly Color SwitchCyan = new Color32(0x78, 0xDC, 0xFA, 0xFF);
    private static readonly Color TrackOff = new Color32(0x2C, 0x38, 0x56, 0xFF);
    // 全屏遮罩：游戏画面压到约 45% 亮度，和效果图一致。工程是 Linear 色彩空间，UI 混合在线性空间里算，
    // 不透明度 0.55 看起来只压到约 70%，所以用 0.84（0.45 的 2.2 次方约 0.17）
    private static readonly Color MaskColor = new Color32(0x05, 0x07, 0x11, 0xD6);
    private static readonly Color ShadeColor = new Color32(0x08, 0x0C, 0x18, 0xFF);
    // 加载进度条底下的细线：浅色文字色，约 25% 不透明
    private static readonly Color BarTrack = new Color32(0xEC, 0xE4, 0xD0, 0x40);

    // 九宫格倍数（Pixels Per Unit Multiplier），越大四角越小。
    // 窗口用 1.0：原图角饰约 27 像素，效果图里窗口角饰约 30 像素（任务参考值 1.5 时只有 18 像素，偏小）
    private const float WindowPpu = 1f;
    // 窗口、按钮、标题条、方格这几张九宫格切图四周都有约 6 像素（原图）的透明边，金边在透明边里面
    private const float FrameMargin = 6f;
    private const float TabPpu = 2.4f;
    private const float RowPpu = 3f;
    private const float DropdownPpu = 5f;
    // Key_Frame（248×256）外圈有约 23 像素的青色发光，金边在发光里面；按 64 高显示时倍数 4，发光占约 6 像素
    private const float KeyPpu = 4f;
    private const float KeyGlow = 23f;
    private static readonly Vector4 KeyBorder = new Vector4(60f, 60f, 60f, 60f);

    private static TMP_FontAsset font;
    private static int errorCount;

    // ───────────────────────────── 入口 ─────────────────────────────

    [MenuItem("Tools/AstralEchoes/Menu UI/Build Panels")]
    public static void BuildFromMenu()
    {
        List<string> existing = ExistingPanels();
        bool overwrite = false;
        if (existing.Count > 0)
        {
            int choice = EditorUtility.DisplayDialogComplex("生成菜单界面",
                "这些预制件已经存在：\n" + string.Join("、", existing) +
                "\n\n覆盖会丢掉上面挂的脚本和拖好的引用。Resources/UI 不在 Git 里，覆盖前请先备份。",
                "覆盖", "取消", "只生成缺少的");
            if (choice == 1)
                return;
            overwrite = choice == 0;
        }
        Build(overwrite);
    }

    [MenuItem("Tools/AstralEchoes/Menu UI/Render Previews")]
    public static void PreviewFromMenu()
    {
        string dir = EditorUtility.SaveFolderPanel("预览图保存到", "", "");
        if (string.IsNullOrEmpty(dir))
            return;
        string bg = EditorUtility.OpenFilePanel("游戏画面底图（可取消，取消时用纯色）", "", "png,jpg");
        RenderPreviews(dir, bg);
    }

    public static void BuildFromCommandLine()
    {
        Build(HasArg("-overwrite"));
        if (errorCount > 0)
            EditorApplication.Exit(1);
    }

    public static void PreviewFromCommandLine()
    {
        RenderPreviews(GetArg("-shotDir"), GetArg("-previewBg"));
        if (errorCount > 0)
            EditorApplication.Exit(1);
    }

    public static void Build(bool overwrite)
    {
        errorCount = 0;
        ImportSprites();
        LoadFont();
        BuildIfNeeded("BeginPanel", overwrite, BuildBeginPanel);
        BuildIfNeeded("PausePanel", overwrite, BuildPausePanel);
        BuildIfNeeded("ControlsPanel", overwrite, BuildControlsPanel);
        BuildIfNeeded("SettingPanel", overwrite, BuildSettingPanel);
        BuildIfNeeded("ConfirmPanel", overwrite, BuildConfirmPanel);
        BuildIfNeeded("LoadingPanel", overwrite, BuildLoadingPanel);
        BuildIfNeeded("DeathPanel", overwrite, BuildDeathPanel);
        AssetDatabase.SaveAssets();
        Debug.Log("[MenuPanelSetup] 完成，错误 " + errorCount + " 个");
    }

    // 只生成一个面板（已存在时不覆盖），不碰其他面板；只重设加载界面自己的切图导入
    public static void BuildOne(string name)
    {
        errorCount = 0;
        System.Func<GameObject> builder = GetBuilder(name);
        if (builder == null)
        {
            Error("没有这个面板：" + name);
            return;
        }
        if (name == "LoadingPanel")
            ImportLoadingSprites();
        LoadFont();
        BuildIfNeeded(name, false, builder);
        AssetDatabase.SaveAssets();
        Debug.Log("[MenuPanelSetup] " + name + " 完成，错误 " + errorCount + " 个");
    }

    private static System.Func<GameObject> GetBuilder(string name)
    {
        switch (name)
        {
            case "BeginPanel": return BuildBeginPanel;
            case "PausePanel": return BuildPausePanel;
            case "ControlsPanel": return BuildControlsPanel;
            case "SettingPanel": return BuildSettingPanel;
            case "ConfirmPanel": return BuildConfirmPanel;
            case "LoadingPanel": return BuildLoadingPanel;
            case "DeathPanel": return BuildDeathPanel;
            default: return null;
        }
    }

    private static List<string> ExistingPanels()
    {
        List<string> list = new List<string>();
        foreach (string name in PanelNames)
        {
            if (File.Exists(UIDir + name + ".prefab"))
                list.Add(name);
        }
        return list;
    }

    private static void BuildIfNeeded(string name, bool overwrite, System.Func<GameObject> build)
    {
        string path = UIDir + name + ".prefab";
        if (File.Exists(path) && !overwrite)
        {
            Debug.Log("[MenuPanelSetup] " + path + " 已存在，没有覆盖");
            return;
        }
        GameObject root = build();
        try
        {
            SetLayer(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (saved)
                Debug.Log("[MenuPanelSetup] 已生成 " + path);
            else
                Error("保存失败：" + path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // ───────────────────────────── 开始界面 ─────────────────────────────

    private static GameObject BuildBeginPanel()
    {
        GameObject root = NewPanelRoot("BeginPanel");
        Transform t = root.transform;

        // 主视觉铺满屏幕，按原图比例裁切，不拉伸；同时挡住面板下方的点击
        Sprite keyArt = Art("Background/StartScreen_KeyArt");
        Image bg = NewImage(t, "Background", keyArt, Color.white);
        bg.raycastTarget = true;
        Stretch(bg.rectTransform);
        if (keyArt != null)
        {
            AspectRatioFitter fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = keyArt.rect.width / keyArt.rect.height;
        }

        // 左侧渐变压暗，保证按钮看得清：左边约 40% 不透明，到 900 像素处减到 0（左侧亮度约为原图的 0.8，和效果图一致）
        Image shade = NewImage(t, "LeftShade", Art("Background/LeftShade"), ShadeColor);
        RectTransform shadeRt = shade.rectTransform;
        shadeRt.anchorMin = new Vector2(0f, 0f);
        shadeRt.anchorMax = new Vector2(0f, 1f);
        shadeRt.pivot = new Vector2(0f, 0.5f);
        shadeRt.anchoredPosition = Vector2.zero;
        shadeRt.sizeDelta = new Vector2(900f, 0f);

        // 左列（Logo、分隔线、按钮）锚在屏幕左侧、竖直居中，屏幕比例变化时整体居中
        RectTransform column = NewRect(t, "LeftColumn");
        Vector2 o = new Vector2(150f, 80f);
        column.anchorMin = column.anchorMax = new Vector2(0f, 0.5f);
        column.pivot = new Vector2(0f, 0.5f);
        column.sizeDelta = new Vector2(560f, 830f);
        column.anchoredPosition = new Vector2(150f, 540f - (80f + 415f));

        // 效果图里 Logo 外圈约 x 175～685、y 98～340
        Image logo = NewImage(column, "Logo", Art("Logo/Logo_Bilingual"), Color.white);
        logo.preserveAspect = true;
        Place(logo.rectTransform, o, 172f, 96f, 516f, 248f);
        NewDivider(column, o, "Divider", 430f, 392f, 440f);

        // 按钮放在竖直布局里：没有存档时隐藏“继续游戏”，下面的按钮自动上移。
        // 按钮图片四周各有 6 像素透明边（见 PlaceFrame），图片高 84、间距 12，金边仍是 72 高、间隔 96
        RectTransform buttons = NewRect(column, "MenuButtons");
        Place(buttons, o, 184f, 424f, 492f, 5 * 84f + 4 * 12f);
        VerticalLayoutGroup layout = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        Vector2 bo = new Vector2(184f, 424f);
        string[] names = { "btnContinue", "btnNewGame", "btnPractice", "btnSettings", "btnQuit" };
        string[] labels = { "继续游戏", "新的旅程", "练习场", "设置", "退出游戏" };
        Button first = null;
        for (int i = 0; i < names.Length; i++)
        {
            Button b = NewButton(buttons, bo, names[i], labels[i], 190f, 430f + i * 96f, 480f, 72f, 32f, false);
            if (i == 0)
                first = b;
        }

        // 选中标记：按钮左侧 20 像素处的青色菱形。先放在“继续游戏”上，由面板脚本移到当前选中的按钮（不需要可以删掉）
        if (first != null)
        {
            Image mark = NewImage(first.transform, "SelectMark", null, Cyan);
            RectTransform m = mark.rectTransform;
            m.anchorMin = m.anchorMax = new Vector2(0f, 0.5f);
            m.pivot = new Vector2(0.5f, 0.5f);
            m.anchoredPosition = new Vector2(-14f, 0f);
            m.sizeDelta = new Vector2(17f, 17f);
            m.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        TextMeshProUGUI version = NewText(t, "txtVersion", "v0.1 作品演示版", 22f, TextSoft, false, TextAlignmentOptions.Left);
        RectTransform v = version.rectTransform;
        v.anchorMin = v.anchorMax = new Vector2(0f, 0f);
        v.pivot = new Vector2(0f, 0.5f);
        v.anchoredPosition = new Vector2(150f, 1080f - 1018f);
        v.sizeDelta = new Vector2(400f, 32f);
        return root;
    }

    // ───────────────────────────── ESC 暂停菜单 ─────────────────────────────

    private static GameObject BuildPausePanel()
    {
        GameObject root = NewPanelRoot("PausePanel");
        NewMask(root.transform);
        RectTransform window = NewWindow(root.transform, 680f, 190f, 560f, 690f, "暂停", false, out Vector2 o);
        string[] names = { "btnResume", "btnControls", "btnSettings", "btnBackToTitle", "btnQuit" };
        string[] labels = { "继续游戏", "操作说明", "设置", "返回标题", "退出游戏" };
        for (int i = 0; i < names.Length; i++)
            NewButton(window, o, names[i], labels[i], 760f, 300f + i * 100f, 400f, 72f, 32f, false);
        NewDivider(window, o, "Divider", 960f, 812f, 300f);
        TextMeshProUGUI hint = NewText(window, "txtHint", "Esc 返回游戏", 24f, TextSoft, false, TextAlignmentOptions.Center);
        Place(hint.rectTransform, o, 810f, 830f, 300f, 36f);
        return root;
    }

    // ───────────────────────────── 操作说明 ─────────────────────────────

    private struct KeyRow
    {
        public string row;
        public string[] keys;   // 按键文字；"Mouse" / "MouseLeft" 表示鼠标图标
        public string desc;
    }

    private static GameObject BuildControlsPanel()
    {
        GameObject root = NewPanelRoot("ControlsPanel");
        NewMask(root.transform);
        RectTransform window = NewWindow(root.transform, 360f, 160f, 1200f, 760f, "操作说明", true, out Vector2 o);

        // 按键只写工程里实际生效的输入（设计说明第 3 节）
        KeyRow[] rows =
        {
            new KeyRow { row = "RowMove", keys = new[] { "W", "A", "S", "D" }, desc = "移动" },
            new KeyRow { row = "RowLook", keys = new[] { "Mouse" }, desc = "转动视角" },
            // 思源黑体的“·”本身就占一个字宽，两边不再加空格
            new KeyRow { row = "RowAttack", keys = new[] { "MouseLeft" }, desc = "普通攻击·连按打出三段连击" },
            new KeyRow { row = "RowDash", keys = new[] { "Shift" }, desc = "冲刺·冲刺期间不会受伤" },
            new KeyRow { row = "RowInteract", keys = new[] { "F" }, desc = "交谈 / 互动" },
            new KeyRow { row = "RowCursor", keys = new[] { "Alt" }, desc = "按住显示鼠标，可点击任务、背包、强化按钮" },
            new KeyRow { row = "RowPause", keys = new[] { "Esc" }, desc = "打开或关闭暂停菜单" },
        };

        RectTransform list = NewRect(window, "KeyList");
        Vector2 lo = new Vector2(470f, 260f);
        Place(list, o, 470f, 260f, 1000f, 6 * 88f + 64f);
        for (int i = 0; i < rows.Length; i++)
        {
            float y = 260f + i * 88f;
            RectTransform row = NewRect(list, rows[i].row);
            Place(row, lo, 470f, y, 1000f, 64f);
            Vector2 ro = new Vector2(470f, y);
            RectTransform keys = NewRect(row, "Keys");
            Place(keys, ro, 470f, y, 300f, 64f);
            float x = 470f;
            foreach (string k in rows[i].keys)
            {
                bool mouse = k.StartsWith("Mouse");
                float w = (!mouse && k.Length <= 1) ? 64f : 118f;
                Sprite icon = mouse ? Art(k == "MouseLeft" ? "HUD/Mouse_Left" : "HUD/Mouse_Plain") : null;
                NewKey(keys, ro, "Key" + k, mouse ? null : k, icon, x, y, w);
                x += w + 12f;
            }
            TextMeshProUGUI desc = NewText(row, "txtDesc", rows[i].desc, 28f, TextMain, false, TextAlignmentOptions.Left);
            Place(desc.rectTransform, ro, 800f, y, 660f, 64f);
        }
        return root;
    }

    // ───────────────────────────── 设置 ─────────────────────────────

    private static GameObject BuildSettingPanel()
    {
        GameObject root = NewPanelRoot("SettingPanel");
        NewMask(root.transform);
        RectTransform window = NewWindow(root.transform, 410f, 160f, 1100f, 760f, "设置", true, out Vector2 o);

        // 左侧分页：ToggleGroup 保证同时只选中一页。切换页面、选中页文字变青色要在面板脚本里做
        RectTransform tabs = NewRect(window, "Tabs");
        Vector2 to = new Vector2(460f, 250f);
        Place(tabs, o, 460f, 250f, 240f, 3 * 72f + 2 * 24f);
        ToggleGroup group = tabs.gameObject.AddComponent<ToggleGroup>();
        group.allowSwitchOff = false;
        NewTab(tabs, to, "tglTabDisplay", "画面", Art("Icons/System/Sys_Display"), 250f, true, group);
        NewTab(tabs, to, "tglTabCamera", "镜头", Art("Icons/System/Sys_Camera"), 346f, false, group);
        NewTab(tabs, to, "tglTabAudio", "声音", Art("Icons/System/Sys_Sound"), 442f, false, group);

        Image line = NewImage(window, "VerticalLine", null, GoldLine);
        Place(line.rectTransform, o, 729f, 250f, 2f, 570f);

        // 画面：显示模式（打开 = 全屏）、分辨率、垂直同步
        RectTransform page = NewPage(window, o, "PageDisplay");
        Vector2 po = new Vector2(770f, 250f);
        NewSwitch(NewRow(page, po, "RowWindowMode", "显示模式", 0, out Vector2 r0), r0, "tglFullScreen", 1310f, r0.y + 22f, true);
        NewDropdown(NewRow(page, po, "RowResolution", "分辨率", 1, out Vector2 r1), r1, "ddResolution", 1180f, r1.y + 16f);
        NewSwitch(NewRow(page, po, "RowVSync", "垂直同步", 2, out Vector2 r2), r2, "tglVSync", 1310f, r2.y + 22f, true);

        // 镜头：鼠标灵敏度、Y 轴反转
        page = NewPage(window, o, "PageCamera");
        NewSlider(NewRow(page, po, "RowSensitivity", "鼠标灵敏度", 0, out Vector2 c0), c0, "sldSensitivity", 1150f, c0.y + 24f, 0.5f);
        NewSwitch(NewRow(page, po, "RowInvertY", "Y 轴反转", 1, out Vector2 c1), c1, "tglInvertY", 1310f, c1.y + 22f, false);
        page.gameObject.SetActive(false);

        // 声音：主音量。音效做好之前灰显、不可操作
        page = NewPage(window, o, "PageAudio");
        RectTransform volumeRow = NewRow(page, po, "RowMasterVolume", "主音量", 0, out Vector2 a0);
        Slider volume = NewSlider(volumeRow, a0, "sldMasterVolume", 1150f, a0.y + 24f, 0.8f);
        volume.interactable = false;
        CanvasGroup grey = volumeRow.gameObject.AddComponent<CanvasGroup>();
        grey.alpha = 0.45f;
        grey.interactable = false;
        page.gameObject.SetActive(false);

        NewButton(window, o, "btnReset", "恢复默认", 820f, 830f, 260f, 64f, 30f, false);
        NewButton(window, o, "btnApply", "应用", 1150f, 830f, 260f, 64f, 30f, true);
        return root;
    }

    // ───────────────────────────── 确认框 ─────────────────────────────
    // 设计说明里“新的旅程”“返回标题”“退出游戏”都要先确认。没有效果图，样式沿用暂停窗口；提示文字由面板脚本填。

    private static GameObject BuildConfirmPanel()
    {
        GameObject root = NewPanelRoot("ConfirmPanel");
        NewMask(root.transform);
        RectTransform window = NewWindow(root.transform, 640f, 380f, 640f, 360f, "提示", false, out Vector2 o);
        TextMeshProUGUI message = NewText(window, "txtMessage", "开始新的旅程？\n当前存档会被清空", 30f, TextMain, false, TextAlignmentOptions.Center);
        message.textWrappingMode = TextWrappingModes.Normal;
        message.lineSpacing = 12f;
        Place(message.rectTransform, o, 690f, 440f, 540f, 150f);
        NewButton(window, o, "btnCancel", "取消", 690f, 640f, 250f, 64f, 30f, false);
        NewButton(window, o, "btnConfirm", "确定", 980f, 640f, 250f, 64f, 30f, true);
        return root;
    }

    // ───────────────────────────── 加载界面 ─────────────────────────────
    // 12-01 加：切换场景时盖在常驻 Canvas 上的加载面板。面板脚本由用户编写，可以拖的引用：
    //   Background（Image）：背景图，默认钟室 Loading_BellChamber（12-01 用户选定），备选旧桥 Loading_OldBridge，可由脚本换图
    //   Bottom/ProgressBar/imgProgress（Image，Filled 水平）：进度，写 fillAmount（0～1）
    //   Bottom/txtProgress：百分比；Bottom/txtTip：提示文字；Bottom/txtLoading：“正在加载”
    //   Bottom/Spinner：转圈图标，由脚本旋转（加载时 timeScale 可能是 0，要用 unscaledDeltaTime），不需要可以删掉
    // 内容放在锚在屏幕底部的 Bottom 里：提示锚左，进度文字和转圈锚右，进度条水平拉伸，屏幕比例变化时贴着底边和两侧。

    // Bottom 区域上沿在 1920×1080 画面里的 y
    private const float LoadingBottomTop = 880f;

    private static GameObject BuildLoadingPanel()
    {
        GameObject root = NewPanelRoot("LoadingPanel");
        Transform t = root.transform;

        // 背景铺满屏幕，按原图比例裁切，不拉伸；同时挡住下面面板的点击
        Sprite art = Art("Background/Loading_BellChamber");
        Image bg = NewImage(t, "Background", art, Color.white);
        bg.raycastTarget = true;
        Stretch(bg.rectTransform);
        if (art != null)
        {
            AspectRatioFitter fitter = bg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.rect.width / art.rect.height;
        }

        // 底部渐变压暗：下沿约 92% 不透明，往上 460 像素减到 0（两张加载图下半部分都偏亮）
        Image shade = NewImage(t, "BottomShade", Art("Background/BottomShade"), ShadeColor);
        RectTransform sr = shade.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(1f, 0f);
        sr.pivot = new Vector2(0.5f, 0f);
        sr.anchoredPosition = Vector2.zero;
        sr.sizeDelta = new Vector2(0f, 460f);

        RectTransform bottom = NewRect(t, "Bottom");
        bottom.anchorMin = new Vector2(0f, 0f);
        bottom.anchorMax = new Vector2(1f, 0f);
        bottom.pivot = new Vector2(0.5f, 0f);
        bottom.anchoredPosition = Vector2.zero;
        bottom.sizeDelta = new Vector2(0f, 1080f - LoadingBottomTop);
        Vector2 o = new Vector2(0f, LoadingBottomTop);

        // 左侧：青色菱形 +“提示”+ 一句提示（最多两行）。默认文字是已实现的闪避无敌，由脚本换成其他提示
        Image mark = NewImage(bottom, "TipMark", null, Cyan);
        Place(mark.rectTransform, o, 152f, 891f, 12f, 12f);
        mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        TextMeshProUGUI tipTitle = NewText(bottom, "TipTitle", "提示", 26f, Gold, true, TextAlignmentOptions.Left);
        Place(tipTitle.rectTransform, o, 176f, 880f, 200f, 34f);
        TextMeshProUGUI tip = NewText(bottom, "txtTip", "冲刺闪避的过程中不会受到伤害，看准敌人出招的时机再闪开。", 28f, TextMain, false, TextAlignmentOptions.TopLeft);
        tip.textWrappingMode = TextWrappingModes.Normal;
        Place(tip.rectTransform, o, 150f, 922f, 1200f, 68f);

        // 进度条：左距 150、右距 280，竖直中心 y = 1000。底下 2 像素的浅色细线，上面是带柔光的青色填充，两端金色小菱形
        RectTransform bar = NewRect(bottom, "ProgressBar");
        bar.anchorMin = new Vector2(0f, 1f);
        bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(0.5f, 0.5f);
        bar.anchoredPosition = new Vector2((150f - 280f) / 2f, -(1000f - LoadingBottomTop));
        bar.sizeDelta = new Vector2(-(150f + 280f), 16f);

        Image track = NewImage(bar, "Track", null, BarTrack);
        RectTransform tr = track.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.5f);
        tr.anchorMax = new Vector2(1f, 0.5f);
        tr.pivot = new Vector2(0.5f, 0.5f);
        tr.anchoredPosition = Vector2.zero;
        tr.sizeDelta = new Vector2(0f, 2f);

        Image fill = NewImage(bar, "imgProgress", Art("Controls/Bar_Glow"), Cyan);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 0f;
        Stretch(fill.rectTransform);

        foreach (bool right in new[] { false, true })
        {
            Image end = NewImage(bar, right ? "EndMarkRight" : "EndMarkLeft", null, Gold);
            RectTransform er = end.rectTransform;
            er.anchorMin = er.anchorMax = new Vector2(right ? 1f : 0f, 0.5f);
            er.pivot = new Vector2(0.5f, 0.5f);
            er.anchoredPosition = Vector2.zero;
            er.sizeDelta = new Vector2(9f, 9f);
            er.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // 右侧：进度条右边的百分比（左对齐，数字变长往右伸），上方“正在加载”+ 转圈
        TextMeshProUGUI progress = NewText(bottom, "txtProgress", "0%", 30f, Cyan, true, TextAlignmentOptions.Left);
        PlaceFromRight(progress.rectTransform, new Vector2(0f, 0.5f), 1668f, 1000f, 120f, 40f);
        Image spinner = NewImage(bottom, "Spinner", Art("Controls/Icon_Ring"), Cyan);
        PlaceFromRight(spinner.rectTransform, new Vector2(0.5f, 0.5f), 1748f, 930f, 44f, 44f);
        TextMeshProUGUI loading = NewText(bottom, "txtLoading", "正在加载", 26f, TextSoft, false, TextAlignmentOptions.Right);
        PlaceFromRight(loading.rectTransform, new Vector2(1f, 0.5f), 1714f, 930f, 240f, 36f);
        return root;
    }

    // ───────────────────────────── 死亡界面 ─────────────────────────────
    // 12-01 加：玩家死亡、死亡动画播完后由 GameFlow 的 Dead 状态打开。面板脚本（DeathPanel）由用户编写，可以拖的引用：
    //   Content/btnRetry（重新挑战，主操作）、Content/btnBackToTitle（返回标题）
    //   Content/Banner/txtTitle、Content/txtMessage：标题和说明文字，可由脚本改
    // 全屏遮罩同时挡住下面 GamePanel 的点击：死亡时光标是显示的，避免点到背包等按钮。内容整体居中。

    private static GameObject BuildDeathPanel()
    {
        GameObject root = NewPanelRoot("DeathPanel");
        NewMask(root.transform);

        RectTransform content = NewRect(root.transform, "Content");
        PlaceCentered(content, 480f, 340f, 960f, 360f);
        Vector2 o = new Vector2(480f, 340f);

        // 标题底板用 HUD 的提示条 Notify_Plate（1024×144，上下各有一道金色饰线，中间深色底约占 62% 高），按原图比例显示
        Image banner = NewImage(content, "Banner", Art("HUD/Notify_Plate"), Color.white);
        banner.preserveAspect = true;
        Place(banner.rectTransform, o, 480f, 362f, 960f, 135f);
        TextMeshProUGUI title = NewText(banner.transform, "txtTitle", "你倒下了", 56f, TextMain, true, TextAlignmentOptions.Center);
        title.characterSpacing = 16f;
        Stretch(title.rectTransform);

        TextMeshProUGUI message = NewText(content, "txtMessage", "回到出生点重新挑战，或返回标题", 28f, TextSoft, false, TextAlignmentOptions.Center);
        Place(message.rectTransform, o, 480f, 520f, 960f, 40f);

        // 两个按钮左右排列，以屏幕中线对称；“重新挑战”是主操作，常态用发光底图、文字青色（和确认框的“确定”一致）
        NewButton(content, o, "btnRetry", "重新挑战", 620f, 610f, 300f, 72f, 32f, true);
        NewButton(content, o, "btnBackToTitle", "返回标题", 1000f, 610f, 300f, 72f, 32f, false);
        return root;
    }

    // 锚在 Bottom 右上角：(x, cy) 是轴心在 1920×1080 画面上的位置，屏幕变宽时跟着右边走
    private static void PlaceFromRight(RectTransform rt, Vector2 pivot, float x, float cy, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = pivot;
        rt.anchoredPosition = new Vector2(x - 1920f, -(cy - LoadingBottomTop));
        rt.sizeDelta = new Vector2(w, h);
    }

    // 预览用：进度设成 62%，可选换背景图；只改预览场景里的实例，不改预制件
    private static void SetLoadingPreview(GameObject panel, string bgArt)
    {
        Transform bottom = panel.transform.Find("Bottom");
        bottom.Find("ProgressBar/imgProgress").GetComponent<Image>().fillAmount = 0.62f;
        bottom.Find("txtProgress").GetComponent<TMP_Text>().text = "62%";
        if (bgArt == null)
            return;
        Sprite sprite = Art(bgArt);
        Image bg = panel.transform.Find("Background").GetComponent<Image>();
        bg.sprite = sprite;
        if (sprite != null)
            bg.GetComponent<AspectRatioFitter>().aspectRatio = sprite.rect.width / sprite.rect.height;
    }

    // ───────────────────────────── 组件 ─────────────────────────────

    // 面板根节点铺满全屏，带 CanvasGroup（BasePanel 的淡入淡出要用）
    private static GameObject NewPanelRoot(string name)
    {
        GameObject root = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        Stretch((RectTransform)root.transform);
        return root;
    }

    // 全屏半透明遮罩，同时挡住下面的点击
    private static void NewMask(Transform parent)
    {
        Image mask = NewImage(parent, "Mask", null, MaskColor);
        mask.raycastTarget = true;
        Stretch(mask.rectTransform);
    }

    // 居中窗口 + 压在上边框的标题条（420×76）+ 可选的右上角关闭按钮。origin 返回窗口左上角的屏幕坐标，子物体都按屏幕坐标摆放
    private static RectTransform NewWindow(Transform parent, float x, float y, float w, float h, string title, bool close, out Vector2 origin)
    {
        Image win = NewImage(parent, "Window", Frame("Window"), Color.white);
        win.type = Image.Type.Sliced;
        win.pixelsPerUnitMultiplier = WindowPpu;
        win.raycastTarget = true;
        // 子物体按金边的位置 (x, y) 摆放；窗口图片本身向外扩出透明边
        float m = FrameMargin / WindowPpu;
        PlaceCentered(win.rectTransform, x - m, y - m, w + 2f * m, h + 2f * m);
        origin = new Vector2(x - m, y - m);

        Image banner = NewImage(win.transform, "TitleBanner", Frame("Title_Banner"), Color.white);
        banner.type = Image.Type.Sliced;
        // 倍数取“原图金边高 ÷ 显示高”，竖直方向整体等比缩小，两端斜边不会折成两段
        if (banner.sprite != null)
            banner.pixelsPerUnitMultiplier = (banner.sprite.rect.height - 2f * FrameMargin) / 76f;
        PlaceFrame(banner, origin, x + w / 2f - 210f, y - 38f, 420f, 76f);
        TextMeshProUGUI text = NewText(banner.transform, "txtTitle", title, 36f, TextMain, true, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);

        if (close)
            NewCloseButton(win.transform, origin, x + w - 70f, y + 22f);
        return win.rectTransform;
    }

    // 斜切按钮：Button_Normal，Sprite Swap（高亮 Button_Highlighted、按下 Button_Pressed，选中态不换图，和其他面板一致）。
    // primary（“应用”“确定”）常态就用发光底图、文字青色，表示主操作。
    private static Button NewButton(Transform parent, Vector2 origin, string name, string label, float x, float y, float w, float h, float fontSize, bool primary)
    {
        Image img = NewImage(parent, name, Frame(primary ? "Button_Highlighted" : "Button_Normal"), Color.white);
        img.type = Image.Type.Sliced;
        img.raycastTarget = true;
        // 倍数取“原图金边高 ÷ 按钮高”（72 高为 1.0、64 高为 1.125），两端斜角等比缩小，斜边保持直线
        if (img.sprite != null)
            img.pixelsPerUnitMultiplier = (img.sprite.rect.height - 2f * FrameMargin) / h;
        PlaceFrame(img, origin, x, y, w, h);
        Button btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.SpriteSwap;
        btn.spriteState = new SpriteState { highlightedSprite = Frame("Button_Highlighted"), pressedSprite = Frame("Button_Pressed") };
        TextMeshProUGUI text = NewText(img.transform, "Text", label, fontSize, primary ? Cyan : TextMain, true, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return btn;
    }

    // 关闭按钮：Button_Close 圆形图，原图四周有约 9 像素透明边，图片放大到 56 让可见的圆约 48（和效果图一致）
    private static Button NewCloseButton(Transform parent, Vector2 origin, float x, float y)
    {
        Image img = NewImage(parent, "btnClose", Frame("Button_Close"), Color.white);
        img.preserveAspect = true;
        img.raycastTarget = true;
        Place(img.rectTransform, origin, x - 4f, y - 4f, 56f, 56f);
        Button btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        SetTint(btn);
        return btn;
    }

    // 分隔线：Divider 原图 396×36，按宽度等比缩放
    private static Image NewDivider(Transform parent, Vector2 origin, string name, float cx, float cy, float w)
    {
        Image d = NewImage(parent, name, Frame("Divider"), Color.white);
        d.preserveAspect = true;
        float h = w * 36f / 396f;
        Place(d.rectTransform, origin, cx - w / 2f, cy - h / 2f, w, h);
        return d;
    }

    // 按键框：Key_Frame 九宫格。图片四周向外扩出发光的宽度，让金边落在 (x, y, w, 64) 上
    private static void NewKey(Transform parent, Vector2 origin, string name, string label, Sprite icon, float x, float y, float w)
    {
        Image frame = NewImage(parent, name, Art("HUD/Key_Frame"), Color.white);
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = KeyPpu;
        float pad = KeyGlow / KeyPpu;
        Place(frame.rectTransform, origin, x - pad, y - pad, w + 2f * pad, 64f + 2f * pad);
        if (label != null)
        {
            TextMeshProUGUI text = NewText(frame.transform, "Text", label, 28f, TextMain, true, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
        }
        if (icon != null)
        {
            Image ic = NewImage(frame.transform, "Icon", icon, Color.white);
            ic.preserveAspect = true;
            Center(ic.rectTransform, 0f, 0f, 34f, 52f);
        }
    }

    // 设置页的分页按钮：Slot_Normal 底，选中时叠一层发光的 Slot_Selected（Toggle 的 graphic）；左侧金色圆环里放图标
    private static void NewTab(Transform parent, Vector2 origin, string name, string label, Sprite icon, float y, bool isOn, ToggleGroup group)
    {
        const float x = 460f;
        Image bg = NewImage(parent, name, Frame("Slot_Normal"), Color.white);
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = TabPpu;
        bg.raycastTarget = true;
        PlaceFrame(bg, origin, x, y, 240f, 72f);
        float m = FrameMargin / TabPpu;
        Vector2 o = new Vector2(x - m, y - m);
        Image selected = NewImage(bg.transform, "Selected", Frame("Slot_Selected"), Color.white);
        selected.type = Image.Type.Sliced;
        selected.pixelsPerUnitMultiplier = TabPpu;
        Stretch(selected.rectTransform);
        Image ring = NewImage(bg.transform, "IconRing", Art("Controls/Icon_Ring"), Gold);
        Place(ring.rectTransform, o, 474f, y + 14f, 44f, 44f);
        Image ic = NewImage(bg.transform, "Icon", icon, TextMain);
        ic.preserveAspect = true;
        Place(ic.rectTransform, o, 482f, y + 22f, 28f, 28f);
        // 默认选中的“画面”文字设成青色，和效果图一致；切换后的颜色由面板脚本改
        TextMeshProUGUI text = NewText(bg.transform, "Text", label, 30f, isOn ? Cyan : TextMain, true, TextAlignmentOptions.Left);
        Place(text.rectTransform, o, 540f, y, 150f, 72f);

        Toggle toggle = bg.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = bg;
        toggle.graphic = selected;
        toggle.toggleTransition = Toggle.ToggleTransition.Fade;
        SetTint(toggle);
        toggle.isOn = isOn;
        toggle.group = group;
    }

    private static RectTransform NewPage(Transform parent, Vector2 origin, string name)
    {
        RectTransform page = NewRect(parent, name);
        Place(page, origin, 770f, 250f, 680f, 560f);
        return page;
    }

    // 选项行：Slot_Normal 细边框底 680×76，左侧选项名。rowOrigin 返回这一行左上角的屏幕坐标
    private static RectTransform NewRow(Transform parent, Vector2 origin, string name, string label, int index, out Vector2 rowOrigin)
    {
        float y = 260f + index * 100f;
        Image bg = NewImage(parent, name, Frame("Slot_Normal"), Color.white);
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = RowPpu;
        PlaceFrame(bg, origin, 770f, y, 680f, 76f);
        float m = FrameMargin / RowPpu;
        rowOrigin = new Vector2(770f - m, y - m);
        TextMeshProUGUI text = NewText(bg.transform, "txtLabel", label, 28f, TextMain, false, TextAlignmentOptions.Left);
        Place(text.rectTransform, rowOrigin, 800f, y, 300f, 76f);
        return bg.rectTransform;
    }

    // 开关 100×32：底图是关闭态（深色轨道、圆钮在左），Toggle 的 graphic 是叠在上面的打开态（青色轨道、圆钮在右），打开时盖住底图
    private static Toggle NewSwitch(Transform parent, Vector2 origin, string name, float x, float y, bool isOn)
    {
        Image off = NewImage(parent, name, Art("Controls/Toggle_Off"), Color.white);
        off.raycastTarget = true;
        Place(off.rectTransform, origin, x, y, 100f, 32f);
        Image on = NewImage(off.transform, "On", Art("Controls/Toggle_On"), Color.white);
        Stretch(on.rectTransform);
        Toggle toggle = off.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = off;
        toggle.graphic = on;
        toggle.transition = Selectable.Transition.None;
        toggle.toggleTransition = Toggle.ToggleTransition.Fade;
        toggle.isOn = isOn;
        return toggle;
    }

    // 下拉框 240×44：用 TMP 默认结构生成，再换成细金边底、金色箭头；选项先放三个常见分辨率，实际列表由面板脚本填
    private static void NewDropdown(Transform parent, Vector2 origin, string name, float x, float y)
    {
        GameObject go = TMP_DefaultControls.CreateDropdown(TmpResources());
        go.name = name;
        go.transform.SetParent(parent, false);
        Image bg = go.GetComponent<Image>();
        SetSliced(bg, Frame("Slot_Normal"), DropdownPpu, Color.white);
        PlaceFrame(bg, origin, x, y, 240f, 44f);
        TMP_Dropdown dropdown = go.GetComponent<TMP_Dropdown>();
        SetTint(dropdown);
        dropdown.options.Clear();
        foreach (string option in new[] { "1920 × 1080", "1600 × 900", "1280 × 720" })
            dropdown.options.Add(new TMP_Dropdown.OptionData { text = option });
        dropdown.value = 0;

        StyleText(dropdown.captionText, 24f, TextMain, TextAlignmentOptions.Center);
        RectTransform caption = dropdown.captionText.rectTransform;
        caption.offsetMin = new Vector2(12f, 4f);
        caption.offsetMax = new Vector2(-44f, -4f);
        dropdown.RefreshShownValue();

        Image arrow = go.transform.Find("Arrow").GetComponent<Image>();
        arrow.sprite = Art("Controls/Dropdown_Arrow");
        arrow.color = Gold;
        arrow.rectTransform.sizeDelta = new Vector2(20f, 12f);
        arrow.rectTransform.anchoredPosition = new Vector2(-28f, 0f);

        // 展开后的列表
        RectTransform template = (RectTransform)go.transform.Find("Template");
        SetSliced(template.GetComponent<Image>(), Frame("Slot_Normal"), DropdownPpu, Color.white);
        template.sizeDelta = new Vector2(0f, 3 * 40f + 12f);
        RectTransform viewport = (RectTransform)template.Find("Viewport");
        viewport.offsetMin = new Vector2(6f, 6f);
        viewport.offsetMax = new Vector2(-24f, -6f);
        RectTransform item = (RectTransform)template.Find("Viewport/Content/Item");
        item.sizeDelta = new Vector2(0f, 40f);
        ((RectTransform)template.Find("Viewport/Content")).sizeDelta = new Vector2(0f, 40f);
        Toggle itemToggle = item.GetComponent<Toggle>();
        Image itemBg = item.Find("Item Background").GetComponent<Image>();
        itemBg.color = Color.white;
        ColorBlock colors = itemToggle.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0f);
        colors.highlightedColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f);
        colors.pressedColor = new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f);
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1f;
        itemToggle.colors = colors;
        item.Find("Item Checkmark").GetComponent<Image>().color = Cyan;
        StyleText(item.Find("Item Label").GetComponent<TMP_Text>(), 22f, TextMain, TextAlignmentOptions.Left);
        Transform scrollbar = template.Find("Scrollbar");
        scrollbar.GetComponent<Image>().color = new Color32(0x0B, 0x10, 0x1C, 0x99);
        scrollbar.Find("Sliding Area/Handle").GetComponent<Image>().color = new Color(Gold.r, Gold.g, Gold.b, 0.8f);
    }

    // 滑条 260×28：深色轨道 14 高，青色填充，白色圆钮 28。填充区左缩 7、右缩 21，填充宽 14，让填充正好停在圆钮中心
    private static Slider NewSlider(Transform parent, Vector2 origin, string name, float x, float y, float value)
    {
        GameObject go = DefaultControls.CreateSlider(UguiResources());
        go.name = name;
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, origin, x, y, 260f, 28f);
        Sprite track = Art("Controls/Slider_Track");
        float trackPpu = track != null ? track.rect.height / 14f : 1f;
        SetSliced(go.transform.Find("Background").GetComponent<Image>(), track, trackPpu, TrackOff);
        RectTransform fillArea = (RectTransform)go.transform.Find("Fill Area");
        fillArea.anchoredPosition = new Vector2(-7f, 0f);
        fillArea.sizeDelta = new Vector2(-28f, 0f);
        Image fill = fillArea.Find("Fill").GetComponent<Image>();
        SetSliced(fill, track, trackPpu, SwitchCyan);
        fill.rectTransform.sizeDelta = new Vector2(14f, 0f);
        RectTransform handleArea = (RectTransform)go.transform.Find("Handle Slide Area");
        handleArea.anchoredPosition = Vector2.zero;
        handleArea.sizeDelta = new Vector2(-28f, 0f);
        Image handle = handleArea.Find("Handle").GetComponent<Image>();
        handle.sprite = Art("Controls/Slider_Handle");
        handle.color = Color.white;
        handle.rectTransform.sizeDelta = new Vector2(28f, 0f);
        Slider slider = go.GetComponent<Slider>();
        SetTint(slider);
        slider.value = value;
        return slider;
    }

    // ───────────────────────────── 素材导入 ─────────────────────────────
    // 补充素材由 Claude Code 用 Pillow 绘制或处理后放进 ArtRes/UI，这里按同类素材的导入设置统一配置（可重复执行）

    private static void ImportSprites()
    {
        TextureImporter frameRef = GetImporter(ArtDir + "Frames/Button_Normal.png");
        TextureImporter iconRef = GetImporter(ArtDir + "Icons/System/Sys_Sound.png");
        TextureImporter hudRef = GetImporter(ArtDir + "HUD/Mouse_Left.png");
        ImportLike("HUD/Mouse_Plain.png", hudRef, Vector4.zero, false);
        ImportLike("Icons/System/Sys_Display.png", iconRef, Vector4.zero, false);
        ImportLike("Icons/System/Sys_Camera.png", iconRef, Vector4.zero, false);
        foreach (string n in new[] { "Toggle_On", "Toggle_Off", "Slider_Handle", "Dropdown_Arrow", "Icon_Ring" })
            ImportLike("Controls/" + n + ".png", frameRef, Vector4.zero, false);
        ImportLike("Controls/Slider_Track.png", frameRef, new Vector4(16f, 0f, 16f, 0f), false);
        ImportLike("Background/LeftShade.png", frameRef, Vector4.zero, false);
        ImportLike("Background/StartScreen_KeyArt.png", frameRef, Vector4.zero, true);
        ImportLoadingSprites();

        // Key_Frame 导入时没写九宫格；Shift、Alt、Esc 和鼠标几个宽按键要横向拉伸，补上四边 60
        TextureImporter key = GetImporter(ArtDir + "HUD/Key_Frame.png");
        if (key != null && key.spriteBorder != KeyBorder)
        {
            key.spriteBorder = KeyBorder;
            key.SaveAndReimport();
        }
    }

    // 加载界面：两张背景是 Codex 生图 B4-3 v1、B4-4 v1 原样复制；BottomShade、Bar_Glow 由 Claude Code 用 Pillow 绘制
    private static void ImportLoadingSprites()
    {
        TextureImporter frameRef = GetImporter(ArtDir + "Frames/Button_Normal.png");
        ImportLike("Background/BottomShade.png", frameRef, Vector4.zero, false);
        ImportLike("Controls/Bar_Glow.png", frameRef, Vector4.zero, false);
        ImportLike("Background/Loading_OldBridge.png", frameRef, Vector4.zero, true);
        ImportLike("Background/Loading_BellChamber.png", frameRef, Vector4.zero, true);
    }

    private static void ImportLike(string relPath, TextureImporter reference, Vector4 border, bool keyArt)
    {
        string path = ArtDir + relPath;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = GetImporter(path);
        if (importer == null || reference == null)
            return;
        TextureImporterSettings settings = new TextureImporterSettings();
        reference.ReadTextureSettings(settings);
        importer.SetTextureSettings(settings);
        TextureImporterPlatformSettings platform = reference.GetDefaultPlatformTextureSettings();
        if (keyArt)
            platform.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SetPlatformTextureSettings(platform);
        importer.spriteBorder = border;
        importer.SaveAndReimport();
    }

    private static TextureImporter GetImporter(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            Error("找不到贴图：" + path);
        return importer;
    }

    // ───────────────────────────── 通用 ─────────────────────────────

    private static void LoadFont()
    {
        // 11-30 起界面统一用思源黑体（FontSwapTool 生成），没有时退回 TMP 默认字体
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontSwapTool.MainFontPath);
        if (font == null)
            font = TMP_Settings.defaultFontAsset;
        if (font == null)
            Error("没有找到中文字体");
    }

    private static RectTransform NewRect(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, Color color, bool bold, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        t.text = text;
        StyleText(t, size, color, align);
        // 标题和按钮直接设 Bold，字体资源的字重表里接了思源黑体 Bold
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        return t;
    }

    private static void StyleText(TMP_Text t, float size, Color color, TextAlignmentOptions align)
    {
        if (font != null)
            t.font = font;
        t.fontSize = size;
        t.enableAutoSizing = false;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
    }

    private static void SetSliced(Image img, Sprite sprite, float ppu, Color color)
    {
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppu;
        img.color = color;
    }

    // 悬停变亮、按下变暗；选中态和常态相同，避免点过以后一直亮着
    private static void SetTint(Selectable s)
    {
        ColorBlock c = s.colors;
        c.normalColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        c.highlightedColor = Color.white;
        c.pressedColor = new Color(0.68f, 0.68f, 0.68f, 1f);
        c.selectedColor = c.normalColor;
        c.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
        c.colorMultiplier = 1f;
        c.fadeDuration = 0.08f;
        s.colors = c;
    }

    private static TMP_DefaultControls.Resources TmpResources()
    {
        return new TMP_DefaultControls.Resources
        {
            standard = Builtin("UI/Skin/UISprite.psd"),
            background = Builtin("UI/Skin/Background.psd"),
            inputField = Builtin("UI/Skin/InputFieldBackground.psd"),
            knob = Builtin("UI/Skin/Knob.psd"),
            checkmark = Builtin("UI/Skin/Checkmark.psd"),
            dropdown = Builtin("UI/Skin/DropdownArrow.psd"),
            mask = Builtin("UI/Skin/UIMask.psd"),
        };
    }

    private static DefaultControls.Resources UguiResources()
    {
        return new DefaultControls.Resources
        {
            standard = Builtin("UI/Skin/UISprite.psd"),
            background = Builtin("UI/Skin/Background.psd"),
            inputField = Builtin("UI/Skin/InputFieldBackground.psd"),
            knob = Builtin("UI/Skin/Knob.psd"),
            checkmark = Builtin("UI/Skin/Checkmark.psd"),
            dropdown = Builtin("UI/Skin/DropdownArrow.psd"),
            mask = Builtin("UI/Skin/UIMask.psd"),
        };
    }

    private static Sprite Builtin(string path)
    {
        return AssetDatabase.GetBuiltinExtraResource<Sprite>(path);
    }

    private static void SetLayer(Transform t)
    {
        t.gameObject.layer = UILayer;
        foreach (Transform child in t)
            SetLayer(child);
    }

    // 按效果图的屏幕坐标摆放：x、y 是物体左上角在 1920×1080 画面上的位置，origin 是父物体左上角的屏幕坐标。
    // 锚点在父物体左上角，轴心在中间（缩放动画时从中心缩放）
    private static void Place(RectTransform rt, Vector2 origin, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x - origin.x + w / 2f, -(y - origin.y + h / 2f));
        rt.sizeDelta = new Vector2(w, h);
    }

    // 九宫格切图：图片向外扩出原图的透明边（换算成显示像素），让金边正好落在 (x, y, w, h) 上
    private static void PlaceFrame(Image img, Vector2 origin, float x, float y, float w, float h)
    {
        float m = FrameMargin / img.pixelsPerUnitMultiplier;
        Place(img.rectTransform, origin, x - m, y - m, w + 2f * m, h + 2f * m);
    }

    // 窗口锚在屏幕中心，屏幕比例变化时保持居中
    private static void PlaceCentered(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x + w / 2f - 960f, 540f - (y + h / 2f));
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void Center(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Sprite Frame(string name)
    {
        return Art("Frames/" + name);
    }

    private static Sprite Art(string relPath)
    {
        string path = ArtDir + relPath + ".png";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
            Error("找不到 Sprite：" + path);
        return sprite;
    }

    private static void Error(string message)
    {
        errorCount++;
        Debug.LogError("[MenuPanelSetup] " + message);
    }

    private static bool HasArg(string name)
    {
        foreach (string arg in System.Environment.GetCommandLineArgs())
        {
            if (arg == name)
                return true;
        }
        return false;
    }

    private static string GetArg(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
                return args[i + 1];
        }
        return null;
    }

    // ───────────────────────────── 预览 ─────────────────────────────
    // 在隐藏的预览场景里把每个面板渲染成 1920×1080 的图，不改动当前场景。
    // 除开始界面外，面板下面垫一张游戏画面（-previewBg），和效果图的条件一致。
    // report.txt 记录主要物体在画面上的位置（左上角 x、y，宽、高），以及放不下的文字。

    public static void RenderPreviews(string dir, string gameBgPath)
    {
        RenderPreviews(dir, gameBgPath, null);
    }

    // onlyPanel 不为空时只渲染这一个面板
    public static void RenderPreviews(string dir, string gameBgPath, string onlyPanel)
    {
        errorCount = 0;
        if (string.IsNullOrEmpty(dir))
        {
            Error("没有指定预览图目录");
            return;
        }
        Directory.CreateDirectory(dir);
        LoadFont();
        Texture2D gameBg = null;
        if (!string.IsNullOrEmpty(gameBgPath) && File.Exists(gameBgPath))
        {
            gameBg = new Texture2D(2, 2);
            gameBg.LoadImage(File.ReadAllBytes(gameBgPath));
        }
        List<string> report = new List<string>();
        foreach (string name in PanelNames)
        {
            if (onlyPanel != null && name != onlyPanel)
                continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + name + ".prefab");
            if (prefab == null)
            {
                Error("预制件不存在，先生成：" + name);
                continue;
            }
            // 加载界面自带全屏背景，不垫游戏画面；另出一张旧桥背景的版本对比
            if (name == "LoadingPanel")
            {
                RenderOne(prefab, null, Path.Combine(dir, "LoadingPanel.png"), report, p => SetLoadingPreview(p, null));
                RenderOne(prefab, null, Path.Combine(dir, "LoadingPanel_OldBridge.png"), report, p => SetLoadingPreview(p, "Background/Loading_OldBridge"));
                continue;
            }
            RenderOne(prefab, name == "BeginPanel" ? null : gameBg, Path.Combine(dir, name + ".png"), report, null);
            if (name == "SettingPanel")
            {
                RenderOne(prefab, gameBg, Path.Combine(dir, "SettingPanel_Camera.png"), report, p => ShowSettingsPage(p, "tglTabCamera", "PageCamera"));
                RenderOne(prefab, gameBg, Path.Combine(dir, "SettingPanel_Audio.png"), report, p => ShowSettingsPage(p, "tglTabAudio", "PageAudio"));
            }
        }
        File.WriteAllLines(Path.Combine(dir, "report.txt"), report);
        if (gameBg != null)
            Object.DestroyImmediate(gameBg);
        Debug.Log("[MenuPanelSetup] 预览已输出到 " + dir + "，错误 " + errorCount + " 个");
    }

    private static void ShowSettingsPage(GameObject panel, string tab, string page)
    {
        Transform window = panel.transform.Find("Window");
        foreach (string p in new[] { "PageDisplay", "PageCamera", "PageAudio" })
            window.Find(p).gameObject.SetActive(p == page);
        // 编辑模式下 ToggleGroup 不一定登记了各分页，逐个设置，不依赖分组联动
        foreach (Toggle t in window.Find("Tabs").GetComponentsInChildren<Toggle>(true))
            t.SetIsOnWithoutNotify(t.name == tab);
    }

    private static void RenderOne(GameObject prefab, Texture2D gameBg, string file, List<string> report, System.Action<GameObject> setup)
    {
        const int width = 1920, height = 1080;
        Scene scene = EditorSceneManager.NewPreviewScene();
        RenderTexture rtex = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        Camera cam = null;
        try
        {
            GameObject camGo = new GameObject("PreviewCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, scene);
            cam = camGo.GetComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.26f, 1f);
            cam.orthographic = true;
            cam.targetTexture = rtex;

            GameObject canvasGo = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(canvasGo, scene);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(width, height);
            scaler.matchWidthOrHeight = 0f;

            if (gameBg != null)
            {
                GameObject bgGo = new GameObject("GameView", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                bgGo.transform.SetParent(canvasGo.transform, false);
                bgGo.GetComponent<RawImage>().texture = gameBg;
                Stretch((RectTransform)bgGo.transform);
                AspectRatioFitter fitter = bgGo.GetComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = (float)gameBg.width / gameBg.height;
            }

            GameObject panel = (GameObject)Object.Instantiate(prefab, canvasGo.transform, false);
            panel.name = prefab.name;
            if (setup != null)
                setup(panel);
            // 编辑模式下 Toggle 不会自己刷新 graphic 的透明度，按 isOn 手动设一次
            foreach (Toggle toggle in panel.GetComponentsInChildren<Toggle>(true))
            {
                if (toggle.graphic != null)
                    toggle.graphic.canvasRenderer.SetAlpha(toggle.isOn ? 1f : 0f);
            }

            Canvas.ForceUpdateCanvases();
            foreach (LayoutGroup group in panel.GetComponentsInChildren<LayoutGroup>(false))
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
            // 重新启用一次，让 AspectRatioFitter 按画布尺寸重算背景图大小
            foreach (AspectRatioFitter fitter in canvasGo.GetComponentsInChildren<AspectRatioFitter>(false))
            {
                fitter.enabled = false;
                fitter.enabled = true;
            }
            Canvas.ForceUpdateCanvases();
            List<string> overflow = new List<string>();
            foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(false))
            {
                text.ForceMeshUpdate(true, true);
                if (text.isTextOverflowing || text.isTextTruncated)
                    overflow.Add(text.name + "「" + text.text + "」");
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rtex;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            report.Add("== " + Path.GetFileName(file) + "：" + (overflow.Count == 0 ? "文字都放得下" : "放不下：" + string.Join("，", overflow)));
            ReportRects(panel.transform, cam, height, report);
        }
        finally
        {
            if (cam != null)
                cam.targetTexture = null;
            rtex.Release();
            Object.DestroyImmediate(rtex);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static readonly string[] ReportPrefixes = { "Window", "TitleBanner", "Logo", "Divider", "btn", "tgl", "dd", "sld", "Key", "Row", "txt", "Tip", "ProgressBar", "Spinner", "Banner" };

    private static void ReportRects(Transform t, Camera cam, int height, List<string> report)
    {
        if (!t.gameObject.activeInHierarchy)
            return;
        foreach (string prefix in ReportPrefixes)
        {
            if (t.name.StartsWith(prefix) && t is RectTransform rt)
            {
                Vector3[] corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                Vector3 min = cam.WorldToScreenPoint(corners[0]);
                Vector3 max = cam.WorldToScreenPoint(corners[2]);
                report.Add(string.Format("{0}\t{1:F0}\t{2:F0}\t{3:F0}\t{4:F0}", GetPath(t), min.x, height - max.y, max.x - min.x, max.y - min.y));
                break;
            }
        }
        foreach (Transform child in t)
            ReportRects(child, cam, height, report);
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null && t.parent.GetComponent<Canvas>() == null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    // ───────────────────────────── 请求文件 ─────────────────────────────
    // 编辑器开着时不用切回 Unity：Claude Code 写 Temp/MenuUI.request，每秒检查一次，每行一条：
    //   build <面板名>                       只生成这一个面板（已存在时不覆盖）
    //   preview <面板名> <目录> [游戏画面底图]  只渲染这一个面板的预览（加载界面出默认钟室、备选旧桥两张）
    // 目录和底图路径里不能有空格。运行中或正在编译时等下一次再处理。结果写到 Logs/MenuUI/result.txt

    private const string RequestPath = "Temp/MenuUI.request";
    private const string ResultDir = "Logs/MenuUI";
    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void WatchRequests()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll)
                return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (File.Exists(RequestPath))
                RunPending();
        };
    }

    private static void RunPending()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        string[] lines = File.ReadAllLines(RequestPath);
        File.Delete(RequestPath);
        List<string> result = new List<string>();
        try
        {
            AssetDatabase.Refresh(); // 编辑器在后台时不会自动导入新复制的图片
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0)
                    continue;
                string[] parts = line.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (parts[0] == "build" && parts.Length == 2)
                {
                    BuildOne(parts[1]);
                    result.Add(line + "：错误 " + errorCount + " 个");
                }
                else if (parts[0] == "preview" && (parts.Length == 3 || parts.Length == 4))
                {
                    RenderPreviews(parts[2], parts.Length == 4 ? parts[3] : null, parts[1]);
                    result.Add(line + "：错误 " + errorCount + " 个");
                }
                else
                {
                    result.Add("不认识的请求：" + line);
                }
            }
        }
        catch (System.Exception error)
        {
            result.Add(error.ToString());
            Debug.LogException(error);
        }
        Directory.CreateDirectory(ResultDir);
        File.WriteAllLines(Path.Combine(ResultDir, "result.txt"), result);
    }
}
