using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShadowForge.Sim;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.33 打假清零 + 轻度减负全链路回归测试：
    /// 1. 演武场云端真人镜像 + 诚实标注【宗师幻影】补位 + 真 1v1 实机擂台战结算；
    /// 2. 聚灵宝殿离线产率单一真源（CalculateHourlyRates 与实际 3600s Calculate 零误差）；
    /// 3. 成就 #3（魂晶施法累计消耗 100 魂晶）真实可达可领；
    /// 4. 七日冲刺按创号真实自然日逐日解锁；
    /// 5. 灵脉洞穴【一键掘磨共鸣】+ 妖窟秘境 4 座无重复 PVE 副本 + 【一键全扫】不误耗秘境令；
    /// 6. 术语统一（零旧词「强化石/灵尘宝箱/红晶灵尘」）与零过期「永久 2× 倍速」误导文案。
    /// </summary>
    public sealed class AntiFakeAndLightCoreTests
    {
        [Test]
        public void Arena_OfflineFallbackExplicitlyLabeledPhantom_AndCloudRealMirrorsBracketHonestly()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3301);

            // 1. 离线/无云端真人时：3 位对手全部诚实标注【宗师幻影】，绝不假冒真人
            var offlineRivals = session.GetArenaRivals();
            Assert.AreEqual(3, offlineRivals.Length);
            for (int i = 0; i < offlineRivals.Length; i++)
            {
                Assert.IsFalse(offlineRivals[i].IsRealPlayer, $"Offline rival #{i} must not claim IsRealPlayer");
                Assert.IsTrue(offlineRivals[i].Title.Contains("宗师幻影"), $"Offline rival #{i} must transparently state 宗师幻影");
            }

            // 2. 注入 2 位来自云端的真实玩家异步镜像：按战力比精准落位，空余 1 位由【宗师幻影】补齐
            int myPwr = Math.Max(1200, session.Battle.Stats.TotalPower);
            session.SetCloudArenaRivals(new List<GameSession.ArenaRivalDef>
            {
                new GameSession.ArenaRivalDef
                {
                    MirrorId = "real_low",
                    Name = "沧澜剑·039F",
                    Title = "炼气初阶 · 狂刃",
                    Power = (int)(myPwr * 0.80f),
                    Rank = 110,
                    SpecIndex = 0,
                    IsRealPlayer = true,
                },
                new GameSession.ArenaRivalDef
                {
                    MirrorId = "real_high",
                    Name = "玄霄客·6525",
                    Title = "筑基初阶 · 霸体",
                    Power = (int)(myPwr * 2.50f),
                    Rank = 35,
                    SpecIndex = 2,
                    IsRealPlayer = true,
                },
            });

            var mixed = session.GetArenaRivals();
            Assert.IsTrue(mixed[0].IsRealPlayer && mixed[0].Name == "沧澜剑·039F", "Lower-power real player should take slot 0");
            Assert.IsFalse(mixed[1].IsRealPlayer, "Unfilled middle bracket must honestly fall back to 宗师幻影");
            Assert.IsTrue(mixed[1].Title.Contains("宗师幻影"));
            Assert.IsTrue(mixed[2].IsRealPlayer && mixed[2].Name == "玄霄客·6525", "High-power real player should take slot 2");
        }

        [Test]
        public void Arena_TryEnterArenaRivalBattle_RunsReal1v1LiveCombatAndSettlesRewards()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3302);
            session.Battle.DebugEquipFullSet(3);
            session.Profile.DailyDungeonLeft[3] = 5;

            int myPwr = session.Battle.Stats.TotalPower;
            session.SetCloudArenaRivals(new List<GameSession.ArenaRivalDef>
            {
                new GameSession.ArenaRivalDef
                {
                    MirrorId = "real_duel",
                    Name = "沧澜剑·039F",
                    Title = "筑基初阶 · 狂刃",
                    Power = Math.Max(1000, (int)(myPwr * 0.65f)),
                    Rank = Math.Max(1, session.Profile.ArenaRank - 8),
                    SpecIndex = 0,
                    IsRealPlayer = true,
                }
            });

            int rankBefore = session.Profile.ArenaRank;
            int honorBefore = session.Profile.ArenaHonor;
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);

            Assert.IsTrue(session.TryEnterArenaRivalBattle(0, out string err), err);
            Assert.AreEqual(BattleMode.DungeonArena, session.Battle.Mode);
            Assert.IsTrue(session.Battle.ArenaDuelActive);
            Assert.AreEqual("沧澜剑·039F", session.Battle.ArenaDuelRivalName);
            Assert.IsTrue(session.Battle.ArenaDuelIsRealPlayer);
            Assert.AreEqual(1, session.Battle.Enemies.Count);
            Assert.AreEqual("沧澜剑·039F", session.Battle.Enemies[0].Name);

            // 实机推进 1v1 战斗直至决出胜负进入结算态
            for (int step = 0; step < 900 && session.Battle.Phase != BattlePhase.DungeonResult; step++)
                session.Tick(0.05f);

            Assert.AreEqual(BattlePhase.DungeonResult, session.Battle.Phase, "1v1 Arena duel must reach DungeonResult");
            Assert.IsNotNull(session.LastDungeonSettlement);
            Assert.IsTrue(session.LastDungeonSettlement.IsArenaDuel);
            Assert.AreEqual("沧澜剑·039F", session.LastDungeonSettlement.RivalName);
            Assert.IsTrue(session.LastDungeonSettlement.Victory, "Stronger hero should win live 1v1 Arena duel");
            Assert.Less(session.Profile.ArenaRank, rankBefore, "Winning real 1v1 Arena duel must improve rank");
            Assert.Greater(session.Profile.ArenaHonor, honorBefore);
            Assert.GreaterOrEqual(session.GetCurrency(CurrencyType.Jade), jadeBefore + 25);
            Assert.GreaterOrEqual(session.GetCurrency(CurrencyType.SoulStone), soulBefore + 5);
            Assert.IsTrue(session.LastDungeonSettlement.Rewards.Exists(r => r.Label == "演武荣誉" && r.Amount > 0));
            Assert.IsTrue(session.LastDungeonSettlement.Rewards.Exists(r => r.Label == "灵玉" && r.Amount == 25));
            Assert.IsTrue(session.LastDungeonSettlement.Rewards.Exists(r => r.Label == "魂晶" && r.Amount == 5));
        }

        [Test]
        public void OfflineRates_SingleSourceOfTruthMatchesActualOneHourSettlement()
        {
            long baseUtc = 1_760_000_000L;
            int[] stages = { 1, 5, 14 };
            int[] realms = { 0, 6, 12 };
            int[] ads = { 0, 30 };

            foreach (int st in stages)
            foreach (int rl in realms)
            foreach (int ad in ads)
            {
                var save = SaveData.CreateFresh(baseUtc, 20261209);
                save.StageIndex = st;
                save.RealmLevel = rl;
                save.TotalAdWatches = ad;
                save.LastSaveUtcSec = baseUtc;

                OfflineRewardCalc.CalculateHourlyRates(save, out int gHr, out int dHr, out int sHr, out int eHr);
                var actual = OfflineRewardCalc.Calculate(save, baseUtc + 3600);

                Assert.AreEqual(actual.Gold, gHr, $"Gold/hr mismatch at st={st}, rl={rl}, ad={ad}");
                Assert.AreEqual(actual.ArcaneDust, dHr, $"Dust/hr mismatch at st={st}, rl={rl}, ad={ad}");
                Assert.AreEqual(actual.SoulStone, sHr, $"Soul/hr mismatch at st={st}, rl={rl}, ad={ad}");
                Assert.AreEqual(actual.HeroExp, eHr, $"Exp/hr mismatch at st={st}, rl={rl}, ad={ad}");
            }
        }

        [Test]
        public void Achievement3_SoulSpentProgressesViaRealSkillCastingAndIsClaimable()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3303);
            Assert.AreEqual("soul_spent", SkillAndTalentConfig.Achievements[3].Metric);

            session.AddCurrency(CurrencyType.SoulStone, 200);
            session.Profile.ForgeLevel = 8;
            session.Battle.SetForgeLevel(8);
            session.Battle.DebugEquipFullSet(2);
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(5, out _));

            // 实机主线放技能消耗魂晶直到 >= 100 枚
            for (int i = 0; i < 600 && session.GetAchievementProgress(3) < 100; i++)
                session.Tick(0.1f);

            Assert.GreaterOrEqual(session.GetAchievementProgress(3), 100, "Real skill soul spending must advance Achievement #3");
            Assert.IsTrue(session.CanClaimAchievement(3));
            int jade0 = session.GetCurrency(CurrencyType.Jade);
            Assert.IsTrue(session.TryClaimAchievement(3));
            Assert.AreEqual(jade0 + SkillAndTalentConfig.Achievements[3].RewardJade, session.GetCurrency(CurrencyType.Jade));
        }

        [Test]
        public void SevenDay_EnforcesHonestCalendarDayGating()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3304);

            // 即使首日已通关第 10 关，第 2 日（Id=2）目标在首日仍必须锁定，次日跨天后才可领！
            session.Profile.TotalKills = 100;
            session.Profile.HighestStageCleared = 10;
            Assert.AreEqual(1, session.GetAccountAgeDay());
            Assert.IsTrue(session.IsSevenDayDayUnlocked(0));
            Assert.IsTrue(session.CanClaimSevenDay(0));
            Assert.IsFalse(session.IsSevenDayDayUnlocked(2), "Day 2 task must be locked on Day 1");
            Assert.IsFalse(session.CanClaimSevenDay(2), "Day 2 task must not be claimable on Day 1");
            Assert.IsFalse(session.TryClaimSevenDay(2));

            clock.AdvanceSeconds(86400);
            Assert.AreEqual(2, session.GetAccountAgeDay());
            Assert.IsTrue(session.IsSevenDayDayUnlocked(2), "Day 2 task must unlock on Day 2");
            Assert.IsTrue(session.CanClaimSevenDay(2));
            Assert.IsTrue(session.TryClaimSevenDay(2));
        }

        [Test]
        public void LightCore_OneKeyCavernHarvestAndSweepAllClearedPveDungeons()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3305);
            session.Profile.CavernStamina = 30;

            // 1. 灵脉洞穴一键掘磨共鸣
            Assert.IsTrue(session.TryOneKeyCavernHarvest(
                out int expCnt, out int polCnt, out int upCnt, out int dustAdd, out int goldAdd, out int pwrDelta));
            Assert.GreaterOrEqual(expCnt, 1);
            Assert.GreaterOrEqual(polCnt, 1);
            Assert.GreaterOrEqual(upCnt, 1);
            Assert.Greater(dustAdd, 0);
            Assert.Greater(pwrDelta, 0, "One-key cavern harvest must visibly increase TotalPower");

            // 2. 妖窟秘境 4 座无重复 PVE 副本 + 一键全扫（绝不误耗秘境令）
            Assert.AreEqual(new[] { 0, 1, 2, 4 }, GameSession.PveDungeonIndices);
            session.Profile.DungeonClearedTier[0] = 1;
            session.Profile.DungeonClearedTier[1] = 1;
            session.Profile.SetExtInt("demon_trial_cleared_tier", 1, monotonicMax: true);
            session.Profile.DailyDungeonLeft[0] = 2;
            session.Profile.DailyDungeonLeft[1] = 2;
            session.Profile.DailyGuildBossLeft = 2;
            session.AddCurrency(CurrencyType.DungeonTicket, 5);
            int ticketsBefore = session.GetCurrency(CurrencyType.DungeonTicket);

            Assert.AreEqual(6, session.GetSweepableFreeDungeonCount());
            Assert.IsTrue(session.TrySweepAllClearedDungeons(out int totalSweeps, out string sum));
            Assert.AreEqual(6, totalSweeps);
            Assert.IsTrue(sum.Contains("红晶矿洞") && sum.Contains("妖王悬赏") && sum.Contains("镇魔试炼"));
            Assert.AreEqual(0, session.GetSweepableFreeDungeonCount());
            Assert.AreEqual(ticketsBefore, session.GetCurrency(CurrencyType.DungeonTicket), "One-key free sweep must NEVER burn DungeonTickets");
        }

        [Test]
        public void TerminologyAndGuides_ZeroStaleLiesOrLegacyCurrencyNames()
        {
            foreach (var offer in SkillAndTalentConfig.DailyShopOffers)
            {
                Assert.IsFalse(offer.Name.Contains("强化石"), $"Stale term in shop: {offer.Name}");
                Assert.IsFalse(offer.Name.Contains("灵尘"), $"Stale term in shop: {offer.Name}");
            }
            foreach (var offer in GameSession.ArenaShopOffers)
            {
                Assert.IsFalse(offer.Name.Contains("灵尘"), $"Stale term in arena shop: {offer.Name}");
            }

            foreach (GuideTopic topic in Enum.GetValues(typeof(GuideTopic)))
            {
                GameSession.GetGuideOnboardingInfo(topic, out _, out string pitch, out _, out string detail);
                Assert.IsFalse(detail.Contains("永久激活 2.0"), $"Stale 2x speed lie in {topic}");
                Assert.IsFalse(detail.Contains("永久解锁 2×"), $"Stale 2x speed lie in {topic}");
                Assert.IsFalse(pitch.Contains("五大专属秘境"), $"Stale 5-dungeon pitch in {topic}");
            }
        }
    }
}
