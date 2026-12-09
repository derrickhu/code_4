using System;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.31 魂晶「释放技能消耗」1:1 对标《无尽宝藏》（方案 A1：主线放技耗晶 + 0晶保留免费平A + 首领/秘境免费）专项验收门禁：
    /// 1. 开局 500 魂晶起步，主线释放技能消耗 M 颗魂晶（M = 1/2/3/5/10），同步赋予 M 倍经验与 M 倍掉落（绝不在掉落时二次重复扣晶！）；
    /// 2. 方案 A1 护栏：主线魂晶归 0 后技能停放（TryCastSkill=false / TryTriggerOrbSkill outOfSoul=true），但主角照常免费普攻平 A 砍怪爆装，绝不罚站卡死；
    /// 3. 首领战与全部秘境副本放技能 100% 免费（即使 0 魂晶仍可满技能爆发），通关第 1 关首领稳得 +50 魂晶；
    /// 4. 点击底部中央大球（TryTriggerOrbSkill）即刻挥剑放技能并扣晶，5 档消耗倍数（1/2/3/5/10）正确随关卡/世界之树解锁；
    /// 5. 纯 IAA 每日免费补晶（3 次 × +100，活服双倍联动 +200）与 UTC+8 跨天复位；
    /// 6. 蒙特卡洛 400 抽量化验证：免费平 A (0×) vs 1× / 3× / 10× 魂晶技能增幅的橙/红装爆率与红晶收益单调跃升。
    /// </summary>
    public sealed class SoulCrystalMechanicsTests
    {
        [Test]
        public void S1_SkillCastConsumesSoul_EmpowersExpAndDrops_And_ZeroSoulKeepsFreeBasicAttack()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 3101);
            Assert.AreEqual(500, session.GetCurrency(CurrencyType.SoulStone), "开局魂晶必须 1:1 对齐《无尽宝藏》赠送 500 枚");

            session.Profile.HighestStageCleared = 4;
            session.Profile.ForgeLevel = 5;
            session.Battle.SetForgeLevel(5);
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(3, out _));
            Assert.AreEqual(3, session.Battle.SoulDropMultiplier);

            // 构造主线小怪战场景（Phase = Fighting），验证放技能消耗 3 魂晶并赋予 3× 经验与掉落，且小怪死亡不二次扣晶
            session.Battle.Enemies.Clear();
            var mob = session.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.5f);
            mob.Hp = mob.MaxHp = 500_000;
            // 进入 Fighting 阶段
            session.Tick(0.05f);
            Assert.IsTrue(session.Battle.IsMainMobSkillCostActive);

            int soulBeforeCast = session.GetCurrency(CurrencyType.SoulStone);
            int expBeforeCast = session.Battle.HeroExp;
            session.Battle.Skills[(int)SkillId.HeavySlash].CooldownLeft = 0f;
            Assert.IsTrue(session.Battle.TryCastSkill(SkillId.HeavySlash, true, false, out int spent));
            Assert.AreEqual(3, spent, "3倍模式下释放技能应消耗 3 魂晶");
            Assert.AreEqual(soulBeforeCast - 3, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(3, session.Battle.ActiveSoulSkillMult);
            Assert.Greater(session.Battle.HeroExp, expBeforeCast, "放技能耗晶应即时给经验反馈");

            // 击杀该小怪：验证经验翻 3 倍、且绝不再次扣魂晶！
            int soulBeforeKill = session.GetCurrency(CurrencyType.SoulStone);
            int expBeforeKill = session.Battle.HeroExp;
            int lvBeforeKill = session.Battle.HeroLevel;
            mob.Hp = 1;
            session.Battle.AutoCastSkills = false; // 暂停自动放技，隔离击杀瞬间是否误扣魂晶
            for (int i = 0; i < 40 && !mob.Dead; i++) session.Tick(0.05f);
            Assert.IsTrue(mob.Dead);
            Assert.AreEqual(soulBeforeKill, session.GetCurrency(CurrencyType.SoulStone), "击杀普通小怪严禁二次重复扣魂晶！");
            int expDelta = session.Battle.HeroLevel > lvBeforeKill ? 999 : (session.Battle.HeroExp - expBeforeKill);
            Assert.GreaterOrEqual(expDelta, 30, "3倍魂晶技能增幅下，击杀小怪经验必须达到基础 10 的 3 倍 (>=30)！");

            // 方案 A1 核心护栏：把魂晶清零，验证技能停放但免费普攻平 A 照常砍怪击杀！
            int curSoul = session.GetCurrency(CurrencyType.SoulStone);
            session.SpendCurrency(CurrencyType.SoulStone, curSoul);
            Assert.AreEqual(0, session.GetCurrency(CurrencyType.SoulStone));
            Assert.IsTrue(session.Battle.IsSkillStarvedOfSoul);

            session.Battle.AutoCastSkills = true;
            session.Battle.Enemies.Clear();
            var mobZero = session.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.4f);
            mobZero.Hp = mobZero.MaxHp = 50;
            session.Battle.Skills[(int)SkillId.HeavySlash].CooldownLeft = 0f;

            Assert.IsFalse(session.Battle.TryCastSkill(SkillId.HeavySlash, true), "0 魂晶时主线严禁释放技能");
            Assert.IsFalse(session.TryTriggerOrbSkill(out _, out bool outOfSoul, out _));
            Assert.IsTrue(outOfSoul, "0 魂晶点底部大球必须返回 outOfSoul=true 以引导免费补充魂晶");

            bool sawBasicAttack = false;
            bool sawSkillCast = false;
            for (int i = 0; i < 60 && !mobZero.Dead; i++)
            {
                session.Tick(0.05f);
                for (int e = 0; e < session.Battle.Events.Count; e++)
                {
                    if (session.Battle.Events[e].Type == BattleEventType.HeroAttack) sawBasicAttack = true;
                    if (session.Battle.Events[e].Type == BattleEventType.HeroSkill) sawSkillCast = true;
                }
            }
            Assert.IsTrue(sawBasicAttack, "方案 A1：0 魂晶时主角必须照常执行免费普攻平 A，绝不卡死罚站！");
            Assert.IsFalse(sawSkillCast, "方案 A1：0 魂晶时主线刷怪必须停放主动技能！");
            Assert.IsTrue(mobZero.Dead, "方案 A1：0 魂晶时免费普攻平 A 必须能够正常击杀小怪推进进度！");
        }

        [Test]
        public void S2_BossAndDungeonSkills_Are100PercentFree_EvenAtZeroSoul_AndBossGrants50Soul()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 3102);
            session.SpendCurrency(CurrencyType.SoulStone, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(0, session.GetCurrency(CurrencyType.SoulStone));

            // 1. 关底 Boss 战：即使 0 魂晶也 100% 免费放技能，击败第 1 关 Boss 奖励 >=50 魂晶！
            session.Battle.DebugStartBossStageForInspect(1, 0, 0.05f);
            Assert.IsFalse(session.Battle.IsMainMobSkillCostActive);
            Assert.IsFalse(session.Battle.IsSkillStarvedOfSoul);

            session.Battle.Skills[(int)SkillId.HeavySlash].CooldownLeft = 0f;
            Assert.IsTrue(session.Battle.TryCastSkill(SkillId.HeavySlash, true, false, out int bossSpent),
                "首领战 0 魂晶也必须允许免费释放技能！");
            Assert.AreEqual(0, bossSpent, "首领战放技能消耗魂晶必须严格为 0");

            // 击杀第 1 关首领校验 +50 通关魂晶
            session.Battle.Enemies[0].Hp = 1;
            for (int i = 0; i < 60 && session.Battle.StageIndex == 1; i++)
                session.Tick(0.05f);
            Assert.GreaterOrEqual(session.GetCurrency(CurrencyType.SoulStone), 50, "击败第 1 关妖王必须获得对齐《无尽宝藏》的 +50 魂晶以上奖励");

            // 2. 秘境副本：0 魂晶也能免费放技能！
            session.SpendCurrency(CurrencyType.SoulStone, session.GetCurrency(CurrencyType.SoulStone));
            session.UnlockAllFeaturesForInspect();
            Assert.IsTrue(session.TryEnterDungeon(0, out _));
            for (int i = 0; i < 30 && session.Battle.Phase == BattlePhase.DungeonIntro; i++)
                session.Tick(0.05f);
            Assert.IsFalse(session.Battle.IsMainMobSkillCostActive);
            Assert.IsFalse(session.Battle.IsSkillStarvedOfSoul);
            session.Battle.Skills[(int)SkillId.HeavySlash].CooldownLeft = 0f;
            Assert.IsTrue(session.Battle.TryCastSkill(SkillId.HeavySlash, true, false, out int dgSpent),
                "秘境副本 0 魂晶也必须允许免费释放技能！");
            Assert.AreEqual(0, dgSpent, "秘境副本放技能消耗魂晶必须严格为 0");
        }

        [Test]
        public void S3_OrbTap_CastsSkillImmediately_And_TiersUnlockCleanlyUpTo10x()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 3103);

            // 1. 阶梯解锁（1/2/3/5/10 倍）
            Assert.AreEqual(1, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.IsSoulCatalystTierUnlocked(1, out _));
            Assert.IsFalse(session.IsSoulCatalystTierUnlocked(2, out _));
            Assert.IsFalse(session.TrySetSoulCatalystMultiplier(2, out string err2));
            Assert.IsFalse(string.IsNullOrEmpty(err2));

            session.Profile.HighestStageCleared = 1;
            Assert.AreEqual(2, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(2, out _));

            session.Profile.HighestStageCleared = 3;
            Assert.AreEqual(3, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(3, out _));

            session.Profile.ForgeLevel = 8;
            Assert.AreEqual(5, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(5, out _));

            session.Profile.ForgeLevel = 12;
            Assert.AreEqual(10, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(10, out _));
            Assert.AreEqual(10, session.Battle.SoulDropMultiplier);

            // 2. 点击底部大球立即放技能并扣 10 魂晶（即使技能正在冷却也能瞬发破空焰斩！）
            session.Battle.Enemies.Clear();
            var mob = session.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.8f);
            mob.Hp = mob.MaxHp = 500_000;
            session.Battle.Skills[(int)SkillId.HeavySlash].CooldownLeft = 2.5f;
            int beforeOrb = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.TryTriggerOrbSkill(out int spent, out bool outOfSoul, out bool noEnemy));
            Assert.IsFalse(outOfSoul);
            Assert.IsFalse(noEnemy);
            Assert.AreEqual(10, spent);
            Assert.AreEqual(beforeOrb - 10, session.GetCurrency(CurrencyType.SoulStone));
        }

        [Test]
        public void S4_DailySoulAdSupply_Gives100x3_And_ResetsAtMidnight()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 3104);

            Assert.AreEqual(3, session.DailySoulAdSupplyLeft);
            for (int i = 0; i < 3; i++)
            {
                int before = session.GetCurrency(CurrencyType.SoulStone);
                Assert.IsTrue(session.TryClaimSoulAdSupply(out int gained), $"第 {i + 1} 次免费补晶应成功");
                Assert.AreEqual(GameSession.SoulAdSupplyBaseAmount, gained);
                Assert.AreEqual(100, gained);
                Assert.AreEqual(before + gained, session.GetCurrency(CurrencyType.SoulStone));
            }
            Assert.AreEqual(0, session.DailySoulAdSupplyLeft);
            Assert.IsFalse(session.TryClaimSoulAdSupply(out _), "每日 3 次上限后当日不得重复领取");

            clock.AdvanceSeconds(86400);
            DailyResetService.ApplyIfNeeded(session.Profile, clock);
            Assert.AreEqual(3, session.DailySoulAdSupplyLeft, "跨 UTC+8 零点后免费补晶次数必须自动重置为 3 次");
        }

        [Test]
        public void S5_MonteCarlo_SoulSkillMultiplier_FeelBenchmark()
        {
            const int N = 400;
            int[] tiers = { 0, 1, 3, 10 };
            double[] legPlusRate = new double[tiers.Length];
            double[] mythicPlusRate = new double[tiers.Length];
            double[] avgPower = new double[tiers.Length];
            double[] dustPerDrop = new double[tiers.Length];

            for (int ti = 0; ti < tiers.Length; ti++)
            {
                int m = tiers[ti];
                var sim = new BattleSim(4100 + m * 17);
                sim.SetForgeLevel(8);
                int legPlus = 0, mythicPlus = 0;
                long sumPow = 0, sumDust = 0;
                float luck = SimBalance.GetSoulCatalystLuckBonus(m);
                for (int n = 0; n < N; n++)
                {
                    int rolls = 1 + m;
                    int dustBefore = sim.ArcaneDust;
                    EquipItem best = null;
                    for (int r = 0; r < rolls; r++)
                    {
                        var it = sim.RollEquipDrop(0, luck);
                        if (best == null) best = it;
                        else if (it.Power > best.Power) { sim.SalvageItem(best, true); best = it; }
                        else sim.SalvageItem(it, true);
                    }
                    sumDust += Math.Max(0, sim.ArcaneDust - dustBefore);
                    sumPow += best.Power;
                    if (best.Rarity >= Rarity.Legendary) legPlus++;
                    if (best.Rarity >= Rarity.Mythic) mythicPlus++;
                }
                legPlusRate[ti] = 100.0 * legPlus / N;
                mythicPlusRate[ti] = 100.0 * mythicPlus / N;
                avgPower[ti] = (double)sumPow / N;
                dustPerDrop[ti] = (double)sumDust / N;
                Debug.Log($"[SOUL_SKILL_BENCH] {m,2}x | Leg+={legPlusRate[ti],5:0.1}% | Mythic+={mythicPlusRate[ti],5:0.1}% | AvgBestCP={avgPower[ti],8:0} | ExtraDust/Drop={dustPerDrop[ti],6:0.1}");
            }

            Assert.Greater(legPlusRate[1], legPlusRate[0] + 10.0, "1× 魂晶技能增幅的传说+出率必须显著高于免费平 A (0×)");
            Assert.Greater(legPlusRate[2], legPlusRate[1] + 5.0, "3× 魂晶技能增幅的传说+出率必须显著高于 1×");
            Assert.Greater(mythicPlusRate[3], mythicPlusRate[2] + 8.0, "10× 魂晶技能增幅的神话+出率必须大幅高于 3×");
            Assert.Greater(avgPower[1], avgPower[0], "1× 择优单件战力必须严格高于免费平 A");
            Assert.Greater(avgPower[3], avgPower[2], "10× 择优单件战力必须严格高于 3×");
        }
    }
}
