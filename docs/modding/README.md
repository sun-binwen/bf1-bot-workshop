# 自己做第一份 Mod

先做一个只影响离线副本的小实验。把 Frommer Stop 自动版的弹匣从 16 发改为 24 发，保留原版射速与弹道。生成器同时处理武器开火数据与解锁信息，再从导出的文件回读两处容量。这个例子不需要安装 Bundle Manager，也不需要 MG 包或账号配置。

## 从示例开始

1. 先按[准备流程](../getting-started/README.md)确认游戏资源构建和 Windows 运行库。`Fetch.ps1 -Profile vickers -Download` 会准备包含示例所需文件的一组依赖。只做示例时也可按 [files.json](../../manifests/files.json) 下载并导入 `FrostyEditor.zip`、`Roslyn.zip` 和 `Net48.zip` 三项。
2. 在仓库根目录运行 `.\scripts\Example.ps1 -Game $Game`。查看新建的 `.local\example-编号\export.log`，应出现 `Verified both magazine fields: 24`。产物为同目录的 `example.fbmod`，不会自动安装。
3. 在 [FirstMod.cs](../../examples/FirstMod.cs) 中找到 `const int Capacity = 24;`，改为 30 后重新构建。旧输出仍在，两个版本分别加载，不要同时应用。脚本限定 1–60 发，遇到非预期原始值会停止。
4. 新建独立的 Frosty 测试方案，仅载入本例。使用能选到自动版的原版配装验证弹匣、换弹、补给和复活。普通 Frommer Stop 是另一件武器。不要与已改同一武器的 AB.5 同时加载。退回时选回旧方案。

## 源码地图

| 入口 | 重点 |
|---|---|
| [Verdun.cs](../../mods/common/Verdun.cs) | 按原始 X/Z 找四个出生点，更新坐标，导出后再次逐点核对。 |
| [ExportVickers.cs](../../mods/common/ExportVickers.cs) | 修改高爆迫击炮部署引用，把载具依赖加入公共资源包。 |
| [ExportDeployables.cs](../../mods/common/ExportDeployables.cs)、[ExportFk96.cs](../../mods/common/ExportFk96.cs) | 同一次导出中合并机枪与第二种火炮，防止后一个 Mod 覆盖前一个的共享登记表。 |
| [Sentry.cs](../../mods/sentry-s1/Sentry.cs) | 3.3 的装备选择、身份判断、信号弹和 BL 9.2。 |
| [SentryAB.cs](../../mods/sentry-s1-ab/SentryAB.cs) | `Plan` 定义槽位，`Identity` 检查兵种，`Phase2` 负责齐射与自动版，`Club350` 处理近战弹体，`CheckS1` 与 `VerifyAppliedPayloads` 验证结果。 |
| [Magazine.cs](../../mods/common/Magazine.cs) | 仅适用固定来源的 MG 包，先锁定哈希再更新两处值，最后验证整个结果。不能把二进制偏移套到其他包。 |
| [Infiltrator.cs](../../mods/infiltrator/Infiltrator.cs) | 合并玩家精英菜单与入侵者装备。 |
| [Chateau.cs](../../mods/vehicles/Chateau.cs)、[Sinai.cs](../../mods/vehicles/Sinai.cs)、[Conquest.cs](../../mods/vehicles/Conquest.cs) | 地图部署点、阵营层、刷新、载具血量与变体。 |

## 一次构建做了什么

[Toolchain.ps1](../../scripts/Toolchain.ps1) 解压经校验的 Editor、Roslyn 和引用程序集。需要公共资源补全时，在锁定的 [Bundle Manager 源码](https://github.com/FrostyForge/Swbf2BundleManager/tree/7ac7814af40e24bafe80c501bcf057610725c451) 上按原文件行号从后往前应用 [差异](../../mods/common/bundle-edits.json)。`start` 为从零开始的行号，`remove` 为替换的行数。`prefix` 和 `suffix` 指本地原文首尾保留的字符数，其间插入 `insert`。主要适配包括 BF1 配置档、按需读取、限定目标 bundle、重复父级和缺失资源处理。不要在其他提交上套用。

使用 .NET Framework 自带的 MSBuild 编译插件，放进本次 `editor\Plugins`。每次调用独立导出进程，旧的资源改动不带入下一个进程。`editor` 是临时工作区，`output` 才是组合结果。`Inventory.cs` 对每个非嵌入资源的类型、名称、添加到的 bundle 和内容摘要做排序校验，保留不同包之间的加载顺序。它不能验证实际游戏平衡。

## 给 Agent 的改版任务范例

> 保留现有 AB.5。另建一个离线实验方案，先列出它会碰到的共享资产、哪些兵种和地图会受影响。只改一个参数。检查原始值、引用与所属 bundle，导出后回读。给出与原方案的资源差异、独立启动项和回退路径，不要改旧版的预期哈希。

正式增加玩法时，为 `profiles/新ID/profile.json` 写明输入和有序输出，并在 [Build.ps1](../../scripts/Build.ps1) 增加独立分支。直接复制 profile 不会自动产生新行为。先在隔离目录验证，确认变更范围后再把新基准加入 [inventory.txt](../../manifests/inventory.txt)，补充测试和致谢。不要用刷新旧基准来消除失败。当前一键生成 ModData 仅支持正式 AB.5。实验版请手动应用到不同名称的方案。
