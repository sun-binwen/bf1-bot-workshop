# 选一套玩法

表中每个 ID 都对应一份可以独立选择的清单。`Fetch.ps1 -Profile ID` 打印依赖，`Build.ps1 -Game $Game -Profile ID` 生成 Frosty 组合。只应用对应 `output`，不要在另一套方案上追加。显示的数值是资源设定，游戏内伤害还会受目标类型、护甲等因素影响。

| 方案 | 适合谁 | 关键差异 |
|---|---|---|
| [vanilla](../../profiles/vanilla/profile.json) | 第一次验证 MSK | 不装 AI 或 Frosty，跳过 Build |
| [ai](../../profiles/ai/profile.json) | 只想玩优化 AI | 只加 v0.5.21 和控制台，跳过 Build |
| [elite](../../profiles/elite/profile.json) | 先试精英兵 | 玩家菜单，无人机 PostSpawn |
| [vickers](../../profiles/vickers/profile.json) | 喜欢定点压制 | 高爆迫击炮换成维克斯机枪 |
| [bl9](../../profiles/bl9/profile.json) | 想架攻城炮 | 高爆槽为维克斯，空爆槽为 BL 9.2 |
| [fk96](../../profiles/fk96/profile.json) | 想架野战炮 | 高爆槽为维克斯，空爆槽为 FK96 |
| [verdun-bl9](../../profiles/verdun-bl9/profile.json) | 缺少 MG 原件时推荐 | 玩家菜单、维克斯与 BL 9.2，另改凡尔登行动末区四个出生位置 |
| [sentry-s1](../../profiles/sentry-s1/profile.json) | 全能哨兵 3.3 | MG14/17、双箱与 BL 9.2 的组合，需要原始枪声包 |
| [sentry-s1-ab](../../profiles/sentry-s1-ab/profile.json) | **主推 AB.5** | 保留维克斯，空爆槽换成齐射。见下方配装 |
| [infiltrator](../../profiles/infiltrator/profile.json) | 喜欢入侵者 | 炮击信号、潜望镜、维克斯组合 |
| [chateau](../../profiles/chateau/profile.json) | 流血宴厅征服 | 双方各 12 个坦克部署点，刷新参数 15 秒，车体血量包 |
| [sinai](../../profiles/sinai/profile.json) | 西奈沙漠征服 | 各 12 个部署点和 15 秒参数，仅该地图的点位，附车体血量包 |
| [conquest-2t](../../profiles/conquest-2t/profile.json) | 多张征服地图 | 13 张图的双坦克、5 秒方案，Mark V 两种变体限制人机使用。旧启动项名称虽含 4T，实际清单为 2T |

坦克方案包含维克斯、FK96 和 10 倍最大车体血量包，涉及四类部署坦克及 Char 2C。换地图不会自动解除同车型的资源覆盖。部署点数量不保证 AI 实际会开出同等数量的坦克。

## AB.5 上手

1. 先用玩家精英兵菜单选哨兵。初次验证可选 MG14/17 压制型、医疗箱和弹药箱，检查身份、补给和弹量。枪械资源为 1200 RPM，弹匣 1000，弹匣数 2，单发热量 0。HUD 与补给上限以实测为准。
2. 重新部署时换空爆迫击炮，检查放置预览、开火、落点。组合源自 V0.4 齐射包。高爆迫击炮则部署维克斯。不能再加载 BL9、FK96 或额外的空爆资源。
3. 副武器可尝试 Frommer Stop 自动版，弹匣 60。第二装备栏可切换弹药箱、信标或两种信号枪。近战栏皇家奇兵棒使用共享弹体，起止伤害写入 350。壕沟奇兵也可能受影响，并不保证对坦克实扣 350。
4. 最后打到凡尔登行动末区，检查防守方的四处修正。部署文件一致仍不保证所有 Bot 寻路正常。切换普通方案可用于区分地图自身问题和 Mod 影响。

## 复现人机装备限制

主推方案沿用上游 v0.5.21 默认参数，仅在 `[rules]` 追加以下禁用项目。这里改变普通 AI 的装备选择，不删除玩家装备。若玩家和人机使用同一资产，资源修改仍可能影响双方。

| 键 | 在上游默认列表末尾追加 |
|---|---|
| `banned_weapons` | `ParabellumLMG,U_SmithWesson` |
| `banned_gadgets` | `U_FlareGun,U_Incendiary,U_Incendiary_Hero,U_GasGrenade,U_FlareGun_Flash` |

默认模板与此处差异可通过 [Rules.ps1](../../scripts/Rules.ps1) 直接生成和回退。已有自定义预设时在控制台手动合并，再按[安装流程第 5 节](../getting-started/README.md#5-加载与开局)核对同步选项后部署。确认 `[elite_kits]` 下 `enabled=0`、`player_enabled=1`。原始账号配置、私人存档、键位、人机昵称与本地日志均未复制。初测建议 16 个 Bot，之后自行调整。
