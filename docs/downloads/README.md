# 资源下载和文件核对

**[工坊 v1.0.0 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/bf1-bot-workshop-v1.0.0.zip) · [首版附件与 SHA256SUMS.txt](https://github.com/sun-binwen/bf1-bot-workshop/releases/tag/v1.0.0) · [完整安装步骤](../getting-started/README.md)**

先确认游戏构建为 3779779，并且能使用 MSK v0.3。只有原版 Steam 或 EA app 的玩家请先做[版本检查](../getting-started/README.md#1-准备独立游戏副本)。缺少兼容的游戏或 MSK 时，下载其他包也无法开局。

## 按玩法取包

**想先读教程**可下载 [AI v0.5.21 离线文档 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/BF1BOT-AI-v0.5.21-guides.zip)，内含作者的新手指南、安装回退、控制台和实验功能说明。其 SHA-256 为 `2D1610D92EB6CD282EBE5005B56557620CF81DF152041123195A7CBABDD44FE4`。首版 `SHA256SUMS.txt` 对应工坊 ZIP 和三份武器教程 ZIP。用 `Get-FileHash -Algorithm SHA256 -LiteralPath '文件的完整路径'` 对照。

| 想玩什么 | 需要准备什么 |
|---|---|
| 离线人机 | 独立游戏副本与 MSK v0.3。文件名和摘要见下表。已装好且能进图的玩家不用重新获取 MSK。 |
| AI 和管理平台 | 在原版基础上下载 [v0.5.21 Windows x64 ZIP](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/download/v0.5.21/BF1BOT-AI-Patch-v0.5.21-win-x64.zip)，内有「参数控制台.bat」。[发布页与校验文件](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/tag/v0.5.21) |
| 单独架设维克斯 | 在 AI 基础上使用 `vickers`。运行下方脚本即可从自己游戏生成。无需 MG14/17，也无需运行参考教程的 Python 脚本。 |
| 全能哨兵 AB.5 | 在 AI 基础上再手动下载 [MG14/17 改枪声版](https://mc1530.lanzouv.com/i1mbj4jdj01c)。选择 `sentry-s1-ab`，其余七项按清单下载或复用。 |
| 研究其他版本 | [全部组合与冲突](../gameplay/README.md) · [选配的独立配置台、修改器](../tools/README.md) · [制作自己的 Mod](../modding/README.md) |

## 手里的压缩包对不对

| 文件 | 字节数 | 怎么辨认 |
|---|---:|---|
| `BF1BOT_3779779_Pre-Alpha_v0.3.zip` | 832,150,543 | Misaka_Mikoto_01 的原包，常见于 `bf1_retail_3779779_bot` 或 `bf1_retail_bot\旧版本`。见[发布视频简介的网盘入口](https://www.bilibili.com/video/BV1GQ1yzLEXg/)。[转载申请](https://github.com/sun-binwen/bf1-bot-workshop/issues/1)尚待确认，下载后请[核对原说明和风险](../upstream/README.md#msk-v03)。不要用 5161504 v0.4 替代。 |
| `未改射速的撕布机MG1417.zip` | 86,877 | [御坂1530号的原视频](https://www.bilibili.com/video/BV1SnCozTEUH/)简介给出两版，选改枪声版。名字中有「未改射速」，内部数据为 1200 RPM、250 发。普通版、M1917 包均不匹配。导入后缓存名为 `MG1417.zip`。 |
| `战地1MOD加载工具.zip` | 83,316,582 | 已核对的同名原件与 [Frosty Mod Manager 1.0.6.3](https://github.com/CadeEvs/FrostyToolsuite/releases/download/v1.0.6.3/FrostyModManager.zip) 哈希一致。也可以直接让脚本下载。 |

在工坊根目录打开 PowerShell。把路径换成实际下载目录，只传入存在的目录。下面只检查已知文件名，不递归扫描，不启动网盘客户端，不会自动复制或运行任何文件。

```powershell
$found = .\scripts\Find-Inputs.ps1 -Directory 'D:\BaiduNetdiskDownload', "$HOME\Downloads"
$found | Format-Table -AutoSize
```

`verified` 表示完整 SHA-256 与[锁定清单](../../manifests/files.json)一致。`mismatch` 先停下核实来源。无输出说明指定路径下没找到已知文件名。手动改过文件名时可直接让 `Import.ps1` 校验整包。遇到广告、下载器或其他格式就取消。哈希只能证明文件一致。

```powershell
# 只导入本次选中的原件。已有 MSK 环境可以跳过第一行。
.\scripts\Import.ps1 -Path 'D:\BaiduNetdiskDownload\bf1_retail_3779779_bot\BF1BOT_3779779_Pre-Alpha_v0.3.zip'
.\scripts\Import.ps1 -Path "$HOME\Downloads\未改射速的撕布机MG1417.zip"
```

## 工具和其他依赖

`.\scripts\Fetch.ps1 -Profile sentry-s1-ab` 先列计划，加 `-Download` 才下载。每项先核对哈希再放入缓存。遇到网络问题可用下面的原始链接手动取回，再执行 `Import.ps1`。下载结果不要自行重新压缩。

| 内容 | 上游文件 |
|---|---|
| AI 补丁、控制台和精英导出器 | [v0.5.21 ZIP](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/download/v0.5.21/BF1BOT-AI-Patch-v0.5.21-win-x64.zip) |
| Frosty 1.0.6.3 | [Editor](https://github.com/CadeEvs/FrostyToolsuite/releases/download/v1.0.6.3/FrostyEditor.zip) · [Mod Manager](https://github.com/CadeEvs/FrostyToolsuite/releases/download/v1.0.6.3/FrostyModManager.zip) |
| Bundle Manager | [锁定的源码 ZIP](https://codeload.github.com/FrostyForge/Swbf2BundleManager/zip/7ac7814af40e24bafe80c501bcf057610725c451) |
| 编译依赖 | [Roslyn 4.12.0](https://api.nuget.org/v3-flatcontainer/microsoft.net.compilers.toolset/4.12.0/microsoft.net.compilers.toolset.4.12.0.nupkg) · [.NET 4.8 引用程序集](https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net48/1.0.3/microsoft.netframework.referenceassemblies.net48.1.0.3.nupkg) |
| 空爆齐射，仅 AB.5 需要 | [作者的 40 发输入文件](https://raw.githubusercontent.com/maniac1um/BF1-MODS/4ddeaac74648eb2f745b78ac290a52b6abcb38f4/Airbust%20Motar/V0.4/Mod/BF1-Airburst-Salvo-40.fbmod) |

## 可部署武器原教程

以下三个独立 ZIP 是 luochenggongcn 维护的 MIT 项目原始快照，各含 `README.md`、`LICENSE` 和一个 `apply_*.py` 脚本。适合学习制作原理。工坊的自动构建走 C#，无需导入这三个 ZIP，也不要把它们当成可直接加载的 `.fbmod`。

| 教程附件 | 出处 |
|---|---|
| [维克斯重机枪 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/BF1-Deployable-MG-86c8ca45.zip) | [源码 86c8ca45](https://github.com/luochenggongcn/BF1-Deployable-MG/tree/86c8ca45b3225f3902186dea91abca8ac56c8c56) · [B 站演示](https://www.bilibili.com/video/BV1UkCczyEjv/) |
| [BL 9.2 攻城炮 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/BF1-Deployable-BL9-711f9d90.zip) | [源码 711f9d90](https://github.com/luochenggongcn/BF1-Deployable-BL9/tree/711f9d90a2073be2e388ee4cad42e9396b9da74b) |
| [FK96 野战炮 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/BF1-Deployable-FK96-ec0a9c1d.zip) | [源码 ec0a9c1d](https://github.com/luochenggongcn/BF1-Deployable-FK96/tree/ec0a9c1d8660d930dbce6b29b0db8fab1da6b22c) |

已有可用的 MSK 和 AI 环境，只想玩维克斯时可按以下顺序执行。首次准备工具才需要 `-Extract`。先用 [Windows 指南](../getting-started/README.md)核对环境。

```powershell
$Game = 'D:\Games\BF1-Offline'
.\scripts\Doctor.ps1 -Game $Game -Profile ai -RequireReady
.\scripts\Fetch.ps1 -Profile vickers -Download
.\scripts\Prepare.ps1 -Extract
.\scripts\Prepare.ps1 -ExportElite -Game $Game
.\scripts\Build.ps1 -Game $Game -Profile vickers
```

在 Frosty 新建 `BF1Workshop-vickers`，只按顺序加载本次 `output` 中的 `BF1-Player-Elite-Menu.fbmod` 和 `BF1-Deployable-Vickers.fbmod`。按[手动加载步骤](../getting-started/README.md#5-加载与开局)应用并选择方案。进入离线对局，给支援兵带上高爆迫击炮，在平地上尝试部署维克斯，再按互动键操作。
