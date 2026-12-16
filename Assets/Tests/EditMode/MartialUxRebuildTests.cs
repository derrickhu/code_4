using System;
using NUnit.Framework;
using ShadowForge.Sim;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.34 武学殿 4 页签直觉重构与零困惑交互回归测试：
    /// 1. 符文刻印抽满碎片即刻自动突破升级并实涨战力（消灭「抽完攻击+0」断层）；
    /// 2. 流派预览零副作用预演战力变化 + 按流派定向一键升级 + 一键配齐流派推荐 5 枚符文；
    /// 3. 经脉赐福实时预览战力增量 0 误差 + 按当前流派定制权重一键加点；
    /// 4. 4 页签主线/日常精确路由（0流派心法 / 1技能符文 / 2经脉赐福 / 3槽位强化）。
    /// </summary>
    public sealed class MartialUxRebuildTests
    {
        [Test]
        public void Engraving_AutoUpgradesRunesAndImmediatelyRaisesPower()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3401);
            session.AddCurrency(CurrencyType.Jade, 600);

            int totalRuneLvBefore = 0;
            for (int i = 0; i < 15; i++) totalRuneLvBefore += Math.Max(1, session.Profile.RuneLevels[i]) - 1;
            int powerBefore = session.Battle.Stats.TotalPower;

            Assert.IsTrue(session.TryEngraveRunes(true, false, out var drops, out int levelsGained, out int powerDelta));
            Assert.AreEqual(10, drops.Count);
            Assert.Greater(levelsGained, 0, "10-pull engraving must auto-upgrade runes once shard threshold is reached");
            Assert.Greater(powerDelta, 0, "Auto-upgraded runes from engraving must immediately increase TotalPower");

            int totalRuneLvAfter = 0;
            for (int i = 0; i < 15; i++) totalRuneLvAfter += Math.Max(1, session.Profile.RuneLevels[i]) - 1;
            Assert.AreEqual(totalRuneLvBefore + levelsGained, totalRuneLvAfter);
            Assert.AreEqual(powerBefore + powerDelta, session.Battle.Stats.TotalPower);
        }

        [Test]
        public void SpecPreviewAndRecommendedRunes_ZeroSideEffectsAndExactPowerPreview()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3402);
            session.AddCurrency(CurrencyType.TalentScroll, 30);

            // 给狂刃(0) 与墨风(1) 各点几级不同节点，确认预览战力预演零副作用且与真实启用完全一致
            Assert.IsTrue(session.OneKeyUpgradeSpec(0) > 0);
            session.AddCurrency(CurrencyType.TalentScroll, 50);
            Assert.IsTrue(session.OneKeyUpgradeSpec(1) > 0);

            int specBefore = session.Profile.ActiveSpecIndex;
            int pwrBefore = session.Battle.Stats.TotalPower;
            int predictedDelta = session.PreviewSpecSwitchPowerDelta(1);
            Assert.AreEqual(specBefore, session.Profile.ActiveSpecIndex, "PreviewSpecSwitchPowerDelta must not mutate ActiveSpecIndex");
            Assert.AreEqual(pwrBefore, session.Battle.Stats.TotalPower, "PreviewSpecSwitchPowerDelta must not mutate live stats");

            Assert.IsTrue(session.SwitchActiveSpec(1));
            Assert.AreEqual(pwrBefore + predictedDelta, session.Battle.Stats.TotalPower, "Predicted spec switch power delta must match actual switch");

            // 一键套用墨风推荐 5 枚符文，校验每枚符文 RecommendedSpec 均精确等于 1（墨风）
            session.ApplyRecommendedRunesForSpec(1);
            for (int sk = 0; sk < 5; sk++)
            {
                int rIdx = session.Profile.SkillRunes[sk];
                var rDef = SkillAndTalentConfig.GetRune((SkillId)sk, rIdx);
                Assert.AreEqual(1, rDef.RecommendedSpec, $"Skill {(SkillId)sk} recommended rune must belong to spec 1");
            }
        }

        [Test]
        public void Blessing_PreviewPowerDeltaMatchesActualApplyAndSpecPrioritiesDistinct()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 3403);
            session.Battle.DebugEquipFullSet(2);
            session.Profile.RealmLevel = 3; // 额外赐福点保证充裕
            session.Battle.RecalcStats();

            Assert.GreaterOrEqual(session.GetFreeBlessingPoints(), 6);
            int[] deltas = { 2, 0, 1, 2, 1, 0, 0, 0 };
            int pwrBefore = session.Battle.Stats.TotalPower;
            int previewDelta = session.PreviewBlessingAllocationPowerDelta(deltas);
            Assert.Greater(previewDelta, 0);
            Assert.AreEqual(pwrBefore, session.Battle.Stats.TotalPower, "Blessing preview must have zero side effects");

            Assert.IsTrue(session.TryApplyBlessingAllocation(deltas));
            Assert.AreEqual(pwrBefore + previewDelta, session.Battle.Stats.TotalPower, "Previewed blessing power delta must equal actual gain");

            // 三流派经脉一键配点首项各异（狂刃=暴击3，墨风=攻速6，霸体=生命2）
            Assert.AreEqual(3, GameSession.GetBlessingPriorityForSpec(0)[0]);
            Assert.AreEqual(6, GameSession.GetBlessingPriorityForSpec(1)[0]);
            Assert.AreEqual(2, GameSession.GetBlessingPriorityForSpec(2)[0]);
        }

        [Test]
        public void Martial3TabAndSlotForgeRoutes_MatchCleanQuestAndDailyActivityMapping()
        {
            Assert.IsTrue(QuestGoalRegistry.TryGetRoute(QuestGoalType.StudyTalent, out var rTalent));
            Assert.IsTrue(QuestGoalRegistry.TryGetRoute(QuestGoalType.UpgradeRuneTotal, out var rRune));
            Assert.IsTrue(QuestGoalRegistry.TryGetRoute(QuestGoalType.UseHeroSkill, out var rHeroSkill));
            Assert.IsTrue(QuestGoalRegistry.TryGetRoute(QuestGoalType.AllocateBlessing, out var rBless));
            Assert.IsTrue(QuestGoalRegistry.TryGetRoute(QuestGoalType.EnhanceAnySlot, out var rEnh));

            Assert.AreEqual(3, rTalent.DrawerId, "StudyTalent -> Martial (3)");
            Assert.AreEqual(1, rTalent.SubTab, "StudyTalent -> tab 1 (流派心法)");
            Assert.AreEqual(3, rRune.DrawerId, "UpgradeRuneTotal -> Martial (3)");
            Assert.AreEqual(2, rRune.SubTab, "UpgradeRuneTotal -> tab 2 (藏经阁)");
            Assert.AreEqual(3, rHeroSkill.DrawerId, "UseHeroSkill -> Martial (3)");
            Assert.AreEqual(0, rHeroSkill.SubTab, "UseHeroSkill -> tab 0 (神技装配)");
            Assert.AreEqual(3, rBless.DrawerId, "AllocateBlessing -> Martial (3)");
            Assert.AreEqual(1, rBless.SubTab, "AllocateBlessing -> tab 1 (流派心法·经脉赐福)");
            Assert.AreEqual(13, rEnh.DrawerId, "EnhanceAnySlot -> DrawerKind.SlotEnhance (13)");
            Assert.AreEqual(0, rEnh.SubTab, "EnhanceAnySlot -> SlotEnhance tab 0");
            Assert.AreEqual(13, GameSession.DailyActivityTasks[2].TargetDrawerId, "Daily enhance task -> SlotEnhance (13)");
            Assert.AreEqual(0, GameSession.DailyActivityTasks[2].TargetSubTab, "Daily enhance task -> SlotEnhance tab 0");
        }
    }
}
