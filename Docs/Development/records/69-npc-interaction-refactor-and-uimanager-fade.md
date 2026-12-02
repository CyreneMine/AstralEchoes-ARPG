# NPC 交互重构（Trigger 触发）、UIManager 淡出重开修复与控制台 Esc 冲突处理

日期：2026-12-02。代码与场景提交：`9230d58`（交互重构与 UIManager 修复）、`35a26e9`（控制台移除 Esc 关闭）、`3d088e7`（三场景玩家预制件覆盖同步），基于 `b9ba458`。玩法与 UI 脚本重构由用户编写；`DevConsole.cs` 由 Antigravity 按助手维护边界修改；本地预制件 `Cyrene_Blender4.2.prefab` 写回由用户在编辑器中完成。

协助工具：Antigravity（代码审查、排查触发与淡出竞态、排查多场景重复玩家组件、修改 `DevConsole.cs`、文档和仓库管理）。

相关 Issue：`refs #63`（NPC 交互按钮切场景残留与重构）、`refs #54`（多 NPC 互关提示）、`refs #34`（每帧 `OverlapSphere` GC）、`refs #27`（淡出 0.2 秒内重开面板丢失）、`refs #52`（调试控制台和暂停菜单抢 Esc）；待用户复测后关闭。

## 用户观察与目标

- 12-02 回归中发现站在 A 场景 NPC 面前返回标题、再进无 NPC 场景时交互按钮（`InteractPanel`）残留且点击报错（#63）。因 `TestDialogue` 是早期唯一由 Codex 直接修过 bug 的玩法脚本（[记录 15](15-manager-and-npc-interaction.md)），用户决定借机亲手重构。
- 同时委托助手先解决 #52（调试控制台与暂停菜单抢 Esc）。
- 重构与实测过程中陆续观察到：
  1. 改用 Trigger 触发器后，离开 NPC 时交互按钮消失又立刻重新显示。
  2. 原地与 NPC 对话时狂按 F 和左键，交互按钮有时仍然会消失。

## 用户提出的想法

1. 放弃每帧 `Physics.OverlapSphere` 轮询，改在 `TestDialogue` 上使用 `BoxCollider` 触发器（`OnTriggerEnter` / `OnTriggerExit`）和 `currentCollider` 记录当前进入范围的玩家。
2. 在 `DialogueMgr` 增加 `onDialogueEnd` 事件，由 `TestDialogue` 在 `OnEnable`/`OnDisable` 成对订阅，解决原地对话结束后玩家未离开触发器、按钮不重新显示的问题。
3. 坚持保留 `InteractPanel` 离开和点击对话时的淡出动画（认为立即销毁画面生硬），追问 `UIManager.HidePanel` 用局部变量暂存旧面板、以及 `InteractPanel.ClickDialogue` 提前置空 `owner` 的原因；同时主动提出原 `otherObj` 命名不够准确，将其改名为 `owner` / `SetOwner`。
4. 将 `DemoScene` 玩家实例的组件与 `Player` Tag 通过 `Apply All` 统一写回本地 `Cyrene_Blender4.2.prefab`，并清理另外两个场景的重复 Added Components。

## 辅助分析与建议（Antigravity）

1. **#52 调试控制台 Esc 冲突**：按助手维护范围修改 `Assets/Scripts/UI/DevConsole.cs`，去掉 `escapeKey` 关闭分支，只保留 `F1` 开关和右上角 `×` 按钮，并同步标题栏副标题文字。
2. **离开范围消失后立刻重显排查**：定位到 `TestDialogue.OnTriggerExit` 第 43 行多粘贴了一句 `OpenInteractPanel()`，删除后恢复。
3. **重构审查与修正建议**：
   - `OnDestroy` 最初误写在 `InteractPanel` 上（挂在常驻 `Canvas` 切场景不销毁），指出应移到 `TestDialogue.OnDestroy` 并以 `currentCollider != null` 判断，切场景销毁时传 `false` 立即关闭。
   - `ReCheckTrigger` 最初在同一帧连写 `boxCollider.enabled = false; boxCollider.enabled = true;`，指出物理步进尚未运行可能不重发 `OnTriggerEnter`，建议直接检查 `currentCollider != null` 重新打开 `InteractPanel` 并绑定 `SetOwner(gameObject)`（因面板关闭后已销毁，新实例化面板引用为空）。
   - `TestDialogue` 不再绕道 `GamePanel` 开关 `InteractPanel`，避免 `GamePanel` 隐藏时产生空引用。
4. **狂按 F 与左键按钮消失（#27 根因）**：
   - 定位根因在 `UIManager.HidePanel` 淡出 0.2 秒期间旧面板仍留在 `panels` 字典中；短对话在 0.2 秒内结束重开 `InteractPanel` 时，`ShowPanel` 返回了正在淡出等待销毁的旧实例，零点几秒后被销毁回调删掉。
   - 建议 `HidePanel` 先用局部变量捕获旧面板并立即 `panels.Remove(name)`，旧面板继续淡出销毁、新面板互不冲突（且配合暂停请求计数不会打乱计数），从而在不取消淡出动画的前提下根治 #27；同时在 `InteractPanel.ClickDialogue` 开头判空并提前置空 `owner` 防止淡出期 F 键二次触发。
5. **三场景重复玩家组件拦截**：提交前检查 `DemoScene.unity` 差异发现玩家实例 `Apply All` 把 `PlayerCombat`、`PlayerHealth`、`PlayerController` 写入了 `Cyrene_Blender4.2.prefab`，随即核查发现 `GMScene.unity` 与 `PracticeScene.unity` 仍保留这三个场景覆盖的 Added Components，及时暂停提交提醒用户仅 Revert 三个重复 Added Components，保留各场景出生点位置。

## 实际采纳与用户调整

- **NPC 交互与 UIManager 修复（`9230d58`）**：
  - `TestDialogue`：删除旧 `Update` 轮询；`Start` 自动补 `BoxCollider` Trigger；`OnTriggerEnter` / `OnTriggerExit` 用 `Player` Tag 与 Layer 判断，维护 `currentCollider`；`OnEnable` / `OnDisable` 订阅 `DialogueMgr.onDialogueEnd`，回调 `ReCheckTrigger` 在 `currentCollider != null` 时重建 `InteractPanel` 并调用 `SetOwner(gameObject)`；`OnDestroy` 在 `currentCollider != null` 时立即关闭 `InteractPanel`；不再经 `GamePanel` 转手。
  - `DialogueMgr` / `DialoguePanel`：新增 `onDialogueEnd` 事件并在 `EndDialogue()` 触发。
  - `InteractPanel`：字段 `otherObj` 改名为 `owner`（`SetOwner`），`ClickDialogue()` 判空并提前 `owner = null` 防重入，保留淡出动画。
  - `GamePanel`：删除不再使用的 `OpenInteractPanel`、`CloseInteractPanel` 和 `UpdateHpBar`。
  - `UIManager.HidePanel`：先以局部变量保存 `BasePanel panel = panels[name]` 并立即 `panels.Remove(name)`，再执行淡出或立即销毁。
- **调试控制台 Esc 冲突（`35a26e9`）**：`DevConsole.cs` 移除 Esc 关闭逻辑，标题栏副标题改为 `F1 开关 · 只用于验证玩法接口`。
- **三场景同步（`3d088e7`）**：`DemoScene`、`GMScene`、`PracticeScene` 移除玩家实例上重复的 `PlayerCombat`、`PlayerHealth`、`PlayerController` 场景覆盖（统一由本地 `Cyrene_Blender4.2.prefab` 提供）。

## 验证与当前状态

- **静态核验（2026-12-02）**：核对全部改动脚本及三场景 YAML，确认 `DemoScene`、`GMScene`、`PracticeScene` 均无重复玩家控制/生命/战斗组件且未改动出生点坐标，`Cyrene_Blender4.2.prefab` 已包含 `Player` Tag 及上述三个组件。
- **待实测确认（不关闭相关 Issue）**：
  - #63 / #54 / #34 / #27：改完 `UIManager.HidePanel`、`InteractPanel` 防重入及三场景去重后，尚未在聊天中记录最终 Play Mode 复测结论（狂按 F + 左键、切场景无残留、GMScene/PracticeScene 玩家移动与对话正常）。
  - #52：控制台移除 Esc 关闭后尚未记录 Play Mode 复测结论。
- **已知小冗余**：`UIManager.HidePanel` 的 `else` 分支第 81 行仍有一句无害的 `panels.Remove(name)`（第 67 行已移除），不影响运行。

## 论文素材与证据入口

- 可说明：交互检测从每帧 `Physics.OverlapSphere` 轮询演进为物理 Trigger 事件 + `DialogueMgr.onDialogueEnd` 观察者通知（同时解决每帧 GC、多 NPC 互相覆盖和切场景残留）；`UIManager` 面板异步淡出期间的字典生命周期竞态（#27）及通过“先移出字典 + 局部变量闭包捕获旧实例”根治的工程实践。
- 代码：`Assets/Scripts/Object/NPC/TestDialogue.cs`、`Assets/Scripts/UI/GamePanel/InteractPanel.cs`、`Assets/Scripts/Managers/DialogueMgr.cs`、`Assets/Scripts/Managers/UIManager.cs`、`Assets/Scripts/UI/DevConsole.cs`。

## 补充（2026-12-02 实测闭单）

- 用户于 2026-12-02 当次聊天中在 Play Mode 完成复测并确认全部通过（含狂按 F + 左键重开 `InteractPanel`、切场景无残留、控制台不抢 Esc、三场景玩家去重后运行正常）。已关闭 #63、#54、#34、#27、#52。
