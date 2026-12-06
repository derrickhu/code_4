# 《墨火问剑》（`code_4`）品类顶级工业化管线与 Sprint 1 实证报告

> **日期**：2026-12-05  
> **对标标杆**：《无尽宝藏》《英雄没有闪》《寻道大千》《菇勇者传说》  
> **沉淀 Skill**：`$DEV_SKILL_ROOT/skills/00-foundation/01-orchestration/genre-benchmark-pipeline`（v1.0.0，`maturity: validated`，已通过 `skillctl.py doctor` 0 错 0 警 + 160/160 路由回归并自动双端挂载）

---

## 一、Sprint 1 水下地基交付清单（均已实测验真）

在全面铺开高成本美术/动画前，本轮严格按五阶段管线的「**先补水下 60% 留存地基 → 再铺视觉与深度**」策略，完成三大核心里程碑：

### 1. 商业采样音效库（19 轨）与分级多巴胺音频引擎
- **资产清单**：`tools/audio_pipeline/sfx_manifest.json` 驱动 `game-sfx-gen`（ElevenLabs）生成 19 轨 Mono MP3 存入 `Assets/Resources/Sfx/`（总计 ~172 KB），覆盖：
  - UI/反馈：`click`、`equip`、`salvage`、`upgrade`、`soul_summon`
  - 战斗/技能：`slash`、`slash_heavy`、`hit`、`crit`、`whirlwind`、`cleave`、`sword_rain`、`boss_slam`
  - 3 阶掉落与仪式：`loot`、`loot_epic`、`loot_legendary`、`levelup`、`unlock`、`victory`
- **机器响度质检**：全量过 `ffmpeg volumedetect` 门禁。初版 `click.mp3` 被自动拦截（Peak `-11.7 dB` 过轻），重制后实测 **`-1.6 dB` / 0.22s**；19/19 轨峰值全部落在 **`-0.0 ~ -3.2 dB`** 商业响度区间。
- **动态音频机制（`ProceduralSfx.cs` + `ArtImporter.cs` v14）**：
  - `PlayCombo("soul_summon")`：连续点击魂晶召唤时音高阶梯递增，制造抽宝连击多巴胺；
  - `PlayLootByRarity(Rarity)`：普通/史诗/传说神话三阶差异掉落音，高稀有掉落与 `unlock` / `victory` / `levelup` 自动触发 `DuckBgm` 压低背景乐凸显高光；
  - `SetBossIntensity(bool)`：进 Boss 战动态提压或切轨；
  - `ArtImporter` v14 新增 `OnPreprocessAudio()`：BGM 走 `Stereo + CompressedInMemory + Vorbis q=0.38`，清脆 UI/掉落音保留 `Mono + DecompressOnLoad + 44100 Hz`，战斗打击走 `22050 Hz`。

### 2. 前 15 分钟 FTUE 渐进解锁与非阻塞软引导
- **10 项功能阶梯解封**（`ProgressionModels.cs` / `MetaConfig.cs` / `GameSession.cs` / `MetaSystems.cs`）：
  - 新增 `FeatureId.Guild`、`FeatureId.Arena`，修复原主线 **Quest 7 / Quest 8 解锁倒置隐患**（现 Quest 7 击败第 1 关炎魔牛王即解锁武学阁与境界，先于 Quest 8 强化槽位要求，消除潜在软锁）；
  - 未解锁入口统一挂锁徽章（`3关`/`4关`/`1关`/`2关`/`强化`/`任务3`/`树2级`）并**强制屏蔽未解锁红点**，彻底消除新手 0 秒首屏的按钮轰炸与红点噪音；
  - 向下兼容老存档：`SyncStageMilestoneUnlocks` 自动按已有通关进度补齐解锁态。
- **非阻塞引导 + 解锁仪式（`BattleHudView.cs`）**：
  - `FtueGuideOverlay`（`CanvasGroup.blocksRaycasts = false`）：呼吸金色光环 + 弹跳 `▼` 箭头 + 鎏金提示气泡，Quest 0–7 动态指向当前最高优行动点；
  - `FeatureUnlockBanner`：功能解锁瞬间于战场天空居中弹出 `✦ 解锁新功能 · {名称} ✦` 庆祝横幅，不中断战斗与操作。

### 3. 确定性 15 分钟 FTUE + 14 天三画像经济仿真门禁（`ProgressionSimTests.cs`）
直接驱动真实 `GameSession` + `BattleSim` 执行确定性仿真测试，**直接拦截并修复了 1 个隐蔽玩法真 Bug 与 4 处长线数值通膨**：

| 暴露问题 | 根因定位 | 修复方案 |
|---|---|---|
| **真 Bug：重复无限刷第 1 关 Boss** | `BattleSim.BossReady` 未排除 `BattlePhase.StageClear`，2 秒胜利庆祝窗内点击 Boss 按钮会打断推进并反复重刷第 1 关 | `BattleSim.cs` 补齐 `&& Phase != BattlePhase.StageClear` |
| **英雄等级 D14 炸到 `HLv.790`** | `HeroExpNeed` 原为线性 `80 + 55*(lv-1)`，长线经验完全失控 | 升级为二次曲线 `80 + 65*(lv-1) + 9*(lv-1)^2` |
| **粉尘货币囤积通胀** | `SalvageItem` 分解按 `+ item.Level * 3` 线性暴涨 | 收敛为 `+ Math.Min(45, item.Level / 2)`，同步校准离线产出与强化阶梯 |
| **首日直达满境界 `R23` 提前毕业** | 境界门槛与关卡/Boss 指数倍率过平 | `StageBossScale = 1.62^(s-1)`、`Realms ReqPower = 1600 * 1.48^(i-1)`、`StatMultiplier = 1.11^i` |
| **早期魂晶溢出过快** | 初始 30 颗 + 每 3 怪掉 1 颗导致前 5 分钟节奏过载 | 调整为初始 15 颗、早期主线 8 颗、每 5 怪掉 1 颗 |

#### 调参前后确定性仿真对比 `[确定性仿真]`

> 注：以下均为 EditMode NUnit 驱动真实核心代码跑出的确定性仿真输出（`[确定性仿真]`），并非真实线上玩家实测数据。

- **前 15 分钟 FTUE 验证**：零软锁、按序通关并解锁系统，**第 1 关 Boss TTK = `16.0s`**（落在 `[行业基准]` 12–25s 理想心跳区间）。
- **14 天三画像对比（修复前：首日满境界 `R23`、D14 英雄 `HLv.790` / 战力 `326M` 全面崩盘 → 修复后健康梯度）**：

| 玩家画像 `[确定性仿真]` | D01（关 / 树 / 境 / 战力） | D07（关 / 树 / 境 / 战力） | D14（关 / 树 / 境 / 战力） | D14 英雄等级 / 累计广告 |
|---|---|---|---|---|
| **Casual_ZeroAd（零广告休闲）** | `St.18 / Lv.11 / R10 / 1.09M` | `St.21 / Lv.16 / R12 / 3.63M` | `St.22 / Lv.18 / R13 / 5.71M` | `HLv.73` / `0 次`（仍追树 Lv.20） |
| **Standard_IAA_6Ads（标准 6 广告）** | `St.19 / Lv.13 / R11 / 1.53M` | `St.22 / Lv.19 / R13 / 5.67M` | `St.23 / Lv.20 / R14 / 9.23M` | `HLv.108` / `84 次`（`6.0 次/天`） |
| **Hardcore_IAA_10Ads（重度 10 广告）** | `St.19 / Lv.15 / R11 / 1.67M` | `St.22 / Lv.20 / R13 / 6.10M` | `St.23 / Lv.20 / R14 / 9.87M` | `HLv.110` / `112 次`（`8.0 次/天`） |

---

## 二、本轮工程验证证据

1. **EditMode 单元测试**：`37 / 37 Passed, 0 Failed`（耗时 `0.62s`，含 `Ftue_First15Minutes_ZeroSoftLock_And_HealthyBossTtk` 与 `FourteenDay_ThreeArchetype_EconomyAndRetentionCurve_Audit`）。
2. **macOS 影子构建**：`[DemoBuildCheck] Build result: Succeeded, errors: 0`（保持团结 GUI 编辑器未关闭）。
3. **37 帧真机多态运行截图与目检**：`0` 运行期异常；`00_ftue_start.png`（0 秒锁徽章 + 0 红点 + 金色引导圈）、`00b_ftue_unlock_ceremony.png`（天空区解锁庆祝横幅）与 `04_t1_full.png`（满系统解锁态）全部通过逐张目检。

---

## 三、后续 Sprint 2–4 对标路线图（按 `genre-benchmark-pipeline` 推进）

| 阶段 | 核心目标 | 关联沉淀 Skill | 验收硬门禁 |
|---|---|---|---|
| **Sprint 2（视觉与动作跃迁）** | 补齐全部小怪/Boss 走动+攻击+受击帧/骨骼动画、重构武学阁与核心弹窗商业级 UI 统一质感、强化主战场冷暖分层与战斗打击反馈 | `paperdoll-2d-ik-rig`、`game-anim-pipeline`、`minigame-ui-ux`、`game-art-pipeline`、`gameplay-feel-juice` | 8 帧步态/攻击连拍 + 2.5× 局部特写无滑步无断肢；全 UI 弹窗双分辨率截图目检零违和 |
| **Sprint 3（长线深度与 BD 策略）** | 实装 3 流派（暴击爆发 / 墨焰异常 / 护盾反震）× 3 类 Boss 机制克制、深化世界之树/魂晶高光反馈与赛季/排行榜活服热更配置 | `game-balance-economy`、`liveops-event-and-config`、`social-viral-retention` | 3 流派在仿真中针对不同 Boss 胜率显著分化；热更 JSON 过 Schema 与回滚校验 |
| **Sprint 4（买量验证与漏斗闭环）** | 产出 3 秒钩子买量素材与实机宣传包、接入完整埋点与微信小流测试，按五维漏斗（CTR → 加载 → 15m → D1 → D7/ROAS）做外科手术式迭代 | `gameplay-promo-pipeline`、`ua-creative-factory`、`game-telemetry-analytics`、`publishing-gtm-economics` | 实机视频恒定 30fps 过微信 specs；首轮小流漏斗报告零编造指标 |
