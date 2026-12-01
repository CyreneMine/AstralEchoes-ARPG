using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 界面换皮工具（Claude Code 维护，2026-11-30）
// 把 Assets/ArtRes/UI 下的 AI 生成切图套到 Resources/UI 的面板预制件和敌人头顶血条上。
// 只改 Image 的图片和显示方式、Button 的过渡方式、文字颜色，以及新增的装饰物体（对话框名牌、关闭按钮图）的布局；
// 不改用户脚本，也不改脚本上的引用。重复执行结果相同。
//
// 命令行：
//   Unity.exe -batchmode -projectPath <工程> -executeMethod UIReskinTool.ApplyFromCommandLine -quit
//   Unity.exe -batchmode -projectPath <工程> -executeMethod UIReskinTool.CaptureFromCommandLine -shotDir <截图目录> -quit
public static class UIReskinTool
{
    private const string FramesDir = "Assets/ArtRes/UI/Frames/";
    private const string IconsDir = "Assets/ArtRes/UI/Icons/";
    private const string UIDir = "Assets/Resources/UI/";
    private const string EnemyDir = "Assets/Resources/Prefab/Enemy/";
    // 11-30 起血量数字改用思源黑体，描边材质由 FontSwapTool 按原 LiberationSans 描边参数生成
    private const string OutlineMaterialPath = "Assets/Resources/Fonts/SourceHanSansCN-Medium SDF - Outline.mat";

    // 配色：与 Buff 面板一致（金 #DBBC7F、青 #9EE6FF、深蓝底 #111930）
    private static readonly Color TextMain = new Color32(0xEC, 0xE4, 0xD0, 0xFF);
    private static readonly Color TextSub = new Color32(0xA9, 0xB4, 0xC6, 0xFF);
    private static readonly Color Gold = new Color32(0xDB, 0xBC, 0x7F, 0xFF);
    private static readonly Color Cyan = new Color32(0x9E, 0xE6, 0xFF, 0xFF);
    private static readonly Color Overlay = new Color32(0x05, 0x07, 0x11, 0xE6);
    private static readonly Color RowBg = new Color32(0x23, 0x32, 0x57, 0xE6);
    private static readonly Color EnemyRed = new Color32(0xE0, 0x4A, 0x3F, 0xFF);

    private static int errorCount;

    // ───────────────────────────── 入口 ─────────────────────────────

    [MenuItem("Tools/AstralEchoes/UI Reskin/Apply To Prefabs")]
    public static void ApplyFromMenu()
    {
        if (!EditorUtility.DisplayDialog("界面换皮", "会修改 Resources/UI 下的面板预制件和两个敌人预制件（本地资源，不在 Git 里）。执行前请先备份。继续吗？", "执行", "取消"))
            return;
        ApplyAll();
    }

    [MenuItem("Tools/AstralEchoes/UI Reskin/Capture Previews")]
    public static void CaptureFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        string dir = EditorUtility.OpenFolderPanel("截图保存到", "", "");
        if (!string.IsNullOrEmpty(dir))
            Capture(dir);
    }

    public static void ApplyFromCommandLine()
    {
        ApplyAll();
        if (errorCount > 0)
            EditorApplication.Exit(1);
    }

    public static void CaptureFromCommandLine()
    {
        Capture(GetArg("-shotDir"));
    }

    public static void ApplyAll()
    {
        errorCount = 0;
        ImportEnemyBarSprites();
        SkinGamePanel();
        SkinDialoguePanel();
        SkinOptionContainer("InteractPanel.prefab", "Option");
        SkinOptionContainer("OptionsPanel.prefab", null);
        EditPrefab(UIDir + "Option.prefab", root => SkinButton(root.transform, 1.2f));
        SkinMissionPanel();
        EditPrefab(UIDir + "MissionItem.prefab", root =>
        {
            SkinButton(root.transform, 1.3f);
            SetTextColor(root, "LocationText", Cyan);
            // 文字左右各让出 56，避开按钮两端的斜角装饰
            SetHorizontalInset(Find(root, "TitleText"), 56f);
            SetHorizontalInset(Find(root, "LocationText"), 56f);
        });
        EditPrefab(UIDir + "RewardSlot.prefab", root =>
        {
            SetImage(root.transform, Frame("Slot_Normal"), Image.Type.Sliced, 2.5f, Color.white);
            SetTextColor(root, "NameText", TextMain);
            SetTextColor(root, "AmountText", TextMain);
        });
        SkinBagPanel();
        SkinBagSlot();
        SkinDetailPanel();
        SkinEnemyBar(EnemyDir + "EnemyObj.prefab");
        SkinEnemyBar(EnemyDir + "千人律者.prefab");
        AssetDatabase.SaveAssets();
        Debug.Log("[UIReskin] 完成，错误 " + errorCount + " 个");
    }

    // ───────────────────────────── 各面板 ─────────────────────────────

    private static void SkinGamePanel()
    {
        EditPrefab(UIDir + "GamePanel.prefab", root =>
        {
            // 玩家血条：保留用户定的 789×68 和填充颜色。框改回白色（原来的灰色会把金边压暗），
            // 填充改成跟着框拉伸、左右各缩进 50（两端星形装饰在框内约 53 像素处结束，填充图自身左右各有 6 像素透明边），高 40 居中。
            // 原来左 42.7、右 47.3 不对称；按原图设计间距缩进 24 会盖住左端装饰。
            Image frame = SetImage(Find(root, "Bottom/PlayerHealthBar/BK"), Frame("HealthBar_Frame"), Image.Type.Sliced, 1f, Color.white);
            if (frame != null)
                SetRect(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 68f));
            Image fill = GetImage(Find(root, "Bottom/PlayerHealthBar/Fill"));
            if (fill != null)
            {
                fill.sprite = Frame("HealthBar_Fill");
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.raycastTarget = false;
                SetRect(fill.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-100f, 40f));
            }
            // 血量数字：用 TMP 自带的描边材质，扣血后后面露出深色底也看得清
            Transform hp = Find(root, "Bottom/PlayerHealthBar/txtHp");
            if (hp != null)
            {
                TMP_Text text = hp.GetComponent<TMP_Text>();
                Material outline = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
                if (outline != null && text.font != null && outline.mainTexture == text.font.atlasTexture)
                    text.fontSharedMaterial = outline;
                text.fontSize = 30f;
                text.raycastTarget = false;
            }
            SkinButton(Find(root, "Bottom/btnBuff"), 1.2f);
            // 任务、背包是菜单入口，用方格底 + 系统图标 + 下方文字（11-30 补充，原来是斜切文字按钮）。
            // 不用圆形槽：圆形槽留给以后的技能栏，避免菜单按钮和技能槽长得一样。
            SkinIconButton(Find(root, "Left_Up/btnMission"), "System/Sys_Quest", false);
            // 背包按钮原来铺满 132×149 的布局格子，改成固定大小、在格子里居中
            SkinIconButton(Find(root, "Right_Up/Bag/Button"), "System/Sys_Bag", true);
        });
    }

    private static void SkinDialoguePanel()
    {
        EditPrefab(UIDir + "DialoguePanel.prefab", root =>
        {
            Transform line = Find(root, "DialogueLinePanel");
            Transform speaker = Find(root, "DialogueLinePanel/SpeakerName");
            Transform context = Find(root, "DialogueLinePanel/Context");
            if (line == null || speaker == null || context == null)
                return;
            // 对话框两侧各留 160、底部留 20，不再贴满屏幕边缘；高度 300（约屏幕的 28%）
            SetImage(line, Frame("Dialogue_Frame"), Image.Type.Sliced, 1f, Color.white);
            SetRect((RectTransform)line, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(160f, -760f), new Vector2(1600f, 300f));
            // 名牌压在对话框上边框，名字放在名牌里
            Image plate = EnsureChildImage(line, "SpeakerNameplate", 0);
            plate.sprite = Frame("Dialogue_Nameplate");
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1f;
            plate.color = Color.white;
            SetRect(plate.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(320f, 72f));
            TMP_Text name = speaker.GetComponent<TMP_Text>();
            SetRect((RectTransform)speaker, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(320f, 72f));
            name.enableAutoSizing = true;
            name.fontSizeMin = 20f;
            name.fontSizeMax = 34f;
            name.fontSize = 34f;
            name.alignment = TextAlignmentOptions.Center;
            name.color = Gold;
            TMP_Text body = context.GetComponent<TMP_Text>();
            SetRect((RectTransform)context, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(-160f, 200f));
            body.alignment = TextAlignmentOptions.TopLeft;
            body.color = TextMain;
        });
    }

    // 交互选项和对话选项的容器：去掉原来的半透明白底，只留按钮
    private static void SkinOptionContainer(string prefab, string optionChild)
    {
        EditPrefab(UIDir + prefab, root =>
        {
            Image bg = root.GetComponent<Image>();
            if (bg != null)
                bg.color = new Color(0f, 0f, 0f, 0f);
            if (optionChild != null)
                SkinButton(Find(root, optionChild), 1.2f);
        });
    }

    private static void SkinMissionPanel()
    {
        EditPrefab(UIDir + "MissionPanel.prefab", root =>
        {
            Image overlay = root.GetComponent<Image>();
            if (overlay != null)
                overlay.color = Overlay;
            SetTextColor(root, "Header/TitleText", Gold);
            SetTextColor(root, "Header/SubtitleText", TextSub);
            SkinButton(Find(root, "Header/CategoryTabs/MainQuestTab"), 1.4f);
            SkinButton(Find(root, "Header/CategoryTabs/SideQuestTab"), 1.4f);
            SkinCloseButton(Find(root, "Header/CloseButton"));

            SetImage(Find(root, "Body/MissionListPanel"), Frame("Window"), Image.Type.Sliced, 1.5f, Color.white);
            SetTextColor(root, "Body/MissionListPanel/ListTitleText", Gold);
            HideMaskGraphic(Find(root, "Body/MissionListPanel/MissionScrollView/Viewport"));
            SkinScrollbar(Find(root, "Body/MissionListPanel/MissionScrollView/VerticalScrollbar"));

            SetImage(Find(root, "Body/MissionDetailPanel"), Frame("Window"), Image.Type.Sliced, 1.5f, Color.white);
            SetTextColor(root, "Body/MissionDetailPanel/DescriptionArea/LocationText", Cyan);
            SetTextColor(root, "Body/MissionDetailPanel/DescriptionArea/MissionTitleText", Gold);
            Image row = GetImage(Find(root, "Body/MissionDetailPanel/DescriptionArea/ObjectiveRow"));
            if (row != null)
                row.color = RowBg;
            SetTextColor(root, "Body/MissionDetailPanel/DescriptionArea/ObjectiveRow/ObjectiveText", TextMain);
            SetTextColor(root, "Body/MissionDetailPanel/DescriptionArea/DescriptionText", TextMain);
            SetTextColor(root, "Body/MissionDetailPanel/RewardPreview/RewardTitleText", Gold);
            SkinButton(Find(root, "Body/MissionDetailPanel/Footer/TrackButton"), 1.3f);
        });
    }

    private static void SkinBagPanel()
    {
        EditPrefab(UIDir + "BagPanel.prefab", root =>
        {
            Image titleIcon = SetImage(Find(root, "TopBar/TitleIcon"), Icon("System/Sys_Bag"), Image.Type.Simple, 1f, null);
            if (titleIcon != null)
                titleIcon.preserveAspect = true;
            // 关闭按钮原来只有一个“×”文字：加一张 Button_Close 图当按钮图形，文字组件关掉
            Transform close = Find(root, "TopBar/CloseButton");
            if (close != null)
            {
                Image icon = EnsureChildImage(close, "CloseIcon", 0);
                icon.sprite = Frame("Button_Close");
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.color = Color.white;
                icon.raycastTarget = true;
                SetRect(icon.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                TMP_Text label = close.GetComponent<TMP_Text>();
                if (label != null)
                    label.enabled = false;
                Button btn = close.GetComponent<Button>();
                if (btn != null)
                    btn.targetGraphic = icon;
            }
            SkinButton(Find(root, "DestroyButton"), 1.6f);
            // 物品不够一屏时滑块是一整条白线，改成和任务面板一样的金色
            SkinScrollbar(Find(root, "ItemScrollbar"));
        });
    }

    private static void SkinBagSlot()
    {
        EditPrefab(UIDir + "BagSlot.prefab", root =>
        {
            Image bg = SetImage(Find(root, "Bg"), Frame("Slot_Normal"), Image.Type.Sliced, 2.2f, Color.white);
            SetImage(Find(root, "SelectFrame"), Frame("Slot_Selected"), Image.Type.Sliced, 2.2f, Color.white);
            // 悬停、按下、选中时换成发光的格子；点到别的按钮后选中态会消失（常驻选中要在 BagPanel 里写代码）
            Button btn = root.GetComponent<Button>();
            if (btn != null && bg != null)
            {
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.SpriteSwap;
                Sprite selected = Frame("Slot_Selected");
                btn.spriteState = new SpriteState { highlightedSprite = selected, pressedSprite = selected, selectedSprite = selected };
            }
        });
    }

    private static void SkinDetailPanel()
    {
        EditPrefab(UIDir + "DetailPanel.prefab", root =>
        {
            SetTextColor(root, "ItemNameText", Gold);
            Image line = SetImage(Find(root, "NameLine"), Frame("Divider"), Image.Type.Simple, 1f, Color.white);
            if (line != null)
            {
                line.preserveAspect = true;
                RectTransform rt = line.rectTransform;
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, 24f);
            }
            SetImage(Find(root, "IconFrame"), Frame("Slot_Normal"), Image.Type.Sliced, 2f, Color.white);
            SkinButton(Find(root, "UseButton"), 1.3f);
        });
    }

    // 普通敌人头顶血条：不用玩家那套金边框，只用深色底 + 白色填充（染红），细长条。
    // 画布缩放 0.005 不变；底条 240×24、填充 232×16，世界里约 1.2 米宽、0.12 米高（原来约 3 米宽、0.42 米高，比角色还宽）
    private static void SkinEnemyBar(string prefabPath)
    {
        EditPrefab(prefabPath, root =>
        {
            Transform bar = FindDeep(root.transform, "HealthBar");
            if (bar == null)
            {
                Error(prefabPath + " 里没有 HealthBar");
                return;
            }
            Image back = SetImage(Find(bar, "BK"), Frame("EnemyBar_Back"), Image.Type.Sliced, 1f, Color.white);
            if (back != null)
            {
                back.raycastTarget = false;
                back.rectTransform.sizeDelta = new Vector2(240f, 24f);
            }
            Image fill = GetImage(Find(bar, "Fill"));
            if (fill != null)
            {
                // 填充方式和起点保持用户原设置（LookMe 让画布背对镜头，起点设在右侧是为了抵消左右镜像）
                fill.sprite = Frame("EnemyBar_Fill");
                fill.type = Image.Type.Filled;
                fill.color = EnemyRed;
                fill.raycastTarget = false;
                fill.rectTransform.sizeDelta = new Vector2(232f, 16f);
            }
        });
    }

    private static void ImportEnemyBarSprites()
    {
        TextureImporter reference = AssetImporter.GetAtPath(FramesDir + "HealthBar_Fill.png") as TextureImporter;
        ImportLikeReference(FramesDir + "EnemyBar_Back.png", reference, new Vector4(12f, 0f, 12f, 0f));
        ImportLikeReference(FramesDir + "EnemyBar_Fill.png", reference, Vector4.zero);
    }

    private static void ImportLikeReference(string path, TextureImporter reference, Vector4 border)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null || reference == null)
        {
            Error("找不到贴图或参考导入设置：" + path);
            return;
        }
        TextureImporterSettings settings = new TextureImporterSettings();
        reference.ReadTextureSettings(settings);
        importer.SetTextureSettings(settings);
        importer.SetPlatformTextureSettings(reference.GetDefaultPlatformTextureSettings());
        importer.spriteBorder = border;
        importer.SaveAndReimport();
    }

    // ───────────────────────────── 通用 ─────────────────────────────

    private static void EditPrefab(string path, System.Action<GameObject> edit)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Error("找不到预制件：" + path);
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[UIReskin] 已更新 " + path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SkinButton(Transform t, float ppuMultiplier)
    {
        if (t == null)
            return;
        Image img = SetImage(t, Frame("Button_Normal"), Image.Type.Sliced, ppuMultiplier, Color.white);
        Button btn = t.GetComponent<Button>();
        if (btn == null || img == null)
        {
            Error(t.name + " 上没有 Button 或 Image");
            return;
        }
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.SpriteSwap;
        // 选中态不单独换图：点完以后按钮会保持“选中”，用高亮图会像卡住了一样
        btn.spriteState = new SpriteState { highlightedSprite = Frame("Button_Highlighted"), pressedSprite = Frame("Button_Pressed") };
        foreach (TMP_Text text in t.GetComponentsInChildren<TMP_Text>(true))
            text.color = TextMain;
    }

    // 图标按钮：Slot_Normal 底（悬停、按下换成发光的 Slot_Selected），上半部放 56×56 的青色图标，原来的文字缩小放进底部
    private static readonly Vector2 IconButtonSize = new Vector2(100f, 120f);

    private static void SkinIconButton(Transform t, string icon, bool center)
    {
        if (t == null)
            return;
        Image img = SetImage(t, Frame("Slot_Normal"), Image.Type.Sliced, 2.4f, Color.white);
        Button btn = t.GetComponent<Button>();
        if (btn == null || img == null)
        {
            Error(t.name + " 上没有 Button 或 Image");
            return;
        }
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.SpriteSwap;
        Sprite glow = Frame("Slot_Selected");
        btn.spriteState = new SpriteState { highlightedSprite = glow, pressedSprite = glow };

        RectTransform rt = (RectTransform)t;
        if (center)
            SetRect(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, IconButtonSize);
        else
            rt.sizeDelta = IconButtonSize;

        Image glyph = EnsureChildImage(t, "Icon", 0);
        glyph.sprite = Icon(icon);
        glyph.type = Image.Type.Simple;
        glyph.preserveAspect = true;
        glyph.color = Cyan;
        SetRect(glyph.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(56f, 56f));

        foreach (TMP_Text text in t.GetComponentsInChildren<TMP_Text>(true))
        {
            SetRect(text.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(-16f, 32f));
            text.enableAutoSizing = false;
            text.fontSize = 24f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = TextMain;
            text.raycastTarget = false;
        }
    }

    private static void SkinCloseButton(Transform t)
    {
        Image img = SetImage(t, Frame("Button_Close"), Image.Type.Simple, 1f, Color.white);
        if (img == null)
            return;
        img.preserveAspect = true;
        Transform label = t.Find("Label");
        if (label != null)
            label.gameObject.SetActive(false);
    }

    private static void SkinScrollbar(Transform t)
    {
        Image track = GetImage(t);
        if (track != null)
            track.color = new Color32(0x0B, 0x10, 0x1C, 0x99);
        Image handle = GetImage(t == null ? null : t.Find("SlidingArea/Handle"));
        if (handle != null)
            handle.color = new Color(Gold.r, Gold.g, Gold.b, 0.8f);
    }

    // 滚动视图的 Viewport：用 Mask 时关掉遮罩图形显示；用 RectMask2D 时图片本身不参与裁剪，直接设成全透明
    private static void HideMaskGraphic(Transform t)
    {
        if (t == null)
            return;
        Mask mask = t.GetComponent<Mask>();
        if (mask != null)
        {
            mask.showMaskGraphic = false;
            return;
        }
        Image img = t.GetComponent<Image>();
        if (img != null)
            img.color = new Color(0f, 0f, 0f, 0f);
    }

    private static void SetHorizontalInset(Transform t, float inset)
    {
        if (t == null)
            return;
        RectTransform rt = (RectTransform)t;
        if (!Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x))
        {
            rt.offsetMin = new Vector2(inset, rt.offsetMin.y);
            rt.offsetMax = new Vector2(-inset, rt.offsetMax.y);
        }
        else
        {
            Error(t.name + " 不是横向拉伸，没有调整边距");
        }
    }

    private static Image SetImage(Transform t, Sprite sprite, Image.Type type, float ppuMultiplier, Color? color)
    {
        Image img = GetImage(t);
        if (img == null)
            return null;
        img.sprite = sprite;
        img.overrideSprite = null;
        img.type = type;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = ppuMultiplier;
        if (color.HasValue)
            img.color = color.Value;
        return img;
    }

    private static Image GetImage(Transform t)
    {
        if (t == null)
            return null;
        Image img = t.GetComponent<Image>();
        if (img == null)
            Error(t.name + " 上没有 Image");
        return img;
    }

    private static Image EnsureChildImage(Transform parent, string name, int siblingIndex)
    {
        Transform t = parent.Find(name);
        GameObject go;
        if (t == null)
        {
            go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
        }
        else
        {
            go = t.gameObject;
        }
        go.transform.SetSiblingIndex(siblingIndex);
        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    private static void SetTextColor(GameObject root, string path, Color color)
    {
        Transform t = Find(root, path);
        if (t == null)
            return;
        TMP_Text text = t.GetComponent<TMP_Text>();
        if (text == null)
        {
            Error(path + " 上没有 TMP 文本");
            return;
        }
        text.color = color;
    }

    private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = sizeDelta;
    }

    private static Transform Find(GameObject root, string path)
    {
        return Find(root.transform, path);
    }

    private static Transform Find(Transform root, string path)
    {
        if (root == null)
            return null;
        Transform t = root.Find(path);
        if (t == null)
            Error(root.name + " 下找不到 " + path);
        return t;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name)
            return root;
        foreach (Transform child in root)
        {
            Transform found = FindDeep(child, name);
            if (found != null)
                return found;
        }
        return null;
    }

    private static Sprite Frame(string name)
    {
        return LoadSprite(FramesDir + name + ".png");
    }

    private static Sprite Icon(string name)
    {
        return LoadSprite(IconsDir + name + ".png");
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
            Error("找不到 Sprite：" + path);
        return sprite;
    }

    private static void Error(string message)
    {
        errorCount++;
        Debug.LogError("[UIReskin] " + message);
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

    // ───────────────────────────── 截图核对 ─────────────────────────────
    // 在 GMScene 里放一台临时相机（玩家身后看向千人律者），把 Canvas 改成 Screen Space - Camera 叠在 3D 画面上，
    // 每个面板填入示例内容后截一张。只在内存里改场景，不保存。

    private const int ShotWidth = 1920;
    private const int ShotHeight = 1080;

    private static void Capture(string dir)
    {
        if (string.IsNullOrEmpty(dir))
        {
            Debug.LogError("[UIReskin] 没有指定 -shotDir");
            return;
        }
        Directory.CreateDirectory(dir);
        // 编辑器默认异步编译着色器，没编译完的材质会画成青色占位，截图前关掉（只影响本次编辑器会话）
        bool asyncShader = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.OpenScene("Assets/Scenes/GMScene.unity", OpenSceneMode.Single);

        PlayerController player = Object.FindFirstObjectByType<PlayerController>();
        Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
        Debug.Log("[UIReskin] 玩家位置 " + playerPos);
        Transform enemy = FindEnemy(playerPos);
        Vector3 enemyPos = enemy != null ? enemy.position : playerPos + Vector3.forward * 6f;
        Vector3 dir2 = enemyPos - playerPos;
        dir2.y = 0f;
        dir2 = dir2.sqrMagnitude < 0.01f ? Vector3.forward : dir2.normalized;

        GameObject camGo = new GameObject("__ReskinShotCamera");
        camGo.hideFlags = HideFlags.DontSave;
        Camera cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 500f;
        RenderTexture rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        // 游戏视角：玩家身后偏上、略偏右，避免玩家挡住敌人
        Vector3 right = Vector3.Cross(Vector3.up, dir2);
        Vector3 camPos = playerPos - dir2 * 4.5f + right * 1.6f + Vector3.up * 2.2f;
        cam.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation((playerPos + enemyPos) * 0.5f + Vector3.up * 1.0f - camPos));
        FaceEnemyBarsToCamera(cam, 0.65f);

        GameObject canvasGo = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "Canvas.prefab"));
        canvasGo.hideFlags = HideFlags.DontSave;
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 0.5f;
        Transform canvasTrs = canvasGo.transform;
        // Canvas 预制件里只有控制台相关物体（运行时才生成界面），残留的旧布局在编辑模式下会挡住画面，截图时全部关掉
        foreach (Transform child in canvasTrs)
            child.gameObject.SetActive(false);

        // 预热：先空渲染几帧，让场景材质的着色器编译完，第一张截图才不会出现青色占位
        for (int i = 0; i < 3; i++)
            cam.Render();

        GameObject game = AddPanel(canvasTrs, "GamePanel");
        SetText(game, "Bottom/PlayerHealthBar/txtHp", "820/1000");
        Image hpFill = game.transform.Find("Bottom/PlayerHealthBar/Fill").GetComponent<Image>();
        hpFill.fillAmount = 0.82f;
        Shot(cam, rt, Path.Combine(dir, "01_hud.png"));

        hpFill.fillAmount = 0.3f;
        SetText(game, "Bottom/PlayerHealthBar/txtHp", "300/1000");
        GameObject interact = AddPanel(canvasTrs, "InteractPanel");
        SetText(interact, "Option/Text", "对话");
        Shot(cam, rt, Path.Combine(dir, "02_hud_lowhp_interact.png"));
        Object.DestroyImmediate(interact);
        hpFill.fillAmount = 0.82f;
        SetText(game, "Bottom/PlayerHealthBar/txtHp", "820/1000");

        GameObject dialogue = AddPanel(canvasTrs, "DialoguePanel");
        SetText(dialogue, "DialogueLinePanel/SpeakerName", "守桥人");
        SetText(dialogue, "DialogueLinePanel/Context", "桥上的东西又出来了。你要过去的话，先把它们清掉——钟楼那边，我会替你看着。");
        GameObject options = AddPanel(canvasTrs, "OptionsPanel");
        GameObject optionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "Option.prefab");
        string[] optionTexts = { "我这就去", "钟楼出了什么事？", "再等等" };
        foreach (string s in optionTexts)
        {
            GameObject o = (GameObject)Object.Instantiate(optionPrefab, options.transform, false);
            SetText(o, "Text", s);
        }
        Shot(cam, rt, Path.Combine(dir, "03_dialogue.png"));
        Object.DestroyImmediate(dialogue);
        Object.DestroyImmediate(options);

        GameObject mission = AddPanel(canvasTrs, "MissionPanel");
        Transform missionContent = mission.transform.Find("Body/MissionListPanel/MissionScrollView/Viewport/Content");
        GameObject itemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "MissionItem.prefab");
        string[] titles = { "旧桥上的回响", "守桥人的请求", "塔顶的钟声" };
        foreach (string s in titles)
        {
            GameObject item = (GameObject)Object.Instantiate(itemPrefab, missionContent, false);
            SetText(item, "TitleText", s);
            SetText(item, "LocationText", "旧桥");
        }
        SetText(mission, "Body/MissionDetailPanel/DescriptionArea/LocationText", "旧桥");
        SetText(mission, "Body/MissionDetailPanel/DescriptionArea/MissionTitleText", "旧桥上的回响");
        SetText(mission, "Body/MissionDetailPanel/DescriptionArea/ObjectiveRow/ObjectiveText", "击败桥上的回响怪物（0/3）");
        SetText(mission, "Body/MissionDetailPanel/DescriptionArea/DescriptionText", "守桥人说，桥上又出现了回响。清掉它们，才能去观星塔。");
        Transform rewardParent = mission.transform.Find("Body/MissionDetailPanel/RewardPreview/Reward");
        GameObject rewardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "RewardSlot.prefab");
        string[] rewardIcons = { "Assets/Resources/Icon/Item/1.png", "Assets/Resources/Icon/Item/2.png" };
        string[] rewardNames = { "观星币", "星屑药剂" };
        for (int i = 0; i < rewardIcons.Length; i++)
        {
            GameObject slot = (GameObject)Object.Instantiate(rewardPrefab, rewardParent, false);
            SetText(slot, "NameText", rewardNames[i]);
            SetText(slot, "AmountText", i == 0 ? "100" : "2");
            slot.transform.Find("Icon").GetComponent<Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(rewardIcons[i]);
        }
        Shot(cam, rt, Path.Combine(dir, "04_mission.png"));
        Object.DestroyImmediate(mission);

        GameObject bag = AddPanel(canvasTrs, "BagPanel");
        Transform bagContent = bag.transform.Find("ItemScrollView/Viewport/Content");
        GameObject slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "BagSlot.prefab");
        string[] bagIcons = { "1", "2", "LargeStardustPotion", "EchoShard", "EngravedKey", "RepairRope", "StarChartScrap" };
        for (int i = 0; i < bagIcons.Length; i++)
        {
            GameObject slot = (GameObject)Object.Instantiate(slotPrefab, bagContent, false);
            slot.transform.Find("Icon").GetComponent<Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icon/Item/" + bagIcons[i] + ".png");
            SetText(slot, "CountBar/CountText", (i + 1).ToString());
            if (i == 2)
                slot.transform.Find("Bg").GetComponent<Image>().overrideSprite = Frame("Slot_Selected");
        }
        Transform detail = FindDeep(bag.transform, "DetailPanel");
        if (detail != null)
        {
            SetText(detail.gameObject, "ItemNameText", "大瓶星屑药剂");
            SetText(detail.gameObject, "IconFrame/CountText", "× 3");
            SetText(detail.gameObject, "DescText", "深蓝色的药液，瓶颈箍着金环。恢复大量生命。");
            detail.Find("IconFrame/ItemIcon").GetComponent<Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icon/Item/LargeStardustPotion.png");
        }
        SetText(bag, "TopBar/MoneyBar/MoneyText", "1250");
        Shot(cam, rt, Path.Combine(dir, "05_bag.png"));
        Object.DestroyImmediate(bag);
        Object.DestroyImmediate(game);

        // 敌人血条近景
        if (enemy != null)
        {
            Vector3 barPos = enemyPos + Vector3.up * 2.2f;
            Transform bar = FindDeep(enemy, "HealthBar");
            if (bar != null)
                barPos = bar.position;
            Vector3 closePos = barPos - dir2 * 3.2f - Vector3.up * 0.4f;
            cam.transform.SetPositionAndRotation(closePos, Quaternion.LookRotation(barPos - Vector3.up * 0.6f - closePos));
            FaceEnemyBarsToCamera(cam, 0.65f);
            Object.DestroyImmediate(canvasGo);
            Shot(cam, rt, Path.Combine(dir, "06_enemy_bar.png"));
        }
        else
        {
            Object.DestroyImmediate(canvasGo);
        }

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);
        ShaderUtil.allowAsyncCompilation = asyncShader;
        Debug.Log("[UIReskin] 截图已保存到 " + dir);
    }

    // 取离玩家最近的、启用的千人律者
    private static Transform FindEnemy(Vector3 playerPos)
    {
        Transform best = null;
        float bestDist = float.MaxValue;
        foreach (EnemyObject e in Object.FindObjectsByType<EnemyObject>(FindObjectsSortMode.None))
        {
            Debug.Log("[UIReskin] 敌人 " + e.name + " 位置 " + e.transform.position + " 启用 " + e.gameObject.activeInHierarchy);
            if (!e.gameObject.activeInHierarchy || !e.name.StartsWith("千人律者"))
                continue;
            float d = Vector3.Distance(e.transform.position, playerPos);
            if (d < bestDist)
            {
                bestDist = d;
                best = e.transform;
            }
        }
        return best;
    }

    // 编辑模式下 LookMe 不运行，这里按它的公式把血条画布转向相机，并设一个血量比例
    private static void FaceEnemyBarsToCamera(Camera cam, float fillAmount)
    {
        foreach (HealthBarController bar in Object.FindObjectsByType<HealthBarController>(FindObjectsSortMode.None))
        {
            LookMe look = bar.GetComponentInParent<LookMe>();
            Transform face = look != null ? look.transform : bar.transform;
            face.rotation = Quaternion.LookRotation(cam.transform.position - face.position);
            if (bar.imgFill != null)
                bar.imgFill.fillAmount = fillAmount;
        }
    }

    private static GameObject AddPanel(Transform canvas, string name)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + name + ".prefab");
        GameObject panel = (GameObject)Object.Instantiate(prefab, canvas, false);
        panel.name = name;
        return panel;
    }

    private static void SetText(GameObject root, string path, string value)
    {
        Transform t = root.transform.Find(path);
        if (t == null)
        {
            Debug.LogWarning("[UIReskin] 截图时找不到 " + path);
            return;
        }
        t.GetComponent<TMP_Text>().text = value;
    }

    private static void Shot(Camera cam, RenderTexture rt, string file)
    {
        Canvas.ForceUpdateCanvases();
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c.isRootCanvas)
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)c.transform);
        }
        foreach (TMP_Text t in Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            t.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
}
