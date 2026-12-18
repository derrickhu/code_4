using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 局外核心辅助纯逻辑服务：离线聚灵阵计算、跨天重置、红点树计算。
    /// </summary>
    public static class OfflineRewardCalc
    {
        /// <summary>单一真源：计算当前角色每小时离线聚灵实际产率（UI 展示与离线结算 100% 同源，杜绝虚标）。</summary>
        public static void CalculateHourlyRates(SaveData profile, out int goldPerHr, out int dustPerHr, out int soulPerHr, out int expPerHr)
        {
            int stage = profile != null ? Math.Max(1, profile.StageIndex) : 1;
            int realm = profile != null ? Math.Max(0, profile.RealmLevel) : 0;
            int ads = profile != null ? profile.TotalAdWatches : 0;
            double realmBonus = realm >= 6 ? 1.15 : 1.0;
            double honorBonus = ads >= 30 ? 1.20 : 1.0;
            double mult = (1.0 + (stage - 1) * 0.32) * (1.0 + realm * 0.12) * realmBonus * honorBonus;

            goldPerHr = Math.Max(10, (int)Math.Round(60.0 * 6.5 * mult));
            dustPerHr = Math.Max(5, (int)Math.Round(60.0 * 2.6 * mult));
            soulPerHr = (int)Math.Floor(60.0 * 0.8); // 每小时稳定聚 48 魂晶，8 小时离线 ≈ 384 枚（双倍 ≈ 768）
            expPerHr = Math.Max(10, (int)Math.Round(60.0 * 10.0 * mult));
        }

        public static OfflineRewardSummary Calculate(SaveData profile, long nowUtcSec)
        {
            var res = new OfflineRewardSummary();
            if (profile == null || profile.LastSaveUtcSec <= 0) return res;

            long elapsed = Math.Max(0, nowUtcSec - profile.LastSaveUtcSec);
            long maxSec = profile.TotalAdWatches >= 3
                ? MetaConfig.MaxOfflineSecondsExtended
                : MetaConfig.MaxOfflineSecondsBase;
            long clamped = Math.Min(elapsed, maxSec);

            res.ElapsedSeconds = elapsed;
            res.ClampedSeconds = clamped;
            if (clamped < 60) return res;

            double mins = clamped / 60.0;
            int stage = Math.Max(1, profile.StageIndex);
            int realm = Math.Max(0, profile.RealmLevel);
            double realmBonus = realm >= 6 ? 1.15 : 1.0;
            double honorBonus = profile.TotalAdWatches >= 30 ? 1.20 : 1.0;
            double mult = (1.0 + (stage - 1) * 0.32) * (1.0 + realm * 0.12) * realmBonus * honorBonus;

            res.Gold = Math.Max(10, (int)Math.Round(mins * 6.5 * mult));
            res.ArcaneDust = Math.Max(5, (int)Math.Round(mins * 2.6 * mult));
            res.SoulStone = Math.Max(5, (int)Math.Floor(mins * 0.8)); // 每小时离线聚 ~48 魂晶，8小时离线 ≈ 384 枚（双倍 ≈ 768）
            res.HeroExp = Math.Max(10, (int)Math.Round(mins * 10.0 * mult));
            return res;
        }
    }

    public static class DailyResetService
    {
        struct ResetEntry
        {
            public string Id;
            public Action<SaveData> Handler;
        }

        static readonly List<ResetEntry> CustomHandlers = new List<ResetEntry>();

        /// <summary>注册可扩展的每日跨天重置钩子（供未来新系统/赛季/限时活动无侵入接入 UTC+8 零点刷新）。</summary>
        public static void RegisterCustomResetHandler(string id, Action<SaveData> handler)
        {
            if (string.IsNullOrEmpty(id) || handler == null) return;
            UnregisterCustomResetHandler(id);
            CustomHandlers.Add(new ResetEntry { Id = id, Handler = handler });
        }

        public static void UnregisterCustomResetHandler(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = CustomHandlers.Count - 1; i >= 0; i--)
                if (string.Equals(CustomHandlers[i].Id, id, StringComparison.Ordinal))
                    CustomHandlers.RemoveAt(i);
        }

        /// <summary>检查是否跨越北京时间自然日，若跨天则按模块化重置器刷新全部局外每日次数与扩展模块。</summary>
        public static bool ApplyIfNeeded(SaveData profile, ISimClock clock)
        {
            if (profile == null || clock == null) return false;
            int today = clock.LocalDayKeyUtc8;
            if (profile.LastDailyResetDay == today) return false;

            profile.LastDailyResetDay = today;
            ResetCoreDaily(profile);
            ResetDungeonAndArenaDaily(profile);
            ResetGuildDaily(profile);
            ResetShopAndCraftDaily(profile);
            for (int i = 0; i < CustomHandlers.Count; i++)
                CustomHandlers[i].Handler?.Invoke(profile);
            return true;
        }

        static void ResetCoreDaily(SaveData p)
        {
            p.SignedInToday = false;
            p.DailyFreeEngravingLeft = p.TotalAdWatches >= 15 ? 3 : 2;
            p.DailyCavernRefillLeft = 3;
            // 重置纯 IAA 每日观影计数、当日倍速封顶与每日活跃任务/宝箱（通过 SaveData v4 扩展包持久化）
            p.SetExtInt("daily_ad_watches", 0, monotonicMax: false);
            p.SetExtInt("daily_speed_ads", 0, monotonicMax: false);
            p.SetExtInt("daily_ad_ms_mask", 0, monotonicMax: false);
            p.SetExtInt("daily_act_claimed_mask", 0, monotonicMax: false);
            p.SetExtInt("daily_act_chest_mask", 0, monotonicMax: false);
            p.SetExtInt("daily_act_kills", 0, monotonicMax: false);
            p.SetExtInt("daily_act_enhances", 0, monotonicMax: false);
            p.SetExtInt("daily_act_dungeons", 0, monotonicMax: false);
            p.SetExtInt("daily_act_caverns", 0, monotonicMax: false);
            p.SetExtInt("daily_act_spirits", 0, monotonicMax: false);
            p.SetExtInt("daily_act_donates", 0, monotonicMax: false);
            p.SetExtInt("daily_act_demon_trial", 0, monotonicMax: false);
            p.SetExtInt("daily_act_shop_arena", 0, monotonicMax: false);
            p.SetExtInt("daily_soul_ad_used", 0, monotonicMax: false);
            p.SetExtInt("daily_soul_spent", 0, monotonicMax: false);
            p.SetExtInt("daily_encounters_claimed", 0, monotonicMax: false);
            p.SetExtInt("daily_wx_revisit_claimed", 0, monotonicMax: false);
            p.SetExtInt("daily_gear_share_count", 0, monotonicMax: false);
            p.SetExtInt("daily_friend_assist_used", 0, monotonicMax: false);
        }

        static void ResetDungeonAndArenaDaily(SaveData p)
        {
            p.DailyDungeonLeft = new int[] { 2, 2, 0, 5 };
            p.DailyArenaShopBought = new int[4];
        }

        static void ResetGuildDaily(SaveData p)
        {
            p.DailyGuildDonateLeft = 3;
            p.DailyGuildBossLeft = 2;
            p.DailyGuildShopBought = new int[4];
        }

        static void ResetShopAndCraftDaily(SaveData p)
        {
            p.DailyShopRefreshLeft = 2;
            p.DailyShopBought = new int[6];
            p.DailyFreeShopClaimedMask = 0;
            p.DailyFreeReforgeLeft = p.TotalAdWatches >= 8 ? 3 : 2;
        }
    }

    /// <summary>全界面红点统一计算器：全部 10 大系统直接委托 FeatureRegistry 单一真源求值，零重复代码。</summary>
    public static class RedDotCalculator
    {
        public static RedDotSnapshot Evaluate(GameSession session)
        {
            var rd = new RedDotSnapshot
            {
                MainQuest = session.CanClaimCurrentQuest(),
                WorldTree = FeatureRegistry.EvaluateRedDot(session, FeatureId.Furnace),
                Guild = false,
                Arena = FeatureRegistry.EvaluateRedDot(session, FeatureId.Arena) || session.CanClaimWeekendCupReward,
                Realm = FeatureRegistry.EvaluateRedDot(session, FeatureId.Realm),
                MartialHall = FeatureRegistry.EvaluateRedDot(session, FeatureId.MartialHall),
                SectHall = FeatureRegistry.EvaluateRedDot(session, FeatureId.SectHall) || session.CanClaimWeChatRevisitBonus,
                Dungeon = FeatureRegistry.EvaluateRedDot(session, FeatureId.Dungeon),
                SpiritCabinet = FeatureRegistry.EvaluateRedDot(session, FeatureId.SpiritCabinet),
                Shop = FeatureRegistry.EvaluateRedDot(session, FeatureId.Shop) || session.HasAnyBattlePassReward(),
                AutoBattle = FeatureRegistry.EvaluateRedDot(session, FeatureId.AutoBattle)
            };
            rd.Furnace = rd.WorldTree;
            return rd;
        }
    }
}
