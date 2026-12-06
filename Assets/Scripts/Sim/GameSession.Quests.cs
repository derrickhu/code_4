using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 关底首领门控、循序渐进主线/无尽任务链与功能渐进解锁领域（GameSession.Quests）：
    /// - 全部 10 大系统解锁条件、首开钩子与展示信息 100% 委托 FeatureRegistry 单一真源；
    /// - 全部 22 种任务累计进度读取与一键直达路由 100% 委托 QuestGoalRegistry 单一真源。
    /// </summary>
    public sealed partial class GameSession
    {
        // ==================== 关底首领挑战唯一门控 ====================

        public bool CanChallengeCurrentStageBoss(out string blockReason)
        {
            blockReason = "";
            if (Battle.Mode != BattleMode.MainCampaign)
            {
                blockReason = "当前处于秘境战斗中";
                return false;
            }
            if (Battle.Phase == BattlePhase.BossFight || Battle.Phase == BattlePhase.BossIntro)
            {
                blockReason = "正在激战首领中";
                return false;
            }
            if (Battle.Phase == BattlePhase.StageClear)
            {
                blockReason = "正在迈入下一关";
                return false;
            }

            int reqQuestIdx = FindStageClearQuestIndex(Battle.StageIndex);
            if (reqQuestIdx >= 0 && Profile.CurrentQuestIndex < reqQuestIdx)
            {
                var q = CurrentQuest;
                blockReason = q != null ? $"请先完成主线：{q.Title}" : "请先完成前置主线任务";
                return false;
            }

            if (Battle.WaveInStage < BattleSim.WavesPerStage)
            {
                int left = BattleSim.WavesPerStage - Battle.WaveInStage;
                blockReason = $"还需击败 {left} 波妖群 ({Battle.WaveInStage}/{BattleSim.WavesPerStage})";
                return false;
            }
            return true;
        }

        public bool TryChallengeCurrentStageBoss(out string blockReason)
        {
            if (!CanChallengeCurrentStageBoss(out blockReason)) return false;
            Battle.TriggerBossFight();
            return true;
        }

        static int FindStageClearQuestIndex(int stageIndex)
        {
            // 仅对新手启蒙前 2 关施加主线前置门控；第 3 关起满 5 波即可自由迎战，避免倒计时卡死挑王
            if (stageIndex > 2) return -1;
            for (int i = 0; i < MetaConfig.MainQuests.Length; i++)
            {
                var q = MetaConfig.MainQuests[i];
                if (q.GoalType == QuestGoalType.ClearStage && q.TargetValue == stageIndex)
                    return i;
            }
            return -1;
        }

        // ==================== 主线/无尽任务链 ====================

        public QuestDef CurrentQuest => MetaConfig.GetQuestDef(Profile.CurrentQuestIndex);

        public static bool GetQuestTargetRoute(QuestDef q, out int reqFeatureId, out int drawerId, out int subTab)
        {
            reqFeatureId = -1;
            drawerId = 0;
            subTab = -1;
            if (q == null || !QuestGoalRegistry.TryGetRoute(q.GoalType, out var route))
                return false;
            reqFeatureId = route.ReqFeatureId;
            drawerId = route.DrawerId;
            subTab = route.SubTab;
            return true;
        }

        public int GetCurrentQuestProgress()
        {
            var q = CurrentQuest;
            if (q == null) return 0;
            if (!q.CumulativeFromProfile) return Math.Min(Profile.CurrentQuestProgress, q.TargetValue);
            return Math.Min(QuestGoalRegistry.ReadCumulativeProgress(this, q.GoalType), q.TargetValue);
        }

        public bool CanClaimCurrentQuest()
        {
            var q = CurrentQuest;
            return q != null && GetCurrentQuestProgress() >= q.TargetValue;
        }

        public bool ClaimCurrentQuest()
        {
            var q = CurrentQuest;
            if (q == null || !CanClaimCurrentQuest()) return false;

            AddCurrency(q.RewardCurrency, q.RewardAmount);
            if (q.BonusAmount > 0) AddCurrency(q.BonusCurrency, q.BonusAmount);
            if (q.UnlockFeatureId >= 0) UnlockFeature((FeatureId)q.UnlockFeatureId);

            EmitMeta(MetaEventType.QuestClaimed, q.Id, q.RewardAmount, q.Title);
            Events.PublishQuestClaimed(q.Id, q.Title);
            Profile.CurrentQuestIndex++;
            Profile.CurrentQuestProgress = 0;
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        void AdvanceQuestByDelta(QuestGoalType type, int delta)
        {
            var q = CurrentQuest;
            if (q == null || q.CumulativeFromProfile || q.GoalType != type) return;
            Profile.CurrentQuestProgress = Math.Min(q.TargetValue, Profile.CurrentQuestProgress + delta);
            EmitMeta(MetaEventType.QuestUpdated, q.Id, Profile.CurrentQuestProgress);
        }

        void RefreshCumulativeQuestProgress()
        {
            var q = CurrentQuest;
            if (q == null || !q.CumulativeFromProfile) return;
            Profile.CurrentQuestProgress = Math.Min(q.TargetValue, QuestGoalRegistry.ReadCumulativeProgress(this, q.GoalType));
        }

        // ==================== 功能渐进解锁（100% 委托 FeatureRegistry 单一真源） ====================

        public bool IsFeatureUnlocked(FeatureId id)
        {
            return (Profile.UnlockedFeatureMask & (1 << (int)id)) != 0;
        }

        public void UnlockFeature(FeatureId id, bool emitEvent = true)
        {
            if (IsFeatureUnlocked(id)) return;
            Profile.UnlockedFeatureMask |= (1 << (int)id);
            var desc = FeatureRegistry.Get(id);
            desc.OnUnlocked?.Invoke(this, emitEvent);
            if (emitEvent)
            {
                EmitMeta(MetaEventType.FeatureUnlocked, (int)id, 0, desc.Name);
                Events.PublishFeatureUnlocked(id);
                PushLog($"★ 解锁新功能【{desc.Name}】！");
            }
            SaveDirty = true;
        }

        public void SyncStageMilestoneUnlocks(bool emitEvents)
        {
            var all = FeatureRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                var desc = all[i];
                if (desc.UnlockCondition != null && desc.UnlockCondition(this))
                    UnlockFeature(desc.Id, emitEvents);
            }

            // 兼容老存档：已解锁剑灵阁但尚未领取开阁首赠的账号自动补发首发剑灵与唤灵符
            if (IsFeatureUnlocked(FeatureId.SpiritCabinet) && !Profile.StarterSpiritGifted)
                GrantStarterSpiritGiftIfEligible(emitEvents);
        }

        public void UnlockAllFeaturesForInspect()
        {
            var all = FeatureRegistry.All;
            for (int i = 0; i < all.Count; i++)
                Profile.UnlockedFeatureMask |= (1 << (int)all[i].Id);
            _allSkillsUnlockedForInspect = true;
            CommitMutation(MutationFlags.AutoSettings | MutationFlags.Loadout | MutationFlags.RedDots);
        }

        public static void GetFeatureDisplayInfo(FeatureId id, out string name, out string unlockHint, out string perkDesc)
        {
            var d = FeatureRegistry.Get(id);
            name = d.Name;
            unlockHint = d.UnlockHint;
            perkDesc = d.Bullet1;
        }

        public static void GetFeatureDetailInfo(FeatureId id, out string name, out string unlockHint, out string iconKey,
            out string bullet1, out string bullet2, out int targetDrawerId)
        {
            var d = FeatureRegistry.Get(id);
            name = d.Name;
            unlockHint = d.UnlockHint;
            iconKey = d.IconKey;
            bullet1 = d.Bullet1;
            bullet2 = d.Bullet2;
            targetDrawerId = d.TargetDrawerId;
        }
    }
}
