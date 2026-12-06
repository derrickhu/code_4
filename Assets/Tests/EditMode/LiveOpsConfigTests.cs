using System;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 远程活服配置热更引擎与安全护栏确定性单测：
    /// 覆盖倍率上下界 Clamp、KillSwitch 1 分钟熔断、显式时区校验、旧客户端向前兼容、
    /// 远程广告位预留解析（含 worldtree_speedup/forge_speedup 双别名），以及与 GameSession 联动的领奖幂等性。
    /// </summary>
    public sealed class LiveOpsConfigTests
    {
        [Test]
        public void TuningClamps_ExtremeAndInvalidValues_ClampedToSafeBounds()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.tuning.bossHpMult = 99f;
            cfg.tuning.dropRateMult = 100f;
            cfg.tuning.soulGainMult = 50f;
            cfg.tuning.offlineRewardMult = 10f;

            Assert.AreEqual(2.00f, LiveOpsEvaluator.ClampBossHpMult(cfg), 0.001f);
            Assert.AreEqual(2.50f, LiveOpsEvaluator.ClampDropRateMult(cfg), 0.001f);
            Assert.AreEqual(3.00f, LiveOpsEvaluator.GetEffectiveSoulGainMult(cfg, 1796400000L, "1.0.0"), 0.001f);
            Assert.AreEqual(3.00f, LiveOpsEvaluator.GetEffectiveOfflineMult(cfg, 1796400000L, "1.0.0"), 0.001f);

            cfg.tuning.bossHpMult = 0.05f;
            cfg.tuning.dropRateMult = 0.01f;
            Assert.AreEqual(0.60f, LiveOpsEvaluator.ClampBossHpMult(cfg), 0.001f);
            Assert.AreEqual(0.50f, LiveOpsEvaluator.ClampDropRateMult(cfg), 0.001f);

            // 负数 / 0 / NaN 必须回退至安全基线 1.0
            cfg.tuning.bossHpMult = -5f;
            cfg.tuning.dropRateMult = 0f;
            cfg.tuning.soulGainMult = float.NaN;
            cfg.tuning.offlineRewardMult = float.PositiveInfinity;
            Assert.AreEqual(1.00f, LiveOpsEvaluator.ClampBossHpMult(cfg), 0.001f);
            Assert.AreEqual(1.00f, LiveOpsEvaluator.ClampDropRateMult(cfg), 0.001f);
            Assert.AreEqual(1.00f, LiveOpsEvaluator.GetEffectiveSoulGainMult(cfg, 1796400000L, "1.0.0"), 0.001f);
            Assert.AreEqual(1.00f, LiveOpsEvaluator.GetEffectiveOfflineMult(cfg, 1796400000L, "1.0.0"), 0.001f);
        }

        [Test]
        public void KillSwitch_DisablesActiveEvents_AndResetsAllTuningToOne()
        {
            Assert.IsTrue(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-10T12:00:00+08:00", out long nowUtc));
            var cfg = BuildSampleDoubleSoulConfig();
            cfg.tuning.bossHpMult = 1.4f;
            cfg.tuning.dropRateMult = 1.8f;
            cfg.killSwitch = true;

            Assert.IsNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, nowUtc, "1.0.0"));
            Assert.AreEqual(1.0f, LiveOpsEvaluator.ClampBossHpMult(cfg), 0.001f);
            Assert.AreEqual(1.0f, LiveOpsEvaluator.ClampDropRateMult(cfg), 0.001f);
            Assert.AreEqual(1.0f, LiveOpsEvaluator.GetEffectiveSoulGainMult(cfg, nowUtc, "1.0.0"), 0.001f);
            Assert.AreEqual(1.0f, LiveOpsEvaluator.GetEffectiveOfflineMult(cfg, nowUtc, "1.0.0"), 0.001f);
        }

        [Test]
        public void EventTimeWindow_StrictIsoTz_RejectsBareTimestamp_AndEnforcesWindow()
        {
            Assert.IsFalse(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-01T00:00:00", out _), "裸时间（无时区）必须拒绝");
            Assert.IsTrue(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-01T00:00:00+08:00", out long startUtc));
            Assert.IsTrue(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-31T23:59:59+08:00", out long endUtc));
            Assert.Less(startUtc, endUtc);

            var cfg = BuildSampleDoubleSoulConfig();
            Assert.IsNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, startUtc - 1, "1.0.0"));
            Assert.IsNotNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, startUtc, "1.0.0"));
            Assert.IsNotNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, endUtc, "1.0.0"));
            Assert.IsNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, endUtc + 1, "1.0.0"));

            // 非法倒挂时间窗（start >= end）不可生效
            cfg.events[0].startAt = "2026-12-31T23:59:59+08:00";
            cfg.events[0].endAt = "2026-12-01T00:00:00+08:00";
            Assert.IsNull(LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, startUtc + 3600, "1.0.0"));
        }

        [Test]
        public void BackwardCompatibility_UnknownEventType_AndHigherMinClientVersion_SilentlyIgnored()
        {
            Assert.IsTrue(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-10T12:00:00+08:00", out long nowUtc));
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.events = new[]
            {
                new LiveOpsEventDef
                {
                    id = "evt_future_unknown_type",
                    type = "brand_new_gacha_2027",
                    title = "未来未知玩法",
                    minClientVersion = "1.0.0",
                    startAt = "2026-12-01T00:00:00+08:00",
                    endAt = "2026-12-31T23:59:59+08:00",
                    soulBonusMult = 2.0f
                },
                new LiveOpsEventDef
                {
                    id = "evt_requires_v2",
                    type = "double_soul_drop",
                    title = "仅限 2.0 客户端",
                    minClientVersion = "2.0.0",
                    startAt = "2026-12-01T00:00:00+08:00",
                    endAt = "2026-12-31T23:59:59+08:00",
                    soulBonusMult = 2.0f
                },
                new LiveOpsEventDef
                {
                    id = "evt_v1_fallback",
                    type = "festival_gift",
                    title = "1.0 保底福利",
                    minClientVersion = "1.0.0",
                    startAt = "2026-12-01T00:00:00+08:00",
                    endAt = "2026-12-31T23:59:59+08:00",
                    soulBonusMult = 1.5f
                }
            };

            var activeForV1 = LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, nowUtc, "1.0.0");
            Assert.IsNotNull(activeForV1);
            Assert.AreEqual("evt_v1_fallback", activeForV1.id);

            var activeForV2 = LiveOpsEvaluator.GetPrimaryActiveEvent(cfg, nowUtc, "2.1.0");
            Assert.IsNotNull(activeForV2);
            Assert.AreEqual("evt_requires_v2", activeForV2.id);
        }

        [Test]
        public void RemoteAdUnits_ResolvesWorldTreeAndForgeSpeedup_AndFallbackDefault()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.ads = new LiveOpsAdUnits
            {
                enabled = true,
                allowPreFilingFreeClaim = false,
                defaultUnitId = "adunit-default-000",
                offlineDoubleUnitId = "adunit-offline-001",
                autoPrivilegeUnitId = "adunit-auto-002",
                worldTreeSpeedupUnitId = "adunit-tree-003",
                cavernStaminaUnitId = "adunit-cavern-004",
                shopSupplyUnitId = "adunit-shop-005",
                equipReforgeUnitId = "adunit-reforge-006"
            };

            Assert.AreEqual("adunit-offline-001", LiveOpsEvaluator.ResolveAdUnitId(cfg, "offline_double"));
            Assert.AreEqual("adunit-auto-002", LiveOpsEvaluator.ResolveAdUnitId(cfg, "auto_privilege"));
            Assert.AreEqual("adunit-tree-003", LiveOpsEvaluator.ResolveAdUnitId(cfg, "worldtree_speedup"));
            Assert.AreEqual("adunit-tree-003", LiveOpsEvaluator.ResolveAdUnitId(cfg, "forge_speedup"));
            Assert.AreEqual("adunit-cavern-004", LiveOpsEvaluator.ResolveAdUnitId(cfg, "cavern_stamina"));
            Assert.AreEqual("adunit-shop-005", LiveOpsEvaluator.ResolveAdUnitId(cfg, "shop_free_supply"));
            Assert.AreEqual("adunit-reforge-006", LiveOpsEvaluator.ResolveAdUnitId(cfg, "equip_reforge"));
            Assert.AreEqual("adunit-default-000", LiveOpsEvaluator.ResolveAdUnitId(cfg, "unknown_future_scene"));
        }

        [Test]
        public void GameSession_ApplyLiveOpsConfig_MultipliesSoulAndOffline_AndClaimsGiftOnce()
        {
            Assert.IsTrue(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-10T12:00:00+08:00", out long nowUtc));
            var clock = new ManualSimClock(nowUtc);
            var session = new GameSession(null, clock, 20261205);
            var cfg = BuildSampleDoubleSoulConfig();
            cfg.tuning.bossHpMult = 0.85f;
            cfg.tuning.dropRateMult = 1.35f;

            session.ApplyLiveOpsConfig(cfg, nowUtc, "1.0.0");

            Assert.IsNotNull(session.ActiveLiveOpsEvent);
            Assert.AreEqual("evt_launch_double_soul_202612", session.ActiveLiveOpsEvent.id);
            Assert.AreEqual(2.0f, session.LiveOpsSoulGainMult, 0.001f);
            Assert.AreEqual(1.25f, session.LiveOpsOfflineMult, 0.001f);
            Assert.AreEqual(0.85f, session.Battle.LiveOpsBossHpMult, 0.001f);
            Assert.AreEqual(1.35f, session.Battle.LiveOpsDropRateMult, 0.001f);

            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            Assert.IsTrue(session.CanClaimActiveLiveOpsGift());
            Assert.IsTrue(session.TryClaimActiveLiveOpsGift(out string summary));
            Assert.IsFalse(string.IsNullOrEmpty(summary));
            Assert.AreEqual(soulBefore + 12, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(jadeBefore + 100, session.GetCurrency(CurrencyType.Jade));

            // 幂等性：不可重复领取同一活动赠礼
            Assert.IsFalse(session.CanClaimActiveLiveOpsGift());
            Assert.IsFalse(session.TryClaimActiveLiveOpsGift(out _));
            Assert.AreEqual(soulBefore + 12, session.GetCurrency(CurrencyType.SoulStone));

            // 验证离线奖励吃满 1.25x 活动加成
            var saveA = SaveData.CreateFresh(nowUtc - 3600, clock.LocalDayKeyUtc8);
            saveA.LastSaveUtcSec = nowUtc - 3600;
            var bonusSession = new GameSession(saveA, new ManualSimClock(nowUtc), 20261205);
            bonusSession.ApplyLiveOpsConfig(cfg, nowUtc, "1.0.0");

            var saveB = SaveData.CreateFresh(nowUtc - 3600, clock.LocalDayKeyUtc8);
            saveB.LastSaveUtcSec = nowUtc - 3600;
            var baseSession = new GameSession(saveB, new ManualSimClock(nowUtc), 20261205);

            int bonusGoldBefore = bonusSession.GetCurrency(CurrencyType.Gold);
            int baseGoldBefore = baseSession.GetCurrency(CurrencyType.Gold);
            Assert.IsTrue(bonusSession.ClaimOfflineReward(false));
            Assert.IsTrue(baseSession.ClaimOfflineReward(false));
            Assert.Greater(
                bonusSession.GetCurrency(CurrencyType.Gold) - bonusGoldBefore,
                baseSession.GetCurrency(CurrencyType.Gold) - baseGoldBefore,
                "活服 1.25x 离线加成应提升离线金币收益");
        }

        [Test]
        public void BundledDefaultAndRollbackJson_DeserializeAndValidateCleanly()
        {
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string defaultPath = Path.Combine(projRoot, "tools/liveops/liveops_config.default.json");
            string rollbackPath = Path.Combine(projRoot, "tools/liveops/liveops_config.rollback.json");
            Assert.IsTrue(File.Exists(defaultPath), "Missing " + defaultPath);
            Assert.IsTrue(File.Exists(rollbackPath), "Missing " + rollbackPath);

            var defCfg = JsonUtility.FromJson<LiveOpsConfigPayload>(File.ReadAllText(defaultPath));
            Assert.IsNotNull(defCfg);
            Assert.AreEqual(1, defCfg.schemaVersion);
            Assert.IsFalse(defCfg.killSwitch);
            Assert.IsTrue(defCfg.ads.allowPreFilingFreeClaim);
            Assert.IsNotNull(defCfg.events);
            Assert.GreaterOrEqual(defCfg.events.Length, 2);

            Assert.IsTrue(LiveOpsEvaluator.TryParseIsoUtcSec("2026-12-05T12:00:00+08:00", out long dec5Utc));
            var active = LiveOpsEvaluator.GetPrimaryActiveEvent(defCfg, dec5Utc, "1.0.0");
            Assert.IsNotNull(active, "默认配置在 2026-12-05 应命中首周双倍魂晶活动");
            Assert.AreEqual("evt_launch_double_soul_202612", active.id);
            Assert.AreEqual(2.0f, LiveOpsEvaluator.GetEffectiveSoulGainMult(defCfg, dec5Utc, "1.0.0"), 0.001f);

            var rbCfg = JsonUtility.FromJson<LiveOpsConfigPayload>(File.ReadAllText(rollbackPath));
            Assert.IsNotNull(rbCfg);
            Assert.IsTrue(rbCfg.killSwitch, "1 分钟回滚快照必须开启 killSwitch");
            Assert.IsNull(LiveOpsEvaluator.GetPrimaryActiveEvent(rbCfg, dec5Utc, "1.0.0"));
        }

        static LiveOpsConfigPayload BuildSampleDoubleSoulConfig()
        {
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.events = new[]
            {
                new LiveOpsEventDef
                {
                    id = "evt_launch_double_soul_202612",
                    type = "double_soul_drop",
                    title = "墨火初开 · 双倍魂晶",
                    subtitle = "魂晶掉落 ×2，离线聚灵 +25%",
                    badge = "双倍魂晶",
                    minClientVersion = "1.0.0",
                    startAt = "2026-12-01T00:00:00+08:00",
                    endAt = "2026-12-31T23:59:59+08:00",
                    soulBonusMult = 2.0f,
                    offlineBonusMult = 1.25f,
                    rewards = new[]
                    {
                        new LiveOpsRewardItem { itemId = "soul_stone", qty = 12 },
                        new LiveOpsRewardItem { itemId = "jade", qty = 100 }
                    }
                }
            };
            return cfg;
        }
    }
}
