using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 武学殿（12 槽强化 / 心法树 / 5 主动技与符文装配 / 3 套流派预设）与境界渡劫领域（GameSession.CombatMeta）。
    /// </summary>
    public sealed partial class GameSession
    {
        // ==================== 5 主动技能渐进解锁真源 ====================

        public static void GetSkillUnlockRequirement(SkillId id, out int reqLevel, out int reqStageCleared, out string shortTag)
        {
            switch (id)
            {
                case SkillId.HeavySlash:  reqLevel = 1;  reqStageCleared = 0; shortTag = "";    break;
                case SkillId.Whirlwind:   reqLevel = 3;  reqStageCleared = 1; shortTag = "3级"; break;
                case SkillId.EarthCleave: reqLevel = 5;  reqStageCleared = 1; shortTag = "5级"; break;
                case SkillId.IronShield:  reqLevel = 8;  reqStageCleared = 2; shortTag = "2关"; break;
                default:                  reqLevel = 11; reqStageCleared = 3; shortTag = "3关"; break;
            }
        }

        public bool IsSkillUnlocked(SkillId id)
        {
            if (_allSkillsUnlockedForInspect) return true;
            GetSkillUnlockRequirement(id, out int reqLv, out int reqStage, out _);
            if (reqLv <= 1 && reqStage <= 0) return true;
            return Battle.HeroLevel >= reqLv || (reqStage > 0 && Profile.HighestStageCleared >= reqStage);
        }

        // ==================== 装备槽位强化（100% 换装继承） & 武学红点单一真相 ====================

        public bool CanEnhanceSlot(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= 12) return false;
            int lv = Profile.SlotEnhanceLevels[idx];
            return GetCurrency(CurrencyType.Gold) >= MetaConfig.GetSlotEnhanceGoldCost(lv)
                && GetCurrency(CurrencyType.EnhanceStone) >= MetaConfig.GetSlotEnhanceStoneCost(lv);
        }

        public int GetRecommendedEnhanceSlot()
        {
            int bestIdx = -1;
            int lowestLv = int.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                if (!CanEnhanceSlot((EquipSlot)i)) continue;
                int lv = Profile.SlotEnhanceLevels[i];
                if (lv < lowestLv)
                {
                    lowestLv = lv;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        public void MarkMartialVisited()
        {
            _lastMartialVisitUtcSec = Clock.UtcNowSeconds;
            CommitMutation(MutationFlags.RedDots);
        }

        public void MarkRuneTabVisited()
        {
            _lastRuneTabVisitUtcSec = Clock.UtcNowSeconds;
            CommitMutation(MutationFlags.RedDots);
        }

        public int GetAffordableEnhanceSteps(int maxScan = 12)
        {
            int gold = GetCurrency(CurrencyType.Gold);
            int stones = GetCurrency(CurrencyType.EnhanceStone);
            int[] simLvs = new int[12];
            for (int i = 0; i < 12; i++) simLvs[i] = Profile.SlotEnhanceLevels[i];

            int steps = 0;
            for (int s = 0; s < maxScan; s++)
            {
                int bestIdx = -1;
                int lowestLv = int.MaxValue;
                for (int i = 0; i < 12; i++)
                {
                    int lv = simLvs[i];
                    if (gold < MetaConfig.GetSlotEnhanceGoldCost(lv)) continue;
                    if (stones < MetaConfig.GetSlotEnhanceStoneCost(lv)) continue;
                    if (lv < lowestLv) { lowestLv = lv; bestIdx = i; }
                }
                if (bestIdx < 0) break;
                gold -= MetaConfig.GetSlotEnhanceGoldCost(simLvs[bestIdx]);
                stones -= MetaConfig.GetSlotEnhanceStoneCost(simLvs[bestIdx]);
                simLvs[bestIdx]++;
                steps++;
            }
            return steps;
        }

        public bool CanCompleteNextEnhanceResonance()
        {
            int curMin = int.MaxValue;
            for (int i = 0; i < 12; i++)
                if (Profile.SlotEnhanceLevels[i] < curMin) curMin = Profile.SlotEnhanceLevels[i];
            int targetTier = ((curMin / 5) + 1) * 5;
            int needSteps = 0;
            for (int i = 0; i < 12; i++)
                if (Profile.SlotEnhanceLevels[i] < targetTier) needSteps += (targetTier - Profile.SlotEnhanceLevels[i]);
            if (needSteps <= 0 || needSteps > 12) return false;
            return GetAffordableEnhanceSteps(needSteps) >= needSteps;
        }

        public bool[] GetMartialTabRedDots()
        {
            // 统一 5 位语义索引（保持老单测与红点总线 100% 兼容）：
            // [0]=流派心法 [1]=神技装配/符文(尊重60s免打扰冷却) [2]=藏经阁免费参悟 [3]=经脉赐福 [4]=全身强化(DrawerKind.SlotEnhance)
            bool[] dots = new bool[5];
            int scrolls = GetCurrency(CurrencyType.TalentScroll);
            int activeSpec = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
            int baseIdx = activeSpec * 12;

            int specTotalLv = 0;
            int upgradeableNodes = 0;
            bool canUpgradeKeystone = false;
            for (int i = 0; i < 12; i++)
            {
                var def = SkillAndTalentConfig.TalentNodes[baseIdx + i];
                int lv = Profile.TalentNodeLevels[baseIdx + i];
                specTotalLv += lv;
                if (lv < def.MaxLevel && scrolls >= SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv))
                {
                    upgradeableNodes++;
                    if (def.IsKeystone) canUpgradeKeystone = true;
                }
            }
            bool questNeedsTalent = CurrentQuest != null && CurrentQuest.GoalType == QuestGoalType.StudyTalent && !CanClaimCurrentQuest();
            dots[0] = (specTotalLv < 4 || questNeedsTalent) ? (upgradeableNodes >= 1) : (upgradeableNodes >= 2 || canUpgradeKeystone);

            bool questNeedsHeroSkill = CurrentQuest != null && CurrentQuest.GoalType == QuestGoalType.UseHeroSkill && !CanClaimCurrentQuest();
            if (questNeedsHeroSkill) dots[1] = true;
            bool runeScrollCooldown = (Clock.UtcNowSeconds - _lastRuneTabVisitUtcSec) < 60;
            for (int s = 0; s < 5; s++)
            {
                var sid = (SkillId)s;
                int bookId = GetEquippedSkillBookId(s);
                bool canUpEquipped = IsSkillUnlocked(sid) && IsHeroSkillOwned(bookId)
                    && GetHeroSkillLevel(bookId) < 20
                    && scrolls >= GetHeroSkillUpgradeScrollCost(bookId);
                if (HasDedicatedRuneShardUpgrade(sid) || (!dots[0] && !runeScrollCooldown && (CanUpgradeSkillOnly(sid) || canUpEquipped)))
                {
                    dots[1] = true;
                    break;
                }
            }
            dots[2] = Profile.DailyFreeEngravingLeft > 0;

            bool questNeedsBlessing = CurrentQuest != null && CurrentQuest.GoalType == QuestGoalType.AllocateBlessing && !CanClaimCurrentQuest();
            dots[3] = GetFreeBlessingPoints() >= (questNeedsBlessing ? 1 : 3);

            bool isEnhanceTutorial = Profile.TotalEnhances < 2
                || (CurrentQuest != null && CurrentQuest.GoalType == QuestGoalType.EnhanceAnySlot && !CanClaimCurrentQuest());
            if (isEnhanceTutorial)
            {
                dots[4] = GetRecommendedEnhanceSlot() >= 0;
            }
            else
            {
                int steps = GetAffordableEnhanceSteps(6);
                bool bigBatch = steps >= 3 || CanCompleteNextEnhanceResonance();
                bool inCooldown = (Clock.UtcNowSeconds - _lastMartialVisitUtcSec) < 45;
                dots[4] = bigBatch && (!inCooldown || steps >= 6);
            }
            return dots;
        }

        public bool CanUpgradeSkillOnly(SkillId skillId)
        {
            int idx = (int)skillId;
            if (idx < 0 || idx >= 5) return false;
            if (!IsSkillUnlocked(skillId)) return false;
            return Profile.SkillLevels[idx] < 20 && GetCurrency(CurrencyType.TalentScroll) >= GetSkillUpgradeScrollCost(skillId);
        }

        /// <summary>返回符文页最多 1 枚推荐用残卷升级的已解锁技能下标（防 5 技齐亮红点刷屏）；无则返回 -1。</summary>
        public int GetRecommendedSkillUpgradeDotIndex()
        {
            bool[] dots = GetMartialTabRedDots();
            if (dots[0]) return -1;
            if ((Clock.UtcNowSeconds - _lastRuneTabVisitUtcSec) < 60) return -1;
            int bestIdx = -1;
            int lowestLv = int.MaxValue;
            for (int s = 0; s < 5; s++)
            {
                var sid = (SkillId)s;
                if (!CanUpgradeSkillOnly(sid)) continue;
                int lv = Profile.SkillLevels[s];
                if (lv < lowestLv)
                {
                    lowestLv = lv;
                    bestIdx = s;
                }
            }
            return bestIdx;
        }

        public bool HasDedicatedRuneShardUpgrade(SkillId skillId, int runeIdx)
        {
            int idx = (int)skillId;
            if (idx < 0 || idx >= 5 || runeIdx < 0 || runeIdx >= 3) return false;
            if (!IsSkillUnlocked(skillId)) return false;
            int rLv = GetRuneLevel(skillId, runeIdx);
            return rLv < 15 && GetRuneShards(skillId, runeIdx) >= GetRuneUpgradeNeed(rLv);
        }

        public bool HasDedicatedRuneShardUpgrade(SkillId skillId)
        {
            int idx = (int)skillId;
            if (idx < 0 || idx >= 5) return false;
            if (!IsSkillUnlocked(skillId)) return false;
            for (int r = 0; r < 3; r++)
            {
                int rLv = GetRuneLevel(skillId, r);
                if (rLv < 15 && GetRuneShards(skillId, r) >= GetRuneUpgradeNeed(rLv))
                    return true;
            }
            return false;
        }

        public bool CanUpgradeSkillOrRune(SkillId skillId)
            => CanUpgradeSkillOnly(skillId) || HasDedicatedRuneShardUpgrade(skillId);

        public void GetOneKeyEnhancePreview(int maxSteps, out int steps, out int totalGold, out int totalStones)
        {
            steps = 0; totalGold = 0; totalStones = 0;
            int gold = GetCurrency(CurrencyType.Gold);
            int stones = GetCurrency(CurrencyType.EnhanceStone);
            int[] simLvs = new int[12];
            for (int i = 0; i < 12; i++) simLvs[i] = Profile.SlotEnhanceLevels[i];

            for (int s = 0; s < maxSteps; s++)
            {
                int bestIdx = -1;
                int lowestLv = int.MaxValue;
                for (int i = 0; i < 12; i++)
                {
                    int lv = simLvs[i];
                    int gc = MetaConfig.GetSlotEnhanceGoldCost(lv);
                    int sc = MetaConfig.GetSlotEnhanceStoneCost(lv);
                    if (gold < gc || stones < sc) continue;
                    if (lv < lowestLv) { lowestLv = lv; bestIdx = i; }
                }
                if (bestIdx < 0) break;
                int gCost = MetaConfig.GetSlotEnhanceGoldCost(simLvs[bestIdx]);
                int sCost = MetaConfig.GetSlotEnhanceStoneCost(simLvs[bestIdx]);
                gold -= gCost;
                stones -= sCost;
                totalGold += gCost;
                totalStones += sCost;
                simLvs[bestIdx]++;
                steps++;
            }
        }

        public int TryOneKeyEnhanceSlots(int maxSteps = 5)
        {
            int count = 0;
            for (int step = 0; step < maxSteps; step++)
            {
                int bestIdx = -1;
                int lowestLv = int.MaxValue;
                for (int i = 0; i < 12; i++)
                {
                    if (!CanEnhanceSlot((EquipSlot)i)) continue;
                    int lv = Profile.SlotEnhanceLevels[i];
                    if (lv < lowestLv)
                    {
                        lowestLv = lv;
                        bestIdx = i;
                    }
                }
                if (bestIdx < 0) break;
                if (!TryEnhanceSlot((EquipSlot)bestIdx)) break;
                count++;
            }
            return count;
        }

        public bool TryEnhanceSlot(EquipSlot slot)
        {
            int idx = (int)slot;
            int lv = Profile.SlotEnhanceLevels[idx];
            int goldCost = MetaConfig.GetSlotEnhanceGoldCost(lv);
            int stoneCost = MetaConfig.GetSlotEnhanceStoneCost(lv);
            if (GetCurrency(CurrencyType.Gold) < goldCost || GetCurrency(CurrencyType.EnhanceStone) < stoneCost)
                return false;

            SpendCurrency(CurrencyType.Gold, goldCost);
            if (stoneCost > 0) SpendCurrency(CurrencyType.EnhanceStone, stoneCost);

            Profile.SlotEnhanceLevels[idx] = lv + 1;
            Profile.TotalEnhances++;
            RecordDailyActivityAction("daily_act_enhances", 1);
            AdvanceQuestByDelta(QuestGoalType.EnhanceAnySlot, 1);
            EmitMeta(MetaEventType.SlotEnhanced, idx, lv + 1);
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        // ==================== 境界渡劫 ====================

        public RealmDef CurrentRealm => MetaConfig.Realms[Math.Clamp(Profile.RealmLevel, 0, MetaConfig.Realms.Length - 1)];

        public RealmDef NextRealm => Profile.RealmLevel + 1 < MetaConfig.Realms.Length
            ? MetaConfig.Realms[Profile.RealmLevel + 1]
            : null;

        public bool CanRealmBreakthrough()
        {
            var next = NextRealm;
            if (next == null) return false;
            return Profile.HighestStageCleared >= next.ReqStage && Battle.Stats.TotalPower >= next.ReqPower;
        }

        public bool TryRealmBreakthrough()
        {
            if (!CanRealmBreakthrough()) return false;
            Profile.RealmLevel++;
            EmitMeta(MetaEventType.RealmPromoted, Profile.RealmLevel, 0, CurrentRealm.Name);
            CommitMutation(MutationPresets.Breakthrough);
            return true;
        }

        // ==================== 心法树、技能符文与 3 套流派预设 ====================

        public bool SwitchActiveSpec(int specIdx)
        {
            specIdx = Math.Clamp(specIdx, 0, 2);
            if (Profile.ActiveSpecIndex == specIdx) return false;
            Profile.ActiveSpecIndex = specIdx;
            Profile.PresetSpecs[Math.Clamp(Profile.ActivePresetIndex, 0, 2)] = specIdx;
            Battle.SetActiveSpec(specIdx);
            Battle.ActiveSpecAffinity = specIdx;
            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool TryUpgradeTalentNode(int globalIdx)
        {
            if (globalIdx < 0 || globalIdx >= SkillAndTalentConfig.TalentNodes.Length) return false;
            var def = SkillAndTalentConfig.TalentNodes[globalIdx];
            int lv = Profile.TalentNodeLevels[globalIdx];
            if (lv >= def.MaxLevel) return false;
            int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
            if (!SpendCurrency(CurrencyType.TalentScroll, cost)) return false;

            Profile.TalentNodeLevels[globalIdx] = lv + 1;
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public int OneKeyUpgradeActiveSpec() => OneKeyUpgradeSpec(Profile.ActiveSpecIndex);

        /// <summary>对指定流派心法树按最便宜节点贪心一键升级（支持玩家在预览任意流派时精准升级该系心法）。</summary>
        public int OneKeyUpgradeSpec(int specIdx)
        {
            int upgraded = 0;
            int spec = Math.Clamp(specIdx, 0, 2);
            int start = spec * 12;
            while (true)
            {
                int bestIdx = -1;
                int bestCost = int.MaxValue;
                int scrolls = GetCurrency(CurrencyType.TalentScroll);
                for (int i = start; i < start + 12; i++)
                {
                    var def = SkillAndTalentConfig.TalentNodes[i];
                    int lv = Profile.TalentNodeLevels[i];
                    if (lv >= def.MaxLevel) continue;
                    int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
                    if (cost <= scrolls && cost < bestCost)
                    {
                        bestCost = cost;
                        bestIdx = i;
                    }
                }
                if (bestIdx < 0 || !TryUpgradeTalentNode(bestIdx)) break;
                upgraded++;
            }
            return upgraded;
        }

        /// <summary>查询指定流派心法树当前是否有任意可升节点，并返回最便宜节点所需残卷数（无则输出 0）。</summary>
        public bool CanUpgradeAnyNodeInSpec(int specIdx, out int cheapestCost, out bool allMaxed)
        {
            int spec = Math.Clamp(specIdx, 0, 2);
            int start = spec * 12;
            int scrolls = GetCurrency(CurrencyType.TalentScroll);
            cheapestCost = int.MaxValue;
            allMaxed = true;
            for (int i = start; i < start + 12; i++)
            {
                var def = SkillAndTalentConfig.TalentNodes[i];
                int lv = Profile.TalentNodeLevels[i];
                if (lv >= def.MaxLevel) continue;
                allMaxed = false;
                int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
                if (cost < cheapestCost) cheapestCost = cost;
            }
            if (allMaxed) { cheapestCost = 0; return false; }
            return scrolls >= cheapestCost;
        }

        /// <summary>零副作用预演切换启用目标流派后的实时战力变化（供「启用【XX】流派」按钮透明展示）。</summary>
        public int PreviewSpecSwitchPowerDelta(int targetSpecIdx)
        {
            int target = Math.Clamp(targetSpecIdx, 0, 2);
            int curSpec = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
            if (target == curSpec) return 0;
            int curPwr = Battle.Stats.TotalPower;
            Profile.ActiveSpecIndex = target;
            int nextPwr = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.ActiveSpecIndex = curSpec;
            return nextPwr - curPwr;
        }

        /// <summary>一键套用指定流派的 5 技推荐符文（供启用流派时联动「抄作业」，玩家仍可随时逐枚微调）。</summary>
        public int ApplyRecommendedRunesForSpec(int specIdx)
        {
            var rec = SkillAndTalentConfig.GetRecommendedRunesForSpec(specIdx);
            int changed = 0;
            int p = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            for (int i = 0; i < 5; i++)
            {
                if (Profile.SkillRunes[i] != rec[i])
                {
                    Profile.SkillRunes[i] = rec[i];
                    changed++;
                }
                Profile.PresetRunes[p * 5 + i] = rec[i];
            }
            if (changed > 0)
                CommitMutation(MutationFlags.Loadout | MutationFlags.Save);
            return changed;
        }

        public int GetSkillUpgradeScrollCost(SkillId id)
        {
            int idx = (int)id;
            int lv = Profile.SkillLevels[idx];
            return 1 + lv;
        }

        public int PreviewSkillUpgradePowerDelta(SkillId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= 5) return 0;
            Profile.EnsureArrayIntegrity();
            int oldLv = Math.Max(Profile.SkillLevels[idx], Profile.OwnedSkillLevels[idx]);
            if (oldLv >= 20) return 0;
            int curPwr = Battle.Stats.TotalPower;
            int oldLegacy = Profile.SkillLevels[idx];
            int oldOwned = Profile.OwnedSkillLevels[idx];
            Profile.SkillLevels[idx] = oldLv + 1;
            Profile.OwnedSkillLevels[idx] = oldLv + 1;
            int nextPwr = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.SkillLevels[idx] = oldLegacy;
            Profile.OwnedSkillLevels[idx] = oldOwned;
            return Math.Max(0, nextPwr - curPwr);
        }

        public bool TryUpgradeSkill(SkillId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= 5) return false;
            if (!IsSkillUnlocked(id)) return false;
            Profile.EnsureArrayIntegrity();
            int lv = Math.Max(Profile.SkillLevels[idx], Profile.OwnedSkillLevels[idx]);
            if (lv >= 20) return false;
            int cost = 1 + lv;
            if (!SpendCurrency(CurrencyType.TalentScroll, cost)) return false;

            Profile.SkillLevels[idx] = lv + 1;
            Profile.OwnedSkillLevels[idx] = lv + 1;
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public bool SetSkillRune(SkillId id, int runeIdx)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= 5) return false;
            Profile.EnsureArrayIntegrity();
            runeIdx = Math.Clamp(runeIdx, 0, 2);
            Profile.SkillRunes[idx] = runeIdx;
            Profile.OwnedSkillRunes[idx] = runeIdx;
            int p = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            Profile.PresetRunes[p * 5 + idx] = runeIdx;
            CommitMutation(MutationFlags.Loadout | MutationFlags.Save);
            return true;
        }

        public bool SwitchBuildPreset(int presetIdx)
        {
            Profile.EnsureArrayIntegrity();
            presetIdx = Math.Clamp(presetIdx, 0, 2);
            int cur = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            Profile.PresetSpecs[cur] = Profile.ActiveSpecIndex;
            for (int i = 0; i < 5; i++)
            {
                Profile.PresetRunes[cur * 5 + i] = Profile.SkillRunes[i];
                Profile.PresetSkillIds[cur * 5 + i] = Profile.EquippedSkillIds[i];
            }

            Profile.ActivePresetIndex = presetIdx;
            Profile.ActiveSpecIndex = Math.Clamp(Profile.PresetSpecs[presetIdx], 0, 2);
            for (int i = 0; i < 5; i++)
            {
                Profile.SkillRunes[i] = Math.Clamp(Profile.PresetRunes[presetIdx * 5 + i], 0, 2);
                Profile.OwnedSkillRunes[i] = Profile.SkillRunes[i];
                int savedBook = Math.Clamp(Profile.PresetSkillIds[presetIdx * 5 + i], 0, SkillAndTalentConfig.TotalHeroSkills - 1);
                Profile.EquippedSkillIds[i] = IsHeroSkillOwned(savedBook) ? savedBook : i;
            }

            CommitMutation(MutationFlags.Loadout | MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public void SyncBattleSkillsAndSpirits()
        {
            Profile.EnsureArrayIntegrity();
            int sp0 = Profile.EquippedSpiritIds[0];
            int sp1 = Profile.EquippedSpiritIds[1];
            Battle.SetActiveSpec(Profile.ActiveSpecIndex);
            Battle.ForgeLuckBoost = 0f;
            Battle.SyncHeroSkillLoadout(
                Profile.EquippedSkillIds,
                Profile.OwnedSkillLevels,
                Profile.OwnedSkillStars,
                Profile.OwnedSkillRunes,
                sp0, GetSpiritStar(sp0),
                sp1, GetSpiritStar(sp1));
            for (int i = 0; i < Battle.Skills.Count; i++)
                Battle.Skills[i].Unlocked = IsSkillUnlocked((SkillId)i);
        }
    }
}
