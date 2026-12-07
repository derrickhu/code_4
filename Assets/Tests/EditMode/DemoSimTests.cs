using NUnit.Framework;
using ShadowForge.Sim;

namespace ShadowForge.Tests
{
    public sealed class DemoSimTests
    {
        [TestCase(0,0)]
        [TestCase(0,1)]
        [TestCase(0,2)]
        [TestCase(3,0)]
        [TestCase(3,1)]
        [TestCase(3,2)]
        public void ComboStrike_AdvertisedContactMatchesSimImpact(int tier, int combo)
        {
            const float dt = 1f / 120f;
            var sim = new BattleSim(42);
            sim.DebugEquipFullSet(tier);
            sim.AutoEquipBetter = true;
            sim.AutoSalvageWorse = true;
            int start = -1;
            float delay = 0f;
            for (int tick = 0; tick < 7200; tick++)
            {
                sim.Tick(dt);
                foreach (var ev in sim.Events)
                {
                    if (ev.IntParam != combo) continue;
                    if (ev.Type == BattleEventType.HeroAttack)
                    {
                        start = tick;
                        delay = ev.FloatParam;
                        Assert.Greater(delay, 0f);
                    }
                    else if (ev.Type == BattleEventType.HeroStrikeImpact && start >= 0)
                    {
                        Assert.That((tick - start) * dt, Is.EqualTo(delay).Within(dt + 0.0001f));
                        return;
                    }
                }
            }
            Assert.Fail($"未观察到第 {combo+1} 剑的起手和命中事件");
        }

        [Test]
        public void FullSetT0ToT5_PowerStrictlyIncreasesAndVisualArtKeysValid()
        {
            var sim = new BattleSim(42);
            int prevPower = 0;

            for (int t = 0; t <= 5; t++)
            {
                sim.DebugEquipFullSet(t);
                Assert.Greater(sim.Stats.TotalPower, prevPower, $"Tier {t} power should exceed previous tier");
                prevPower = sim.Stats.TotalPower;

                // 武器和胸甲每阶必有可视贴图键
                Assert.IsNotEmpty(sim.Equipped[(int)EquipSlot.Weapon].ArtKey);
                Assert.IsNotEmpty(sim.Equipped[(int)EquipSlot.Chest].ArtKey);
                if (t >= 1)
                {
                    Assert.IsNotNull(sim.Equipped[(int)EquipSlot.Helmet]);
                    Assert.IsNotNull(sim.Equipped[(int)EquipSlot.Shoulder]);
                }
                if (t >= 4)
                {
                    Assert.IsNotNull(sim.Equipped[(int)EquipSlot.Wing]);
                    Assert.IsNotEmpty(sim.Equipped[(int)EquipSlot.Wing].ArtKey);
                }
            }
        }

        [Test]
        public void AutoGrindFiveMinutes_ProducesDropsUpgradesForgeAndClearsBoss()
        {
            var sim = new BattleSim(2026);
            sim.AutoEquipBetter = true;
            sim.AutoSalvageWorse = true;
            sim.AutoChallengeBoss = true;
            sim.SpeedScale = 2.0f;

            int bossClears = 0;
            int equipChanges = 0;

            // 模拟 180 秒（3 分钟 2x 速 = 6 分钟游戏内挂机刷宝时间，辅以每 15 秒一次魂晶主动召唤）
            for (int step = 0; step < 3600; step++)
            {
                sim.Tick(0.05f);
                if (step > 0 && step % 300 == 0)
                    sim.CraftLootFromFurnace();
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Type == BattleEventType.EquipChanged) equipChanges++;
                    if (ev.Type == BattleEventType.StageAdvanced) bossClears++;
                }
                if (sim.ArcaneDust >= SimBalance.ForgeUpgradeCost(sim.ForgeLevel) && sim.ForgeLevel < 10)
                    sim.TryUpgradeForge();
            }

            Assert.Greater(sim.TotalKills, 30, "Should kill dozens of monsters in auto grind");
            Assert.GreaterOrEqual(sim.TotalDrops, 14, "Real-clock 3-phase pacing + rhythmic Soul Crystal pulls should yield healthy drops without spam");
            Assert.LessOrEqual(sim.TotalDrops, 38, "Drops must stay anti-spam paced even at 2x combat speed");
            Assert.GreaterOrEqual(equipChanges, 6, "Should equip multiple upgrades automatically");
            Assert.GreaterOrEqual(sim.ForgeLevel, 2, "Forge should upgrade smoothly from salvaged dust");
            Assert.GreaterOrEqual(bossClears, 1, "Hero should clear at least Stage 1 Boss");
        }

        [Test]
        public void BossFight_TelegraphSlamTriggersHeartbeatAndLifestealRecovers()
        {
            var sim = new BattleSim(99);
            sim.DebugEquipFullSet(3); // T3 紫装打第 1 关 Boss
            sim.TriggerBossFight();

            bool sawTelegraph = false;
            bool sawSlam = false;
            bool sawHeal = false;
            bool bossKilled = false;

            for (int step = 0; step < 1200; step++)
            {
                sim.Tick(0.05f);
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Type == BattleEventType.BossTelegraph) sawTelegraph = true;
                    if (ev.Type == BattleEventType.BossSlam) sawSlam = true;
                    if (ev.Type == BattleEventType.HeroHeal) sawHeal = true;
                    if (ev.Type == BattleEventType.EnemyDied && ev.BoolParam) bossKilled = true;
                }
                if (bossKilled) break;
            }

            Assert.IsTrue(sawTelegraph, "Boss should telegraph red zone before heavy slam");
            Assert.IsTrue(sawSlam, "Boss should execute heavy slam");
            Assert.IsTrue(sawHeal, "Hero should lifesteal to create heartbeat HP bar");
            Assert.IsTrue(bossKilled, "T3 geared hero should defeat Stage 1 Boss within 40s");
        }

        [Test]
        public void ManualEquipOutsideTick_NeverDropsEquipChangedEvent()
        {
            var sim = new BattleSim(777);
            sim.AutoEquipBetter = false;
            sim.AutoSalvageWorse = false;

            // 先推进直到掉落一件装备弹到 ActiveModalLoot
            for (int i = 0; i < 600 && sim.ActiveModalLoot == null; i++)
                sim.Tick(0.05f);

            Assert.IsNotNull(sim.ActiveModalLoot, "Should produce an active modal loot for manual equip");
            var picked = sim.ActiveModalLoot;

            // 模拟玩家在 Tick 之外点击 UI 「穿戴」按钮
            sim.ConfirmEquipActive();
            int revAfter = sim.EquipVisualRevision;

            // 下一帧 Tick 不得吞掉该 EquipChanged 事件
            sim.Tick(0.02f);
            bool sawEquipEvent = false;
            for (int i = 0; i < sim.Events.Count; i++)
            {
                if (sim.Events[i].Type == BattleEventType.EquipChanged && sim.Events[i].Item.Id == picked.Id)
                    sawEquipEvent = true;
            }

            Assert.IsTrue(sawEquipEvent, "Manual UI ConfirmEquipActive event must survive next Tick() so HeroRig updates visually");
            Assert.AreEqual(picked.Id, sim.Equipped[(int)picked.Slot].Id);
            Assert.Greater(revAfter, 1);
        }

        [Test]
        public void GameSession_SaveExportAndReload_PreservesMetaAndBattleState()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 12345);
            session.AddCurrency(CurrencyType.Gold, 500);
            session.AddCurrency(CurrencyType.Jade, 120);
            Assert.IsTrue(session.TryEnhanceSlot(EquipSlot.Weapon));
            Assert.IsTrue(session.CraftFromFurnace());

            var snapshot = session.ExportSave();
            string json = UnityEngine.JsonUtility.ToJson(snapshot);
            var restoredData = UnityEngine.JsonUtility.FromJson<SaveData>(json);

            clock.AdvanceHours(2.0);
            var reloaded = new GameSession(restoredData, clock, 12345);

            Assert.AreEqual(1, reloaded.Profile.SlotEnhanceLevels[(int)EquipSlot.Weapon]);
            Assert.AreEqual(session.GetCurrency(CurrencyType.Jade), reloaded.GetCurrency(CurrencyType.Jade));
            Assert.IsNotNull(reloaded.PendingOfflineReward);
            Assert.IsTrue(reloaded.PendingOfflineReward.HasReward, "Reloading after 2h must produce offline rewards");
            Assert.Greater(reloaded.PendingOfflineReward.Gold, 0);
        }

        [Test]
        public void OfflineReward_RespectsCapAndDoubleByAd()
        {
            var clock = new ManualSimClock();
            var s1 = new GameSession(null, clock, 2026);
            var save = s1.ExportSave();

            // 快进 20 小时，未达 3 次广告特权应封顶 8 小时
            clock.AdvanceHours(20.0);
            var s2 = new GameSession(save, clock, 2026);
            Assert.AreEqual(MetaConfig.MaxOfflineSecondsBase, s2.PendingOfflineReward.ClampedSeconds);

            int baseGold = s2.PendingOfflineReward.Gold;
            int beforeGold = s2.GetCurrency(CurrencyType.Gold);
            Assert.IsTrue(s2.ClaimOfflineReward(true));
            Assert.AreEqual(beforeGold + baseGold * 2, s2.GetCurrency(CurrencyType.Gold));
            Assert.IsNull(s2.PendingOfflineReward);
        }

        [Test]
        public void DailyReset_ResetsSignInAndDungeonTicketsAcrossUtc8Midnight()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 303);
            Assert.IsTrue(session.TryClaimDailySignIn());
            Assert.IsFalse(session.TryClaimDailySignIn(), "Cannot sign in twice on same day");
            session.Profile.DailyDungeonLeft[0] = 0;

            clock.AdvanceDays(1);
            session.Tick(0.05f);

            Assert.IsFalse(session.Profile.SignedInToday, "Next day UTC+8 must reset daily sign-in");
            Assert.AreEqual(2, session.Profile.DailyDungeonLeft[0], "Next day UTC+8 must refill daily dungeon tickets");
        }

        [Test]
        public void SlotEnhancement_PersistsAcrossEquipmentReplacement()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 404);
            session.AddCurrency(CurrencyType.Gold, 2000);

            int powerBefore = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryEnhanceSlot(EquipSlot.Weapon));
            Assert.IsTrue(session.TryEnhanceSlot(EquipSlot.Weapon));
            int powerAfterEnh = session.Battle.Stats.TotalPower;
            Assert.Greater(powerAfterEnh, powerBefore, "Enhancing weapon slot must increase total power");

            // 更换一把新武器后，槽位强化等级与额外战力加成必须 100% 保留
            var newSword = session.Battle.CreatePresetItem(EquipSlot.Weapon, Rarity.Rare, 5, 2);
            session.Battle.EquipDirect(newSword);
            Assert.AreEqual(2, session.Profile.SlotEnhanceLevels[(int)EquipSlot.Weapon]);
            Assert.Greater(session.Battle.Stats.TotalPower, powerAfterEnh);
        }

        [Test]
        public void MainQuestChain_AdvancesOnKillsAndUnlocksFeatures()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 505);
            Assert.AreEqual(1, session.CurrentQuest.Id);

            // 推进战斗直到击杀 3 只小怪完成主线任务 1
            for (int i = 0; i < 1200 && !session.CanClaimCurrentQuest(); i++)
                session.Tick(0.05f);

            Assert.IsTrue(session.CanClaimCurrentQuest(), "First main quest (kill 3 enemies) should become claimable");
            Assert.IsTrue(session.RedDots.MainQuest, "Red dot must highlight claimable main quest");

            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.ClaimCurrentQuest());
            Assert.AreEqual(2, session.CurrentQuest.Id);
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soulBefore);
        }

        [Test]
        public void RealmBreakthrough_ChecksThresholdsAndMultipliesStats()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 606);
            Assert.IsFalse(session.CanRealmBreakthrough(), "Fresh player should not immediately break through");

            session.Profile.HighestStageCleared = 2;
            session.Battle.DebugEquipFullSet(3);
            Assert.IsTrue(session.CanRealmBreakthrough());

            int powerBefore = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryRealmBreakthrough());
            Assert.AreEqual(1, session.Profile.RealmLevel);
            Assert.Greater(session.Battle.Stats.TotalPower, powerBefore);
        }

        [Test]
        public void FurnaceCountdown_SpeedupCompletesUpgrade()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 707);
            session.Profile.ForgeLevel = 4;
            session.Battle.SetForgeLevel(4);
            session.AddCurrency(CurrencyType.ArcaneDust, 5000);

            Assert.IsTrue(session.TryUpgradeForge());
            Assert.Greater(session.GetForgeCountdownLeftSec(), 0, "Lv.4+ forge upgrade should start countdown");
            Assert.AreEqual(4, session.Profile.ForgeLevel);

            Assert.IsTrue(session.TrySpeedupForge(true, 1800));
            Assert.AreEqual(0, session.GetForgeCountdownLeftSec());
            Assert.AreEqual(5, session.Profile.ForgeLevel);
        }

        [Test]
        public void RedDotCalculator_ClearsAfterClaimingSignIn()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 808);
            Assert.IsFalse(session.RedDots.SectHall, "Locked SectHall should not show red dot during fresh FTUE");
            session.UnlockFeature(FeatureId.SectHall, false);
            session.Tick(0.05f);
            Assert.IsTrue(session.RedDots.SectHall, "Unclaimed daily sign-in should raise SectHall red dot once SectHall unlocks");
            Assert.IsTrue(session.TryClaimDailySignIn());
            Assert.IsTrue(session.TryClaimDailyActivityTask(0), "签到后应同步达成宗门每日活跃签到任务");
            Assert.IsFalse(session.RedDots.SectHall, "SectHall red dot should clear once signed in and daily task claimed with no offline reward");
        }

        [Test]
        public void Stage2_TalentTreeOneKeyUpgradeAndSpecSwitchChangesPower()
        {
            var session = new GameSession(null, new ManualSimClock(), 901);
            int p0 = session.Battle.Stats.TotalPower;
            session.AddCurrency(CurrencyType.TalentScroll, 30);

            int upgraded = session.OneKeyUpgradeActiveSpec();
            Assert.Greater(upgraded, 5, "One-key upgrade should level multiple talent nodes");
            int p1 = session.Battle.Stats.TotalPower;
            Assert.Greater(p1, p0, "Upgraded active spec nodes must boost total power");

            Assert.IsTrue(session.SwitchActiveSpec(1));
            int p2 = session.Battle.Stats.TotalPower;
            Assert.Less(p2, p1, "Switching away from invested spec should reduce active weight to 20%");
            Assert.Greater(p2, p0, "Unselected spec still retains 20% passive mastery bonus");
        }

        [Test]
        public void Stage2_AllFiveSkillsAndRunesWorkInBattle()
        {
            var session = new GameSession(null, new ManualSimClock(), 902);
            session.UnlockAllFeaturesForInspect();
            var sim = session.Battle;
            Assert.AreEqual(5, sim.Skills.Count, "BattleSim must expose all 5 active skills");

            // 装备强化让主角站在近战位
            sim.DebugEquipFullSet(2);
            for (int i = 0; i < 60 && sim.Phase != BattlePhase.Fighting; i++)
                session.Tick(0.05f);

            // 1. 破空焰斩·破甲符文挂易伤
            session.SetSkillRune(SkillId.HeavySlash, 1);
            Assert.IsTrue(sim.TryCastSkill(SkillId.HeavySlash, true));
            for (int i = 0; i < 10; i++) session.Tick(0.03f);

            // 2. 金钟血怒·金钟护盾 & 血怒狂暴
            session.SetSkillRune(SkillId.IronShield, 0);
            Assert.IsTrue(sim.TryCastSkill(SkillId.IronShield, true));
            Assert.Greater(sim.HeroShield, 0, "IronShield rune 0 must grant HeroShield");

            sim.Skills[(int)SkillId.IronShield].CooldownLeft = 0f;
            session.SetSkillRune(SkillId.IronShield, 1);
            Assert.IsTrue(sim.TryCastSkill(SkillId.IronShield, true));
            Assert.Greater(sim.FrenzyTimer, 0f, "IronShield rune 1 must activate FrenzyTimer");

            // 3. 万剑归宗·灵脉符文发射多波剑雨并缩减其余技能 CD
            sim.Skills[(int)SkillId.Whirlwind].CooldownLeft = 4.0f;
            session.SetSkillRune(SkillId.SwordRain, 2);
            Assert.IsTrue(sim.TryCastSkill(SkillId.SwordRain, true));
            Assert.Less(sim.Skills[(int)SkillId.Whirlwind].CooldownLeft, 3.0f, "SwordRain rune 2 must reduce other skill CDs");

            bool sawRainStrike = false;
            for (int i = 0; i < 40; i++)
            {
                session.Tick(0.04f);
                for (int e = 0; e < sim.Events.Count; e++)
                    if (sim.Events[e].Type == BattleEventType.SwordRainStrike) sawRainStrike = true;
            }
            Assert.IsTrue(sawRainStrike, "SwordRain must emit SwordRainStrike wave events");
        }

        [Test]
        public void Stage2_ThreeBuildPresetsSaveAndRestoreSpecAndRunes()
        {
            var session = new GameSession(null, new ManualSimClock(), 903);
            session.SwitchActiveSpec(0);
            session.SetSkillRune(SkillId.HeavySlash, 2);
            session.SetSkillRune(SkillId.SwordRain, 1);

            Assert.IsTrue(session.SwitchBuildPreset(1));
            session.SwitchActiveSpec(2);
            session.SetSkillRune(SkillId.HeavySlash, 1);
            session.SetSkillRune(SkillId.SwordRain, 0);

            Assert.IsTrue(session.SwitchBuildPreset(0));
            Assert.AreEqual(0, session.Profile.ActiveSpecIndex);
            Assert.AreEqual(2, session.Profile.SkillRunes[(int)SkillId.HeavySlash]);
            Assert.AreEqual(1, session.Profile.SkillRunes[(int)SkillId.SwordRain]);

            Assert.IsTrue(session.SwitchBuildPreset(1));
            Assert.AreEqual(2, session.Profile.ActiveSpecIndex);
            Assert.AreEqual(1, session.Profile.SkillRunes[(int)SkillId.HeavySlash]);
            Assert.AreEqual(0, session.Profile.SkillRunes[(int)SkillId.SwordRain]);
        }

        [Test]
        public void Stage3_SpiritSummonPityStarUpAndBattleAssist()
        {
            var session = new GameSession(null, new ManualSimClock(), 904);
            session.AddCurrency(CurrencyType.SummonTicket, 30);

            int powerBefore = session.Battle.Stats.TotalPower;
            for (int k = 0; k < 3; k++)
            {
                Assert.IsTrue(session.TrySummonSpirit(true, out var pulled));
                Assert.AreEqual(10, pulled.Count);
            }

            Assert.Greater(session.Profile.OwnedSpiritIds.Count, 0, "30 pulls must obtain spirits");
            Assert.Greater(session.Battle.Stats.TotalPower, powerBefore, "Owned & equipped spirits must increase power");
            Assert.GreaterOrEqual(session.Profile.EquippedSpiritIds[0], 0, "First spirit should auto-equip into slot 0");

            // 找一只碎片足够升星的剑灵验证升星
            int starUpTarget = -1;
            for (int i = 0; i < session.Profile.OwnedSpiritIds.Count; i++)
            {
                int sid = session.Profile.OwnedSpiritIds[i];
                if (session.GetSpiritShards(sid) >= session.GetSpiritStarUpNeed(session.GetSpiritStar(sid)))
                {
                    starUpTarget = sid;
                    break;
                }
            }
            Assert.GreaterOrEqual(starUpTarget, 0, "30 pulls across 8 spirits must yield duplicate shards for star-up");
            int starBefore = session.GetSpiritStar(starUpTarget);
            Assert.IsTrue(session.TryStarUpSpirit(starUpTarget));
            Assert.AreEqual(starBefore + 1, session.GetSpiritStar(starUpTarget));

            // 局内推进应触发剑灵助战事件
            bool sawSpiritAssist = false;
            for (int i = 0; i < 400; i++)
            {
                session.Tick(0.05f);
                for (int e = 0; e < session.Battle.Events.Count; e++)
                    if (session.Battle.Events[e].Type == BattleEventType.SpiritAssist) sawSpiritAssist = true;
            }
            Assert.IsTrue(sawSpiritAssist, "Equipped spirit must trigger SpiritAssist in combat");
        }

        [Test]
        public void Stage3_DungeonEnterBattleClearAndRestoreCampaign()
        {
            var session = new GameSession(null, new ManualSimClock(), 905);
            session.Battle.DebugEquipFullSet(4);
            int origStage = session.Battle.StageIndex;
            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);

            // 进入无尽剑塔实机战斗，高战装备必通关并恢复主线
            Assert.IsTrue(session.TryEnterDungeon(2));
            Assert.AreEqual(BattleMode.DungeonEndlessTower, session.Battle.Mode);

            bool sawDungeonCleared = false;
            for (int i = 0; i < 1000 && session.Battle.Mode != BattleMode.MainCampaign; i++)
            {
                session.Tick(0.05f);
                for (int m = 0; m < session.MetaEvents.Count; m++)
                    if (session.MetaEvents[m].Type == MetaEventType.DungeonCleared) sawDungeonCleared = true;
            }
            // 再 Tick 一帧消化同一帧或下一帧的 MetaEvent
            session.Tick(0.05f);
            for (int m = 0; m < session.MetaEvents.Count; m++)
                if (session.MetaEvents[m].Type == MetaEventType.DungeonCleared) sawDungeonCleared = true;

            Assert.AreEqual(BattleMode.MainCampaign, session.Battle.Mode, "Must return to MainCampaign after dungeon clear");
            Assert.AreEqual(origStage, session.Battle.StageIndex, "Campaign stage index must be preserved");
            Assert.AreEqual(1, session.Profile.EndlessTowerFloor, "EndlessTowerFloor must increment on clear");
            Assert.IsTrue(sawDungeonCleared);

            // 严格首通解扫门禁：未手动首通红晶矿洞第 1 层前严禁直接扫荡
            Assert.IsFalse(session.TrySweepDungeon(0, out string lockMsg), "未首通第 1 层前不得直接扫荡红晶矿洞");
            Assert.IsFalse(string.IsNullOrEmpty(lockMsg));

            // 实机进入红晶矿洞第 1 层并击碎赤晶巨矿脉，首通后立即解锁扫荡！
            Assert.IsTrue(session.TryEnterDungeon(0));
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode);
            for (int i = 0; i < 600 && session.Battle.Mode != BattleMode.MainCampaign; i++)
                session.Tick(0.05f);
            session.Tick(0.05f);
            Assert.AreEqual(1, session.GetDungeonClearedTier(0), "击碎红晶矿洞第 1 层矿脉后必须记录首通并解锁扫荡");

            // 首通后一键扫荡红晶矿脉
            int dustBeforeSweep = session.GetCurrency(CurrencyType.ArcaneDust);
            Assert.IsTrue(session.TrySweepDungeon(0));
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBeforeSweep);
        }

        [Test]
        public void Stage3_AchievementsSevenDayGoalsAndDailyShopReset()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 906);

            // 成就：累计击杀 30 妖
            session.Profile.TotalKills = 32;
            Assert.IsTrue(session.CanClaimAchievement(0));
            int jade0 = session.GetCurrency(CurrencyType.Jade);
            Assert.IsTrue(session.TryClaimAchievement(0));
            Assert.Greater(session.GetCurrency(CurrencyType.Jade), jade0);
            Assert.IsFalse(session.TryClaimAchievement(0), "Cannot claim achievement twice");

            // 7日目标：第1日炼魂炉升至 Lv.2 (Id = 1)
            session.Profile.ForgeLevel = 2;
            Assert.IsTrue(session.CanClaimSevenDay(1));
            Assert.IsTrue(session.TryClaimSevenDay(1));

            // 每日坊市限购与广告刷新重置
            session.AddCurrency(CurrencyType.Gold, 5000);
            int limit = SkillAndTalentConfig.DailyShopOffers[0].DailyLimit;
            for (int k = 0; k < limit; k++)
                Assert.IsTrue(session.TryBuyShopOffer(0));
            Assert.IsFalse(session.TryBuyShopOffer(0), "Shop offer must enforce daily limit");

            Assert.IsTrue(session.TryRefreshShopByAd());
            Assert.IsTrue(session.TryBuyShopOffer(0), "Ad refresh must reset daily shop purchase counts");
        }

        [Test]
        public void DeepSystems_SpiritLevelUpIncreasesPowerAndTotalBonus()
        {
            var session = new GameSession(null, new ManualSimClock(), 1001);
            session.AddCurrency(CurrencyType.SummonTicket, 10);
            session.AddCurrency(CurrencyType.Gold, 2000);
            session.AddCurrency(CurrencyType.ArcaneDust, 500);

            Assert.IsTrue(session.TrySummonSpirit(true, out _));
            int sid = session.Profile.OwnedSpiritIds[0];
            int lv0 = session.GetSpiritLevel(sid);
            int p0 = session.Battle.Stats.TotalPower;

            Assert.IsTrue(session.TryLevelUpSpirit(sid));
            Assert.AreEqual(lv0 + 1, session.GetSpiritLevel(sid));
            Assert.Greater(session.Battle.Stats.TotalPower, p0);

            session.GetSpiritTotalBonusSummary(out int atk, out int hp, out int owned);
            Assert.Greater(atk, 0);
            Assert.Greater(hp, 0);
            Assert.GreaterOrEqual(owned, 1);
        }

        [Test]
        public void DeepSystems_RuneEngravingAltarPityAndRuneUpgrade()
        {
            var session = new GameSession(null, new ManualSimClock(), 1002);
            session.AddCurrency(CurrencyType.TalentScroll, 40);

            // 每日免费单抽
            Assert.AreEqual(2, session.Profile.DailyFreeEngravingLeft);
            Assert.IsTrue(session.TryEngraveRunes(false, true, out var freeDrops));
            Assert.AreEqual(1, freeDrops.Count);
            Assert.AreEqual(1, session.Profile.DailyFreeEngravingLeft);

            // 十连刻印必触发保底并产出碎片
            Assert.IsTrue(session.TryEngraveRunes(true, false, out var tenDrops));
            Assert.AreEqual(10, tenDrops.Count);

            // 升级任意符文并确认战力提升
            int p0 = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryUpgradeRune(SkillId.HeavySlash, 0));
            Assert.AreEqual(2, session.GetRuneLevel(SkillId.HeavySlash, 0));
            Assert.Greater(session.Battle.Stats.TotalPower, p0);
        }

        [Test]
        public void DeepSystems_BlessingAllocationAndResetRoundTrip()
        {
            var session = new GameSession(null, new ManualSimClock(), 1003);
            int free0 = session.GetFreeBlessingPoints();
            Assert.GreaterOrEqual(free0, 6);
            int p0 = session.Battle.Stats.TotalPower;

            int[] deltas = { 3, 1, 2, 0, 0, 0, 0, 0 };
            Assert.IsTrue(session.TryApplyBlessingAllocation(deltas));
            Assert.AreEqual(free0 - 6, session.GetFreeBlessingPoints());
            Assert.Greater(session.Battle.Stats.TotalPower, p0);

            Assert.IsTrue(session.TryResetBlessingPoints());
            Assert.AreEqual(free0, session.GetFreeBlessingPoints());
            Assert.AreEqual(p0, session.Battle.Stats.TotalPower);
        }

        [Test]
        public void DeepSystems_SpiritVeinCavernExplorePolishAndResonate()
        {
            var session = new GameSession(null, new ManualSimClock(), 1004);
            int p0 = session.Battle.Stats.TotalPower;

            Assert.IsTrue(session.TryExploreCavern(false, out int rarity, out int dust));
            Assert.GreaterOrEqual(rarity, 1);
            Assert.Greater(dust, 0);
            Assert.Greater(session.Profile.CrystalQueueRarity[0], 0);

            // 一键打磨并自动共鸣入灵阵，战力必涨
            Assert.IsTrue(session.TryPolishCrystal(0, true, out bool done, out int newPwr));
            Assert.IsTrue(done);
            Assert.Greater(newPwr, 0);
            Assert.Greater(session.Battle.Stats.TotalPower, p0);

            // 广告补充灵脉体力
            int staBefore = session.Profile.CavernStamina;
            Assert.IsTrue(session.TryRefillCavernStamina(true));
            Assert.Greater(session.Profile.CavernStamina, staBefore);
        }

        [Test]
        public void DeepSystems_IaaMilestonePackAndDailyFreeGifts()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 1005);

            int soul0 = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.CanClaimMilestonePack(0));
            Assert.IsTrue(session.TryClaimMilestonePack(0));
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soul0);
            Assert.IsFalse(session.TryClaimMilestonePack(0));

            int jade0 = session.GetCurrency(CurrencyType.Jade);
            Assert.IsTrue(session.TryClaimDailyFreeGift(0));
            Assert.Greater(session.GetCurrency(CurrencyType.Jade), jade0);
            Assert.IsFalse(session.TryClaimDailyFreeGift(0));

            // 跨天重置每日免费礼
            clock.AdvanceDays(1);
            session.Tick(0.05f);
            Assert.IsTrue(session.TryClaimDailyFreeGift(0));
        }

        [Test]
        public void EndlessTreasureAlignment_EnemyAttackStart_SoulCrystalMultiplier_GuildAndArena()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 2026);
            var sim = session.Battle;

            // 1. 怪物近战/远程攻击必触发 EnemyAttackStart 起手前摇事件
            bool sawEnemyAttackStart = false;
            for (int i = 0; i < 400; i++)
            {
                session.Tick(0.05f);
                for (int e = 0; e < sim.Events.Count; e++)
                {
                    if (sim.Events[e].Type == BattleEventType.EnemyAttackStart)
                    {
                        sawEnemyAttackStart = true;
                        Assert.Greater(sim.Events[e].FloatParam, 0.1f);
                    }
                }
                if (sawEnemyAttackStart) break;
            }
            Assert.IsTrue(sawEnemyAttackStart, "Monsters must emit EnemyAttackStart windup before dealing damage");

            // 2. 底部中央魂晶直召支持 3 倍消耗并产出装备 + 分解余装得红晶灵尘
            session.ApplyAutoSettings(a => a.SoulCrystalMultiplier = 3);
            int soul0 = session.GetCurrency(CurrencyType.SoulStone);
            int dust0 = session.GetCurrency(CurrencyType.ArcaneDust);
            Assert.IsTrue(session.SummonFromSoulCrystal(out var summoned, out int used));
            Assert.AreEqual(3, used);
            Assert.IsNotNull(summoned);
            Assert.AreEqual(soul0 - 3, session.GetCurrency(CurrencyType.SoulStone));
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dust0, "Extra 2x rolls should auto-salvage into ArcaneDust");

            // 3. 仙盟（公会）捐献、科技升级涨战力、讨伐仙盟魔尊、宝阁兑换
            int pBeforeGuild = sim.Stats.TotalPower;
            Assert.IsTrue(session.TryGuildDonate(0, out int cg));
            Assert.Greater(cg, 0);
            Assert.IsTrue(session.TryUpgradeGuildTech(0));
            Assert.Greater(sim.Stats.TotalPower, pBeforeGuild, "Guild tech upgrade must boost hero power");
            Assert.IsTrue(session.TryChallengeGuildBoss(out int gbDmg, out int gbC, out int gbSoul));
            Assert.Greater(gbDmg, 0);
            Assert.Greater(gbSoul, 0);
            Assert.IsTrue(session.TryBuyGuildShopOffer(0));

            // 4. 演武场（竞技场）挑战对手与荣誉兑换
            sim.DebugEquipFullSet(3);
            int rankBefore = session.Profile.ArenaRank;
            Assert.IsTrue(session.TryChallengeArenaRival(0, out bool won, out int scGain, out int hGain));
            Assert.IsTrue(won);
            Assert.Less(session.Profile.ArenaRank, rankBefore, "Winning arena match must improve rank");
            Assert.Greater(hGain, 0);
            Assert.IsTrue(session.TryBuyArenaShopOffer(0));
        }

        [Test]
        public void Balance_ForgeDropTableAll20RowsSumTo100AndMonotonicRarityProgression()
        {
            Assert.AreEqual(20, SimBalance.ForgeDropTable.GetLength(0), "ForgeDropTable must cover all 20 levels");
            Assert.AreEqual(7, SimBalance.ForgeDropTable.GetLength(1), "ForgeDropTable must cover all 7 rarities");

            float prevWeightedTier = -1f;
            for (int row = 0; row < 20; row++)
            {
                float sum = 0f;
                float weightedTier = 0f;
                for (int c = 0; c < 7; c++)
                {
                    float v = SimBalance.ForgeDropTable[row, c];
                    Assert.GreaterOrEqual(v, 0f, $"Row {row + 1} col {c} must be non-negative");
                    sum += v;
                    weightedTier += v * c;
                }
                Assert.That(sum, Is.EqualTo(100f).Within(0.05f), $"Forge Lv.{row + 1} drop row must sum to 100%");
                Assert.Greater(weightedTier, prevWeightedTier, $"Forge Lv.{row + 1} expected rarity must strictly increase");
                prevWeightedTier = weightedTier;
            }
        }

        [Test]
        public void Balance_HyperbolicDefenseMonotonicAndBounded()
        {
            float prev = -1f;
            int[] defs = { 0, 20, 80, 160, 400, 1200, 5000, 50000 };
            for (int i = 0; i < defs.Length; i++)
            {
                float dr = SimBalance.CalcDefenseReduction(defs[i], 1);
                Assert.GreaterOrEqual(dr, 0f);
                Assert.LessOrEqual(dr, SimBalance.MaxDefReduction + 0.0001f);
                Assert.GreaterOrEqual(dr, prev);
                prev = dr;
            }
            // 同等防御在高关卡减伤应平滑下降（不会永久锁死 3 伤害）
            Assert.Greater(SimBalance.CalcDefenseReduction(200, 1), SimBalance.CalcDefenseReduction(200, 5));
        }

        [Test]
        public void Balance_HardStatCapsAndForgePityPreventDrought()
        {
            var session = new GameSession(null, new ManualSimClock(), 4040);
            session.Battle.DebugEquipFullSet(5);
            session.Profile.RealmLevel = 20;
            for (int i = 0; i < 8; i++) session.Profile.BlessingPoints[i] = 200;
            for (int i = 0; i < 4; i++) session.Profile.GuildTechLevels[i] = 20;
            session.Battle.RecalcStats(true);

            Assert.LessOrEqual(session.Battle.Stats.CritRate, SimBalance.MaxCritRate + 0.0001f);
            Assert.LessOrEqual(session.Battle.Stats.CritMult, SimBalance.MaxCritMult + 0.0001f);
            Assert.LessOrEqual(session.Battle.Stats.Lifesteal, SimBalance.MaxLifesteal + 0.0001f);
            Assert.LessOrEqual(session.Battle.Stats.AttackSpeed, SimBalance.MaxAttackSpeed + 0.0001f);
            Assert.LessOrEqual(session.Battle.Stats.SkillDamageBonus, SimBalance.MaxSkillDamageBonus + 0.0001f);
            Assert.LessOrEqual(session.Battle.Stats.BossDamageBonus, SimBalance.MaxBossDamageBonus + 0.0001f);

            // 验证 Lv.4 炼炉防非酋保底：连续 30 抽必出至少 1 件史诗与 1 件传说
            session.Battle.SetForgeLevel(4);
            bool sawEpic = false, sawLeg = false;
            for (int k = 0; k < 30; k++)
            {
                var item = session.Battle.RollEquipDrop(0);
                if (item.Rarity >= Rarity.Epic) sawEpic = true;
                if (item.Rarity >= Rarity.Legendary) sawLeg = true;
            }
            Assert.IsTrue(sawEpic, "Lv.4 forge 10-pull pity must guarantee Epic+");
            Assert.IsTrue(sawLeg, "Lv.4 forge 28-pull pity must guarantee Legendary+");
        }

        [Test]
        public void Feature_EquipAffixReforgeLockMaskAndSet246Synergy()
        {
            var session = new GameSession(null, new ManualSimClock(), 5050);
            session.AddCurrency(CurrencyType.ArcaneDust, 1000);
            session.AddCurrency(CurrencyType.Jade, 300);

            // 穿戴 6 件赤炎破军紫装验证 2/4/6 套装羁绊递增
            var slots = new[] { EquipSlot.Weapon, EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots };
            for (int i = 0; i < 6; i++)
            {
                var eq = session.Battle.CreatePresetItem(slots[i], Rarity.Epic, 10, 3);
                eq.SetId = EquipSetId.ChiyanBurst;
                session.Battle.EquipDirect(eq);
            }
            session.GetActiveSetCounts(out _, out int chiyan, out _);
            Assert.AreEqual(6, chiyan);
            Assert.GreaterOrEqual(session.Battle.Stats.BossDamageBonus, 0.40f, "6-piece ChiyanBurst must grant +40% Boss damage");

            // 锁定第 0 条词缀后洗炼，第 0 条必须原样保留，未锁词缀重新生成并消耗资源
            var weapon = session.Battle.Equipped[(int)EquipSlot.Weapon];
            Assert.GreaterOrEqual(weapon.Affixes.Count, 2);
            var lockedOrig = weapon.Affixes[0];
            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);

            Assert.IsTrue(session.TryReforgeEquipAffixes(EquipSlot.Weapon, 1 << 0, false, out string msg));
            Assert.IsNotEmpty(msg);
            Assert.AreEqual(lockedOrig.Type, weapon.Affixes[0].Type, "Locked affix type must remain unchanged");
            Assert.AreEqual(lockedOrig.Value, weapon.Affixes[0].Value, "Locked affix value must remain unchanged");
            Assert.Less(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore);
            Assert.Less(session.GetCurrency(CurrencyType.Jade), jadeBefore);
            Assert.AreEqual(1, session.Profile.TotalReforges);
        }

        [Test]
        public void Feature_GiftCodeRedemptionAndHotReloadFromSave()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(null, clock, 6060);
            int soul0 = session.GetCurrency(CurrencyType.SoulStone);
            int jade0 = session.GetCurrency(CurrencyType.Jade);

            Assert.IsTrue(session.TryRedeemGiftCode("shuabao666", out string okMsg));
            Assert.IsNotEmpty(okMsg);
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soul0);
            Assert.Greater(session.GetCurrency(CurrencyType.Jade), jade0);
            Assert.IsFalse(session.TryRedeemGiftCode("SHUABAO666", out _), "Same gift code cannot be redeemed twice");
            Assert.IsFalse(session.TryRedeemGiftCode("INVALID_CODE", out _));

            // 模拟云端热重载新档
            var snap = session.ExportSave();
            snap.StageIndex = 4;
            snap.HighestStageCleared = 3;
            snap.AudioMuted = true;
            session.ReloadFromSave(snap);
            Assert.AreEqual(4, session.Battle.StageIndex);
            Assert.IsTrue(session.Profile.AudioMuted);
            Assert.IsTrue(session.IsGiftCodeRedeemed(0));
        }
    }
}
