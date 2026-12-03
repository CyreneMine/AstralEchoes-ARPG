# 73. 镜头跟随阻尼调整与 FreeLook Camera 改为共用预制件

日期：2026-12-03，基于 `9f9f45f`。场景与配置提交：`e6aea11`。涉及 `Assets/Prefabs/Camera/FreeLook Camera.prefab`（新增）、GMScene、DemoScene、PracticeScene、`.gitignore`。

协助工具：Claude Code（下文写作 Claude）：讲解现有镜头配置、分析拖后原因、给出参数建议，核对预制件与场景，按用户同意移动预制件并修改 `.gitignore`。

相关 Issue：#64（新开，`待验证`）

## 用户观察与目标

1. **镜头是怎么做的**：用户记得自己没有写过镜头跟随的代码，问是不是用 Cinemachine 做的、具体怎么做（当次聊天）。
2. **跟随有拖后感**：用户觉得"摄像机在人物移动后有一个缓慢达到对应位置的效果"，不太好，想改掉（当次聊天原话）。

## 用户提出的想法

- 用户判断镜头跟随是用 Cinemachine 组件配置的，不是自己写的代码。Claude 核对场景文件后确认如此。
- 用户希望去掉移动后镜头慢慢追上的效果。
- 听完 Claude 关于"三个场景各有一台独立相机"的说明后，用户在编辑器里把相机做成预制件，并替换了三个场景里的相机（用户在当次聊天中确认是自己做的）。

## 辅助分析与建议（Claude）

**现有配置**（依据 GMScene 场景文件和 Cinemachine 3.1.7 源码）：

- `Main Camera` 挂 `CinemachineBrain`（Update Method 为 Smart Update），负责把当前虚拟相机算出的位置、朝向写到真实相机上。
- `FreeLook Camera` 是虚拟相机，组件组合与菜单里的 FreeLook 预设一致：
  - `CinemachineCamera`：Tracking Target 为玩家预制件里的空物体 `FollowPoint`（模型根节点下，本地高度 1.102，不在骨骼上），LookAt 为空，FOV 60。
  - `CinemachineOrbitalFollow`：Three Ring 模式，三环半径/高度为 2/5、4/2.25、2.5/0.1；水平轴 -180～180 循环；缩放轴固定为 1；Binding Mode 为 World Space。
  - `CinemachineRotationComposer`：目标保持在画面中央。
  - `CinemachineInputAxisController`：Look Orbit X/Y 读 `InputSystem_Actions` 的 Look 动作，Y 的 Gain 为 -1。
  - `CinemachineFreeLookModifier`：列表为空，没有作用。
- 镜头相关的用户代码有两处：`PlayerMovementState.Spin()` 用相机水平朝向计算移动方向（镜头相对移动）；`CameraCursorLock` 按光标模式开关输入组件、按设置修改 Gain（见[记录 32](32-cursor-mode-camera-and-panel-pause.md)、[70](70-pause-subpanels-setting-and-new-game.md)）。
- World Space 绑定让环绕角度不随角色转身变化，避免"角色按相机方向转身 → 相机又跟着角色转"的互相带动。

**拖后原因**：

- 主因是 OrbitalFollow 的 Position Damping 为 (1, 1, 1)。源码 `TargetTracking.cs` 中位置阻尼在"相机看向目标"的局部坐标里计算：Z 是前后（远近），X 是屏幕左右，Y 是上下。
- 次因是 RotationComposer 的 Damping 为 (0.5, 0.5)：位置拖后后，朝向回正又慢半拍。
- 旋转阻尼 Rotation Damping 在 World Space 模式下不生效（源码 `GetEffectiveRotationDamping` 对 World Space 返回 0），不用调。

**建议**：

- 这类手感没有统一标准。动作游戏常见的做法是水平方向跟紧、垂直方向留一点缓冲。起始值建议 Position Damping (0, 0.2, 0)、Composer Damping (0.1, 0.1)，觉得太硬可给 X、Z 各加 0.1 左右。
- 设成 0 不会引起抖动：`FollowPoint` 不在骨骼上；`CharacterController.Move` 在 `Update` 中调用，Brain 用 Smart Update，在角色移动之后才更新镜头。
- Play Mode 里改的值退出时会还原，用 Copy Component / Paste Component Values 带出来；三个场景的相机各自独立，要各改一次。
- 三个场景各一台相机，以后每次调手感都要改三遍。更常见的做法是把相机装配做成预制件，场景只放实例；Tracking Target 无法存进预制件，要在每个实例上单独指定（实例覆盖）或运行时设置。

**核对用户做好的预制件后发现的问题**：

- 预制件保存在 `Assets/Resources/Prefab/`，该目录被 `.gitignore` 排除。场景只存"引用某个 GUID 的预制件"，预制件本身不入库，克隆后三个场景都会缺相机。
- Resources 适合放运行时用 `Resources.Load` 按路径加载的资源（如 UI 面板），里面的资源都会打进包；相机是场景直接引用的，不需要放在 Resources。
- 相机预制件只含 Cinemachine 组件和用户脚本，没有第三方美术素材，可以入库。建议移到 `Assets/Prefabs/Camera/` 并在 `.gitignore` 里放行。

## 实际采纳与用户调整

- **阻尼**：用户在编辑器里调整，最终值为 Position Damping (0, 0.2, 0)、RotationComposer Damping (0.1, 0.1)，与 Claude 给出的起始建议一致（用户声明"改好了"）。
- **预制件**：用户在编辑器中把 FreeLook Camera 保存为预制件（12-03 18:18，初始位置 `Assets/Resources/Prefab/`），替换了 GMScene、DemoScene、PracticeScene 中的相机。每个实例单独把 Tracking Target 指回本场景玩家的 `FollowPoint`；名字仍为 `FreeLook Camera`，`DemoSceneBuilder` 按名字查找相机，不受影响。
- **移动位置**：用户同意移动（"移过去"）。Claude 先把预制件和 `.meta` 备份到工程的 `Backups/2026-12-03_FreeLookCamera/`（不入库），再连同 `.meta` 移到 `Assets/Prefabs/Camera/`，GUID `9da04496cb96c674f81265926d85d9dc` 不变，三个场景无需修改。编辑器开着时，用 `MenuPanelSetup` 已有的请求文件 `Temp/MenuUI.request`（空请求，只触发 `AssetDatabase.Refresh()`）完成刷新，Unity 生成了 `Assets/Prefabs.meta` 和 `Assets/Prefabs/Camera.meta`。
- **`.gitignore`**：在 `/Assets/*` 白名单中加入 `!/Assets/Prefabs/`、`!/Assets/Prefabs.meta`，并注明只放自己制作、不含第三方美术素材的预制件。
- **暂未处理**：`Main Camera`（挂 `CinemachineBrain`）仍是每个场景一份；镜头没有防穿墙（未挂 `CinemachineDeoccluder`）。

## 验证与当前状态

- **用户声明**：阻尼已在编辑器里调好（12-03 当次聊天）。
- **静态核验**（`e6aea11`）：
  - 预制件参数为上述阻尼值，带 `CameraCursorLock`，Binding Mode 仍为 World Space。
  - 三个场景各有 1 个该预制件的实例，`Target.TrackingTarget` 都指向玩家预制件的 `FollowPoint`；实例上没有阻尼覆盖；旧的场景内相机物体已删除，原先只有场景根列表引用它，没有其他物体引用。
  - PracticeScene 的 `Main Camera` 旋转出现浮点级变化（Cinemachine 驱动的写回），不是手动修改。
  - 移动后 Unity 刷新日志无报错；`git check-ignore` 确认预制件不再被忽略。
- **运行证据**：无。移动到 `Assets/Prefabs/Camera/` 之后还没有在 Play Mode 或构建中运行。
- **待验证**：#64（三个场景是否有 Missing Prefab、跟随手感、光标模式锁镜头、灵敏度设置）。
- **工作区中未提交的改动**：`Assets/Settings/DefaultVolumeProfile.asset`（[记录 61](61-hit-reaction-and-dodge-invincibility.md) 12-01 补查段落中用户决定默认 Volume 暂不提交）；`ProjectSettings/ProjectSettings.asset` 的 `preloadedAssets` 多了 `InputSystem_Actions`。经核对，Input System 在构建前会把项目级输入动作临时加入预加载列表、构建后移除；这一项是构建后没有清掉的残留，用户尚未决定如何处理，本次不提交。

## 论文素材与证据入口

- 可用于说明：第三人称镜头采用 Cinemachine 组件配置，而不是手写跟随；位置阻尼与构图阻尼对跟随手感的影响，以及 World Space 绑定与镜头相对移动的配合；通过预制件统一三个场景的镜头配置。
- Cinemachine 为 Unity 官方包，镜头跟随算法不是本项目原创；本项目的工作是参数选择、与输入和光标模式的接入。
- 证据：`Assets/Prefabs/Camera/FreeLook Camera.prefab`、三个场景文件、`Assets/Scripts/Object/Common/CameraCursorLock.cs`、`Assets/Scripts/Object/Player/State/PlayerMovementState.cs`，提交 `e6aea11`。手感调整没有测量数据，不写量化结论。

## 补充（2026-12-03 实测闭单）

- 用户在 2026-12-03 当次聊天中确认，已在三个场景验证 #64 列出的四项：没有 Missing Prefab、镜头不再拖后、按住 Alt 时镜头不转、灵敏度设置生效，均没有问题。用户没有说明是在 Play Mode 还是在构建中验证。已关闭 #64。
