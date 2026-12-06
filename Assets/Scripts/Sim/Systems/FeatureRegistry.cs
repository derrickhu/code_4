using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 单一功能系统声明式元数据（全项目唯一真源）：
    /// 把解锁条件、首开钩子、红点求值、HUD 锁标短文案、功能详情卡文案与目标抽屉 ID 全部收口于一处，
    /// 彻底消灭“改一个解锁节点要同步翻 6 个文件还容易文案漂移”的系统耦合！
    /// 未来新增第 11、12 套长线系统只需在此表注册 1 条 Descriptor 即可自动接入全套解锁/红点/锁标/引导体系。
    /// </summary>
    public sealed class FeatureDescriptor
    {
        public FeatureId Id;
        public string Key;
        public string Name;
        public string ShortLockTag;   // HUD 导航/徽章锁标短文案（≤ 5 字，由 BattleHudView 直接读取，零硬编码！）
        public string UnlockHint;     // 详情卡与 Toast 提示文案
        public string IconKey;
        public string Bullet1;
        public string Bullet2;
        public int TargetDrawerId;    // 映射 DrawerKind（1Sect 2Spirit 3Martial 4WorldTree 5Dungeon 6Realm 7Shop 8AutoSettings 9Guild 10Arena）
        public Func<GameSession, bool> UnlockCondition;
        public Action<GameSession, bool> OnUnlocked;
        public Func<GameSession, bool> RedDotEvaluator;
    }

    public static class FeatureRegistry
    {
        static readonly FeatureDescriptor[] Descriptors;
        static readonly Dictionary<FeatureId, FeatureDescriptor> ById = new Dictionary<FeatureId, FeatureDescriptor>();
        static readonly Dictionary<string, FeatureDescriptor> ByKey = new Dictionary<string, FeatureDescriptor>(StringComparer.OrdinalIgnoreCase);

        static FeatureRegistry()
        {
            Descriptors = new[]
            {
                new FeatureDescriptor
                {
                    Id = FeatureId.Furnace,
                    Key = "furnace",
                    Name = "世界之树",
                    ShortLockTag = "任务3",
                    UnlockHint = "完成主线 3",
                    IconKey = "badge_worldtree",
                    Bullet1 = "升阶古树，拔高紫/橙/红神装掉率",
                    Bullet2 = "可用加速符或视频缩短升阶耗时",
                    TargetDrawerId = 4,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 3 || s.Profile.ForgeLevel >= 2 || s.Profile.HighestStageCleared >= 1,
                    RedDotEvaluator = s =>
                    {
                        var p = s.Profile;
                        bool forgeDone = p.ForgeUpgradeFinishUtcSec > 0 && s.Clock.UtcNowSeconds >= p.ForgeUpgradeFinishUtcSec;
                        int forgeCost = MetaConfig.GetForgeUpgradeCost(p.ForgeLevel);
                        bool forgeCanUpgrade = p.ForgeUpgradeFinishUtcSec == 0 && forgeCost > 0 && s.GetCurrency(CurrencyType.ArcaneDust) >= forgeCost;
                        return forgeDone || forgeCanUpgrade;
                    }
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.AutoBattle,
                    Key = "auto_battle",
                    Name = "自动战斗",
                    ShortLockTag = "2关",
                    UnlockHint = "通关第 2 关",
                    IconKey = "badge_auto",
                    Bullet1 = "解锁主线自动领奖与 2× 战斗倍速",
                    Bullet2 = "随推关逐步开启多倍魂晶、自动换装与挑王",
                    TargetDrawerId = 8,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 11 || s.Profile.HighestStageCleared >= 2,
                    RedDotEvaluator = s => s.HasAnyUnenabledUnlockedAutoModule()
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.MartialHall,
                    Key = "martial_hall",
                    Name = "武学殿",
                    ShortLockTag = "1关",
                    UnlockHint = "通关第 1 关",
                    IconKey = "nav_martial",
                    Bullet1 = "槽位强化 100% 换装继承，战力直涨",
                    Bullet2 = "三系心法克制妖王，符文刻印常驻加成",
                    TargetDrawerId = 3,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 7 || s.Profile.HighestStageCleared >= 1,
                    RedDotEvaluator = s =>
                    {
                        bool[] mTabs = s.GetMartialTabRedDots();
                        return mTabs[0] || mTabs[1] || mTabs[2] || mTabs[3] || mTabs[4];
                    }
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.Realm,
                    Key = "realm",
                    Name = "境界渡劫",
                    ShortLockTag = "强化",
                    UnlockHint = "完成强化任务",
                    IconKey = "badge_realm",
                    Bullet1 = "突破境界，全属性按倍率跃升",
                    Bullet2 = "每次破境另赠 +5 经脉赐福点",
                    TargetDrawerId = 6,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 8 || s.Profile.HighestStageCleared >= 2,
                    RedDotEvaluator = s => s.CanRealmBreakthrough()
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.Shop,
                    Key = "shop",
                    Name = "江湖坊市",
                    ShortLockTag = "任务13",
                    UnlockHint = "完成主线 13",
                    IconKey = "nav_shop",
                    Bullet1 = "每日领灵玉、魂晶与加速符",
                    Bullet2 = "铜钱坊按日上新残卷与精铁",
                    TargetDrawerId = 7,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 13 || s.Profile.HighestStageCleared >= 3,
                    RedDotEvaluator = s => (s.Profile.DailyFreeShopClaimedMask & 1) == 0 || s.HasAnyDailyAdMilestoneReward()
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.Dungeon,
                    Key = "dungeon",
                    Name = "妖窟秘境",
                    ShortLockTag = "3关",
                    UnlockHint = "通关第 3 关",
                    IconKey = "nav_dungeon",
                    Bullet1 = "矿脉产红晶铜钱，悬赏必掉精铁",
                    Bullet2 = "灵脉掘晶打磨，激活五座共鸣灵阵",
                    TargetDrawerId = 5,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 17 || s.Profile.HighestStageCleared >= 3,
                    RedDotEvaluator = s => s.Profile.DailyDungeonLeft[0] > 0 || s.Profile.DailyDungeonLeft[1] > 0
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.SpiritCabinet,
                    Key = "spirit_cabinet",
                    Name = "剑灵阁",
                    ShortLockTag = "树4级",
                    UnlockHint = "树4级或通4关",
                    IconKey = "nav_spirit",
                    Bullet1 = "赠【青霜剑灵】自动出战，附赠唤灵符 ×3",
                    Bullet2 = "双灵随行斩妖护法，全图鉴常驻 30% 加成",
                    TargetDrawerId = 2,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 20 || s.Profile.ForgeLevel >= 4 || s.Profile.HighestStageCleared >= 4 || s.Profile.OwnedSpiritIds.Count > 0,
                    OnUnlocked = (s, emitEvents) => s.GrantStarterSpiritGiftIfEligible(emitEvents),
                    RedDotEvaluator = s =>
                    {
                        if (s.GetCurrency(CurrencyType.SummonTicket) >= 1) return true;
                        var p = s.Profile;
                        for (int i = 0; i < p.OwnedSpiritIds.Count; i++)
                        {
                            int st = p.OwnedSpiritStars[i];
                            if (st < 5 && p.OwnedSpiritShards[i] >= s.GetSpiritStarUpNeed(st))
                                return true;
                        }
                        return false;
                    }
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.SectHall,
                    Key = "sect_hall",
                    Name = "宗门仙山",
                    ShortLockTag = "4关",
                    UnlockHint = "通关第 4 关",
                    IconKey = "nav_sect",
                    Bullet1 = "每日签到、七日豪礼与神兵图鉴",
                    Bullet2 = "离线聚灵自动积攒铜钱、红晶、魂晶",
                    TargetDrawerId = 1,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 23 || s.Profile.HighestStageCleared >= 4,
                    RedDotEvaluator = s =>
                    {
                        if (!s.Profile.SignedInToday || (s.PendingOfflineReward != null && s.PendingOfflineReward.HasReward) || s.HasAnyDailyActivityReward())
                            return true;
                        for (int a = 0; a < SkillAndTalentConfig.Achievements.Length; a++)
                            if (s.CanClaimAchievement(a)) return true;
                        for (int g = 0; g < SkillAndTalentConfig.SevenDayTasks.Length; g++)
                            if (s.CanClaimSevenDay(g)) return true;
                        return false;
                    }
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.Arena,
                    Key = "arena",
                    Name = "演武场",
                    ShortLockTag = "5关",
                    UnlockHint = "通关第 5 关",
                    IconKey = "badge_arena",
                    Bullet1 = "切磋侠客升段，赢荣誉与魂晶",
                    Bullet2 = "荣誉宝阁每日兑换残卷、唤灵符",
                    TargetDrawerId = 10,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 29 || s.Profile.HighestStageCleared >= 5,
                    RedDotEvaluator = s => s.Profile.ArenaHonor >= 120
                },
                new FeatureDescriptor
                {
                    Id = FeatureId.Guild,
                    Key = "guild",
                    Name = "仙盟",
                    ShortLockTag = "6关",
                    UnlockHint = "通关第 6 关",
                    IconKey = "nav_guild",
                    Bullet1 = "香火捐献攒盟贡，研习四系科技",
                    Bullet2 = "共讨赤焰魔皇，同享魂晶与红晶",
                    TargetDrawerId = 9,
                    UnlockCondition = s => s.Profile.CurrentQuestIndex >= 34 || s.Profile.HighestStageCleared >= 6,
                    RedDotEvaluator = s => s.Profile.DailyGuildDonateLeft >= 3 || s.Profile.GuildContrib >= s.GetGuildTechCost(0)
                }
            };

            for (int i = 0; i < Descriptors.Length; i++)
            {
                var d = Descriptors[i];
                ById[d.Id] = d;
                ByKey[d.Key] = d;
            }
        }

        public static IReadOnlyList<FeatureDescriptor> All => Descriptors;

        public static FeatureDescriptor Get(FeatureId id)
        {
            return ById.TryGetValue(id, out var d) ? d : Descriptors[0];
        }

        public static bool TryGetByKey(string key, out FeatureDescriptor desc)
        {
            if (string.IsNullOrEmpty(key)) { desc = null; return false; }
            return ByKey.TryGetValue(key, out desc);
        }

        public static string GetShortLockTag(FeatureId id) => Get(id).ShortLockTag;

        public static bool EvaluateRedDot(GameSession session, FeatureId id)
        {
            if (session == null) return false;
            var d = Get(id);
            if (d.RedDotEvaluator == null) return false;
            // 自动战斗中心允许在未全解前（如开局自动分解模块）按策略求值；其余功能严格遵循“未解锁不亮红点”
            if (id != FeatureId.AutoBattle && !session.IsFeatureUnlocked(id))
                return false;
            return d.RedDotEvaluator(session);
        }
    }
}
