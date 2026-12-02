# 死亡流程接入 GameFlow、黑屏转场复活与 Play Mode 回归

日期：2026-12-02。代码提交：`c1399f8`、`9d9486c`（基于 `a676636`）。代码由用户编写，本地预制件 `DeathPanel.prefab` 挂载脚本与 `BlackPanel.prefab` 由用户在编辑器内完成。

协助工具：Antigravity（代码审查、企业常见方案讲解、排查层级与回调覆盖问题、文档和仓库管理）。

相关 Issue：关闭 #59（死亡流程接入 GameFlow）、#60（GameFlow、加载界面与暂停计数的 Play Mode 回归）；新开 NPC 交互提示切场景残留 Issue（关联 #54、#34）。

## 用户观察与目标

- 接续 12-01 的 GameFlow 状态机（[记录 67](67-gameflow-state-machine.md)），完成 #59 死亡流程（玩家死亡 → 播完死亡动画 → 弹出死亡面板 → 重新挑战回到出生点复活 / 返回标题），并完成 #60 Play Mode 整体回归。
- 实现过程中用户陆续提出并发现：
  1. 死亡瞬间就切进 `GameFlowDeadState` 时，原 `PlayingState.Exit()` 会立刻隐藏 `GamePanel`，导致死亡动画期间血条等 HUD 直接消失。
  2. 复活直接瞬移回出生点在画面上太突兀，希望复活也有一层转场过渡。
  3. 在 `Canvas` 预制件中把纯色遮罩拖到 `DevConsole` 下方，但显示时仍然被 `DevConsole` 盖住。
  4. 写完黑屏回调复活后一度无法触发复活。
  5. 回归测试中发现：站在 A 场景可对话 NPC 面前按 ESC 返回标题，再进入没有 NPC 的场景时，交互按钮（`InteractPanel`）仍留在屏幕上且点击报错。

## 用户提出的想法

1. 先按自己思路完成第一版死亡流程（在 `PlayingState.OnPlayerDead` 里用 `TimerMgr` 延后 2 秒切状态、`DeathPanel` 声明 `PauseGame`、`Retry` 调用 `CharacterController.Move(spawnPos)`），请助手审查。
2. 指出“死亡瞬间立刻隐藏 `GamePanel`”不符合预期，采用保留 HUD 直到切场景再隐藏的方案。
3. 提出复活加过渡时追问：如果复活点很远涉及长时间加载，黑屏转场或假加载会不会露馅；了解单场景箱庭与大世界流式加载的边界后，选定**黑屏淡入淡出**方案（独立 `BlackPanel`）。
4. 提出把 `BlackPanel` 淡入完成后的自动淡出收进 `BlackPanel.ShowMe` 内部，避免调用方写死停留时间导致耦合；强调复活逻辑不能写死在 `BlackPanel` 里，而应通过回调参数从外部传入。
5. 回归测试中的决策：
   - 编辑器直进 `DemoScene`/`PracticeScene`/`GMScene`（#60 第 2 项）：认为正式游戏流程不会这样启动，决定跳过不测。
   - 暂停状态下 Alt+Tab 切出再切回导致光标被锁（#60 第 7 项）：再按一次 Alt 可恢复，认为优先级低、暂不处理。
   - 交互按钮切场景残留问题：由于 `TestDialogue` 是早期唯一让 Codex 直接改过的玩法脚本，计划后续亲手重构 `TestDialogue` 与 `InteractPanel`。

## 辅助分析与建议（Antigravity）

### 1. 第一版死亡流程审查
- `CharacterController.Move(spawnPos)` 接收的是相对位移向量且会做碰撞检测，不能用于传送到世界坐标；瞬移需先禁用 `CharacterController`，设置 `transform.position = spawnPos`，再重新启用，并在 `Retry()` 开头校验当前状态为 `GameFlowDeadState`。
- 把 2 秒等待放在 `PlayingState` 里用 `TimerMgr`，会导致死后 2 秒内仍处于 `Playing` 状态（可按 ESC、Alt），且中途切状态时定时回调会残留；建议死亡瞬间切进 `GameFlowDeadState`，在 `DeadState` 内管理等待并在 `Exit()` 清理定时器。
- `DeathPanel` 声明 `PauseGame => true` 会导致点「重新挑战」切回 `PlayingState` 后，在 `DeathPanel` 0.2 秒淡出销毁、调用 `ReleasePause()` 之前 `Time.timeScale` 仍为 0；建议去掉 `PauseGame`，由 `DeadState` 在弹出 `DeathPanel` 时直接调用 `PlayerMgr.Instance.ShowCursor(true)`。

### 2. HUD 隐藏时机与复活转场选型
- 按企业常见做法对比两种方式：HUD 跟随局内场景（死亡动画期间保留血条、切场景进 `LoadingState` 时统一隐藏）vs 死亡瞬间淡出；结合本项目推荐前者，同时避免复活时销毁重建 `GamePanel`。
- 同场景复活转场对比了三种常见做法（全屏黑幕淡入淡出、真重载当前场景、复用 `LoadingPanel` 做短转场）：因已击杀敌人不复活（避免和任务计数冲突）排除重载场景；解释单场景箱庭与开放世界流式分块的区别（单场景资源已在内存中，无同场景读盘加载；跨场景复活可直接走 `LoadScene`），推荐轻量黑屏转场。

### 3. 排查与二次审查
- **黑幕被 `DevConsole` 盖住**：核对 `Canvas.prefab` 发现 `DevConsole` 挂了独立子 `Canvas` 且开启 `Override Sorting`（`Sort Order = 5000`），同时运行时 `UIManager.ShowPanel` 生成的面板也会追加到 `Canvas` 末尾；建议给黑幕挂独立 `Canvas` 并开启 `Override Sorting`（如 `Sort Order` 高于普通面板的 `0`）。
- **`TimerMgr` 回归风险**：用户一度将 `TimerMgr.Update` 改为全局 `Time.unscaledDeltaTime`，指出这会破坏临时 Buff 在 `Time.timeScale = 0`（暂停/背包）时跟着暂停的已验收行为；建议保留默认 `Time.deltaTime`，新增默认 `false` 的真实时间开关参数。
- **无法复活排查**：核对 `UIManager.ShowPanel<T>` 发现第 50～51 行连续调用了 `panelScript.ShowMe(callback);` 和旧的 `panelScript.ShowMe();`，第二行用 `null` 覆盖了刚传入的复活回调；删除冗余行后恢复正常。
- **交互按钮残留排查**：对照 [记录 15](15-manager-and-npc-interaction.md)、`TestDialogue.cs` 和 `InteractPanel.cs`，确认原因在于 `InteractPanel` 挂在常驻 `Canvas` 上，切场景和 NPC 销毁时均未关闭它，导致进入无 NPC 场景后残留且 `otherObj` 失效；同时整理出多 NPC 互关提示（#54）等重构边界供用户参考。

## 实际采纳与用户调整

最终实现（用户编写，分两批提交）：

- **UI 淡入回调、黑屏转场与真实时间计时器（`c1399f8`）**：
  - `BasePanel.ShowMe(UnityAction callback = null)` 增加淡入完成回调（`alpha >= 1` 时触发）；`UIManager.ShowPanel<T>(UnityAction callback = null)` 透传回调；6 个重写了 `ShowMe` 的子类同步签名。
  - 新增 `UI/Common/BlackPanel.cs`（继承 `BasePanel`）：淡入完成回调后追加 `0.2f` 真实时间定时器再自动 `HidePanel<BlackPanel>()`；本地新建 `Resources/UI/BlackPanel.prefab`（全屏纯黑 Image + 独立 `Canvas`，`Override Sorting = true`，`Sort Order = 6000`）。
  - `TimerMgr` 保持默认使用 `Time.deltaTime`，`AddTimer` 与 `TimeData` 新增 `bool isReal = false` 参数按需使用 `Time.unscaledDeltaTime`。
- **死亡流程接入 GameFlow（`9d9486c`）**：
  - `GameFlowPlayingState`：Enter 恢复 `Time.timeScale = 1`、订阅 `PlayerMgr.OnPlayerStateChange`，收到死亡（`true`）立刻切进 `GameFlowDeadState`；Exit 取消订阅，不再隐藏 `GamePanel`。
  - `GameFlowLoadingState.Enter()`：新增 `UIManager.Instance.HidePanel<GamePanel>()`，切场景时统一清理 HUD。
  - `GameFlowDeadState`：Enter 启动 2 秒定时器弹出 `DeathPanel` 并调用 `PlayerMgr.Instance.ShowCursor(true)`；Exit 调用 `TimerMgr.Instance.RemoveTimer(timer)` 取消定时器并隐藏 `DeathPanel`。
  - `GameFlowMgr.Retry()`：校验当前为 `GameFlowDeadState`，通过 `ShowPanel<BlackPanel>(callback)` 在全黑回调中关开 `CharacterController` 瞬移回 `spawnPos` 并调用 `Health.Respawn()`，切回 `GameFlowPlayingState`。
  - `DeathPanel`：挂载到 `Resources/UI/DeathPanel.prefab`（拖好 `btnRespawn`、`btnBackToTitle` 引用），不声明 `PauseGame`，点击后调用 `Retry()` / `BackToTitle()` 并 `SetNotInteractable()`。
  - `Assets/Settings/DefaultVolumeProfile.asset` 仍按用户决定暂不提交。

## 验证与当前状态

- **#59 死亡流程（用户实测，2026-12-02，当次聊天报告）**：死亡后 2 秒弹出死亡面板、黑屏转场回到出生点复活、返回标题流程均正常。关闭 #59。
- **#60 Play Mode 回归（用户实测，2026-12-02，当次聊天报告）**：
  1. BeginScene 启动显示开始界面：**通过**。
  2. 编辑器直进 `DemoScene`/`PracticeScene`/`GMScene`：**未测（用户认为非正式流程，决定跳过）**。
  3. 开始界面「继续游戏」「练习场」经加载界面进入，GamePanel 正常、光标锁定：**通过**。
  4. ESC 打开暂停菜单 → 打开设置 → ESC 逐层关闭恢复游戏：**通过**。
  5. 背包、任务、Buff 面板暂停、关闭恢复、ESC 关闭：**通过**。
  6. 暂停菜单「返回标题」→ 开始界面光标正常 → 再进游戏光标锁定、时间正常：**通过**。
  7. 暂停时 Alt+Tab 切出再切回：**复现光标被锁，再按一次 Alt 可恢复；用户决定暂不处理**。
  8. 死亡流程（#59）：**通过**。
- **新发现问题**：站在 NPC 交互范围内通过暂停菜单返回标题，再进入无 NPC 场景时 `InteractPanel` 残留且点击报错，已另开 Issue，用户计划后续重构 `TestDialogue` / `InteractPanel`。
- **静态核验边界**：`BlackPanel.prefab` 未挂 `Graphic Raycaster`（当前由 `DeathPanel.SetNotInteractable()` 兜底）；`TimerMgr` 改回默认 `Time.deltaTime` 后未重跑控制台 Buff 自动检查。

## 论文素材与证据入口

- 可说明：单场景箱庭与大世界流式加载的转场边界；通过 `ShowMe(callback)` 回调参数解耦转场面板与业务逻辑；全局计时器区分游戏时间（`deltaTime`，服务 Buff 暂停）与真实时间（`unscaledDeltaTime`，服务转场 UI）；子 `Canvas` 的 `Override Sorting` 层级控制。
- 代码：`Assets/Scripts/Managers/GameFlow/`、`Assets/Scripts/UI/GamePanel/DeathPanel.cs`、`Assets/Scripts/UI/Common/BlackPanel.cs`、`Assets/Scripts/Base/BasePanel.cs`、`Assets/Scripts/Managers/UIManager.cs`、`Assets/Scripts/Managers/TimerMgr.cs`。
