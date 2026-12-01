# 游戏流程状态机 GameFlow：开始界面、加载界面、暂停计数与弹窗栈

日期：2026-11-30 提出，12-01 讨论、实现和审查。工程版本：基于 `49bc582`。代码由用户编写；加载界面、死亡界面的布局预制件由 Claude Code 生成（本地文件，见[记录 63 补充](63-menu-panels-layout.md)）。

协助工具：Claude Code（讲解企业常见做法、审查用户代码、排查问题、生成两个布局预制件）。

相关 Issue：#17（场景切换）、#23（统一暂停）、#22（对话中 Alt 锁住光标）、#52（控制台和暂停菜单都用 Esc）；本次新开 #59（死亡流程）、#60（Play Mode 回归）、#61（暂停菜单子面板）、#62（收尾清理）。

## 用户观察与目标

- 录演示视频前想先完善基础内容，比如开始面板、死亡面板；问这是否涉及"面板切换的管理器"，企业里怎么设计（11-30 当次聊天）。
- 用户先自己写了一版场景跳转（`db936a2`：`BeginPanel` 异步加载场景，加载完在回调里隐藏开始界面、显示 GamePanel、锁光标），让 Claude Code 看过后再讨论 GameFlow"到底是干嘛的、怎么做"。
- 实现过程中用户陆续观察到：进入游戏状态没写显示 GamePanel 却仍然显示；一运行 Unity 就卡死；进度条不是 0 就是 1；进入练习场时开始界面还盖在上面；每次打开面板都要写"显示光标 + 停止输入"很麻烦；按住 Alt 打开任务面板、点对话按钮后，一松开 Alt 光标就消失。

## 用户提出的想法

按讨论顺序：

1. 总结 GameFlow"本质也是一个状态机，不过是游戏整体的状态机"。
2. 重新挑战选"出生点复活"；阶段的写法"直接一步到位"用 `IState` 接口，顺便做加载界面。
3. 追问命令方法：既然用了状态机，为什么还要 `LoadScene`、`Retry` 这类方法，和 switch 有什么区别；再追问 `OnSceneReady` 有什么用（"直接 loadScene 不就行了""使用状态机了还需要 main 吗"），认为 Main 报到多此一举。了解两种写法的取舍后，决定**不用 Main**，改用 `RuntimeInitializeOnLoadMethod` + `SceneManager.sceneLoaded`。
4. 追问 `RuntimeInitializeOnLoadMethod` 特性、静态方法、`_ = Instance` 弃元和 `LoadSceneMode` 参数的含义。
5. 对进度平滑的理解：加载快于最短显示时间时按速度上限平滑显示；加载慢时显示值追赶真实进度。用户自己推出一个极端情况——前 1 秒真实进度一直是 0.1、随后一帧加载完，显示值仍要从 10% 平滑走到 100%，多等约 0.9 秒（推理正确）。又追问 `speed * Time.unscaledDeltaTime` 会不会拉长最短时间、为什么不是 `(dt / minShowTime) * speed`。
6. 提出加一个类似"暂停"的 GameFlow 状态，统一停时间、显示光标、停输入；讨论后接受"暂停请求计数"，并补充一个要求：ESC 打开暂停面板后再点开设置面板，必须先关设置面板、再关暂停面板，游戏才继续。
7. 按自己的想法先写了前三步（计数、面板声明、弹窗栈）。之后提出在 `ReleasePause` 里按当前状态决定要不要隐藏光标：先写成"不是 Loading"，自己改成"不是 Title"，最后采用"是 Playing"。
8. 提出只给"松开 Alt"加暂停判断（按下时光标本来就是显示的，不用判断）。
9. 把 `PlayerMgr.SetCursorState` 改名为 `ShowCursor`（参数含义是"是否显示光标"，原名容易看混）。

## 辅助分析与建议（Claude Code）

### 1. 企业常见做法（11-30）

- 分两层：**流程层**（Title、Loading、Playing、GameOver 等，决定场景、主面板、时间、输入）和 **UI 层**（UIManager 只管面板的加载、缓存、销毁、层级），UI 层不知道"玩家死了"这类规则。
- UI 层常见的补充：分层节点、面板声明是否暂停由管理器统一执行、Input System 按 Action Map 切换、弹窗栈。
- 死亡面板适合用观察者：PlayerMgr 只广播死亡，流程层订阅后打开面板；"重新挑战"按钮是明确的命令，直接调用方法即可。

### 2. 审查用户的第一版场景跳转（`db936a2`）

- 四个场景都挂了 `Main`，`Main.Start` 一律打开开始界面：直接从游戏场景运行时开始界面会盖在上面；从开始界面进入时没出问题，是因为 `ShowPanel` 发现字典里已有 BeginPanel 直接返回。
- Build Settings 第一个场景是 GMScene，打包后会先进测试场景。
- 光标直接改 `Cursor.lockState`，和 PlayerMgr 记录的光标状态不一致。

### 3. GameFlow 的设计

- 状态：Title、Loading、Playing、Dead。原则是**每个状态的 Enter 把自己关心的全局设置（时间、光标、输入）全设一遍，不依赖上一个状态**；Playing.Enter 要能重复进入（加载完进入、复活回来都会走）。
- 事件订阅放在状态里（Enter 里 `+=`、Exit 里 `-=`）；死亡后的等待放在 DeadState.Update 里计时，不用状态外的 TimerMgr。
- 框架审查：`SceneType` 不该包含 Loading、Dead；状态要有只读属性供彼此切换；`ChangeState` 参数用 `GameFlowState` 而不是 `IState`；GameFlowMgr 不是 MonoBehaviour，要接到 `MonoMgr.OnUpdate` 才有 Update。指出用户在状态构造时传 `this` 是对的：`BaseManager` 在构造函数执行完才给 `instance` 赋值，状态构造里调用 `GameFlowMgr.Instance` 会无限递归。
- 命令方法和状态的分工：状态负责"每个阶段做什么"，命令方法负责"接收外部事件、保存数据、决定切到哪个状态"，和 `EnemyAI.Hurt` 是同一个模式。
- 场景报到：先推荐保留 Main 报到场景类型和出生点；用户认为多余后，补充说明 `[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]` 可以在第一个场景加载前创建 GameFlowMgr 并订阅 `sceneLoaded`，解决订阅时机问题，按当前需求（只有一个标题场景、出生点就是开局位置）改为推荐不用 Main。提醒出生点要在 `OnSceneLoaded` 里记，不能在 PlayingState.Enter 里记，否则复活回来会把死亡位置记成出生点。
- 加载界面：盖在 UIManager 常驻的 Canvas 上（即现有的 `ShowPanel`），不另建 Loading 场景；`allowSceneActivation = false` 时 `progress` 最多到 0.9；用 `unscaledDeltaTime` 计时（从暂停菜单返回标题时 timeScale 可能是 0）；显示值用 `MoveTowards` 追赶真实进度，最短显示时间过了且加载完成后加速走完。

### 4. 排查

| 现象 | 原因（依据） |
|---|---|
| 进入游戏没写显示 GamePanel 却仍显示 | 按钮还在走旧的 `StartLoadAsync`，加载完成的回调里 `ShowPanel<GamePanel>()`（`BeginPanel.cs`） |
| 一运行 Unity 就卡死 | `TitleState.Enter`、`PlayingState.Enter` 里又调用 `LoadSceneAsync`：场景加载完 → `sceneLoaded` → 进入同一状态 → 再加载，形成死循环。上一次编辑器日志里同一场景连续加载 77 次，每次约 0.24 秒。只有 Loading 状态负责加载场景 |
| 进度不是 0 就是 1 | 编辑器日志里每次加载只有第一帧是 0，下一帧起一直是 1：场景小，一帧内就读取完成；真正耗时的激活发生在放行之后，不反映在 `progress` 里 |
| 练习场出现开始界面 | PracticeScene 里还挂着 Main。加了最短显示时间后，进入场景时 BeginPanel 早已销毁，Main.Start 重新创建了它 |
| 按住 Alt 打开面板后松开，光标消失 | 第一次：`PlayingState.Update` 处理 Alt 前没有判断暂停；第二次：条件 `panelNeedCursor` 前少了 `!`，变成"有面板需要光标时才隐藏" |

### 5. 暂停：请求计数而不是 GameFlow 状态

- 不建议做成 GameFlow 状态：暂停是叠在 Playing 上的，切成 Paused 会执行 Playing 的 Exit/Enter；暂停来源不止一个（背包开着时按 ESC，先关的会提前恢复）；三项操作不总是一起出现（对话只要光标和关输入，时间照走）。小项目常见 `GameState.Paused`；规模大一些常用请求计数，或者状态栈（但状态栈解决不了多个来源）。
- 建议：GameFlowMgr 里 `RequestPause` / `ReleasePause` 计数，0→1 暂停、1→0 恢复；BasePanel 只声明 `PauseGame`、`IsPopup`（只读，子类重写）；申请和释放放在 UIManager 创建、销毁面板的地方统一做（不放在 BasePanel 的 `OnDestroy`：BagPanel 自己有私有的 `OnDestroy`，Unity 只调用子类的）；弹窗栈用 `List` 而不是 `Stack`（要能删除中间的元素）；ESC 由 PlayingState 处理，只关栈顶一层；切换场景时清零计数。
- 设置、操作说明面板会从开始界面打开，最初建议它们不声明暂停（否则关闭时会在标题界面藏起光标）；用户最终用"只在 Playing 状态隐藏光标"解决了这个问题。

### 6. 审查用户的实现

- `CloseTopPopup(BasePanel panel)` 没用参数，处理的永远是栈顶：只暂停不进栈的面板（背包）关掉后暂停释放不了；隐藏任何面板都会把栈顶弹窗当成已关闭。建议拆成"销毁时记账的 `OnPanelDestroyed`"和"按 ESC 只关栈顶的 `CloseTopPopup()`"，并加非泛型 `HidePanel(string)`；不能直接调用 `top.HideMe()`（它只是淡出动画，不销毁、不出栈、不释放暂停，透明的面板还会挡住点击）。
- `CloseInput()` 原来是 `inputActions.Disable()`，会关掉 UI map，暂停后 `UI.Cancel` 检测不到 ESC；改为只开关 `inputActions.Player`。
- `PlayerMgr.isCursor` 初值 false 与启动时光标实际显示不一致，`ShowCursor(false)` 会因"状态没变"直接返回；初值改为 true，Title.Enter 显示光标、Playing.Enter 隐藏光标并打开输入。
- LoadingPanel 声明暂停会和暂停菜单的计数互相抵消（从暂停菜单返回标题时，暂停菜单的释放会把加载面板的申请抵掉）；加载阶段的设置应由 LoadingState 自己负责。
- `!= Title` 和 `== Playing` 都能覆盖当前流程，建议用后者（白名单）：以后新加的状态默认不改光标，需要光标的界面不会被藏起光标。
- 清理阶段：背包、任务、Buff 面板的旧暂停代码和新机制并存，GamePanel 按钮里的 `inputActions.Disable()` 关掉了 UI map，导致这三个面板打开时 ESC 无效；GamePanel 的 Alt 处理在暂停时会锁住光标（Alt+Tab 即可触发），建议挪到 PlayingState 并在暂停时跳过；ESC 应该用 `CloseTopPopup()` 的返回值判断有没有弹窗，而不是用 `PauseCount`。

## 实际采纳与用户调整

最终结构（用户编写）：

| 文件 | 内容 |
|---|---|
| `Managers/GameFlow/GameFlowMgr.cs` | `BaseManager` 单例；`Boot()` 在 `BeforeSceneLoad` 时创建自己；持有 `StateMachine` 和四个状态（只读属性），接 `MonoMgr.OnUpdate`；`OnSceneLoaded` 按场景名 `BeginScene` 进 Title，其余记下玩家位置作为出生点后进 Playing；命令 `LoadScene`（正在加载时忽略）、`BackToTitle`、`Retry`（目前只改位置，#59）；暂停 `RequestPause` / `ReleasePause` / `ResetPause` 和 `PauseCount`，恢复时只在 Playing 状态隐藏光标 |
| `State/GameFlowTitleState.cs` | Enter 显示光标和 BeginPanel，Exit 隐藏 BeginPanel |
| `State/GameFlowLoadingState.cs` | Enter 清零暂停、`LoadSceneAsync(owner.TargetSceneName)`、`allowSceneActivation = false`、显示 LoadingPanel；Update 用 `unscaledDeltaTime`，显示进度以 `1/minShowTime` 每秒追赶真实进度，最短时间已过且加载完成后乘 5 加速，走满才放行；Exit 隐藏 LoadingPanel |
| `State/GameFlowPlayingState.cs` | Enter 隐藏光标、打开输入、显示 GamePanel；Update 处理 ESC（`CloseTopPopup()` 返回 false 才打开暂停菜单）和 Alt 临时光标（暂停或对话中松开 Alt 不隐藏光标）；Exit 隐藏 GamePanel |
| `State/GameFlowDeadState.cs` | 空，待写（#59） |
| `UIManager.cs` | `popupList`；`ShowPanel` 创建面板时按声明申请暂停、入栈；`OnPanelDestroyed` 在销毁时释放暂停、出栈；`CloseTopPopup()`；新增 `HidePanel(string)` |
| `BasePanel.cs` | `public virtual bool PauseGame => false;`、`IsPopup => false;` |
| `PlayerMgr.cs` | `ShowCursor`（原 `SetCursorState`），`isCursor` 初值 true，`CloseInput` / `OpenInput` 只开关 Player map |
| 面板 | `PausePanel`（新，声明两项；继续、设置、返回标题、退出）、`LoadingPanel`（新，`SetFillImage` 显示进度和取整的百分比）、`DeathPanel`（新，空，#59）；`BagPanel`、`MissionPanel`、`BuffPanel`、`SettingPanel` 声明两项；`BeginPanel` 两个按钮改为 `GameFlowMgr.LoadScene` |

其他调整：

- 删除 `Main.cs`，并从 BeginScene、DemoScene、PracticeScene、GMScene 移除 Main 组件；Build Settings 调为 BeginScene 第一、GMScene 最后。
- `StateMachine.ChangeState` / `Update` 加判空；`EnemyAI`、`PlayerController` 的 `ChangeState` 参数改为各自的状态基类。
- `InteractPanel` 原来直接读 F 键，改为读 `Player.Interact` 动作，并把这个动作的键盘绑定从 E 改为 F；UI 的 Cancel 绑定改为 `<Keyboard>/escape`（按文件差异记录，聊天中未讨论）。
- `GamePanel` 删除 Alt 处理和三个按钮里关输入的代码；`MissionPanel`、`BuffPanel` 删除自己设置的时间和光标；`BagPanel` 删除自己设置的时间，`ShowCursor` 两行还在（#62）；`InteractPanel` 改为调用 `ShowCursor(true)`。
- 用户自己的选择：`SettingPanel` 保留暂停声明（和 Claude Code 最初的建议不同，配合"只在 Playing 隐藏光标"不会影响标题界面）；加载面板默认背景选钟室。
- 调试控制台（Claude Code 维护）里的调用随 `ShowCursor` 改名一起更新，是 IDE 重命名带过去的。

未采用：Main 报到场景类型（`SceneType` 枚举还留着，#62）；暂停做成 GameFlow 状态；加载界面单独建 Loading 场景。

## 验证与当前状态

- **用户实测（当次聊天）**：从开始界面进入演示场景能正常操作；进度条改为平滑后"写完了"；按住 Alt 打开任务面板、按住 Alt 点对话按钮后松开，修正后"没问题了"。
- **编辑器日志**：卡死时同一场景连续加载 77 次（`Editor-prev.log`）；进度日志每次加载只有一帧 0。
- **静态核验**：四个场景里已没有 Main 脚本的 GUID；Build Settings 第一个场景是 BeginScene；提交前编辑器编译通过（`Assembly-CSharp.dll` 晚于所有脚本修改）。
- **未验证**（#60）：直接从游戏场景运行、ESC 逐层关闭、背包等面板关闭后的恢复、从暂停菜单返回标题、暂停时 Alt+Tab。
- **未完成**：死亡流程（#59）；暂停菜单的操作说明、确认框、设置面板关闭（#61）；收尾清理（#62）；控制台和暂停菜单的 Esc 冲突（#52）；没有重新构建。

## 论文素材与证据入口

- 可以说明：三层状态机（游戏流程、玩家、敌人）共用同一套 `IState` / `StateMachine`；流程层与 UI 层的职责划分；"场景报到"与"全局监听 `sceneLoaded`"的取舍；暂停用请求计数而不是状态的理由；加载进度的显示值与真实进度分离；一次由"进入状态又加载场景"导致的死循环排查。
- 代码：`Assets/Scripts/Managers/GameFlow/`、`Managers/UIManager.cs`、`Base/BasePanel.cs`、`Managers/PlayerMgr.cs`、`UI/GamePanel/PausePanel.cs`、`UI/Common/LoadingPanel.cs`。
- 布局与预览：[记录 63 补充](63-menu-panels-layout.md)；本地预览图在 `素材/界面设计/预制件预览/`。
