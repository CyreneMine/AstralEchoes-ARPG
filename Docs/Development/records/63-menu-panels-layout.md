# 菜单界面布局：开始界面、ESC 菜单、操作说明、设置、确认框五个预制件

日期：2026-11-30。工程版本：基于 `42cb7e7`；布局工具 `7dbc4f6`（12-01 提交）。生成的预制件和补充图片是本地文件，不入库；布局工具 `Assets/Editor/MenuPanelSetup.cs` 提交时入库。

协助工具：Claude Code。界面草案是 Claude Code 当天写的设计说明（本地 `素材/界面设计/开始界面与ESC菜单布局.md`），效果图由 Codex 生图（B19），任务说明是用户提供的 `素材/界面设计/拼UI任务提示词.md`。

相关 Issue：#17（场景切换）、#23（统一暂停）；新的待办见文末，提交推送时开 Issue。

分工：
- 用户：给出任务说明和边界；要求不擅自新增脚本、不改现有脚本；同意新增布局工具并长期保留；确认命名草案；同意加做确认框；关闭 Unity 让工具用批处理执行。
- Claude Code：拟命名，指出任务说明和“不加脚本”的冲突，补画缺少的图片，写布局工具，生成预制件，渲染预览并和效果图对比，写本记录和同步文档。没有改任何现有脚本，也没有给预制件挂脚本。

## 用户观察与目标

- 按设计稿拼四个界面的预制件，只做布局，不写玩法逻辑；面板脚本、场景切换（#17）、统一暂停（#23）、存档清空由用户自己写（任务说明）。
- “看看你需要我的什么协助 不允许私自添加脚本文件以及修改目前的脚本文件”（当次聊天）。

## 用户提出的想法

1. 任务说明要求写一个编辑器工具生成预制件，可以重复执行，预制件已存在时先询问是否覆盖；生成前把 `Resources/UI` 备份到工程外。
2. 预制件名和以后写的面板类名一致（`UIManager.ShowPanel<T>()` 按类名加载）；命名先确认再动手。
3. 不改调试控制台的 Esc，记成待办；做完写开发记录、同步 ASSET_RESTORE，不提交。
4. 看到冲突说明后选择“允许，长期保留”新增工具；命名“按草案”；确认框“一起做”；Unity 由用户关掉，用批处理跑（当次聊天的选项回答）。
5. 预制件生成期间，用户已经开始写面板脚本（`Assets/Scripts/UI/BeginPanel/` 下的 `BeginPanel`、`SettingPanel`）。设置面板的类名是 `SettingPanel`，和草案的 `SettingsPanel` 不一致；Claude Code 收尾核对时发现后，用户决定“预制件改成 SettingPanel”（当次聊天）。

## 辅助分析与建议（Claude Code）

### 1. 开工前需要用户定的事

- **新增脚本的冲突**：任务说明第 2 步要新建 `MenuPanelSetup.cs`，和“不允许私自添加脚本”冲突。给了三个选项：长期保留（推荐，和 `UIReskinTool` 一样只在 Editor 目录，不进构建，调位置时可以重跑）、用完就删、完全不加脚本由用户手动拼。不建议直接手写预制件 YAML：Button、TMP 的序列化字段和 fileID 容易写错。
- **命名**：预制件名即类名；要拖引用的对象沿用用户现有字段的写法（`btnXxx`、`txtXxx`，如 GamePanel 的 `btnMission`、`txtHp`），开关、下拉框、滑条用 `tgl`、`dd`、`sld`；装饰物体大写开头。
- **确认框**：设计说明里“新的旅程”“返回标题”“退出游戏”都要确认，但任务只列了四个预制件，建议加一个通用的 `ConfirmPanel`。
- **Unity 占用**：当时 Unity 开着 DemoScene，批处理需要先关掉。

### 2. 素材

- 背景：B4-1 v1 原样复制为 `ArtRes/UI/Background/StartScreen_KeyArt.png`（1672 × 941）。
- 缺的图用 Pillow 画（不是 AI 生成）：左侧渐变压暗 `Background/LeftShade.png`；没有高亮的鼠标 `HUD/Mouse_Plain.png`（把 `Mouse_Left` 的青色左键改成底色）；“画面”“镜头”分页图标 `Icons/System/Sys_Display.png`、`Sys_Camera.png`（白色实心，风格同 `Sys_Sound`）；`Controls/` 下的开关两态、滑条轨道和圆钮、下拉箭头、分页图标外圈。
- `HUD/Key_Frame` 导入时没写九宫格，Shift、Alt、Esc 和鼠标几个宽按键要横向拉伸，补上四边 60（改了它的 `.meta`；改前的 `.meta` 已备份）。
- 导入设置复制同类素材：控件和渐变照 `Frames/Button_Normal`，图标照 `Sys_Sound`，鼠标照 `Mouse_Left`；背景图另设高质量压缩。

### 3. 布局做法

- 坐标按线框脚本的 1920 × 1080 数值摆放。窗口锚在屏幕中心；开始界面左列锚在左侧竖直居中，版本号锚在左下角；背景图用 `AspectRatioFitter` 按原图比例铺满，不拉伸。屏幕比例不是 16:9 时仍然居中，没有实测。
- 开始界面的五个按钮放在 `VerticalLayoutGroup` 里：没有存档时隐藏“继续游戏”，下面的按钮自动上移，不留空位。
- 按钮的九宫格倍数取“原图金边高 ÷ 按钮高”（72 高为 1.0、64 高为 1.125），两端斜角等比缩小，斜边不会折成两段；标题条同理。“应用”“确定”是主操作，常态就用发光底图、文字青色。
- 切图四周有约 6 像素（原图）透明边，金边在里面。图片按倍数换算后向外扩出这圈透明边，让金边正好落在线框坐标上。
- 设置页的开关用两张图叠起来：底图是关闭态，Toggle 的 graphic 是打开态，打开时盖住底图，不需要脚本就能切换外观。分页用 `ToggleGroup`，选中时叠一层发光的 `Slot_Selected`。下拉框用 TMP 默认结构生成再换样式；滑条按圆钮宽度算好填充区的缩进，让填充正好停在圆钮中心。
- 按钮过渡和换皮后的其他面板一致：Sprite Swap，高亮、按下换图，选中态不换图。

### 4. 预览对比中发现并修正的问题

| 问题 | 处理 |
|---|---|
| 遮罩照效果图设不透明度 0.55，背景只压到原图亮度的约 69%，效果图是约 43% | 工程是 Linear 色彩空间，UI 混合在线性空间里算，看起来比 sRGB 下浅。改为 0.84（0.45 的 2.2 次方约 0.17），复测背景亮度和效果图一致 |
| 窗口、按钮的金边比坐标往里缩 4～6 像素 | 按上面的透明边补偿 |
| 窗口角饰只有约 18 像素，效果图约 30 像素 | 任务给的参考倍数 1.5 偏大，按“以效果图角饰为准”改为 1.0（原图角饰约 27 像素） |
| 左侧渐变褪得比效果图晚 | 宽度 1000 改为 900；左侧亮度约为原图的 0.82，和效果图的 0.79～0.82 一致 |
| “普通攻击 · 连按…”的间隔点两边空得太开 | 思源黑体的“·”本身占一个字宽，去掉两边的空格 |
| 按键框带一圈青色发光，效果图是纯金边 | 任务指定用 `Key_Frame`，保留；把图片向外扩出发光宽度，让金边和效果图对齐 |

**未采用**：任务给的窗口倍数参考值 1.5、按钮 1.2，原因见上表和第 3 节。

## 实际采纳与用户调整

用户采纳了第 1 节的全部建议（长期保留工具、命名草案、加做确认框、关闭 Unity）。唯一的调整是设置面板按用户的类名改叫 `SettingPanel`：预制件连同 `.meta` 改名（GUID 不变，根物体名同步改），工具里的名字一起改。改名时预制件上还没有挂脚本。

生成的预制件和物体名（用户接线用）：

| 预制件 | 按钮和要接线的对象 | 其他 |
|---|---|---|
| `BeginPanel` | `LeftColumn/MenuButtons/` 下 `btnContinue`、`btnNewGame`、`btnPractice`、`btnSettings`、`btnQuit`；`txtVersion` | `Background`、`LeftShade`、`LeftColumn/Logo`、`LeftColumn/Divider`；`btnContinue/SelectMark` 是选中标记（静态） |
| `PausePanel` | `Window/` 下 `btnResume`、`btnControls`、`btnSettings`、`btnBackToTitle`、`btnQuit`；`Window/txtHint` | `Mask`、`Window/TitleBanner/txtTitle`、`Window/Divider` |
| `ControlsPanel` | `Window/btnClose` | `Window/KeyList/` 下七行 `RowMove`～`RowPause`，每行 `Keys`（`KeyW` 等）和 `txtDesc`，文字写死 |
| `SettingPanel` | `Window/btnClose`、`btnReset`、`btnApply`；`Window/Tabs/` 下 `tglTabDisplay`、`tglTabCamera`、`tglTabAudio`；`Window/PageDisplay/` 下 `RowWindowMode/tglFullScreen`、`RowResolution/ddResolution`、`RowVSync/tglVSync`；`Window/PageCamera/` 下 `RowSensitivity/sldSensitivity`、`RowInvertY/tglInvertY`；`Window/PageAudio/RowMasterVolume/sldMasterVolume` | `PageCamera`、`PageAudio` 默认隐藏；主音量一行灰显、不可操作 |
| `ConfirmPanel` | `Window/` 下 `txtMessage`、`btnCancel`、`btnConfirm`；`Window/TitleBanner/txtTitle`（“提示”） | `Mask` |

所有面板根节点铺满全屏、带 `CanvasGroup`，没有挂脚本。

## 验证与当前状态

- **静态核验**
  - 工具执行两次（第二次带 `-overwrite` 重新生成修正后的布局），每次 5 个预制件都生成成功，0 个错误。
  - 生成前 `Resources/UI` 的 48 个文件（含 `.meta`）和 `Key_Frame.png.meta` 备份在本地毕设目录的 `工作记录/2026-11-30_菜单界面备份/`。
  - Git 跟踪的文件中，只多了这个工具和本记录等文档；没有改其他脚本。
- **编辑器预览**（批处理，编辑模式，不是 Play Mode）：每个面板渲染一张 1920 × 1080 的图，设置页另渲染镜头、声音两页，除开始界面外垫 B17-1 游戏画面。和效果图拼成对比图（并排、半透明叠加、边缘叠加），沿探测线量金边位置：开始界面最大偏差 3 像素、ESC 菜单 4 像素、操作说明 2 像素、设置 2 像素，都在 10 像素以内；所有文字都放得下。预览、对比图和探测结果放在本地 `素材/界面设计/预制件预览/`。
- **未测（Play Mode）**：按钮悬停和按下换图、开关和分页的切换效果、下拉框展开、隐藏 `btnContinue` 后按钮上移、面板淡入淡出、非 16:9 屏幕、`UIManager` 加载（要等用户挂好面板脚本）。
- **已知限制**：设置页选中分页的文字青色是写死在“画面”上的，切换分页时的文字颜色和页面显示要在面板脚本里做；选中标记 `SelectMark` 是静态的。
- **待办**（提交推送时开 Issue）：
  - 调试控制台也用 Esc 关闭自己，和暂停菜单冲突：控制台开着时 Esc 应该只关控制台（控制台由 Claude Code 维护，按设计说明第 5 节处理）。
  - 用户编写五个面板脚本并接线后，在 Play Mode 里回归上面未测的项目。

工具入口：`Tools/AstralEchoes/Menu UI/Build Panels`、`Render Previews`；命令行用法写在 `MenuPanelSetup.cs` 开头。

## 论文素材与证据入口

- 可以说明的设计取舍：
  - 预制件名与面板类名一致，`UIManager` 按类名从 `Resources/UI` 加载。
  - Linear 色彩空间下半透明遮罩看起来偏浅的原因和换算。
  - 九宫格切图的透明边补偿、按高度换算倍数保持斜边。
  - 条件显示的按钮放进布局组，隐藏后自动补位。
- 素材来源：背景和切图为 AI 生成（Codex），补充的控件、图标、渐变由 Claude Code 用 Pillow 绘制；用到论文或答辩里时，图注要写明来源。
- 文件：`Assets/Editor/MenuPanelSetup.cs`；预制件和图片都是本地资源，见 [ASSET_RESTORE](../../ASSET_RESTORE.md)。

## 补充（12-01）：加载界面、死亡界面与请求文件

协助工具：Claude Code。起因是做 GameFlow（[记录 67](67-gameflow-state-machine.md)）时，用户问"使用现有的素材可以设计一个加载面板吗"，之后又让 Claude Code 生成死亡面板的布局。和本记录一样只搭布局、不挂脚本；两个面板的脚本由用户编写。

- **加载界面 `LoadingPanel`**：全屏背景按原图比例铺满并挡住点击；底部渐变压暗；左下"提示"和一句提示文字（默认写的是已实现的冲刺无敌）；底部一条细线进度条，填充 `Bottom/ProgressBar/imgProgress` 是 Filled 水平类型（和玩家血条一样写 `fillAmount`），两端金色小菱形；右侧百分比 `txtProgress`、"正在加载" `txtLoading` 和转圈图标 `Spinner`。内容锚在屏幕底部，提示锚左、进度文字锚右。
  - 背景用 AI 生图里专门为加载界面做的两张：B4-4 v1 钟室（`Background/Loading_BellChamber`）和 B4-3 v1 旧桥（`Loading_OldBridge`），原样复制。先默认旧桥，用户看过两版预览后选了**钟室**作为默认，旧桥留作备选。
  - Claude Code 用 Pillow 画了两张辅助图：底部渐变 `Background/BottomShade.png`（4 × 256）、进度条柔光 `Controls/Bar_Glow.png`（4 × 32，中间 4 像素实心，上下柔光）。
  - 第一版底部压暗太淡，提示文字压在亮的石板路上看不清；和菜单遮罩同样是 Linear 色彩空间的原因，把渐变的透明度曲线提前、加强（下沿约 96%）后重新渲染。
- **死亡界面 `DeathPanel`**：全屏遮罩（死亡时光标显示，挡住下面 GamePanel 的按钮）；标题"你倒下了"放在一直没用到的提示条 `HUD/Notify_Plate` 上；说明文字"回到出生点重新挑战，或返回标题"；两个按钮 `Content/btnRetry`（主操作，发光底图、青色文字）和 `Content/btnBackToTitle`，内容整体居中。
- **工具改动**：`MenuPanelSetup` 新增上面两个面板；编辑器开着时可以写 `Temp/MenuUI.request` 触发（`build <面板名>` 只生成一个面板、已存在时不覆盖；`preview <面板名> <目录> [底图]` 只渲染一个面板），结果写到 `Logs/MenuUI/result.txt`。这样调整布局时不用关 Unity，也不会碰到其他已挂脚本的面板。
- **验证**：编辑器预览两次加载界面（旧桥、钟室）、一次死亡界面（垫演示场景战斗场地的实际截图），文字都放得下，0 个错误；预览图在本地 `素材/界面设计/预制件预览/`。之后用户给 LoadingPanel 挂上脚本，进度条在游戏里能平滑走满（用户实测，当次聊天）；DeathPanel 还没有脚本（#59）。
- **备份**：把默认背景换成钟室时直接改了预制件里的图片引用，改前的 LoadingPanel 备份在工程的 `Backups/2026-12-01_LoadingPanel/`。
