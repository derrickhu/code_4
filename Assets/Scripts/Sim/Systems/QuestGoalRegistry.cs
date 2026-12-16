using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public readonly struct QuestRoute
    {
        public readonly bool HasRoute;
        public readonly int ReqFeatureId;
        public readonly int DrawerId;
        public readonly int SubTab;

        public QuestRoute(FeatureId reqFeature, int drawerId, int subTab = -1)
        {
            HasRoute = true;
            ReqFeatureId = (int)reqFeature;
            DrawerId = drawerId;
            SubTab = subTab;
        }
    }

    /// <summary>
    /// 主线/无尽任务目标处理器声明式注册表（单一真源）：
    /// 将每个 QuestGoalType 的「累计进度读取器（含老存档兜底）+ 一键直达抽屉/子页签路由」收口到同一条目，
    /// 彻底替代分散在多处的巨型 switch；新增任务类型只需追加 1 条 Handler 即可自动生效。
    /// </summary>
    public sealed class QuestGoalHandler
    {
        public QuestGoalType GoalType;
        public Func<GameSession, int> ReadProgress;
        public QuestRoute Route;
    }

    public static class QuestGoalRegistry
    {
        static readonly Dictionary<QuestGoalType, QuestGoalHandler> Handlers = new Dictionary<QuestGoalType, QuestGoalHandler>();

        static QuestGoalRegistry()
        {
            Register(QuestGoalType.KillEnemies, s => s.Profile.TotalKills);
            Register(QuestGoalType.EquipAnyGear, s => Math.Max(s.SessionEquipChanges,
                Math.Max(s.Battle.EquippedSlotCount - 1, s.Profile.UnlockedCodexKeys.Count - 1)));
            Register(QuestGoalType.CraftFromFurnace, s => Math.Max(s.Battle.TotalDrops, s.Profile.TotalCrafts));
            Register(QuestGoalType.SalvageGear, s => s.Profile.TotalSalvages);
            Register(QuestGoalType.ClearStage, s => s.Profile.HighestStageCleared);
            Register(QuestGoalType.ReachPower, s => s.Battle.Stats.TotalPower);
            Register(QuestGoalType.EnableAutoBattle, s => s.GetEnabledAutoModuleCount());

            Register(QuestGoalType.UpgradeForgeLevel, s => s.Profile.ForgeLevel,
                new QuestRoute(FeatureId.Furnace, 4));
            Register(QuestGoalType.EnhanceAnySlot, s => s.Profile.TotalEnhances,
                new QuestRoute(FeatureId.MartialHall, 13, 0));
            Register(QuestGoalType.StudyTalent, s => SumArray(s.Profile.TalentNodeLevels),
                new QuestRoute(FeatureId.MartialHall, 3, 1));
            Register(QuestGoalType.UpgradeRuneTotal, s => SumArrayMinusOne(s.Profile.RuneLevels) + Math.Max(0, s.Profile.TotalSkillDraws),
                new QuestRoute(FeatureId.MartialHall, 3, 2));
            Register(QuestGoalType.AllocateBlessing, s => s.GetSpentBlessingPoints(),
                new QuestRoute(FeatureId.MartialHall, 3, 1));
            Register(QuestGoalType.RealmBreakthrough, s => s.Profile.RealmLevel,
                new QuestRoute(FeatureId.Realm, 6));
            Register(QuestGoalType.ClaimShopGift, s =>
            {
                int fallback = CountBits(s.Profile.DailyFreeShopClaimedMask) + SumArray(s.Profile.DailyShopBought);
                return Math.Max(s.Profile.TotalShopClaims, fallback);
            }, new QuestRoute(FeatureId.Shop, 7, 0));
            Register(QuestGoalType.ClearDungeon, s =>
            {
                int fallback = Math.Max(0, 2 - s.Profile.DailyDungeonLeft[0])
                             + Math.Max(0, 2 - s.Profile.DailyDungeonLeft[1])
                             + Math.Max(0, s.Profile.EndlessTowerFloor);
                return Math.Max(s.Profile.TotalDungeonRuns, fallback);
            }, new QuestRoute(FeatureId.Dungeon, 5, 0));
            Register(QuestGoalType.ExploreCavern, s =>
            {
                var p = s.Profile;
                int fallback = Math.Max(0, (p.CavernLevel - 1) * 3 + p.CavernExp);
                for (int i = 0; i < p.CrystalQueueRarity.Length; i++)
                    if (p.CrystalQueueRarity[i] > 0) fallback = Math.Max(fallback, 1);
                for (int i = 0; i < p.ResonatedCrystalTier.Length; i++)
                    if (p.ResonatedCrystalTier[i] > 0) fallback = Math.Max(fallback, 1);
                return Math.Max(p.TotalCavernExplores, fallback);
            }, new QuestRoute(FeatureId.Dungeon, 5, 1));
            Register(QuestGoalType.SummonSpirit, s =>
            {
                var p = s.Profile;
                int fallback = Math.Max(0, p.OwnedSpiritIds.Count - (p.StarterSpiritGifted ? 1 : 0))
                             + Math.Max(0, p.SpiritPityCounter);
                return Math.Max(p.TotalSpiritSummons, fallback);
            }, new QuestRoute(FeatureId.SpiritCabinet, 2, 2));
            Register(QuestGoalType.UpgradeSpirit, s =>
            {
                int sum = 0;
                var list = s.Profile.OwnedSpiritLevels;
                for (int i = 0; i < list.Count; i++)
                    sum += Math.Max(0, list[i] - 1);
                return sum;
            }, new QuestRoute(FeatureId.SpiritCabinet, 2, 1));
            Register(QuestGoalType.SectSignIn, s => Math.Max(s.Profile.SignInDaysClaimed, s.Profile.SignedInToday ? 1 : 0),
                new QuestRoute(FeatureId.SectHall, 1, 0));
            Register(QuestGoalType.ArenaChallenge, s =>
            {
                var p = s.Profile;
                int fallback = Math.Max(0, 5 - p.DailyDungeonLeft[3]) + (p.ArenaScore != 1000 ? 1 : 0);
                return Math.Max(p.TotalArenaBattles, fallback);
            }, new QuestRoute(FeatureId.Arena, 10, 0));
            Register(QuestGoalType.DemonTrial, s =>
            {
                var p = s.Profile;
                int fallback = Math.Max(p.GuildBossBestDamage > 0 ? 1 : 0, Math.Max(0, 2 - p.DailyGuildBossLeft));
                return Math.Max(p.GetExtInt("total_demon_trials", 0), fallback);
            }, new QuestRoute(FeatureId.Dungeon, 5, 0));
            Register(QuestGoalType.GuildDonate, s =>
            {
                var p = s.Profile;
                int fallback = Math.Max(p.GuildBossBestDamage > 0 ? 1 : 0, Math.Max(0, 2 - p.DailyGuildBossLeft));
                return Math.Max(p.GetExtInt("total_demon_trials", 0), fallback);
            }, new QuestRoute(FeatureId.Dungeon, 5, 0));
            Register(QuestGoalType.GuildTech, s => SumArray(s.Profile.TalentNodeLevels),
                new QuestRoute(FeatureId.MartialHall, 3, 1));
            Register(QuestGoalType.UseHeroSkill, s =>
            {
                var p = s.Profile;
                int skillUp = 0;
                for (int i = 0; i < p.OwnedSkillLevels.Length; i++)
                    skillUp += Math.Max(0, p.OwnedSkillLevels[i] - 1);
                for (int i = 0; i < p.SkillLevels.Length; i++)
                    skillUp += Math.Max(0, p.SkillLevels[i] - 1);
                int runeUp = SumArrayMinusOne(p.RuneLevels);
                int tracked = p.GetExtInt("total_hero_skill_ops", 0);
                return Math.Max(tracked, skillUp + runeUp);
            }, new QuestRoute(FeatureId.MartialHall, 3, 0));
        }

        public static void Register(QuestGoalType goalType, Func<GameSession, int> reader, QuestRoute route = default)
        {
            Handlers[goalType] = new QuestGoalHandler
            {
                GoalType = goalType,
                ReadProgress = reader,
                Route = route
            };
        }

        public static bool HasHandler(QuestGoalType goalType) => Handlers.ContainsKey(goalType);

        public static int ReadCumulativeProgress(GameSession session, QuestGoalType goalType)
        {
            if (session == null) return 0;
            return Handlers.TryGetValue(goalType, out var h) && h.ReadProgress != null
                ? h.ReadProgress(session)
                : session.Profile.CurrentQuestProgress;
        }

        public static bool TryGetRoute(QuestGoalType goalType, out QuestRoute route)
        {
            if (Handlers.TryGetValue(goalType, out var h) && h.Route.HasRoute)
            {
                route = h.Route;
                return true;
            }
            route = default;
            return false;
        }

        static int SumArray(int[] arr)
        {
            if (arr == null) return 0;
            int sum = 0;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] > 0) sum += arr[i];
            return sum;
        }

        static int SumArrayMinusOne(int[] arr)
        {
            if (arr == null) return 0;
            int sum = 0;
            for (int i = 0; i < arr.Length; i++)
                sum += Math.Max(0, arr[i] - 1);
            return sum;
        }

        static int CountBits(int mask)
        {
            int c = 0;
            uint v = (uint)mask;
            while (v != 0) { c += (int)(v & 1u); v >>= 1; }
            return c;
        }
    }
}
