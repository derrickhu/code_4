using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// Sprint 2 + Sprint 3（v1.0.36）确定性全链路回归单测：
    /// 1. 手绘新资源 ic_encounter_pig.png / ic_battlepass_seal.png 实盘存在校验；
    /// 2. 微创新 #3【双灵合击羁绊】：4 组跨阶羁绊顺序无关匹配、StatAggregator 真实涨战、战斗内 13.5s 周期触发 SpiritBondCombo 实伤；
    /// 3. 微创新 #1【墨火奇遇】：招财金猪 5 连拍 + 观影双倍 / 剑仙传功 3 选 1 + 10 分钟 +20% 攻击 Buff 到期自动还原 + 观影全收 / 古剑冢 3 连拔剑；
    /// 4. 14 日循环【IAA 侠客战令 · 墨韵令】：经验升级、观影 3 次全季解锁 3× 尊享线、一键全领、14 日换季自动重置；
    /// 5. 全服 Top-30 天榜排序与周末镇魔杯领奖校验；
    /// 6. 微信「我的小程序」scene=1104/1089 每日回访礼与高品神装每日 3 次炫耀分享礼。
    /// </summary>
    public sealed class Sprint2And3SystemsTests
    {
        [Test]
        public void NewHandPaintedIcons_ExistOnDisk()
        {
            string uiDir = Path.Combine(Application.dataPath, "Resources", "Art", "UI");
            Assert.IsTrue(File.Exists(Path.Combine(uiDir, "ic_encounter_pig.png")), "缺失 ic_encounter_pig.png");
            Assert.IsTrue(File.Exists(Path.Combine(uiDir, "ic_battlepass_seal.png")), "缺失 ic_battlepass_seal.png");
            Assert.Greater(new FileInfo(Path.Combine(uiDir, "ic_encounter_pig.png")).Length, 5_000);
            Assert.Greater(new FileInfo(Path.Combine(uiDir, "ic_battlepass_seal.png")).Length, 5_000);
        }

        [Test]
        public void SpiritBonds_MatchOrderIndependently_IncreasePower_AndFireLiveComboInBattle()
        {
            Assert.AreEqual(4, GameSession.SpiritBonds.Length);
            Assert.IsNotNull(GameSession.FindActiveSpiritBond(0, 1));
            Assert.IsNotNull(GameSession.FindActiveSpiritBond(1, 0));
            Assert.IsNull(GameSession.FindActiveSpiritBond(0, 2));

            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);
            session.Profile.OwnedSpiritIds.Clear();
            session.Profile.OwnedSpiritStars.Clear();
            session.Profile.OwnedSpiritShards.Clear();
            session.Profile.OwnedSpiritLevels.Clear();
            for (int sid = 0; sid <= 2; sid++)
            {
                session.Profile.OwnedSpiritIds.Add(sid);
                session.Profile.OwnedSpiritStars.Add(1);
                session.Profile.OwnedSpiritShards.Add(0);
                session.Profile.OwnedSpiritLevels.Add(1);
            }

            // 上阵 0 + 2（无羁绊）vs 上阵 0 + 1（霜龟玄守：攻击+6% 生命+10%）
            session.EquipSpirit(0, 0);
            session.EquipSpirit(1, 2);
            Assert.IsNull(session.ActiveSpiritBond);
            int powerWithoutBond = session.Battle.Stats.TotalPower;

            session.EquipSpirit(1, 1);
            Assert.IsNotNull(session.ActiveSpiritBond);
            Assert.AreEqual("霜龟玄守", session.ActiveSpiritBond.Name);
            int powerWithBond = session.Battle.Stats.TotalPower;
            Assert.Greater(powerWithBond, powerWithoutBond, "激活双灵合击羁绊后总战力应真实提升");

            // 推进实战 16 秒，确认 SpiritBondCombo 实机自动释放且推送 BattleEventType.SpiritBondCombo
            bool sawComboEvent = false;
            for (int i = 0; i < 320; i++)
            {
                session.Tick(0.05f);
                var evs = session.Battle.Events;
                for (int k = 0; k < evs.Count; k++)
                    if (evs[k].Type == BattleEventType.SpiritBondCombo) sawComboEvent = true;
            }

            Assert.GreaterOrEqual(session.Battle.TotalSpiritBondCombos, 1, "上阵羁绊双灵后 16s 内应至少触发 1 次双灵合击技");
            Assert.IsTrue(sawComboEvent, "应发出 BattleEventType.SpiritBondCombo 演出事件");
        }

        [Test]
        public void InkEncounter_GoldenLootPig_FiveTapsAndAdDouble_WorkDeterministically()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);
            session.DebugTriggerEncounter(InkEncounterKind.GoldenLootPig);

            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int goldBefore = session.GetCurrency(CurrencyType.Gold);
            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            int bpBefore = session.BattlePassXp;

            for (int tap = 1; tap <= 5; tap++)
            {
                Assert.IsTrue(session.TryTapEncounterPig(out int g, out int d, out int sb, out bool done));
                Assert.Greater(g, 0);
                Assert.Greater(d, 0);
                Assert.AreEqual(tap == 5, done);
                if (tap == 5) Assert.AreEqual(15, sb);
            }
            Assert.IsFalse(session.TryTapEncounterPig(out _, out _, out _, out _), "5 拍完成后不可再重复拍");
            Assert.AreEqual(soulBefore + 15, session.GetCurrency(CurrencyType.SoulStone));
            Assert.Greater(session.GetCurrency(CurrencyType.Gold), goldBefore);
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore);
            Assert.AreEqual(bpBefore + 15, session.BattlePassXp, "完成奇遇应赠送 +15 战令经验");

            Assert.IsTrue(session.TryClaimPigDoubleByAd(out int eg, out int ed, out int es));
            Assert.Greater(eg, 0);
            Assert.Greater(ed, 0);
            Assert.AreEqual(20, es);
            Assert.IsFalse(session.TryClaimPigDoubleByAd(out _, out _, out _), "同一次金猪不可重复观影双倍");
        }

        [Test]
        public void InkEncounter_SwordImmortal_AtkBuffRaisesPowerAndExpiresCleanly()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);
            int atkBefore = session.Battle.Stats.Attack;

            session.DebugTriggerEncounter(InkEncounterKind.SwordImmortal);
            Assert.IsTrue(session.TryClaimImmortalPick(1, out _));
            Assert.IsTrue(session.HasEncounterAtkBuff);
            Assert.Greater(session.Battle.Stats.Attack, atkBefore, "剑意淬体 10 分钟 Buff 应真实提高攻击力");
            Assert.IsFalse(session.TryClaimImmortalPick(0, out _), "3 选 1 领完后不可重复选");

            // 快进 605 秒，确认 Buff 自动到期且攻击还原
            clock.AdvanceSeconds(605);
            session.Tick(0.05f);
            Assert.IsFalse(session.HasEncounterAtkBuff);
            Assert.AreEqual(atkBefore, session.Battle.Stats.Attack, "Buff 到期后攻击应精确还原");

            // 再测观影三项全收
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            session.DebugTriggerEncounter(InkEncounterKind.SwordImmortal);
            Assert.IsTrue(session.TryClaimImmortalAllByAd(out _));
            Assert.AreEqual(soulBefore + 25, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(jadeBefore + 60, session.GetCurrency(CurrencyType.Jade));
            Assert.IsTrue(session.HasEncounterAtkBuff);
        }

        [Test]
        public void InkEncounter_AncientSwordTomb_ThreeSequentialPulls_GrantGearAndTicket()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);
            session.AddCurrency(CurrencyType.ArcaneDust, 200);
            int ticketBefore = session.GetCurrency(CurrencyType.SummonTicket);

            session.DebugTriggerEncounter(InkEncounterKind.AncientSwordTomb);
            // 不可跳过第 1 剑直接拔第 2 剑
            Assert.IsFalse(session.TryPullAncientTombSword(1, out _, out _));

            Assert.IsTrue(session.TryPullAncientTombSword(0, out var eq0, out _));
            Assert.IsNotNull(eq0);
            Assert.IsTrue(session.TryPullAncientTombSword(1, out var eq1, out _));
            Assert.IsNotNull(eq1);
            Assert.IsTrue(session.TryPullAncientTombSword(2, out var eq2, out _));
            Assert.IsNotNull(eq2);
            Assert.AreEqual(ticketBefore + 1, session.GetCurrency(CurrencyType.SummonTicket), "第 3 剑圣剑应额外赠送 1 张唤灵符");
            Assert.IsFalse(session.TryPullAncientTombSword(2, out _, out _));
        }

        [Test]
        public void BattlePass_14DayIaaCycle_UnlockPremium_ClaimAll_AndSeasonRollover()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);

            Assert.AreEqual(1, session.BattlePassSeasonIndex);
            Assert.AreEqual(1, session.BattlePassLevel);
            Assert.IsFalse(session.IsBattlePassPremiumUnlocked);
            Assert.IsTrue(session.CanClaimBattlePassTier(1, false), "Lv.1 免费线开局即可领");
            Assert.IsFalse(session.CanClaimBattlePassTier(1, true), "未观影 3 次前尊享线锁定");

            // 推进 300 经验（至 Lv.4）并观看 3 次广告（每次再赠 +30 经验 -> 390 经验）
            session.AddBattlePassXp(300);
            Assert.IsTrue(session.TryWatchBattlePassPremiumAd(out bool done1)); Assert.IsFalse(done1);
            Assert.IsTrue(session.TryWatchBattlePassPremiumAd(out bool done2)); Assert.IsFalse(done2);
            Assert.IsTrue(session.TryWatchBattlePassPremiumAd(out bool done3)); Assert.IsTrue(done3);
            Assert.IsTrue(session.IsBattlePassPremiumUnlocked);
            Assert.IsFalse(session.TryWatchBattlePassPremiumAd(out _), "解锁后不可重复看激活广告");

            // 一键全领 Lv.1..4 双轨共 8 项奖励
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.TryClaimAllBattlePassRewards(out int cnt));
            Assert.AreEqual(8, cnt);
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soulBefore);
            Assert.IsFalse(session.HasAnyBattlePassReward());

            // 推进 14 天进入第 2 季，确认战令自动清空重置为新赛季
            clock.AdvanceDays(14);
            session.EnsureBattlePassSeasonSynced();
            Assert.AreEqual(2, session.BattlePassSeasonIndex);
            Assert.AreEqual(0, session.BattlePassXp);
            Assert.IsFalse(session.IsBattlePassPremiumUnlocked);
            Assert.IsTrue(session.CanClaimBattlePassTier(1, false));
        }

        [Test]
        public void LeaderboardAndWeekendDemonCup_SortCorrectly_AndGateReward()
        {
            // 2026-12-12 12:00 UTC+8 is Saturday
            long satUtc = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeSeconds();
            var clock = new ManualSimClock(satUtc);
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);

            Assert.IsTrue(session.IsWeekendDemonCupActive, "周六应自动开启周末镇魔杯");
            Assert.IsFalse(session.CanClaimWeekendCupReward, "未打出镇魔试炼伤害前不可领杯赛奖");

            session.Profile.GuildBossBestDamage = 125_000;
            Assert.IsTrue(session.CanClaimWeekendCupReward);
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.TryClaimWeekendCupReward(out _));
            Assert.AreEqual(soulBefore + 40, session.GetCurrency(CurrencyType.SoulStone));
            Assert.IsFalse(session.TryClaimWeekendCupReward(out _), "同周不可重复领奖");

            // 验证 Top-30 排行榜降序排布
            session.SetCloudLeaderboard(0, new List<LeaderboardEntry>
            {
                new LeaderboardEntry { Rank = 1, Name = "真人甲", Title = "筑基", Power = 999999, Stage = 10, DemonDamage = 300000, IsRealPlayer = true },
                new LeaderboardEntry { Rank = 2, Name = "真人乙", Title = "炼气", Power = 50000, Stage = 5, DemonDamage = 90000, IsRealPlayer = true },
            }, 0, true);
            var list = session.GetLeaderboardEntries(0, out int myRank, out int realCnt);
            Assert.GreaterOrEqual(list.Count, 10);
            Assert.AreEqual(2, realCnt);
            Assert.Greater(myRank, 0);
            for (int i = 1; i < list.Count; i++)
                Assert.GreaterOrEqual(list[i - 1].Power, list[i].Power, "战力天榜应严格降序排列");
        }

        [Test]
        public void WeChatRevisitAndGearShare_EnforceSceneAndDailyCaps()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202636);

            // 非回访场景不可领
            Assert.IsFalse(session.CanClaimWeChatRevisitBonus);
            Assert.IsFalse(session.TryClaimWeChatRevisitBonus(out _));

            // scene=1104（我的小程序）触发可领，每天限 1 次
            session.NotifyWeChatLaunchScene(1104);
            Assert.IsTrue(session.CanClaimWeChatRevisitBonus);
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            Assert.IsTrue(session.TryClaimWeChatRevisitBonus(out _));
            Assert.AreEqual(soulBefore + 50, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(jadeBefore + 40, session.GetCurrency(CurrencyType.Jade));
            Assert.IsFalse(session.TryClaimWeChatRevisitBonus(out _));

            // 高品神装炫耀分享每日限领 3 次
            for (int i = 0; i < 3; i++)
                Assert.IsTrue(session.TryClaimGearShareReward("太古墨火巨剑", out int sg, out int jg, out _) && sg == 20 && jg == 15);
            Assert.AreEqual(0, session.DailyGearShareLeft);
            Assert.IsFalse(session.TryClaimGearShareReward("太古墨火巨剑", out _, out _, out _));

            // 跨日重置后恢复可领
            clock.AdvanceDays(1);
            session.Tick(0.05f);
            Assert.AreEqual(3, session.DailyGearShareLeft);
            Assert.IsTrue(session.CanClaimWeChatRevisitBonus);
        }
    }
}
