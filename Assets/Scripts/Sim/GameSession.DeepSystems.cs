using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public struct EngravingDrop
    {
        public SkillId Skill;
        public int RuneIndex;
        public int Shards;
        public Rarity DropRarity;
        public bool IsRecommended;
        public int LevelsGained; // 抽到碎片满升级线时立即自动突破的等级数（消除「抽完攻击+0」体验断层！）
        public int NewRuneLevel; // 突破后的实时符文等级
    }

    public struct MilestonePackDef
    {
        public int Id;
        public string Title;
        public string Tag;
        public int ReqStage;
        public int JadeCost; // 0 = 免费通关里程碑，>0 = 灵玉超值折抵（严格无RMB内购！）
        public CurrencyType Reward1;
        public int Amount1;
        public CurrencyType Reward2;
        public int Amount2;
    }

    public struct DailyFreeGiftDef
    {
        public int Id;
        public string Title;
        public string Tag;
        public bool RequireAd;
        public CurrencyType Reward;
        public int Amount;
    }

    /// <summary>
    /// 局外深度商业养成系统扩展（零 UnityEngine 依赖，100% 确定性单测）：
    /// 1. 剑灵深度培养（升级/总属性汇总/图鉴羁绊）；
    /// 2. 符文刻印祭坛（每日免费/保底/单抽/十连/符文升级）；
    /// 3. 经脉赐福 8 维自由加点与一键重置；
    /// 4. 灵脉洞穴（探脉采晶 / 6槽打磨队列 / 5座灵阵共鸣）；
    /// 5. 江湖坊市通关里程碑与每日免费福利（严格全 IAA 零人民币直购）。
    /// </summary>
    public sealed partial class GameSession
    {
        public static readonly string[] BlessingNames =
        {
            "力道 · 攻击", "铁骨 · 防御", "气血 · 生命", "破绽 · 暴击",
            "绝杀 · 暴伤", "噬魂 · 吸血", "疾风 · 攻速", "剑意 · 技伤"
        };

        public static readonly string[] BlessingPerPointLabels =
        {
            "+20 攻击 (+0.6%攻)", "+11 防御", "+160 生命 (+0.6%血)", "+0.7% 暴击",
            "+3.5% 暴伤", "+0.4% 吸血", "+1.2% 攻速", "+2.5% 技伤"
        };

        public static readonly string[] CavernAltarNames =
        {
            "青龙攻脉", "玄武血脉", "白虎守脉", "朱雀暴脉", "太极剑脉"
        };

        public static readonly string[] CrystalNames =
        {
            "空位", "寒霜灵晶", "紫霄灵晶", "炎阳灵晶", "幽冥赤晶", "太古仙晶"
        };

        public static readonly MilestonePackDef[] MilestonePacks =
        {
            new MilestonePackDef { Id = 0, Title = "初入江湖礼", Tag = "通关赠礼", ReqStage = 1,  JadeCost = 0,   Reward1 = CurrencyType.SoulStone,     Amount1 = 80,  Reward2 = CurrencyType.SummonTicket,  Amount2 = 3 },
            new MilestonePackDef { Id = 1, Title = "伏妖进阶礼", Tag = "灵玉特惠", ReqStage = 2,  JadeCost = 120, Reward1 = CurrencyType.TalentScroll,  Amount1 = 35,  Reward2 = CurrencyType.EnhanceStone,  Amount2 = 15 },
            new MilestonePackDef { Id = 2, Title = "宗师破境礼", Tag = "灵玉特惠", ReqStage = 4,  JadeCost = 220, Reward1 = CurrencyType.SummonTicket,  Amount1 = 10,  Reward2 = CurrencyType.ArcaneDust,    Amount2 = 800 },
            new MilestonePackDef { Id = 3, Title = "七关凌云礼", Tag = "灵玉特惠", ReqStage = 7,  JadeCost = 320, Reward1 = CurrencyType.DungeonTicket, Amount1 = 4,   Reward2 = CurrencyType.EnhanceStone,  Amount2 = 30 },
            new MilestonePackDef { Id = 4, Title = "十关剑尊礼", Tag = "灵玉特惠", ReqStage = 10, JadeCost = 420, Reward1 = CurrencyType.SummonTicket,  Amount1 = 12,  Reward2 = CurrencyType.ArcaneDust,    Amount2 = 2400 },
            new MilestonePackDef { Id = 5, Title = "十五关化神礼",Tag = "灵玉特惠", ReqStage = 15, JadeCost = 520, Reward1 = CurrencyType.TalentScroll,  Amount1 = 80,  Reward2 = CurrencyType.SpeedupTicket, Amount2 = 8 },
            new MilestonePackDef { Id = 6, Title = "廿二关大乘礼",Tag = "灵玉特惠", ReqStage = 22, JadeCost = 660, Reward1 = CurrencyType.SummonTicket,  Amount1 = 18,  Reward2 = CurrencyType.EnhanceStone,  Amount2 = 60 },
            new MilestonePackDef { Id = 7, Title = "卅关太初礼", Tag = "灵玉特惠", ReqStage = 30, JadeCost = 880, Reward1 = CurrencyType.SummonTicket,  Amount1 = 25,  Reward2 = CurrencyType.SoulStone,     Amount2 = 120 },
        };

        public static readonly DailyFreeGiftDef[] DailyFreeGifts =
        {
            new DailyFreeGiftDef { Id = 0, Title = "江湖俸禄",   Tag = "每日免费", RequireAd = false, Reward = CurrencyType.Jade,         Amount = 60 },
            new DailyFreeGiftDef { Id = 1, Title = "魂晶补给包", Tag = "每日补给", RequireAd = true,  Reward = CurrencyType.SoulStone,    Amount = 60 },
            new DailyFreeGiftDef { Id = 2, Title = "心法研习礼", Tag = "每日补给", RequireAd = true,  Reward = CurrencyType.TalentScroll, Amount = 18 },
            new DailyFreeGiftDef { Id = 3, Title = "唤灵仙符礼", Tag = "稀缺推荐", RequireAd = true,  Reward = CurrencyType.SummonTicket, Amount = 2 },
            new DailyFreeGiftDef { Id = 4, Title = "强化精铁箱", Tag = "每日补给", RequireAd = true,  Reward = CurrencyType.EnhanceStone, Amount = 10 },
            new DailyFreeGiftDef { Id = 5, Title = "红晶聚宝袋", Tag = "每日补给", RequireAd = true,  Reward = CurrencyType.ArcaneDust,   Amount = 320 },
        };

        // ==================== 1. 剑灵深度升级与总加成汇总 ====================

        public int GetSpiritLevel(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            if (idx < 0) return 0;
            while (Profile.OwnedSpiritLevels.Count <= idx) Profile.OwnedSpiritLevels.Add(1);
            return Math.Max(1, Profile.OwnedSpiritLevels[idx]);
        }

        public int GetSpiritLevelUpGoldCost(int spiritId)
        {
            int lv = Math.Max(1, GetSpiritLevel(spiritId));
            return 80 + (lv - 1) * 55;
        }

        public int GetSpiritLevelUpDustCost(int spiritId)
        {
            int lv = Math.Max(1, GetSpiritLevel(spiritId));
            return 25 + (lv - 1) * 18;
        }

        public bool TryLevelUpSpirit(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            if (idx < 0) return false;
            while (Profile.OwnedSpiritLevels.Count <= idx) Profile.OwnedSpiritLevels.Add(1);
            int lv = Math.Max(1, Profile.OwnedSpiritLevels[idx]);
            if (lv >= 60) return false;

            int goldCost = GetSpiritLevelUpGoldCost(spiritId);
            int dustCost = GetSpiritLevelUpDustCost(spiritId);
            if (GetCurrency(CurrencyType.Gold) < goldCost || GetCurrency(CurrencyType.ArcaneDust) < dustCost)
                return false;

            SpendCurrency(CurrencyType.Gold, goldCost);
            SpendCurrency(CurrencyType.ArcaneDust, dustCost);
            Profile.OwnedSpiritLevels[idx] = lv + 1;
            RecordDailyActivityAction("daily_act_spirits", 1);
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public void GetSpiritTotalBonusSummary(out int totalAtk, out int totalHp, out int ownedCount)
        {
            GetSpiritTotalBonusSummary(out totalAtk, out totalHp, out _, out ownedCount);
        }

        public void GetSpiritTotalBonusSummary(out int totalAtk, out int totalHp, out float totalAuraPct, out int ownedCount)
        {
            totalAtk = 0;
            totalHp = 0;
            float auraSum = 0f;
            ownedCount = Profile.OwnedSpiritIds.Count;
            for (int i = 0; i < Profile.OwnedSpiritIds.Count; i++)
            {
                int sid = Profile.OwnedSpiritIds[i];
                if (sid < 0 || sid >= SkillAndTalentConfig.Spirits.Length) continue;
                int star = i < Profile.OwnedSpiritStars.Count ? Math.Max(1, Profile.OwnedSpiritStars[i]) : 1;
                int lv = i < Profile.OwnedSpiritLevels.Count ? Math.Max(1, Profile.OwnedSpiritLevels[i]) : 1;
                bool eq = Profile.EquippedSpiritIds[0] == sid || Profile.EquippedSpiritIds[1] == sid;
                StatAggregator.CalcSpiritContribution(sid, lv, star, eq, out int a, out int h, out float aura, out _);
                totalAtk += a;
                totalHp += h;
                auraSum += aura;
            }
            totalAuraPct = Math.Min(0.38f, auraSum);
        }

        /// <summary>零副作用 100% 精准预演：升级指定剑灵 1 级带来的实际综合战力增量（驱动操作前强感知预期提示）。</summary>
        public int PreviewSpiritLevelUpPowerDelta(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            if (idx < 0) return 0;
            while (Profile.OwnedSpiritLevels.Count <= idx) Profile.OwnedSpiritLevels.Add(1);
            int curLv = Math.Max(1, Profile.OwnedSpiritLevels[idx]);
            if (curLv >= 60) return 0;
            int curPower = Battle.Stats.TotalPower;
            Profile.OwnedSpiritLevels[idx] = curLv + 1;
            int nextPower = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.OwnedSpiritLevels[idx] = curLv;
            return Math.Max(0, nextPower - curPower);
        }

        /// <summary>零副作用 100% 精准预演：剑灵升星 1 星带来的实际综合战力增量。</summary>
        public int PreviewSpiritStarUpPowerDelta(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            if (idx < 0) return 0;
            int curStar = Math.Max(1, Profile.OwnedSpiritStars[idx]);
            if (curStar >= 5) return 0;
            int curPower = Battle.Stats.TotalPower;
            Profile.OwnedSpiritStars[idx] = curStar + 1;
            int nextPower = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.OwnedSpiritStars[idx] = curStar;
            return Math.Max(0, nextPower - curPower);
        }

        /// <summary>零副作用 100% 精准预演：强化单个装备槽位 +1 级带来的实际综合战力增量。</summary>
        public int PreviewSlotEnhancePowerDelta(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= 12) return 0;
            int curPower = Battle.Stats.TotalPower;
            int oldLv = Profile.SlotEnhanceLevels[idx];
            Profile.SlotEnhanceLevels[idx] = oldLv + 1;
            int nextPower = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.SlotEnhanceLevels[idx] = oldLv;
            return Math.Max(0, nextPower - curPower);
        }

        /// <summary>零副作用 100% 精准预演：升级指定心法节点 +1 级带来的实际综合战力增量。</summary>
        public int PreviewTalentNodePowerDelta(int globalNodeIdx)
        {
            if (globalNodeIdx < 0 || globalNodeIdx >= SkillAndTalentConfig.TalentNodes.Length) return 0;
            int curPower = Battle.Stats.TotalPower;
            int oldLv = Profile.TalentNodeLevels[globalNodeIdx];
            if (oldLv >= SkillAndTalentConfig.TalentNodes[globalNodeIdx].MaxLevel) return 0;
            Profile.TalentNodeLevels[globalNodeIdx] = oldLv + 1;
            int nextPower = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.TalentNodeLevels[globalNodeIdx] = oldLv;
            return Math.Max(0, nextPower - curPower);
        }

        /// <summary>零副作用 100% 精准预演：境界渡劫突破 +1 阶带来的实际综合战力增量。</summary>
        public int PreviewRealmBreakthroughPowerDelta()
        {
            if (Profile.RealmLevel >= MetaConfig.Realms.Length - 1) return 0;
            int curPower = Battle.Stats.TotalPower;
            int oldLv = Profile.RealmLevel;
            Profile.RealmLevel = oldLv + 1;
            int nextPower = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            Profile.RealmLevel = oldLv;
            return Math.Max(0, nextPower - curPower);
        }

        // ==================== 2. 符文刻印祭坛 & 符文独立升级 ====================

        public int GetRuneLevel(SkillId skill, int runeIdx)
        {
            int idx = Math.Clamp((int)skill * 3 + Math.Clamp(runeIdx, 0, 2), 0, 14);
            return Math.Max(1, Profile.RuneLevels[idx]);
        }

        public int GetRuneShards(SkillId skill, int runeIdx)
        {
            int idx = Math.Clamp((int)skill * 3 + Math.Clamp(runeIdx, 0, 2), 0, 14);
            return Profile.RuneShards[idx];
        }

        public int GetRuneUpgradeNeed(int curLv) => Math.Max(4, curLv * 4);

        public bool TryUpgradeRune(SkillId skill, int runeIdx)
        {
            int idx = Math.Clamp((int)skill * 3 + Math.Clamp(runeIdx, 0, 2), 0, 14);
            int lv = Math.Max(1, Profile.RuneLevels[idx]);
            if (lv >= 15) return false;

            int need = GetRuneUpgradeNeed(lv);
            if (Profile.RuneShards[idx] >= need)
            {
                Profile.RuneShards[idx] -= need;
            }
            else if (GetCurrency(CurrencyType.TalentScroll) >= need)
            {
                SpendCurrency(CurrencyType.TalentScroll, need);
            }
            else
            {
                return false;
            }

            Profile.RuneLevels[idx] = lv + 1;
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public bool TryEngraveRunes(bool tenPull, bool useFree, out List<EngravingDrop> drops)
            => TryEngraveRunes(tenPull, useFree, out drops, out _, out _);

        /// <summary>
        /// 符文刻印抽取（即抽即突破版）：
        /// 每次抽到符文碎片后，只要该符文碎片满足升级门槛立即自动突破升阶并实时拔升战力，
        /// 彻底消灭旧版「抽完刻印却攻击+0、要去3层菜单外手点升级」的割裂感！
        /// </summary>
        public bool TryEngraveRunes(bool tenPull, bool useFree, out List<EngravingDrop> drops, out int totalLevelsGained, out int powerDelta)
        {
            drops = new List<EngravingDrop>(tenPull ? 10 : 1);
            totalLevelsGained = 0;
            powerDelta = 0;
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
                Profile.EngravingPityCounter++;
                bool guaranteedLeg = Profile.EngravingPityCounter >= 10;
                if (guaranteedLeg) Profile.EngravingPityCounter = 0;

                double r = _metaRng.NextDouble();
                Rarity rarity;
                int shards;
                if (guaranteedLeg || r < 0.14)
                {
                    rarity = Rarity.Legendary;
                    shards = 6;
                    Profile.EngravingPityCounter = 0;
                }
                else if (r < 0.45)
                {
                    rarity = Rarity.Epic;
                    shards = 4;
                }
                else
                {
                    rarity = Rarity.Rare;
                    shards = 2;
                }

                int flatIdx = _metaRng.Next(15);
                var sk = (SkillId)(flatIdx / 3);
                int runeIdx = flatIdx % 3;
                Profile.RuneShards[flatIdx] += shards;

                // 碎片满门槛立即自动突破升级，让玩家当场看到符文等级与总战力实实在在暴涨！
                int lv = Math.Max(1, Profile.RuneLevels[flatIdx]);
                int gained = 0;
                while (lv < 15)
                {
                    int need = GetRuneUpgradeNeed(lv);
                    if (Profile.RuneShards[flatIdx] < need) break;
                    Profile.RuneShards[flatIdx] -= need;
                    lv++;
                    Profile.RuneLevels[flatIdx] = lv;
                    gained++;
                    totalLevelsGained++;
                }

                drops.Add(new EngravingDrop
                {
                    Skill = sk,
                    RuneIndex = runeIdx,
                    Shards = shards,
                    DropRarity = rarity,
                    IsRecommended = rarity >= Rarity.Legendary || gained > 0,
                    LevelsGained = gained,
                    NewRuneLevel = lv,
                });
            }

            CommitMutation(MutationPresets.CombatGrowth);
            powerDelta = Math.Max(0, Battle.Stats.TotalPower - powerBefore);
            if (totalLevelsGained > 0)
                PushLog($"符文刻印自动突破 +{totalLevelsGained} 级，战力飙升 +{powerDelta:N0}！");
            return true;
        }

        /// <summary>按当前流派返回经脉赐福 8 维推荐加点权重顺序（狂刃主暴击暴伤、墨风主攻速技伤、霸体主气血防御吸血）。</summary>
        public static int[] GetBlessingPriorityForSpec(int specIdx) => Math.Clamp(specIdx, 0, 2) switch
        {
            0 => new[] { 3, 4, 0, 7, 6, 5, 2, 1 }, // 狂刃
            1 => new[] { 6, 7, 0, 3, 5, 4, 2, 1 }, // 墨风
            _ => new[] { 2, 1, 5, 0, 3, 7, 4, 6 }, // 霸体
        };

        /// <summary>零副作用实时预演当前待确认经脉赐福加点将带来的战力增量。</summary>
        public int PreviewBlessingAllocationPowerDelta(int[] deltas)
        {
            if (deltas == null || deltas.Length < 8) return 0;
            int sum = 0;
            for (int i = 0; i < 8; i++) sum += Math.Max(0, deltas[i]);
            if (sum <= 0) return 0;

            int curPwr = Battle.Stats.TotalPower;
            for (int i = 0; i < 8; i++) Profile.BlessingPoints[i] += Math.Max(0, deltas[i]);
            int nextPwr = StatAggregator.EvaluateHeroStatsSnapshot(Battle.HeroLevel, Battle.Equipped, Profile).TotalPower;
            for (int i = 0; i < 8; i++) Profile.BlessingPoints[i] -= Math.Max(0, deltas[i]);
            return Math.Max(0, nextPwr - curPwr);
        }

        // ==================== 3. 经脉赐福 8 维自由加点 ====================

        public int GetTotalBlessingPoints()
        {
            return 6 + Math.Max(1, Battle.HeroLevel) * 3 + Profile.RealmLevel * 5;
        }

        public int GetSpentBlessingPoints()
        {
            int sum = 0;
            for (int i = 0; i < 8; i++) sum += Math.Max(0, Profile.BlessingPoints[i]);
            return sum;
        }

        public int GetFreeBlessingPoints()
        {
            return Math.Max(0, GetTotalBlessingPoints() - GetSpentBlessingPoints());
        }

        public bool TryApplyBlessingAllocation(int[] deltas)
        {
            if (deltas == null || deltas.Length != 8) return false;
            int totalAdd = 0;
            for (int i = 0; i < 8; i++)
            {
                if (deltas[i] < 0) return false;
                totalAdd += deltas[i];
            }
            if (totalAdd <= 0 || totalAdd > GetFreeBlessingPoints()) return false;

            for (int i = 0; i < 8; i++)
                Profile.BlessingPoints[i] += deltas[i];

            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public bool TryResetBlessingPoints()
        {
            if (GetSpentBlessingPoints() <= 0) return false;
            for (int i = 0; i < 8; i++) Profile.BlessingPoints[i] = 0;
            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // ==================== 4. 灵脉洞穴 · 探脉 / 6槽打磨 / 5阵共鸣 ====================

        public int GetCavernExpNeed() => 4 + Profile.CavernLevel * 3;
        public int GetPolishExpNeed() => 3 + Profile.PolishLevel * 3;

        public bool TryExploreCavern(bool oneKey, out int highestRarityFound, out int totalDustGained)
        {
            highestRarityFound = 0;
            totalDustGained = 0;
            const int costPerExplore = 5;
            if (Profile.CavernStamina < costPerExplore) return false;

            int loops = oneKey ? Math.Min(6, Profile.CavernStamina / costPerExplore) : 1;
            int foundCount = 0;

            for (int k = 0; k < loops; k++)
            {
                int emptySlot = -1;
                for (int s = 0; s < 6; s++)
                {
                    if (Profile.CrystalQueueRarity[s] <= 0) { emptySlot = s; break; }
                }
                if (emptySlot < 0) break;
                if (Profile.CavernStamina < costPerExplore) break;

                Profile.CavernStamina -= costPerExplore;
                Profile.CavernExp++;
                if (Profile.CavernExp >= GetCavernExpNeed())
                {
                    Profile.CavernExp = 0;
                    Profile.CavernLevel++;
                }

                double r = _metaRng.NextDouble();
                double lvBonus = Math.Min(0.28, (Profile.CavernLevel - 1) * 0.04);
                int rarity = r < 0.06 + lvBonus * 0.35 ? 5
                           : r < 0.18 + lvBonus * 0.65 ? 4
                           : r < 0.44 + lvBonus ? 3
                           : r < 0.75 ? 2 : 1;

                Profile.CrystalQueueRarity[emptySlot] = rarity;
                Profile.CrystalQueueProgress[emptySlot] = 0;
                if (rarity > highestRarityFound) highestRarityFound = rarity;

                int dust = 18 + rarity * 12;
                totalDustGained += dust;
                foundCount++;
            }

            if (foundCount == 0) return false;
            Profile.TotalCavernExplores += foundCount;
            AddCurrency(CurrencyType.ArcaneDust, totalDustGained);
            RecordDailyActivityAction("daily_act_caverns", foundCount);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool TryPolishCrystal(int slotIdx, bool oneKey, out bool completed, out int newAltarPower)
        {
            completed = false;
            newAltarPower = 0;
            if (slotIdx < 0 || slotIdx >= 6) return false;
            int rarity = Profile.CrystalQueueRarity[slotIdx];
            if (rarity <= 0) return false;

            int prog = Profile.CrystalQueueProgress[slotIdx];
            if (prog < 40)
            {
                int stepNeed = oneKey ? Math.Max(1, (40 - prog + 9) / 10) : 1;
                int staminaCost = stepNeed * 3;
                if (Profile.CavernStamina < staminaCost)
                {
                    if (Profile.CavernStamina < 3) return false;
                    stepNeed = Profile.CavernStamina / 3;
                    staminaCost = stepNeed * 3;
                }
                Profile.CavernStamina -= staminaCost;
                prog = Math.Min(40, prog + stepNeed * 10);
                Profile.CrystalQueueProgress[slotIdx] = prog;
            }

            if (prog >= 40)
            {
                completed = true;
                Profile.PolishExp++;
                if (Profile.PolishExp >= GetPolishExpNeed())
                {
                    Profile.PolishExp = 0;
                    Profile.PolishLevel++;
                }

                // 自动共鸣进 5 座灵阵中最弱或匹配的一座，永久提升属性与战力！
                int altarIdx = (rarity - 1) % 5;
                int minAltar = altarIdx;
                for (int a = 0; a < 5; a++)
                {
                    if (Profile.ResonatedCrystalPower[a] < Profile.ResonatedCrystalPower[minAltar])
                        minAltar = a;
                }
                int powerVal = rarity * 26 + Profile.PolishLevel * 12 + _metaRng.Next(8, 22);
                if (powerVal > Profile.ResonatedCrystalPower[minAltar])
                {
                    Profile.ResonatedCrystalTier[minAltar] = rarity;
                    Profile.ResonatedCrystalPower[minAltar] = powerVal;
                    newAltarPower = powerVal;
                }
                else
                {
                    // 溢出化作灵尘与铜钱补偿
                    AddCurrency(CurrencyType.ArcaneDust, rarity * 25);
                    AddCurrency(CurrencyType.Gold, rarity * 65);
                    newAltarPower = Profile.ResonatedCrystalPower[minAltar];
                }

                Profile.CrystalQueueRarity[slotIdx] = 0;
                Profile.CrystalQueueProgress[slotIdx] = 0;
                CommitMutation(MutationPresets.CombatGrowth);
                return true;
            }

            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        /// <summary>轻度减负：一键自动消耗体力完成「探脉掘晶 → 满40精磨 → 5座灵阵自动择优共鸣 → 溢出自动熔红晶铜钱」全链路。</summary>
        public bool TryOneKeyCavernHarvest(
            out int exploredCount, out int polishedCount, out int upgradedAltars,
            out int totalDustGained, out int totalGoldGained, out int powerDelta)
        {
            exploredCount = 0;
            polishedCount = 0;
            upgradedAltars = 0;
            totalDustGained = 0;
            totalGoldGained = 0;
            powerDelta = 0;

            int pwrBefore = Battle.Stats.TotalPower;
            int dustBefore = GetCurrency(CurrencyType.ArcaneDust);
            int goldBefore = GetCurrency(CurrencyType.Gold);
            bool anyAction = false;

            // 先把队列中已有待磨灵晶尽量磨完共鸣，腾出 6 个探矿槽位
            for (int guard = 0; guard < 18; guard++)
            {
                bool didStep = false;

                for (int s = 0; s < 6; s++)
                {
                    if (Profile.CrystalQueueRarity[s] <= 0) continue;
                    int needSteps = Math.Max(1, (40 - Profile.CrystalQueueProgress[s] + 9) / 10);
                    int needSta = needSteps * 3;
                    if (Profile.CavernStamina < 3) break;
                    // 若体力足够打磨完该晶或已无多余体力去探新矿，立即精磨
                    if (Profile.CavernStamina >= needSta || Profile.CavernStamina < 5)
                    {
                        int altarSumBefore = SumAltarPower();
                        if (TryPolishCrystal(s, oneKey: true, out bool done, out _))
                        {
                            anyAction = true;
                            didStep = true;
                            if (done)
                            {
                                polishedCount++;
                                if (SumAltarPower() > altarSumBefore) upgradedAltars++;
                            }
                        }
                    }
                }

                // 若还有至少 5 体力且队列有空位，继续探脉 1 次，随后下轮立即打磨共鸣
                int emptySlot = -1;
                for (int s = 0; s < 6; s++)
                    if (Profile.CrystalQueueRarity[s] <= 0) { emptySlot = s; break; }

                if (emptySlot >= 0 && Profile.CavernStamina >= 5)
                {
                    if (TryExploreCavern(false, out _, out _))
                    {
                        exploredCount++;
                        anyAction = true;
                        didStep = true;
                    }
                }

                if (!didStep) break;
            }

            if (!anyAction) return false;
            CommitMutation(MutationPresets.CombatGrowth);
            totalDustGained = Math.Max(0, GetCurrency(CurrencyType.ArcaneDust) - dustBefore);
            totalGoldGained = Math.Max(0, GetCurrency(CurrencyType.Gold) - goldBefore);
            powerDelta = Battle.Stats.TotalPower - pwrBefore;
            PushLog($"灵脉一键掘磨：探矿{exploredCount}次 · 精磨{polishedCount}晶 · 灵阵跃升{upgradedAltars}处");
            return true;
        }

        int SumAltarPower()
        {
            int sum = 0;
            for (int i = 0; i < 5; i++) sum += Profile.ResonatedCrystalPower[i];
            return sum;
        }

        public bool TryRefillCavernStamina(bool byAd)
        {
            if (byAd)
            {
                if (Profile.DailyCavernRefillLeft <= 0) return false;
                Profile.DailyCavernRefillLeft--;
                RecordAdWatched("cavern_stamina");
            }
            else
            {
                if (!SpendCurrency(CurrencyType.Jade, 30)) return false;
            }
            Profile.CavernStamina = Math.Min(60, Profile.CavernStamina + 20);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public void GetCavernResonanceSummary(out int atk, out int hp, out int def, out float critPct, out float skillPct)
        {
            CavernCrystalStatContributor.CalcCavernTotals(Profile, out atk, out hp, out def, out float critRate, out float skillBonus, out _);
            critPct = critRate * 100f;
            skillPct = skillBonus * 100f;
        }

        // ==================== 5. 江湖坊市里程碑与每日免费福利（严格 100% IAA） ====================

        public bool IsMilestonePackClaimed(int idx) => (Profile.ClaimedMilestonePackMask & (1 << idx)) != 0;

        public bool CanClaimMilestonePack(int idx)
        {
            if (idx < 0 || idx >= MilestonePacks.Length) return false;
            if (IsMilestonePackClaimed(idx)) return false;
            var def = MilestonePacks[idx];
            int cleared = Math.Max(Profile.HighestStageCleared, Battle.StageIndex);
            return cleared >= def.ReqStage && GetCurrency(CurrencyType.Jade) >= def.JadeCost;
        }

        public bool TryClaimMilestonePack(int idx)
        {
            if (!CanClaimMilestonePack(idx)) return false;
            var def = MilestonePacks[idx];
            if (def.JadeCost > 0 && !SpendCurrency(CurrencyType.Jade, def.JadeCost)) return false;

            Profile.ClaimedMilestonePackMask |= (1 << idx);
            AddCurrency(def.Reward1, def.Amount1);
            AddCurrency(def.Reward2, def.Amount2);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool IsDailyFreeGiftClaimed(int idx) => (Profile.DailyFreeShopClaimedMask & (1 << idx)) != 0;

        public int GetScaledDailyFreeGiftAmount(int idx)
        {
            if (idx < 0 || idx >= DailyFreeGifts.Length) return 0;
            var def = DailyFreeGifts[idx];
            return ScaleDailyCurrencyIfNeeded(def.Reward, def.Amount);
        }

        public bool TryClaimDailyFreeGift(int idx)
        {
            if (idx < 0 || idx >= DailyFreeGifts.Length) return false;
            if (IsDailyFreeGiftClaimed(idx)) return false;
            var def = DailyFreeGifts[idx];
            Profile.DailyFreeShopClaimedMask |= (1 << idx);
            Profile.TotalShopClaims++;
            RecordDailyActivityAction("daily_act_shop_arena", 1);
            if (def.RequireAd) RecordAdWatched("shop_daily_gift_" + idx);
            AddCurrency(def.Reward, GetScaledDailyFreeGiftAmount(idx));
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        // ==================== 6. 关卡首领挑战预览（对标《无尽宝藏》顶部 Boss 弹窗！） ====================

        public void GetStageBossPreview(out string bossName, out int recommendPower, out int rewardSoul, out int rewardJade)
        {
            GetStageBossPreview(out bossName, out recommendPower, out rewardSoul, out rewardJade, out _, out _, out _, out _);
        }

        public void GetStageBossPreview(
            out string bossName, out int recommendPower, out int rewardSoul, out int rewardJade,
            out BossMechanicKind mechanic, out string mechTag, out string mechDesc, out int counterSpec)
        {
            int st = Math.Max(1, Battle.StageIndex);
            BattleSim.GetBossArchetypeInfo(st, out mechanic, out string title, out mechTag, out mechDesc, out counterSpec);
            bossName = $"{title} · Lv.{st * 5}";
            recommendPower = SimBalance.GetBossRecommendedPower(st);
            SimBalance.GetStageClearRewards(st, out rewardSoul, out rewardJade);
        }

        public string GetStageBossArtKey()
        {
            BattleSim.GetBossArchetypeInfo(Math.Max(1, Battle.StageIndex), out _, out _, out _, out string artKey, out _, out _, out _);
            return artKey;
        }

        public string GetStageBossRoleLabel()
        {
            var bt = EnemyCatalog.GetStageBossArchetype(Math.Max(1, Battle.StageIndex));
            return EnemyCatalog.Get(bt).RoleLabel;
        }

        // ==================== 6.5 妖魔图鉴（18 席水墨妖魔/首领收集，每只永久 +1.2% 全属性封顶 +25% + 首杀灵玉） ====================

        public bool IsBestiaryUnlocked(EnemyArchetype type)
        {
            return Profile.UnlockedBestiaryIds != null && Profile.UnlockedBestiaryIds.Contains((int)type);
        }

        public int UnlockedBestiaryCount => Profile.UnlockedBestiaryIds != null ? Profile.UnlockedBestiaryIds.Count : 0;

        public float GetBestiaryBonusPct() => Math.Min(0.25f, UnlockedBestiaryCount * 0.010f);

        public bool RegisterBestiaryKill(EnemyArchetype type)
        {
            int id = (int)type;
            if (id < 0 || id >= EnemyCatalog.TotalArchetypes) return false;
            if (Profile.UnlockedBestiaryIds == null) Profile.UnlockedBestiaryIds = new List<int>();
            if (Profile.UnlockedBestiaryIds.Contains(id)) return false;

            Profile.UnlockedBestiaryIds.Add(id);
            var def = EnemyCatalog.Get(type);
            if (def.BestiaryJade > 0)
                AddCurrency(CurrencyType.Jade, def.BestiaryJade);
            PushLog($"收录妖魔图鉴【{def.Name}】！全属性+1% · 灵玉+{def.BestiaryJade}");
            CommitMutation(MutationFlags.Stats | MutationFlags.Save);
            return true;
        }

        // ==================== 7. 仙盟（公会 Guild）完整养成与交互系统 ====================

        public static readonly string[] GuildTechNames = { "盟威 · 斩锋", "盟佑 · 护体", "盟锋 · 破绽", "盟运 · 炉火" };
        public static readonly string[] GuildTechDescs = { "每级全员攻击 +3.5%", "每级全员气血 +3.5%", "每级暴击率 +1.0%", "每级炼炉高品运 +3%" };

        public static readonly (string Name, CurrencyType Cur, int Amt, int Cost, int Limit)[] GuildShopOffers =
        {
            ("魂晶匣 ×50",     CurrencyType.SoulStone,    50, 60,  3),
            ("心法残卷 ×12",   CurrencyType.TalentScroll, 12, 80,  3),
            ("唤灵仙符 ×2",    CurrencyType.SummonTicket,  2, 120, 2),
            ("强化精铁 ×10",   CurrencyType.EnhanceStone, 10, 75,  3),
        };

        public int GetGuildExpNeed() => 120 + (Profile.GuildLevel - 1) * 90;
        public int GetGuildTechCost(int idx) => 50 + Profile.GuildTechLevels[Math.Clamp(idx, 0, 3)] * 35;

        public bool TryGuildDonate(int mode, out int contribGain)
        {
            contribGain = 0;
            if (Profile.DailyGuildDonateLeft <= 0) return false;
            int expGain;
            if (mode == 0)
            {
                contribGain = 60;
                expGain = 45;
            }
            else if (mode == 1)
            {
                if (!SpendCurrency(CurrencyType.Gold, 200)) return false;
                contribGain = 100;
                expGain = 80;
            }
            else
            {
                if (!SpendCurrency(CurrencyType.Jade, 50)) return false;
                contribGain = 220;
                expGain = 180;
            }

            Profile.DailyGuildDonateLeft--;
            Profile.TotalGuildDonates++;
            Profile.GuildContrib += contribGain;
            Profile.GuildExp += expGain;
            while (Profile.GuildExp >= GetGuildExpNeed())
            {
                Profile.GuildExp -= GetGuildExpNeed();
                Profile.GuildLevel++;
                PushLog($"【{Profile.GuildName}】晋升至 Lv.{Profile.GuildLevel}，仙盟气运大涨！");
            }
            PushLog($"仙盟捐献成功，获仙盟贡献 +{contribGain}！");
            RecordDailyActivityAction("daily_act_donates", 1);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool TryUpgradeGuildTech(int techIdx)
        {
            if (techIdx < 0 || techIdx >= 4) return false;
            int lv = Profile.GuildTechLevels[techIdx];
            if (lv >= 20) return false;
            int cost = GetGuildTechCost(techIdx);
            if (Profile.GuildContrib < cost) return false;

            Profile.GuildContrib -= cost;
            Profile.GuildTechLevels[techIdx] = lv + 1;
            Battle.ForgeLuckBoost = Math.Clamp(Profile.GuildTechLevels[3], 0, 20) * 0.03f;
            PushLog($"仙盟科技【{GuildTechNames[techIdx]}】升至 Lv.{lv + 1}！");
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        public bool TryEnterGuildBossBattle(out string failReason)
        {
            return TryEnterDungeon(4, out failReason);
        }

        public bool TryChallengeGuildBoss(out int dmgDealt, out int contribGain, out int soulGain)
        {
            dmgDealt = 0;
            contribGain = 0;
            soulGain = 0;
            if (Profile.DailyGuildBossLeft <= 0) return false;

            Profile.DailyGuildBossLeft--;
            Profile.AddExtInt("total_demon_trials", 1, monotonicMax: true);
            RecordDailyActivityAction("daily_act_demon_trial", 1);
            dmgDealt = Math.Max(3500, Battle.Stats.TotalPower * 3 + _metaRng.Next(400, 1600));
            if (dmgDealt > Profile.GuildBossBestDamage) Profile.GuildBossBestDamage = dmgDealt;
            if (GetDungeonClearedTier(4) <= 0)
                Profile.SetExtInt("demon_trial_cleared_tier", 1, monotonicMax: true);
            int tier = Math.Max(1, GetDungeonClearedTier(4));
            soulGain = 24 + Math.Min(36, tier * 3) + Math.Min(24, dmgDealt / 15000);
            int dustGain = 180 + tier * 25;
            int jadeGain = 35 + Math.Min(55, tier * 4 + dmgDealt / 50000);
            contribGain = jadeGain;

            AddCurrency(CurrencyType.SoulStone, soulGain);
            AddCurrency(CurrencyType.ArcaneDust, dustGain);
            AddCurrency(CurrencyType.Jade, jadeGain);
            PushLog($"镇魔试炼大捷，造成 {dmgDealt:N0} 伤害！获魂晶+{soulGain} 红晶+{dustGain} 灵玉+{jadeGain}");
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool TryBuyGuildShopOffer(int idx)
        {
            if (idx < 0 || idx >= GuildShopOffers.Length) return false;
            var of = GuildShopOffers[idx];
            if (Profile.DailyGuildShopBought[idx] >= of.Limit) return false;
            if (Profile.GuildContrib < of.Cost) return false;

            Profile.GuildContrib -= of.Cost;
            Profile.DailyGuildShopBought[idx]++;
            AddCurrency(of.Cur, of.Amt);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // ==================== 8. 演武场（竞技场 Arena）云端真人镜像 + 诚实宗师幻影 + 真 1v1 擂台对战 ====================

        public struct ArenaRivalDef
        {
            public string MirrorId;
            public string Name;
            public string Title;
            public int Power;
            public int Rank;
            public int SpecIndex; // 0=狂刃 1=墨风 2=霸体
            public bool IsRealPlayer;
            public int RewardHonor;
            public int RewardScore;
        }

        readonly List<ArenaRivalDef> _cloudArenaRivals = new List<ArenaRivalDef>(3);
        ArenaRivalDef _pendingArenaRival;
        bool _hasPendingArenaRival;

        public bool HasCloudArenaRivals => _cloudArenaRivals.Count > 0;
        public int RealCloudArenaRivalCount => _cloudArenaRivals.Count;

        /// <summary>注入来自 CloudBase mohuo-api /arena/rivals 的真实云端玩家异步镜像（冷启动不足 3 人时其余位置自动以【宗师幻影】透明补齐）。</summary>
        public void SetCloudArenaRivals(IReadOnlyList<ArenaRivalDef> cloudRivals)
        {
            _cloudArenaRivals.Clear();
            if (cloudRivals == null) return;
            for (int i = 0; i < cloudRivals.Count && _cloudArenaRivals.Count < 3; i++)
            {
                var r = cloudRivals[i];
                if (string.IsNullOrEmpty(r.Name) || r.Power <= 0) continue;
                r.IsRealPlayer = true;
                r.SpecIndex = Math.Clamp(r.SpecIndex, 0, 2);
                _cloudArenaRivals.Add(r);
            }
        }

        public static readonly (string Name, CurrencyType Cur, int Amt, int HonorCost, int Limit)[] ArenaShopOffers =
        {
            ("魂晶袋 ×40",     CurrencyType.SoulStone,    40, 50,  3),
            ("红晶匣 ×280",    CurrencyType.ArcaneDust,  280, 60,  3),
            ("唤灵仙符 ×2",    CurrencyType.SummonTicket,  2, 110, 2),
            ("心法残卷 ×10",   CurrencyType.TalentScroll, 10, 70,  3),
        };

        public string GetArenaTierName()
        {
            int s = Profile.ArenaScore;
            if (s >= 2200) return "无双剑圣";
            if (s >= 1700) return "紫霄剑尊";
            if (s >= 1350) return "黄金宗师";
            if (s >= 1120) return "白银剑侠";
            return "青铜剑徒";
        }

        public ArenaRivalDef[] GetArenaRivals()
        {
            int myPwr = Math.Max(1200, Battle.Stats.TotalPower);
            int myRank = Math.Max(4, Profile.ArenaRank);
            int[] rewHonor = { 45, 70, 105 };
            int[] rewScore = { 24, 42, 68 };
            int[] rankSteps = { 4, 11, 22 };

            // 默认 3 位诚实标注的【宗师幻影】试炼官（绝不冒充真实玩家！）
            var slots = new[]
            {
                new ArenaRivalDef
                {
                    MirrorId = "npc_0", Name = "青竹剑影", Title = "宗师幻影 · 狂刃",
                    Power = (int)(myPwr * 0.82f), Rank = Math.Max(1, myRank - rankSteps[0]),
                    SpecIndex = 0, IsRealPlayer = false, RewardHonor = rewHonor[0], RewardScore = rewScore[0]
                },
                new ArenaRivalDef
                {
                    MirrorId = "npc_1", Name = "墨风剑影", Title = "宗师幻影 · 墨风",
                    Power = (int)(myPwr * 1.02f), Rank = Math.Max(1, myRank - rankSteps[1]),
                    SpecIndex = 1, IsRealPlayer = false, RewardHonor = rewHonor[1], RewardScore = rewScore[1]
                },
                new ArenaRivalDef
                {
                    MirrorId = "npc_2", Name = "玄甲剑影", Title = "宗师幻影 · 霸体",
                    Power = (int)(myPwr * 1.24f), Rank = Math.Max(1, myRank - rankSteps[2]),
                    SpecIndex = 2, IsRealPlayer = false, RewardHonor = rewHonor[2], RewardScore = rewScore[2]
                },
            };

            if (_cloudArenaRivals.Count == 0) return slots;

            // 按真实战力比例精准落位（<0.95x 入稳胜槽，0.95~1.35x 入均势槽，>1.35x 入高阶试剑槽），同时保留至少 1 个合理可胜目标
            bool[] filled = new bool[3];
            for (int i = 0; i < _cloudArenaRivals.Count; i++)
            {
                var real = _cloudArenaRivals[i];
                float ratio = real.Power / (float)Math.Max(1, myPwr);
                int preferred = ratio < 0.95f ? 0 : (ratio <= 1.35f ? 1 : 2);
                int targetSlot = preferred;
                if (filled[targetSlot])
                {
                    targetSlot = -1;
                    for (int k = 0; k < 3; k++)
                        if (!filled[k]) { targetSlot = k; break; }
                }
                if (targetSlot < 0) continue;

                filled[targetSlot] = true;
                real.RewardHonor = rewHonor[targetSlot];
                real.RewardScore = rewScore[targetSlot];
                real.Rank = Math.Max(1, Math.Min(real.Rank > 0 ? real.Rank : myRank, myRank - rankSteps[targetSlot]));
                slots[targetSlot] = real;
            }
            return slots;
        }

        /// <summary>进入演武场真 1v1 山巅实机擂台对决（取代旧版文字掷骰子假结算）。</summary>
        public bool TryEnterArenaRivalBattle(int rivalIdx, out string failReason)
        {
            failReason = "";
            if (rivalIdx < 0 || rivalIdx >= 3) { failReason = "无效的演武对手"; return false; }
            if (Battle.Mode != BattleMode.MainCampaign && Battle.Phase != BattlePhase.DungeonResult)
            {
                failReason = "正在秘境/擂台激战中，请先完成当前战斗！";
                return false;
            }
            if (Profile.DailyDungeonLeft[3] <= 0)
            {
                failReason = "今日演武切磋次数已用尽，明日零点重置！";
                return false;
            }

            var rivals = GetArenaRivals();
            var r = rivals[rivalIdx];
            Profile.DailyDungeonLeft[3]--;
            Profile.TotalArenaBattles++;
            RecordDailyActivityAction("daily_act_shop_arena", 1);

            _pendingArenaRival = r;
            _hasPendingArenaRival = true;
            LastDungeonSettlement = null;

            bool ok = Battle.EnterArenaDuel(r.Name, r.Power, r.SpecIndex, r.IsRealPlayer, Math.Max(1, r.Rank));
            if (!ok)
            {
                _hasPendingArenaRival = false;
                Profile.DailyDungeonLeft[3]++;
                failReason = "进入演武擂台失败";
                return false;
            }
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool TryChallengeArenaRival(int rivalIdx, out bool victory, out int scoreGain, out int honorGain)
        {
            victory = false;
            scoreGain = 0;
            honorGain = 0;
            if (rivalIdx < 0 || rivalIdx >= 3) return false;
            if (Profile.DailyDungeonLeft[3] <= 0) return false;

            var rivals = GetArenaRivals();
            var r = rivals[rivalIdx];
            Profile.DailyDungeonLeft[3]--;
            Profile.TotalArenaBattles++;

            int myPwr = Battle.Stats.TotalPower;
            // 战力相近允许武学暴击翻盘，保证爽快与策略感
            float winProb = Math.Clamp(0.55f + (myPwr - r.Power) / (float)Math.Max(1, r.Power) * 1.6f, 0.22f, 0.98f);
            victory = myPwr >= r.Power || _metaRng.NextDouble() < winProb;

            if (victory)
            {
                scoreGain = r.RewardScore;
                honorGain = r.RewardHonor;
                Profile.ArenaScore += scoreGain;
                Profile.ArenaRank = Math.Max(1, Math.Min(Profile.ArenaRank - 1, r.Rank));
                Profile.ArenaHonor += honorGain;
                AddCurrency(CurrencyType.Jade, 25);
                AddCurrency(CurrencyType.SoulStone, 5);
                PushLog($"演武场击败【{r.Name}】！排名跃升至第 {Profile.ArenaRank} 名，获荣誉+{honorGain}");
            }
            else
            {
                honorGain = 20;
                Profile.ArenaHonor += honorGain;
                PushLog($"演武场惜败【{r.Name}】，获励志演武荣誉 +20");
            }
            RecordDailyActivityAction("daily_act_shop_arena", 1);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool TryBuyArenaShopOffer(int idx)
        {
            if (idx < 0 || idx >= ArenaShopOffers.Length) return false;
            var of = ArenaShopOffers[idx];
            if (Profile.DailyArenaShopBought[idx] >= of.Limit) return false;
            if (Profile.ArenaHonor < of.HonorCost) return false;

            Profile.ArenaHonor -= of.HonorCost;
            Profile.DailyArenaShopBought[idx]++;
            AddCurrency(of.Cur, of.Amt);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // ==================== 9. 装备词缀洗炼（对标《无尽宝藏》词缀洗炼·专属神装） ====================

        public int GetReforgeDustCost(EquipItem item, int lockMask)
        {
            if (item == null) return 0;
            int locked = CountSetBits(lockMask);
            int baseDust = 30 + (int)item.Rarity * 20;
            return baseDust + locked * 35;
        }

        public int GetReforgeJadeLockCost(int lockMask)
        {
            int locked = CountSetBits(lockMask);
            return locked * 20;
        }

        /// <summary>按当前启用流派标注【推荐锁】极品词缀，让洗炼不再凭感觉猜词条。</summary>
        public static bool IsAffixRecommendedForSpec(int specIndex, AffixType affix)
        {
            int spec = Math.Clamp(specIndex, 0, 2);
            return spec switch
            {
                0 => affix == AffixType.CritRate || affix == AffixType.CritDamage || affix == AffixType.BossDamage, // 狂刃：暴击/暴伤/首领破盾爆发
                1 => affix == AffixType.AttackSpeed || affix == AffixType.SkillDamage || affix == AffixType.CritRate, // 墨风：高攻速叠墨焰 + 技能引爆
                _ => affix == AffixType.Lifesteal || affix == AffixType.CritRate || affix == AffixType.BossDamage, // 霸体：吸血续命 + 压血反斩首领
            };
        }

        public static string GetSpecReforgeTip(int specIndex)
        {
            return Math.Clamp(specIndex, 0, 2) switch
            {
                0 => "狂刃推荐锁：暴击几率 · 暴击伤害 · 首领增伤",
                1 => "墨风推荐锁：攻击速度 · 技能增伤 · 暴击几率",
                _ => "霸体推荐锁：攻击吸血 · 暴击几率 · 首领增伤",
            };
        }

        public bool TryReforgeEquipAffixes(EquipSlot slot, int lockMask, bool useFreeOrAd, out string summary)
        {
            summary = "";
            var item = Battle.Equipped[(int)slot];
            if (item == null) { summary = "该部位暂未穿戴装备"; return false; }
            if (item.Rarity < Rarity.Uncommon) { summary = "普通白装无法洗炼词缀"; return false; }

            int lockCount = CountSetBits(lockMask);
            int totalAffix = item.Affixes != null ? item.Affixes.Count : 0;
            if (totalAffix > 0 && lockCount >= totalAffix)
            {
                summary = "请至少保留 1 条未锁定词缀再洗炼";
                return false;
            }

            int jadeLockCost = GetReforgeJadeLockCost(lockMask);
            int dustCost = GetReforgeDustCost(item, lockMask);

            if (jadeLockCost > 0 && GetCurrency(CurrencyType.Jade) < jadeLockCost)
            {
                summary = $"锁词条需 {jadeLockCost} 灵玉";
                return false;
            }

            if (useFreeOrAd)
            {
                if (Profile.DailyFreeReforgeLeft > 0)
                    Profile.DailyFreeReforgeLeft--;
                else
                    RecordAdWatched("equip_reforge");
            }
            else
            {
                if (GetCurrency(CurrencyType.ArcaneDust) < dustCost)
                {
                    summary = $"红晶不足（需 {dustCost} 红晶）";
                    return false;
                }
                SpendCurrency(CurrencyType.ArcaneDust, dustCost);
            }

            if (jadeLockCost > 0)
                SpendCurrency(CurrencyType.Jade, jadeLockCost);

            int pBefore = Battle.Stats.TotalPower;
            if (!Battle.RerollEquipAffixes(item, lockMask))
            {
                summary = "洗炼未生效";
                return false;
            }

            Profile.TotalReforges++;
            CheckPowerChange();
            int delta = Battle.Stats.TotalPower - pBefore;
            summary = delta >= 0 ? $"洗炼成功！战力 +{delta}" : $"洗炼完成（战力 {delta}）";
            PushLog($"【{item.Name}】词缀洗炼完成，{summary}");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public void GetActiveSetCounts(out int canglan, out int chiyan, out int xuanjia)
        {
            canglan = chiyan = xuanjia = 0;
            for (int i = 0; i < Battle.Equipped.Length; i++)
            {
                var eq = Battle.Equipped[i];
                if (eq == null) continue;
                if (eq.SetId == EquipSetId.CanglanWind) canglan++;
                else if (eq.SetId == EquipSetId.ChiyanBurst) chiyan++;
                else if (eq.SetId == EquipSetId.XuanjiaGuard) xuanjia++;
            }
        }

        // ==================== 10. 江湖密令兑换码系统（对标《无尽宝藏》开服礼包码） ====================

        public struct GiftCodeDef
        {
            public string Code;
            public string Title;
            public CurrencyType Cur1;
            public int Amt1;
            public CurrencyType Cur2;
            public int Amt2;
        }

        public static readonly GiftCodeDef[] GiftCodes =
        {
            new GiftCodeDef { Code = "SHUABAO666",  Title = "大侠初入江湖礼", Cur1 = CurrencyType.SoulStone,    Amt1 = 25,  Cur2 = CurrencyType.Jade,         Amt2 = 120 },
            new GiftCodeDef { Code = "SHUABAO888",  Title = "淬炉刷宝灵尘礼", Cur1 = CurrencyType.ArcaneDust,   Amt1 = 360, Cur2 = CurrencyType.EnhanceStone, Amt2 = 12  },
            new GiftCodeDef { Code = "DAXIA2026",   Title = "剑灵唤魂仙符礼", Cur1 = CurrencyType.SummonTicket, Amt1 = 5,   Cur2 = CurrencyType.TalentScroll, Amt2 = 20  },
            new GiftCodeDef { Code = "VIP666",      Title = "侠客尊享补给礼", Cur1 = CurrencyType.Gold,         Amt1 = 1800,Cur2 = CurrencyType.SpeedupTicket,Amt2 = 5   },
        };

        public bool IsGiftCodeRedeemed(int idx)
        {
            if (idx < 0 || idx >= GiftCodes.Length) return true;
            return (Profile.RedeemedCodeMask & (1 << idx)) != 0;
        }

        public bool TryRedeemGiftCode(string rawCode, out string summary)
        {
            summary = "";
            if (string.IsNullOrWhiteSpace(rawCode))
            {
                summary = "请输入江湖密令";
                return false;
            }
            string norm = rawCode.Trim().ToUpperInvariant();
            for (int i = 0; i < GiftCodes.Length; i++)
            {
                if (!string.Equals(GiftCodes[i].Code, norm, StringComparison.Ordinal)) continue;
                if (IsGiftCodeRedeemed(i))
                {
                    summary = $"密令 {norm} 已领取过，无法重复兑换";
                    return false;
                }
                Profile.RedeemedCodeMask |= (1 << i);
                var def = GiftCodes[i];
                AddCurrency(def.Cur1, def.Amt1);
                AddCurrency(def.Cur2, def.Amt2);
                summary = $"兑换【{def.Title}】成功！";
                PushLog($"江湖密令 {norm} 生效：{summary}");
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                return true;
            }

            // 支持云端热配江湖密令（运营后台 60 秒热增渠道/群福利码，零发包即刻生效）
            var remoteDef = LiveOpsEvaluator.FindActiveGiftCode(LiveOpsConfig, norm, Clock.UtcNowSeconds);
            if (remoteDef != null)
            {
                string extKey = $"gc_{norm}";
                if (Profile.GetExtInt(extKey, 0) > 0)
                {
                    summary = $"密令 {norm} 已领取过，无法重复兑换";
                    return false;
                }
                Profile.SetExtInt(extKey, 1, monotonicMax: true);
                int grantedItems = GrantLiveOpsRewardList(remoteDef.rewards);
                string title = string.IsNullOrEmpty(remoteDef.title) ? norm : remoteDef.title;
                summary = grantedItems > 0 ? $"兑换【{title}】成功！" : $"密令 {norm} 已生效！";
                PushLog($"云端江湖密令 {norm} 生效：{summary}");
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
                return true;
            }

            summary = $"无效或已过期密令：{norm}";
            return false;
        }

        // ==================== 11. 飞鸽传书 · 江湖系统邮件箱（云端热发补偿/开服贺礼/节日福利） ====================

        static readonly LiveOpsMailDef BuiltinLaunchWelcomeMail = new LiveOpsMailDef
        {
            id = "mail_launch_welcome_v1",
            title = "宗门迎新帖 · 开服见面礼",
            sender = "墨韵宗门掌教",
            body = "少侠初入墨韵江湖，宗门特备魂晶、灵玉与唤灵仙符助少侠快速启程！后续维护补偿与节日豪礼亦将由此飞鸽送达。",
            rewards = new[]
            {
                new LiveOpsRewardItem { itemId = "soul_stone", qty = 30 },
                new LiveOpsRewardItem { itemId = "jade", qty = 150 },
                new LiveOpsRewardItem { itemId = "summon_ticket", qty = 2 }
            }
        };

        int GrantLiveOpsRewardList(LiveOpsRewardItem[] rewards)
        {
            if (rewards == null || rewards.Length == 0) return 0;
            int granted = 0;
            for (int i = 0; i < rewards.Length; i++)
            {
                var item = rewards[i];
                if (item == null || item.qty <= 0) continue;
                if (LiveOpsEvaluator.TryMapItemIdToCurrency(item.itemId, out var cur))
                {
                    int safeQty = Math.Min(LiveOpsEvaluator.MaxSafeRewardQty, item.qty);
                    AddCurrency(cur, safeQty);
                    granted++;
                }
            }
            return granted;
        }

        public List<LiveOpsMailDef> GetActiveSystemMails()
        {
            return LiveOpsEvaluator.GetActiveMails(LiveOpsConfig, Clock.UtcNowSeconds);
        }

        public bool IsSystemMailClaimed(string mailId)
        {
            if (string.IsNullOrEmpty(mailId)) return true;
            return Profile.GetExtInt($"mail_{mailId}", 0) > 0;
        }

        public int GetUnclaimedSystemMailCount()
        {
            var mails = GetActiveSystemMails();
            int count = 0;
            for (int i = 0; i < mails.Count; i++)
                if (!IsSystemMailClaimed(mails[i].id)) count++;
            return count;
        }

        public bool TryClaimSystemMail(string mailId, out string summary)
        {
            summary = "";
            if (string.IsNullOrEmpty(mailId)) return false;
            if (IsSystemMailClaimed(mailId))
            {
                summary = "该封飞鸽传书附件已领取";
                return false;
            }
            var mails = GetActiveSystemMails();
            LiveOpsMailDef target = null;
            for (int i = 0; i < mails.Count; i++)
            {
                if (string.Equals(mails[i].id, mailId, StringComparison.Ordinal))
                {
                    target = mails[i];
                    break;
                }
            }
            if (target == null)
            {
                summary = "邮件已过期或不存在";
                return false;
            }
            Profile.SetExtInt($"mail_{target.id}", 1, monotonicMax: true);
            GrantLiveOpsRewardList(target.rewards);
            summary = $"已领取【{target.title}】附件！";
            PushLog($"★ 飞鸽传书：{summary}");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool TryClaimAllSystemMails(out int claimedCount, out string summary)
        {
            claimedCount = 0;
            var mails = GetActiveSystemMails();
            for (int i = 0; i < mails.Count; i++)
            {
                if (!IsSystemMailClaimed(mails[i].id) && TryClaimSystemMail(mails[i].id, out _))
                    claimedCount++;
            }
            summary = claimedCount > 0
                ? $"一键收取 {claimedCount} 封飞鸽传书附件！"
                : "暂无待领取的系统邮件";
            return claimedCount > 0;
        }

        public void SetAudioMuted(bool muted)
        {
            Profile.AudioMuted = muted;
            SaveDirty = true;
        }

        static int CountSetBits(int mask)
        {
            int c = 0;
            while (mask != 0) { c += mask & 1; mask >>= 1; }
            return c;
        }
    }
}
