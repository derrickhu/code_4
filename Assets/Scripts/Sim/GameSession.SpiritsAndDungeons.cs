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

        // ==================== 妖窟秘境实机进入、分层选层、四态结算与首通解锁扫荡（对标《无尽宝藏》《英雄没有闪》） ====================

        public readonly struct DungeonRewardItem
        {
            public readonly string IconKey;
            public readonly string Label;
            public readonly int Amount;
            public readonly int RarityTier; // 2=蓝 3=紫 4=橙 5=红

            public DungeonRewardItem(string iconKey, string label, int amount, int rarityTier)
            {
                IconKey = iconKey;
                Label = label;
                Amount = amount;
                RarityTier = rarityTier;
            }
        }

        public sealed class DungeonSettlementSnapshot
        {
            public BattleMode Mode;
            public int DungeonIndex; // 0红晶矿洞 1妖王悬赏 2无尽剑塔 3演武场1v1对决 4镇魔试炼
            public string DungeonName;
            public int Tier;
            public string TierUnit;
            public bool Victory;
            public bool IsSweep;
            public bool IsArenaDuel;
            public bool RivalIsRealPlayer;
            public string RivalName;
            public bool FirstClearSweepUnlocked;
            public float ElapsedSec;
            public long DamageDealt;
            public int MilestonesCleared;
            public int MilestonesTotal;
            public string SummaryLine;
            public string BonusEquipName;
            public readonly List<DungeonRewardItem> Rewards = new List<DungeonRewardItem>(6);
        }

        /// <summary>妖窟秘境大厅展示的 4 座无重复 PVE 专属秘境索引（演武场已独立至底栏第 5 格真 1v1 擂台）。</summary>
        public static readonly int[] PveDungeonIndices = { 0, 1, 2, 4 };

        public DungeonSettlementSnapshot LastDungeonSettlement { get; private set; }

        public void ClearLastDungeonSettlement() => LastDungeonSettlement = null;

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
            public readonly string[] AffixTags;

            public DungeonMetaInfo(int idx, string name, string outputTag, string shortDesc, string ruleDetail,
                string tierUnit, bool supportsSweep, string[] iconKeys, string[] rewardLabels, string[] affixTags)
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
                AffixTags = affixTags;
            }
        }

        public static DungeonMetaInfo GetDungeonDisplayInfo(int dungeonIdx)
        {
            return dungeonIdx switch
            {
                0 => new DungeonMetaInfo(
                    0, "红晶矿洞", "产红晶 · 产铜钱",
                    "四阶爆晶矿脉 · 狂赚红晶与铜钱",
                    "地底赤晶矿渊限时25秒！每击破25%矿脉触发一次红晶喷泉大爆，共4阶宝箱阶梯保底，击碎100%晋级下层并解锁扫荡。",
                    "层", true,
                    new[] { "ic_dust", "ic_gold" },
                    new[] { "红晶", "铜钱" },
                    new[] { "限时25秒", "四阶爆晶", "阶梯保底" }),
                1 => new DungeonMetaInfo(
                    1, "妖王悬赏", "产精铁 · 唤灵符 · 必掉神装",
                    "清妖潮充能 · 斩悬赏大妖爆神装",
                    "限时45秒！先击溃精锐妖潮将裂隙充能至100%，召唤章节大妖王现身，斩杀必得强化精铁、唤灵符与高品神装。",
                    "难度", true,
                    new[] { "ic_enhance_iron", "ic_dust", "ic_summon_ticket" },
                    new[] { "强化精铁", "红晶", "唤灵符/神装" },
                    new[] { "妖潮充能", "首领降临", "必掉神装" }),
                2 => new DungeonMetaInfo(
                    2, "无尽剑塔", "产残卷 · 产灵玉 · 不限次数",
                    "云端古塔连冲 · 每5层镇守大妖",
                    "不限挑战次数！每层迎战双波剑塔守卫，每5层降临章节大妖首领。通关立即领取灵玉、武学残卷并可一键连冲下层。",
                    "层", false,
                    new[] { "ic_jade", "ic_scroll" },
                    new[] { "灵玉", "武学残卷" },
                    new[] { "不限次数", "双波连冲", "5层大妖" }),
                3 => new DungeonMetaInfo(
                    3, "演武剑台", "产灵玉 · 产铜钱 · 唤灵符",
                    "山巅擂台单挑 · 决战玄影剑宗",
                    "限时35秒1v1单挑【玄影剑宗】镜像！对手半血触发剑意金盾护体，破盾斩胜赢取灵玉、铜钱与唤灵符。",
                    "阶", true,
                    new[] { "ic_jade", "ic_gold" },
                    new[] { "灵玉", "铜钱" },
                    new[] { "1v1宗师", "半血剑盾", "首通解扫" }),
                _ => new DungeonMetaInfo(
                    4, "镇魔试炼", "产魂晶 · 产红晶 · 产灵玉",
                    "30秒讨伐九幽魔尊 · 伤害越高分红越厚",
                    "限时30秒实机迎战【九幽焚天魔尊】！魔尊无敌不死，专注考验流派爆发上限；累计伤害越高分红越丰厚，首战留档后解锁一键扫荡。",
                    "阶", true,
                    new[] { "ic_soul", "ic_dust", "ic_jade" },
                    new[] { "魂晶", "红晶", "灵玉" },
                    new[] { "30秒测伤", "伤害分红", "必得魂晶" }),
            };
        }

        public static int BattleModeToDungeonIndex(BattleMode mode) => mode switch
        {
            BattleMode.DungeonDustMine => 0,
            BattleMode.DungeonBossBounty => 1,
            BattleMode.DungeonEndlessTower => 2,
            BattleMode.DungeonArena => 3,
            BattleMode.DungeonGuildBoss => 4,
            _ => -1
        };

        public int GetDungeonClearedTier(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 4) return 0;
            if (dungeonIdx == 2) return Math.Max(Profile.EndlessTowerFloor, Profile.DungeonClearedTier[2]);
            if (dungeonIdx == 4)
            {
                int saved = Profile.GetExtInt("demon_trial_cleared_tier", 0);
                if (saved <= 0 && Profile.GuildBossBestDamage > 0) saved = 1;
                return Math.Max(0, saved);
            }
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
                3 => 2100.0 * Math.Pow(1.50, Math.Min(t - 1, 35)),
                _ => 2600.0 * Math.Pow(1.48, Math.Min(t - 1, 35)),
            };
            return (int)Math.Clamp(Math.Round(basePwr), 1000.0, int.MaxValue / 2.0);
        }

        public List<DungeonRewardItem> GetDungeonPreviewRewardItems(int dungeonIdx, int tier)
        {
            var list = new List<DungeonRewardItem>(4);
            int t = Math.Max(1, tier);
            float tierMult = 1f + (t - 1) * 0.24f;
            float stScale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            float honorScale = Profile.TotalAdWatches >= 30 ? 1.20f : 1.0f;
            float totalScale = stScale * honorScale * tierMult;

            if (dungeonIdx == 0)
            {
                int dust = (int)Math.Round(360 * totalScale);
                int gold = (int)Math.Round(290 * totalScale);
                list.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 4));
                list.Add(new DungeonRewardItem("ic_gold", "铜钱", gold, 3));
            }
            else if (dungeonIdx == 1)
            {
                int stones = Math.Max(4, (int)Math.Round((4 + (t - 1)) * (1f + Math.Min(3.0f, (stScale - 1f) * 0.35f)) * honorScale));
                int dust = (int)Math.Round(160 * totalScale);
                list.Add(new DungeonRewardItem("ic_enhance_iron", "精铁", stones, 4));
                list.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 3));
                list.Add(new DungeonRewardItem("ic_summon_ticket", "唤灵符", 1, 4));
                list.Add(new DungeonRewardItem("ic_chest_gold", "高品神装", 1, 5));
            }
            else if (dungeonIdx == 2)
            {
                int jade = 45 + Math.Min(120, t * 4);
                int scrolls = 3 + Math.Min(18, t / 2);
                list.Add(new DungeonRewardItem("ic_jade", "灵玉", jade, 4));
                list.Add(new DungeonRewardItem("ic_scroll", "残卷", scrolls, 3));
                list.Add(new DungeonRewardItem("ic_summon_ticket", "唤灵符", 1, 4));
            }
            else if (dungeonIdx == 3)
            {
                int jade = 35 + Math.Min(65, (t - 1) * 5);
                int gold = (int)Math.Round(260 * totalScale);
                list.Add(new DungeonRewardItem("ic_jade", "灵玉", jade, 4));
                list.Add(new DungeonRewardItem("ic_gold", "铜钱", gold, 3));
                list.Add(new DungeonRewardItem("ic_summon_ticket", "唤灵符", 1, 4));
            }
            else
            {
                int refDmg = Math.Max(Profile.GuildBossBestDamage, Battle.Stats.TotalPower * 3);
                int soul = 24 + Math.Min(36, t * 3) + Math.Min(24, refDmg / 15000);
                int dust = (int)Math.Round((180 + t * 25 + Math.Min(260, refDmg / 2500)) * (1f + Math.Min(4f, (stScale - 1f) * 0.45f)) * honorScale);
                int jade = 35 + Math.Min(55, t * 4 + refDmg / 50000);
                list.Add(new DungeonRewardItem("ic_soul", "魂晶", soul, 4));
                list.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 3));
                list.Add(new DungeonRewardItem("ic_jade", "灵玉", jade, 4));
            }
            return list;
        }

        public void GetDungeonPreviewRewards(int dungeonIdx, int tier, out string primaryText, out string secondaryText)
        {
            var items = GetDungeonPreviewRewardItems(dungeonIdx, tier);
            primaryText = items.Count > 0 ? $"{items[0].Label} ×{items[0].Amount:N0}" : "";
            if (items.Count <= 1) secondaryText = "";
            else if (items.Count == 2) secondaryText = $"{items[1].Label} ×{items[1].Amount:N0}";
            else
            {
                secondaryText = $"{items[1].Label} ×{items[1].Amount:N0}";
                for (int i = 2; i < items.Count; i++)
                    secondaryText += $" · {items[i].Label}×{items[i].Amount}";
            }
        }

        public const int MaxDailyAdDungeonTickets = 2;

        /// <summary>纯 IAA 每日观影补秘境令剩余次数（UTC+8 每日重置，零逼氪）。</summary>
        public int GetDailyDungeonAdTicketLeft()
        {
            int today = Profile.LastDailyResetDay;
            int savedDay = Profile.GetExtInt("dg_ad_ticket_day", 0);
            int used = savedDay == today ? Profile.GetExtInt("dg_ad_ticket_used", 0) : 0;
            return Math.Max(0, MaxDailyAdDungeonTickets - used);
        }

        public bool TryClaimAdDungeonTicket()
        {
            if (GetDailyDungeonAdTicketLeft() <= 0) return false;
            int today = Profile.LastDailyResetDay;
            int used = Profile.GetExtInt("dg_ad_ticket_day", 0) == today ? Profile.GetExtInt("dg_ad_ticket_used", 0) : 0;
            Profile.SetExtInt("dg_ad_ticket_day", today, monotonicMax: true);
            Profile.SetExtInt("dg_ad_ticket_used", used + 1, monotonicMax: false);
            AddCurrency(CurrencyType.DungeonTicket, 1);
            RecordAdWatched("dungeon_ticket");
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public int GetDungeonDailyFreeLeft(int dungeonIdx)
        {
            if (dungeonIdx == 2) return -1;
            if (dungeonIdx == 4) return Math.Max(0, Profile.DailyGuildBossLeft);
            if (dungeonIdx < 0 || dungeonIdx > 3) return 0;
            return Math.Max(0, Profile.DailyDungeonLeft[dungeonIdx]);
        }

        public bool CanEnterOrSweepDungeon(int dungeonIdx, out bool willUseTicket)
        {
            willUseTicket = false;
            if (dungeonIdx < 0 || dungeonIdx > 4) return false;
            if (dungeonIdx == 2) return true; // 无尽剑塔不限次
            if (GetDungeonDailyFreeLeft(dungeonIdx) > 0) return true;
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
            if (dungeonIdx < 0 || dungeonIdx > 4)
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
                lockReason = dungeonIdx == 4
                    ? "请先手动实机讨伐 1 次镇魔试炼，即可解锁一键扫荡！"
                    : "请先手动挑战通关第 1 层，即可解锁一键扫荡！";
                return false;
            }
            if (!CanEnterOrSweepDungeon(dungeonIdx, out willUseTicket))
            {
                lockReason = "今日免费次数与秘境令已用尽，可观影补令或明日重置";
                return false;
            }
            return true;
        }

        bool TryConsumeDungeonEntry(int dungeonIdx)
        {
            if (dungeonIdx == 2) return true;
            if (dungeonIdx == 4)
            {
                if (Profile.DailyGuildBossLeft > 0)
                {
                    Profile.DailyGuildBossLeft--;
                    return true;
                }
                return SpendCurrency(CurrencyType.DungeonTicket, 1);
            }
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
            if (dungeonIdx < 0 || dungeonIdx > 4) { failReason = "无效的秘境副本"; return false; }
            // 允许从主线进入，也允许在【秘境结算态】直接无缝连冲下一层/再战，仅拦截正在激战中的重复入场！
            if (Battle.Mode != BattleMode.MainCampaign && Battle.Phase != BattlePhase.DungeonResult)
            {
                failReason = "正在秘境战斗中，请先完成或退出当前战斗！";
                return false;
            }
            if (!CanEnterOrSweepDungeon(dungeonIdx, out _))
            {
                failReason = "今日免费次数与秘境令均已用尽，可观影补令或明日重置";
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
                3 => BattleMode.DungeonArena,
                _ => BattleMode.DungeonGuildBoss
            };
            int tierToRun = overrideTier > 0
                ? Math.Clamp(overrideTier, 1, GetDungeonNextTier(dungeonIdx))
                : GetDungeonNextTier(dungeonIdx);
            LastDungeonSettlement = null;
            if (dungeonIdx == 3) _hasPendingArenaRival = false;
            bool ok = Battle.EnterDungeon(mode, tierToRun);
            if (ok && dungeonIdx != 3) { Profile.TotalDungeonRuns++; RecordDailyActivityAction("daily_act_dungeons", 1); }
            if (ok && dungeonIdx == 3) { Profile.TotalArenaBattles++; RecordDailyActivityAction("daily_act_shop_arena", 1); }
            if (ok && dungeonIdx == 4)
            {
                Profile.AddExtInt("total_demon_trials", 1, monotonicMax: true);
                RecordDailyActivityAction("daily_act_demon_trial", 1);
            }
            CommitMutation(MutationPresets.MetaProgress);
            return ok;
        }

        /// <summary>在秘境结算界面一键无缝进入下一层（无尽剑塔/红晶矿洞/妖王悬赏/演武剑台/镇魔试炼均可连冲！）。</summary>
        public bool TryContinueNextDungeonTier(out string failReason)
        {
            failReason = "";
            int idx = BattleModeToDungeonIndex(Battle.DungeonLastMode);
            if (idx < 0 || idx > 4) { failReason = "当前无可续战秘境"; return false; }
            int nextTier = GetDungeonNextTier(idx);
            return TryEnterDungeon(idx, out failReason, nextTier);
        }

        /// <summary>在秘境结算界面一键重战当前层级。</summary>
        public bool TryRetryCurrentDungeon(out string failReason)
        {
            failReason = "";
            int idx = BattleModeToDungeonIndex(Battle.DungeonLastMode);
            if (idx < 0 || idx > 4) { failReason = "当前无可重战秘境"; return false; }
            return TryEnterDungeon(idx, out failReason, Math.Max(1, Battle.DungeonFloor));
        }

        public bool TrySweepDungeon(int dungeonIdx) => TrySweepDungeon(dungeonIdx, out _);

        public bool TrySweepDungeon(int dungeonIdx, out string failReason, int overrideTier = 0)
        {
            if (!CanSweepDungeon(dungeonIdx, out _, out failReason)) return false;
            if (!TryConsumeDungeonEntry(dungeonIdx))
            {
                failReason = "今日次数与秘境令已用尽";
                return false;
            }

            if (dungeonIdx == 3) { Profile.TotalArenaBattles++; RecordDailyActivityAction("daily_act_shop_arena", 1); }
            else { Profile.TotalDungeonRuns++; RecordDailyActivityAction("daily_act_dungeons", 1); }
            if (dungeonIdx == 4)
            {
                Profile.AddExtInt("total_demon_trials", 1, monotonicMax: true);
                RecordDailyActivityAction("daily_act_demon_trial", 1);
            }

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                3 => BattleMode.DungeonArena,
                _ => BattleMode.DungeonGuildBoss
            };
            int maxCleared = Math.Max(1, GetDungeonClearedTier(dungeonIdx));
            int sweptTier = overrideTier > 0 ? Math.Clamp(overrideTier, 1, maxCleared) : maxCleared;
            long sweepDmg = dungeonIdx == 4
                ? Math.Max(Profile.GuildBossBestDamage, Battle.Stats.TotalPower * 3L)
                : Battle.Stats.Attack * 80L;
            GrantDungeonRewards(mode, true, sweepDmg, sweptTier, isSweep: true);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        /// <summary>统计当前所有已首通且尚有每日免费次数的 PVE 秘境可一键扫荡总次数（绝不擅自消耗秘境令）。</summary>
        public int GetSweepableFreeDungeonCount()
        {
            int total = 0;
            for (int i = 0; i < PveDungeonIndices.Length; i++)
            {
                int idx = PveDungeonIndices[i];
                if (idx == 2) continue; // 无尽剑塔为无限爬塔，无扫荡
                if (GetDungeonClearedTier(idx) <= 0) continue;
                total += GetDungeonDailyFreeLeft(idx);
            }
            return total;
        }

        /// <summary>轻度减负：一键扫荡全部已首通且仍有每日免费次数的 PVE 秘境（只耗免费次数，绝不误烧秘境令）。</summary>
        public bool TrySweepAllClearedDungeons(out int totalSweeps, out string summary)
        {
            totalSweeps = 0;
            summary = "";
            var parts = new List<string>(3);

            for (int i = 0; i < PveDungeonIndices.Length; i++)
            {
                int idx = PveDungeonIndices[i];
                if (idx == 2) continue;
                if (GetDungeonClearedTier(idx) <= 0) continue;

                int freeLeft = GetDungeonDailyFreeLeft(idx);
                if (freeLeft <= 0) continue;

                int sweptHere = 0;
                while (GetDungeonDailyFreeLeft(idx) > 0)
                {
                    if (!TrySweepDungeon(idx, out _)) break;
                    sweptHere++;
                    totalSweeps++;
                }
                if (sweptHere > 0)
                    parts.Add($"{GetDungeonDisplayInfo(idx).Name}×{sweptHere}");
            }

            if (totalSweeps <= 0)
            {
                summary = "暂无可免费一键扫荡的已通秘境";
                return false;
            }
            summary = $"一键全扫完成（共 {totalSweeps} 次）：{string.Join(" · ", parts)}";
            PushLog(summary);
            return true;
        }

        void GrantDungeonRewards(BattleMode mode, bool victory, long damageDealt, int overrideTier = 0, bool isSweep = false)
        {
            int runTier = overrideTier > 0 ? overrideTier : Math.Max(1, Battle.DungeonFloor);
            float tierMult = 1f + (runTier - 1) * 0.24f;
            float stScale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            float honorScale = Profile.TotalAdWatches >= 30 ? 1.20f : 1.0f;
            float totalScale = stScale * honorScale * tierMult;

            int dgIdx = BattleModeToDungeonIndex(mode);
            var snap = new DungeonSettlementSnapshot
            {
                Mode = mode,
                DungeonIndex = dgIdx,
                DungeonName = dgIdx >= 0 && dgIdx <= 4 ? GetDungeonDisplayInfo(dgIdx).Name : "镇魔试炼",
                Tier = runTier,
                TierUnit = dgIdx >= 0 && dgIdx <= 4 ? GetDungeonDisplayInfo(dgIdx).TierUnit : "阶",
                Victory = victory,
                IsSweep = isSweep,
                ElapsedSec = isSweep ? 0f : Battle.DungeonElapsedSec,
                DamageDealt = Math.Max(0L, damageDealt),
                MilestonesCleared = isSweep ? 4 : Battle.DungeonMilestonesCleared,
                MilestonesTotal = mode == BattleMode.DungeonDustMine ? 4 : (mode == BattleMode.DungeonBossBounty ? 2 : 1),
            };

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
                    snap.FirstClearSweepUnlocked = firstClearUnlock;
                    snap.MilestonesCleared = 4;
                    snap.Rewards.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 4));
                    snap.Rewards.Add(new DungeonRewardItem("ic_gold", "铜钱", gold, 3));
                    string suffix = firstClearUnlock ? " · 已解锁一键扫荡!" : "";
                    snap.SummaryLine = $"{(isSweep ? "红晶矿洞扫荡" : $"红晶矿洞第{runTier}层全破")}：4/4 晶箱满收{suffix}";
                    EmitMeta(MetaEventType.DungeonCleared, 0, dust,
                        $"{(isSweep ? "红晶矿洞扫荡" : $"红晶矿洞第{runTier}层击破")}：红晶+{dust:N0} 铜钱+{gold:N0}{suffix}");
                }
                else
                {
                    // 阶梯保底宝箱：击破 0/1/2/3 阶矿脉分别发放 30% / 48% / 68% / 86% 收益，永不空手而归！
                    int m = Math.Clamp(Battle.DungeonMilestonesCleared, 0, 3);
                    float ratio = m == 0 ? 0.30f : (m == 1 ? 0.48f : (m == 2 ? 0.68f : 0.86f));
                    int dust = Math.Max(40, (int)Math.Round(360 * totalScale * ratio));
                    int gold = Math.Max(30, (int)Math.Round(290 * totalScale * ratio));
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    AddCurrency(CurrencyType.Gold, gold);
                    snap.Rewards.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 3));
                    snap.Rewards.Add(new DungeonRewardItem("ic_gold", "铜钱", gold, 2));
                    snap.SummaryLine = $"击破 {m}/4 阶矿晶 · 按阶发放保底宝箱奖励";
                    EmitMeta(MetaEventType.DungeonCleared, 0, dust, $"红晶矿洞破{m}阶 · 保底红晶+{dust:N0} 铜钱+{gold:N0}");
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
                    snap.FirstClearSweepUnlocked = firstClearUnlock;
                    snap.BonusEquipName = equippedLoot ? $"已直穿 [{loot.Name}]" : $"[{loot.Name}] 已化红晶";
                    snap.Rewards.Add(new DungeonRewardItem("ic_enhance_iron", "强化精铁", stones, 4));
                    snap.Rewards.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 3));
                    snap.Rewards.Add(new DungeonRewardItem("ic_summon_ticket", "唤灵符", 1, 4));
                    snap.Rewards.Add(new DungeonRewardItem("ic_chest_gold", loot.Name, 1, Math.Clamp((int)loot.Rarity, 3, 5)));
                    string suffix = firstClearUnlock ? " · 已解锁一键扫荡!" : "";
                    snap.SummaryLine = $"悬赏妖王伏诛 · {snap.BonusEquipName}{suffix}";
                    EmitMeta(MetaEventType.DungeonCleared, 1, stones,
                        equippedLoot
                            ? $"妖王悬赏通关：精铁+{stones} 红晶+{dust:N0} 唤灵符+1 换装[{loot.Name}]{suffix}"
                            : $"妖王悬赏通关：精铁+{stones} 红晶+{dust:N0} 唤灵符+1 [{loot.Name}]自动化红晶{suffix}");
                }
                else
                {
                    int dust = (int)Math.Round(60 * stScale * honorScale);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    snap.Rewards.Add(new DungeonRewardItem("ic_dust", "红晶", dust, 2));
                    snap.SummaryLine = "悬赏妖王未伏诛 · 已发放保底红晶，强化后可再战";
                    EmitMeta(MetaEventType.DungeonCleared, 1, dust, $"妖王悬赏撤退：获得保底红晶+{dust:N0}");
                }
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                if (victory)
                {
                    bool advancedNewFloor = runTier > Profile.EndlessTowerFloor;
                    if (advancedNewFloor) Profile.EndlessTowerFloor = runTier;
                    if (runTier > Profile.DungeonClearedTier[2])
                        Profile.DungeonClearedTier[2] = runTier;
                    int jade = 45 + Math.Min(120, runTier * 4);
                    int scrolls = 3 + Math.Min(18, runTier / 2);
                    AddCurrency(CurrencyType.Jade, jade);
                    AddCurrency(CurrencyType.TalentScroll, scrolls);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    snap.Rewards.Add(new DungeonRewardItem("ic_jade", "灵玉", jade, 4));
                    snap.Rewards.Add(new DungeonRewardItem("ic_scroll", "武学残卷", scrolls, 3));
                    snap.Rewards.Add(new DungeonRewardItem("ic_summon_ticket", "唤灵符", 1, 4));
                    snap.SummaryLine = runTier % 5 == 0
                        ? $"剑塔第 {runTier} 层大妖伏诛！解锁第 {runTier + 1} 层"
                        : $"无尽剑塔第 {runTier} 层突破！可一键连冲第 {runTier + 1} 层";
                    EmitMeta(MetaEventType.DungeonCleared, 2, runTier, $"无尽剑塔第 {runTier} 层首通！灵玉+{jade} 残卷+{scrolls}");
                }
                else
                {
                    snap.SummaryLine = $"止步剑塔第 {runTier} 层 · 提升装备或流派后可无限再战";
                    EmitMeta(MetaEventType.DungeonCleared, 2, 0, "无尽剑塔挑战未通过，提升战力后再试");
                }
            }
            else if (mode == BattleMode.DungeonArena)
            {
                if (_hasPendingArenaRival)
                {
                    var r = _pendingArenaRival;
                    _hasPendingArenaRival = false;
                    snap.IsArenaDuel = true;
                    snap.RivalName = r.Name;
                    snap.RivalIsRealPlayer = r.IsRealPlayer;
                    snap.DungeonName = "演武擂台";
                    snap.Tier = Math.Max(1, r.Rank);
                    snap.TierUnit = "名";
                    string tag = r.IsRealPlayer ? "云端真人镜像" : "宗师幻影";

                    if (victory)
                    {
                        Profile.ArenaScore += r.RewardScore;
                        Profile.ArenaRank = Math.Max(1, Math.Min(Profile.ArenaRank - 1, r.Rank));
                        Profile.ArenaHonor += r.RewardHonor;
                        AddCurrency(CurrencyType.Jade, 25);
                        AddCurrency(CurrencyType.SoulStone, 5);
                        snap.Rewards.Add(new DungeonRewardItem("badge_arena", "演武荣誉", r.RewardHonor, 4));
                        snap.Rewards.Add(new DungeonRewardItem("ic_jade", "灵玉", 25, 4));
                        snap.Rewards.Add(new DungeonRewardItem("ic_soul", "魂晶", 5, 3));
                        snap.SummaryLine = $"实机决胜【{r.Name}】({tag}) · 跃升第 {Profile.ArenaRank} 名！";
                        EmitMeta(MetaEventType.DungeonCleared, 3, r.RewardHonor,
                            $"演武大捷！实机击败【{r.Name}】，排名跃升至第 {Profile.ArenaRank} 名，荣誉+{r.RewardHonor}、魂晶+5、灵玉+25");
                    }
                    else
                    {
                        Profile.ArenaHonor += 20;
                        snap.Rewards.Add(new DungeonRewardItem("badge_arena", "励志荣誉", 20, 2));
                        snap.SummaryLine = $"惜败【{r.Name}】({tag}) · 获励志荣誉 +20，强化武学再战！";
                        EmitMeta(MetaEventType.DungeonCleared, 3, 20,
                            $"演武切磋惜败【{r.Name}】，获励志荣誉 +20");
                    }
                }
                else if (victory)
                {
                    bool firstClearUnlock = !isSweep && Profile.DungeonClearedTier[3] <= 0;
                    if (!isSweep && runTier > Profile.DungeonClearedTier[3])
                        Profile.DungeonClearedTier[3] = runTier;
                    int jade = 35 + Math.Min(65, (runTier - 1) * 5);
                    int gold = (int)Math.Round(260 * totalScale);
                    AddCurrency(CurrencyType.Jade, jade);
                    AddCurrency(CurrencyType.Gold, gold);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    snap.FirstClearSweepUnlocked = firstClearUnlock;
                    snap.Rewards.Add(new DungeonRewardItem("ic_jade", "灵玉", jade, 4));
                    snap.Rewards.Add(new DungeonRewardItem("ic_gold", "铜钱", gold, 3));
                    snap.Rewards.Add(new DungeonRewardItem("ic_summon_ticket", "唤灵符", 1, 4));
                    string suffix = firstClearUnlock ? " · 已解锁一键扫荡!" : "";
                    snap.SummaryLine = $"剑台决战胜出 · 击破玄影剑宗第 {runTier} 阶{suffix}";
                    EmitMeta(MetaEventType.DungeonCleared, 3, jade, $"演武剑台获胜！灵玉+{jade} 铜钱+{gold:N0} 唤灵符+1{suffix}");
                }
                else
                {
                    int gold = (int)Math.Round(80 * stScale * honorScale);
                    AddCurrency(CurrencyType.Gold, gold);
                    snap.Rewards.Add(new DungeonRewardItem("ic_gold", "铜钱", gold, 2));
                    snap.SummaryLine = "玄影剑宗攻势凌厉 · 已发放演武鼓励铜钱";
                    EmitMeta(MetaEventType.DungeonCleared, 3, 0, $"演武剑台惜败，获鼓励铜钱+{gold:N0}");
                }
            }
            else if (mode == BattleMode.DungeonGuildBoss)
            {
                long effDmg = Math.Max(1500L, damageDealt);
                int clampedDmg = (int)Math.Min(int.MaxValue / 2, effDmg);
                bool firstClearUnlock = !isSweep && GetDungeonClearedTier(4) <= 0;
                if (clampedDmg > Profile.GuildBossBestDamage) Profile.GuildBossBestDamage = clampedDmg;
                if (!isSweep && runTier > GetDungeonClearedTier(4))
                    Profile.SetExtInt("demon_trial_cleared_tier", runTier, monotonicMax: true);
                int soulGain = 24 + Math.Min(36, runTier * 3) + Math.Min(24, clampedDmg / 15000);
                int dustGain = (int)Math.Round((180 + runTier * 25 + Math.Min(260, clampedDmg / 2500)) * (1f + Math.Min(4f, (stScale - 1f) * 0.45f)) * honorScale);
                int jadeGain = 35 + Math.Min(55, runTier * 4 + clampedDmg / 50000);
                AddCurrency(CurrencyType.SoulStone, soulGain);
                AddCurrency(CurrencyType.ArcaneDust, dustGain);
                AddCurrency(CurrencyType.Jade, jadeGain);
                snap.FirstClearSweepUnlocked = firstClearUnlock;
                snap.Rewards.Add(new DungeonRewardItem("ic_soul", "魂晶", soulGain, 4));
                snap.Rewards.Add(new DungeonRewardItem("ic_dust", "红晶", dustGain, 3));
                snap.Rewards.Add(new DungeonRewardItem("ic_jade", "灵玉", jadeGain, 4));
                string suffix = firstClearUnlock ? " · 已解锁一键扫荡!" : "";
                snap.SummaryLine = $"{(isSweep ? "镇魔试炼扫荡" : $"镇魔试炼第{runTier}阶")} · 伤害 {effDmg:N0}{suffix}";
                EmitMeta(MetaEventType.DungeonCleared, 4, clampedDmg, $"镇魔试炼讨伐：伤害 {effDmg:N0}！魂晶+{soulGain} 红晶+{dustGain:N0} 灵玉+{jadeGain}{suffix}");
            }

            if (victory || mode == BattleMode.DungeonGuildBoss)
                AddBattlePassXp(20);
            LastDungeonSettlement = snap;
            SaveDirty = true;
        }
    }
}
