using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public sealed class DailyActivityTaskDef
    {
        public int Id;
        public string Title;
        public string CounterKey; // "" 表示直接读取 Profile.SignedInToday
        public int Target;
        public int ActivityPoints;
        public CurrencyType RewardCur;
        public int RewardAmt;
        public int TargetDrawerId;
        public int TargetSubTab;
    }

    public sealed class DailyActivityChestDef
    {
        public int Id;
        public int ReqPoints;
        public CurrencyType Cur1;
        public int Amt1;
        public CurrencyType Cur2;
        public int Amt2;
    }

    public readonly struct StrengthenSuggestion
    {
        public readonly string Title;
        public readonly string Reason;
        public readonly int DrawerId;
        public readonly int SubTab;
        public readonly FeatureId ReqFeature;

        public StrengthenSuggestion(string title, string reason, FeatureId reqFeature, int drawerId, int subTab = -1)
        {
            Title = title;
            Reason = reason;
            ReqFeature = reqFeature;
            DrawerId = drawerId;
            SubTab = subTab;
        }
    }

    /// <summary>
    /// 每日活跃任务骨架、今日观影阶梯宝箱、首领惜败「宗师护佑 + 变强诊断」领域（GameSession.DailyActivity）：
    /// 全部每日状态持久化在 SaveData v4 ExtensionInts，跨天经 DailyResetService 自动清零，零主存档污染！
    /// </summary>
    public sealed partial class GameSession
    {
        public static readonly DailyActivityTaskDef[] DailyActivityTasks =
        {
            new DailyActivityTaskDef { Id = 0, Title = "宗门每日签到 1 次",     CounterKey = "",                     Target = 1,  ActivityPoints = 15, RewardCur = CurrencyType.Jade,         RewardAmt = 30,  TargetDrawerId = 1, TargetSubTab = 0 },
            new DailyActivityTaskDef { Id = 1, Title = "累计斩杀 30 只妖魔",    CounterKey = "daily_act_kills",      Target = 30, ActivityPoints = 15, RewardCur = CurrencyType.SoulStone,    RewardAmt = 30,  TargetDrawerId = 0, TargetSubTab = -1 },
            new DailyActivityTaskDef { Id = 2, Title = "强化装备槽 3 次",       CounterKey = "daily_act_enhances",   Target = 3,  ActivityPoints = 15, RewardCur = CurrencyType.EnhanceStone, RewardAmt = 6,   TargetDrawerId = 13, TargetSubTab = 0 },
            new DailyActivityTaskDef { Id = 3, Title = "挑战或扫荡秘境 1 次",   CounterKey = "daily_act_dungeons",   Target = 1,  ActivityPoints = 20, RewardCur = CurrencyType.ArcaneDust,   RewardAmt = 180, TargetDrawerId = 5, TargetSubTab = 0 },
            new DailyActivityTaskDef { Id = 4, Title = "灵脉探矿寻晶 1 次",     CounterKey = "daily_act_caverns",    Target = 1,  ActivityPoints = 15, RewardCur = CurrencyType.Jade,         RewardAmt = 40,  TargetDrawerId = 5, TargetSubTab = 1 },
            new DailyActivityTaskDef { Id = 5, Title = "剑灵唤灵或培养 1 次",   CounterKey = "daily_act_spirits",    Target = 1,  ActivityPoints = 15, RewardCur = CurrencyType.SummonTicket, RewardAmt = 1,   TargetDrawerId = 2, TargetSubTab = 1 },
            new DailyActivityTaskDef { Id = 6, Title = "挑战镇魔试炼 1 次",     CounterKey = "daily_act_demon_trial", Target = 1,  ActivityPoints = 20, RewardCur = CurrencyType.TalentScroll, RewardAmt = 12,  TargetDrawerId = 5, TargetSubTab = 0 },
            new DailyActivityTaskDef { Id = 7, Title = "演武切磋或坊市领礼 1次",CounterKey = "daily_act_shop_arena", Target = 1,  ActivityPoints = 20, RewardCur = CurrencyType.SpeedupTicket,RewardAmt = 2,   TargetDrawerId = 7, TargetSubTab = 0 },
        };

        public static readonly DailyActivityChestDef[] DailyActivityChests =
        {
            new DailyActivityChestDef { Id = 0, ReqPoints = 20,  Cur1 = CurrencyType.SoulStone,     Amt1 = 40, Cur2 = CurrencyType.ArcaneDust,    Amt2 = 220 },
            new DailyActivityChestDef { Id = 1, ReqPoints = 40,  Cur1 = CurrencyType.EnhanceStone,  Amt1 = 8,  Cur2 = CurrencyType.TalentScroll,  Amt2 = 14 },
            new DailyActivityChestDef { Id = 2, ReqPoints = 60,  Cur1 = CurrencyType.DungeonTicket, Amt1 = 1,  Cur2 = CurrencyType.SpeedupTicket, Amt2 = 2 },
            new DailyActivityChestDef { Id = 3, ReqPoints = 80,  Cur1 = CurrencyType.SummonTicket,  Amt1 = 2,  Cur2 = CurrencyType.Jade,          Amt2 = 100 },
            new DailyActivityChestDef { Id = 4, ReqPoints = 100, Cur1 = CurrencyType.SummonTicket,  Amt1 = 3,  Cur2 = CurrencyType.Jade,          Amt2 = 200 },
        };

        internal void RecordDailyActivityAction(string counterKey, int delta = 1)
        {
            if (string.IsNullOrEmpty(counterKey) || delta <= 0) return;
            Profile.AddExtInt(counterKey, delta, monotonicMax: false);
        }

        public int GetDailyActivityTaskProgress(int taskId)
        {
            if (taskId < 0 || taskId >= DailyActivityTasks.Length) return 0;
            var t = DailyActivityTasks[taskId];
            if (string.IsNullOrEmpty(t.CounterKey))
                return Profile.SignedInToday ? 1 : 0;
            return Math.Max(0, Profile.GetExtInt(t.CounterKey, 0));
        }

        public bool IsDailyActivityTaskClaimed(int taskId)
        {
            int mask = Profile.GetExtInt("daily_act_claimed_mask", 0);
            return (mask & (1 << taskId)) != 0;
        }

        public bool CanClaimDailyActivityTask(int taskId)
        {
            if (taskId < 0 || taskId >= DailyActivityTasks.Length) return false;
            if (IsDailyActivityTaskClaimed(taskId)) return false;
            return GetDailyActivityTaskProgress(taskId) >= DailyActivityTasks[taskId].Target;
        }

        public bool TryClaimDailyActivityTask(int taskId)
        {
            if (!CanClaimDailyActivityTask(taskId)) return false;
            var t = DailyActivityTasks[taskId];
            int mask = Profile.GetExtInt("daily_act_claimed_mask", 0);
            Profile.SetExtInt("daily_act_claimed_mask", mask | (1 << taskId), monotonicMax: false);

            int amt = ScaleDailyCurrencyIfNeeded(t.RewardCur, t.RewardAmt);
            AddCurrency(t.RewardCur, amt);
            AddBattlePassXp(25);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public int GetDailyActivityPoints()
        {
            int pts = 0;
            int mask = Profile.GetExtInt("daily_act_claimed_mask", 0);
            for (int i = 0; i < DailyActivityTasks.Length; i++)
                if ((mask & (1 << i)) != 0) pts += DailyActivityTasks[i].ActivityPoints;
            return Math.Min(100, pts);
        }

        public bool IsDailyActivityChestClaimed(int chestId)
        {
            int mask = Profile.GetExtInt("daily_act_chest_mask", 0);
            return (mask & (1 << chestId)) != 0;
        }

        public bool CanClaimDailyActivityChest(int chestId)
        {
            if (chestId < 0 || chestId >= DailyActivityChests.Length) return false;
            if (IsDailyActivityChestClaimed(chestId)) return false;
            return GetDailyActivityPoints() >= DailyActivityChests[chestId].ReqPoints;
        }

        public bool TryClaimDailyActivityChest(int chestId)
        {
            if (!CanClaimDailyActivityChest(chestId)) return false;
            var c = DailyActivityChests[chestId];
            int mask = Profile.GetExtInt("daily_act_chest_mask", 0);
            Profile.SetExtInt("daily_act_chest_mask", mask | (1 << chestId), monotonicMax: false);

            AddCurrency(c.Cur1, ScaleDailyCurrencyIfNeeded(c.Cur1, c.Amt1));
            AddCurrency(c.Cur2, ScaleDailyCurrencyIfNeeded(c.Cur2, c.Amt2));
            PushLog($"领取每日活跃 {c.ReqPoints} 宝箱豪礼！");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool HasAnyDailyActivityReward()
        {
            for (int i = 0; i < DailyActivityTasks.Length; i++)
                if (CanClaimDailyActivityTask(i)) return true;
            for (int i = 0; i < DailyActivityChests.Length; i++)
                if (CanClaimDailyActivityChest(i)) return true;
            return false;
        }

        // ==================== 【江湖助手 · 一键清日常】轻量化减负聚合闭环 ====================

        bool HasEmptyCavernQueueSlot()
        {
            if (Profile.CrystalQueueRarity == null) return false;
            for (int s = 0; s < Profile.CrystalQueueRarity.Length; s++)
                if (Profile.CrystalQueueRarity[s] <= 0) return true;
            return false;
        }

        /// <summary>统计当前可由江湖助手免决策一键代办的免费日常项数（签到/坊市免费礼/已首通秘境免费扫荡/灵脉探矿/活跃任务与宝箱/战令可领）。</summary>
        public int CountPendingOneKeyDailyActions()
        {
            const int cavernCost = 5;
            int count = 0;
            if (IsFeatureUnlocked(FeatureId.SectHall) && !Profile.SignedInToday) count++;
            if (IsFeatureUnlocked(FeatureId.Shop) && !IsDailyFreeGiftClaimed(0)) count++;
            if (IsFeatureUnlocked(FeatureId.Dungeon))
            {
                for (int d = 0; d < 2; d++)
                    if (Profile.DailyDungeonLeft[d] > 0 && CanSweepDungeon(d, out _, out _))
                        count += Profile.DailyDungeonLeft[d];
                if (Profile.CavernStamina >= cavernCost && HasEmptyCavernQueueSlot()) count++;
            }
            for (int i = 0; i < DailyActivityTasks.Length; i++)
                if (CanClaimDailyActivityTask(i)) count++;
            for (int c = 0; c < DailyActivityChests.Length; c++)
                if (CanClaimDailyActivityChest(c)) count++;
            if (HasAnyBattlePassReward()) count++;
            return count;
        }

        /// <summary>
        /// 【江湖助手 · 一键清日常】彻底消灭 D7+ 每天在 18 个子页签逐一戳红点的机械疲劳：
        /// 仅执行 100% 免费、零决策、零观影消耗的常规收菜项，保留推关/打王/演武/抽卡/配装核心乐趣！
        /// </summary>
        public bool TryOneKeyClearDailyRoutine(out int actionsDone, out string summary)
        {
            const int cavernCost = 5;
            actionsDone = 0;
            var parts = new List<string>(8);

            if (IsFeatureUnlocked(FeatureId.SectHall) && !Profile.SignedInToday && TryClaimDailySignIn())
            {
                actionsDone++;
                parts.Add("宗门签到");
            }
            if (IsFeatureUnlocked(FeatureId.Shop) && !IsDailyFreeGiftClaimed(0) && TryClaimDailyFreeGift(0))
            {
                actionsDone++;
                parts.Add("坊市免费礼");
            }
            if (IsFeatureUnlocked(FeatureId.Dungeon))
            {
                int sweeps = 0;
                for (int d = 0; d < 2; d++)
                {
                    while (Profile.DailyDungeonLeft[d] > 0 && CanSweepDungeon(d, out _, out _))
                    {
                        if (!TrySweepDungeon(d)) break;
                        sweeps++;
                    }
                }
                if (sweeps > 0)
                {
                    actionsDone += sweeps;
                    parts.Add($"秘境扫荡×{sweeps}");
                }
                if (Profile.CavernStamina >= cavernCost && HasEmptyCavernQueueSlot() && TryExploreCavern(true, out _, out _))
                {
                    actionsDone++;
                    parts.Add("灵脉探矿");
                }
            }

            // 最多两轮链式收取活跃任务、宝箱与战令，确保前面行动新解锁的进度条也在同一次点击中收完
            int actClaimed = 0;
            int bpClaimedTotal = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < DailyActivityTasks.Length; i++)
                    if (TryClaimDailyActivityTask(i)) actClaimed++;
                for (int c = 0; c < DailyActivityChests.Length; c++)
                    if (TryClaimDailyActivityChest(c)) actClaimed++;
                if (TryClaimAllBattlePassRewards(out int bpPass) && bpPass > 0)
                    bpClaimedTotal += bpPass;
            }
            if (actClaimed > 0)
            {
                actionsDone += actClaimed;
                parts.Add($"活跃领奖×{actClaimed}");
            }
            if (bpClaimedTotal > 0)
            {
                actionsDone += bpClaimedTotal;
                parts.Add($"战令×{bpClaimedTotal}");
            }

            if (actionsDone <= 0)
            {
                summary = "今日免费常规日常已全部清完！可专心推关、打演武或爬剑塔";
                return false;
            }

            summary = $"★ 江湖助手一键完成 {actionsDone} 项：{string.Join(" · ", parts)}";
            PushLog(summary);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots | MutationFlags.Quests);
            return true;
        }

        // ==================== 今日观影阶梯宝箱（纯 IAA 破零核心引擎） ====================

        public int TodayAdWatches => Math.Max(0, Profile.GetExtInt("daily_ad_watches", 0));

        public int DailySpeedAdWatches => Math.Max(0, Profile.GetExtInt("daily_speed_ads", 0));

        public bool IsDailyAdMilestoneClaimed(int idx)
        {
            int mask = Profile.GetExtInt("daily_ad_ms_mask", 0);
            return (mask & (1 << idx)) != 0;
        }

        public bool CanClaimDailyAdMilestone(int idx)
        {
            if (idx < 0 || idx >= MetaConfig.DailyAdMilestones.Length) return false;
            if (IsDailyAdMilestoneClaimed(idx)) return false;
            return TodayAdWatches >= MetaConfig.DailyAdMilestones[idx].ReqTodayAds;
        }

        public bool TryClaimDailyAdMilestone(int idx)
        {
            if (!CanClaimDailyAdMilestone(idx)) return false;
            var m = MetaConfig.DailyAdMilestones[idx];
            int mask = Profile.GetExtInt("daily_ad_ms_mask", 0);
            Profile.SetExtInt("daily_ad_ms_mask", mask | (1 << idx), monotonicMax: false);

            AddCurrency(m.Cur1, ScaleDailyCurrencyIfNeeded(m.Cur1, m.Amt1));
            AddCurrency(m.Cur2, ScaleDailyCurrencyIfNeeded(m.Cur2, m.Amt2));
            PushLog($"领取今日观影里程碑【{m.Title}】豪礼！");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool HasAnyDailyAdMilestoneReward()
        {
            for (int i = 0; i < MetaConfig.DailyAdMilestones.Length; i++)
                if (CanClaimDailyAdMilestone(i)) return true;
            return false;
        }

        // ==================== 首领惜败「宗师护佑（10分钟 +25% 攻血）」与变强诊断 ====================

        public const int BossBlessingDurationSec = 600; // 10 分钟

        public long GetBossBlessingLeftSec()
        {
            if (Profile.BossBlessingUntilUtcSec <= 0) return 0;
            return Math.Max(0, Profile.BossBlessingUntilUtcSec - Clock.UtcNowSeconds);
        }

        public bool HasActiveBossBlessing => GetBossBlessingLeftSec() > 0;

        public void ActivateBossBlessingByAd()
        {
            RecordAdWatched("boss_blessing");
            Profile.BossBlessingUntilUtcSec = Math.Max(Clock.UtcNowSeconds, Profile.BossBlessingUntilUtcSec) + BossBlessingDurationSec;
            Profile.BossBlessingActive = true;
            PushLog("★ 激活【宗师护佑】：10 分钟内全攻击、气血 +25%，立刻破壁斩王！");
            CommitMutation(MutationFlags.Stats | MutationFlags.HealOnStats | MutationFlags.Save | MutationFlags.RedDots);
        }

        internal void SyncBossBlessingState()
        {
            bool activeNow = GetBossBlessingLeftSec() > 0;
            if (activeNow != Profile.BossBlessingActive)
            {
                Profile.BossBlessingActive = activeNow;
                CommitMutation(MutationFlags.Stats | MutationFlags.Save);
            }
        }

        /// <summary>首领战败/超时后自动诊断当前性价比最高的 2 条提战路径，一键直达对应殿堂与精准子页签！</summary>
        public List<StrengthenSuggestion> GetStrengthenRecommendations(int maxCount = 2)
        {
            var list = new List<StrengthenSuggestion>(maxCount);

            if (IsFeatureUnlocked(FeatureId.Realm) && CanRealmBreakthrough())
                list.Add(new StrengthenSuggestion("境界渡劫突破", "已达破境门槛，全属性倍率直涨", FeatureId.Realm, 6));

            if (list.Count < maxCount && IsFeatureUnlocked(FeatureId.MartialHall) && GetRecommendedEnhanceSlot() >= 0)
                list.Add(new StrengthenSuggestion("槽位强化升级", "铜钱充足，换装 100% 继承战力", FeatureId.MartialHall, 3, 4));

            if (list.Count < maxCount && IsFeatureUnlocked(FeatureId.Furnace))
            {
                int cost = MetaConfig.GetForgeUpgradeCost(Profile.ForgeLevel);
                if (Profile.ForgeUpgradeFinishUtcSec == 0 && cost > 0 && GetCurrency(CurrencyType.ArcaneDust) >= cost)
                    list.Add(new StrengthenSuggestion("升级世界之树", "红晶已满，立刻拔高紫/橙/红神装爆率", FeatureId.Furnace, 4));
            }

            if (list.Count < maxCount && IsFeatureUnlocked(FeatureId.SpiritCabinet)
                && (GetCurrency(CurrencyType.SummonTicket) >= 1 || Profile.OwnedSpiritIds.Count > 0))
                list.Add(new StrengthenSuggestion("剑灵唤灵与培养", "双灵助战 + 全队光环直接破壁", FeatureId.SpiritCabinet, 2, GetCurrency(CurrencyType.SummonTicket) >= 1 ? 2 : 1));

            if (list.Count < maxCount && IsFeatureUnlocked(FeatureId.MartialHall))
            {
                BattleSim.GetBossArchetypeInfo(Battle.StageIndex, out _, out _, out _, out _, out int cSpec);
                string specName = SkillAndTalentConfig.SpecNames[Math.Clamp(cSpec, 0, 2)];
                list.Add(new StrengthenSuggestion($"切【{specName}】克制流派", $"克制本关妖王机制并点亮心法树", FeatureId.MartialHall, 3, 0));
            }

            if (list.Count < maxCount && IsFeatureUnlocked(FeatureId.Dungeon))
                list.Add(new StrengthenSuggestion("挑战妖窟秘境", "速刷红晶与强化精铁补齐战力", FeatureId.Dungeon, 5, 0));

            if (list.Count < maxCount && IsFeatureUnlocked(FeatureId.Furnace))
                list.Add(new StrengthenSuggestion("世界之树与魂晶爆装", "提升爆率刷取高品 6 件套", FeatureId.Furnace, 4));

            return list;
        }

        // ==================== 阶段动态缩放辅助（供每日活跃/签到/坊市共用） ====================

        public int ScaleDailyCurrencyIfNeeded(CurrencyType cur, int baseAmt)
        {
            if (cur != CurrencyType.Gold && cur != CurrencyType.ArcaneDust)
                return baseAmt;
            float scale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            return Math.Max(baseAmt, (int)Math.Round(baseAmt * scale));
        }
    }
}
