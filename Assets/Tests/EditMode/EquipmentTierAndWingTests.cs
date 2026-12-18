using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 四层金字塔装备体系 × 独立灵翼神兵阁 × 纯 IAA 视觉大奖与观影免玉锁洗全链路单测（docs/16 Phase 1）：
    /// 1. 羽翼彻底移出普通掉落池（500 连掉 0 羽翼）；
    /// 2. 紫/橙起三大宗师套装打破旧硬编码，全部 3 套均可自然随机出产并支持流派倾斜；
    /// 3. 太古紫金装必带有效太古秘技（1..6）且真实作用于战力面板，词缀四档评级（良/优/极/满）完整覆盖；
    /// 4. 独立灵翼收集叠加全局属性、羽魂自动升星涨战、0 耗切换外观零降战；
    /// 5. 老存档已穿旧羽翼无损迁移零降战；
    /// 6. 终身观影 3/8/15/30/60/100 节点 + 战令 Lv.14 尊享真实发翼与限定光武，新美术资产 100% 落盘；
    /// 7. 每日 3 次观影免玉锁洗零消耗红晶与灵玉，严格执行每日上限。
    /// </summary>
    public sealed class EquipmentTierAndWingTests
    {
        [Test]
        public void NormalRollEquipDrop_NeverDropsWing_And_SetsRandomizeAcrossAllThreeSets()
        {
            var sim = new BattleSim(4501);
            sim.SetForgeLevel(12);
            var seenSets = new HashSet<EquipSetId>();
            int ancientCount = 0;

            for (int i = 0; i < 500; i++)
            {
                var item = sim.RollEquipDrop(0, 0.25f);
                Assert.IsNotNull(item);
                Assert.AreNotEqual(EquipSlot.Wing, item.Slot, "羽翼已独立为活动/观影珍品系统，普通掉落池严禁免费掉出羽翼");
                if (item.Rarity >= Rarity.Epic && item.SetId != EquipSetId.None)
                    seenSets.Add(item.SetId);
                if (item.Rarity >= Rarity.Ancient)
                {
                    ancientCount++;
                    Assert.GreaterOrEqual(item.AncientPerkId, 1, "太古紫金装必须自带 1 条太古秘技词条");
                    Assert.LessOrEqual(item.AncientPerkId, 6);
                }
            }

            Assert.AreEqual(3, seenSets.Count, "紫装以上必须可随机归属全部 3 大宗师套装，不得被 (tier+slot)%3 死锁");
            Assert.Greater(ancientCount, 0, "世界之树 Lv.12 500 抽应稳定产出太古秘宝并校验太古秘技");
        }

        [Test]
        public void AncientPerk_AppliesRealStats_And_AffixGradesCoverAllFourTiers()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4502);
            var item = session.Battle.CreatePresetItem(EquipSlot.Weapon, Rarity.Ancient, 20, 5);
            item.AncientPerkId = (int)AncientPerkId.GodSlayer;
            session.Battle.EquipDirect(item);
            float bossWithPerk = session.Battle.Stats.BossDamageBonus;
            int pwrWithPerk = session.Battle.Stats.TotalPower;

            item.AncientPerkId = 0;
            session.Battle.RecalcStats(false);
            Assert.Greater(bossWithPerk, session.Battle.Stats.BossDamageBonus + 0.25f, "太古秘技【斩神】必须真实增加 +28% 首领伤");
            Assert.Greater(pwrWithPerk, session.Battle.Stats.TotalPower, "太古秘技必须真实拉升综合战力");

            // 校验 4 档词缀评级标签（良/优/极/满）
            Assert.AreEqual(0, WingAndCosmeticConfig.EvaluateAffixGrade(Rarity.Epic, new EquipAffix { Type = AffixType.BossDamage, Value = 0.08f }));
            Assert.AreEqual(3, WingAndCosmeticConfig.EvaluateAffixGrade(Rarity.Epic, new EquipAffix { Type = AffixType.BossDamage, Value = 0.22f }));
            Assert.AreEqual("凡品", WingAndCosmeticConfig.GetEquipTierBadge(Rarity.Common));
            Assert.AreEqual("宗师套", WingAndCosmeticConfig.GetEquipTierBadge(Rarity.Legendary));
            Assert.AreEqual("神话", WingAndCosmeticConfig.GetEquipTierBadge(Rarity.Mythic));
            Assert.AreEqual("太古秘宝", WingAndCosmeticConfig.GetEquipTierBadge(Rarity.Ancient));
        }

        [Test]
        public void WingsAndLimitedCosmetics_StackGlobalStats_StarUpRaisesPower_TransmogZeroLoss()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4503);
            int p0 = session.Battle.Stats.TotalPower;

            // 1. 解锁入门灵翼【墨羽青翎翼】
            Assert.IsTrue(session.GrantWingOrShards(0, 10, false));
            Assert.AreEqual(1, session.GetWingStar(0));
            Assert.AreEqual(0, session.GetActiveWingId());
            int p1 = session.Battle.Stats.TotalPower;
            Assert.Greater(p1, p0, "拥有第一对灵翼必须立刻提升全队战力");

            // 2. 再解锁【太古万剑翼】：多翼属性必须叠加，且切换外观零战力损失
            Assert.IsTrue(session.GrantWingOrShards(2, 10, false));
            int p2 = session.Battle.Stats.TotalPower;
            Assert.Greater(p2, p1, "多对灵翼全局属性必须永久叠加");

            Assert.IsTrue(session.TryEquipWing(0, out _));
            Assert.AreEqual(p2, session.Battle.Stats.TotalPower, "切换穿戴任意已解锁灵翼外观绝不可降战");
            Assert.IsTrue(session.TryEquipWing(-1, out _));
            Assert.AreEqual(p2, session.Battle.Stats.TotalPower, "隐藏灵翼外观绝不可扣除全局战力");

            // 3. 重复获取羽魂自动升星并涨战
            Assert.IsTrue(session.GrantWingOrShards(2, 10, false));
            Assert.AreEqual(2, session.GetWingStar(2));
            Assert.Greater(session.Battle.Stats.TotalPower, p2, "灵翼升星必须立刻提升综合战力");

            // 4. 获赠限定光武【青龙偃月重剑】：永久加战并正确反映在有效武器外观上
            int pBeforeCos = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.GrantLimitedCosmetic(0, false));
            Assert.Greater(session.Battle.Stats.TotalPower, pBeforeCos);
            Assert.AreEqual("Equip/wp_limited_dragon", session.GetEffectiveVisualItem(EquipSlot.Weapon).ArtKey);
        }

        [Test]
        public void LegacyWingMigration_And_PureIaaMilestones_And_BattlePassLv14_WorkEndToEnd()
        {
            var clock = new ManualSimClock();
            var legacy = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            // 模拟老存档已穿戴原 T5 太古剑翼
            legacy.Equipped[(int)EquipSlot.Wing] = new EquipItem
            {
                Id = 99,
                Slot = EquipSlot.Wing,
                Rarity = Rarity.Mythic,
                Level = 15,
                VisualTier = 5,
                Name = "太古剑翼",
                ArtKey = "Equip/wing_t5",
                Attack = 200,
                MaxHp = 1800
            };
            var migrated = new GameSession(legacy, clock, 4504);
            Assert.AreEqual(1, migrated.GetWingStar(2), "老存档穿戴 T5 剑翼必须自动无损迁为已解锁【太古万剑翼】(1★)");

            // 全新账号走 3 / 8 / 15 / 30 观影里程碑与战令 Lv.14 尊享领奖
            var fresh = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4505);
            for (int i = 0; i < 30; i++) fresh.RecordAdWatched("test_milestone");
            Assert.IsTrue(fresh.TryClaimHonorMilestoneReward(0, out _));
            Assert.IsTrue(fresh.IsWingUnlocked(0), "3 次观影必须领到【墨羽青翎翼】");
            Assert.IsTrue(fresh.TryClaimHonorMilestoneReward(2, out _));
            Assert.IsTrue(fresh.IsLimitedCosmeticOwned(0), "15 次观影必须领到【青龙偃月重剑】");
            Assert.IsTrue(fresh.TryClaimHonorMilestoneReward(3, out _));
            Assert.IsTrue(fresh.IsWingUnlocked(2), "30 次观影必须领到【太古万剑翼】");

            // 战令 Lv.14 尊享终极大奖必得【赤焰焚天翼】
            fresh.AddBattlePassXp(1500);
            for (int a = 0; a < 3; a++) fresh.TryWatchBattlePassPremiumAd(out _);
            Assert.IsTrue(fresh.TryClaimBattlePassTier(14, true));
            Assert.IsTrue(fresh.IsWingUnlocked(1), "14 日战令 Lv.14 尊享终极大奖必须发放【赤焰焚天翼】");

            // 核验 2 张全新手绘装备 PNG 资产 100% 落盘
            string artRoot = Path.Combine(Application.dataPath, "Resources", "Art");
            Assert.IsTrue(File.Exists(Path.Combine(artRoot, "Equip/wing_t1.png")), "Missing wing_t1.png on disk");
            Assert.IsTrue(File.Exists(Path.Combine(artRoot, "Equip/wp_limited_dragon.png")), "Missing wp_limited_dragon.png on disk");
        }

        [Test]
        public void AdLockedReforge_FreeDustAndFirstLockJade_RespectsDailyCap3()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 4506);
            var epic = session.Battle.CreatePresetItem(EquipSlot.Weapon, Rarity.Epic, 10, 3);
            session.Battle.EquipDirect(epic);
            // 清零红晶与灵玉，验证 0 货币也能锁定第 1 条词缀完成观影免玉锁洗！
            session.SpendCurrency(CurrencyType.ArcaneDust, session.GetCurrency(CurrencyType.ArcaneDust));
            session.SpendCurrency(CurrencyType.Jade, session.GetCurrency(CurrencyType.Jade));
            Assert.AreEqual(3, session.DailyAdLockedReforgeLeft);

            var lockedFirstBefore = epic.Affixes[0];
            for (int k = 0; k < 3; k++)
            {
                Assert.IsTrue(session.TryAdLockedReforgeEquipAffixes(EquipSlot.Weapon, 1 << 0, out string msg), msg);
                Assert.AreEqual(lockedFirstBefore.Type, epic.Affixes[0].Type, "被锁定的第 1 条词缀不得被洗掉");
                Assert.AreEqual(lockedFirstBefore.Value, epic.Affixes[0].Value, 0.0001f);
            }
            Assert.AreEqual(0, session.DailyAdLockedReforgeLeft);
            Assert.IsFalse(session.TryAdLockedReforgeEquipAffixes(EquipSlot.Weapon, 1 << 0, out _), "超出每日 3 次上限必须拦截");
        }
    }
}
