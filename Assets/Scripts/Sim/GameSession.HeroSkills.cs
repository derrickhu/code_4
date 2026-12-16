using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public struct SkillTomeDrop
    {
        public int SkillBookId;
        public Rarity DropRarity;
        public bool IsNewUnlock;
        public int ShardsGained;
        public int StarsGained;
        public int NewStar;
        public int BonusRuneSkillIdx;
        public int BonusRuneIdx;
        public int BonusRuneLevelsGained;
    }

    /// <summary>
    /// 主角 15 招可收集神技秘籍池 + 5 槽自由搭配 + 45 枚视觉变身符文 + 藏经阁参悟保底升星领域（GameSession.HeroSkills）：
    /// - 全部 15 招拥有即永久加图鉴攻/血/技伤，重复参悟自动积残页升星（1★→5★）当场涨战力；
    /// - 任意已习得神技可自由装配到任意已解锁战斗槽位（0..4），并支持 0 消耗切换 3 枚视觉变身符文；
    /// - 兼容旧版 5 技接口（SkillLevels/SkillRunes/RuneLevels），确保老存档与既有 180 项测试 100% 零回归。
    /// </summary>
    public sealed partial class GameSession
    {
        public int GetHeroSkillStar(int skillBookId)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return 0;
            Profile.EnsureArrayIntegrity();
            int star = Profile.OwnedSkillStars[skillBookId];
            if (star <= 0 && skillBookId < 5 && IsSkillUnlocked((SkillId)skillBookId))
                return 1;
            return Math.Clamp(star, 0, 5);
        }

        public bool IsHeroSkillOwned(int skillBookId) => GetHeroSkillStar(skillBookId) > 0;

        public int GetHeroSkillShards(int skillBookId)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return 0;
            Profile.EnsureArrayIntegrity();
            return Math.Max(0, Profile.OwnedSkillShards[skillBookId]);
        }

        public int GetHeroSkillLevel(int skillBookId)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return 1;
            Profile.EnsureArrayIntegrity();
            int lv = Math.Max(1, Profile.OwnedSkillLevels[skillBookId]);
            if (skillBookId < 5) lv = Math.Max(lv, Math.Max(1, Profile.SkillLevels[skillBookId]));
            return lv;
        }

        public int GetHeroSkillRuneIndex(int skillBookId)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return 0;
            Profile.EnsureArrayIntegrity();
            return Math.Clamp(skillBookId < 5 ? Profile.SkillRunes[skillBookId] : Profile.OwnedSkillRunes[skillBookId], 0, 2);
        }

        public int GetEquippedSkillBookId(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= 5) return 0;
            Profile.EnsureArrayIntegrity();
            return Math.Clamp(Profile.EquippedSkillIds[slotIdx], 0, SkillAndTalentConfig.TotalHeroSkills - 1);
        }

        public int FindEquippedSlotOfSkill(int skillBookId)
        {
            Profile.EnsureArrayIntegrity();
            for (int s = 0; s < 5; s++)
                if (Profile.EquippedSkillIds[s] == skillBookId) return s;
            return -1;
        }

        public int GetOwnedHeroSkillCount()
        {
            int cnt = 0;
            for (int i = 0; i < SkillAndTalentConfig.TotalHeroSkills; i++)
                if (IsHeroSkillOwned(i)) cnt++;
            return cnt;
        }

        public void GetHeroSkillCodexTotals(out int ownedCount, out int totalAtk, out int totalHp, out float totalSkillDmg)
        {
            ownedCount = 0;
            totalAtk = 0;
            totalHp = 0;
            totalSkillDmg = 0f;
            for (int i = 0; i < SkillAndTalentConfig.TotalHeroSkills; i++)
            {
                int star = GetHeroSkillStar(i);
                if (star <= 0) continue;
                ownedCount++;
                SkillAndTalentConfig.CalcHeroSkillCodexBonus(i, star, out int a, out int h, out float sd);
                totalAtk += a;
                totalHp += h;
                totalSkillDmg += sd;
            }
        }

        /// <summary>同步首发 5 招与推关里程碑赠送神技拥有状态（第 4 关赠寒霜裂冰斩、第 7 关赠烈焰炎龙波）。</summary>
        public void SyncOwnedHeroSkillMilestones(bool emitLogs = false)
        {
            Profile.EnsureArrayIntegrity();
            bool changed = false;
            for (int i = 0; i < 5; i++)
            {
                if (IsSkillUnlocked((SkillId)i) && Profile.OwnedSkillStars[i] < 1)
                {
                    Profile.OwnedSkillStars[i] = 1;
                    changed = true;
                }
            }
            for (int i = 5; i < SkillAndTalentConfig.TotalHeroSkills; i++)
            {
                var def = SkillAndTalentConfig.HeroSkills[i];
                if (def.MilestoneStage > 0 && Profile.HighestStageCleared >= def.MilestoneStage && Profile.OwnedSkillStars[i] < 1)
                {
                    Profile.OwnedSkillStars[i] = 1;
                    changed = true;
                    if (emitLogs)
                        PushLog($"★ 通关第 {def.MilestoneStage} 关领悟新神技【{def.Name}】！可在武学殿装配出战！");
                }
            }
            if (changed) SaveDirty = true;
        }

        public int GetHeroSkillUpgradeScrollCost(int skillBookId)
        {
            int lv = GetHeroSkillLevel(skillBookId);
            return 1 + lv;
        }

        public int PreviewHeroSkillUpgradePowerDelta(int skillBookId)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return 0;
            if (!IsHeroSkillOwned(skillBookId)) return 0;
            int oldLv = GetHeroSkillLevel(skillBookId);
            if (oldLv >= 20) return 0;

            int curPwr = Battle.Stats.TotalPower;
            int oldArr = Profile.OwnedSkillLevels[skillBookId];
            int oldLegacy = skillBookId < 5 ? Profile.SkillLevels[skillBookId] : 1;
            Profile.OwnedSkillLevels[skillBookId] = oldLv + 1;
            if (skillBookId < 5) Profile.SkillLevels[skillBookId] = oldLv + 1;
            int nextPwr = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.OwnedSkillLevels[skillBookId] = oldArr;
            if (skillBookId < 5) Profile.SkillLevels[skillBookId] = oldLegacy;
            return Math.Max(0, nextPwr - curPwr);
        }

        public bool TryUpgradeHeroSkill(int skillBookId)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return false;
            if (!IsHeroSkillOwned(skillBookId)) return false;
            int lv = GetHeroSkillLevel(skillBookId);
            if (lv >= 20) return false;

            int cost = GetHeroSkillUpgradeScrollCost(skillBookId);
            if (!SpendCurrency(CurrencyType.TalentScroll, cost)) return false;

            Profile.OwnedSkillLevels[skillBookId] = lv + 1;
            if (skillBookId < 5) Profile.SkillLevels[skillBookId] = lv + 1;
            Profile.AddExtInt("total_hero_skill_ops", 1, monotonicMax: true);
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public bool SetHeroSkillRune(int skillBookId, int runeIdx)
        {
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) return false;
            Profile.EnsureArrayIntegrity();
            runeIdx = Math.Clamp(runeIdx, 0, 2);
            Profile.OwnedSkillRunes[skillBookId] = runeIdx;
            if (skillBookId < 5)
            {
                Profile.SkillRunes[skillBookId] = runeIdx;
                int p = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
                Profile.PresetRunes[p * 5 + skillBookId] = runeIdx;
            }
            Profile.AddExtInt("total_hero_skill_ops", 1, monotonicMax: true);
            CommitMutation(MutationFlags.Loadout | MutationFlags.Save);
            return true;
        }

        public bool TryEquipHeroSkill(int slotIdx, int skillBookId, out string feedback)
        {
            feedback = "";
            if (slotIdx < 0 || slotIdx >= 5) { feedback = "无效技能槽位"; return false; }
            if (skillBookId < 0 || skillBookId >= SkillAndTalentConfig.TotalHeroSkills) { feedback = "无效神技秘籍"; return false; }
            if (!IsSkillUnlocked((SkillId)slotIdx))
            {
                GetSkillUnlockRequirement((SkillId)slotIdx, out int reqLv, out int reqSt, out _);
                feedback = reqSt > 0 ? $"第 {slotIdx + 1} 槽需 {reqLv} 级或通关第 {reqSt} 关解锁！" : $"第 {slotIdx + 1} 槽需 {reqLv} 级解锁！";
                return false;
            }
            if (!IsHeroSkillOwned(skillBookId))
            {
                var def = SkillAndTalentConfig.GetHeroSkill(skillBookId);
                feedback = def.MilestoneStage > 0
                    ? $"尚未习得【{def.Name}】· 通第 {def.MilestoneStage} 关赠或藏经阁参悟获取"
                    : $"尚未习得【{def.Name}】· 请前往【藏经阁】参悟获取";
                return false;
            }

            Profile.EnsureArrayIntegrity();
            int existingSlot = FindEquippedSlotOfSkill(skillBookId);
            int prevInSlot = Profile.EquippedSkillIds[slotIdx];
            if (existingSlot == slotIdx)
            {
                feedback = $"【{SkillAndTalentConfig.GetHeroSkill(skillBookId).Name}】已装配在第 {slotIdx + 1} 槽！";
                return false;
            }
            if (existingSlot >= 0)
            {
                Profile.EquippedSkillIds[existingSlot] = prevInSlot;
            }
            Profile.EquippedSkillIds[slotIdx] = skillBookId;

            int p = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            for (int s = 0; s < 5; s++)
                Profile.PresetSkillIds[p * 5 + s] = Profile.EquippedSkillIds[s];

            Profile.AddExtInt("total_hero_skill_ops", 1, monotonicMax: true);
            CommitMutation(MutationFlags.Loadout | MutationFlags.Save | MutationFlags.RedDots);
            feedback = $"已将【{SkillAndTalentConfig.GetHeroSkill(skillBookId).Name}】装入第 {slotIdx + 1} 槽！";
            return true;
        }

        /// <summary>一键为当前流派智能配齐已拥有的最强 5 招神技 + 对应流派变身符文（抄作业零门槛！）。</summary>
        public int ApplyBestBuildForSpec(int specIdx, out int skillsChanged, out int runesChanged)
        {
            skillsChanged = 0;
            runesChanged = 0;
            int spec = Math.Clamp(specIdx, 0, 2);
            Profile.EnsureArrayIntegrity();
            SyncOwnedHeroSkillMilestones(false);

            var prio = SkillAndTalentConfig.GetRecommendedSkillPriorityForSpec(spec);
            var chosen = new List<int>(5);
            for (int i = 0; i < prio.Length && chosen.Count < 5; i++)
            {
                int id = prio[i];
                if (IsHeroSkillOwned(id) && !chosen.Contains(id))
                    chosen.Add(id);
            }

            int unlockedSlotCount = 0;
            for (int s = 0; s < 5; s++)
                if (IsSkillUnlocked((SkillId)s)) unlockedSlotCount++;

            int fillCount = Math.Min(unlockedSlotCount, chosen.Count);
            for (int s = 0; s < fillCount; s++)
            {
                if (Profile.EquippedSkillIds[s] != chosen[s])
                {
                    Profile.EquippedSkillIds[s] = chosen[s];
                    skillsChanged++;
                }
                int skillId = Profile.EquippedSkillIds[s];
                var skDef = SkillAndTalentConfig.GetHeroSkill(skillId);
                int bestRune = 0;
                for (int r = 0; r < 3; r++)
                {
                    if (skDef.Runes[r].RecommendedSpec == spec) { bestRune = r; break; }
                }
                if (GetHeroSkillRuneIndex(skillId) != bestRune)
                {
                    Profile.OwnedSkillRunes[skillId] = bestRune;
                    if (skillId < 5) Profile.SkillRunes[skillId] = bestRune;
                    runesChanged++;
                }
            }

            // 同步旧 5 技默认符文推荐（确保所有槽位与预设一致）
            int p = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            for (int s = 0; s < 5; s++)
            {
                Profile.PresetSkillIds[p * 5 + s] = Profile.EquippedSkillIds[s];
                Profile.PresetRunes[p * 5 + s] = Profile.SkillRunes[s];
            }

            if (skillsChanged > 0 || runesChanged > 0)
            {
                Profile.AddExtInt("total_hero_skill_ops", 1, monotonicMax: true);
                CommitMutation(MutationFlags.Loadout | MutationFlags.Save | MutationFlags.RedDots);
            }
            return skillsChanged + runesChanged;
        }

        /// <summary>
        /// 藏经阁参悟（15 招神技秘籍池 + 附赠符文碎片双收益）：
        /// - 每日 2 次免费参悟；否则消耗 2 残卷/30 灵玉（单抽）或 18 残卷/260 灵玉（十连）；
        /// - 10 抽保底史诗+ 神技，30 抽保底传说/神话神技；
        /// - 抽到未拥有神技立刻解锁并加永久图鉴战力；抽到重复神技自动化作残页并当场自动升星（1★→5★）立涨战力！
        /// </summary>
        public bool TryDrawSkillTomes(
            bool tenPull, bool useFree,
            out List<SkillTomeDrop> drops,
            out int newUnlockedCount,
            out int starsUpCount,
            out int runeLevelsUp,
            out int powerDelta)
        {
            drops = new List<SkillTomeDrop>(tenPull ? 10 : 1);
            newUnlockedCount = 0;
            starsUpCount = 0;
            runeLevelsUp = 0;
            powerDelta = 0;
            Profile.EnsureArrayIntegrity();
            SyncOwnedHeroSkillMilestones(false);

            int pulls = tenPull ? 10 : 1;
            if (!tenPull && useFree)
            {
                if (Profile.DailyFreeEngravingLeft <= 0) return false;
                Profile.DailyFreeEngravingLeft--;
            }
            else
            {
                int scrollCost = tenPull ? 18 : 2;
                int jadeCost = tenPull ? 260 : 30;
                if (GetCurrency(CurrencyType.TalentScroll) >= scrollCost)
                    SpendCurrency(CurrencyType.TalentScroll, scrollCost);
                else if (GetCurrency(CurrencyType.Jade) >= jadeCost)
                    SpendCurrency(CurrencyType.Jade, jadeCost);
                else
                    return false;
            }

            int powerBefore = Battle.Stats.TotalPower;
            for (int p = 0; p < pulls; p++)
            {
                Profile.SkillGachaPityEpic++;
                Profile.SkillGachaPityLeg++;
                Profile.TotalSkillDraws++;

                Rarity targetRarity;
                if (Profile.SkillGachaPityLeg >= 30)
                {
                    targetRarity = _metaRng.NextDouble() < 0.25 ? Rarity.Mythic : Rarity.Legendary;
                    Profile.SkillGachaPityLeg = 0;
                    Profile.SkillGachaPityEpic = 0;
                }
                else if (Profile.SkillGachaPityEpic >= 10)
                {
                    double r = _metaRng.NextDouble();
                    targetRarity = r < 0.10 ? Rarity.Mythic : (r < 0.36 ? Rarity.Legendary : Rarity.Epic);
                    Profile.SkillGachaPityEpic = 0;
                    if (targetRarity >= Rarity.Legendary) Profile.SkillGachaPityLeg = 0;
                }
                else
                {
                    double r = _metaRng.NextDouble();
                    if (r < 0.035) { targetRarity = Rarity.Mythic; Profile.SkillGachaPityLeg = 0; Profile.SkillGachaPityEpic = 0; }
                    else if (r < 0.155) { targetRarity = Rarity.Legendary; Profile.SkillGachaPityLeg = 0; Profile.SkillGachaPityEpic = 0; }
                    else if (r < 0.475) { targetRarity = Rarity.Epic; Profile.SkillGachaPityEpic = 0; }
                    else targetRarity = Rarity.Rare;
                }

                // 优先挑选同品阶里尚未拥有的神技（大幅提升爽感与收集正反馈！）
                var unownedPool = new List<int>(8);
                var allPool = new List<int>(8);
                for (int id = 0; id < SkillAndTalentConfig.TotalHeroSkills; id++)
                {
                    if (SkillAndTalentConfig.HeroSkills[id].Rarity != targetRarity) continue;
                    allPool.Add(id);
                    if (!IsHeroSkillOwned(id)) unownedPool.Add(id);
                }
                int pickedId;
                if (unownedPool.Count > 0 && _metaRng.NextDouble() < 0.72)
                    pickedId = unownedPool[_metaRng.Next(unownedPool.Count)];
                else if (allPool.Count > 0)
                    pickedId = allPool[_metaRng.Next(allPool.Count)];
                else
                    pickedId = _metaRng.Next(SkillAndTalentConfig.TotalHeroSkills);

                bool isNew = !IsHeroSkillOwned(pickedId);
                int shardsGained = 0;
                int starsGained = 0;
                int newStar;

                if (isNew)
                {
                    Profile.OwnedSkillStars[pickedId] = 1;
                    newStar = 1;
                    newUnlockedCount++;
                }
                else
                {
                    shardsGained = targetRarity >= Rarity.Mythic ? 6 : (targetRarity >= Rarity.Legendary ? 5 : 4);
                    Profile.OwnedSkillShards[pickedId] += shardsGained;
                    int st = Math.Max(1, Profile.OwnedSkillStars[pickedId]);
                    while (st < 5)
                    {
                        int need = SkillAndTalentConfig.GetSkillStarUpNeed(st);
                        if (Profile.OwnedSkillShards[pickedId] < need) break;
                        Profile.OwnedSkillShards[pickedId] -= need;
                        st++;
                        Profile.OwnedSkillStars[pickedId] = st;
                        starsGained++;
                        starsUpCount++;
                    }
                    newStar = st;
                }

                // 每次参悟同步附赠 3 片核心符文碎片并自动突破符文修为（彻底融合旧「符文刻印」无损继承！）
                int flatRune = _metaRng.Next(15);
                Profile.RuneShards[flatRune] += targetRarity >= Rarity.Legendary ? 4 : 3;
                int rLv = Math.Max(1, Profile.RuneLevels[flatRune]);
                int rGain = 0;
                while (rLv < 15)
                {
                    int rNeed = GetRuneUpgradeNeed(rLv);
                    if (Profile.RuneShards[flatRune] < rNeed) break;
                    Profile.RuneShards[flatRune] -= rNeed;
                    rLv++;
                    Profile.RuneLevels[flatRune] = rLv;
                    rGain++;
                    runeLevelsUp++;
                }

                drops.Add(new SkillTomeDrop
                {
                    SkillBookId = pickedId,
                    DropRarity = SkillAndTalentConfig.HeroSkills[pickedId].Rarity,
                    IsNewUnlock = isNew,
                    ShardsGained = shardsGained,
                    StarsGained = starsGained,
                    NewStar = newStar,
                    BonusRuneSkillIdx = flatRune / 3,
                    BonusRuneIdx = flatRune % 3,
                    BonusRuneLevelsGained = rGain
                });
            }

            CommitMutation(MutationPresets.CombatGrowth);
            powerDelta = Math.Max(0, Battle.Stats.TotalPower - powerBefore);
            if (newUnlockedCount > 0 || starsUpCount > 0 || runeLevelsUp > 0)
            {
                PushLog($"藏经阁参悟：新领悟 {newUnlockedCount} 招 · 升星 +{starsUpCount} · 战力飙升 +{powerDelta:N0}！");
            }
            return true;
        }
    }
}
