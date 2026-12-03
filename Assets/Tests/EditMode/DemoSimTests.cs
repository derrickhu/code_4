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

            // 模拟 180 秒（3 分钟 2x 速 = 6 分钟游戏内刷宝时间）
            for (int step = 0; step < 3600; step++)
            {
                sim.Tick(0.05f);
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Type == BattleEventType.EquipChanged) equipChanges++;
                    if (ev.Type == BattleEventType.StageAdvanced) bossClears++;
                }
                if (sim.ArcaneDust >= SimBalance.ForgeUpgradeCost(sim.ForgeLevel) && sim.ForgeLevel < 10)
                    sim.TryUpgradeForge();
            }

            Assert.Greater(sim.TotalKills, 40, "Should kill dozens of monsters in auto grind");
            Assert.Greater(sim.TotalDrops, 20, "Should produce plenty of loot drops");
            Assert.Greater(equipChanges, 8, "Should equip multiple upgrades automatically");
            Assert.GreaterOrEqual(sim.ForgeLevel, 3, "Forge should upgrade smoothly from salvaged dust");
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
    }
}
