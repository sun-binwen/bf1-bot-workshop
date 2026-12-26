# BF1 Bot Workshop · 战地 1 人机模组工坊

<a href="https://github.com/codex"><img src="https://avatars.githubusercontent.com/u/267193182?s=64&amp;v=4" alt="" width="24" height="24" align="absmiddle"> <strong>Built with OpenAI Codex</strong></a>

**[下载工坊 v1.0.0 ZIP](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/bf1-bot-workshop-v1.0.0.zip) · [资源与原教程附件](https://github.com/sun-binwen/bf1-bot-workshop/releases/tag/v1.0.0) · [下载清单](docs/downloads/README.md) · [Windows 安装步骤](docs/getting-started/README.md)**

在《战地 1》的离线人机对局里玩全能哨兵、架设维克斯机枪、打凡尔登行动，或者自己做一套新玩法。这里提供 **11 套 Frosty 组合、原版和 AI 两条基础路线、C# 生成器与 Windows PowerShell 脚本**。

**首选玩法是 [全能哨兵 AB.5](profiles/sentry-s1-ab/profile.json)。** 选择哨兵后，主武器槽可在 MG14/17 压制型、空爆迫击炮等装备间切换。高爆迫击炮槽用于架设维克斯。想用 BL 9.2 攻城炮，请选 [S1 3.3](profiles/sentry-s1/profile.json)。[查看全部玩法和冲突说明](docs/gameplay/README.md)

> [!IMPORTANT]
> **先核对版本和材料，再下载大文件。** 本项目复现 Windows x64 上的 BF1 3779779（资源 head 1386013）+ Misaka_Mikoto_01 的 MSK Pre-Alpha v0.3 + [AI 补丁 v0.5.21](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/tag/v0.5.21)。新版游戏或 MSK 5161504 不能直接套用。游戏、MSK 原件和第三方 Mod 均不随仓库分发。
>
> **开局前先确认 MSK v0.3。** 需要已有能进图的同版离线环境，或由原作者、获授权的渠道取得 `BF1BOT_3779779_Pre-Alpha_v0.3.zip`。[原发布视频](https://www.bilibili.com/video/BV1GQ1yzLEXg/)简介有百度网盘入口，找 `bf1_retail_3779779_bot` 内的同名原件，下载后先核对哈希。[原版核对方法](docs/upstream/README.md#msk-v03) · [转载许可申请进度](https://github.com/sun-binwen/bf1-bot-workshop/issues/1)
>
> **维克斯和 MG14/17 是两种武器。** 维克斯由[本地生成器](mods/common/ExportVickers.cs)制作，单玩 `vickers` 无需另找机枪包。两套哨兵另需 [MG14/17 改枪声版 ZIP 下载页](https://mc1530.lanzouv.com/i1mbj4jdj01c)，文件名为 `未改射速的撕布机MG1417.zip`。没有它也可以玩 `verdun-bl9`。

> [!WARNING]
> MSK v0.3 的原说明要求把 EA 凭据写入第三方明文配置，并涉及注册表和联网授权。原 DLL 在维护者机器上曾被 Defender 隔离，尚未证实误报。**不建议把 EA 密码交给第三方程序。** 只使用自己拥有的游戏副本。遇到此类提示或安全告警先停下，参阅 [EA 账号安全](https://help.ea.com/en/articles/security-and-rules/secure-your-ea-account/)。不要关闭防护、添加排除项或把账号文件发给 Agent。仅用于离线单人环境，和官方联机安装分开。

**验证进度**　已从干净构建目录重建 AB.5，并在旧方案中核对 92/92 份载荷。独立 Agent 验收有条件通过。新机器首次部署和游戏内体验仍待实测，见[详细记录](tests/README.md)。

## 让你的 Agent 帮忙

下载或克隆仓库到短路径，如 `D:\Games\bf1-bot-workshop`。把以下内容交给**能操作本地 Windows 文件和终端**的 Agent。纯聊天助手只能指导操作。

> 请从 https://github.com/sun-binwen/bf1-bot-workshop 获取项目，已有本地副本就直接使用。先读 README.md、AGENTS.md 和 docs/downloads/README.md，按 sentry-s1-ab 帮我配置 Windows 离线人机。先运行只读检查，核对游戏版本和我指定的下载目录。保留联机安装。用仓库脚本校验来源、构建、核对加载顺序并指导我进图测试。缺少 MSK 时告诉我具体要找哪个包。不要查看账号、密码或令牌，不要绕过安全提示。区分文件验证和游戏实测，报告通过项与阻塞项。

## 自己安装

第一次拿到工坊，即使已装 MSK 或 AI，只要打算新建方案，就先按[第 2 节](docs/getting-started/README.md#2-核对材料和下载)补齐工具和缓存。仅检查已有 AB.5 时可跳过下载。

| 你现在有什么 | 从这里开始 |
|---|---|
| 已经有旧版 AB.5 | [直接检查已有方案](docs/getting-started/README.md#已经有旧版-ab5) |
| 新 Windows，还没装游戏 | [安装平台和依赖，确认版本](docs/getting-started/README.md#1-准备独立游戏副本) |
| 已装 Steam 或 EA app 版 | [检查版本与离线副本](docs/getting-started/README.md#1-准备独立游戏副本) |
| 已经能玩 MSK v0.3 | [安装 AI 补丁并验证](docs/getting-started/README.md#3-验证原版和-ai) |
| 已有 v0.5.21 和原始 MG 包 | [构建、加载和验收 AB.5](docs/getting-started/README.md#4-构建-ab5) |
| 想自己改装备或地图 | [从源码制作第一份 Mod](docs/modding/README.md) |

在仓库根目录打开 64 位 PowerShell，下面两条命令只检查和列计划。Windows 限制脚本执行时先看[终端说明](docs/getting-started/README.md#终端准备)。

```powershell
.\scripts\Doctor.ps1
.\scripts\Fetch.ps1 -Profile sentry-s1-ab
```

依赖校验通过、原版能出生、AI 能进图后，再开始构建。**只加载 `output` 里的对应文件**，别把原始精英菜单、单独的迫击炮包和合并版一起加载。

手里已有网盘下载文件时，运行 `.\scripts\Find-Inputs.ps1 -Directory 'D:\BaiduNetdiskDownload'`，把目录换成自己的。它只按已知名称校验，不会打开网盘客户端。按[下载清单](docs/downloads/README.md)导入后，运行 `.\scripts\Guides.ps1`，可在 `.local\guides` 阅读原作者的三份说明。也可单独下载 [AI 原作者的四份中文教程](https://github.com/sun-binwen/bf1-bot-workshop/releases/download/v1.0.0/BF1BOT-AI-v0.5.21-guides.zip)，不需要安装工具。

## 项目导航

- [完整安装、启动和回退](docs/getting-started/README.md) · [原作者教程索引](docs/upstream/README.md) · [配置台与修改器](docs/tools/README.md)
- [玩法与配装](docs/gameplay/README.md) · [常见问题](docs/troubleshooting/README.md) · [验证记录和实机验收表](tests/README.md)
- [Agent 操作规约](AGENTS.md) · [依赖锁定清单](manifests/files.json) · [版本记录](CHANGELOG.md)

## 致谢与授权

感谢 **Misaka_Mikoto_01** 提供原版离线人机基础，[moom1zzziii-glitch](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/tree/v0.5.21) 提供 AI 补丁与控制台，[御坂1530号 / Misaka_1530](https://www.bilibili.com/video/BV1SnCozTEUH/) 制作 MG 包，[maniac1um](https://github.com/maniac1um/BF1-MODS) 提供空爆方案，[luochenggongcn](https://github.com/luochenggongcn/BF1-Deployable-MG) 分享可部署机枪方法，以及 [Frosty 工具团队](https://github.com/CadeEvs/FrostyToolsuite) 和 [Bundle Manager 社区](https://github.com/FrostyForge/Swbf2BundleManager)。

详见 [逐项引用和贡献](CREDITS.md) 与 [第三方权利说明](THIRD_PARTY_NOTICES.md)。非 EA、DICE 官方项目。仓库授权仅涉及有权许可的原创部分。
