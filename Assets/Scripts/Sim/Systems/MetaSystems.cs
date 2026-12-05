using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 局外核心辅助纯逻辑服务：离线聚灵阵计算、跨天重置、红点树计算。
    /// </summary>
    public static class OfflineRewardCalc
    {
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
            double mult = (1.0 + (stage - 1) * 0.32) * (1.0 + realm * 0.12);

            res.Gold = Math.Max(10, (int)Math.Round(mins * 18.0 * mult));
            res.ArcaneDust = Math.Max(5, (int)Math.Round(mins * 6.5 * mult));
            res.SoulStone = Math.Max(1, (int)Math.Floor(mins / 12.0)); // 每 12 分钟离线聚 1 枚灵火
            res.HeroExp = Math.Max(10, (int)Math.Round(mins * 14.0 * mult));
            return res;
        }
    }

    public static class DailyResetService
    {
        /// <summary>检查是否跨越北京时间自然日，若跨天则重置每日副本、坊市刷新、签到与免广告特权。</summary>
        public static bool ApplyIfNeeded(SaveData profile, ISimClock clock)
        {
            if (profile == null || clock == null) return false;
            int today = clock.LocalDayKeyUtc8;
            if (profile.LastDailyResetDay == today) return false;

            profile.LastDailyResetDay = today;
            profile.SignedInToday = false;
            profile.DailyShopRefreshLeft = 2;
            profile.DailyDungeonLeft = new int[] { 2, 2, 0, 5 };
            profile.DailyShopBought = new int[6];
            profile.DailyFreeEngravingLeft = 2;
            profile.DailyCavernRefillLeft = 3;
            profile.DailyFreeShopClaimedMask = 0;
            profile.DailyGuildDonateLeft = 3;
            profile.DailyGuildBossLeft = 2;
            profile.DailyGuildShopBought = new int[4];
            profile.DailyArenaShopBought = new int[4];
            profile.DailyFreeReforgeLeft = 2;
            return true;
        }
    }

    public static class RedDotCalculator
    {
        public static RedDotSnapshot Evaluate(GameSession session)
        {
            var p = session.Profile;
            var rd = new RedDotSnapshot();

            // 1. 主线任务可领奖
            rd.MainQuest = session.CanClaimCurrentQuest();

            // 2. 世界之树可升级或倒计时已完工（独立于底部中央魂晶召唤！）
            bool forgeDone = p.ForgeUpgradeFinishUtcSec > 0 && session.Clock.UtcNowSeconds >= p.ForgeUpgradeFinishUtcSec;
            int forgeCost = MetaConfig.GetForgeUpgradeCost(p.ForgeLevel);
            bool forgeCanUpgrade = p.ForgeUpgradeFinishUtcSec == 0 && forgeCost > 0 && session.GetCurrency(CurrencyType.ArcaneDust) >= forgeCost;
            rd.WorldTree = forgeDone || forgeCanUpgrade;
            rd.Furnace = rd.WorldTree;

            // 2.5 仙盟与演武场红点
            rd.Guild = p.DailyGuildDonateLeft > 0 || p.DailyGuildBossLeft > 0 || p.GuildContrib >= session.GetGuildTechCost(0);
            rd.Arena = p.DailyDungeonLeft[3] > 0 || p.ArenaHonor >= 60;

            // 3. 境界可渡劫晋升
            rd.Realm = session.CanRealmBreakthrough();

            // 4. 武学殿：装备槽可强化 或 心法节点可升级
            if (session.IsFeatureUnlocked(FeatureId.MartialHall))
            {
                int gold = session.GetCurrency(CurrencyType.Gold);
                int stones = session.GetCurrency(CurrencyType.EnhanceStone);
                for (int i = 0; i < 12; i++)
                {
                    int lv = p.SlotEnhanceLevels[i];
                    if (gold >= MetaConfig.GetSlotEnhanceGoldCost(lv) && stones >= MetaConfig.GetSlotEnhanceStoneCost(lv))
                    {
                        rd.MartialHall = true;
                        break;
                    }
                }
                if (!rd.MartialHall)
                {
                    int scrolls = session.GetCurrency(CurrencyType.TalentScroll);
                    int start = Math.Clamp(p.ActiveSpecIndex, 0, 2) * 12;
                    for (int n = start; n < start + 12; n++)
                    {
                        var def = SkillAndTalentConfig.TalentNodes[n];
                        int lv = p.TalentNodeLevels[n];
                        if (lv < def.MaxLevel && scrolls >= SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv))
                        {
                            rd.MartialHall = true;
                            break;
                        }
                    }
                }
                if (!rd.MartialHall && (session.GetFreeBlessingPoints() > 0 || p.DailyFreeEngravingLeft > 0))
                    rd.MartialHall = true;
            }

            // 5. 宗门：今日尚未签到 / 离线收益待领 / 成就或7日目标可领
            rd.SectHall = !p.SignedInToday || (session.PendingOfflineReward != null && session.PendingOfflineReward.HasReward);
            if (!rd.SectHall)
            {
                for (int a = 0; a < SkillAndTalentConfig.Achievements.Length; a++)
                    if (session.CanClaimAchievement(a)) { rd.SectHall = true; break; }
            }
            if (!rd.SectHall)
            {
                for (int g = 0; g < SkillAndTalentConfig.SevenDayTasks.Length; g++)
                    if (session.CanClaimSevenDay(g)) { rd.SectHall = true; break; }
            }

            // 6. 妖窟秘境：有免费次数 或 灵脉洞穴有体力探脉/有灵晶可打磨
            if (session.IsFeatureUnlocked(FeatureId.Dungeon))
                rd.Dungeon = p.DailyDungeonLeft[0] > 0 || p.DailyDungeonLeft[1] > 0 || p.DailyDungeonLeft[3] > 0 || p.CavernStamina >= 5;

            // 7. 剑灵阁：唤灵符>=1 或 灵玉>=120 或 任意剑灵可升星
            if (session.IsFeatureUnlocked(FeatureId.SpiritCabinet))
            {
                rd.SpiritCabinet = session.GetCurrency(CurrencyType.SummonTicket) >= 1
                                || session.GetCurrency(CurrencyType.Jade) >= 120;
                if (!rd.SpiritCabinet)
                {
                    for (int i = 0; i < p.OwnedSpiritIds.Count; i++)
                    {
                        int st = p.OwnedSpiritStars[i];
                        if (st < 5 && p.OwnedSpiritShards[i] >= session.GetSpiritStarUpNeed(st))
                        {
                            rd.SpiritCabinet = true;
                            break;
                        }
                    }
                }
            }

            // 8. 坊市：每日免费福利未领 或 还有免费广告刷新
            rd.Shop = session.IsFeatureUnlocked(FeatureId.Shop) && (p.DailyShopRefreshLeft > 0 || (p.DailyFreeShopClaimedMask & 1) == 0);

            return rd;
        }
    }
}
