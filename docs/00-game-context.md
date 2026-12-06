# 00-game-context：《刷宝大侠》研运发共享上下文

> 最后校准：2026-12-06　维护规范：`game-product-context`（单一事实源，≤120 行）

## 1. Identity（项目身份）

- **正式名称**：《刷宝大侠》（英文/工程目录：`code_4`，全线唯一标识 `gameKey = mohuo`）
- **当前阶段**：🟢 **品质绿灯已点亮** · 全系统商业化上线达标版（`v1.0.22` 完成全工程系统解耦、原子级跨系统联动与 180 天长线可扩展框架升级，详见 `docs/11-系统解耦与长线可扩展架构规范.md`：① **声明式单一真源注册表**：落地 `FeatureRegistry`（全 10 大系统解锁条件/首开钩子/红点/HUD 短锁标/远程热熔断唯一真源，HUD 硬编码锁标归零）与 `QuestGoalRegistry`（22 种任务进度与一键直达路由单一注册表）；② **零 GC 可插拔属性管线**：将 `StatAggregator` 重构为 10 个独立 `IStatContributor` + `RegisterCustomContributor` 零侵入扩展口 + `EvaluatePowerBreakdown` 实时战力构成消融表；③ **原子级跨系统联动与事件总线**：新增 `CommitMutation(MutationFlags)` 重入提交管道（散落 `RedDots` 重算降 90%、`RecalcStats` 降 71%）与 `SessionEventBus`（`GameApp` 埋点改为实时订阅零漏报）；④ **长线存档与热点大类解耦**：落地 `SaveData v4` + `SaveMigrator` + `JsonUtility` 友好扩展包（自动云端单调合档）+ 模块化 `DailyResetService` + `LiveOps` 远程功能熔断，并将 `GameSession`（2,157→395 行，7 个 partial）与 `BattleHudView`（2,801→436 行，4 个 partial）按域拆分；同步沉淀至 `game-skills` v2.1.62）
- **发布绿灯状态（Release Greenlight）**：🟢 **已绿灯（`docs/release-greenlight.json`，`approvedVersion = 1.0.22`，117/117 EditMode 单测全绿 / 5/5 主数值消融门禁 GREEN / 98 屏 v2.5 双分审美均分 100.0 最低 100.0 0 P0 0 P1 / 11/11 统一底座严审全绿）——后续每次 Feature/数值/美术/音效/Bugfix 迭代默认自动走 `release_wx.mjs` 导出微信 + CDN + 上传体验版 + 自动同步推送 Git 远端工作流**
- **引擎栈**：团结引擎 `2022.3.62t16`（纯 C# `Sim` 仿真层 + `Game` 渲染与 UI 层 + `Platform` 发行/云同步/活服热更层）
- **目标平台**：微信小游戏首发（同步预留抖音小游戏 & TapTap Android 适配）
- **云端基础设施**：
  - 登录主路径：`publish_sdk`（`publish-auth` 无状态云函数，`game_key = mohuo`，已绑定微信 AppID）
  - 云存档与活服后端：`mohuo-api`（CloudBase 云函数，`mohuo_playerData` 云存档 + `/liveops/config` 远程热更与 1 分钟 KillSwitch）
  - 经分与 GM 旁路：`analytics-ingest` + `game-analysis`（`game_key = mohuo`，5 漏斗关键埋点已全补齐）
  - CDN 目录：`https://726f-rosa-env-d7grf78r5dbd37323-1414200063.tcb.qcloud.la/mohuo`
- **合规资质**：微信 AppID `wx4a84339b407db603`（已完成 `publish-auth`、`analytics-ingest`、客户端 `WX.RequirePrivacyAuthorize` 隐私网关与含 48 字《健康游戏忠告》水墨启动封面集成）；广告位已做远程热下发预留（备案过审后免发包生效）；**严格执行无版号全 IAA 红线（零人民币内购）**

## 2. Core Hooks（核心卖点与 3 分钟心流）

- **一句话卖点**：东方水墨重剑侠客永动刷宝，八卦炼魂炉爆神装、实时穿身变宗师。
- **30 秒核心循环**：赤膊少侠扛重剑自动奔跑三连斩 → 斩妖爆光柱神装 → 双页羊皮纸对比秒换装（外观即时蜕变） → 分解余装升八卦炼魂炉抬爆率 → 积满 5 波挑战 20 管血炎魔牛王。
- **差异化钩子**：
  1. **雾山五行水墨国风 + 2-Bone IK 真扛剑**：7 大可视部位实时热换装（含 T1–T5 抹额/斗笠/炎龙盔/剑翼），墨火冷暖撞色刀光；
  2. **去逼氪全 IAA 口碑机制**：永不卡平 A 体力；竞品 30 元月卡特权（2× 倍速/自动挑战/自动分解）拆为累计激励视频永久解锁；
  3. **多流派零成本构筑**：狂刃/墨风/霸体 3 大心法树 + 5 主动技×3 符文 + 装备词缀洗炼 + 2/4/6 套装羁绊 + 双剑灵助战 + 灵脉洞穴 + 仙盟科技。
- **三大情绪标签**：`水墨爽斩` · `实时变帅` · `零氪满配`

## 3. Target Audience & Comps（目标人群与竞品锚点）

- **核心人群**：20–42 岁男性主力，偏好暗黑刷宝/国风武侠/放置修仙的微信/抖音小游戏用户。
- **核心对标**：
  - **《无尽宝藏》（TapTap 935849，8.7 分）**：学其单手竖屏黄金比例、世界树（八卦炼魂炉）爆率曲线、词缀洗炼、流派预设、秘宝/图腾/伙伴多线成长、离线收益与自动减负；避其重度逼氪双卡与后期词缀门槛。
  - **《英雄没有闪》**：学其高吸血心跳血条、20 管血 Boss 压迫感、符文流派切换；避其前期抽技能卡死感。
- **合规红线**：严禁出现现金提现诱导、人民币支付弹窗、未授权第三方 IP 词或蹭《无尽宝藏》《英雄没有闪》《雾山五行》字面侵权词。

## 4. Monetization & North Star（商业化与北极星门槛）

- **商业化模式**：100% IAA 激励视频（预留混变与免广告券口子）。
- **Top 5 激励视频核心点位**：
  1. 宗门聚灵阵离线收益双倍（`offline_double`）
  2. 2× 战斗倍速与智能挂机特权解锁（`auto_privilege`）
  3. 八卦炼魂炉升阶倒计时加速（`forge_speedup`）
  4. 灵脉洞穴每日体力补给（`cavern_stamina`）
  5. 江湖坊市 5 档每日高性价比补给礼 + 坊市刷新（`shop_gift_*` / `shop_refresh`）
- **软测阶段北极星目标 `[假设/行业基准]`**：
  - D1 次留 ≥ `32%`，D7 留存 ≥ `10%`
  - 人均激励视频展示 ≥ `5.5 次/日`，完播率 ≥ `88%`
  - 首日 10 分钟内通关第 1–2 关转化 ≥ `72%`，无卡死断崖

## 5. Active Priorities（当前研运发唯一最高优先级）

- **研发侧**：已完成 `v1.0.22` 全系统解耦与长线可扩展架构升级（详见 `docs/11-系统解耦与长线可扩展架构规范.md` 与 `ArchitectureFrameworkTests` 5 项架构防火墙），并通过 **117/117 EditMode 单测** + **98/98 双分辨率 TDD 审美门禁（100.0/100 · 0 P0 / 0 P1 / 0 P2 / 0 consoleErr）** + **11/11 统一底座严审**，同步自动完成 `v1.0.22` 微信导出、CDN 增量同步与体验版上传。
- **运营侧**：已在 `mohuo-api/liveops/config` 上线首周「双倍魂晶」限时活动与 1 分钟回滚快照；待体验版进量后在 `game-analysis` 跟踪 5 大软测漏斗与 D1/D7 留存。
- **发行侧**：推进 `wx4a84339b407db603` 小游戏前置备案与提审；备案过审拿到正式激励视频 `adunit-*` 后，通过 `mohuo_liveopsConfig` 免发包远程启用广告位并启动买量素材制作。
