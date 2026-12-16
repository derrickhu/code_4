using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShadowForge.Sim;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 循序渐进零跳步主线与无尽递进任务链 + 全 10 大系统联动回归测试门禁：
    /// 1. 强校验前 200 条任务（主线 43 条 + 无尽递进 157 条）中：
    ///    - 世界之树升级严格 +1（2→3→4→5→6→...→20，绝不跳过 5 级或任何一级）；
    ///    - 挑战首领通关严格 +1（1→2→3→4→5→6→7→8→9→...，绝不跳过第 4 关或任何一关）；
    ///    - 境界渡劫突破严格 +1（1→2→3→4→5→6→...→23，绝不跳境）；
    ///    - 标题全部 <= 12 字适配单行主线任务条。
    /// 2. 强校验全部 10 大核心系统均由明确主线节点解锁，且 9 大可交互系统解锁后紧跟实操联动任务与一键直达路由。
    /// 3. 强校验全部 12 种新增系统联动目标均可通过真实操作推进，且老存档兼容兜底与双端合档零软锁。
    /// </summary>
    public sealed class QuestContinuityTests
    {
        [Test]
        public void MainAndEndlessQuests_StrictPlusOne_ZeroSkip_Across200Quests()
        {
            var forgeTargets = new List<int>();
            var stageTargets = new List<int>();
            var realmTargets = new List<int>();

            int prevForge = 1;
            int prevStage = 0;
            int prevRealm = 0;

            for (int idx = 0; idx < 200; idx++)
            {
                var q = MetaConfig.GetQuestDef(idx);
                Assert.IsNotNull(q, $"任务索引 {idx} 不得为 null（第 43 条之后应无缝进入无尽递进任务链）");
                Assert.AreEqual(idx + 1, q.Id, $"任务 ID 必须严格递增：idx={idx}");
                Assert.IsFalse(string.IsNullOrEmpty(q.Title), $"Q{q.Id} 标题不能为空");
                Assert.LessOrEqual(q.Title.Length, 12, $"Q{q.Id} 标题【{q.Title}】超过 12 字，会在主线栏折行");
                Assert.Greater(q.TargetValue, 0, $"Q{q.Id} 目标值必须 > 0");
                Assert.Greater(q.RewardAmount, 0, $"Q{q.Id} 奖励值必须 > 0");
                Assert.IsTrue(q.CumulativeFromProfile, $"Q{q.Id} 必须使用累计型防软锁计数");

                if (q.GoalType == QuestGoalType.UpgradeForgeLevel)
                {
                    Assert.AreEqual(prevForge + 1, q.TargetValue,
                        $"世界之树主线发生跳级！前一个目标是 {prevForge} 级，Q{q.Id}【{q.Title}】却跳到了 {q.TargetValue} 级");
                    prevForge = q.TargetValue;
                    forgeTargets.Add(q.TargetValue);
                }
                else if (q.GoalType == QuestGoalType.ClearStage)
                {
                    Assert.AreEqual(prevStage + 1, q.TargetValue,
                        $"挑战首领主线发生跳关！前一个目标是第 {prevStage} 关，Q{q.Id}【{q.Title}】却跳到了第 {q.TargetValue} 关");
                    prevStage = q.TargetValue;
                    stageTargets.Add(q.TargetValue);
                }
                else if (q.GoalType == QuestGoalType.RealmBreakthrough)
                {
                    Assert.AreEqual(prevRealm + 1, q.TargetValue,
                        $"境界渡劫主线发生跳境！前一个目标是 {prevRealm} 境，Q{q.Id}【{q.Title}】却跳到了 {q.TargetValue} 境");
                    prevRealm = q.TargetValue;
                    realmTargets.Add(q.TargetValue);
                }
            }

            // 显式核验用户反馈的关键节点与全满级覆盖
            CollectionAssert.Contains(forgeTargets, 5, "必须包含【世界之树升至 5 级】任务");
            Assert.AreEqual(MetaConfig.MaxForgeLevel, prevForge, "前 200 条任务应完整覆盖世界之树 2→20 全满级");
            CollectionAssert.Contains(stageTargets, 4, "必须包含【通关第 4 关】任务");
            Assert.GreaterOrEqual(prevStage, 35, "前 200 条任务应无缝递进至第 35 关以上");
            CollectionAssert.Contains(realmTargets, 2, "必须包含【突破至第 2 境】任务");
            Assert.AreEqual(MetaConfig.Realms.Length - 1, prevRealm, "前 200 条任务应完整覆盖全部 35 阶境界突破");
        }

        [Test]
        public void AllTenFeatures_ExplicitlyUnlocked_And_FollowedByHandsOnGuidedQuest()
        {
            var unlockIdxByFeature = new Dictionary<FeatureId, int>();
            for (int i = 0; i < MetaConfig.MainQuests.Length; i++)
            {
                var q = MetaConfig.MainQuests[i];
                if (q.UnlockFeatureId >= 0)
                {
                    var f = (FeatureId)q.UnlockFeatureId;
                    Assert.IsFalse(unlockIdxByFeature.ContainsKey(f), $"功能 {f} 在主线中被重复解锁");
                    unlockIdxByFeature[f] = i;
                }
            }

            // 1. 9 大现行真实系统全部有明确主线解锁节点 + 完整说明卡信息（已移除纯单机假仙盟 Guild）
            Assert.IsFalse(unlockIdxByFeature.ContainsKey(FeatureId.Guild), "纯单机假仙盟已移除，主线不得再解锁 Guild");
            foreach (FeatureId f in Enum.GetValues(typeof(FeatureId)))
            {
                if (f == FeatureId.Guild) continue;
                Assert.IsTrue(unlockIdxByFeature.ContainsKey(f), $"主线任务链缺少系统 {f} 的明确解锁节点");
                GameSession.GetFeatureDetailInfo(f, out string nm, out string hint, out string ic,
                    out string b1, out string b2, out int targetDrawer);
                Assert.IsFalse(string.IsNullOrEmpty(nm), $"{f} 名称不能为空");
                Assert.IsFalse(string.IsNullOrEmpty(hint), $"{f} 解锁提示不能为空");
                Assert.IsFalse(string.IsNullOrEmpty(ic), $"{f} 图标不能为空");
                Assert.IsFalse(string.IsNullOrEmpty(b1), $"{f} 说明1不能为空");
                Assert.IsFalse(string.IsNullOrEmpty(b2), $"{f} 说明2不能为空");
                Assert.GreaterOrEqual(targetDrawer, 1, $"{f} 目标抽屉 ID 无效");
                Assert.LessOrEqual(targetDrawer, 10, $"{f} 目标抽屉 ID 越界");
            }

            // 2. 9 大可交互殿堂/系统解锁后，均在后续主线紧跟对应的实操联动任务与一键直达路由
            var routedFeaturesAfterUnlock = new HashSet<FeatureId>();
            for (int i = 0; i < MetaConfig.MainQuests.Length; i++)
            {
                var q = MetaConfig.MainQuests[i];
                if (GameSession.GetQuestTargetRoute(q, out int reqFeat, out int drawerId, out int subTab))
                {
                    Assert.GreaterOrEqual(reqFeat, 0, $"Q{q.Id} 路由必须声明前置功能");
                    Assert.GreaterOrEqual(drawerId, 1, $"Q{q.Id} drawerId 无效");
                    Assert.LessOrEqual(drawerId, 13, $"Q{q.Id} drawerId 越界");
                    var f = (FeatureId)reqFeat;
                    Assert.Greater(i, unlockIdxByFeature[f],
                        $"Q{q.Id}【{q.Title}】出现在系统 {f} 解锁节点（Q{unlockIdxByFeature[f] + 1}）之前，会导致引导顺序倒置！");
                    routedFeaturesAfterUnlock.Add(f);
                }
            }

            FeatureId[] requiredHandsOn =
            {
                FeatureId.Furnace, FeatureId.MartialHall, FeatureId.Realm,
                FeatureId.Shop, FeatureId.Dungeon, FeatureId.SpiritCabinet,
                FeatureId.SectHall, FeatureId.Arena
            };
            foreach (var f in requiredHandsOn)
            {
                Assert.IsTrue(routedFeaturesAfterUnlock.Contains(f),
                    $"系统 {f} 解锁后缺少紧随其后的实操联动引导任务与一键直达路由");
            }
        }

        static GameSession CreateBossReadySessionAtStage(ManualSimClock clock, int stageIdx, int questIdx)
        {
            var sd = SaveData.CreateFresh(clock.UtcNowSeconds, 20261206);
            sd.StageIndex = stageIdx;
            sd.HighestStageCleared = Math.Max(0, stageIdx - 1);
            sd.CurrentQuestIndex = questIdx;
            var sess = new GameSession(sd, clock, 20261206 + stageIdx);
            for (int w = 0; w < BattleSim.WavesPerStage; w++)
            {
                for (int t = 0; t < 50 && sess.Battle.Phase != BattlePhase.Fighting; t++)
                    sess.Tick(0.1f);
                sess.Battle.GmInstantClearCurrentWave();
                for (int t = 0; t < 25; t++)
                    sess.Tick(0.1f);
            }
            return sess;
        }

        [Test]
        public void StageBossChallenge_FtueGatesStage1And2_NeverBlocksStage3Plus()
        {
            var clock = new ManualSimClock(1760000000L);

            // Stage 1: CurrentQuestIndex < 6 时仍保持 FTUE 引导拦截
            var s1 = CreateBossReadySessionAtStage(clock, 1, 3);
            Assert.IsFalse(s1.CanChallengeCurrentStageBoss(out _), "第 1 关在 Q07 前应保留新手引导门控");
            s1.Profile.CurrentQuestIndex = 6;
            Assert.IsTrue(s1.CanChallengeCurrentStageBoss(out _), "第 1 关到 Q07 且清完 5 波应可挑首领");

            // Stage 2: CurrentQuestIndex < 10 时保留 FTUE 引导拦截
            var s2 = CreateBossReadySessionAtStage(clock, 2, 8);
            Assert.IsFalse(s2.CanChallengeCurrentStageBoss(out _), "第 2 关在 Q11 前应保留新手引导门控");
            s2.Profile.CurrentQuestIndex = 10;
            Assert.IsTrue(s2.CanChallengeCurrentStageBoss(out _), "第 2 关到 Q11 且清完 5 波应可挑首领");

            // Stage 3+: 绝不被世界之树倒计时或支线任务卡死挑王，同时主线仍按 3→4→5→6 顺推并累计自动完成！
            for (int st = 3; st <= 6; st++)
            {
                var sx = CreateBossReadySessionAtStage(clock, st, 12); // 即使玩家先推了关、主线停在前期
                Assert.IsTrue(sx.CanChallengeCurrentStageBoss(out _),
                    $"第 {st} 关不应被主线倒计时/支线强锁导致无法挑战首领");
            }
        }

        [Test]
        public void MultiSystemActionLinkage_RealActionsCompleteAllNewQuestTypes_ZeroSoftLock()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 20261206);
            session.UnlockAllFeaturesForInspect();
            session.AddCurrency(CurrencyType.Gold, 500000);
            session.AddCurrency(CurrencyType.ArcaneDust, 50000);
            session.AddCurrency(CurrencyType.EnhanceStone, 5000);
            session.AddCurrency(CurrencyType.TalentScroll, 500);
            session.AddCurrency(CurrencyType.SummonTicket, 30);
            session.AddCurrency(CurrencyType.Jade, 5000);
            session.Profile.RealmLevel = 2;
            session.Profile.HighestStageCleared = 6;
            session.Profile.RuneShards[0] = 50; // 给 0 号技能 0 号符文足够碎片
            session.GrantStarterSpiritGiftIfEligible(false);

            // 逐个把当前主线定位到 12 个新增联动目标所在的主线索引，验证真实操作立刻推进进度并可领奖
            AssertQuestActionCompletes(session, QuestGoalType.StudyTalent, () => Assert.IsTrue(session.TryUpgradeTalentNode(0)));
            AssertQuestActionCompletes(session, QuestGoalType.AllocateBlessing, () =>
            {
                var alloc = new int[8];
                alloc[0] = 1;
                Assert.IsTrue(session.TryApplyBlessingAllocation(alloc));
            });
            AssertQuestActionCompletes(session, QuestGoalType.ClaimShopGift, () => Assert.IsTrue(session.TryClaimDailyFreeGift(0)));
            AssertQuestActionCompletes(session, QuestGoalType.ClearDungeon, () => Assert.IsTrue(session.TryEnterDungeon(0)));
            AssertQuestActionCompletes(session, QuestGoalType.ExploreCavern, () => Assert.IsTrue(session.TryExploreCavern(false, out _, out _)));
            AssertQuestActionCompletes(session, QuestGoalType.SummonSpirit, () =>
            {
                Assert.IsTrue(session.TrySummonSpiritDetailed(false, out var pulls));
                Assert.IsNotNull(pulls);
                Assert.Greater(pulls.Count, 0);
            });
            AssertQuestActionCompletes(session, QuestGoalType.UpgradeSpirit, () => Assert.IsTrue(session.TryLevelUpSpirit(0)));
            AssertQuestActionCompletes(session, QuestGoalType.SectSignIn, () => Assert.IsTrue(session.TryClaimDailySignIn()));
            AssertQuestActionCompletes(session, QuestGoalType.ArenaChallenge, () => Assert.IsTrue(session.TryChallengeArenaRival(0, out _, out _, out _)));
            AssertQuestActionCompletes(session, QuestGoalType.DemonTrial, () => Assert.IsTrue(session.TryChallengeGuildBoss(out _, out _, out _)));
            AssertQuestActionCompletes(session, QuestGoalType.UseHeroSkill, () => Assert.IsTrue(session.TryUpgradeHeroSkill(0)));
            AssertQuestActionCompletes(session, QuestGoalType.UpgradeRuneTotal, () => Assert.IsTrue(session.TryUpgradeRune(SkillId.Whirlwind, 0)));

            // 校验累计计数均已 > 0，且双端合档 SaveData.MergeConflict 严格单调取大不回退
            Assert.GreaterOrEqual(session.Profile.TotalShopClaims, 1);
            Assert.GreaterOrEqual(session.Profile.TotalDungeonRuns, 1);
            Assert.GreaterOrEqual(session.Profile.TotalCavernExplores, 1);
            Assert.GreaterOrEqual(session.Profile.TotalSpiritSummons, 1);
            Assert.GreaterOrEqual(session.Profile.TotalArenaBattles, 1);
            Assert.GreaterOrEqual(session.Profile.GetExtInt("total_demon_trials", 0), 1);

            var local = session.ExportSave();
            var olderCloud = SaveData.CreateFresh(clock.UtcNowSeconds, 20261206);
            olderCloud.TotalShopClaims = 5;
            olderCloud.SetExtInt("total_demon_trials", 4, monotonicMax: true);
            var merged = SaveData.MergeConflict(local, olderCloud);
            Assert.AreEqual(5, merged.TotalShopClaims);
            Assert.AreEqual(local.TotalDungeonRuns, merged.TotalDungeonRuns);
            Assert.AreEqual(local.TotalCavernExplores, merged.TotalCavernExplores);
            Assert.AreEqual(local.TotalSpiritSummons, merged.TotalSpiritSummons);
            Assert.AreEqual(local.TotalArenaBattles, merged.TotalArenaBattles);
            Assert.AreEqual(4, merged.GetExtInt("total_demon_trials", 0));
        }

        [Test]
        public void LegacySaveAndWorldTreeLv4Unlock_SeamlessProgressionWithoutSoftLock()
        {
            var clock = new ManualSimClock(1760000000L);

            // 1. 世界之树升至 4 级瞬间应立即解锁剑灵阁并首赠青霜剑灵 + 3 张唤灵符
            var treeSess = new GameSession(null, clock, 20261206);
            treeSess.Profile.ForgeLevel = 3;
            treeSess.Battle.SetForgeLevel(3);
            treeSess.AddCurrency(CurrencyType.ArcaneDust, 50000);
            Assert.IsFalse(treeSess.IsFeatureUnlocked(FeatureId.SpiritCabinet));
            Assert.IsTrue(treeSess.TryUpgradeForge());
            clock.AdvanceSeconds(MetaConfig.GetForgeUpgradeDurationSec(3) + 5);
            treeSess.Tick(0.1f);
            Assert.AreEqual(4, treeSess.Profile.ForgeLevel);
            Assert.IsTrue(treeSess.IsFeatureUnlocked(FeatureId.SpiritCabinet), "世界之树升到 4 级必须同步解锁剑灵阁");
            Assert.IsTrue(treeSess.Profile.StarterSpiritGifted, "解锁剑灵阁必须自动发放首赠青霜剑灵");
            Assert.Contains(GameSession.StarterSpiritId, treeSess.Profile.OwnedSpiritIds);

            // 2. 老版本已完成原 Q20 的老存档（新增 Total* 计数为 0，但旧业务状态已有数据）加载后无缝续接且无软锁
            var legacy = SaveData.CreateFresh(clock.UtcNowSeconds, 20261206);
            legacy.CurrentQuestIndex = 20;
            legacy.HighestStageCleared = 8;
            legacy.ForgeLevel = 7;
            legacy.RealmLevel = 6;
            legacy.TotalEnhances = 20;
            legacy.SignedInToday = true;
            legacy.SignInDaysClaimed = 3;
            legacy.DailyFreeShopClaimedMask = 1;
            legacy.EndlessTowerFloor = 4;
            legacy.CavernLevel = 2;
            legacy.GuildBossBestDamage = 12000;
            legacy.ArenaScore = 1060;
            legacy.OwnedSpiritIds.Add(0);
            legacy.OwnedSpiritLevels.Add(5);
            legacy.OwnedSpiritShards.Add(0);
            legacy.OwnedSpiritIds.Add(1);
            legacy.OwnedSpiritLevels.Add(3);
            legacy.OwnedSpiritShards.Add(0);
            legacy.StarterSpiritGifted = true;
            legacy.TalentNodeLevels[0] = 8;
            legacy.RuneLevels[0] = 4;
            legacy.BlessingPoints[0] = 4;

            var restored = new GameSession(legacy, clock, 20261206);
            Assert.IsNotNull(restored.CurrentQuest, "老存档从原 Q20 进入新任务链不得为空");
            int claimed = 0;
            while (restored.CanClaimCurrentQuest() && claimed < 40)
            {
                Assert.IsTrue(restored.ClaimCurrentQuest());
                claimed++;
            }
            Assert.GreaterOrEqual(claimed, 15, "老存档已有进度应通过累计兜底顺畅连领，不卡死在任一新增联动任务");
            Assert.IsNotNull(restored.CurrentQuest, "领取完主线后应无缝衔接无尽递进任务链");
        }

        [Test]
        public void SectSignIn_OneTapCompletesQuest_And_SurvivesStaleCloudMerge_NeverRequiresTwice()
        {
            var clock = new ManualSimClock(1760000000L);
            int dayKey = clock.LocalDayKeyUtc8;

            // 1. 主线【宗门每日签到 1 次】必须直达宗门聚灵宝殿子弹窗（drawerId=1, subTab=0）
            Assert.IsTrue(QuestGoalRegistry.TryGetRoute(QuestGoalType.SectSignIn, out var route));
            Assert.AreEqual(1, route.DrawerId);
            Assert.AreEqual(0, route.SubTab, "点击宗门签到主线应直接弹出聚灵宝殿（subTab=0）");

            // 2. 构造玩家位于 Q24（宗门每日签到 1 次），并先拍一份「签到前云端旧快照」（同关卡/战力/击杀数）
            var session = new GameSession(null, clock, 20261209);
            session.UnlockAllFeaturesForInspect();
            session.Profile.HighestStageCleared = 4;
            session.Profile.CurrentQuestIndex = 23; // Q24: 宗门每日签到 1 次
            session.Profile.SignedInToday = false;
            session.Profile.SignInDaysClaimed = 0;

            var staleCloudBeforeSignIn = SaveData.CreateFresh(clock.UtcNowSeconds, dayKey);
            staleCloudBeforeSignIn.HighestStageCleared = session.Profile.HighestStageCleared;
            staleCloudBeforeSignIn.RealmLevel = session.Profile.RealmLevel;
            staleCloudBeforeSignIn.ForgeLevel = session.Profile.ForgeLevel;
            staleCloudBeforeSignIn.HighestPower = session.Profile.HighestPower;
            staleCloudBeforeSignIn.TotalKills = session.Profile.TotalKills;
            staleCloudBeforeSignIn.CurrentQuestIndex = 23;
            staleCloudBeforeSignIn.SignedInToday = false;
            staleCloudBeforeSignIn.SignInDaysClaimed = 0;

            // 3. 玩家只签 1 次：主线任务与每日活跃任务必须立刻同步达成，且不可重复签到
            Assert.IsFalse(session.CanClaimCurrentQuest());
            Assert.IsTrue(session.TryClaimDailySignIn(), "首次宗门签到必须成功");
            Assert.IsFalse(session.TryClaimDailySignIn(), "同一天不得再次重复签到");
            Assert.IsTrue(session.CanClaimCurrentQuest(), "签 1 次后 Q24 主线必须立即可领奖");
            Assert.IsTrue(session.CanClaimDailyActivityTask(0), "签 1 次后每日活跃任务 0 必须立即可领奖");

            // 4. 模拟签到后立刻收到云端旧快照（409 STALE_UPDATE / 启动慢回包）：绝不得把 SignedInToday 刷回 false！
            session.SoftMergeFromCloud(staleCloudBeforeSignIn);
            Assert.IsTrue(session.Profile.SignedInToday, "云端旧档合档绝不可把今日已签状态回滚为 false");
            Assert.AreEqual(1, session.Profile.SignInDaysClaimed, "累计签到天数必须单调保留");
            Assert.IsTrue(session.CanClaimCurrentQuest(), "云合并后 Q24 主线仍须保持已完成可领奖状态");

            // 5. 领奖推进至 Q25 后再次遇到旧云档（CurrentQuestIndex=23），任务索引亦绝不可回退！
            Assert.IsTrue(session.ClaimCurrentQuest());
            Assert.AreEqual(24, session.Profile.CurrentQuestIndex);
            session.SoftMergeFromCloud(staleCloudBeforeSignIn);
            Assert.AreEqual(24, session.Profile.CurrentQuestIndex, "云端旧档绝不可把已领奖推进的主线索引回滚");
        }

        static void AssertQuestActionCompletes(GameSession session, QuestGoalType goalType, Action performAction)
        {
            int idx = -1;
            for (int i = 0; i < MetaConfig.MainQuests.Length; i++)
            {
                if (MetaConfig.MainQuests[i].GoalType == goalType)
                {
                    idx = i;
                    break;
                }
            }
            Assert.GreaterOrEqual(idx, 0, $"主线中找不到目标类型 {goalType}");
            session.Profile.CurrentQuestIndex = idx;
            session.Profile.CurrentQuestProgress = 0;
            int before = session.GetCurrentQuestProgress();
            performAction();
            int after = session.GetCurrentQuestProgress();
            Assert.Greater(after, before, $"执行 {goalType} 对应真实操作后任务进度必须增长（before={before}, after={after}）");
        }
    }
}
