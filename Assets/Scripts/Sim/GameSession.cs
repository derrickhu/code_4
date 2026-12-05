using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 顶层唯一聚合根（局内 + 局外全链路中枢，零 UnityEngine 依赖）：
    /// - 持有 SaveData（全量局外档案）与 BattleSim（局内实时战斗引擎）；
    /// - 统一调度主线任务推进、功能渐进解锁、八卦炼魂炉倒计时、槽位强化、境界渡劫、签到图鉴、离线聚灵阵与红点树；
    /// - 所有外部 UI 与 GameApp 仅通过 GameSession 读写状态和下发业务指令。
    /// </summary>
    public sealed partial class GameSession
    {
        public SaveData Profile { get; private set; }
        public BattleSim Battle { get; private set; }
        public ISimClock Clock { get; private set; }

        public OfflineRewardSummary PendingOfflineReward { get; private set; }
        public RedDotSnapshot RedDots { get; private set; }
        public bool SaveDirty { get; set; }

        public readonly List<MetaEvent> MetaEvents = new List<MetaEvent>(32);
        public readonly List<string> RecentLogs = new List<string>(24);
        readonly List<MetaEvent> _pendingMetaEvents = new List<MetaEvent>(16);
        readonly Random _metaRng;

        int _lastReportedPower;
        float _autoCraftTimer;

        public GameSession(SaveData loadedSave = null, ISimClock clock = null, int seed = 202612)
        {
            _metaRng = new Random(seed ^ 0x5A3C19);
            Clock = clock ?? new SystemSimClock();
            long now = Clock.UtcNowSeconds;
            int dayKey = Clock.LocalDayKeyUtc8;

            if (loadedSave == null)
            {
                Profile = SaveData.CreateFresh(now, dayKey);
            }
            else
            {
                Profile = loadedSave;
                Profile.EnsureArrayIntegrity();
                PendingOfflineReward = OfflineRewardCalc.Calculate(Profile, now);
            }

            DailyResetService.ApplyIfNeeded(Profile, Clock);

            Battle = new BattleSim(seed);
            Battle.MetaStatsHook = stats => StatAggregator.ApplyMetaBonuses(stats, Profile, Battle.Equipped);

            if (loadedSave != null)
            {
                Battle.RestoreFromSave(Profile);
            }
            else
            {
                // 先把开局赠送的初始货币(120铜钱/8灵火/50灵玉)同步给 BattleSim，再回写初始装备到 Profile
                Battle.SyncCurrenciesFromProfile(Profile);
                Battle.SyncToSave(Profile);
                // 点亮初始武器图鉴
                RegisterCodexFromEquip(Battle.Equipped[(int)EquipSlot.Weapon], false);
            }

            ApplyAutoSettingsToBattle();
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(true);
            _lastReportedPower = Battle.Stats.TotalPower;
            Profile.HighestPower = Math.Max(Profile.HighestPower, _lastReportedPower);

            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
            PushLog("踏入墨韵竹林，点击底部中央【魂晶】可即刻召唤神兵！");
        }

        public void PushLog(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            RecentLogs.Insert(0, msg);
            if (RecentLogs.Count > 24) RecentLogs.RemoveAt(RecentLogs.Count - 1);
        }

        public void Tick(float rawDt)
        {
            MetaEvents.Clear();
            if (_pendingMetaEvents.Count > 0)
            {
                MetaEvents.AddRange(_pendingMetaEvents);
                _pendingMetaEvents.Clear();
            }

            // 1. 跨天检测
            if (DailyResetService.ApplyIfNeeded(Profile, Clock))
            {
                EmitMeta(MetaEventType.DailyReset);
                SaveDirty = true;
            }

            // 2. 炼魂炉升级倒计时完工结算
            if (Profile.ForgeUpgradeFinishUtcSec > 0 && Clock.UtcNowSeconds >= Profile.ForgeUpgradeFinishUtcSec)
            {
                CompleteForgeUpgrade();
            }

            // 3. 自动消耗灵火开炉（需开启开关且没有待确认弹窗）
            if (Profile.AutoSettings.AutoCraftFurnace && Battle.ActiveModalLoot == null && GetCurrency(CurrencyType.SoulStone) > 0)
            {
                _autoCraftTimer += rawDt;
                if (_autoCraftTimer >= 0.9f)
                {
                    _autoCraftTimer = 0f;
                    CraftFromFurnace();
                }
            }

            // 4. 驱动局内战斗一帧
            Battle.Tick(rawDt);

            // 5. 消费局内事件，实时同步货币、图鉴、主线任务与战力变化
            ProcessBattleEvents();

            // 6. 主线任务自动领奖（若已开启减负开关）
            if (Profile.AutoSettings.AutoClaimQuest && CanClaimCurrentQuest())
                ClaimCurrentQuest();

            // 7. 同步基础数值回 Profile 并刷新红点
            Battle.SyncToSave(Profile);
            CheckPowerChange();
            RedDots = RedDotCalculator.Evaluate(this);
        }

        void ProcessBattleEvents()
        {
            for (int i = 0; i < Battle.Events.Count; i++)
            {
                var ev = Battle.Events[i];
                switch (ev.Type)
                {
                    case BattleEventType.EnemyDied:
                        Profile.TotalKills++;
                        // 击杀怪物有概率送灵火（Boss 必送 3 枚，小怪每 3 杀必送 1 枚，爽快不卡平A）
                        if (ev.BoolParam) AddCurrency(CurrencyType.SoulStone, 3);
                        else if (Profile.TotalKills % 3 == 0) AddCurrency(CurrencyType.SoulStone, 1);
                        AdvanceQuestByDelta(QuestGoalType.KillEnemies, 1);
                        break;

                    case BattleEventType.EquipChanged:
                        if (ev.Item != null)
                        {
                            RegisterCodexFromEquip(ev.Item, true);
                            AdvanceQuestByDelta(QuestGoalType.EquipAnyGear, 1);
                            SaveDirty = true;
                        }
                        break;

                    case BattleEventType.EquipSalvaged:
                        Profile.TotalSalvages++;
                        if (ev.Item != null && ev.Item.Rarity >= Rarity.Epic)
                            AddCurrency(CurrencyType.EnhanceStone, 1);
                        AdvanceQuestByDelta(QuestGoalType.SalvageGear, 1);
                        SaveDirty = true;
                        break;

                    case BattleEventType.StageAdvanced:
                        Profile.HighestStageCleared = Math.Max(Profile.HighestStageCleared, Math.Max(1, ev.IntParam - 1));
                        AddCurrency(CurrencyType.Jade, 30);
                        AddCurrency(CurrencyType.SoulStone, 4);
                        SaveDirty = true;
                        break;

                    case BattleEventType.LevelUp:
                        AddCurrency(CurrencyType.TalentScroll, 2);
                        SaveDirty = true;
                        break;

                    case BattleEventType.DungeonFinished:
                        GrantDungeonRewards((BattleMode)ev.IntParam, ev.BoolParam, (int)ev.FloatParam);
                        break;
                }
            }
            RefreshCumulativeQuestProgress();
        }

        void GrantDungeonRewards(BattleMode mode, bool victory, int damageDealt)
        {
            if (mode == BattleMode.DungeonDustMine)
            {
                int dust = 160 + Math.Min(600, damageDealt / 55);
                int gold = 220 + Math.Min(800, damageDealt / 35);
                AddCurrency(CurrencyType.ArcaneDust, dust);
                AddCurrency(CurrencyType.Gold, gold);
                EmitMeta(MetaEventType.DungeonCleared, 0, dust, $"灵尘矿脉结算：灵尘+{dust} 铜钱+{gold}");
            }
            else if (mode == BattleMode.DungeonBossBounty)
            {
                if (victory)
                {
                    AddCurrency(CurrencyType.EnhanceStone, 4);
                    AddCurrency(CurrencyType.ArcaneDust, 140);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    var loot = Battle.RollEquipDrop(2);
                    Battle.EquipDirect(loot);
                    EmitMeta(MetaEventType.DungeonCleared, 1, 4, $"妖王悬赏通关：精铁+4 唤灵符+1 爆[{loot.Name}]");
                }
                else
                {
                    AddCurrency(CurrencyType.ArcaneDust, 60);
                    EmitMeta(MetaEventType.DungeonCleared, 1, 60, "妖王悬赏撤退：获得保底灵尘+60");
                }
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                if (victory)
                {
                    Profile.EndlessTowerFloor++;
                    AddCurrency(CurrencyType.Jade, 45);
                    AddCurrency(CurrencyType.TalentScroll, 3);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 2, Profile.EndlessTowerFloor, $"无尽剑塔第 {Profile.EndlessTowerFloor} 层首通！灵玉+45");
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
                    AddCurrency(CurrencyType.Jade, 35);
                    AddCurrency(CurrencyType.Gold, 240);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 35, "演武场切磋获胜！灵玉+35 唤灵符+1");
                }
                else
                {
                    AddCurrency(CurrencyType.Gold, 80);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 0, "演武场惜败，获鼓励铜钱+80");
                }
            }
            SaveDirty = true;
        }

        // ==================== 货币读写 ====================

        public int GetCurrency(CurrencyType type)
        {
            // Gold / ArcaneDust 以 BattleSim 实时值为准并双向同步，确保原有逻辑 100% 兼容
            if (type == CurrencyType.Gold) return Battle.Gold;
            if (type == CurrencyType.ArcaneDust) return Battle.ArcaneDust;
            return Profile.Currencies[(int)type];
        }

        public void AddCurrency(CurrencyType type, int delta)
        {
            if (delta == 0) return;
            if (type == CurrencyType.Gold) Battle.AddCurrencies(delta, 0);
            else if (type == CurrencyType.ArcaneDust) Battle.AddCurrencies(0, delta);
            else Profile.Currencies[(int)type] = Math.Max(0, Profile.Currencies[(int)type] + delta);

            Profile.Currencies[(int)CurrencyType.Gold] = Battle.Gold;
            Profile.Currencies[(int)CurrencyType.ArcaneDust] = Battle.ArcaneDust;
            EmitMeta(MetaEventType.CurrencyChanged, (int)type, delta);
            SaveDirty = true;
        }

        public bool SpendCurrency(CurrencyType type, int amount)
        {
            if (amount <= 0) return true;
            if (GetCurrency(type) < amount) return false;
            AddCurrency(type, -amount);
            return true;
        }

        // ==================== 魂晶直召装备 & 世界之树（装备掉落概率升级） ====================

        public bool CraftFromFurnace() => SummonFromSoulCrystal(out _, out _);

        /// <summary>
        /// 点击底部中央【魂晶】大球：直接按当前消耗倍数（1x/2x/3x）扣除魂晶，按世界之树等级爆率原地召唤神装！
        /// 多倍召唤时自动保留最高战力装备弹出对比/穿戴，其余自动分解化为红晶灵尘！
        /// </summary>
        public bool SummonFromSoulCrystal(out EquipItem bestItem, out int usedCount)
        {
            bestItem = null;
            usedCount = 0;
            int avail = GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0) return false;

            int mult = Math.Clamp(Profile.AutoSettings.SoulCrystalMultiplier, 1, 3);
            usedCount = Math.Min(avail, mult);
            if (!SpendCurrency(CurrencyType.SoulStone, usedCount)) return false;

            EquipItem top = null;
            for (int i = 0; i < usedCount; i++)
            {
                var rolled = Battle.RollEquipDrop(0);
                if (top == null)
                {
                    top = rolled;
                }
                else if (rolled.Power > top.Power)
                {
                    Battle.SalvageItem(top);
                    top = rolled;
                }
                else
                {
                    Battle.SalvageItem(rolled);
                }
            }

            bestItem = top;
            if (top != null)
            {
                Battle.DeliverCraftedLoot(top);
                Profile.TotalCrafts += usedCount;
                RegisterCodexFromEquip(top, true);
                AdvanceQuestByDelta(QuestGoalType.CraftFromFurnace, usedCount);
                if (top.Rarity >= Rarity.Epic)
                    PushLog($"魂晶显灵！炼出 [{SimBalance.RarityNames[(int)top.Rarity]}] {top.Name}（战力 {top.Power}）！");
            }
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return top != null;
        }

        public bool TryUpgradeForge()
        {
            if (Profile.ForgeLevel >= MetaConfig.MaxForgeLevel) return false;
            if (Profile.ForgeUpgradeFinishUtcSec > 0) return false;

            int cost = MetaConfig.GetForgeUpgradeCost(Profile.ForgeLevel);
            if (!SpendCurrency(CurrencyType.ArcaneDust, cost)) return false;

            int durSec = MetaConfig.GetForgeUpgradeDurationSec(Profile.ForgeLevel);
            if (durSec <= 0)
            {
                CompleteForgeUpgrade();
            }
            else
            {
                Profile.ForgeUpgradeFinishUtcSec = Clock.UtcNowSeconds + durSec;
                SaveDirty = true;
            }
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool TrySpeedupForge(bool useTicket, int reduceSeconds = 1800)
        {
            if (Profile.ForgeUpgradeFinishUtcSec <= 0) return false;
            if (useTicket && !SpendCurrency(CurrencyType.SpeedupTicket, 1)) return false;

            Profile.ForgeUpgradeFinishUtcSec -= reduceSeconds;
            if (Profile.ForgeUpgradeFinishUtcSec <= Clock.UtcNowSeconds)
                CompleteForgeUpgrade();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public long GetForgeCountdownLeftSec()
        {
            if (Profile.ForgeUpgradeFinishUtcSec <= 0) return 0;
            return Math.Max(0, Profile.ForgeUpgradeFinishUtcSec - Clock.UtcNowSeconds);
        }

        void CompleteForgeUpgrade()
        {
            Profile.ForgeUpgradeFinishUtcSec = 0;
            Profile.ForgeLevel = Math.Min(MetaConfig.MaxForgeLevel, Profile.ForgeLevel + 1);
            Battle.SetForgeLevel(Profile.ForgeLevel);
            RefreshCumulativeQuestProgress();
            SaveDirty = true;
        }

        // ==================== 装备槽位强化（100% 换装继承） ====================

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
            Battle.RecalcStats(false);
            CheckPowerChange();
            AdvanceQuestByDelta(QuestGoalType.EnhanceAnySlot, 1);
            EmitMeta(MetaEventType.SlotEnhanced, idx, lv + 1);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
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
            Battle.RecalcStats(true);
            CheckPowerChange();
            RefreshCumulativeQuestProgress();
            EmitMeta(MetaEventType.RealmPromoted, Profile.RealmLevel, 0, CurrentRealm.Name);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        // ==================== 主线任务链 & 功能渐进解锁 ====================

        public QuestDef CurrentQuest => Profile.CurrentQuestIndex < MetaConfig.MainQuests.Length
            ? MetaConfig.MainQuests[Profile.CurrentQuestIndex]
            : null;

        public int GetCurrentQuestProgress()
        {
            var q = CurrentQuest;
            if (q == null) return 0;
            if (!q.CumulativeFromProfile) return Math.Min(Profile.CurrentQuestProgress, q.TargetValue);
            return Math.Min(ReadCumulativeGoalValue(q.GoalType), q.TargetValue);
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
            Profile.CurrentQuestIndex++;
            Profile.CurrentQuestProgress = 0;
            RefreshCumulativeQuestProgress();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool IsFeatureUnlocked(FeatureId id)
        {
            return (Profile.UnlockedFeatureMask & (1 << (int)id)) != 0;
        }

        public void UnlockFeature(FeatureId id)
        {
            if (IsFeatureUnlocked(id)) return;
            Profile.UnlockedFeatureMask |= (1 << (int)id);
            EmitMeta(MetaEventType.FeatureUnlocked, (int)id, 0, id.ToString());
            SaveDirty = true;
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
            Profile.CurrentQuestProgress = Math.Min(q.TargetValue, ReadCumulativeGoalValue(q.GoalType));
        }

        int ReadCumulativeGoalValue(QuestGoalType type)
        {
            switch (type)
            {
                case QuestGoalType.UpgradeForgeLevel: return Profile.ForgeLevel;
                case QuestGoalType.ClearStage: return Profile.HighestStageCleared;
                case QuestGoalType.RealmBreakthrough: return Profile.RealmLevel;
                case QuestGoalType.ReachPower: return Battle.Stats.TotalPower;
                default: return Profile.CurrentQuestProgress;
            }
        }

        // ==================== 宗门签到、图鉴、离线收益与 IAA 特权 ====================

        public bool TryClaimDailySignIn()
        {
            if (Profile.SignedInToday) return false;
            int idx = Profile.SignInDaysClaimed % MetaConfig.SignInRewards.Length;
            var r = MetaConfig.SignInRewards[idx];
            AddCurrency(r.Cur, r.Amount);
            Profile.SignedInToday = true;
            Profile.SignInDaysClaimed++;
            EmitMeta(MetaEventType.SignInClaimed, Profile.SignInDaysClaimed, r.Amount, r.Label);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool ClaimOfflineReward(bool doubleByAd)
        {
            if (PendingOfflineReward == null || !PendingOfflineReward.HasReward) return false;
            int mult = doubleByAd ? 2 : 1;
            AddCurrency(CurrencyType.Gold, PendingOfflineReward.Gold * mult);
            AddCurrency(CurrencyType.ArcaneDust, PendingOfflineReward.ArcaneDust * mult);
            AddCurrency(CurrencyType.SoulStone, PendingOfflineReward.SoulStone * mult);
            Battle.GrantBonusExp(PendingOfflineReward.HeroExp * mult);

            EmitMeta(MetaEventType.OfflineClaimed, PendingOfflineReward.Gold * mult, PendingOfflineReward.ArcaneDust * mult);
            PendingOfflineReward = null;
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public void RecordAdWatched(string sceneId)
        {
            Profile.TotalAdWatches++;
            if (sceneId == "auto_privilege")
                Profile.SpeedPrivilegeUntilUtcSec = Math.Max(Clock.UtcNowSeconds, Profile.SpeedPrivilegeUntilUtcSec) + 1800;
            EmitMeta(MetaEventType.AdPrivilegeGained, Profile.TotalAdWatches, 0, sceneId);
            SaveDirty = true;
        }

        public bool HasSpeed2xPrivilege => Profile.TotalAdWatches >= 3 || Clock.UtcNowSeconds < Profile.SpeedPrivilegeUntilUtcSec;

        public void ApplyAutoSettings(Action<AutoBattleSettings> mutate)
        {
            mutate?.Invoke(Profile.AutoSettings);
            ApplyAutoSettingsToBattle();
            SaveDirty = true;
        }

        void ApplyAutoSettingsToBattle()
        {
            var a = Profile.AutoSettings;
            Battle.SpeedScale = Math.Clamp(a.SpeedScale, 1f, 3f);
            Battle.AutoChallengeBoss = a.AutoChallengeBoss;
            Battle.AutoEquipBetter = a.AutoEquipBetter;
            Battle.AutoSalvageWorse = a.AutoSalvageWorse;
            Battle.MinKeepRarity = Math.Clamp(a.MinKeepRarity, 0, 6);
        }

        void RegisterCodexFromEquip(EquipItem item, bool grantReward)
        {
            if (item == null || string.IsNullOrEmpty(item.ArtKey)) return;
            string key = $"{item.Slot}_{item.VisualTier}";
            if (Profile.UnlockedCodexKeys.Contains(key)) return;
            Profile.UnlockedCodexKeys.Add(key);
            if (grantReward)
            {
                AddCurrency(CurrencyType.Jade, 20);
                Battle.RecalcStats(false);
                EmitMeta(MetaEventType.CodexUnlocked, Profile.UnlockedCodexKeys.Count, 20, item.Name);
            }
        }

        void CheckPowerChange()
        {
            int cur = Battle.Stats.TotalPower;
            if (cur != _lastReportedPower)
            {
                int delta = cur - _lastReportedPower;
                _lastReportedPower = cur;
                if (cur > Profile.HighestPower) Profile.HighestPower = cur;
                EmitMeta(MetaEventType.PowerChanged, cur, delta);
            }
        }

        // ==================== Stage 2/3：心法树、技能符文与 3 套流派预设 ====================

        public bool SwitchActiveSpec(int specIdx)
        {
            specIdx = Math.Clamp(specIdx, 0, 2);
            if (Profile.ActiveSpecIndex == specIdx) return false;
            Profile.ActiveSpecIndex = specIdx;
            Profile.PresetSpecs[Math.Clamp(Profile.ActivePresetIndex, 0, 2)] = specIdx;
            Battle.RecalcStats(false);
            CheckPowerChange();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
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
            Battle.RecalcStats(false);
            CheckPowerChange();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public int OneKeyUpgradeActiveSpec()
        {
            int upgraded = 0;
            int spec = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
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

        public int GetSkillUpgradeScrollCost(SkillId id)
        {
            int idx = (int)id;
            int lv = Profile.SkillLevels[idx];
            return 1 + lv;
        }

        public bool TryUpgradeSkill(SkillId id)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= 5) return false;
            if (Profile.SkillLevels[idx] >= 20) return false;
            int cost = GetSkillUpgradeScrollCost(id);
            if (!SpendCurrency(CurrencyType.TalentScroll, cost)) return false;

            Profile.SkillLevels[idx]++;
            SyncBattleSkillsAndSpirits();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool SetSkillRune(SkillId id, int runeIdx)
        {
            int idx = (int)id;
            if (idx < 0 || idx >= 5) return false;
            runeIdx = Math.Clamp(runeIdx, 0, 2);
            Profile.SkillRunes[idx] = runeIdx;
            int p = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            Profile.PresetRunes[p * 5 + idx] = runeIdx;
            SyncBattleSkillsAndSpirits();
            SaveDirty = true;
            return true;
        }

        public bool SwitchBuildPreset(int presetIdx)
        {
            presetIdx = Math.Clamp(presetIdx, 0, 2);
            int cur = Math.Clamp(Profile.ActivePresetIndex, 0, 2);
            // 先保存当前预设
            Profile.PresetSpecs[cur] = Profile.ActiveSpecIndex;
            for (int i = 0; i < 5; i++) Profile.PresetRunes[cur * 5 + i] = Profile.SkillRunes[i];

            Profile.ActivePresetIndex = presetIdx;
            Profile.ActiveSpecIndex = Math.Clamp(Profile.PresetSpecs[presetIdx], 0, 2);
            for (int i = 0; i < 5; i++) Profile.SkillRunes[i] = Math.Clamp(Profile.PresetRunes[presetIdx * 5 + i], 0, 2);

            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            CheckPowerChange();
            SaveDirty = true;
            return true;
        }

        public void SyncBattleSkillsAndSpirits()
        {
            int sp0 = Profile.EquippedSpiritIds[0];
            int sp1 = Profile.EquippedSpiritIds[1];
            Battle.ForgeLuckBoost = Math.Clamp(Profile.GuildTechLevels[3], 0, 20) * 0.03f;
            Battle.SyncSkillsAndSpirits(
                Profile.SkillLevels, Profile.SkillRunes,
                sp0, GetSpiritStar(sp0),
                sp1, GetSpiritStar(sp1));
        }

        // ==================== 剑灵阁：召唤保底 / 碎片升星 / 双槽上阵 ====================

        public int FindOwnedSpiritIndex(int spiritId)
        {
            return Profile.OwnedSpiritIds.IndexOf(spiritId);
        }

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

        public bool TrySummonSpirit(bool tenPull, out List<int> results)
        {
            results = new List<int>();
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
                results.Add(sid);
                GrantSpiritOrShards(sid);
            }

            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            CheckPowerChange();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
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
            {
                if (SkillAndTalentConfig.Spirits[i].Rarity == targetMin)
                    pool.Add(i);
            }
            if (pool.Count == 0)
            {
                for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
                    if (SkillAndTalentConfig.Spirits[i].Rarity >= targetMin) pool.Add(i);
            }
            return pool.Count > 0 ? pool[_metaRng.Next(pool.Count)] : 0;
        }

        void GrantSpiritOrShards(int sid)
        {
            int idx = FindOwnedSpiritIndex(sid);
            if (idx < 0)
            {
                Profile.OwnedSpiritIds.Add(sid);
                Profile.OwnedSpiritStars.Add(1);
                Profile.OwnedSpiritShards.Add(0);
                Profile.OwnedSpiritLevels.Add(1);
                // 自动填充空闲上阵槽，玩家抽到第一/二只剑灵立刻能看见它在身边协同斩妖！
                if (Profile.EquippedSpiritIds[0] < 0) Profile.EquippedSpiritIds[0] = sid;
                else if (Profile.EquippedSpiritIds[1] < 0 && Profile.EquippedSpiritIds[0] != sid) Profile.EquippedSpiritIds[1] = sid;
                EmitMeta(MetaEventType.SpiritObtained, sid, 1, SkillAndTalentConfig.Spirits[sid].Name);
            }
            else
            {
                Profile.OwnedSpiritShards[idx] += 10;
                EmitMeta(MetaEventType.SpiritObtained, sid, 0, $"{SkillAndTalentConfig.Spirits[sid].Name}碎片+10");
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
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            CheckPowerChange();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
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
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            CheckPowerChange();
            SaveDirty = true;
            return true;
        }

        // ==================== 妖窟秘境实机进入与一键扫荡 ====================

        public bool TryEnterDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3) return false;
            if (Battle.Mode != BattleMode.MainCampaign) return false;

            if (dungeonIdx != 2) // 0灵尘矿 / 1妖王悬赏 / 3演武场消耗每日次数；2无尽剑塔不限次
            {
                if (Profile.DailyDungeonLeft[dungeonIdx] <= 0) return false;
                Profile.DailyDungeonLeft[dungeonIdx]--;
            }

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                2 => BattleMode.DungeonEndlessTower,
                _ => BattleMode.DungeonArena
            };
            bool ok = Battle.EnterDungeon(mode, Profile.EndlessTowerFloor + 1);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return ok;
        }

        public bool TrySweepDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3 || dungeonIdx == 2) return false;
            if (Profile.DailyDungeonLeft[dungeonIdx] <= 0) return false;
            Profile.DailyDungeonLeft[dungeonIdx]--;

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                _ => BattleMode.DungeonArena
            };
            GrantDungeonRewards(mode, true, Battle.Stats.Attack * 80);
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        // ==================== 成就殿、7 日目标与每日坊市 ====================

        int ReadMetricValue(string metric)
        {
            return metric switch
            {
                "kills" => Profile.TotalKills,
                "crafts" => Profile.TotalCrafts,
                "salvages" => Profile.TotalSalvages,
                "stage" => Profile.HighestStageCleared,
                "power" => Profile.HighestPower,
                "forge" => Profile.ForgeLevel,
                "enh" => Profile.TotalEnhances,
                "realm" => Profile.RealmLevel,
                "spirit" => Profile.OwnedSpiritIds.Count,
                _ => 0
            };
        }

        public int GetAchievementProgress(int achId)
        {
            if (achId < 0 || achId >= SkillAndTalentConfig.Achievements.Length) return 0;
            return ReadMetricValue(SkillAndTalentConfig.Achievements[achId].Metric);
        }

        public bool IsAchievementClaimed(int achId) => (Profile.ClaimedAchievementMask & (1 << achId)) != 0;

        public bool CanClaimAchievement(int achId)
        {
            if (achId < 0 || achId >= SkillAndTalentConfig.Achievements.Length) return false;
            if (IsAchievementClaimed(achId)) return false;
            return GetAchievementProgress(achId) >= SkillAndTalentConfig.Achievements[achId].Target;
        }

        public bool TryClaimAchievement(int achId)
        {
            if (!CanClaimAchievement(achId)) return false;
            var a = SkillAndTalentConfig.Achievements[achId];
            Profile.ClaimedAchievementMask |= (1 << achId);
            AddCurrency(CurrencyType.Jade, a.RewardJade);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public int GetSevenDayProgress(int id)
        {
            if (id < 0 || id >= SkillAndTalentConfig.SevenDayTasks.Length) return 0;
            return ReadMetricValue(SkillAndTalentConfig.SevenDayTasks[id].Metric);
        }

        public bool IsSevenDayClaimed(int id) => (Profile.ClaimedSevenDayMask & (1 << id)) != 0;

        public bool CanClaimSevenDay(int id)
        {
            if (id < 0 || id >= SkillAndTalentConfig.SevenDayTasks.Length) return false;
            if (IsSevenDayClaimed(id)) return false;
            return GetSevenDayProgress(id) >= SkillAndTalentConfig.SevenDayTasks[id].Target;
        }

        public bool TryClaimSevenDay(int id)
        {
            if (!CanClaimSevenDay(id)) return false;
            var g = SkillAndTalentConfig.SevenDayTasks[id];
            Profile.ClaimedSevenDayMask |= (1 << id);
            AddCurrency(g.RewardCur, g.RewardAmt);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool TryBuyShopOffer(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= SkillAndTalentConfig.DailyShopOffers.Length) return false;
            var offer = SkillAndTalentConfig.DailyShopOffers[slotIdx];
            if (Profile.DailyShopBought[slotIdx] >= offer.DailyLimit) return false;
            if (!SpendCurrency(offer.CostCur, offer.CostAmt)) return false;

            Profile.DailyShopBought[slotIdx]++;
            AddCurrency(offer.RewardCur, offer.RewardAmt);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool TryRefreshShopByAd()
        {
            if (Profile.DailyShopRefreshLeft <= 0) return false;
            Profile.DailyShopRefreshLeft--;
            for (int i = 0; i < Profile.DailyShopBought.Length; i++)
                Profile.DailyShopBought[i] = 0;
            RecordAdWatched("shop_refresh");
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public SaveData ExportSave()
        {
            Battle.SyncToSave(Profile);
            Profile.LastSaveUtcSec = Clock.UtcNowSeconds;
            Profile.Version = SaveData.CurrentVersion;
            SaveDirty = false;
            return Profile;
        }

        /// <summary>接收云端择优合并后的权威存档并热刷新运行中会话，无需重建场景。</summary>
        public void ReloadFromSave(SaveData newer)
        {
            if (newer == null) return;
            Profile = newer;
            Profile.EnsureArrayIntegrity();
            DailyResetService.ApplyIfNeeded(Profile, Clock);
            Battle.RestoreFromSave(Profile);
            ApplyAutoSettingsToBattle();
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(true);
            _lastReportedPower = Battle.Stats.TotalPower;
            Profile.HighestPower = Math.Max(Profile.HighestPower, _lastReportedPower);
            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
            SaveDirty = false;
        }

        void EmitMeta(MetaEventType type, int a = 0, int b = 0, string text = null)
        {
            _pendingMetaEvents.Add(new MetaEvent { Type = type, IntA = a, IntB = b, Text = text });
        }
    }
}
