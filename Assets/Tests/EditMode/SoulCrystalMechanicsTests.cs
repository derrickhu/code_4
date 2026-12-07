using System;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.28 魂晶双轨催化（永动底盘 × (1+M)真催化 × 高品幸运 × 聚魂直爆 × 纯IAA日补给）专项数值与爽感验证门禁：
    /// 1. 彻底消灭 1× 白烧：1× 催化必须消耗 1 魂晶、检定 2 件择优并额外化 1 件红晶，严禁与 0 魂晶收益雷同；
    /// 2. 0× 省石囤晶：切换省石后战斗照常挂机爆基础装，魂晶消耗严格为 0；
    /// 3. 倍率阶梯解锁：0/1/2/3/5/10 档位随关卡与世界之树正确解锁，无 3× 锁死残留；
    /// 4. 主动「聚魂直爆」：支持 ×1 / ×5 / ×10 一键泄洪，高品幸运有效拉升史诗+出率，弱装自动静默化红晶不轰炸弹窗；
    /// 5. 纯 IAA 每日观影补给：每日 3 次 ×25 魂晶，跨 UTC+8 零点自动复位；
    /// 6. 量化爽感对比实测：大样本蒙特卡洛对比 0× vs 1× vs 3× vs 10× 史诗+/传说+产出与红晶增速，确保肉眼可感知质变！
    /// </summary>
    public sealed class SoulCrystalMechanicsTests
    {
        [Test]
        public void S1_Catalyst1x_EliminatesWastedBurn_And_ProducesExtraDustAndRolls()
        {
            // 用同一随机种子对比：0× 省石（不耗魂晶）vs 1× 启蒙催化（耗 1 魂晶 -> 2 选 1 择优 + 必额外化 1 件红晶！）
            var s0 = new GameSession(null, new ManualSimClock(1760000000L), 2801);
            var s1 = new GameSession(null, new ManualSimClock(1760000000L), 2801);
            s0.Profile.ForgeLevel = 5; s0.Battle.SetForgeLevel(5);
            s1.Profile.ForgeLevel = 5; s1.Battle.SetForgeLevel(5);
            s0.Battle.DebugEquipFullSet(2);
            s1.Battle.DebugEquipFullSet(2);
            s0.AddCurrency(CurrencyType.SoulStone, 20);
            s1.AddCurrency(CurrencyType.SoulStone, 20);

            Assert.IsTrue(s0.TrySetSoulCatalystMultiplier(0, out _));
            Assert.IsTrue(s1.TrySetSoulCatalystMultiplier(1, out _));
            Assert.AreEqual(0, s0.Battle.SoulDropMultiplier);
            Assert.AreEqual(1, s1.Battle.SoulDropMultiplier);

            int soul0Before = s0.GetCurrency(CurrencyType.SoulStone);
            int soul1Before = s1.GetCurrency(CurrencyType.SoulStone);
            int dust0Before = s0.GetCurrency(CurrencyType.ArcaneDust);
            int dust1Before = s1.GetCurrency(CurrencyType.ArcaneDust);

            // 直接推进战斗击杀第 1 关 Boss 触发 100% 必掉装备事件
            int drops0 = 0, drops1 = 0, catSoulEvents1 = 0, catExtraDust1 = 0;
            s0.Battle.DebugStartBossStageForInspect(1, 0, 0.05f);
            s1.Battle.DebugStartBossStageForInspect(1, 0, 0.05f);
            s0.Battle.Enemies[0].Hp = 1;
            s1.Battle.Enemies[0].Hp = 1;
            for (int i = 0; i < 60; i++)
            {
                s0.Tick(0.05f);
                for (int e = 0; e < s0.Battle.Events.Count; e++)
                    if (s0.Battle.Events[e].Type == BattleEventType.LootDropped) drops0++;

                s1.Tick(0.05f);
                for (int e = 0; e < s1.Battle.Events.Count; e++)
                {
                    var ev = s1.Battle.Events[e];
                    if (ev.Type == BattleEventType.LootDropped)
                    {
                        drops1++;
                        catSoulEvents1 += ev.IntParam;
                        catExtraDust1 += ev.IntParam2;
                    }
                }
                if (drops0 > 0 && drops1 > 0) break;
            }

            Assert.GreaterOrEqual(drops0, 1, "0× 省石模式必须照常打怪爆出基础装备，绝不卡死平 A");
            Assert.AreEqual(0, s0.TodaySoulSpent, "0× 省石模式严禁扣除任何魂晶");
            Assert.GreaterOrEqual(s0.GetCurrency(CurrencyType.SoulStone), soul0Before, "0× 省石模式魂晶只增不减");

            Assert.GreaterOrEqual(drops1, 1);
            Assert.GreaterOrEqual(catSoulEvents1, 1, "1× 催化掉落必须真实触发魂晶催化事件(IntParam >= 1)");
            Assert.Greater(catExtraDust1, 0, "1× 催化必须进行 2 选 1 择优并将多余 1 件转化为正数红晶(IntParam2 > 0)，彻底消灭白烧！");
            Assert.Greater(s1.TodaySoulSpent, 0, "今日魂晶消耗统计必须准确记录");
            Assert.Greater(s1.GetCurrency(CurrencyType.ArcaneDust) - dust1Before, s0.GetCurrency(CurrencyType.ArcaneDust) - dust0Before,
                "相同掉落场景下，1× 催化额外分解红晶必须严格高于 0× 基础掉落");
            Assert.Less(s1.GetCurrency(CurrencyType.SoulStone), soul1Before + 100); // 确认走通消费链路
        }

        [Test]
        public void S2_TierProgression_UnlocksCleanly_UpTo10x_WithNo3xCap()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2802);

            // 开局：0× 省石与 1× 启蒙可用，2×/3×/5×/10× 锁定
            Assert.AreEqual(1, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.IsSoulCatalystTierUnlocked(0, out _));
            Assert.IsTrue(session.IsSoulCatalystTierUnlocked(1, out _));
            Assert.IsFalse(session.IsSoulCatalystTierUnlocked(2, out _));
            Assert.IsFalse(session.TrySetSoulCatalystMultiplier(2, out string err2));
            Assert.IsFalse(string.IsNullOrEmpty(err2));

            // 通 1 关 -> 解锁 2×
            session.Profile.HighestStageCleared = 1;
            Assert.AreEqual(2, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(2, out _));
            Assert.AreEqual(2, session.GetActiveSoulCatalystMultiplier());

            // 通 3 关 -> 解锁 3×
            session.Profile.HighestStageCleared = 3;
            Assert.AreEqual(3, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(3, out _));

            // 树 8 级 -> 解锁 5×
            session.Profile.ForgeLevel = 8;
            Assert.AreEqual(5, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(5, out _));
            Assert.AreEqual(5, session.Battle.SoulDropMultiplier);

            // 树 12 级 -> 解锁 10×（彻底根除旧版 UI/逻辑 3× 锁死）
            session.Profile.ForgeLevel = 12;
            Assert.AreEqual(10, session.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(10, out _));
            Assert.AreEqual(10, session.Battle.SoulDropMultiplier);

            // 随时可一键切回 0× 省石囤晶
            Assert.IsTrue(session.TrySetSoulCatalystMultiplier(0, out _));
            Assert.AreEqual(0, session.GetActiveSoulCatalystMultiplier());
            Assert.AreEqual(0, session.Battle.SoulDropMultiplier);
        }

        [Test]
        public void S3_ActiveSoulBurst_FloodRelief_SmartAntiSpam_And_DustConversion()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2803);
            session.UnlockAllFeaturesForInspect();
            session.Profile.ForgeLevel = 6; session.Battle.SetForgeLevel(6);
            // 穿满高阶强装 + 开启低战自动分解，验证主动聚魂 ×5 绝不乱弹弱装垃圾弹窗！
            session.Battle.DebugEquipFullSet(5);
            session.Battle.RecalcStats(true);
            session.ApplyAutoSettings(a => { a.AutoEquipBetter = false; a.AutoSalvageWorse = true; a.MinKeepRarity = 6; });
            session.AddCurrency(CurrencyType.SoulStone, 20);

            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);

            Assert.IsTrue(session.SummonFromSoulCrystalBurst(5, out var best, out int used, out bool wasEq, out int dustGained, out bool openedModal));
            Assert.AreEqual(5, used, "聚魂 ×5 应精确消耗 5 枚魂晶");
            Assert.AreEqual(soulBefore - 5, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(5, session.TodaySoulSpent);
            Assert.IsNotNull(best);
            Assert.Greater(dustGained, 80, "聚魂 ×5 应把多余 4~5 件装备自动转化为可观红晶");
            Assert.AreEqual(dustBefore + dustGained, session.GetCurrency(CurrencyType.ArcaneDust));
            if (!wasEq && (int)best.Rarity < 6)
                Assert.IsFalse(openedModal, "聚魂抽到弱于现装的常规品质时必须静默化红晶，不得轰炸垃圾分解弹窗");
        }

        [Test]
        public void S4_PureIaaSoulAdSupply_Daily3Cap_And_MidnightReset()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 2804);

            Assert.AreEqual(3, session.DailySoulAdSupplyLeft);
            int totalGained = 0;
            for (int i = 0; i < 3; i++)
            {
                int before = session.GetCurrency(CurrencyType.SoulStone);
                Assert.IsTrue(session.TryClaimSoulAdSupply(out int gained), $"第 {i + 1} 次观影魂晶补给应成功");
                Assert.GreaterOrEqual(gained, 25);
                Assert.AreEqual(before + gained, session.GetCurrency(CurrencyType.SoulStone));
                totalGained += gained;
            }
            Assert.AreEqual(0, session.DailySoulAdSupplyLeft);
            Assert.GreaterOrEqual(totalGained, 75);
            Assert.IsFalse(session.TryClaimSoulAdSupply(out _), "每日 3 次上限后当日不可重复领取");

            // 跨 UTC+8 自然日自动刷新回 3/3
            clock.AdvanceSeconds(86400);
            session.Tick(0.05f);
            Assert.AreEqual(3, session.DailySoulAdSupplyLeft, "跨日后观影魂晶补给必须自动复位至 3 次");
            Assert.AreEqual(0, session.TodaySoulSpent, "跨日后今日魂晶消耗读数必须归零");
        }

        [Test]
        public void S5_MonteCarloFeelBenchmark_0x_vs_1x_vs_3x_vs_10x_QuantifiedAcceleration()
        {
            // 在世界之树 Lv.8（主流中期档位）跑 400 次掉落，定量对比 0× / 1× / 3× / 10× 的橙红太古出率、平均单件战力与红晶产出！
            int[] tiers = { 0, 1, 3, 10 };
            var legOrBetter = new int[tiers.Length];
            var mythicOrBetter = new int[tiers.Length];
            var avgPower = new double[tiers.Length];
            var dustPerDrop = new double[tiers.Length];

            const int samples = 400;
            for (int ti = 0; ti < tiers.Length; ti++)
            {
                int m = tiers[ti];
                var save = SaveData.CreateFresh(1760000000L, 20261208);
                save.ForgeLevel = 8;
                save.StageIndex = 10;
                save.HeroLevel = 25;
                var session = new GameSession(save, new ManualSimClock(1760000000L), 4242 + ti);
                var sim = session.Battle;
                sim.DebugEquipFullSet(3);

                float luck = SimBalance.GetSoulCatalystLuckBonus(m);
                long sumPw = 0;
                int dustStart = sim.ArcaneDust;

                for (int k = 0; k < samples; k++)
                {
                    int rolls = 1 + m;
                    EquipItem best = null;
                    for (int r = 0; r < rolls; r++)
                    {
                        var item = sim.RollEquipDrop(0, luck);
                        if (best == null) best = item;
                        else if (item.Power > best.Power)
                        {
                            sim.SalvageItem(best, true);
                            best = item;
                        }
                        else
                        {
                            sim.SalvageItem(item, true);
                        }
                    }
                    if (best.Rarity >= Rarity.Legendary) legOrBetter[ti]++;
                    if (best.Rarity >= Rarity.Mythic) mythicOrBetter[ti]++;
                    sumPw += best.Power;
                }

                avgPower[ti] = (double)sumPw / samples;
                dustPerDrop[ti] = (double)(sim.ArcaneDust - dustStart) / samples;
                Debug.Log($"[SOUL_FEEL_BENCH] {m,2}x | rolls={1 + m,2} | luck=+{luck * 100:0}% | Leg+={100.0 * legOrBetter[ti] / samples:0.0}% | Mythic+={100.0 * mythicOrBetter[ti] / samples:0.0}% | AvgBestCP={avgPower[ti]:0} | ExtraDust/Drop={dustPerDrop[ti]:0.0}");
            }

            // 严格单调跃升硬门禁：1× > 0×、3× > 1×、10× > 3×，确保每一档魂晶催化都能带来肉眼可感知的爽感质变！
            Assert.Greater(legOrBetter[1], legOrBetter[0], "1× 催化橙装+出率必须显著高于 0× 基础掉落");
            Assert.Greater(legOrBetter[2], legOrBetter[1], "3× 催化橙装+出率必须显著高于 1×");
            Assert.Greater(mythicOrBetter[3], mythicOrBetter[0] * 2, "10× 催化神话红装+出率必须至少为 0× 基础掉落的 2 倍以上");
            Assert.Greater(avgPower[1], avgPower[0], "1× 催化择优单件战力必须严格高于 0×");
            Assert.Greater(avgPower[3], avgPower[2], "10× 催化择优单件战力必须严格高于 3×");
            Assert.AreEqual(0.0, dustPerDrop[0], 0.01);
            Assert.Greater(dustPerDrop[1], 50.0, "1× 催化单次掉落应产出可观额外红晶");
            Assert.Greater(dustPerDrop[3], dustPerDrop[2] * 2.5, "10× 催化单次掉落红晶增速必须大幅领先 3×");
        }
    }
}
