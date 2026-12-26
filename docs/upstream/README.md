# 原作者教程与材料核对

[下载清单](../downloads/README.md)提供附件、原始下载页和本地查找步骤。本页是按实际锁定版本编写的导读。不要把上游默认分支的「最新版」直接套到旧版上。下载地址及完整 SHA-256 在 [files.json](../../manifests/files.json)，安装后指纹在 [runtime.json](../../manifests/runtime.json)。哈希用于核实文件是否一致，不能证明来源或安全性。

## MSK v0.3

原版离线模组作者 **Misaka_Mikoto_01**。原始材料 `BF1BOT_3779779_Pre-Alpha_v0.3.zip` 根目录的 `_说明.txt`，标题为「战地1离线人机 3779779 PRE-ALPHA v0.3」。原包内作者自列的 Discord 名为 `Misaka_Mikoto_01`。可核实的外部交叉引用是 [AI 补丁 v0.5.21 的致谢](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/README.md)。该仓库不提供闭源 MSK。可从 [bili_19547018715 的《战地 1 离线人机测试版发布》](https://www.bilibili.com/video/BV1GQ1yzLEXg/) 简介找到 `bf1_retail_3779779_bot`，该名称与已核对的本地下载目录一致。该视频对应 3779779 系列，具体版本以文件名及完整哈希为准。目录内容可能变动，不能仅凭视频标题判断版本。不要用散装 DLL 拼包。

**本地提取原文**。导入原版 ZIP 并下载 AI 包后，在工坊根目录运行 `.\scripts\Guides.ps1`，会在 `.local\guides` 生成 `MSK-v0.3.txt`、`AI-quickstart.txt` 和 `AI-install-rollback.txt`。也可用 `-OriginalZip` 传入原始 ZIP 路径，不必复制原版二进制。只提取这三份教程，不读取游戏账号配置。

**原文位置**。拿到 ZIP 后先用 `Import.ps1` 校验整包。可在 Windows 资源管理器中打开 ZIP，仅查看 `_说明.txt`，中文文件名乱码时用支持 GBK 文件名的解压工具。不要向 Agent 展示已配置的游戏目录、`config.txt`、缓存、数据库或整份日志。

| 原说明位置 | 内容和限制 |
|---|---|
| 开头更新日志 | 记录救人、步兵逻辑、重生和路径更新，载具寻路仍有限制。 |
| 使用方法 1–4 | 面向指定游戏构建的离线副本。第 2 步涉及在 `config.txt` 写入 EA 账号密码，随后还有注册表变更和离线启动程序。该流程含敏感操作，仓库不替用户执行，也不收集凭据。不要把这些步骤当作官方登录流程。 |
| 使用方法 5 | 进入地图并部署后在聊天框输入 `!setbot 16`。作者给出的数量上限为 255，首次验证从小规模开始。 |
| 注意事项 | 离线对局启动时仍可能联网获取授权。未保证全程断网，原版 v0.3 不支持好友联机。个别地图会卡住或绕路。 |

如已装原版，先核对文件再验证能否进图。账号步骤无法在可信环境下完成时，记录为阻塞。旧版 DLL 曾发生 Defender 隔离，安全性未确认。可由原作者向 [Microsoft 提交样本复核](https://www.microsoft.com/en-us/wdsi/filesubmission)。本项目不提供授权绕过、替换游戏程序或防护例外。

**容易混淆的包**。本地另核对过 `BF1BOT_5161504_Alpha_v0.4.zip` 的 `_说明.txt`。作者说明其账号要求已不同，对应 5161504。它不是本版基础依赖。不要将两代文件互相覆盖。

## AI 补丁与控制台

作者 [moom1zzziii-glitch](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize)。打开 [v0.5.21 发布页](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/tag/v0.5.21)，选择 `BF1BOT-AI-Patch-v0.5.21-win-x64.zip`，可对照同页 `SHA256SUMS.txt`。GitHub 自动生成的 Source code 压缩包不包含完整可运行发行环境。

[下载四份中文原文 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/BF1BOT-AI-v0.5.21-guides.zip)。附件保留[上游源码快照](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/tree/51cd366d36f840e44729dacdb5e068efc3f041a1)的目录结构与许可证。`release` 目录内的两份说明也已和 Windows 发行包逐字节核对。

| 原作者文档 | 什么时候看 |
|---|---|
| [新手请先看](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/release/新手请先看.txt) | 第一次安装、添加人机、最小验证 |
| [安装与回退说明](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/release/安装与回退说明.txt) | 备份、恢复、版本冲突 |
| [GUI 使用说明](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/docs/GUI使用说明.md) | 参数修改、部署和启动 |
| [实验功能说明](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/docs/实验功能说明.md) | 玩家精英菜单、人机精英资源、凡尔登 |

使用 `Prepare.ps1 -Extract` 后，前两份原文也在解压的 AI 包根目录。阅读本地原文无需联网。`Prepare.ps1 -ExportElite` 调用[上游精英导出工具](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/tools/elite_deploy/prepare/Program.cs)，生成两份资源，只把玩家菜单作为本项目的构建输入。

## 两个第三方 Mod

- **MG14/17**。寻找 `未改射速的撕布机MG1417.zip`，整包 SHA-256 为 `83F26960E8CBF5ED8DEB26A449C008BEB509657C92EEEEAA7A14CF75F3C6C21B`。内部资源标题 `MG1414yazhiJiaqiang`，作者字段 `Misaka_1530`。实际原包参数为 1200 RPM、250 发，不能只看下载名。已对照[御坂1530号的原发布视频](https://www.bilibili.com/video/BV1SnCozTEUH/)和[蓝奏云改枪声版页面](https://mc1530.lanzouv.com/i1mbj4jdj01c)的文件名，下载后用 `Import.ps1` 核对实际内容。不接受另一份「1200射速250发无后座」ZIP。工坊只将两处弹匣容量改成 1000，保留原始声音相关资源。
- **空爆齐射**。取自 [maniac1um 的 Airbust Motar V0.4](https://github.com/maniac1um/BF1-MODS/tree/4ddeaac74648eb2f745b78ac290a52b6abcb38f4/Airbust%20Motar/V0.4)，参见该目录的 README 与 AGENT.md。脚本下载 `Mod/BF1-Airburst-Salvo-40.fbmod`，本地命名 `Salvo40.fbmod`。AB.5 在本机合并，不要额外加载 V0.4 或同名 V0.5。

## Frosty 和编译工具

从 [Frosty 1.0.6.3 正式版](https://github.com/CadeEvs/FrostyToolsuite/releases/tag/v1.0.6.3) 获取 `FrostyEditor.zip`、`FrostyModManager.zip`，避开 beta。`BundleManager.zip` 为 [锁定提交](https://github.com/FrostyForge/Swbf2BundleManager/tree/7ac7814af40e24bafe80c501bcf057610725c451) 的源码，脚本应用本项目 BF1 适配后编译。另用 [Roslyn 4.12.0](https://www.nuget.org/packages/Microsoft.Net.Compilers.Toolset/4.12.0) 和 [net48 引用程序集 1.0.3](https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies.net48/1.0.3)。两个 NuGet 包是 ZIP 格式，脚本以短文件名缓存。

七个公开依赖合计约 224 MiB。大文件分段下载中断可重跑同一命令，完整哈希通过后才进入缓存。下载失败可在浏览器访问 [清单](../../manifests/files.json) 中对应的原始 HTTPS 链接，再执行 `.\scripts\Import.ps1 -Path '已下载文件的完整路径'`。导入按内容哈希识别，不依赖下载文件名。不得将私人分享令牌、临时签名链接或本机缓存提交到仓库。
