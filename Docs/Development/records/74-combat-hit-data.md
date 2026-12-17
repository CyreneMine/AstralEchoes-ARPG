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
