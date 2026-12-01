#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// 由 Claude Code 编写：按用户要求搭建演示场景 DemoScene 和练习场 PracticeScene（11-30）。
// 只在编辑器里运行，不改任何玩法脚本。做法：复制 GMScene 作为模板，保留已经配好的玩家、Cinemachine 相机、
// 灯光、后处理和 Main，删掉测试用的地面和方块，再用基础几何体搭地形、放置 NPC 与敌人，最后烘焙 NavMesh。
// 演示场景用到的配置：任务 1（击败 2 只千人律者 → 回去找 2 号 NPC）、2 号 NPC"演示引导员"、2 号敌人"训练木桩"，
// 都写在 Resources/GameData 的 SO 里；对白在 StreamingAssets/Dialogue/Npc/2。
// 重新生成会覆盖整个场景文件，手动改过的内容会丢失，所以菜单里会先确认。
public static class DemoSceneBuilder
{
    private const string TemplateScene = "Assets/Scenes/GMScene.unity";
    private const string DemoScenePath = "Assets/Scenes/DemoScene.unity";
    private const string PracticeScenePath = "Assets/Scenes/PracticeScene.unity";
    private const string MaterialDir = "Assets/Scenes/Materials";
    private const string EnemyPrefabPath = "Assets/Resources/Prefab/Enemy/千人律者.prefab";

    private const int DemoNpcId = 2;
    private const int DummyEnemyId = 2;

    private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    [MenuItem("Tools/场景搭建/重新生成演示场景 DemoScene")]
    private static void BuildDemoFromMenu()
    {
        if (!ConfirmOverwrite(DemoScenePath))
            return;
        BuildDemoScene();
    }

    [MenuItem("Tools/场景搭建/重新生成练习场 PracticeScene")]
    private static void BuildPracticeFromMenu()
    {
        if (!ConfirmOverwrite(PracticeScenePath))
            return;
        BuildPracticeScene();
    }

    // 命令行入口：Unity.exe -batchmode -projectPath <工程> -executeMethod DemoSceneBuilder.BuildAllFromCommandLine [-shotDir <截图目录>] -quit
    public static void BuildAllFromCommandLine()
    {
        BuildDemoScene();
        BuildPracticeScene();
        string shotDir = GetArg("-shotDir");
        if (!string.IsNullOrEmpty(shotDir))
            CaptureShots(shotDir);
    }

    // 只截图，不重新生成
    public static void CaptureFromCommandLine()
    {
        CaptureShots(GetArg("-shotDir"));
    }

    private static bool ConfirmOverwrite(string path)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return false;
        if (!File.Exists(path))
            return true;
        return EditorUtility.DisplayDialog("重新生成场景", path + " 已存在，重新生成会覆盖整个场景（手动改动会丢失）。继续吗？", "覆盖", "取消");
    }

    // ───────────────────────────── 演示场景 ─────────────────────────────

    public static void BuildDemoScene()
    {
        CreateMaterials();
        Scene scene = CopyTemplate(DemoScenePath);
        TemplateParts parts = CleanTemplate(scene, true);

        Transform env = new GameObject("Env").transform;
        SceneManager.MoveGameObjectToScene(env.gameObject, scene);
        BuildDemoEnvironment(env);

        Transform patrolRoot = Group("巡逻点", env, Vector3.zero);
        Transform[] patrolA = Points(patrolRoot, "A", new Vector3(-16, 0, 44), new Vector3(-6, 0, 44), new Vector3(-6, 0, 60), new Vector3(-16, 0, 60));
        Transform[] patrolB = Points(patrolRoot, "B", new Vector3(6, 0, 44), new Vector3(16, 0, 44), new Vector3(16, 0, 60), new Vector3(6, 0, 60));

        // 玩家与相机：出生在广场南侧，面朝北边的通道
        Vector3 spawn = new Vector3(0, 0, -10);
        PlacePlayer(parts, spawn);

        // NPC：广场东侧的小平台上
        SetupNpc(parts.npc, new Vector3(5.5f, 0f, -2f), 0.15f);

        // 敌人：两只巡逻的千人律者是任务目标；训练木桩只挨打不行动，用独立的敌人配置（血量高、不计入任务）
        GameObject enemyA = parts.patrolEnemies.Count > 0 ? parts.patrolEnemies[0] : InstantiateEnemy(scene);
        GameObject enemyB = parts.patrolEnemies.Count > 1 ? parts.patrolEnemies[1] : InstantiateEnemy(scene);
        CopyCollider(enemyA, enemyB);
        SetupEnemy(enemyA, "千人律者_A", new Vector3(-11, 0, 48), 180f, 1, false, patrolA);
        SetupEnemy(enemyB, "千人律者_B", new Vector3(11, 0, 56), 180f, 1, false, patrolB);
        for (int i = 2; i < parts.patrolEnemies.Count; i++)
            Object.DestroyImmediate(parts.patrolEnemies[i]);

        GameObject dummy = parts.woodenEnemy != null ? parts.woodenEnemy : InstantiateEnemy(scene);
        SetupEnemy(dummy, "训练木桩", new Vector3(-18, 0, -4), 90f, DummyEnemyId, true, new Transform[0]);

        NavMeshSurface surface = CreateNavSurface(env);
        BakeNavMesh(surface, DemoScenePath);

        // 校验：玩家出生点能走到两块巡逻区和木桩，敌人能走到自己的每个巡逻点
        ValidatePath("出生点 → 千人律者_A", spawn, enemyA.transform.position);
        ValidatePath("出生点 → 千人律者_B", spawn, enemyB.transform.position);
        ValidatePath("出生点 → 训练木桩", spawn, dummy.transform.position + new Vector3(2, 0, 0));
        ValidatePath("出生点 → 演示引导员", spawn, new Vector3(3.5f, 0, -2f));
        foreach (Transform p in patrolA)
            ValidatePath("千人律者_A → " + p.name, enemyA.transform.position, p.position);
        foreach (Transform p in patrolB)
            ValidatePath("千人律者_B → " + p.name, enemyB.transform.position, p.position);

        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneBuilder] 演示场景已生成：" + DemoScenePath);
    }

    private static void BuildDemoEnvironment(Transform env)
    {
        Transform terrain = Group("地形", env, Vector3.zero);
        Box("地面", terrain, new Vector3(0, -0.5f, 27.5f), new Vector3(60, 1, 96), "Ground");
        Transform walls = Group("边界墙", terrain, Vector3.zero);
        Box("南墙", walls, new Vector3(0, 1.5f, -20f), new Vector3(60, 3, 1), "Wall");
        Box("北墙", walls, new Vector3(0, 1.5f, 75f), new Vector3(60, 3, 1), "Wall");
        Box("西墙", walls, new Vector3(-29.5f, 1.5f, 27.5f), new Vector3(1, 3, 96), "Wall");
        Box("东墙", walls, new Vector3(29.5f, 1.5f, 27.5f), new Vector3(1, 3, 96), "Wall");

        // 出生广场：玩家出生点、演示引导员
        Transform plaza = Group("出生广场", env, Vector3.zero);
        Disc("广场地砖", plaza, new Vector3(0, 0, -5), 10f, 0.02f, "Plaza", false);
        Disc("纹饰外圈", plaza, new Vector3(0, 0, -5), 3.2f, 0.03f, "Inlay", false);
        Disc("纹饰内圈", plaza, new Vector3(0, 0, -5), 2.7f, 0.035f, "Plaza", false);
        Disc("引导员平台", plaza, new Vector3(5.5f, 0, -2), 1.4f, 0.15f, "Stone", true);
        Lamp(plaza, "灯柱_西南", new Vector3(-9, 0, -14));
        Lamp(plaza, "灯柱_东南", new Vector3(9, 0, -14));
        Lamp(plaza, "灯柱_西北", new Vector3(-9, 0, 4));
        Lamp(plaza, "灯柱_东北", new Vector3(9, 0, 4));

        // 训练角：广场西侧，木桩在这里，三面围栏、朝广场开口
        Transform yard = Group("训练角", env, new Vector3(-18, 0, -4));
        Box("训练地坪", yard, new Vector3(0, 0.01f, 0), new Vector3(10, 0.02f, 10), "Path", false);
        Fence(yard, "围栏_西", new Vector3(-5, 0, -5), new Vector3(-5, 0, 5));
        Fence(yard, "围栏_北", new Vector3(-5, 0, 5), new Vector3(5, 0, 5));
        Fence(yard, "围栏_南", new Vector3(-5, 0, -5), new Vector3(5, 0, -5));
        Box("兵器架", yard, new Vector3(-4.2f, 0.6f, 2.5f), new Vector3(0.4f, 1.2f, 2.2f), "Wood");
        Box("兵器架_横杆", yard, new Vector3(-4.2f, 1.25f, 2.5f), new Vector3(0.5f, 0.1f, 2.4f), "DarkMetal", false);

        // 东侧小景：树和石头，填补空地
        Transform garden = Group("东侧小景", env, Vector3.zero);
        Tree(garden, "树_1", new Vector3(16, 0, -14), 1.0f);
        Tree(garden, "树_2", new Vector3(22, 0, -7), 1.2f);
        Tree(garden, "树_3", new Vector3(25, 0, -16), 0.9f);
        Tree(garden, "树_4", new Vector3(19, 0, 1), 1.1f);
        Rock(garden, "石_1", new Vector3(24, 0, 0), new Vector3(2.4f, 1.6f, 2f), 25f, 6f, "Stone");
        Rock(garden, "石_2", new Vector3(14.5f, 0, -5), new Vector3(1.4f, 0.9f, 1.2f), -15f, 4f, "Stone");
        Tree(garden, "树_5", new Vector3(-24, 0, -15), 1.0f);
        Rock(garden, "石_3", new Vector3(-25, 0, 4), new Vector3(2.2f, 1.4f, 1.8f), 40f, 5f, "Stone");

        // 北侧通道：两侧是山崖，中间一条石路通往战斗场地
        Transform corridor = Group("北侧通道", env, Vector3.zero);
        Box("石路", corridor, new Vector3(0, 0.01f, 19.5f), new Vector3(6, 0.02f, 29), "Path", false);
        Box("山崖_西1", corridor, new Vector3(-17.5f, 1.75f, 14f), new Vector3(25, 3.5f, 12), "Cliff");
        Box("山崖_西2", corridor, new Vector3(-18f, 2.5f, 27f), new Vector3(24, 5f, 15), "Cliff2");
        Box("山崖_东1", corridor, new Vector3(17.5f, 2.25f, 13.5f), new Vector3(25, 4.5f, 11), "Cliff2");
        Box("山崖_东2", corridor, new Vector3(18f, 1.9f, 26.5f), new Vector3(24, 3.8f, 16), "Cliff");
        Rock(corridor, "崖石_1", new Vector3(-5.6f, 0, 20f), new Vector3(1.6f, 2.2f, 2.4f), 20f, 8f, "Stone");
        Rock(corridor, "崖石_2", new Vector3(5.8f, 0, 9f), new Vector3(1.4f, 1.8f, 2f), -30f, 6f, "Stone");
        for (int i = 0; i < 4; i++)
        {
            float z = 10 + i * 6;
            Pillar(corridor, "路柱_西" + (i + 1), new Vector3(-4.2f, 0, z), 2.6f);
            Pillar(corridor, "路柱_东" + (i + 1), new Vector3(4.2f, 0, z), 2.6f);
        }
        Transform gate = Group("场地入口", corridor, new Vector3(0, 0, 34));
        Box("门柱_西", gate, new Vector3(-3.6f, 2.75f, 0), new Vector3(1.2f, 5.5f, 1.2f), "Stone");
        Box("门柱_东", gate, new Vector3(3.6f, 2.75f, 0), new Vector3(1.2f, 5.5f, 1.2f), "Stone");
        Box("门楣", gate, new Vector3(0, 5.9f, 0), new Vector3(8.4f, 0.8f, 1.4f), "DarkMetal");
        Box("门楣光带", gate, new Vector3(0, 5.46f, 0), new Vector3(6f, 0.1f, 1.45f), "GlowCyan", false);
        Gem("门楣星石", gate, new Vector3(0, 6.9f, 0), 0.6f, "GlowCyan");

        // 战斗场地：中间一排石头把东西两块巡逻区隔开，北端是祭坛
        Transform arena = Group("战斗场地", env, Vector3.zero);
        Box("场地边框", arena, new Vector3(0, 0.0075f, 55), new Vector3(47, 0.015f, 37), "Inlay", false);
        Box("场地地坪", arena, new Vector3(0, 0.01f, 55), new Vector3(46, 0.02f, 36), "Arena", false);
        Rock(arena, "隔石_1", new Vector3(0, 0, 46), new Vector3(2.6f, 3.2f, 3.4f), 15f, 4f, "Cliff");
        Rock(arena, "隔石_2", new Vector3(0.5f, 0, 54), new Vector3(3f, 2.6f, 3f), -20f, 5f, "Cliff2");
        Rock(arena, "隔石_3", new Vector3(-0.4f, 0, 62), new Vector3(2.4f, 3.6f, 3.2f), 35f, 3f, "Cliff");
        BrokenPillar(arena, "断柱_西南", new Vector3(-21, 0, 41), 3.5f);
        BrokenPillar(arena, "断柱_东南", new Vector3(21, 0, 41), 2.2f);
        BrokenPillar(arena, "断柱_西北", new Vector3(-21, 0, 69), 2.8f);
        BrokenPillar(arena, "断柱_东北", new Vector3(21, 0, 69), 4f);
        Lamp(arena, "灯柱_西1", new Vector3(-25, 0, 47));
        Lamp(arena, "灯柱_西2", new Vector3(-25, 0, 63));
        Lamp(arena, "灯柱_东1", new Vector3(25, 0, 47));
        Lamp(arena, "灯柱_东2", new Vector3(25, 0, 63));
        Transform altar = Group("祭坛", arena, new Vector3(0, 0, 70));
        Box("祭坛底座", altar, new Vector3(0, 0.25f, 0), new Vector3(7, 0.5f, 3.5f), "Stone");
        Box("祭坛台面", altar, new Vector3(0, 0.6f, 0), new Vector3(4.5f, 0.2f, 2.5f), "DarkMetal");
        Gem("星核", altar, new Vector3(0, 2.6f, 0), 1.3f, "GlowCyan");
        PointLight(altar, "星核光", new Vector3(0, 2.8f, 0), new Color(0.45f, 0.85f, 1f), 10f, 3f);
    }

    // ───────────────────────────── 练习场 ─────────────────────────────

    public static void BuildPracticeScene()
    {
        CreateMaterials();
        Scene scene = CopyTemplate(PracticeScenePath);
        TemplateParts parts = CleanTemplate(scene, false);

        Transform env = new GameObject("Env").transform;
        SceneManager.MoveGameObjectToScene(env.gameObject, scene);

        Transform terrain = Group("地形", env, Vector3.zero);
        Box("地面", terrain, new Vector3(0, -0.5f, 0), new Vector3(90, 1, 90), "Ground");
        Transform walls = Group("边界墙", terrain, Vector3.zero);
        Box("南墙", walls, new Vector3(0, 1.5f, -44.5f), new Vector3(90, 3, 1), "Wall");
        Box("北墙", walls, new Vector3(0, 1.5f, 44.5f), new Vector3(90, 3, 1), "Wall");
        Box("西墙", walls, new Vector3(-44.5f, 1.5f, 0), new Vector3(1, 3, 90), "Wall");
        Box("东墙", walls, new Vector3(44.5f, 1.5f, 0), new Vector3(1, 3, 90), "Wall");

        Transform floor = Group("地坪", env, Vector3.zero);
        Disc("中心地坪边框", floor, Vector3.zero, 15f, 0.015f, "Inlay", false);
        Disc("中心地坪", floor, Vector3.zero, 14.4f, 0.02f, "Arena", false);
        Box("石路_南", floor, new Vector3(0, 0.01f, -29f), new Vector3(5, 0.02f, 29), "Path", false);
        Box("石路_北", floor, new Vector3(0, 0.01f, 29f), new Vector3(5, 0.02f, 29), "Path", false);
        Box("石路_西", floor, new Vector3(-29f, 0.01f, 0), new Vector3(29, 0.02f, 5), "Path", false);
        Box("石路_东", floor, new Vector3(29f, 0.01f, 0), new Vector3(29, 0.02f, 5), "Path", false);

        Transform decor = Group("场边装饰", env, Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            float angle = (22.5f + 45f * i) * Mathf.Deg2Rad;
            Lamp(decor, "灯柱_" + (i + 1), new Vector3(Mathf.Sin(angle) * 31f, 0, Mathf.Cos(angle) * 31f));
        }
        Vector3[] corners = { new Vector3(-37, 0, -37), new Vector3(37, 0, -37), new Vector3(-37, 0, 37), new Vector3(37, 0, 37) };
        for (int i = 0; i < corners.Length; i++)
        {
            Transform corner = Group("角落_" + (i + 1), decor, corners[i]);
            Rock(corner, "石_1", new Vector3(0, 0, 0), new Vector3(3.2f, 2.4f, 2.8f), 20f + i * 37f, 6f, "Cliff");
            Rock(corner, "石_2", new Vector3(2.4f, 0, 1.6f), new Vector3(1.6f, 1.2f, 1.4f), -10f + i * 23f, 8f, "Stone");
            BrokenPillar(corner, "断柱", new Vector3(-2.2f, 0, 2.4f), 2.4f + i * 0.5f);
        }

        // 中间的设备：后续由用户做成自动刷怪；这里只放外观、碰撞和刷怪点、巡逻点的空物体
        Transform device = Group("刷怪装置", env, Vector3.zero);
        Disc("底座", device, Vector3.zero, 4.5f, 0.5f, "Stone", true);
        Disc("底座光环", device, new Vector3(0, 0.5f, 0), 3.2f, 0.06f, "GlowCyan", false);
        Disc("二层台", device, new Vector3(0, 0.5f, 0), 3f, 0.5f, "DarkMetal", true);
        Post("核心柱", device, new Vector3(0, 1f, 0), 0.8f, 3.2f, "Metal");
        Disc("核心柱顶", device, new Vector3(0, 4.2f, 0), 1.05f, 0.25f, "DarkMetal", false);
        for (int i = 0; i < 4; i++)
        {
            float angle = (45f + 90f * i) * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Sin(angle) * 2.1f, 1f, Mathf.Cos(angle) * 2.1f);
            Box("导能柱_" + (i + 1), device, p + new Vector3(0, 0.7f, 0), new Vector3(0.35f, 1.4f, 0.35f), "DarkMetal");
            Gem("导能柱灯_" + (i + 1), device, p + new Vector3(0, 1.65f, 0), 0.3f, "GlowCyan");
        }
        Gem("能量水晶", device, new Vector3(0, 5.6f, 0), 1.5f, "GlowCyan");
        for (int i = 0; i < 6; i++)
        {
            float angle = 60f * i * Mathf.Deg2Rad;
            Gem("环绕碎片_" + (i + 1), device, new Vector3(Mathf.Sin(angle) * 1.9f, 5.6f + (i % 2 == 0 ? 0.25f : -0.25f), Mathf.Cos(angle) * 1.9f), 0.35f, "GlowPurple");
        }
        PointLight(device, "装置光", new Vector3(0, 5.2f, 0), new Color(0.45f, 0.85f, 1f), 16f, 4f);

        Transform spawnRoot = Group("刷怪点", device, Vector3.zero);
        Vector3[] spawnPos = { new Vector3(0, 0, 8), new Vector3(8, 0, 0), new Vector3(0, 0, -8), new Vector3(-8, 0, 0) };
        for (int i = 0; i < spawnPos.Length; i++)
        {
            Transform point = Group("刷怪点_" + (i + 1), spawnRoot, spawnPos[i]);
            Disc("标记", point, Vector3.zero, 0.7f, 0.03f, "Inlay", false);
        }
        Transform patrolRoot = Group("巡逻点", device, Vector3.zero);
        Points(patrolRoot, "P", new Vector3(-12, 0, -12), new Vector3(12, 0, -12), new Vector3(12, 0, 12), new Vector3(-12, 0, 12));

        Vector3 spawn = new Vector3(0, 0, -30);
        PlacePlayer(parts, spawn);

        NavMeshSurface surface = CreateNavSurface(env);
        BakeNavMesh(surface, PracticeScenePath);

        foreach (Vector3 p in spawnPos)
            ValidatePath("出生点 → 刷怪点 " + p, spawn, p);
        ValidatePath("刷怪点 → 对面刷怪点", spawnPos[0], spawnPos[2]);
        ValidatePath("出生点 → 东北角", spawn, new Vector3(30, 0, 30));

        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneBuilder] 练习场已生成：" + PracticeScenePath);
    }

    // ───────────────────────────── 模板处理 ─────────────────────────────

    private class TemplateParts
    {
        public GameObject player;
        public GameObject npc;
        public Transform freeLook;
        public Transform mainCamera;
        public readonly List<GameObject> patrolEnemies = new List<GameObject>();
        public GameObject woodenEnemy;
    }

    private static Scene CopyTemplate(string path)
    {
        if (File.Exists(path))
            AssetDatabase.DeleteAsset(path);
        if (!AssetDatabase.CopyAsset(TemplateScene, path))
            throw new System.Exception("复制模板场景失败：" + path);
        return EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
    }

    // 保留玩家、相机、灯光、后处理、Main；演示场景另外保留 NPC 和千人律者（沿用 GMScene 里调过的碰撞体），其余删除
    private static TemplateParts CleanTemplate(Scene scene, bool keepNpcAndEnemies)
    {
        TemplateParts parts = new TemplateParts();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<PlayerController>(true) != null)
            {
                parts.player = root;
                continue;
            }
            EnemyObject enemy = root.GetComponentInChildren<EnemyObject>(true);
            if (enemy != null)
            {
                GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(root);
                bool isTarget = source != null && AssetDatabase.GetAssetPath(source) == EnemyPrefabPath;
                if (keepNpcAndEnemies && isTarget)
                {
                    EnemyAI ai = root.GetComponentInChildren<EnemyAI>(true);
                    if (ai != null && ai.isWooden && parts.woodenEnemy == null)
                        parts.woodenEnemy = root;
                    else
                        parts.patrolEnemies.Add(root);
                    continue;
                }
                Debug.Log("[SceneBuilder] 删除模板对象：" + root.name);
                Object.DestroyImmediate(root);
                continue;
            }
            if (root.GetComponent<TestDialogue>() != null)
            {
                if (keepNpcAndEnemies)
                {
                    parts.npc = root;
                    continue;
                }
                Debug.Log("[SceneBuilder] 删除模板对象：" + root.name);
                Object.DestroyImmediate(root);
                continue;
            }
            switch (root.name)
            {
                case "FreeLook Camera":
                    parts.freeLook = root.transform;
                    break;
                case "Main Camera":
                    parts.mainCamera = root.transform;
                    break;
                case "Directional Light":
                case "Global Volume":
                case "Main":
                    break;
                default:
                    Debug.Log("[SceneBuilder] 删除模板对象：" + root.name);
                    Object.DestroyImmediate(root);
                    break;
            }
        }
        if (parts.player == null)
            throw new System.Exception("模板场景里没有找到挂 PlayerController 的玩家");
        if (keepNpcAndEnemies && parts.npc == null)
            throw new System.Exception("模板场景里没有找到挂 TestDialogue 的 NPC");
        return parts;
    }

    private static void PlacePlayer(TemplateParts parts, Vector3 spawn)
    {
        Transform player = parts.player.transform;
        player.position = new Vector3(spawn.x, player.position.y + spawn.y, spawn.z);
        player.rotation = Quaternion.identity;
        PrefabUtility.RecordPrefabInstancePropertyModifications(player);
        Vector3 cameraPos = spawn + new Vector3(0, 2.25f, -4f);
        if (parts.freeLook != null)
        {
            parts.freeLook.position = cameraPos;
            parts.freeLook.rotation = Quaternion.identity;
        }
        if (parts.mainCamera != null)
        {
            parts.mainCamera.position = cameraPos;
            parts.mainCamera.rotation = Quaternion.identity;
        }
    }

    private static void SetupNpc(GameObject npc, Vector3 groundPos, float platformHeight)
    {
        npc.name = "演示引导员";
        Renderer renderer = npc.GetComponent<Renderer>();
        float footOffset = renderer != null ? npc.transform.position.y - renderer.bounds.min.y : 1f;
        npc.transform.position = new Vector3(groundPos.x, groundPos.y + platformHeight + footOffset, groundPos.z);
        npc.transform.rotation = Quaternion.Euler(0, -90f, 0);
        if (renderer != null)
            renderer.sharedMaterial = materials["Npc"];

        SerializedObject so = new SerializedObject(npc.GetComponent<TestDialogue>());
        so.FindProperty("npcId").intValue = DemoNpcId;
        so.FindProperty("currenMissionId").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 头顶的任务标记，只是外观
        float top = renderer != null ? renderer.bounds.max.y : npc.transform.position.y + 1f;
        GameObject marker = Gem("任务标记", npc.transform, Vector3.zero, 0.35f, "Marker");
        marker.transform.position = new Vector3(npc.transform.position.x, top + 0.6f, npc.transform.position.z);
    }

    private static GameObject InstantiateEnemy(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (prefab == null)
            throw new System.Exception("找不到敌人预制体：" + EnemyPrefabPath);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
    }

    // 让新放的千人律者和 GMScene 里实测过的那只使用同样的碰撞体尺寸
    private static void CopyCollider(GameObject from, GameObject to)
    {
        if (from == to)
            return;
        CapsuleCollider src = from.GetComponent<CapsuleCollider>();
        CapsuleCollider dst = to.GetComponent<CapsuleCollider>();
        if (src == null || dst == null)
            return;
        dst.radius = src.radius;
        dst.height = src.height;
        dst.center = src.center;
        PrefabUtility.RecordPrefabInstancePropertyModifications(dst);
    }

    private static void SetupEnemy(GameObject enemy, string name, Vector3 pos, float yaw, int enemyId, bool wooden, Transform[] patrolPoints)
    {
        enemy.name = name;
        enemy.transform.position = pos;
        enemy.transform.rotation = Quaternion.Euler(0, yaw, 0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(enemy.transform);

        SerializedObject objSo = new SerializedObject(enemy.GetComponent<EnemyObject>());
        objSo.FindProperty("enemyId").intValue = enemyId;
        objSo.ApplyModifiedPropertiesWithoutUndo();

        EnemyAI ai = enemy.GetComponent<EnemyAI>();
        ai.enabled = true;
        SerializedObject aiSo = new SerializedObject(ai);
        aiSo.FindProperty("isWooden").boolValue = wooden;
        SerializedProperty points = aiSo.FindProperty("patrolPoints");
        points.arraySize = patrolPoints.Length;
        for (int i = 0; i < patrolPoints.Length; i++)
            points.GetArrayElementAtIndex(i).objectReferenceValue = patrolPoints[i];
        aiSo.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
    }

    // ───────────────────────────── NavMesh ─────────────────────────────

    // 只收集 Default 层的物理碰撞体：地形、墙、装饰物都在 Default 层；玩家（Player 层）和敌人（Enemy 层、NavMeshAgent）不参与烘焙
    private static NavMeshSurface CreateNavSurface(Transform env)
    {
        GameObject go = new GameObject("NavSurface");
        go.transform.SetParent(env, false);
        NavMeshSurface surface = go.AddComponent<NavMeshSurface>();
        surface.agentTypeID = 0;
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = 1 << LayerMask.NameToLayer("Default");
        surface.ignoreNavMeshAgent = true;
        surface.ignoreNavMeshObstacle = true;
        return surface;
    }

    private static void BakeNavMesh(NavMeshSurface surface, string scenePath)
    {
        surface.BuildNavMesh();
        if (surface.navMeshData == null)
            throw new System.Exception("NavMesh 烘焙失败：" + scenePath);
        string dir = scenePath.Substring(0, scenePath.Length - ".unity".Length);
        EnsureFolder(dir);
        string assetPath = dir + "/NavMesh-NavSurface.asset";
        if (File.Exists(assetPath))
            AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(surface.navMeshData, assetPath);
        EditorUtility.SetDirty(surface);
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        Debug.Log($"[SceneBuilder] NavMesh 已烘焙：{assetPath}，三角形 {tri.indices.Length / 3} 个");
    }

    private static void ValidatePath(string label, Vector3 from, Vector3 to)
    {
        if (!NavMesh.SamplePosition(from, out NavMeshHit fromHit, 1.5f, NavMesh.AllAreas))
            throw new System.Exception($"[SceneBuilder] {label}：起点 {from} 不在 NavMesh 上");
        if (!NavMesh.SamplePosition(to, out NavMeshHit toHit, 1.5f, NavMesh.AllAreas))
            throw new System.Exception($"[SceneBuilder] {label}：终点 {to} 不在 NavMesh 上");
        NavMeshPath path = new NavMeshPath();
        NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, path);
        if (path.status != NavMeshPathStatus.PathComplete)
            throw new System.Exception($"[SceneBuilder] {label}：路径不通（{path.status}）");
        float length = 0;
        for (int i = 1; i < path.corners.Length; i++)
            length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        Debug.Log($"[SceneBuilder] 路径检查通过：{label}，长度 {length:F1} 米");
    }

    // ───────────────────────────── 材质 ─────────────────────────────

    private static void CreateMaterials()
    {
        EnsureFolder(MaterialDir);
        materials.Clear();
        Mat("Ground", new Color(0.27f, 0.30f, 0.36f), 0.12f);
        Mat("Plaza", new Color(0.56f, 0.58f, 0.63f), 0.25f);
        Mat("Path", new Color(0.42f, 0.44f, 0.50f), 0.2f);
        Mat("Arena", new Color(0.25f, 0.23f, 0.35f), 0.3f);
        Mat("Wall", new Color(0.18f, 0.20f, 0.26f), 0.1f);
        Mat("Cliff", new Color(0.34f, 0.36f, 0.43f), 0.08f);
        Mat("Cliff2", new Color(0.29f, 0.31f, 0.38f), 0.08f);
        Mat("Stone", new Color(0.47f, 0.49f, 0.55f), 0.15f);
        Mat("Wood", new Color(0.50f, 0.36f, 0.24f), 0.15f);
        Mat("Trunk", new Color(0.36f, 0.27f, 0.21f), 0.1f);
        Mat("Foliage", new Color(0.23f, 0.43f, 0.41f), 0.1f);
        Mat("Metal", new Color(0.62f, 0.66f, 0.74f), 0.55f, 0.7f);
        Mat("DarkMetal", new Color(0.20f, 0.22f, 0.28f), 0.4f, 0.6f);
        Mat("Npc", new Color(0.95f, 0.88f, 0.72f), 0.3f);
        Mat("Inlay", new Color(0.30f, 0.55f, 0.75f), 0.4f, 0f, new Color(0.10f, 0.32f, 0.50f));
        Mat("GlowCyan", new Color(0.45f, 0.90f, 1f), 0.6f, 0f, new Color(0.35f, 1.6f, 2.2f));
        Mat("GlowPurple", new Color(0.72f, 0.48f, 1f), 0.6f, 0f, new Color(1.2f, 0.55f, 2.0f));
        Mat("Lamp", new Color(1f, 0.86f, 0.62f), 0.5f, 0f, new Color(2.4f, 1.7f, 0.8f));
        Mat("Marker", new Color(1f, 0.82f, 0.35f), 0.6f, 0f, new Color(2.6f, 1.8f, 0.4f));
        AssetDatabase.SaveAssets();
    }

    private static void Mat(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null)
    {
        string path = $"{MaterialDir}/M_{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }
        EditorUtility.SetDirty(mat);
        materials[name] = mat;
    }

    // ───────────────────────────── 几何体 ─────────────────────────────

    private static Transform Group(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    private static Transform[] Points(Transform parent, string prefix, params Vector3[] positions)
    {
        Transform[] result = new Transform[positions.Length];
        for (int i = 0; i < positions.Length; i++)
            result[i] = Group(prefix + "_" + (i + 1), parent, positions[i]);
        return result;
    }

    private static GameObject Primitive(PrimitiveType type, string name, Transform parent, string mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshRenderer>().sharedMaterial = materials[mat];
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    // 只做外观的薄片和发光物不投影、不带碰撞体
    private static void MakeVisualOnly(GameObject go)
    {
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    private static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, string mat, bool collider = true, float yaw = 0f)
    {
        GameObject go = Primitive(PrimitiveType.Cube, name, parent, mat);
        go.transform.localPosition = center;
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        go.transform.localScale = size;
        if (!collider)
            MakeVisualOnly(go);
        return go;
    }

    // 圆柱：bottom 为底面中心；需要碰撞时把默认的胶囊碰撞体换成网格碰撞体，扁圆盘才不会变成球形
    private static GameObject Disc(string name, Transform parent, Vector3 bottom, float radius, float height, string mat, bool collider)
    {
        GameObject go = Primitive(PrimitiveType.Cylinder, name, parent, mat);
        go.transform.localPosition = bottom + new Vector3(0, height * 0.5f, 0);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        if (collider)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.AddComponent<MeshCollider>();
        }
        else
        {
            MakeVisualOnly(go);
        }
        return go;
    }

    // 细高的圆柱保留胶囊碰撞体
    private static GameObject Post(string name, Transform parent, Vector3 bottom, float radius, float height, string mat)
    {
        GameObject go = Primitive(PrimitiveType.Cylinder, name, parent, mat);
        go.transform.localPosition = bottom + new Vector3(0, height * 0.5f, 0);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        return go;
    }

    private static GameObject Sphere(string name, Transform parent, Vector3 center, float diameter, string mat)
    {
        GameObject go = Primitive(PrimitiveType.Sphere, name, parent, mat);
        go.transform.localPosition = center;
        go.transform.localScale = Vector3.one * diameter;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // 竖直拉长的菱形水晶：立方体对角线朝上，再由父物体在竖直方向拉长
    private static GameObject Gem(string name, Transform parent, Vector3 center, float size, string mat)
    {
        Transform root = Group(name, parent, center);
        root.localScale = new Vector3(size, size * 1.6f, size);
        GameObject go = Primitive(PrimitiveType.Cube, "水晶", root, mat);
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.one.normalized, Vector3.up);
        go.transform.localScale = Vector3.one * 0.75f;
        MakeVisualOnly(go);
        GameObjectUtility.SetStaticEditorFlags(go, (StaticEditorFlags)0);
        return root.gameObject;
    }

    // 石头：一大一小两块错开叠放，轮廓比单个方块自然
    private static void Rock(Transform parent, string name, Vector3 bottom, Vector3 size, float yaw, float tilt, string mat)
    {
        Transform t = Group(name, parent, bottom);
        t.localRotation = Quaternion.Euler(0, yaw, 0);
        GameObject main = Primitive(PrimitiveType.Cube, "主体", t, mat);
        main.transform.localPosition = new Vector3(0, size.y * 0.5f - 0.15f, 0);
        main.transform.localRotation = Quaternion.Euler(tilt, 0, tilt * 0.6f);
        main.transform.localScale = size;
        GameObject side = Primitive(PrimitiveType.Cube, "侧块", t, mat == "Cliff" ? "Cliff2" : "Cliff");
        side.transform.localPosition = new Vector3(size.x * 0.45f, size.y * 0.3f - 0.1f, -size.z * 0.3f);
        side.transform.localRotation = Quaternion.Euler(-tilt * 1.5f, 35f, tilt * 2f);
        side.transform.localScale = new Vector3(size.x * 0.6f, size.y * 0.6f, size.z * 0.55f);
    }

    private static void Pillar(Transform parent, string name, Vector3 bottom, float height)
    {
        Transform t = Group(name, parent, bottom);
        Box("柱身", t, new Vector3(0, height * 0.5f, 0), new Vector3(0.8f, height, 0.8f), "Stone");
        Box("柱顶", t, new Vector3(0, height + 0.1f, 0), new Vector3(1f, 0.2f, 1f), "DarkMetal");
        Gem("柱灯", t, new Vector3(0, height + 0.55f, 0), 0.32f, "GlowCyan");
    }

    private static void BrokenPillar(Transform parent, string name, Vector3 bottom, float height)
    {
        Transform t = Group(name, parent, bottom);
        Box("柱基", t, new Vector3(0, 0.2f, 0), new Vector3(1.8f, 0.4f, 1.8f), "Stone");
        Box("柱身", t, new Vector3(0, height * 0.5f, 0), new Vector3(1.3f, height, 1.3f), "Cliff");
        GameObject chunk = Box("断块", t, new Vector3(0.9f, 0.3f, 1.1f), new Vector3(1.1f, 0.6f, 0.9f), "Cliff2");
        chunk.transform.localRotation = Quaternion.Euler(8f, 30f, 12f);
    }

    private static void Lamp(Transform parent, string name, Vector3 pos)
    {
        Transform t = Group(name, parent, pos);
        Disc("灯座", t, Vector3.zero, 0.35f, 0.25f, "DarkMetal", false);
        Post("灯杆", t, new Vector3(0, 0.25f, 0), 0.09f, 2.9f, "DarkMetal");
        Box("灯托", t, new Vector3(0, 3.15f, 0), new Vector3(0.5f, 0.08f, 0.5f), "DarkMetal", false);
        GameObject shade = Sphere("灯罩", t, new Vector3(0, 3.45f, 0), 0.42f, "Lamp");
        shade.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void Tree(Transform parent, string name, Vector3 pos, float scale)
    {
        Transform t = Group(name, parent, pos);
        Post("树干", t, Vector3.zero, 0.22f * scale, 2.2f * scale, "Trunk");
        Sphere("树冠", t, new Vector3(0, 2.9f * scale, 0), 2.4f * scale, "Foliage");
        Sphere("树冠_上", t, new Vector3(0.4f * scale, 3.8f * scale, 0.2f * scale), 1.6f * scale, "Foliage");
    }

    // 两点之间的木围栏：每隔约 2.5 米一根立柱，两道横杆
    private static void Fence(Transform parent, string name, Vector3 from, Vector3 to)
    {
        Transform t = Group(name, parent, Vector3.zero);
        float length = Vector3.Distance(from, to);
        int count = Mathf.Max(2, Mathf.RoundToInt(length / 2.5f) + 1);
        for (int i = 0; i < count; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, i / (float)(count - 1));
            Box("立柱_" + (i + 1), t, p + new Vector3(0, 0.55f, 0), new Vector3(0.2f, 1.1f, 0.2f), "Wood");
        }
        Vector3 mid = (from + to) * 0.5f;
        float yaw = Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        Box("横杆_下", t, mid + new Vector3(0, 0.5f, 0), new Vector3(0.08f, 0.12f, length), "Wood", true, yaw);
        Box("横杆_上", t, mid + new Vector3(0, 0.9f, 0), new Vector3(0.08f, 0.12f, length), "Wood", true, yaw);
    }

    private static void PointLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity)
    {
        Transform t = Group(name, parent, localPos);
        Light light = t.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    // ───────────────────────────── 截图（只用于检查布局） ─────────────────────────────

    private static void CaptureShots(string dir)
    {
        if (string.IsNullOrEmpty(dir))
            throw new System.Exception("缺少 -shotDir 参数");
        Directory.CreateDirectory(dir);

        EditorSceneManager.OpenScene(DemoScenePath, OpenSceneMode.Single);
        Shot(Path.Combine(dir, "demo_top.png"), new Vector3(0, 120, 27.5f), Quaternion.LookRotation(Vector3.down, Vector3.left), true, 33f);
        Shot(Path.Combine(dir, "demo_spawn.png"), new Vector3(0, 5.5f, -19), LookAt(new Vector3(0, 5.5f, -19), new Vector3(0, 1, -1)), false, 0);
        Shot(Path.Combine(dir, "demo_yard.png"), new Vector3(-6, 6, -15), LookAt(new Vector3(-6, 6, -15), new Vector3(-12, 0.5f, -3)), false, 0);
        Shot(Path.Combine(dir, "demo_corridor.png"), new Vector3(0, 4, 6), LookAt(new Vector3(0, 4, 6), new Vector3(0, 2.5f, 34)), false, 0);
        Shot(Path.Combine(dir, "demo_arena.png"), new Vector3(0, 15, 30), LookAt(new Vector3(0, 15, 30), new Vector3(0, 0, 55)), false, 0);

        EditorSceneManager.OpenScene(PracticeScenePath, OpenSceneMode.Single);
        Shot(Path.Combine(dir, "practice_top.png"), new Vector3(0, 120, 0), Quaternion.LookRotation(Vector3.down, Vector3.forward), true, 48f);
        Shot(Path.Combine(dir, "practice_spawn.png"), new Vector3(0, 6, -40), LookAt(new Vector3(0, 6, -40), new Vector3(0, 2, 0)), false, 0);
        Shot(Path.Combine(dir, "practice_device.png"), new Vector3(9, 5, -10), LookAt(new Vector3(9, 5, -10), new Vector3(0, 2.8f, 0)), false, 0);
        Debug.Log("[SceneBuilder] 截图已保存到 " + dir);
    }

    private static Quaternion LookAt(Vector3 from, Vector3 to)
    {
        return Quaternion.LookRotation(to - from, Vector3.up);
    }

    private static void Shot(string file, Vector3 pos, Quaternion rot, bool ortho, float orthoSize)
    {
        const int width = 1600;
        const int height = 900;
        GameObject camGo = new GameObject("__ShotCamera");
        camGo.hideFlags = HideFlags.HideAndDontSave;
        Camera cam = camGo.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.orthographic = ortho;
        cam.orthographicSize = orthoSize;
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 500f;
        RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);
    }

    // ───────────────────────────── 工具 ─────────────────────────────

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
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
}
#endif
