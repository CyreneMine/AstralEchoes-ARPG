# 74 命中数据与格挡、弹反设计

2026-12-15，基于 `bbfcf90`，代码提交 `754fa22`。用户编写玩法代码，Codex 参与方案讨论、静态审查和编译检查。关联 [#65 命中结算接入和回归](https://github.com/CyreneMine/AstralEchoes-ARPG/issues/65)、[#66 格挡和连续弹反](https://github.com/CyreneMine/AstralEchoes-ARPG/issues/66)。

## 用户观察与目标

用户计划扩充防御玩法。考虑到追击动作资源不足，且防反和极限闪避若都奖励同一反击会重叠，先做格挡与弹反，沿用现有闪避。第一步先定义一次命中需要传入和返回的数据。

## 用户提出的想法

- 复用状态模式。进入格挡后的短时间内能弹反，超时后维持普通格挡。用户质疑普通格挡和精准格挡两个开关会允许不符合本项目规则的组合。
- 用户提出限制格挡本身的频率，暂按进入状态开始计算 0.5 秒冷却。一次成功后可以自动连续弹反，成功时刷新窗口，以单次格挡的最大弹反次数限制收益。
- 普通敌人即便有多段攻击，被弹反也要中断。精英和首领继续出招。此处讨论敌人被弹反后的反应，与 #47 中玩家普攻能否被小怪打断分开处理。

## Codex 分析与建议

当前 [EnemyCombat](../../../Assets/Scripts/Object/Enemy/EnemyCombat.cs) 直接向生命组件传攻击力，[PlayerCombat](../../../Assets/Scripts/Object/Player/PlayerCombat.cs) 则通过敌人对象传数值。单一数值无法表达来源或返回防御结果。Codex 建议分开传递命中信息与结算结果，并用水平面点积判断方向。

[CharacterHealth](../../../Assets/Scripts/Object/Common/CharacterHealth.cs) 在扣血后触发 OnHurt，计算伤害为零也会触发。后续需区分扣血、普通硬直和格挡反馈。独立防御组件、成功一次就消耗窗口、按最长时间限制连续弹反均未采纳。初始窗口 0.2 秒、刷新 0.3 秒、含首次共 3 次仅为 Codex 建议的试调参数。

## 实际采纳与用户调整

用户在 Data/Combat 编写两个 class，构造时赋值给只读字段。HitInfo 保存 GameObject 攻击者、原始伤害和来源位置，未加入格挡开关。HitResult 使用 HitOutcome 和 outcome，用户保留 realDamage，明确表示实际扣除的生命值。例如剩余 30 点、结算伤害 80 点时应返回 30。class 与 readonly struct 的取舍、接收入口和结算职责留待用户设计后评审。

## 验证与当前状态

- 用户声明两份数据定义已写完。Codex 核对了字段、构造函数和 Normal、Ignored、Invincible、Blocked、Parried 五种结果。
- 使用 Unity 6000.4.8f1 随附的 Roslyn 和本地编辑器响应文件离线编译 Assembly-CSharp 成功，LitJson 的 JsonWriter.cs 有一条 CS3021 警告。未进入 Play Mode。
- 本次仅新增类型，现有攻击仍传 float。实际扣血量计算、格挡及弹反均未接入。接入后需回归双方扣血、硬直、闪避、死亡复活、血条、控制台和多碰撞体重复结算。

## 论文素材与证据入口

[HitInfo.cs](../../../Assets/Scripts/Data/Combat/HitInfo.cs) 与 [HitResult.cs](../../../Assets/Scripts/Data/Combat/HitResult.cs) 可作为命中数据定义的依据。防御规则目前仅可用于说明设计取舍。

## 补充（2026-12-17）双方命中接入与回归

- 用户希望先接通攻击数据再做格挡，提出用乘法减伤，避免固定减防把正伤害直接减为零，并明确 realDamage 只记实扣生命。
- Codex 建议小型只读数据用 readonly struct，先用固定 K = 30，暂缓按攻击者等级缩放，减少对敌人等级配置的依赖。用户采纳并自行统一受击入口、编写战斗结算，Codex 按要求转换数据结构并适配控制台。
- 代码 91395d8。PlayerCombat 和 EnemyCombat 传入 HitInfo，CharacterObject 转交给生命组件。CharacterHealth 按原始伤害 × 30 / (30 + 防御) 结算，OnHurt 与 HitResult 返回实扣量。PlayerHealth 处理无敌，DevConsole 区分直接扣血与模拟命中。
- Codex 在 Unity 6000.4.8f1 独立副本执行 Play Mode 测试，24 项通过 22 项。过量伤害、无敌、双向单碰撞体命中和敌人血条通过。同一角色两个 Collider 时双向均出现两次命中，见 #67。Windows 开发版另复现控制台复活后仍弹出死亡面板（#24）。#65 保留开放，格挡和弹反未实现（#66）。

## 补充（2026-12-18）格挡与连续弹反

### 需求与分工

用户为本周汇报确认由 Codex 接手本次玩法实现。用户提出用状态管理弹反窗口、从举剑起算冷却、成功后按次数刷新，并指出现成动作 S_Evade。用户问能否通过观察者接收命中，采纳了 Codex 建议的同步多态分发，方便攻击方立即取得结算结果。按用户要求暂缓 #67，DemoScene 主角、两只千人律者和训练木桩各有一个同层有效碰撞体，不外推到多碰撞体角色。

### 当前实现

- Codex 在 InputSystem_Actions 加入 Player/Block（鼠标右键），在 Cyrene.controller 加入 Block，复用原 S_Evade。PlayerMovementState 可进入 PlayerBlockState，格挡中方向键转身、不平移，可用 Shift 转入闪避。进入后按动作时间推进到第 15 帧保持，退出直接混合回移动，不改 FBX 和导入配置。暂停、光标模式及对话限制输入。
- PlayerObject.TakeDamage 先保留死亡和闪避无敌路径。PlayerController 把请求交给当前 PlayerState.ResolveHit，默认返回 null，继续原始扣血结算。PlayerBlockState 只拦截水平方向位于正面 120° 的命中，正面格挡或弹反免伤且不触发普通硬直，来源重合无法定向时正常结算。
- 冷却 0.5 秒，首次精准窗口 0.2 秒，成功后刷新为 0.3 秒，含首次最多 3 次，耗尽或超时转普通格挡。五个参数可在 PlayerController 调整。GuardFeedback 在命中位置附近叠加蓝色或金色火花和结果文字。
- EnemyCombat 对普通敌人取消后续攻击、沿用 EnemyHitState，并局部停顿 0.06 秒。continueAfterParry 用于不中断攻击的敌人。项目暂无独立精英和首领实体验收，未新增追击或反击动作。

### 运行证据与边界

Unity 6000.4.8f1，Codex 在隔离副本从 BeginScene 加载 DemoScene，Windows 开发版虚拟键鼠及受控命中共 26 项通过。覆盖方向 59° / 61°、背击、无伤与无普通硬直、冷却、连续刷新和上限、格挡转向、松开、光标、暂停、闪避、恢复普攻、两种敌人打断策略及反馈。连续命中与不中断开关使用注入用例。

另以真实攻击动画事件复测。早期脚本将敌人移近后重置攻击计时，出现额外受击，日志显示受击时右键未按。取消计时重置，先举剑再将敌人放到正面 1.25 米处，沿用正常攻击间隔。最终 4 轮各 3 项通过，第一击普通格挡，第二击精准弹反进入 EnemyHitState，玩家生命保持 100。带画面的一轮由离屏相机采集。日志有场景加载时 NavMeshAgent 创建警告，测试中的敌人已实际完成出招。演示版另行构建，未打入测试入口。未做全剧情或人工手感验收。

### 补充：弹反后普通敌人错误脱战

用户实测发现敌人被精准格挡后只播放硬直，随后返回巡逻点。此前自动化对练在第二击确认硬直和生命值后即结束，遗漏了硬直退出与下一击。Codex 查到 EnemyCombat 将弹反当作 Hurt(0f)，EnemyHitState 对非木桩的默认出口是 ReturnState。

Codex 在 EnemyAI 中增加 OnParried 和独立的硬直状态实例。两个实例复用 EnemyHitState，弹反结束后切回原 ChaseState，由它决定能否攻击、是否继续追击或需要脱战。没有重新调用 StartChase，以免覆盖原追击起点。普通受伤仍返回，木桩仍保持被动，未改出招冷却。

隔离 Windows 对照测试只切换弹反调用。旧调用在硬直后进入 EnemyReturnState，缺少第三击。修复后 12 项通过，保持正面右键时第一击格挡、第二击重新举剑弹反、第三击再次格挡，后两次出招间隔约 2 秒。另测普通受伤、超出攻击范围、超出追击范围、玩家死亡和木桩分支。测试使用虚拟输入和受控站位，手感仍需人工确认。

重新构建后，Unity 生成的 Windows 测试版两轮恢复回归均为 12/12，原有防御回归 26/26。独立演示版 98 个项目脚本与工作区逐个比对一致，未打入测试入口。

### 补充：普通挨刀后也应继续战斗

用户继续试玩后指出，普通敌人挨一次普攻就返回巡逻点，无法持续对战。核对基线 45442b8，EnemyHitState 原本对所有非木桩直接切换 ReturnState。上次 Codex 只修复弹反路径，错误地把普通挨刀后返回当作通过条件，现已修正。

Codex 删除重复的硬直实例和恢复开关。EnemyAI.Hurt 与 OnParried 共用一个 EnemyHitState。敌人首次在巡逻、等待时挨打，以当前位置开始计追击距离，战斗中连击不会重置起点。硬直结束且玩家存活就恢复追击，由 EnemyChaseState 复用原距离和冷却判断。保留木桩、死亡和超出追击范围的分支。

在 Windows 隔离副本模拟左键触发真实普攻动画，确认普通敌人生命从 10 降到约 5.16。还原旧分支时敌人进入返回状态，等待 4 秒仍未反击。修复后敌人原地恢复攻击，约 1.5 秒后反击命中，玩家生命从 100 降至约 54.55。该时间是本次受控站位的实测结果，受攻击冷却和动作判定帧影响。

本轮 Unity Windows 独立测试版中，包含普攻与弹反的整段对战回归两轮均为 19/19，防御回归 26/26。重新打包的演示版与工作区的 98 个项目脚本已比对，未包含测试脚本。

### 补充：格挡文字和火花仅供本周演示

用户确认本周保留格挡、精准弹反和连续次数的文字与火花，后续由作者本人重写正式表现。Codex 本次实现的临时版本位于 Assets/Scripts/Object/Player/GuardFeedback.cs，由 PlayerBlockState.ResolveHit 在防御成功时调用。判定逻辑、弹反次数和敌人中断仍由各自的战斗脚本管理。现有截图与自动化结果仅覆盖当前演示版，正式反馈完成后需重新验证。
