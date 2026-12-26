# 第三方组件与分发边界

[MIT 许可证](LICENSE)只覆盖本仓库中作者有权许可的原创部分。其他组件仍适用各自条款。来源、贡献和具体版本见 [CREDITS](CREDITS.md) 与[原包索引](docs/upstream/README.md)。

| 材料 | 分发方式 |
|---|---|
| BF1、地图、音效、EA 组件 | 用户通过正版平台取得。仓库不含游戏文件、账号配置、许可证缓存或抗作弊组件。 |
| MSK v0.3、可选配置台和修改器 | 未核实再分发许可。[MSK 转载请求](https://github.com/sun-binwen/bf1-bot-workshop/issues/1)已单独提交。只记录出处线索、摘要和哈希，运行风险由使用者独立评估。 |
| bf1_bot-Optimize v0.5.21 | 上游标为 MIT，版权归 2026 bf1_bot-Optimize Contributors。脚本从上游发布页取运行包。Release 另附四份未修改的 AI 说明和上游 MIT 许可证，不含运行库。[许可全文](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/LICENSE)。 |
| MG14/17、空爆资源 | 无已核实的自由再分发许可。MG 由玩家提供，空爆输入按需访问原作者公开路径。只在本机生成组合。 |
| Frosty、Bundle Manager、Microsoft 工具 | 由玩家直接从各自上游获取。Bundle Manager 的锁定源码未找到明确许可证，仓库不收录该源码或插件二进制。工坊只提供调用代码、工程与适配指令，在本机从锁定原件读取沿用的文字。自行核对上游条款后使用，勿再发布改编的插件。 |
| 可部署武器参考项目 | [三套参考资料](docs/downloads/README.md#可部署武器原教程)的 GitHub 源码快照按各自 MIT 许可作为独立附件分发，每份保留原始版权声明、LICENSE、README 和 Python 脚本。不含游戏素材。 |

`.local` 下包括下载、原始说明、生成文件和日志，全部排除在发布范围外。即使自己从源码生成，`.fbmod`、`.fbproject`、SDK、缓存与 ModData 也可能含有第三方素材，不能直接按本仓库的许可证发布。只分发经审查的源码与文字。Battlefield、Frostbite、EA 和相关商标属于其权利人。本项目未经官方认可。
