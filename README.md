# 星渊回响 · AstralEchoes

一款二次元风格的第三人称动作角色扮演游戏（ARPG）原型，用 Unity 6 / C# 个人开发，目前仍在开发中。它也是作者的本科毕业设计《基于Unity3D的ARPG游戏〈星渊回响〉设计与实现》的工程。

> 作者负责玩法设计和主体代码，格挡、弹反与极限闪避由作者确定规则、Codex 协助实现。Codex 与 Claude Code 还用于代码审查、调试控制台与编辑器工具、部分美术资源处理、文档和仓库管理，分工见[开发方式与 AI 辅助](#开发方式与-ai-辅助)。

游戏只有一个"剧情探索模式"，部分战斗节点会加入"三选一临时 Buff"事件，不做独立的 Roguelite 模式。当前目标是先打通最小可演示闭环：进入场景 → 对话接任务 → 战斗 → 交付任务 → 保存进度。

## 演示

[![ARPG Demo v0.1 实机与架构演示](Docs/Media/demo_v0.1_cover.jpg)](https://www.bilibili.com/video/BV1ABkrz2EGa/)

- **B站实机与架构演示（v0.1 · 2 分 35 秒）**：[点击观看（BV1ABkrz2EGa）](https://www.bilibili.com/video/BV1ABkrz2EGa/)
- 录制于 2026-12-02 Windows Development Build，涵盖开始/加载/暂停/设置/死亡复活流程、基础即时战斗与三层共用 FSM、7 类 ScriptableObject 配置驱动、两阶段任务闭环、事件解耦链路与三选一临时 Buff。该视频未展示后续加入的格挡和极限闪避。

## 现在能玩到什么

第 1～6 条在测试场景 GMScene 中，均有用户实测或 Play Mode 自动检查的记录（详见[功能状态](#功能状态)）：

1. 镜头相对的第三人称移动和冲刺，冲刺结束后带着冲刺速度转入奔跑；三段连段普攻，连段中可以闪避，冲刺时无敌。敌人打中闪避起点的残影可触发极限闪避，世界减速 90%，玩家仍可正常移动和出招；玩家和敌人受击会硬直并打断出招；敌人会巡逻、追击、攻击和脱战返回。玩家和敌人都由状态模式的状态机控制。移动状态按住鼠标右键正面格挡，命中前 0.2 秒内举剑可以弹反普通敌人，格挡时可用方向键转身、Shift 闪避。当前文字和火花用于演示，后续由作者重写。
2. 找 NPC 对话接任务 → 击杀指定怪物 → 回去交付 → 奖励进入背包，交付后再对话不会重复发奖。
3. 击杀怪物获得经验并升级，属性按等级重新计算，HUD 跟着刷新（11-24 属性改为 float 后，实机回归待做，#33）。
4. 打开背包查看持有道具和详情，道具数量有上限。
5. 临时 Buff 按百分比加成攻击、防御或生命上限，时间到了自动移除；打开背包暂停时计时也会暂停。有选择次数时，HUD 上出现 Buff 按钮，打开三选一面板从随机抽出的候选里选一个；目前选择次数只能从调试控制台添加，战斗节点的触发还没接。
6. 任务进度、等级经验和持有道具都写入 JSON 存档；任务进度和等级经验重进游戏后保留已实测。
7. 演示场景 DemoScene 把上面的功能按区域串成一条路线：出生广场接任务 → 训练角打木桩 → 北侧通道 → 战斗场地击败两只千人律者 → 回去交付；另有练习场 PracticeScene，中间是刷怪装置。出生点新增星象地台，北侧通道两边换成分层岩壁。12-02 在 Windows Development Build（v0.1）中完成了 DemoScene 全路线与 PracticeScene 的真人试玩并录屏验证。

8. 游戏从开始界面进入：选「继续游戏」「新的旅程」（经确认框清空进度存档与 Buff）或「练习场」后显示加载界面，进度条平滑走满再进入场景；开始界面和游戏中均可打开设置调节并保存镜头灵敏度，按 ESC 逐层关闭弹窗；游戏中按 ESC 打开暂停菜单（含操作说明、设置、返回标题确认框），背包、任务、Buff 面板打开时同样暂停；玩家死亡 2 秒后弹出死亡界面，可经黑屏转场回到出生点重新挑战或返回标题。以上正式流程已由作者在 12-02 Play Mode 与 Windows Development Build 实测通过。

还没有的内容：技能、首领、剧情推进、音效。12-17 验证 Windows Release 构建不会显示控制台（#50）。

## 架构

管理器大多是普通 C# 单例（`BaseManager<T>`，通过反射调用私有无参构造），不挂在场景上；需要每帧更新的通过 `MonoMgr` 转发 `Update`。配置放在 ScriptableObject 里，运行时会变化的数据（生命、等级、道具数量、任务进度）由对象或管理器自己持有，需要保存的写入 JSON。

```mermaid
flowchart LR
    subgraph scene["场景对象（MonoBehaviour）"]
        player["玩家<br/>PlayerController / PlayerObject<br/>PlayerCombat / PlayerHealth / PlayerGrowth"]
        enemy["敌人<br/>EnemyObject / EnemyAI<br/>EnemyCombat / EnemyHealth"]
        npc["NPC<br/>TestDialogue"]
    end
    subgraph mgr["管理器（BaseManager 单例）"]
        game["PlayerMgr / MissionMgr / DialogueMgr<br/>RewardMgr / PlayerItemMgr / BuffMgr"]
        infra["UIManager / TimerMgr / ConfigMgr / PoolMgr"]
    end
    ui["界面<br/>BasePanel 子类"]
    mono["MonoMgr<br/>转发 Update"]
    so[("ScriptableObject 配置<br/>Resources/GameData")]
    json[("JSON 存档 / 对白<br/>persistentDataPath / StreamingAssets")]

    player -->|调用| game
    enemy -->|调用| game
    npc -->|调用| game
    game -.->|事件通知| player
    game -.->|事件通知| enemy
    game -.->|事件通知| ui
    infra -->|从预制件创建、关闭时销毁| ui
    mono --> infra
    infra -->|读取| so
    game -->|读写| json
```

**一次击杀会触发什么**：这条链路覆盖了奖励、成长、任务和界面刷新，可以用来快速了解模块之间怎么协作。

```mermaid
flowchart TD
    dead["EnemyHealth.Dead"] --> reward["RewardMgr.SettlementReward<br/>按怪物奖励表结算"]
    dead --> mission["MissionMgr.CheckFinishMission<br/>击杀类任务推进并存档"]
    reward -->|经验| exp["PlayerMgr.AddExp<br/>→ PlayerGrowth 扣经验升级"]
    reward -->|道具| item["PlayerItemMgr<br/>加道具、按上限截断、存档"]
    item -->|OnItemCountChanged| bag["BagPanel 刷新格子"]
    exp -->|升级时 PlayerLevelChanged| lv["OnPlayerLevelChange"]
    lv --> stats["PlayerObject.UpdateStats<br/>按等级和 Buff 重算属性"]
    lv --> hud["GamePanel 刷新等级"]
    stats -->|生命上限变化时按比例保持当前生命| hp["OnHealthChange<br/>→ PlayerHealthBar"]
```

事件只用在"某件事发生的那一刻，需要通知其他模块"的地方（死亡、升级、生命变化、道具数量变化、光标模式切换）；"现在能不能移动、能不能攻击"这类持续判断直接读状态。

## 代码导读

路径都在 `Assets/Scripts/` 下。

| 文件 | 可以看什么 |
|---|---|
| `Object/Player/PlayerController.cs`、`Object/Player/State/` | 玩家状态模式：移动、闪避、攻击、死亡各一个类；控制组件统一读输入，各状态只设置水平速度，最后叠加重力、每帧一次 `Move`；冲刺按计时结束并把速度带入移动状态，攻击在 `AttackEnd` 之后可接下一段或闪避，回到待机动画时切回移动；死亡和复活由 `OnPlayerStateChange` 切换；受击由生命组件的 `OnHurt` 事件触发，冲刺期间无敌 |
| `Object/Player/PlayerObject.cs` | 玩家数据：按等级和 Buff 重算属性，订阅等级事件 |
| `Object/Player/PlayerCombat.cs` | 普攻：动画事件触发球形检测，伤害读取 `CharacterStats` |
| `FSM/StateMachine.cs`、`Object/Enemy/EnemyAI.cs`、`Object/Enemy/State/` | 状态模式：通用状态机按"退出 → 切换 → 进入"切换，玩家和敌人共用；敌人的巡逻、等待、追击、攻击、返回、死亡各一个类，`EnemyAI` 保存共享数据，处理玩家死亡、自身受击和死亡事件；攻击状态出招后必须挥完，由收招动画事件结束，并有超时兜底 |
| `Base/CharacterStats.cs`、`Object/Common/CharacterHealth.cs` | 按等级计算属性，Buff 按"白值 ×（1 + 加成）"计算；生命上限变化时按比例保持当前生命 |
| `Managers/MissionMgr.cs`、`Managers/DialogueMgr.cs` | 任务阶段推进与存档；按 NPC 和任务阶段选择对白；交付时先标记完成再发奖 |
| `Managers/PlayerItemMgr.cs`、`Managers/RewardMgr.cs` | 道具增删查、存档和数量变化事件；怪物掉落与任务奖励统一结算 |
| Object/Player/PerfectDodge.cs、Managers/TimeMgr.cs | 前者管理残影、触发与冷却，后者协调时缓、暂停与玩家计时 |
| | `Managers/BuffMgr.cs`、`Managers/TimerMgr.cs`、`Managers/MonoMgr.cs` | Buff 生效列表与候选池；按 id 计时，先收集到期的计时器再逐个回调，避免遍历时修改集合 |
| `Managers/GameFlow/` | 游戏流程状态机：标题、加载、游戏中、死亡四个状态；第一个场景加载前创建自己并订阅 `sceneLoaded`，只有加载状态负责加载场景；暂停用请求计数，多个面板同时要求暂停时，最后一个关闭才恢复 |
| `Managers/UIManager.cs`、`Base/BasePanel.cs` | 面板统一从预制件创建、关闭时销毁；面板只声明"是否暂停""是否参与 ESC 逐层关闭"，由 UIManager 在创建和销毁时统一处理；淡入淡出用不受 timeScale 影响的时间 |
| `Base/BaseManager.cs`、`Json/JsonMgr.cs` | 普通单例基类；JsonMgr 默认用 Newtonsoft.Json 读写存档、自动创建子目录 |

开发中遇到的问题和取舍都写在[开发记录](Docs/Development/README.md)里，例如：

- 扣除道具时为什么要先删除记录、存盘，再广播数量变化（[记录 47](Docs/Development/records/47-bag-regression-and-remove-event-order.md)）
- 属性改为 float 后"打怪后生命有时变 0"的排查，以及升级广播的时机（[记录 49](Docs/Development/records/49-float-stats-and-hp-ratio.md)）
- TimerMgr 在回调中增删计时器的处理，以及 Buff 计时是否受暂停影响（[记录 50](Docs/Development/records/50-buff-core-timer-and-stats.md)）
- UIManager 为什么统一从预制件创建面板，不在场景里预放 UI（[记录 35](Docs/Development/records/35-uimanager-prefab-only.md)）
- 敌人 AI 从 bool 组合改为状态模式，以及玩家死亡时为什么只让追击中的怪物脱战（[记录 56](Docs/Development/records/56-enemy-fsm-state-pattern.md)）
- 停止距离、出招距离、命中范围三个数为什么要按顺序留余量，以及出招为什么要挥完再切换（[记录 58](Docs/Development/records/58-enemy-attack-state-and-ranges.md)）

## 功能状态

状态说明：**未开始**；**原型**表示代码已保存并做过静态核验；**有运行证据**表示有用户测试确认或编辑器日志；**待回归**表示最近改过，还没有在 Play Mode 里重新验证。

| 模块 | 状态 | 说明 |
|---|---|---|
| 移动与冲刺 | 有运行证据 | 11-29 改为状态机（移动、闪避状态）；1D 速度混合，冲刺按 0.2 秒计时结束、不能转向，冲刺速度带入奔跑后平滑降速（仿原神操作），冲刺结束直接接跑步、不再停顿；用户实测通过 |
| 极限闪避 | 隔离开发版有运行证据 | B 版粉白反馈，时缓持续 2.5 秒，冷却 4 世界秒。Windows 自动化 31/31，构建限制见[记录 77](Docs/Development/records/77-perfect-dodge.md) |
| 普攻与命中 | 有运行证据 | 球形检测后双方统一传入 HitInfo，返回命中结果与实扣生命值。多碰撞体重复命中待修复（#67）；11-05 的编辑器日志记录了双方互相命中。11-29 起由攻击状态管理三段连段，连段窗口内可以接下一段或闪避，挥完回到移动，用户实测通过 |
| 受击与死亡 | 有运行证据 | 死亡流程已接入 GameFlow（12-02）：死亡时切到死亡状态、锁定操作、播放死亡动画、怪物脱战，2 秒后弹出死亡面板，可经黑屏转场回到出生点满血复活或返回标题，用户实测通过；11-29 加入受击硬直（受击可冲刺脱身）和冲刺无敌，用户实测通过 |
| 技能 | 未开始 | |
| 敌人 AI | 有运行证据 | 状态模式（巡逻、等待、追击、攻击、返回、死亡）；NavMesh 巡逻、追击、脱战返回和死亡 11-27 用户实测通过；攻击状态（出招挥完再切换、出招前转向）11-28 用户实测通过；受击硬直、打断出招和死亡动作 11-29 用户实测通过；出招距离按敌人配置待改（#44） |
| 属性、等级与经验 | 原型 · 有运行证据 · 待回归 | CharacterStats 按等级计算属性，11-24 起属性为 float，生命上限变化时按比例保持当前生命，控制台自动检查通过；真实打怪升级和读档待回归（#33）；满级未测 |
| 道具与奖励 | 原型 | 道具表、怪物奖励表、统一发奖方法。玩家持有道具管理器已完成增删查与存盘，背包显示持有道具、随数量变化刷新、点击显示详情，道具有数量上限；怪物掉落和任务奖励都能进背包。使用消耗品未做 |
| NPC 对话 | 有运行证据 | 按任务阶段选对白、对话期间关闭输入、完成后对白（11-18 实测）；12-02 交互触发重构为 BoxCollider Trigger + 对话结束事件重建提示并清理切场景残留，用户实测通过 |
| 任务 | 原型 · 有运行证据 | 两阶段测试任务（击杀后交付）完整流程 11-18 用户实测通过；11-22 接入任务发奖，用户实测奖励到账、不重复发放 |
| 玩家 HUD | 原型 · 待回归 | 血条显示时拉取并订阅生命事件；11-24 起血量文字向上取整，敌人血条按比例填充（#33） |
| UI 管理 | 有运行证据 | UIManager 统一从预制体创建面板、关闭时销毁，场景中不预放 UI（11-16 实测）；12-02 修复淡出 0.2 秒内重开同名面板丢失（#27），用户实测通过 |
| 光标模式与面板暂停 | 有运行证据 | 按住 Alt 或对话时显示光标，此时不出刀、镜头不转；12-01 起暂停改为请求计数，暂停菜单、背包、任务、Buff 面板声明暂停，全部关闭才恢复；暂停或对话中松开 Alt 不会藏起光标；12-02 用户实测 ESC 逐层关闭、背包/任务/Buff 面板暂停与恢复通过（暂停时 Alt+Tab 切回需再按一次 Alt，暂不处理） |
| 存档 | 有运行证据 | 任务进度、背包道具、玩家等级经验与独立系统设置（`SettingData.json`）均以 JSON 落盘；[旧存档兼容性与 Windows 重启读档验证](Docs/Development/records/75-json-migration.md)；12-02 新增「新的旅程」清空进度存档（不清空系统设置）与镜头灵敏度保存读取，用户实测通过 |
| 对象池 | 原型 | 容量配置和满额轮换；暂无接入方 |
| 场景与关卡 | 有运行证据 | 12-26 DemoScene 地台与四块岩壁已接入，编辑器检查 13 条导航路线均可达。测试范围见[记录 78](Docs/Development/records/78-demo-plaza-cliffs.md)。测试场景 GMScene；11-30 由 Claude Code 用编辑器工具生成演示场景和练习场，白模换成 12 个场景物件模型，NavMesh 重新烘焙；12-01 边界墙换成墙段模块、地面换成可平铺贴图；12-02 作者在 Windows Development Build 中完成 DemoScene 全路线与 PracticeScene 真人试玩并录屏通过（关闭 #48） |
| 场景切换 | 有运行证据 | 游戏流程状态机（标题、加载、游戏中、死亡）：开始界面经加载界面进入演示场景或练习场，暂停菜单和死亡界面可返回标题，死亡后经黑屏转场在出生点复活；12-02 作者实测正式流程通过（编辑器直进场景跳过未测） |
| 剧情推进 | 未开始 | |
| 三选一临时 Buff | 有运行证据 · 触发点未接 | 11-25 完成配置、BuffMgr 计时与属性加成（白值 × (1 + 加成)，到期自动减回、回到候选池），控制台自动检查和用户实测通过；11-26 加入剩余选择次数、随机三选一、次数事件和三选一面板，控制台自动检查和用户实测通过。选择次数目前只能从控制台添加，战斗节点的触发、全灭时清空和候选池为空时的浮动文字提示还没做；保存点见 #32 |
| 音效 | 未开始 | |
| 调试控制台 | 有运行证据 | 由 Claude Code 编写维护，仅用于 GMScene 调试；分页界面，可调试生命、属性、等级、道具、存档和 Buff；11-25 加入 Buff 页，Play Mode 自动检查 123 项全部通过；11-26 加入三选一调试，自动检查 146 项全部通过；11-29 适配玩家状态机，自动检查 148 项全部通过；发布版中不启用（待下次构建确认） |
| 发布构建 | 有运行证据（Development Build） | 11-29 首次 Windows 构建成功；12-02 重新打包 Windows Development Build（v0.1，保留 F1 控制台用于演示 Buff）并完成全路线真人试玩与演示录屏；Windows 发布版隐藏控制台已验证（#50） |

详细的验证边界见[当前开发状态](Docs/Development/STATUS.md)，具体待办记在 [GitHub Issues](https://github.com/CyreneMine/AstralEchoes-ARPG/issues)。

## 开发环境

- Unity 6000.4.8f1；URP 17.4.0；Input System 1.19.0；Cinemachine 3.1.7。
- 入口场景：`Assets/Scenes/BeginScene.unity`（已接入 Build Settings 首位）；演示场景 `DemoScene.unity`、练习场 `PracticeScene.unity`、测试场景 `GMScene.unity`。
- 玩家控制：`Assets/Scripts/Object/Player/`；Animator：`Assets/Resources/Animator/Cyrene.controller`。

## 克隆后如何运行

本仓库只保存自编代码、场景、配置和文档，**不含**角色模型、动作、贴图、UI 预制件和第三方插件，所以只克隆仓库是打不开完整游戏的。

1. 用 Unity 6000.4.8f1 打开工程，公开依赖由 Package Manager 自动还原。
2. JSON 依赖由 UPM 自动还原，无需补回 LitJson。运行完整游戏前，按[资源补回说明](Docs/ASSET_RESTORE.md)恢复本地素材和插件，并且保留原 `.meta` 文件，不要重新生成 GUID。
3. 打开 GMScene，检查有没有 Missing 引用。

## 开发方式与 AI 辅助

| 部分 | 负责 |
|---|---|
| 玩法系统的设计与主体代码、Animator 与动画事件、测试场景和开始场景的搭建 | 作者 |
| 极限闪避与全局时缓 | 作者提出残影判定、确定时间规则并选定 B 版，Codex 协助设计、实现和测试 |
| 格挡、连续弹反、敌人中断与临时演示反馈（[记录 74](Docs/Development/records/74-combat-hit-data.md)） | 作者提出规则、指定动作及确认状态多态方案，Codex 负责本次实现和自动化回归 |
| 演示场景和练习场的白模搭建（编辑器工具 `DemoSceneBuilder` 生成）、场景物件模型的导入和白模替换（作者手动替换过一次） | Claude Code |
| 代码审查：指出缺陷、讲解原理和取舍，由作者决定是否采纳并自己修改 | Codex、Claude Code、Antigravity |
| 调试控制台 `UI/DevConsole.cs` 和 `Assets/Editor/` 下的面板生成工具；部分 UI 预制件按作者给的参考图拼接 | Codex、Claude Code、Antigravity（12-02 移除控制台 Esc 冲突） |
| 角色模型导入后的材质与衣物物理配置 | Codex |
| 2D 素材（道具与 Buff 图标、主视觉、概念图、UI 切图等）的生图 | Codex 生成；Claude Code 编写提示词、给出筛选建议并处理导入 |
| DemoScene 星象地台和四块岩壁 | 作者选定优先级并确认造型，Codex 建模、烘焙、导入和验证 |
| 场景物件模型（12 个）的建模与贴图烘焙 | Codex 用 Blender 脚本完成；Claude Code 编写建模说明、审查并导入 |
| 围墙模块（3 个）与地面平铺贴图（6 套） | Antigravity 用 Blender 脚本完成；Claude Code 导入并替换场景里的边界墙和地面 |
| 部分测试配置数据（如 Buff 测试项、道具表 3～7 号道具的名称和描述、演示任务 1 与对白），按作者要求填写 | Claude Code |
| 开发记录、文档和 GitHub 仓库管理 | Codex、Claude Code、Antigravity |

每份[开发记录](Docs/Development/README.md)都按"作者的观察与想法 → 辅助工具的建议 → 作者的采纳与调整 → 验证结果"写明了每一步是谁做的。

## 文档

| 文档 | 用途 |
|---|---|
| [CHANGELOG](CHANGELOG.md) | 按日期的变更摘要和对应提交 |
| [当前开发状态](Docs/Development/STATUS.md) | 各模块的当前实现和验证边界 |
| [开发记录索引](Docs/Development/README.md) | 每个问题的用户思路、辅助建议、采纳情况和证据 |
| [资源补回说明](Docs/ASSET_RESTORE.md) | 仓库排除了哪些资源、恢复时要保留的 GUID |
| [世界观与主线剧情 V1](Docs/Design/世界观与主线剧情-V1.md) | 剧情设计草案 |
| [论文材料索引](Docs/Writing/README.md) | 本地学校材料入口，原件不进仓库 |
| [AGENTS.md](AGENTS.md) | Codex 与 Claude Code 共用的协作规则（CLAUDE.md 只负责导入它） |

## 素材说明

角色模型、动作、衣物物理插件等第三方素材都不在本仓库中，也不随仓库分发。角色"昔涟"的版权归 miHoYo，本项目仅作学习与作品展示，不用于商业用途。道具与 Buff 图标、UI 切图、主视觉、区域概念图和场景物件模型是 AI 生成的，同样不在仓库中；界面字体是思源黑体（SIL OFL 1.1）；概念图只用于氛围和布局参考，不是游戏实机画面。历史测试只代表当时版本的结果，不代表最新代码已经验收。素材的来源和授权以实际文件为准，本仓库不宣称拥有第三方资源的再分发授权。
