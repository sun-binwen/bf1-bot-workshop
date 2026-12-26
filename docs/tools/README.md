# 管理平台、配置台和修改器

| 工具 | 是否需要 | 使用边界 |
|---|---|---|
| [BF1BOT AI Patch v0.5.21](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/releases/tag/v0.5.21) 自带参数控制台 | 工坊推荐入口 | 解压包内「参数控制台.bat」，管理 AI、部署、备份和启动项。独立启动器沿用已保存方案。 |
| Frosty Mod Manager 1.0.6.3 | 手动加载及排障 | 选择离线副本，按方案创建和应用完整组合。切换组合不要在旧方案末尾追加。 |
| Frosty Editor 1.0.6.3 | 本机构建与编辑 | 用 SDK 读写资源。脚本只在构建副本中安装本地编译的 Bundle Manager。 |
| `BF1 人机配置台V1.8.exe` | 可选，未验证 | 本机文件版本 1.8.0.0，版本信息署名「星辰钟塔的玛利亚」，描述含运行期修改器。该字段不构成签名认证。 |
| `BF1-Offline-Modifier-ProcessOnly.exe` | 可选，未验证 | 本机文件版本 0.1.26.0，未能确认作者、发布页和兼容范围。 |

后两项是独立程序。没有可核实的公开下载页、许可证或必要性证据，仓库不提供二进制、不自动运行。不要将任一相似 GitHub 项目当作原始发布者。请避免多个工具同时写入设置。原作者有明确来源后再补链接。

为防同名混淆，仅记录本次拿到的文件指纹。哈希相同不代表值得信任。

```text
59134CFC679486C6243A9944153603A2126AD1F2697DE0E240E9B6E057D78BA2  BF1 人机配置台V1.8.exe
45977F61208B705CE25E56CB6F6D378517F1498FC5D8FB6A8277F41FBDFB18F3  BF1-Offline-Modifier-ProcessOnly.exe
```

控制台源码可核对 [界面按钮](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/gui/static/index.html) 和 [自定义方案发现逻辑](https://github.com/moom1zzziii-glitch/bf1_bot-Optimize/blob/v0.5.21/gui/engine.py)。列表来源是 `ModData` 下的目录。以点开头的暂存目录不会显示。选择方案后要点「保存启动方案」。装完补丁不等于已加载自定义模组。
