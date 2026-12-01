#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// 由 Claude Code 编写（2026-11-30）：把 DemoScene、PracticeScene 里 DemoSceneBuilder 生成的白模换成 EnvModelImporter 导入的模型预制件。
// 按子物体的组成认白模（例如有"柱身、柱顶、柱灯"三个子物体的就是石灯柱），保留分组物体本身（名字、位置、旋转）和其中的其他子物体
// （灯光、刷怪点、巡逻点等），只删掉白模几何体，再把预制件放到分组下面。场景里的其他东西（NPC、敌人、手动换好的模型）不动。
// 换完重新烘焙 NavMesh，前后各算一次关键路径，并在同样的机位前后各截一张图。可以重复执行：已经换过的分组找不到白模子物体，会跳过。
// DemoSceneBuilder 重新生成场景后，再执行一次本工具即可换回模型。
// 触发：菜单 Tools/AstralEchoes/Environment/Replace Blockouts In Demo Scenes，或写 Temp/EnvSwap.request（内容随意）。
public static class EnvBlockoutSwapper
{
    private const string RequestPath = "Temp/EnvSwap.request";
    private const string ReportDir = "Logs/EnvSwap";
    private const string ModelRoot = "Assets/ArtRes/Environment";
    private const string DemoScenePath = "Assets/Scenes/DemoScene.unity";
    private const string PracticeScenePath = "Assets/Scenes/PracticeScene.unity";
    private const float FenceStep = 2.5f;

    // 岩石模型的尺寸（宽 × 高 × 深），白模岩石按比例选最接近的一块再缩放
    private static readonly (string name, Vector3 size)[] Rocks =
    {
        ("SM_Rock_A", new Vector3(2.4f, 1.6f, 2.0f)),
        ("SM_Rock_B", new Vector3(3.0f, 2.6f, 3.0f)),
        ("SM_Rock_C", new Vector3(1.4f, 0.9f, 1.2f)),
    };

    private static double nextPoll;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(RequestPath)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(RequestPath);
            Run();
        };
    }

    [MenuItem("Tools/AstralEchoes/Environment/Replace Blockouts In Demo Scenes")]
    public static void Run()
    {
        Directory.CreateDirectory(ReportDir);
        var report = new List<string> { DateTime.Now.ToString("O") };
        try
        {
            AssetDatabase.Refresh(); // 编辑器在后台时不会自动导入新复制进来的贴图
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                report.Add($"打开的场景：{open.path}{(open.isDirty ? "（有没保存的修改）" : "")}");
                if (open.isDirty)
                {
                    report.Add($"中止：场景 {open.name} 有没保存的修改，先保存再执行。");
                    return;
                }
            }
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            EnsureTileMaterials(report);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false; // 截图时材质不画成占位色
            bool failed = true;
            try
            {
                ProcessScene(DemoScenePath, "demo", report);
                ProcessScene(PracticeScenePath, "practice", report);
                failed = false;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                // 中途出错时，正在处理的场景改了一半、没有保存：先换成空场景把它丢掉，再按原样打开用户的场景（从硬盘读）
                if (failed) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (setup.Length > 0 && setup.All(s => !string.IsNullOrEmpty(s.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else
                    EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
            }
            AssetDatabase.SaveAssets();
        }
        catch (Exception error)
        {
            report.Add("出错：" + error);
            Debug.LogException(error);
        }
        finally
        {
            File.WriteAllText(ReportDir + "/report.txt", string.Join("\n", report) + "\n", new UTF8Encoding(false));
            Debug.Log("[EnvBlockoutSwapper] 完成，报告在 " + ReportDir + "/report.txt");
        }
    }

    private static void ProcessScene(string path, string tag, List<string> report)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        report.Add($"== {scene.name}");
        var routes = Routes(tag);
        Dictionary<string, string> before = MeasureRoutes(routes);
        Capture(tag, "before");

        var counts = new Dictionary<string, int>();
        void Count(string key) => counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;

        GameObject[] roots = scene.GetRootGameObjects();
        List<Transform> all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
        foreach (Transform group in all)
        {
            if (group == null || PrefabUtility.IsPartOfPrefabInstance(group)) continue;
            if (Has(group, "柱身", "柱顶", "柱灯"))
            {
                Replace(group, "SM_StoneLampPillar", Vector3.zero, 0f, Vector3.one, "柱身", "柱顶", "柱灯");
                Count("石灯柱");
            }
            else if (Has(group, "柱基", "柱身", "断块"))
            {
                float height = group.Find("柱身").localScale.y; // 白模柱身高度就是这根断柱的高度
                Replace(group, "SM_BrokenPillar", Vector3.zero, 0f, new Vector3(1f, height / 3f, 1f), "柱基", "柱身", "断块");
                Count("断柱");
            }
            else if (Has(group, "灯座", "灯杆", "灯托", "灯罩"))
            {
                Replace(group, "SM_IronLamppost", Vector3.zero, 0f, Vector3.one, "灯座", "灯杆", "灯托", "灯罩");
                Count("铸铁路灯");
            }
            else if (Has(group, "主体", "侧块"))
            {
                Vector3 size = group.Find("主体").localScale;
                (string model, bool swap, Vector3 scale) = PickRock(size);
                Replace(group, model, Vector3.zero, swap ? 90f : 0f, scale, "主体", "侧块");
                Count(model);
            }
            else if (Has(group, "门柱_西", "门柱_东", "门楣"))
            {
                Replace(group, "SM_ArenaGateway", Vector3.zero, 0f, Vector3.one, "门柱_西", "门柱_东", "门楣", "门楣光带", "门楣星石");
                Count("场地门楼");
            }
            else if (Has(group, "祭坛底座", "祭坛台面", "星核"))
            {
                Replace(group, "SM_StarCoreAltar", Vector3.zero, 0f, Vector3.one, "祭坛底座", "祭坛台面", "星核");
                MoveLight(group, "星核光", 3.4f); // 模型的星核中心在 3.2 米
                Count("星核祭坛");
            }
            else if (Has(group, "底座", "二层台", "核心柱", "能量水晶"))
            {
                var parts = new List<string> { "底座", "底座光环", "二层台", "核心柱", "核心柱顶", "能量水晶" };
                for (int i = 1; i <= 4; i++) parts.AddRange(new[] { "导能柱_" + i, "导能柱灯_" + i });
                for (int i = 1; i <= 6; i++) parts.Add("环绕碎片_" + i);
                Replace(group, "SM_EchoSummoner", Vector3.zero, 0f, Vector3.one, parts.ToArray());
                MoveLight(group, "装置光", 5.7f); // 模型的主水晶中心在 6.1 米
                Count("召唤装置");
            }
        }

        // 兵器架：白模是分组下两个并列的盒子
        foreach (Transform rack in all.Where(t => t != null && t.name == "兵器架" && t.GetComponent<MeshRenderer>() != null && !PrefabUtility.IsPartOfPrefabInstance(t)).ToList())
        {
            Transform parent = rack.parent;
            Vector3 p = rack.localPosition;
            bool alongZ = rack.localScale.z > rack.localScale.x;
            // 模型沿 X 摆、挂剑的一面朝 -Z；白模沿 Z 摆时转 90°，让挂剑的一面朝向场地中间
            float yaw = alongZ ? (p.x < 0 ? -90f : 90f) : (p.z < 0 ? 180f : 0f);
            Transform bar = parent.Find("兵器架_横杆");
            int index = rack.GetSiblingIndex();
            UnityEngine.Object.DestroyImmediate(rack.gameObject);
            if (bar != null) UnityEngine.Object.DestroyImmediate(bar.gameObject);
            GameObject model = Spawn("SM_WeaponRack", parent, new Vector3(p.x, 0, p.z), yaw, Vector3.one);
            model.name = "兵器架";
            model.transform.SetSiblingIndex(index);
            Count("兵器架");
        }

        ReplaceFences(all.Where(t => t != null && !PrefabUtility.IsPartOfPrefabInstance(t) && t.Find("横杆_下") != null && t.Find("横杆_上") != null && t.Find("立柱_1") != null).ToList(), Count);
        foreach (Transform walls in all.Where(t => t != null && t.name == "边界墙").ToList())
            ReplaceBoundaryWalls(walls, Count);
        TileSurfaces(scene, path, Count);

        report.Add("替换：" + (counts.Count == 0 ? "没有找到白模（可能已经换过）" : string.Join("、", counts.Select(c => $"{c.Key} {c.Value}"))));

        // 重新烘焙 NavMesh（做法和 DemoSceneBuilder 相同，数据存到场景同名目录）
        NavMeshSurface surface = UnityEngine.Object.FindObjectsByType<NavMeshSurface>().FirstOrDefault();
        if (surface != null && counts.Count > 0)
        {
            surface.BuildNavMesh();
            string dir = path.Substring(0, path.Length - ".unity".Length);
            string assetPath = dir + "/NavMesh-NavSurface.asset";
            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
            EditorUtility.SetDirty(surface);
            report.Add($"NavMesh 已重新烘焙：{assetPath}，三角形 {NavMesh.CalculateTriangulation().indices.Length / 3} 个");
        }

        Dictionary<string, string> after = MeasureRoutes(routes);
        foreach (var route in routes)
            report.Add($"  路径 {route.label}：换前 {before[route.label]} → 换后 {after[route.label]}");
        Capture(tag, "after");

        if (counts.Count > 0) EditorSceneManager.SaveScene(scene);
    }

    private static bool Has(Transform group, params string[] children) =>
        children.All(c =>
        {
            Transform child = group.Find(c);
            return child != null && !PrefabUtility.IsPartOfPrefabInstance(child);
        });

    private static void Replace(Transform group, string model, Vector3 localPos, float yaw, Vector3 scale, params string[] blockout)
    {
        foreach (string name in blockout)
        {
            Transform child = group.Find(name);
            if (child != null) UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
        GameObject instance = Spawn(model, group, localPos, yaw, scale);
        instance.transform.SetAsFirstSibling();
    }

    private static GameObject Spawn(string model, Transform parent, Vector3 localPos, float yaw, Vector3 scale)
    {
        string path = $"{ModelRoot}/{model.Replace("SM_", "")}/{model}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new FileNotFoundException("找不到预制件 " + path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.localPosition = localPos;
        instance.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        instance.transform.localScale = scale;
        return instance;
    }

    private static void MoveLight(Transform group, string name, float y)
    {
        Transform light = group.Find(name);
        if (light == null) return;
        Vector3 p = light.localPosition;
        light.localPosition = new Vector3(p.x, y, p.z);
    }

    // 选缩放后变形最小的岩石：比较三块岩石、以及转 90° 后的宽深对调
    private static (string model, bool swap, Vector3 scale) PickRock(Vector3 size)
    {
        (string, bool, Vector3) best = default;
        float bestDistortion = float.MaxValue;
        foreach (var (name, m) in Rocks)
        {
            foreach (bool swap in new[] { false, true })
            {
                var scale = swap
                    ? new Vector3(size.z / m.x, size.y / m.y, size.x / m.z)
                    : new Vector3(size.x / m.x, size.y / m.y, size.z / m.z);
                float distortion = Mathf.Max(scale.x, scale.y, scale.z) / Mathf.Min(scale.x, scale.y, scale.z);
                if (distortion < bestDistortion - 1e-4f)
                {
                    bestDistortion = distortion;
                    best = (name, swap, scale);
                }
            }
        }
        return best;
    }

    // 栅栏：每段 = 起点立柱 + 2.5 米横杆，沿立柱依次拼接；转角处两道栅栏共用一根立柱，不重复放
    private static void ReplaceFences(List<Transform> fences, Action<string> count)
    {
        const float eps = 0.05f;
        var starts = new List<Vector3>();
        var ends = new List<(Transform fence, Vector3 world)>();
        foreach (Transform fence in fences)
        {
            List<Transform> posts = Enumerable.Range(1, 64).Select(i => fence.Find("立柱_" + i)).TakeWhile(t => t != null).ToList();
            List<Vector3> world = posts.Select(t => new Vector3(t.position.x, fence.position.y, t.position.z)).ToList();
            if (starts.Any(s => (s - world[0]).sqrMagnitude < eps * eps)) world.Reverse(); // 起点和别的栅栏撞了就倒过来铺

            foreach (Transform child in fence.Cast<Transform>().ToList())
                if (child.name.StartsWith("立柱_") || child.name.StartsWith("横杆_"))
                    UnityEngine.Object.DestroyImmediate(child.gameObject);

            for (int i = 0; i < world.Count - 1; i++)
            {
                Vector3 d = world[i + 1] - world[i];
                float yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg; // 模型横杆沿 +X
                Vector3 local = fence.InverseTransformPoint(world[i]);
                GameObject segment = Spawn("SM_Fence_Segment", fence, local, yaw - fence.eulerAngles.y, new Vector3(d.magnitude / FenceStep, 1f, 1f));
                segment.name = "栅栏段_" + (i + 1);
                starts.Add(world[i]);
            }
            ends.Add((fence, world[world.Count - 1]));
            count("栅栏");
        }
        var placed = new List<Vector3>();
        foreach (var (fence, world) in ends)
        {
            if (starts.Any(s => (s - world).sqrMagnitude < eps * eps) || placed.Any(s => (s - world).sqrMagnitude < eps * eps)) continue;
            GameObject post = Spawn("SM_Fence_Post", fence, fence.InverseTransformPoint(world), 0f, Vector3.one);
            post.name = "端柱";
            placed.Add(world);
        }
    }

    // ───────────── 围墙：边界墙的白模方块换成墙段模块（第三轮，Antigravity 建模） ─────────────

    private const float WallStep = 3f;

    // 四面墙的中线两两相交得到四个角，每面墙在两个角之间按约 3 米一段排墙段（按实际长度微调缩放，正好排满），
    // 角上和每隔 4 段放一根墙柱盖住接缝；墙段正面（模型的 -Z）朝场地中心；隔几段换一个破损墙段打破重复
    private static void ReplaceBoundaryWalls(Transform group, Action<string> count)
    {
        List<Transform> boxes = group.Cast<Transform>()
            .Where(t => !PrefabUtility.IsPartOfPrefabInstance(t) && t.GetComponent<MeshRenderer>() != null)
            .ToList();
        if (boxes.Count < 4) return;
        List<Transform> alongX = boxes.Where(t => t.lossyScale.x >= t.lossyScale.z).ToList();
        List<Transform> alongZ = boxes.Where(t => t.lossyScale.x < t.lossyScale.z).ToList();
        if (alongX.Count != 2 || alongZ.Count != 2) return;
        float y = boxes[0].position.y - boxes[0].lossyScale.y * 0.5f; // 墙底
        Vector3 center = new Vector3(alongZ.Average(t => t.position.x), y, alongX.Average(t => t.position.z));
        float x0 = Mathf.Min(alongZ[0].position.x, alongZ[1].position.x), x1 = Mathf.Max(alongZ[0].position.x, alongZ[1].position.x);
        float z0 = Mathf.Min(alongX[0].position.z, alongX[1].position.z), z1 = Mathf.Max(alongX[0].position.z, alongX[1].position.z);

        foreach (Transform box in boxes) UnityEngine.Object.DestroyImmediate(box.gameObject); // 位置都读完了再删

        var runs = new List<(Vector3 a, Vector3 b)>();
        foreach (float z in new[] { z0, z1 }) runs.Add((new Vector3(x0, y, z), new Vector3(x1, y, z)));
        foreach (float x in new[] { x0, x1 }) runs.Add((new Vector3(x, y, z0), new Vector3(x, y, z1)));

        int segIndex = 0, pillarIndex = 0;
        foreach (Vector3 corner in new[] { new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1) })
        {
            GameObject pillar = Spawn("SM_Wall_Pillar", group, group.InverseTransformPoint(corner), FacingYaw(Vector3.right, corner, center) - group.eulerAngles.y, Vector3.one);
            pillar.name = "墙柱_" + (++pillarIndex);
        }
        foreach (var (a, b) in runs)
        {
            Vector3 d = (b - a).normalized;
            float length = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(length / WallStep));
            float seg = length / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = a + d * (seg * (i + 0.5f));
                bool broken = i % 9 == 4 && i < n - 2; // 每面墙两三段，离墙角远一点
                GameObject wall = Spawn(broken ? "SM_Wall_Segment_Broken" : "SM_Wall_Segment", group, group.InverseTransformPoint(p),
                    FacingYaw(d, p, center) - group.eulerAngles.y, new Vector3(seg / WallStep, 1f, 1f));
                wall.name = (broken ? "破损墙段_" : "墙段_") + (++segIndex);
                if (i > 0 && i % 4 == 0)
                {
                    Vector3 joint = a + d * (seg * i);
                    GameObject pillar = Spawn("SM_Wall_Pillar", group, group.InverseTransformPoint(joint), FacingYaw(d, joint, center) - group.eulerAngles.y, Vector3.one);
                    pillar.name = "墙柱_" + (++pillarIndex);
                }
            }
        }
        for (int i = 0; i < segIndex; i++) count("墙段");
        for (int i = 0; i < pillarIndex; i++) count("墙柱");
    }

    // 模型的 +X 沿墙的方向，正面（-Z）朝向 center
    private static float FacingYaw(Vector3 along, Vector3 at, Vector3 center)
    {
        float yaw = Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg;
        Vector3 front = Quaternion.Euler(0, yaw, 0) * Vector3.back;
        Vector3 toCenter = center - at;
        toCenter.y = 0;
        return Vector3.Dot(front, toCenter) < 0 ? yaw + 180f : yaw;
    }

    // ───────────── 地面贴图：白模地面、山崖换成可平铺贴图（第三轮，Antigravity 制作） ─────────────

    private const string TileRoot = ModelRoot + "/Tiling";

    // 贴图名 → 一张贴图代表的实际尺寸（米）
    private static readonly Dictionary<string, float> TileSizes = new Dictionary<string, float>
    {
        { "Flagstone", 4f }, { "PlazaTile", 4f }, { "ArenaTile", 6f }, { "YardDirt", 4f }, { "CliffRock", 6f }, { "PathStrip", 6f },
    };

    // 按物体名决定用哪张贴图（名字来自 DemoSceneBuilder），重复执行时也能认出已经换过的物体
    private static string TileFor(string objectName)
    {
        if (objectName == "地面") return "Flagstone";
        if (objectName == "广场地砖" || objectName == "纹饰内圈" || objectName == "引导员平台") return "PlazaTile";
        if (objectName == "训练地坪") return "YardDirt";
        if (objectName.StartsWith("石路")) return "PathStrip";
        if (objectName.StartsWith("山崖_")) return "CliffRock";
        if (objectName == "场地地坪" || objectName == "中心地坪") return "ArenaTile";
        return null;
    }

    private static void EnsureTileMaterials(List<string> report)
    {
        EnsureFolder(TileRoot + "/Materials");
        foreach (var pair in TileSizes)
        {
            string basePath = $"{TileRoot}/Textures/T_{pair.Key}_BaseColor.png";
            string normalPath = $"{TileRoot}/Textures/T_{pair.Key}_Normal.png";
            SetupTileTexture(basePath, false);
            SetupTileTexture(normalPath, true);
            string matPath = $"{TileRoot}/Materials/M_Tile_{pair.Key}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
                mat.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.94f, 1f)); // 想调整地面明暗就改这个颜色（只在新建时设）
                mat.SetFloat("_Smoothness", 0.15f);
                mat.SetFloat("_Metallic", 0f);
                report.Add("新建地面材质 " + matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }

    private static void SetupTileTexture(string path, bool normal)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException("找不到 " + path);
        bool changed = false;
        if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
        if (importer.anisoLevel < 8) { importer.anisoLevel = 8; changed = true; } // 地面多是斜着看，各向异性过滤让远处不糊
        if (changed) importer.SaveAndReimport();
    }

    // 白模方块和圆盘的 UV 是 0～1 拉满整个面，铺贴图会被拉伸。这里按世界坐标重算 UV（每个面按朝向投影，1 张贴图 = TileSizes 米），
    // 生成新网格存到场景同名目录的 TiledMeshes 下，相邻物体的贴图也能接上。石路用条带贴图：横向 0～1 是整条路宽，纵向按长度重复。
    private static void TileSurfaces(Scene scene, string scenePath, Action<string> count)
    {
        string meshDir = scenePath.Substring(0, scenePath.Length - ".unity".Length) + "/TiledMeshes";
        foreach (MeshRenderer renderer in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(renderer)) continue;
            string tile = TileFor(renderer.name);
            var filter = renderer.GetComponent<MeshFilter>();
            if (tile == null || filter == null || filter.sharedMesh == null) continue;
            EnsureFolder(meshDir);
            Mesh mesh = BuildTiledMesh(filter.sharedMesh, renderer.transform, TileSizes[tile], tile == "PathStrip");
            string meshPath = $"{meshDir}/{renderer.name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
                existing = mesh;
            }
            else if (existing != mesh)
            {
                existing.Clear();
                existing.vertices = mesh.vertices;
                existing.normals = mesh.normals;
                existing.uv = mesh.uv;
                existing.triangles = mesh.triangles;
                existing.RecalculateTangents();
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            filter.sharedMesh = existing;
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{TileRoot}/Materials/M_Tile_{tile}.mat");
            count("地面贴图·" + tile);
        }
        AssetDatabase.SaveAssets();
    }

    private static Mesh BuildTiledMesh(Mesh source, Transform t, float tileSize, bool strip)
    {
        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        var uv = new Vector2[vertices.Length];
        Vector3 scale = t.lossyScale;
        bool longAlongX = scale.x > scale.z;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 w = t.TransformPoint(vertices[i]);
            Vector3 n = t.TransformDirection(normals[i]);
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (strip && ay >= ax && ay >= az)
            {
                // 条带：横向按物体自身坐标归一到 0～1，纵向按世界长度
                Vector3 local = vertices[i];
                float across = (longAlongX ? local.z : local.x) + 0.5f;
                float along = longAlongX ? w.x : w.z;
                uv[i] = new Vector2(across, along / tileSize);
            }
            else if (ay >= ax && ay >= az) uv[i] = new Vector2(w.x, w.z) / tileSize;  // 顶面、底面
            else if (ax >= az) uv[i] = new Vector2(w.z, w.y) / tileSize;              // 朝 ±X 的侧面：横向沿 Z，纵向沿高度（岩层保持水平）
            else uv[i] = new Vector2(w.x, w.y) / tileSize;                            // 朝 ±Z 的侧面
        }
        var mesh = new Mesh { name = "Tiled_" + t.name };
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.triangles = source.triangles;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // 关键路径：出生点到任务目标、敌人到巡逻点、刷怪点之间
    private static List<(string label, Func<Vector3?> from, Func<Vector3?> to)> Routes(string tag)
    {
        Func<Vector3?> At(Vector3 p) => () => p;
        Func<Vector3?> Obj(string name, Vector3 offset = default) => () =>
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform.position + offset : (Vector3?)null;
        };
        var routes = new List<(string, Func<Vector3?>, Func<Vector3?>)>();
        if (tag == "demo")
        {
            Vector3 spawn = new Vector3(0, 0, -10);
            routes.Add(("出生点 → 千人律者_A", At(spawn), Obj("千人律者_A")));
            routes.Add(("出生点 → 千人律者_B", At(spawn), Obj("千人律者_B")));
            routes.Add(("出生点 → 训练木桩旁", At(spawn), Obj("训练木桩", new Vector3(2, 0, 0))));
            routes.Add(("出生点 → 演示引导员", At(spawn), At(new Vector3(3.5f, 0, -2f))));
            routes.Add(("出生点 → 祭坛前", At(spawn), At(new Vector3(0, 0, 66))));
            for (int i = 1; i <= 4; i++)
            {
                routes.Add(($"千人律者_A → A_{i}", Obj("千人律者_A"), Obj($"Env/巡逻点/A_{i}")));
                routes.Add(($"千人律者_B → B_{i}", Obj("千人律者_B"), Obj($"Env/巡逻点/B_{i}")));
            }
        }
        else
        {
            Vector3 spawn = new Vector3(0, 0, -30);
            for (int i = 1; i <= 4; i++)
                routes.Add(($"出生点 → 刷怪点_{i}", At(spawn), At(new[] { new Vector3(0, 0, 8), new Vector3(8, 0, 0), new Vector3(0, 0, -8), new Vector3(-8, 0, 0) }[i - 1])));
            routes.Add(("刷怪点_1 → 刷怪点_3（绕过装置）", At(new Vector3(0, 0, 8)), At(new Vector3(0, 0, -8))));
            routes.Add(("出生点 → 东北角", At(spawn), At(new Vector3(30, 0, 30))));
        }
        return routes;
    }

    private static Dictionary<string, string> MeasureRoutes(List<(string label, Func<Vector3?> from, Func<Vector3?> to)> routes)
    {
        var result = new Dictionary<string, string>();
        foreach (var (label, from, to) in routes)
        {
            Vector3? a = from();
            Vector3? b = to();
            if (a == null || b == null)
            {
                result[label] = "找不到端点";
                continue;
            }
            if (!NavMesh.SamplePosition(a.Value, out NavMeshHit ha, 1.5f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(b.Value, out NavMeshHit hb, 1.5f, NavMesh.AllAreas))
            {
                result[label] = "端点不在 NavMesh 上";
                continue;
            }
            var path = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
            float length = 0;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            result[label] = path.status == NavMeshPathStatus.PathComplete ? $"通 {length:F1} 米" : $"不通（{path.status}）";
        }
        return result;
    }

    // 机位和 DemoSceneBuilder 的检查截图相同，另加几张近景；开后处理，看得到 Bloom
    private static void Capture(string tag, string stage)
    {
        var shots = new List<(string name, Vector3 pos, Vector3 target, bool ortho, float size)>();
        if (tag == "demo")
        {
            shots.Add(("top", new Vector3(0, 120, 27.5f), new Vector3(0, 0, 27.5f), true, 33f));
            shots.Add(("yard", new Vector3(-6, 6, -15), new Vector3(-12, 0.5f, -3), false, 0));
            shots.Add(("corridor", new Vector3(0, 4, 6), new Vector3(0, 2.5f, 34), false, 0));
            shots.Add(("gate", new Vector3(3, 2.5f, 24), new Vector3(0, 3.5f, 34), false, 0));
            shots.Add(("arena", new Vector3(0, 15, 30), new Vector3(0, 0, 55), false, 0));
            shots.Add(("altar", new Vector3(5, 4, 58), new Vector3(0, 2, 70), false, 0));
            shots.Add(("plaza", new Vector3(0, 7, -21), new Vector3(0, 0, -6), false, 0));
        }
        else
        {
            shots.Add(("top", new Vector3(0, 120, 0), new Vector3(0, 0, 0), true, 48f));
            shots.Add(("device", new Vector3(9, 5, -10), new Vector3(0, 2.8f, 0), false, 0));
            shots.Add(("corner", new Vector3(-27, 5, -29), new Vector3(-37, 1, -36), false, 0));
            shots.Add(("wall", new Vector3(-30, 4, -36), new Vector3(-44, 1.5f, -24), false, 0));
        }
        foreach (var s in shots)
        {
            Quaternion rot = s.ortho
                ? Quaternion.LookRotation(Vector3.down, tag == "demo" ? Vector3.left : Vector3.forward)
                : Quaternion.LookRotation(s.target - s.pos, Vector3.up);
            Shot($"{ReportDir}/{tag}_{s.name}_{stage}.png", s.pos, rot, s.ortho, s.size);
        }
    }

    private static void Shot(string file, Vector3 pos, Quaternion rot, bool ortho, float orthoSize)
    {
        const int width = 1600;
        const int height = 900;
        var camGo = new GameObject("__ShotCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.orthographic = ortho;
        cam.orthographicSize = orthoSize;
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 500f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        for (int i = 0; i < 2; i++) cam.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(camGo);
    }
}
#endif
