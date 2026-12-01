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
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty)
                {
                    report.Add($"中止：场景 {open.name} 有没保存的修改，先保存再执行。");
                    return;
                }
            }
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false; // 截图时材质不画成占位色
            try
            {
                ProcessScene(DemoScenePath, "demo", report);
                ProcessScene(PracticeScenePath, "practice", report);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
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
        }
        else
        {
            shots.Add(("top", new Vector3(0, 120, 0), new Vector3(0, 0, 0), true, 48f));
            shots.Add(("device", new Vector3(9, 5, -10), new Vector3(0, 2.8f, 0), false, 0));
            shots.Add(("corner", new Vector3(-27, 5, -29), new Vector3(-37, 1, -36), false, 0));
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
