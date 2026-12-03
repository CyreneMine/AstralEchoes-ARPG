# 72. Windows 演示构建、DemoScene / PracticeScene 真人试玩与 B 站演示视频发布

- 日期：2026-12-03（实机打包与录屏完成于 2026-12-02 晚）
- 关联：`README.md`、`Docs/Development/STATUS.md`、`CHANGELOG.md`、`Docs/Media/demo_v0.1_cover.jpg`；关闭 #48，关联 #50

## 1. 用户观察与目标

- 12-02 完成 GameFlow 死亡复活、NPC 交互重构、暂停子面板与设置存档等收尾代码后，需要重新打包 Windows 可运行版本，在换模后的 `DemoScene` 和 `PracticeScene` 上完成全路线真人试玩并录屏（验证 #48）。
- 同时需要将实机录屏剪辑整理为面向 Unity 客户端求职与仓库展示的架构演示视频，上传 B 站并同步更新仓库首页与文档。

## 2. 用户提出的想法与执行

- 用户在 12-02 勾选 `Development Build`（保留 F1 调试控制台以演示尚未接战斗节点触发的三选一临时 Buff）完成 Windows 构建（输出于本地忽略目录 `Desk/`），并真人跑通完整演示路线与录屏：
  - 开始界面（悬停光标、设置调灵敏度、新档清空确认）→ 异步加载界面与转圈 → 局内暂停调灵敏度 → 训练角冲刺接跑与三段连段打木桩 → NPC Trigger 交互接两阶段任务 → 北侧通道 → 战斗场地击败两只千人律者（含冲刺无敌躲招、受击硬直、死亡 2 秒弹窗与敌人脱战、黑屏出生点复活、击杀升至 LV2）→ 回广场交付发奖 → 三选一 Buff 选「星息」血量按比例 110→165 → 暂停操作说明与返回标题读档验证背包详情 → 独立练习场 `PracticeScene` 巡览 → 重启验证灵敏度持久保存与新档清空。
- 用户于 12-02 晚截取了 9 张项目 ScriptableObject 与组件 Inspector 截图，要求制作带自然中文 AI 旁白、突出 SO 数据驱动与三层共用状态机架构的求职演示版，采用“昔涟涟光”视觉体系，去除调试控制台相关亮点宣称，并明确当前为持续开发中的 ARPG Demo（后续补充技能与极限闪避）。
- 用户于 12-03 将成片上传至 B 站（`BV1ABkrz2EGa`），并要求同步更新仓库顶部 About/Homepage/Topics、`README.md`、状态与变更文档，推送并关闭 #48。

## 3. 辅助分析与建议（Antigravity）

- 审看 12-02 原录屏确认 11-27～12-02 全部实装功能与 #48 验收项均已覆盖，剪除头尾桌面画面后保留干净实机素材；同时指出录屏中发现的两处轻微 UI 过渡现象（进场景瞬间 `InteractPanel` 预热淡出 0.2s、确认返回标题时确认框淡出与加载页淡入 0.2s 重影），用户确认暂不处理。
- 协助编写自动化脚本完成求职演示版精剪、AI 中文旁白与同步硬字幕、Remotion 60fps 动态昔涟片头/片尾（足额帧数渲染无定格）、9 张 SO 配置插页与 `BuffDatabase` 画中画合成，并制作 3 张 B 站候选封面。
- 巡检公开仓库 `CyreneMine/AstralEchoes-ARPG` 后建议同步仓库 About（简介、B 站 Homepage 链接、技术 Topics）与 `README.md` / `STATUS.md` 中的过时表述，并在文档中将本次 `Development Build` 与正式无控制台 Release 构建（#50）严格区分。

## 4. 实际采纳与当前文件依据

- 仓库元数据已通过 `gh repo edit` 更新为专业简介、B 站演示主页链接与 7 个技术 Topics。
- 仓库新增纯矢量封面图 `Docs/Media/demo_v0.1_cover.jpg`（无第三方模型素材），`README.md`「演示」与「功能状态」「开发环境」已同步 B 站视频入口与 12-02 构建试玩证据。
- `Docs/Development/STATUS.md`、`CHANGELOG.md` 与 `Docs/Development/README.md` 已同步更新。

## 5. 验证与当前状态

- **运行证据（2026-12-02 Windows Development Build v0.1，用户真人试玩与完整实机录屏，公开视频 `BV1ABkrz2EGa`）**：
  - `DemoScene` 换模、换围墙与平铺地面后全路线可走通，碰撞、相机视角、千人律者巡逻/追击/攻击/脱战与死亡复活、两阶段任务接取交付、升级与背包详情、暂停设置读档均正常运行；`PracticeScene` 可经标题加载正常进入并绕行中心刷怪装置。**关闭 #48**。
- **未验证边界**：本次构建勾选了 `Development Build`，因此不作为 #50（正式发布版自动关闭调试控制台）的验证证据，#50 保持开启。
