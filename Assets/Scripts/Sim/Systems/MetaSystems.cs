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

            res.Gold = Math.Max(10, (int)Math.Round(mins * 6.5 * mult));
            res.ArcaneDust = Math.Max(5, (int)Math.Round(mins * 2.6 * mult));
            res.SoulStone = Math.Max(1, (int)Math.Floor(mins / 15.0)); // 每 15 分钟离线聚 1 枚魂晶
            res.HeroExp = Math.Max(10, (int)Math.Round(mins * 10.0 * mult));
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

            // 2. 世界之树可升级或倒计时已完工（独立于底部中央魂晶召唤，未解锁不亮红点！）
            if (session.IsFeatureUnlocked(FeatureId.Furnace))
            {
                bool forgeDone = p.ForgeUpgradeFinishUtcSec > 0 && session.Clock.UtcNowSeconds >= p.ForgeUpgradeFinishUtcSec;
                int forgeCost = MetaConfig.GetForgeUpgradeCost(p.ForgeLevel);
                bool forgeCanUpgrade = p.ForgeUpgradeFinishUtcSec == 0 && forgeCost > 0 && session.GetCurrency(CurrencyType.ArcaneDust) >= forgeCost;
                rd.WorldTree = forgeDone || forgeCanUpgrade;
                rd.Furnace = rd.WorldTree;
            }

            // 2.5 仙盟与演武场红点（业界顶级克制降噪：仅免费捐献未做/盟贡够研习、荣誉够兑高价值宝阁才亮，杜绝常驻满屏红点焦虑！）
            rd.Guild = session.IsFeatureUnlocked(FeatureId.Guild)
                    && (p.DailyGuildDonateLeft >= 3 || p.GuildContrib >= session.GetGuildTechCost(0));
            rd.Arena = session.IsFeatureUnlocked(FeatureId.Arena)
                    && p.ArenaHonor >= 120;

            // 3. 境界可渡劫晋升
            rd.Realm = session.IsFeatureUnlocked(FeatureId.Realm) && session.CanRealmBreakthrough();

            // 4. 武学殿：与内部 5 页签严格共用同一真源 GetMartialTabRedDots()，杜绝外部亮红点内部空白！
            if (session.IsFeatureUnlocked(FeatureId.MartialHall))
            {
                bool[] mTabs = session.GetMartialTabRedDots();
                rd.MartialHall = mTabs[0] || mTabs[1] || mTabs[2] || mTabs[3] || mTabs[4];
            }

            // 5. 宗门：仅解锁后亮红点（今日尚未签到 / 离线收益待领 / 成就或7日目标可领）
            if (session.IsFeatureUnlocked(FeatureId.SectHall))
            {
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
            }

            // 6. 妖窟秘境：仅核心资源扫荡本有免费次数时亮红点（不为 5 点探矿体力常亮骚扰）
            if (session.IsFeatureUnlocked(FeatureId.Dungeon))
                rd.Dungeon = p.DailyDungeonLeft[0] > 0 || p.DailyDungeonLeft[1] > 0;

            // 7. 剑灵阁：仅拥有唤灵符或任意剑灵可升星时提示红点（绝不因玩家屯灵玉而常亮强催抽卡！）
            if (session.IsFeatureUnlocked(FeatureId.SpiritCabinet))
            {
                rd.SpiritCabinet = session.GetCurrency(CurrencyType.SummonTicket) >= 1;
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

            // 8. 坊市：仅每日 100% 免费灵玉礼未领时亮红点（去掉广告刷新常亮红点）
            rd.Shop = session.IsFeatureUnlocked(FeatureId.Shop) && (p.DailyFreeShopClaimedMask & 1) == 0;

            // 9. 自动战斗减负中心：存在已解锁但尚未开启的减负模块时温和亮红点提示玩家减负升级
            rd.AutoBattle = session.HasAnyUnenabledUnlockedAutoModule();

            return rd;
        }
    }
}
