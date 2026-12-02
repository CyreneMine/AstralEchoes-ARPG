# 暂停菜单子面板、镜头灵敏度设置系统与开始界面新档重置

日期：2026-12-02。代码与场景提交：`b2714b4`（设置系统与镜头灵敏度）、`5da2e1c`（操作说明、确认框、开始界面按钮与新档清空）、`5d8ea60`（`BeginScene` 主相机 URP 组件），基于 `8b52351`。全部玩法与界面脚本由用户编写；本地预制件 `SettingPanel.prefab` 左侧标签位置与默认选中态由 Antigravity 按用户要求调整（改前备份于 `Backups/2026-12-02_SettingPanel/`），音频/视频标签的失活与 `ControlsPanel`、`ConfirmPanel` 挂脚本由用户在编辑器完成。

协助工具：Antigravity（调整 `SettingPanel.prefab` 左侧标签坐标、讲解 Cinemachine 3.1.7 轴控制与设置系统职责划分、代码审查、文档和仓库管理）。

相关 Issue：关闭 #61（暂停菜单的子面板：操作说明、返回标题确认框、设置面板关闭及开始界面设置）；更新 #51（菜单面板 Play Mode 回归进展）。

## 用户观察与目标

- 接续完成 #61：给 `ControlsPanel`、`ConfirmPanel` 编写脚本并接入 `PausePanel`；完善 `SettingPanel` 的关闭、重置、应用和镜头灵敏度调节；顺手把开始界面 `BeginPanel` 的「设置」与「新的旅程」按钮和标题页 ESC 一并补齐。
- 当前阶段音频与画质尚未展开，用户决定设置界面暂时只开放「镜头」灵敏度一项，其余标签先失活隐藏。

## 用户提出的想法

1. 先独立完成 `ControlsPanel`（只声明 `IsPopup`，不声明 `PauseGame`）和通用 `ConfirmPanel`（支持自定义提示语及确认/取消回调），接入 `PausePanel` 的「操作说明」与「返回标题」。
2. 请求助手把 `SettingPanel.prefab` 左侧标签顺序从上到下重排为「镜头 → 音频 → 视频」，再由自己手动失活音频和视频标签。
3. 主动提出用独立的数据结构类存放设置参数，询问命名、放置位置、Cinemachine 3 调灵敏度的方式，以及 `SettingMgr` 如何拿到场景上的 `CameraCursorLock`。
4. 了解“让场景组件主动拉取 + 订阅管理器事件”的观察者模式后，独立新建 `SettingData` 与 `SettingMgr`，在 `CameraCursorLock` 订阅 `OnSettingChanged`，并在 `SettingPanel` 中加入重置默认（`btnReset`）、应用（`btnApply`）、关闭自动保存（`HideMe`）。
5. 给 `BeginPanel` 补齐「设置」和「新的旅程」（先弹确认框再重置存档），并给 `PlayerMgr`、`MissionMgr`、`PlayerItemMgr` 各自增加 `ResetData()`，同时在 `GameFlowTitleState.Update` 补齐 ESC 关闭弹窗。

## 辅助分析与建议（Antigravity）

1. **`ControlsPanel` & `ConfirmPanel` 审查**：建议 `PausePanel` 点确认返回标题时先立即隐藏 `PausePanel` 再 `BackToTitle()`（避免 `LoadingPanel` 淡入时透出底下面板淡出），并把 `ConfirmPanel` 自身关闭放进 `OnclickConfirm()` 方便后续复用。
2. **设置系统架构与 Cinemachine 3.1.7 核实**：
   - 按企业常见做法推荐独立 `SettingData` + `SettingMgr`（与角色进度 `*SaveData` 分离，清空游戏进度时不误清系统设置），并强调不要让 `SettingMgr` 去找场景组件，而是由 `CameraCursorLock` 在 `OnEnable` 拉取当前设置并订阅 `OnSettingChanged`、`OnDisable` 成对退订。
   - 核对工程 `DemoScene.unity` 与 PackageCache 中 Cinemachine 3.1.7 源码，确认输入灵敏度位于 `CinemachineInputAxisController.Controllers`（Inspector 中显示为 `Driven Axes`）的 `Look Orbit X`（默认 `Gain = 1`）与 `Look Orbit Y`（默认 `Gain = -1`），提醒同时调整 X/Y 两轴保持手感一致。
3. **设置与新档审查发现的问题**：
   - `CameraCursorLock` 第一版漏了 `OnDisable` 退订 `OnSettingChanged`（切场景后拖动滑条会报 `MissingReferenceException`）以及 `OnEnable` 首次拉取（最初写在 `SettingMgr` 构造方法里广播，此时订阅者尚未注册，切场景也不会重跑）；
   - `SettingMgr` 最初 `LoadData` / `SaveData` 传了 `"SettingData.json"`（`JsonMgr` 会自动拼 `.json` 导致读写错开或生成双后缀），改为统一传 `"SettingData"`；
   - `BeginPanel` 的「新的旅程」最初只替换了内存里的 `PlayerSaveData`（未写盘，且未清任务、背包与 Buff），建议在三个管理器各自补 `ResetData()` 落盘，并在 `BuffMgr.ClearAll()` 访问 `PlayerMgr.Instance.player` 前加判空后一并清理。

## 实际采纳与用户调整

- **设置系统与镜头灵敏度（`b2714b4`）**：
  - 新增 `Data/Save/SettingData.cs`（`sensitivity = 1` 及预留音量/静音字段）与 `Managers/SettingMgr.cs`（`BaseManager` 单例，通过 `JsonMgr` 读写 `"SettingData"`，提供 `SetSensitivity`、`SetSettingData`、`Save` 与 `OnSettingChanged` 事件）。
  - `CameraCursorLock`：在 `OnEnable`/`OnDisable` 成对订阅/退订 `SettingMgr.OnSettingChanged` 并同步当前灵敏度到 `Look Orbit X`（`+sensitivity`）与 `Look Orbit Y`（`-sensitivity`）。
  - `SettingPanel`：绑定 `btnClose`、`btnReset`、`btnApply`、`sldSensitivity`，拖动实时生效，点应用或关闭时自动保存。本地 `SettingPanel.prefab` 备份至 `Backups/2026-12-02_SettingPanel/`，调整左侧标签位置并默认选中镜头页，音频/视频标签由用户手动失活。
- **暂停子面板、开始界面与新档清空（`5da2e1c`）**：
  - 新增 `UI/Common/ControlsPanel.cs`（`IsPopup => true`、`btnClose` 关闭）和 `UI/Common/ConfirmPanel.cs`（`IsPopup => true`、`Init(message, confirmCallback, cancelCallback)`，确定与取消均自动关闭自己），挂至本地预制件并完成引用绑定。
  - `PausePanel`：接通 `btnControls`，`btnBackToTitle` 改为先弹 `ConfirmPanel`，确认后立即隐藏 `PausePanel` 再 `BackToTitle()`。
  - `BeginPanel`：接通 `btnSetting`；`btnNewGame` 经 `ConfirmPanel` 确认后依次调用 `PlayerMgr.ResetData()`、`MissionMgr.ResetData()`、`PlayerItemMgr.ResetData()`、`BuffMgr.ClearAll()`，再加载 `DemoScene`。
  - `PlayerSaveData` 默认 `level = 1`；`PlayerMgr`、`MissionMgr`、`PlayerItemMgr` 新增 `ResetData()` 重置内存并存盘；`BuffMgr.ClearAll()` 增加 `PlayerMgr.Instance.player != null` 判空；`GameFlowTitleState.Update` 新增 `UI.Cancel` 调 `CloseTopPopup()`。
- **场景（`5d8ea60`）**：`BeginScene.unity` 主相机补齐 URP `UniversalAdditionalCameraData` 组件。

## 验证与当前状态

- **用户 Play Mode 实测（2026-12-02，当次聊天分两轮确认全部通过）**：
  1. 暂停菜单操作说明（打开、关闭按钮、ESC）、返回标题确认框（取消与确定）、设置面板（镜头灵敏度 X/Y 同步、重置默认、应用与关闭保存、重进/切场景生效且无报错）全部通过。
  2. 开始界面「设置」与标题页 ESC 关闭、「新的旅程」弹确认框清空等级/任务/背包/Buff 并落盘进入 `DemoScene` 全部通过。
- **Issue 同步**：关闭 #61；在 #51 留言更新进展（#51 中的下拉框、隐藏 `btnContinue` 后按钮上移、非 16:9 适配等专项仍未单独测，暂不关闭）。
- **小习惯记录**：`CameraCursorLock.OnEnable` 首次同步使用了 `SettingMgr.Instance.SetSensitivity(...)` 触发事件而非直接调用自身私有方法，当前运行正常。

## 论文素材与证据入口

- 可说明：系统设置档与角色进度档的生命周期分离设计；Cinemachine 3.1.7 `CinemachineInputAxisController.Controllers` 轴增益与事件订阅驱动的零耦合配置同步；为什么单例构造方法内触发事件会丢失订阅者，以及接收方“初始化拉取 + 事件订阅 + 成对退订”的标准写法。
- 代码：`Assets/Scripts/Data/Save/SettingData.cs`、`Assets/Scripts/Managers/SettingMgr.cs`、`Assets/Scripts/Object/Common/CameraCursorLock.cs`、`Assets/Scripts/UI/BeginPanel/SettingPanel.cs`、`Assets/Scripts/UI/BeginPanel/BeginPanel.cs`、`Assets/Scripts/UI/Common/ControlsPanel.cs`、`Assets/Scripts/UI/Common/ConfirmPanel.cs`。
