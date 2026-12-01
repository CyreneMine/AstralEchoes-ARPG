# 受击硬直、闪避无敌与动作打断（玩家和怪物）

日期：2026-11-29。工程版本：基于 `de1ce9e`，提交为 `2e94dcb`（闪避无敌与玩家受击，用户编写）、`beaf80d`（怪物受击与死亡动作，用户编写）、`db5bb90`（两套 Animator、硬直时长配置与 GMScene，用户设置）。

协助工具：Claude Code。

相关 Issue：#46（本次，上一项见[记录 60](60-dash-to-run-without-moveweight.md)）、#47（小怪不打断玩家攻击，本次新开）、#45（玩家状态机，见[记录 59](59-player-fsm-state-pattern.md)）。

分工：
- 用户编写和设置，Claude Code 只解释和审查：全部玩法代码、两套 Animator、受击和死亡动作、硬直时长、场景里的木桩。
- Claude Code：讲解、审查各版、指出未保存的资源、开 #47、写本记录和同步文档。

## 用户观察与目标

- 闪避无敌想做成"类似极限闪避的判定，后续还可以添加派生极限闪避后的招式"，派生部分有时间再做（当次聊天）。
- 受击后"可以按闪避冲刺但不能单独按移动键移动"。
- 后续细化：小怪无法打断玩家的攻击动作，精英怪及以上可以（开 #47）。

## 用户提出的想法

按讨论顺序：

1. 无敌："拿一个bool记录 进入闪避状态就是变成true 退出就变成false 然后再takeDamage的时候判断这个bool"。
2. 自己做怪物受击，顺带加了死亡动作；新增 `isWooden`，让第二只千人律者只挨打、不移动不追击。
3. 受击动作比硬直时间长："直接让它播完就行 无所谓的"。
4. 玩家受击中允许用冲刺脱身（与 #46 原设计不同）。
5. 小怪与精英的打断区分，留到细化阶段（#47）。

## 辅助分析与建议（Claude Code）

### 1. 闪避无敌

- 用标记做无敌帧是常见做法；放在 `PlayerHealth`（#46 定过），闪避 Enter 开、Exit 关，离开状态一定复位。以后有多个无敌来源时改成计数。
- **做极限闪避不能只靠 `TakeDamage` 被挡下来判断成功**：按代码推算，怪物 1.4 米内出招、命中半径 1.6，往外冲只要比命中帧早约 0.05 秒按下就已经出了范围，`TakeDamage` 根本不会被调用。建议以后记下冲刺起点和时间，在怪物命中帧检查起点是否在攻击范围内，成立时发事件给派生招式。
- 实测无敌的办法：Play Mode 里临时把 `dashSpeed` 改 0、`dashDuration` 改 1，站着挨打。

### 2. 怪物受击审查

- 受击状态要停下导航，并在 Exit 里恢复 `isStopped`；不恢复时，返回状态走不到目标点，怪物会一直站住。
- 被打断的出招要清掉 `isAttacking`（`EnemyAttackState.Exit`），`OnAttackCheck` 开头检查它，否则过渡期间旧攻击的命中事件照样造成伤害。
- `TakeDamage` 先 `Dead()` 再发 `OnHurt`，打死时会从死亡切到受击又切回死亡；建议 `EnemyAI.Hurt` 开头判断死亡。
- 指出硬直结束回返回状态、返回途中挨打也进硬直，和 #46 原设计（回追击并保留脱战起点、返回途中只扣血）不一致。用户没有改，实测后认为没问题。

### 3. 玩家受击审查

- 打死时 `OnHurt` 在 `Dead()` 之后发出，受击入口要判断 `isDead`；`StateMachine` 切到同一状态会重新进入，硬直中不重复进入要在订阅方判断。
- 受击会打断攻击，清理要写在**被打断的状态**（`PlayerAttackState.Exit`）里。用户第一次写在受击状态的 Exit，那样要到硬直结束才清，过渡期间旧攻击仍能打中。
- **更正**：Claude Code 原来建议 Any State → Hit 不勾 Can Transition To Self。硬直比受击动作短时，动画还在 Hit 里再次挨打，触发器会留着、回到 Blend Tree 后又播一次；代码里已经挡住硬直中重复进入，所以应当勾上。用户改为勾上。

### 4. 顺带发现

千人律者的 `atkRange` 实际是 1.6（`e97fdee` 起），[记录 58](58-enemy-attack-state-and-ranges.md) 和 STATUS 写成 1.4 是 Claude Code 的记录错误，已在记录 58 追加补充、改正 STATUS。

## 实际采纳与用户调整

**玩家**（`2e94dcb`）
- `PlayerHealth.isInvincible`（公开字段；Claude Code 建议改成不序列化的属性，未改）；无敌时 `TakeDamage` 直接返回，不发 `OnHurt`。`PlayerDodgingState` 在 Enter 开、Exit 关，范围是整段冲刺 0.2 秒。
- `CharacterHealth` 新增 `OnHurt`（最终伤害），在 `Dead()` 之后、`OnHealthChange` 之前发出，伤害为 0 也发。
- `PlayerController` 订阅 `OnHurt`：已经死亡或正在硬直（`isHiting`）时忽略，否则进入 `PlayerHitState`；硬直时长 `stiffTime` 1 秒。
- `PlayerHitState`：Enter 清零速度、触发 `Hit`；按冲刺切到闪避；时间到切回移动；Exit 复位 `isHiting`。不读移动和攻击输入。
- `PlayerAttackState.Exit`：`Attacking` 设回 false、`ResetTrigger("Atk")`；`PlayerCombat.OnAttackCheck` 开头检查 `Attacking`。

**怪物**（`beaf80d`）
- `EnemyAI.Hurt` 订阅 `OnHurt`，已经死亡时忽略；保存 `currentDamage`，以后按伤害选受击动作用。
- `EnemyHitState`：停下导航、速度清零、触发 `hit`；`EnemyAIConfig.stiffTime` 0.8 秒后，木桩回巡逻、其他怪物回返回状态；Exit 恢复导航。
- `EnemyAttackState.Exit` 调用 `OnAttackEnd` 清出招标记；`EnemyCombat.OnAttackCheck` 开头检查。
- `EnemyDeadState` 设置 `dead`；`EnemyAI.isWooden` 为真时巡逻状态不侦测、不移动。

**Animator 与场景**（`db5bb90`）
- 玩家：新增 Hit（`S_Hit_L`），Any State → Hit 过渡 0.05 秒、勾 Can Transition To Self，播到约 83% 回 Blend Tree。
- 敌人：新增 Hit（`Zombie_HitReact_Head`）和 Death（`Zombie_Idle_Death`）；Any State → Hit 过渡 0.25 秒、勾 Can Transition To Self，Any State → Death 不勾。
- GMScene：第二只千人律者启用 `EnemyAI`、勾 `isWooden`、清空巡逻点。

**与 #46 原设计不同的地方**
- 硬直中可以冲刺脱身（原：硬直中不能移动、攻击、闪避）。
- 怪物硬直后回返回状态（原：回追击并保留脱战起点）；返回途中挨打也会硬直（原：只扣血、继续返回）。

## 验证与当前状态

- **用户实测**（当次聊天报告，无截图和日志）：怪物受击和死亡动作"也没问题了"；最后在审查列出的检查项（出刀瞬间被打时那一刀不打中、受击中方向键走不动但能冲刺、打断怪的出招后那一下打不到、冲刺时不掉血、控制台杀死和复活正常）之后报告"实测全部都没问题"。
- **静态核验**：Claude Code 逐版审查，编译通过。
- **未测**：硬直中再次挨打（场上只有一只会打人的怪，难触发）；控制台自动检查本次没有重跑（控制台的"造成伤害"现在会让玩家进入受击状态）。
- **还没做（留在 #46）**：移动取消窗口（攻击后摇用方向键取消）、S_Quickshift_F → S_Attack1、首领霸体。极限闪避和派生招式另排。

## 论文素材与证据入口

- 可以说明的设计取舍：受击由生命组件发事件、订阅方决定是否硬直；玩家和怪物用不同的重复受击规则；打断动作时代码状态与动画事件的清理；无敌帧与"靠位移躲开"的区别对极限闪避判定的影响。
- 代码：`Assets/Scripts/Object/Common/CharacterHealth.cs`、`Object/Player/`、`Object/Enemy/`；动画状态机：`Assets/Resources/Animator/Cyrene.controller`、`Animator/Enemy/EnemyAnimator.controller`。
- 受击和死亡动作是本地素材，不入库，见 [ASSET_RESTORE](../../ASSET_RESTORE.md)。

## 补充（2026-11-29 晚，12-01 提交时补记）：自动检查重跑、首次构建与发布版关闭控制台

- **自动检查**：用户在本记录的改动之后重跑了控制台自动检查，148/148 通过（当次聊天报告）。上文"控制台自动检查未重跑"一条由此补上。
- **首次 Windows 构建**：用户完成构建并试玩，报告"没发现什么问题"（当次聊天）。Claude Code 查编辑器日志，有 `Build completed with a result of 'Succeeded'`（20:46:48 开始，约 2 分钟）。构建输出在工程内的 `Desk/`，约 191 MB。构建时 Unity 自动改写了 URP 渲染管线资源、URP 全局设置和 `ProjectSettings`（着色器变体预筛选等），单独提交（`4650c6b`）。
- **Claude Code 的建议与修改**：
  - 构建出来的游戏里有调试控制台的按钮，按 F1 也能打开。常见做法是调试工具只在编辑器和 Development Build 里启用。控制台由 Claude Code 维护，在 `DevConsole.Awake` 开头判断 `Debug.isDebugBuild`，为假时关掉控制台自己的物体（`b5dcaff`）。编辑器里用法不变；想在构建版里调试，勾上 Development Build 打包即可。
  - `Desk/` 不在 `.gitignore` 里，加上 `/[Dd]esk/`，避免误传构建文件（`3d5a7c2`）。
- **未验证**：改完之后没有重新构建，"发布版里不出现控制台"还要下次构建时确认（本次推送时开 Issue）。
- **12-01 补查 `DefaultVolumeProfile.asset`（暂不提交）**：这次构建还改了默认 Volume：组件列表里去掉了 `OutlineVolumeComponent`、`OasisFogVolumeComponent`，并给现有组件补了新参数（`worldOffset`、`filter`）。Claude Code 查明：这两个组件的脚本在工程和 `Library/PackageCache` 里都不存在，从 10-15 建库起就是丢失脚本的空条目，从来没有生效过（不是 Nilo 着色器的东西，角色描边来自材质自带的描边 Pass）；文件修改时间 11-29 20:46 和构建开始时间一致，是 URP 的构建预处理 `URPPreprocessBuild.EnsureVolumeProfile` 调用 `VolumeProfileUtils.TryEnsureAllOverridesForDefaultProfile` 删掉空组件、补齐参数造成的，对画面没有影响。被删的两个数据块还留在文件里，没有引用。建议和 `4650c6b` 一样作为构建写入的设置提交；不提交的话，每次构建都会重做一遍并在日志里提示。用户决定先不提交（12-01）。
