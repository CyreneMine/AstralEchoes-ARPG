# 75 JsonMgr 迁移与旧数据兼容性

2026-12-17，Unity 6000.4.8f1，基线 6bec3f6。依赖 b2491e5，代码 175ba92。关联 [#20](https://github.com/CyreneMine/AstralEchoes-ARPG/issues/20)。

## 用户观察与目标

Git 忽略了本地 LitJson 源码，JsonMgr 直接引用它，导致只拿到仓库文件的工程缺少编译依赖。用户希望保留现有存档和调用流程，并了解复制到新项目时的依赖要求。

## 用户提出的想法

用户前期选择暂时保留 LitJson。这次先推送战斗改动，在迁移前核对 API 和代码差异，确认是否需要改写文件处理流程。用户在 Package Manager 安装包后，委托 Codex 修改、测试，通过后推送。

## 辅助分析与建议

Codex 核对了调用方，建议通过 UPM 声明依赖，仅替换 JsonMgr 的默认序列化实现。继续手动补回源码无法消除克隆后的额外步骤。单独复制 JsonMgr 到其他项目时，目标项目仍需要安装同一依赖。

## 实际采纳与当前文件

- Packages/manifest.json 和 packages-lock.json 声明并锁定 com.unity.nuget.newtonsoft-json 3.2.2。
- Assets/Scripts/Json/JsonMgr.cs 共替换 8 行。JsonType.NewtonsoftJson 保留旧枚举位置，读写改用 JsonConvert。保留 JsonUtility 分支、目录创建、StreamingAssets 优先级、缺文件返回 new T() 和现有业务调用。未改写存档或对白文件。
- 旧 LitJson 源码与原 meta 已移至工程外备份，其他本地资源仍按[恢复清单](../../ASSET_RESTORE.md)处理。

## 运行验证

Codex 使用 Git 导出的 Assets、Packages、ProjectSettings 加本次代码和依赖，在独立产品名下测试。Unity 在无 LitJson、无额外本地资源的条件下还原包并完成编辑器编译，退出码 0。

- 仅对照阶段在隔离工程 Editor 目录临时加入旧库。玩家、设置、背包、任务各用一份本机旧档副本和一份构造样本，比较旧写新读、新写旧读、新写新读共 24 项。对话目录文件数及 9 个文件的反序列化内容共 10 项，缺文件和字段增减 2 项，合计 36/36。
- 另测异常输入。空文件两库均返回 null，损坏 JSON 两库均抛出各自的解析异常。根值为字面量 null 时旧库抛异常，新库返回 null。未增加坏档修复或覆盖策略。
- 移出旧库后构建 Windows x64 独立测试场景。首进程写入并验证四类存档，第二进程重启读取，两次均读完 9 个对白文件并返回 0。未验收完整游戏场景和其他平台。
