# Windows 安装与回退

按顺序过关。能在 MSK 原版进图并出生后再装 AI，能在 AI 版进图后再加 Frosty。已有环境从已通过的关卡继续。每次变更先退出游戏和相关工具，全程保留原有可玩方案。

## 终端准备

1. 用 Git 克隆或完整解压本仓库到短、本地、可写、没有目录链接的路径。建议使用 NTFS。避免网盘同步和系统保护目录。包内带中文文件名，解压后应能看到 `README.md` 和 `scripts`。
2. 在仓库根目录打开 64 位 Windows PowerShell 5.1 或 PowerShell 7。以下示例均在这个窗口运行。若系统默认禁止执行本地脚本，先阅读源码、确认来自可信来源，再用 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned` 打开仅对本次进程生效的终端。下载文件仍可能受来源标记限制，可使用 Git 从核实的仓库克隆。不要绕过组织策略或关闭保护。
3. 脚本默认只在仓库 `.local` 存放依赖、日志和生成物。`Doctor` 和不加开关的 `Fetch` 只读。`Rules -Apply`、`Rules -Restore` 和 `Deploy-AB5 -Apply` 会改离线副本。原作者安装器、控制台和 Frosty 各有自己的写入行为。

## 已经有旧版 AB.5

无需先下载依赖或重建。把 `$Game` 换成实际离线副本，检查历史目录：

```powershell
$Game = 'D:\Games\BF1-Offline'
.\scripts\Doctor.ps1 -Game $Game -Profile sentry-s1-ab -Pack BF1Bot-Verdun-S1-AB -RequireReady -Json
```

如果 `runtimeFilesMatch` 为 `true`，从原有 v0.5.21「参数控制台 → 部署与备份 → 启动选项」选择 `BF1Bot-Verdun-S1-AB`，保存后启动。无需再选 `vanilla`。新生成的工坊目录名为 `BF1Workshop-AB5`，两个方案分开。未传 `-Pack` 时优先检查工坊方案，仅在该目录不存在时尝试旧版。以返回的 `pack` 为准。`inputs` 中的 `manual`、`download`、`export` 说明重建所需的材料，运行既有方案不依赖下载缓存。这里检查基础文件、链接可读性和方案清单。要核对 92 份实际载荷，先按第 4 节构建，再运行 `.\scripts\Deploy-AB5.ps1 -Game $Game -Build $Build -VerifyOnly -ExistingLegacy`。

## 1. 准备独立游戏副本

- **全新 Windows**。在 [Steam](https://store.steampowered.com/app/1238840/Battlefield_1/) 或 [EA app](https://www.ea.com/ea-app) 使用自己的正版游戏，先通过官方平台正常启动一次，确认有相应地图内容再退出。当前平台提供的版本可能已经不匹配。不要仅为了这个旧版方案就假定新购版本一定兼容。
- **已装游戏**。通过平台的「浏览本地文件」找到含 `bf1.exe`、`Data`、`Patch` 的目录。先检查版本。匹配时在平台库之外准备一份独立完整副本，预留一份完整游戏和构建缓存的空间。不要使用硬链接与在线安装共享可写文件。已有离线副本可以直接指定。
- **精英兵与 Mod 开发**。确认已装 [.NET Framework 4.8 或更高的 4.x 运行时](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48) 和 [Microsoft Visual C++ v14 x64 运行库](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist)。无需另外安装 Python、Visual Studio、现代 .NET SDK 或完整寒霜引擎。基础 AI 路线不使用 Frosty。

```powershell
.\scripts\Doctor.ps1
$Game = 'D:\Games\BF1-Offline'  # 换成独立副本的实际路径
.\scripts\Doctor.ps1 -Game $Game -Profile vanilla
```

无参数只列常见 Steam / EA 位置，不扫描整个硬盘。纯游戏此时缺 MSK 相关文件很正常。**若 `bf1.exe`、`Data/layout.toc` 或 `Patch/layout.toc` 不匹配，停止旧版流程。** 可能是不同平台构建或已更新，不能由此推断文件有害。可查看[上游当前兼容性](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize)，本工坊未验证新版移植。不要下载来路不明的旧版游戏或替换授权程序。

## 2. 核对材料和下载

先按[下载清单](../downloads/README.md)核对手头材料。`Find-Inputs.ps1` 可以只读查找下载目录里的已知文件。已安装原版且验证通过可以跳过导入 MSK ZIP。导入只复制匹配的文件到缓存，不执行、不覆盖。若已有来源明确的其他依赖，亦可通过 `Import.ps1` 单独导入。

```powershell
.\scripts\Import.ps1 -Path 'D:\Downloads\BF1BOT_3779779_Pre-Alpha_v0.3.zip'
.\scripts\Import.ps1 -Path 'D:\Downloads\未改射速的撕布机MG1417.zip'
$Profile = 'sentry-s1-ab'
.\scripts\Fetch.ps1 -Profile $Profile
.\scripts\Fetch.ps1 -Profile $Profile -Download
.\scripts\Prepare.ps1 -Extract
```

`MANUAL` 是需手动取得的原件，`GENERATE` 是稍后用 `-ExportElite` 生成的菜单，`SAVED` 是刚验证的下载，`OK` 是复用已验证文件。`-Extract` 只解压工具，重复执行会拒绝覆盖。若只玩基础 AI，用 `-Profile ai` 下载，手动完整解压 `.local\downloads\BF1BOT-AI-Patch-v0.5.21-win-x64.zip` 到单独空目录，跳过 `-Extract` 和第 4、5 步。

## 3. 验证原版和 AI

1. **MSK 原版**。参阅[原包说明导读](../upstream/README.md#msk-v03)。仅持有压缩包并不代表可以安全运行。旧版涉及账号和系统设置，Agent 在此处停止自动操作。仅在本人已有可信且可运行的独立环境时继续。进入离线地图，选出生点并部署，在聊天输入 `!setbot 16`，确认可见人机。退出游戏。此时 `Doctor.ps1 -Profile vanilla -Game $Game` 应显示 `runtimeFilesMatch=True`。已经装好 AI 则直接核对下一阶段。
2. **AI 与管理平台**。进入 `.local\tools\BF1BOT-AI-Patch-v0.5.21-win-x64\BF1BOT-AI-Patch-v0.5.21-win-x64`。核实 `VERSION` 为 `0.5.21`。按上游「新手请先看.txt」运行「一键安装.bat」，核对选中的是独立副本。自动检测到平台目录时不要继续写入。能操作本机的 Agent 可在用户同意安装并通过原版实测后，在该包目录使用上游 `.\scripts\install.ps1 -GameDir $Game -NonInteractive` 指定副本，核对退出码。两种方式只选一种。
3. **验证**。从工坊根目录运行 `.\scripts\Doctor.ps1 -Game $Game -Profile ai -RequireReady`。在补丁目录运行「参数控制台.bat」，查看「部署与备份 → 游戏目录」，先用原游戏资源启动。再次进图、部署、确认 Bot，再退出。已经安装 AI 的环境用 `ai` 检查，原版 DLL 在安装后改名为 `bf1bot.dll`，不能用 `vanilla` 判定。
4. **可选复现人机禁用列表**。退出控制台，运行 `.\scripts\Rules.ps1 -Game $Game` 预览。加 `-Apply` 只会改与上游默认哈希完全一致的 `bf1bot_tweaks.ini`，保留备份。自定义过的设置请按[差异表](../gameplay/README.md)手动合并。重新打开控制台，从游戏目录读取设置，防止旧预设覆盖。

## 4. 构建 AB.5

在工坊根目录运行。`-ExportElite` 调用已校验压缩包内的上游精英兵导出器，仅读取游戏资源，在独立临时目录生成菜单。`Build` 不写游戏目录。第一次建索引可能要数分钟，Frosty 可能显示进度窗口。看到 `Ready` 后记录本次打印的 `Build directory`，不要混用旧批次。

```powershell
.\scripts\Prepare.ps1 -ExportElite -Game $Game
.\scripts\Build.ps1 -Game $Game -Profile sentry-s1-ab
$Build = 'D:\Games\bf1-bot-workshop\.local\build-替换成实际编号'
.\scripts\Deploy-AB5.ps1 -Game $Game -Build $Build
```

最后一条只预检。`$Build` 是包含 `editor` 与 `output` 的父目录。AB.5 输出顺序固定为菜单、MG、维克斯、凡尔登，共四包。若缺少 MG 原件，可将 `Fetch` 与 `Build` 的方案同时改为 `verdun-bl9` 或 [`vickers`](../downloads/README.md#可部署武器原教程)，跳过 MG 导入，按下一节手动加载。不要把替代路线标成 AB.5。

## 5. 加载与开局

**AB.5 自动路线**。确认目标是独立副本且 `ModData\BF1Workshop-AB5` 不存在。关闭游戏和 Frosty。本人同意创建新方案后执行：

```powershell
.\scripts\Deploy-AB5.ps1 -Game $Game -Build $Build -Apply
.\scripts\Doctor.ps1 -Game $Game -RequireReady
```

自动路线使用 Editor 附带的 Frosty 执行器，生成完成后在启动前中止。可能弹出创建链接的系统权限提示，只由本人核对。未在新机器上验证这个交互步骤。失败不要盲目重复覆盖。已部署时用 `-VerifyOnly` 替代 `-Apply` 核对 92 份有效载荷。早期方案名 `BF1Bot-Verdun-S1-AB` 另加 `-ExistingLegacy`，仅供只读检查。

**手动路线或其他玩法**。打开 `.local\tools\FrostyModManager\FrostyModManager\FrostyModManager.exe`，选择独立副本的 `bf1.exe`。新建空方案，AB.5 取名 `BF1Workshop-AB5`，其余用 `BF1Workshop-方案ID`。导入 `output`，按[所选方案](../gameplay/README.md)对应的 `profiles/方案ID/profile.json` 的 `mods` 顺序应用，勿加载额外包。只在离线环境生成 ModData，若界面尝试启动官方平台就停止，不进入联机。用 `Doctor.ps1 -Game $Game -Profile 方案ID -Pack 方案名` 核对顺序。需要手动生成的环境以[上游实验指南](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/docs/实验功能说明.md)为准。

**进入离线对局**。请由本人操作 AI 包「参数控制台.bat」。Agent 无需查看任何账号界面或原模组配置。

1. 在「部署与备份 → 游戏目录」核实为独立副本，点「扫描目录」和「从游戏读取配置」。在「启动选项」选择刚建好的自定义方案并点「保存启动方案」。不要选 PostSpawn 人机方案。到「对局设置 → 实验功能 → 玩家精英兵、人机名额与资源设置」，确认「玩家部署菜单（实验）」已开，「人机精英兵」已关。已有设置正确时，直接跳到第 3 步，无需重新部署。
2. 确需改动时，只调整玩家精英兵与人机精英兵开关。不要套用场景、改服规、初始人数或对局模式。它们可能自动勾选同步或单独写入 MapList.txt。点「一键部署」前再检查「部署与备份 → 部署选项」，取消「同步更新 config.txt」和不需要的「同步复制已编译的 dinput8.dll」。若界面仍将写入原模组配置或地图列表，先停止。参阅[原作者 GUI 指南](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/docs/GUI使用说明.md)。
3. 确认启动方案仍正确，点击「启动游戏」。以后可用同包「启动离线游戏.bat」。进入凡尔登行动并部署，聊天输入 `!setbot 16`，按[验收表](../../tests/README.md)逐项核对。不要把「按原方式启动本次游戏」用作自定义方案入口。

## 6. 回退

先退出，控制台切回先前可用方案或原游戏资源并保存。如果需要重新部署，按第 5 节核对同步选项。`Rules.ps1 -Game $Game -Restore` 只还原完全匹配的工坊规则，已有个性化修改时停止。AI 层使用同版本「一键卸载还原.bat」退回 MSK。不要手动混换 DLL。MSK 层使用保留的干净副本，注册表变更需按本人原有备份单独核对。不要递归清理 ModData 中指向基础游戏的链接。
