using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    public sealed class MonsterExpansionTests
    {
        [Test]
        public void RangedEnemies_HoldTrueBacklineRange_And_KeepShootingWhileHeroChases()
        {
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 4242);
            var sim = session.Battle;
            sim.AutoCastSkills = false;
            sim.DebugClearEnemiesForFormationTest();

            // 生成立体编队：前排矿工(1.28) + 后排骨弓(3.85) + 极远招魂祭司(4.65)
            var front = sim.DebugSpawnCustomEnemy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.28f, customHp: 5000);
            var archer = sim.DebugSpawnCustomEnemy(EnemyArchetype.Archer, BattleSim.HeroX + 4.40f, customHp: 5000);
            var shaman = sim.DebugSpawnCustomEnemy(EnemyArchetype.SoulShaman, BattleSim.HeroX + 5.10f, customHp: 5000);

            int archerShots = 0;
            bool archerStayedPlantedAtRange = true;
            for (int f = 0; f < 90; f++) // 4.5s 前排存活交战期
            {
                sim.Tick(0.05f);
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Type == BattleEventType.EnemyAttackStart && ev.TargetId == archer.Id)
                    {
                        archerShots++;
                        Assert.IsTrue(ev.BoolParam, "骨弓必须发射投射物 BoolParam=true");
                        Assert.Greater(ev.FloatParam2, 0.15f, "远程投射物必须携带真实距离飞行时长");
                    }
                }
                if (f >= 30 && !front.Dead)
                {
                    // 到达自身射程且前排存活期间，骨弓必须稳守后排（>= 3.4 单位）绝不走进近战！
                    if (archer.X - BattleSim.HeroX < 3.40f)
                        archerStayedPlantedAtRange = false;
                }
            }

            Assert.IsTrue(archerStayedPlantedAtRange, $"前排存活时远程骨弓不得走进近战怀里！当前距主角={archer.X - BattleSim.HeroX:F2}");
            Assert.IsFalse(archer.IsSelfMoving, "骨弓到达射程后 IsSelfMoving 必须为 false（停止迈腿架弓射击）");
            Assert.IsFalse(shaman.IsSelfMoving, "招魂祭司到达极远后排后 IsSelfMoving 必须为 false");
            Assert.GreaterOrEqual(archerShots, 1, "骨弓在后排射程内必须正常开弓射击主角！");

            // 击杀前排矿工 -> 验证主角自动冲锋追击（ScrollSpeed > 2.0），同时骨弓保持 IsSelfMoving=false 稳态原地继续射击！
            front.Hp = 0;
            bool observedHeroChase = false;
            bool archerWalkedDuringChase = false;
            for (int f = 0; f < 30; f++) // 1.5s 主角追击期
            {
                sim.Tick(0.05f);
                if (sim.ScrollSpeed > 2.0f && archer.X - BattleSim.HeroX > BattleSim.MeleeReach + 0.35f)
                {
                    observedHeroChase = true;
                    if (archer.IsSelfMoving) archerWalkedDuringChase = true;
                }
            }

            Assert.IsTrue(observedHeroChase, "前排倒下后主角必须触发追击卷轴（ScrollSpeed > 2.0）冲向远程怪！");
            Assert.IsFalse(archerWalkedDuringChase, "主角追击远程怪期间，已在射程内的远程怪不得触发自身走路动画（IsSelfMoving 必须为 false）！");
            Assert.LessOrEqual(archer.X - BattleSim.HeroX, BattleSim.MeleeReach + 0.25f, "主角追击后必须顺利贴近远程怪进入挥剑范围！");
        }

        [Test]
        public void RangedEnemies_FireOpeningVolley_DuringRunningPhase()
        {
            var sim = new BattleSim(seed: 777);
            // 跑图阶段把骨弓放在可见屏内且射程内，验证跑图接近期即可远程起手放箭压制
            var archer = sim.DebugSpawnCustomEnemy(EnemyArchetype.Archer, BattleSim.HeroX + 3.60f, customHp: 2000);
            archer.AttackTimer = 0.05f;
            // 触发下一波后把第一个远程放到屏内
            sim.GmJumpToStage(1);
            var runningArcher = sim.Enemies.Find(e => e.IsRanged);
            Assert.IsNotNull(runningArcher, "主线第 1 关标准立体波次必须包含至少 1 名后排远程怪");
            runningArcher.X = BattleSim.HeroX + 3.60f;
            runningArcher.AttackTimer = 0.04f;

            bool firedWhileRunning = false;
            for (int f = 0; f < 8; f++)
            {
                bool wasRunning = sim.Phase == BattlePhase.Running;
                sim.Tick(0.05f);
                if (wasRunning)
                {
                    for (int i = 0; i < sim.Events.Count; i++)
                    {
                        var ev = sim.Events[i];
                        if (ev.Type == BattleEventType.EnemyAttackStart && ev.TargetId == runningArcher.Id && ev.BoolParam)
                            firedWhileRunning = true;
                    }
                }
            }

            Assert.IsTrue(firedWhileRunning, "跑图接近阶段，已进入视野且在射程内的远程怪应能先手发箭压制！");
        }

        [Test]
        public void All18Archetypes_HaveValidCatalog_ArtAsset_ArticulatedRig_And_7Projectiles()
        {
            Assert.AreEqual(18, EnemyCatalog.Templates.Length, "怪物配置库必须包含完整的 18 套原型（12小怪 + 6独立首领）");
            string artRoot = Path.Combine(Application.dataPath, "Resources", "Art");
            string rigCatalogPath = Path.Combine(Application.dataPath, "Scripts", "Game", "EnemyRigCatalog.cs");
            Assert.IsTrue(File.Exists(rigCatalogPath), "缺少骨骼目录脚本 EnemyRigCatalog.cs");
            string rigCatalogSrc = File.ReadAllText(rigCatalogPath);
            string[] coreParts = { "torso", "head", "arm_front", "arm_back", "leg_front", "leg_back" };

            for (int i = 0; i < EnemyCatalog.TotalArchetypes; i++)
            {
                var arch = (EnemyArchetype)i;
                var def = EnemyCatalog.Get(arch);
                Assert.AreEqual(arch, def.Type, $"EnemyCatalog 索引 {i} 枚举错位");
                Assert.IsFalse(string.IsNullOrEmpty(def.Name), $"怪物 {arch} 缺少中文名称");
                Assert.IsFalse(string.IsNullOrEmpty(def.ArtKey), $"怪物 {arch} 缺少 ArtKey");

                string srcPng = Path.Combine(artRoot, def.ArtKey + ".png");
                Assert.IsTrue(File.Exists(srcPng), $"怪物 {arch} 原画 PNG 缺失: {srcPng}");

                string rigKey = def.ArtKey.Substring(def.ArtKey.LastIndexOf('/') + 1);
                Assert.IsTrue(rigCatalogSrc.Contains($"{{ \"{rigKey}\","),
                    $"怪物 {arch} ({rigKey}) 缺失多部件骨骼配置 EnemyRigCatalog.Rigs");

                for (int p = 0; p < coreParts.Length; p++)
                {
                    string partPng = Path.Combine(artRoot, "Enemies", "Parts", $"{rigKey}_{coreParts[p]}.png");
                    Assert.IsTrue(File.Exists(partPng), $"骨骼部件 PNG 缺失: {partPng}");
                }
            }

            string[] projFx =
            {
                "fx_enemy_arrow", "fx_enemy_bolt", "fx_enemy_talisman",
                "fx_enemy_venom", "fx_enemy_frost_blade", "fx_enemy_meteor", "fx_enemy_heal_orb"
            };
            for (int p = 0; p < projFx.Length; p++)
            {
                string fxPng = Path.Combine(artRoot, "Fx", projFx[p] + ".png");
                Assert.IsTrue(File.Exists(fxPng), $"远程投射物贴图缺失: {fxPng}");
            }
        }

        [Test]
        public void SixChapters_SixBosses_SixCycles_And_SixBossMechanics_WorkEndToEnd()
        {
            // 1. 验证第 1~6 关出现全部 6 位独立外观 + 独立机制首领（0 撞脸）
            var seenBosses = new HashSet<EnemyArchetype>();
            var seenMechs = new HashSet<BossMechanicKind>();
            for (int st = 1; st <= 6; st++)
            {
                var bt = EnemyCatalog.GetStageBossArchetype(st);
                var mech = EnemyCatalog.GetStageBossMechanic(st);
                seenBosses.Add(bt);
                seenMechs.Add(mech);
            }
            Assert.AreEqual(6, seenBosses.Count, "第 1~6 关必须覆盖全部 6 位独立首领！");
            Assert.AreEqual(6, seenMechs.Count, "第 1~6 关必须覆盖全部 6 套差异化首领机制！");

            // 2. 验证 6 档周目难度平滑递进（180+ 关长线容量）
            EnemyCatalog.ResolveStageChapter(1, out _, out string b1, out int c1, out string cn1);
            EnemyCatalog.ResolveStageChapter(37, out _, out _, out int c37, out string cn37);
            EnemyCatalog.ResolveStageChapter(187, out _, out _, out int c187, out string cn187);
            Assert.AreEqual(0, c1);
            Assert.AreEqual("墨韵竹林", b1);
            Assert.AreEqual("普通", cn1);
            Assert.AreEqual(1, c37);
            Assert.AreEqual("困难", cn37);
            Assert.AreEqual(5, c187);
            Assert.AreEqual("太古", cn187);

            // 3. 验证新增 3 大首领机制（VenomSummon / FrostThorns / InfernoPhase）均在实机仿真中真实触发！
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 3030);
            session.UnlockAllFeaturesForInspect();
            session.Battle.DebugEquipFullSet(3);

            // Boss 4: 白骨毒巫王 VenomSummon（触发召卒与 IntParam=4）
            session.Battle.DebugStartBossStageForInspect(4, 1, initialSpecialCd: 0.10f);
            bool sawVenomSummon = false;
            for (int i = 0; i < 40; i++)
            {
                session.Tick(0.05f);
                if (session.Battle.Events.Exists(e => e.Type == BattleEventType.BossMechanicState && e.IntParam == 4))
                    sawVenomSummon = true;
            }
            Assert.IsTrue(sawVenomSummon, "白骨毒巫王必须触发幽冥召魂机制 (IntParam=4)");
            Assert.Greater(session.Battle.Enemies.Count, 1, "白骨毒巫王召魂必须生成骸骨随从");

            // Boss 5: 玄冰剑傀主 FrostThorns（触发寒霜荆棘 IntParam=5）
            session.Battle.DebugStartBossStageForInspect(5, 0, initialSpecialCd: 0.10f);
            bool sawFrostThorns = false;
            for (int i = 0; i < 30; i++)
            {
                session.Tick(0.05f);
                if (session.Battle.Events.Exists(e => e.Type == BattleEventType.BossMechanicState && e.IntParam == 5))
                    sawFrostThorns = true;
            }
            Assert.IsTrue(sawFrostThorns, "玄冰剑傀主必须触发寒霜荆棘机制 (IntParam=5)");

            // Boss 6: 九幽焚天魔尊 InfernoPhase（压至半血触发二阶段护盾狂暴 IntParam=6）
            session.Battle.DebugStartBossStageForInspect(6, 2, initialSpecialCd: 2.0f);
            var inferno = session.Battle.Enemies[0];
            inferno.Hp = inferno.MaxHp / 3;
            bool sawPhase2 = false;
            for (int i = 0; i < 20; i++)
            {
                session.Tick(0.05f);
                if (session.Battle.Events.Exists(e => e.Type == BattleEventType.BossMechanicState && e.IntParam == 6))
                    sawPhase2 = true;
            }
            Assert.IsTrue(sawPhase2, "九幽焚天魔尊跌破半血必须触发焚天二阶段护盾狂暴 (IntParam=6)");
            Assert.IsTrue(inferno.Phase2Triggered);
        }

        [Test]
        public void MonsterBestiary_UnlocksOnKill_BoostsPower_And_UnionsInMergeConflict()
        {
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 5150);
            int powerBefore = session.Battle.Stats.TotalPower;
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);

            Assert.IsTrue(session.RegisterBestiaryKill(EnemyArchetype.Goblin));
            Assert.IsFalse(session.RegisterBestiaryKill(EnemyArchetype.Goblin), "重复击杀同怪不得重复领图鉴灵玉");
            Assert.IsTrue(session.RegisterBestiaryKill(EnemyArchetype.BossInfernoLord));

            Assert.AreEqual(2, session.UnlockedBestiaryCount);
            Assert.Greater(session.Battle.Stats.TotalPower, powerBefore, "解锁妖魔图鉴必须实时提升主角总战力");
            Assert.AreEqual(jadeBefore + 15 + 50, session.GetCurrency(CurrencyType.Jade), "首杀图鉴灵玉必须严格按表入账");

            // 云端冲突合并必须单调并集保留双端已解锁图鉴与仙盟魔尊最高伤
            var local = SaveData.CreateFresh(100, 20261206);
            local.HighestStageCleared = 5;
            local.UnlockedBestiaryIds.Add((int)EnemyArchetype.Goblin);
            local.GuildBossBestDamage = 12000;

            var cloud = SaveData.CreateFresh(100, 20261206);
            cloud.HighestStageCleared = 3;
            cloud.UnlockedBestiaryIds.Add((int)EnemyArchetype.BossInfernoLord);
            cloud.GuildBossBestDamage = 28500;

            var merged = SaveData.MergeConflict(local, cloud);
            Assert.Contains((int)EnemyArchetype.Goblin, merged.UnlockedBestiaryIds);
            Assert.Contains((int)EnemyArchetype.BossInfernoLord, merged.UnlockedBestiaryIds);
            Assert.AreEqual(28500, merged.GuildBossBestDamage);
        }

        [Test]
        public void LiveGuildBoss_And_EndlessTower_BossEvery5Floors_WorkCleanly()
        {
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 8080);
            session.UnlockAllFeaturesForInspect();
            session.Battle.DebugEquipFullSet(2);
            session.Battle.RecalcStats(true);

            // 1. 镇魔试炼（九幽焚天魔尊 30 秒实机战，已并入妖窟秘境 idx=4，零虚假仙盟贡献！）
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            int contribBefore = session.Profile.GuildContrib;
            Assert.IsTrue(session.TryEnterDungeon(4, out string fail), fail);
            Assert.AreEqual(BattleMode.DungeonGuildBoss, session.Battle.Mode);
            Assert.AreEqual(1, session.Battle.Enemies.Count);
            Assert.AreEqual(EnemyArchetype.BossInfernoLord, session.Battle.Enemies[0].Type);

            // 跑完 30s 实机战斗，确认结算记录最高伤、发放魂晶+灵玉并解锁一键扫荡（且不产虚假仙盟贡献）
            for (int f = 0; f < 640; f++)
            {
                session.Tick(0.05f);
                if (session.Battle.Mode == BattleMode.MainCampaign) break;
            }
            Assert.AreEqual(BattleMode.MainCampaign, session.Battle.Mode, "镇魔试炼 30s 结束后应自动返回主线");
            Assert.Greater(session.Profile.GuildBossBestDamage, 0, "实机讨伐后必须记录镇魔试炼历史最高伤害");
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soulBefore);
            Assert.Greater(session.GetCurrency(CurrencyType.Jade), jadeBefore);
            Assert.AreEqual(contribBefore, session.Profile.GuildContrib, "移除假仙盟后镇魔试炼不应再发虚假仙盟贡献");
            Assert.IsTrue(session.CanSweepDungeon(4, out _, out _), "首战镇魔试炼留档后应解锁一键扫荡");

            // 2. 无尽剑塔第 5 层与第 10 层必出独立章节首领
            Assert.IsTrue(session.Battle.EnterDungeon(BattleMode.DungeonEndlessTower, 5));
            Assert.IsTrue(session.Battle.Enemies.Exists(e => e.IsBoss && e.Type == EnemyArchetype.BossFrostPuppet),
                "无尽剑塔第 5 层必须登台第 5 章独立首领【玄冰剑傀主】！");

            Assert.IsTrue(session.Battle.EnterDungeon(BattleMode.DungeonEndlessTower, 10));
            Assert.IsTrue(session.Battle.Enemies.Exists(e => e.IsBoss && e.Type == EnemyArchetype.BossBoneShaman),
                "无尽剑塔第 10 层必须轮换登台第 4 章独立首领【白骨毒巫王】！");
        }
    }
}
