using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 剑灵阁（首赠/保底召唤/碎片升星/双槽上阵）与妖窟秘境（实机进入/扫荡/奖励结算）领域（GameSession.SpiritsAndDungeons）。
    /// </summary>
    public sealed partial class GameSession
    {
        public const int StarterSpiritId = 0;            // 解锁剑灵阁即送首发剑灵【青霜剑灵】自动出战
        public const int StarterSpiritBonusTickets = 3;  // 同步附赠 3 张唤灵符让玩家立即可体验免费唤灵

        public bool GrantStarterSpiritGiftIfEligible(bool emitEvent = true)
        {
            if (!IsFeatureUnlocked(FeatureId.SpiritCabinet) || Profile.StarterSpiritGifted)
                return false;

            Profile.StarterSpiritGifted = true;
            bool grantedSpirit = false;
            if (Profile.OwnedSpiritIds.Count == 0)
            {
                GrantSpiritOrShards(StarterSpiritId);
                grantedSpirit = true;
            }
            else if (Profile.EquippedSpiritIds[0] < 0 && Profile.EquippedSpiritIds[1] < 0)
            {
                Profile.EquippedSpiritIds[0] = Profile.OwnedSpiritIds[0];
            }

            AddCurrency(CurrencyType.SummonTicket, StarterSpiritBonusTickets);
            if (emitEvent)
            {
                string spName = SkillAndTalentConfig.Spirits[StarterSpiritId].Name;
                PushLog(grantedSpirit
                    ? $"★ 初结剑灵契约：获赠【{spName}】自动随行出战，并附赠唤灵符 ×{StarterSpiritBonusTickets}！"
                    : $"★ 剑灵阁开阁礼：获赠唤灵符 ×{StarterSpiritBonusTickets}！");
            }
            CommitMutation(MutationFlags.Loadout | MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public int FindOwnedSpiritIndex(int spiritId) => Profile.OwnedSpiritIds.IndexOf(spiritId);

        public int GetSpiritStar(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            return idx >= 0 ? Math.Max(1, Profile.OwnedSpiritStars[idx]) : 0;
        }

        public int GetSpiritShards(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            return idx >= 0 ? Profile.OwnedSpiritShards[idx] : 0;
        }

        public int GetSpiritStarUpNeed(int curStar) => Math.Max(10, curStar * 10);

        public readonly struct SpiritPullRecord
        {
            public readonly int SpiritId;
            public readonly bool IsNew;
            public readonly int GainShards;

            public SpiritPullRecord(int spiritId, bool isNew, int gainShards)
            {
                SpiritId = spiritId;
                IsNew = isNew;
                GainShards = gainShards;
            }
        }

        public bool TrySummonSpirit(bool tenPull, out List<int> results)
        {
            results = new List<int>();
            if (!TrySummonSpiritDetailed(tenPull, out var detailed))
                return false;
            for (int i = 0; i < detailed.Count; i++)
                results.Add(detailed[i].SpiritId);
            return true;
        }

        public bool TrySummonSpiritDetailed(bool tenPull, out List<SpiritPullRecord> results)
        {
            results = new List<SpiritPullRecord>();
            int pulls = tenPull ? 10 : 1;
            int ticketCost = pulls;
            int jadeCost = tenPull ? 1080 : 120;

            if (GetCurrency(CurrencyType.SummonTicket) >= ticketCost)
                SpendCurrency(CurrencyType.SummonTicket, ticketCost);
            else if (GetCurrency(CurrencyType.Jade) >= jadeCost)
                SpendCurrency(CurrencyType.Jade, jadeCost);
            else
                return false;

            for (int p = 0; p < pulls; p++)
            {
                int sid = RollOneSpiritId();
                bool isNew = GrantSpiritOrShards(sid);
                results.Add(new SpiritPullRecord(sid, isNew, isNew ? 0 : 10));
            }
            Profile.TotalSpiritSummons += pulls;
            RecordDailyActivityAction("daily_act_spirits", pulls);
            CommitMutation(MutationPresets.CombatLoadout);
            return true;
        }

        int RollOneSpiritId()
        {
            Profile.SpiritPityCounter++;
            Profile.SpiritOrangePity++;

            Rarity targetMin = Rarity.Rare;
            if (Profile.SpiritOrangePity >= 80)
            {
                targetMin = Rarity.Legendary;
                Profile.SpiritOrangePity = 0;
                Profile.SpiritPityCounter = 0;
            }
            else if (Profile.SpiritPityCounter >= 30)
            {
                targetMin = Rarity.Epic;
                Profile.SpiritPityCounter = 0;
            }
            else
            {
                double r = _metaRng.NextDouble();
                if (r < 0.015) { targetMin = Rarity.Mythic; Profile.SpiritOrangePity = 0; Profile.SpiritPityCounter = 0; }
                else if (r < 0.085) { targetMin = Rarity.Legendary; Profile.SpiritOrangePity = 0; Profile.SpiritPityCounter = 0; }
                else if (r < 0.30) { targetMin = Rarity.Epic; Profile.SpiritPityCounter = 0; }
                else targetMin = Rarity.Rare;
            }

            var pool = new List<int>(8);
            for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
                if (SkillAndTalentConfig.Spirits[i].Rarity == targetMin)
                    pool.Add(i);
            if (pool.Count == 0)
            {
                for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
                    if (SkillAndTalentConfig.Spirits[i].Rarity >= targetMin) pool.Add(i);
            }
            return pool.Count > 0 ? pool[_metaRng.Next(pool.Count)] : 0;
        }

        bool GrantSpiritOrShards(int sid)
        {
            int idx = FindOwnedSpiritIndex(sid);
            if (idx < 0)
            {
                Profile.OwnedSpiritIds.Add(sid);
                Profile.OwnedSpiritStars.Add(1);
                Profile.OwnedSpiritShards.Add(0);
                Profile.OwnedSpiritLevels.Add(1);
                if (Profile.EquippedSpiritIds[0] < 0) Profile.EquippedSpiritIds[0] = sid;
                else if (Profile.EquippedSpiritIds[1] < 0 && Profile.EquippedSpiritIds[0] != sid) Profile.EquippedSpiritIds[1] = sid;
                EmitMeta(MetaEventType.SpiritObtained, sid, 1, SkillAndTalentConfig.Spirits[sid].Name);
                return true;
            }
            else
            {
                Profile.OwnedSpiritShards[idx] += 10;
                EmitMeta(MetaEventType.SpiritObtained, sid, 0, $"{SkillAndTalentConfig.Spirits[sid].Name}碎片+10");
                return false;
            }
        }

        public bool TryStarUpSpirit(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            if (idx < 0) return false;
            int star = Profile.OwnedSpiritStars[idx];
            if (star >= 5) return false;
            int need = GetSpiritStarUpNeed(star);
            if (Profile.OwnedSpiritShards[idx] < need) return false;

            Profile.OwnedSpiritShards[idx] -= need;
            Profile.OwnedSpiritStars[idx] = star + 1;
            RecordDailyActivityAction("daily_act_spirits", 1);
            CommitMutation(MutationPresets.CombatLoadout);
            return true;
        }

        public bool EquipSpirit(int slotIdx, int spiritId)
        {
            slotIdx = Math.Clamp(slotIdx, 0, 1);
            if (spiritId >= 0 && FindOwnedSpiritIndex(spiritId) < 0) return false;

            int other = slotIdx == 0 ? 1 : 0;
            if (spiritId >= 0 && Profile.EquippedSpiritIds[other] == spiritId)
                Profile.EquippedSpiritIds[other] = Profile.EquippedSpiritIds[slotIdx];

            Profile.EquippedSpiritIds[slotIdx] = spiritId;
            CommitMutation(MutationFlags.Loadout | MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // ==================== 妖窟秘境实机进入、分层挑战与首通解锁扫荡（对标《无尽宝藏》秘境体系） ====================

        public readonly struct DungeonMetaInfo
        {
            public readonly int Index;
            public readonly string Name;
            public readonly string OutputTag;
            public readonly string ShortDesc;
            public readonly string RuleDetail;
            public readonly string TierUnit;
            public readonly bool SupportsSweep;
            public readonly string[] RewardIconKeys;
            public readonly string[] RewardLabels;

            public DungeonMetaInfo(int idx, string name, string outputTag, string shortDesc, string ruleDetail,
                string tierUnit, bool supportsSweep, string[] iconKeys, string[] rewardLabels)
            {
                Index = idx;
                Name = name;
                OutputTag = outputTag;
                ShortDesc = shortDesc;
                RuleDetail = ruleDetail;
                TierUnit = tierUnit;
                SupportsSweep = supportsSweep;
                RewardIconKeys = iconKeys;
                RewardLabels = rewardLabels;
            }
        }

        public static DungeonMetaInfo GetDungeonDisplayInfo(int dungeonIdx)
        {
            return dungeonIdx switch
            {
                0 => new DungeonMetaInfo(
                    0, "红晶矿洞", "产红晶 · 产铜钱",
                    "击碎赤晶巨矿 · 赢海量红晶与铜钱",
                    "限时25秒击碎赤晶巨矿脉，赢大量红晶（升世界之树）与铜钱（强装备）。首次通关后解锁一键扫荡，层数越高收益越丰厚！",
                    "层", true,
                    new[] { "ic_dust", "ic_gold" },
                    new[] { "红晶", "铜钱" }),
                1 => new DungeonMetaInfo(
                    1, "妖王悬赏", "产精铁 · 产唤灵符 · 掉神装",
                    "限时斩妖王 · 必掉精铁与高品装备",
                    "限时40秒斩杀悬赏妖王，必掉强化精铁、红晶、唤灵符并额外爆1件高品装备。首通当前难度后解锁更高难度与一键扫荡！",
                    "难度", true,
                    new[] { "ic_soul", "ic_jade" },
                    new[] { "强化精铁", "红晶/神装" }),
                2 => new DungeonMetaInfo(
                    2, "无尽剑塔", "产武学残卷 · 产灵玉 · 不限次数",
                    "逐层破塔 · 首通狂送残卷与灵玉",
                    "不消耗每日次数，逐层挑战校验战力上限！每5层镇守一位章节大妖，每通关一层立即领取灵玉、武学残卷与唤灵符。",
                    "层", false,
                    new[] { "ic_scroll", "ic_jade" },
                    new[] { "武学残卷", "灵玉" }),
                _ => new DungeonMetaInfo(
                    3, "演武试炼", "产灵玉 · 产唤灵符 · 产铜钱",
                    "单挑侠客镜像 · 赢灵玉与唤灵符",
                    "限时35秒单挑侠客镜像，磨砺单挑爆发与吸血续航，胜出即领灵玉、铜钱与唤灵符。首通第1阶后解锁一键扫荡！",
                    "阶", true,
                    new[] { "ic_jade", "ic_gold" },
                    new[] { "灵玉", "铜钱/唤灵符" }),
            };
        }

        public int GetDungeonClearedTier(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3) return 0;
            if (dungeonIdx == 2) return Math.Max(Profile.EndlessTowerFloor, Profile.DungeonClearedTier[2]);
            return Math.Max(0, Profile.DungeonClearedTier[dungeonIdx]);
        }

        public int GetDungeonNextTier(int dungeonIdx) => GetDungeonClearedTier(dungeonIdx) + 1;

        public int GetDungeonRecommendedPower(int dungeonIdx, int tier)
        {
            int t = Math.Max(1, tier);
            double basePwr = dungeonIdx switch
            {
                0 => 1800.0 * Math.Pow(1.50, Math.Min(t - 1, 35)),
                1 => 2400.0 * Math.Pow(1.54, Math.Min(t - 1, 35)),
                2 => 1900.0 * Math.Pow(1.32, Math.Min(t - 1, 40)),
                _ => 2100.0 * Math.Pow(1.50, Math.Min(t - 1, 35)),
            };
            return (int)Math.Clamp(Math.Round(basePwr), 1000.0, int.MaxValue / 2.0);
        }

        public void GetDungeonPreviewRewards(int dungeonIdx, int tier, out string primaryText, out string secondaryText)
        {
            int t = Math.Max(1, tier);
            float tierMult = 1f + (t - 1) * 0.24f;
            float stScale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            float honorScale = Profile.TotalAdWatches >= 30 ? 1.20f : 1.0f;
            float totalScale = stScale * honorScale * tierMult;

            if (dungeonIdx == 0)
            {
                int dust = (int)Math.Round(360 * totalScale);
                int gold = (int)Math.Round(290 * totalScale);
                primaryText = $"红晶 ×{dust:N0}";
                secondaryText = $"铜钱 ×{gold:N0}";
            }
            else if (dungeonIdx == 1)
            {
                int stones = Math.Max(4, (int)Math.Round((4 + (t - 1)) * (1f + Math.Min(3.0f, (stScale - 1f) * 0.35f)) * honorScale));
                int dust = (int)Math.Round(160 * totalScale);
                primaryText = $"强化精铁 ×{stones}";
                secondaryText = $"红晶 ×{dust:N0} · 唤灵符×1 · 神装×1";
            }
            else if (dungeonIdx == 2)
            {
                int jade = 45 + Math.Min(120, t * 4);
                int scrolls = 3 + Math.Min(18, t / 2);
                primaryText = $"灵玉 ×{jade}";
                secondaryText = $"武学残卷 ×{scrolls} · 唤灵符×1";
            }
            else
            {
                int jade = 35 + Math.Min(65, (t - 1) * 5);
                int gold = (int)Math.Round(260 * totalScale);
                primaryText = $"灵玉 ×{jade}";
                secondaryText = $"铜钱 ×{gold:N0} · 唤灵符×1";
            }
        }

        public bool CanEnterOrSweepDungeon(int dungeonIdx, out bool willUseTicket)
        {
            willUseTicket = false;
            if (dungeonIdx < 0 || dungeonIdx > 3) return false;
            if (dungeonIdx == 2) return true; // 无尽剑塔不限次
            if (Profile.DailyDungeonLeft[dungeonIdx] > 0) return true;
            if (dungeonIdx != 3 && GetCurrency(CurrencyType.DungeonTicket) >= 1)
            {
                willUseTicket = true;
                return true;
            }
            return false;
        }

        /// <summary>校验一键扫荡资格：严格对标《无尽宝藏》，必须先手动挑战通关第 1 层后方可解锁扫荡！</summary>
        public bool CanSweepDungeon(int dungeonIdx, out bool willUseTicket, out string lockReason)
        {
            willUseTicket = false;
            lockReason = "";
            if (dungeonIdx < 0 || dungeonIdx > 3)
            {
                lockReason = "未知秘境";
                return false;
            }
            if (dungeonIdx == 2)
            {
                lockReason = "无尽剑塔为爬塔玩法，不限次数直接挑战";
                return false;
            }
            if (GetDungeonClearedTier(dungeonIdx) <= 0)
            {
                lockReason = "请先手动挑战通关第 1 层，即可解锁一键扫荡！";
                return false;
            }
            if (!CanEnterOrSweepDungeon(dungeonIdx, out willUseTicket))
            {
                lockReason = "今日免费次数与秘境令已用尽，明日零点刷新";
                return false;
            }
            return true;
        }

        bool TryConsumeDungeonEntry(int dungeonIdx)
        {
            if (dungeonIdx == 2) return true;
            if (Profile.DailyDungeonLeft[dungeonIdx] > 0)
            {
                Profile.DailyDungeonLeft[dungeonIdx]--;
                return true;
            }
            if (dungeonIdx != 3 && SpendCurrency(CurrencyType.DungeonTicket, 1))
                return true;
            return false;
        }

        public bool TryEnterDungeon(int dungeonIdx) => TryEnterDungeon(dungeonIdx, out _);

        public bool TryEnterDungeon(int dungeonIdx, out string failReason, int overrideTier = 0)
        {
            failReason = "";
            if (dungeonIdx < 0 || dungeonIdx > 3) { failReason = "无效的秘境副本"; return false; }
            if (Battle.Mode != BattleMode.MainCampaign)
            {
                failReason = "正在秘境战斗中，请先完成或退出当前战斗！";
                return false;
            }
            if (!CanEnterOrSweepDungeon(dungeonIdx, out _))
            {
                failReason = "今日免费次数与秘境令均已用尽，明日零点刷新";
                return false;
            }
            if (!TryConsumeDungeonEntry(dungeonIdx))
            {
                failReason = "入场次数不足";
                return false;
            }

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                2 => BattleMode.DungeonEndlessTower,
                _ => BattleMode.DungeonArena
            };
            int tierToRun = overrideTier > 0
                ? Math.Clamp(overrideTier, 1, GetDungeonNextTier(dungeonIdx))
                : GetDungeonNextTier(dungeonIdx);
            bool ok = Battle.EnterDungeon(mode, tierToRun);
            if (ok && dungeonIdx != 3) { Profile.TotalDungeonRuns++; RecordDailyActivityAction("daily_act_dungeons", 1); }
            if (ok && dungeonIdx == 3) { Profile.TotalArenaBattles++; RecordDailyActivityAction("daily_act_shop_arena", 1); }
            CommitMutation(MutationPresets.MetaProgress);
            return ok;
        }

        public bool TrySweepDungeon(int dungeonIdx) => TrySweepDungeon(dungeonIdx, out _);

        public bool TrySweepDungeon(int dungeonIdx, out string failReason)
        {
            if (!CanSweepDungeon(dungeonIdx, out _, out failReason)) return false;
            if (!TryConsumeDungeonEntry(dungeonIdx))
            {
                failReason = "今日次数与秘境令已用尽";
                return false;
            }

            if (dungeonIdx == 3) { Profile.TotalArenaBattles++; RecordDailyActivityAction("daily_act_shop_arena", 1); }
            else { Profile.TotalDungeonRuns++; RecordDailyActivityAction("daily_act_dungeons", 1); }

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                _ => BattleMode.DungeonArena
            };
            int sweptTier = Math.Max(1, GetDungeonClearedTier(dungeonIdx));
            GrantDungeonRewards(mode, true, Battle.Stats.Attack * 80, sweptTier, isSweep: true);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        void GrantDungeonRewards(BattleMode mode, bool victory, int damageDealt, int overrideTier = 0, bool isSweep = false)
        {
            int runTier = overrideTier > 0 ? overrideTier : Math.Max(1, Battle.DungeonFloor);
            float tierMult = 1f + (runTier - 1) * 0.24f;
            float stScale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            float honorScale = Profile.TotalAdWatches >= 30 ? 1.20f : 1.0f;
            float totalScale = stScale * honorScale * tierMult;

            if (mode == BattleMode.DungeonDustMine)
            {
                if (victory)
                {
                    bool firstClearUnlock = !isSweep && Profile.DungeonClearedTier[0] <= 0;
                    if (!isSweep && runTier > Profile.DungeonClearedTier[0])
                        Profile.DungeonClearedTier[0] = runTier;
                    int dust = (int)Math.Round(360 * totalScale);
                    int gold = (int)Math.Round(290 * totalScale);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    AddCurrency(CurrencyType.Gold, gold);
                    string suffix = firstClearUnlock ? " · 已解锁一键扫荡!" : "";
                    EmitMeta(MetaEventType.DungeonCleared, 0, dust,
                        $"{(isSweep ? "红晶矿洞扫荡" : $"红晶矿洞第{runTier}层击破")}：红晶+{dust:N0} 铜钱+{gold:N0}{suffix}");
                }
                else
                {
                    int dust = (int)Math.Round(130 * stScale * honorScale);
                    int gold = (int)Math.Round(100 * stScale * honorScale);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    AddCurrency(CurrencyType.Gold, gold);
                    EmitMeta(MetaEventType.DungeonCleared, 0, dust, $"红晶矿洞未击碎 · 保底红晶+{dust:N0} 铜钱+{gold:N0}");
                }
            }
            else if (mode == BattleMode.DungeonBossBounty)
            {
                if (victory)
                {
                    bool firstClearUnlock = !isSweep && Profile.DungeonClearedTier[1] <= 0;
                    if (!isSweep && runTier > Profile.DungeonClearedTier[1])
                        Profile.DungeonClearedTier[1] = runTier;
                    int stones = Math.Max(4, (int)Math.Round((4 + (runTier - 1)) * (1f + Math.Min(3.0f, (stScale - 1f) * 0.35f)) * honorScale));
                    int dust = (int)Math.Round(160 * totalScale);
                    AddCurrency(CurrencyType.EnhanceStone, stones);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    var loot = Battle.RollEquipDrop(2);
                    var curEq = Battle.Equipped[(int)loot.Slot];
                    bool equippedLoot = curEq == null || Battle.PreviewEquipPowerDelta(loot) > 0;
                    if (equippedLoot)
                        Battle.EquipDirect(loot);
                    else
                        Battle.SalvageItem(loot, true);
                    string suffix = firstClearUnlock ? " · 已解锁扫荡!" : "";
                    EmitMeta(MetaEventType.DungeonCleared, 1, stones,
                        equippedLoot
                            ? $"妖王悬赏通关：精铁+{stones} 红晶+{dust:N0} 唤灵符+1 换装[{loot.Name}]{suffix}"
                            : $"妖王悬赏通关：精铁+{stones} 红晶+{dust:N0} 唤灵符+1 [{loot.Name}]自动化红晶{suffix}");
                }
                else
                {
                    int dust = (int)Math.Round(60 * stScale * honorScale);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    EmitMeta(MetaEventType.DungeonCleared, 1, dust, $"妖王悬赏撤退：获得保底红晶+{dust:N0}");
                }
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                if (victory)
                {
                    Profile.EndlessTowerFloor++;
                    if (Profile.EndlessTowerFloor > Profile.DungeonClearedTier[2])
                        Profile.DungeonClearedTier[2] = Profile.EndlessTowerFloor;
                    int jade = 45 + Math.Min(120, Profile.EndlessTowerFloor * 4);
                    int scrolls = 3 + Math.Min(18, Profile.EndlessTowerFloor / 2);
                    AddCurrency(CurrencyType.Jade, jade);
                    AddCurrency(CurrencyType.TalentScroll, scrolls);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 2, Profile.EndlessTowerFloor, $"无尽剑塔第 {Profile.EndlessTowerFloor} 层首通！灵玉+{jade} 残卷+{scrolls}");
                }
                else
                {
                    EmitMeta(MetaEventType.DungeonCleared, 2, 0, "无尽剑塔挑战未通过，提升战力后再试");
                }
            }
            else if (mode == BattleMode.DungeonArena)
            {
                if (victory)
                {
                    bool firstClearUnlock = !isSweep && Profile.DungeonClearedTier[3] <= 0;
                    if (!isSweep && runTier > Profile.DungeonClearedTier[3])
                        Profile.DungeonClearedTier[3] = runTier;
                    int jade = 35 + Math.Min(65, (runTier - 1) * 5);
                    int gold = (int)Math.Round(260 * totalScale);
                    AddCurrency(CurrencyType.Jade, jade);
                    AddCurrency(CurrencyType.Gold, gold);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    string suffix = firstClearUnlock ? " · 已解锁扫荡!" : "";
                    EmitMeta(MetaEventType.DungeonCleared, 3, jade, $"演武试炼获胜！灵玉+{jade} 铜钱+{gold:N0} 唤灵符+1{suffix}");
                }
                else
                {
                    int gold = (int)Math.Round(80 * stScale * honorScale);
                    AddCurrency(CurrencyType.Gold, gold);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 0, $"演武试炼惜败，获鼓励铜钱+{gold:N0}");
                }
            }
            else if (mode == BattleMode.DungeonGuildBoss)
            {
                int effDmg = Math.Max(1500, damageDealt);
                if (effDmg > Profile.GuildBossBestDamage) Profile.GuildBossBestDamage = effDmg;
                int contribGain = 95 + Profile.GuildLevel * 20 + Math.Min(140, effDmg / 4000);
                int soulGain = 12 + Profile.GuildLevel * 3 + Math.Min(16, effDmg / 10000);
                int dustGain = (int)Math.Round((160 + Profile.GuildLevel * 30 + Math.Min(260, effDmg / 2500)) * (1f + Math.Min(4f, (stScale - 1f) * 0.45f)) * honorScale);
                Profile.GuildContrib += contribGain;
                AddCurrency(CurrencyType.SoulStone, soulGain);
                AddCurrency(CurrencyType.ArcaneDust, dustGain);
                EmitMeta(MetaEventType.DungeonCleared, 4, effDmg, $"仙盟魔尊实机讨伐：伤害 {effDmg:N0}！魂晶+{soulGain} 盟贡+{contribGain} 红晶+{dustGain:N0}");
            }
            SaveDirty = true;
        }
    }
}
