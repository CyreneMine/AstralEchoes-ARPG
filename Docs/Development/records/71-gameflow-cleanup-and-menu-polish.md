# GameFlow 收尾清理（#62）与开始/加载界面微动效

日期：2026-12-02。代码提交：`4aabdaf`（#62 收尾清理）、`a245012`（开始界面悬停光标与加载界面转圈），基于 `dc2f82b`。#62 收尾清理和开始界面悬停光标（`ButtonHoverListener`、`BeginPanel`）由用户编写；加载界面右下角转圈（`LoadingPanel.cs` 与本地 `LoadingPanel.prefab` 绑定，改前备份于 `Backups/2026-12-02_LoadingPanel/`）由用户明确委托 Antigravity 完成。

协助工具：Antigravity（编写加载转圈旋转、讲解 UGUI `IPointerEnterHandler`/`ISelectHandler`、代码审查、文档和仓库管理）。

相关 Issue：关闭 #62（GameFlow 收尾清理）；关联 #51（菜单面板 Play Mode 回归）。

## 用户观察与目标

- 清理 GameFlow 遗留小债（#62）：删除不再使用的 `SceneType`、去掉 `BagPanel` 残留的手动光标切换、将 `GamePanel.ShowMe` 统一为 `PlayerMgr.Instance.OpenInput()`。
- 顺手补齐两处菜单微动效：加载界面右下角转圈图标旋转（委托助手完成），以及开始界面左侧菱形标记 `SelectMark` 随鼠标悬停/键盘选中跟随移动（由用户自己实现）。

## 用户提出的想法

1. 独立完成 #62 的三项代码清理（`UIManager` 泛型 `HidePanel<T>` 与 `else` 分支冗余 `Remove` 已在前一轮清理完毕）。
2. 针对开始界面菱形光标，选择实现 `IPointerEnterHandler` / `ISelectHandler` 通用监听组件 `ButtonHoverListener`，在 `BeginPanel.Init` 中通过 `BindHover` 动态挂载并订阅；考虑到事件仅在触发瞬间执行一次，决定保留简洁的垂直位置瞬移对齐，不做额外平滑插值。

## 辅助分析与建议（Antigravity）

1. **加载转圈实现**：备份 `LoadingPanel.prefab` 至 `Backups/2026-12-02_LoadingPanel/`，在 `LoadingPanel.UpdateDoSomething()` 用 `Time.unscaledDeltaTime` 顺时针旋转 `spinner`（默认 `180f` 度/秒），并直接绑定预制件中 `Spinner` 的 `RectTransform`。
2. **开始界面光标方案讲解**：对比 `IPointerEnterHandler`/`ISelectHandler` 小组件与 `EventTrigger` 的差异，说明 `OnSelect` 表示焦点选中而非鼠标按下，并提示可用代码给 5 个按钮动态 `AddComponent` 免去手动改预制件。
3. **代码审查发现的小隐患**：指出 `BeginPanel.cs` 中 `btn.AddComponent<ButtonHoverListener>()` 实际依赖 IDE 自动引入的 `Unity.VisualScripting` 扩展方法（`Component` 本身无 `AddComponent`），建议改为 `btn.gameObject.AddComponent<ButtonHoverListener>()` 并删除多余 `using`。

## 实际采纳与用户调整

- **#62 收尾清理（`4aabdaf`）**：
  - 删除 `Assets/Scripts/Managers/GameFlow/SceneType.cs` 及 `.meta`。
  - `BagPanel.cs`：删除 `Init` 中的 `ShowCursor(true)` 与 `HideMe` 回调中的 `ShowCursor(false)`。
  - `GamePanel.cs`：`ShowMe` 中的 `PlayerMgr.Instance.inputActions.Enable()` 改为 `PlayerMgr.Instance.OpenInput()`。
- **界面微动效（`a245012`）**：
  - 新增 `Assets/Scripts/UI/Common/ButtonHoverListener.cs`（实现 `IPointerEnterHandler`、`ISelectHandler`，通过 `OnHover` 事件传出 `RectTransform`）。
  - `BeginPanel.cs`：新增 `selectMarkTransform` 字段（已在本地 `BeginPanel.prefab` 绑定 `SelectMark`），`BindHover` 为 5 个按钮动态添加 `ButtonHoverListener` 并将 `selectMarkTransform` 的 Y 坐标同步到当前悬停/选中按钮；按审查建议改为 `btn.gameObject.AddComponent` 并清理多余 `using`。
  - `LoadingPanel.cs`：新增 `spinner`、`spinSpeed` 并在 `UpdateDoSomething()` 中使用 `Time.unscaledDeltaTime` 顺时针旋转（Antigravity 实现）。

## 验证与当前状态

- **用户 Play Mode 实测（2026-12-02，当次聊天报告）**：#62 清理后背包与游戏面板开关、开始界面菱形光标跟随移动、加载界面右下角转圈旋转均测试通过。关闭 #62。
- **留待远期**：#62 备注中的“非暂停但需光标面板拆成独立请求计数”仅在未来新增同类面板时再考虑，当前只有 `DialoguePanel` 一个，不做过度设计。

## 论文素材与证据入口

- 代码：`Assets/Scripts/UI/Common/ButtonHoverListener.cs`、`Assets/Scripts/UI/BeginPanel/BeginPanel.cs`、`Assets/Scripts/UI/Common/LoadingPanel.cs`、`Assets/Scripts/UI/GamePanel/BagPanel.cs`、`Assets/Scripts/UI/GamePanel/GamePanel.cs`。
