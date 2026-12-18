using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 顶层唯一聚合根（局内 + 局外全链路中枢，零 UnityEngine 依赖）：
    /// - 拆分为 7 个高内聚领域 partial 文件（Core / Equipment / CombatMeta / Quests / SectAndShop / SpiritsAndDungeons / DeepSystems）；
    /// - 持有 SaveData（版本化+可扩展档案）、BattleSim（实时战斗引擎）与 SessionEventBus（强类型领域事件总线）；
    /// - 全系统状态变更统一经由 CommitMutation(MutationFlags) 原子执行「属性重算 → 战力广播 → 渐进解锁 → 任务推进 → 存盘脏标 → 红点刷新」联动闭环！
    /// </summary>
    public sealed partial class GameSession
    {
        public SaveData Profile { get; private set; }
        public BattleSim Battle { get; private set; }
        public ISimClock Clock { get; private set; }
        public SessionEventBus Events { get; } = new SessionEventBus();

        public OfflineRewardSummary PendingOfflineReward { get; private set; }
        public RedDotSnapshot RedDots { get; private set; }
        public bool SaveDirty { get; set; }

        // 远程活服配置实时态（免发包热调倍率、限时双倍魂晶活动、远程功能开关与 1 分钟熔断）
        public LiveOpsConfigPayload LiveOpsConfig { get; private set; } = LiveOpsConfigPayload.CreateSafeDefault();
        public LiveOpsEventDef ActiveLiveOpsEvent { get; private set; }
        public float LiveOpsSoulGainMult { get; private set; } = 1.0f;
        public float LiveOpsOfflineMult { get; private set; } = 1.0f;

        public readonly List<MetaEvent> MetaEvents = new List<MetaEvent>(32);
        public readonly List<string> RecentLogs = new List<string>(24);
        readonly List<MetaEvent> _pendingMetaEvents = new List<MetaEvent>(16);
        readonly Random _metaRng;

        int _lastReportedPower;
        bool _allSkillsUnlockedForInspect;
        int _sessionEquipChanges;
        long _lastMartialVisitUtcSec = -999999;
        long _lastRuneTabVisitUtcSec = -999999;
        int _lastVisitedAutoUnlockCount = 1;
        int _commitDepth;
        MutationFlags _pendingCommitFlags;

        internal int SessionEquipChanges => _sessionEquipChanges;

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
                SaveMigrator.MigrateToCurrent(Profile);
                PendingOfflineReward = OfflineRewardCalc.Calculate(Profile, now);
            }

            DailyResetService.ApplyIfNeeded(Profile, Clock);

            Battle = new BattleSim(seed);
            Battle.MetaStatsHook = stats => StatAggregator.ApplyMetaBonuses(stats, Profile, Battle.Equipped);
            Battle.CanChallengeBossHook = () => CanChallengeCurrentStageBoss(out _);
            Battle.ConsumeSoulForSkillHook = ConsumeSoulForSkillCast;
            Battle.GetAvailableSoulHook = () => GetCurrency(CurrencyType.SoulStone);
            Battle.ConsumeSoulForBattleDropHook = ConsumeSoulForSkillCast;

            if (loadedSave != null)
            {
                Battle.RestoreFromSave(Profile);
            }
            else
            {
                // 先把开局赠送的初始货币(100铜钱/20红晶/8魂晶/80灵玉)同步给 BattleSim，再回写初始装备到 Profile
                Battle.SyncCurrenciesFromProfile(Profile);
                Battle.SyncToSave(Profile);
                RegisterCodexFromEquip(Battle.Equipped[(int)EquipSlot.Weapon], false);
            }

            ApplyAutoSettingsToBattle();
            MigrateLegacyEquippedWingIfNeeded();
            SyncBattleSkillsAndSpirits();
            Battle.ActiveSpecAffinity = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
            Battle.HighGradeAffixBonus = Profile.TotalAdWatches >= 100;
            Battle.RecalcStats(true);
            _lastReportedPower = Battle.Stats.TotalPower;
            Profile.HighestPower = Math.Max(Profile.HighestPower, _lastReportedPower);

            SyncStageMilestoneUnlocks(false);
            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
            PushLog("踏入墨韵竹林，点击底部魂晶大球释放技能，掉落与经验同步翻倍！");
        }

        // ==================== 集中式跨系统响应式提交管道 ====================

        /// <summary>
        /// 统一执行跨系统状态提交与响应式联动（支持安全重入合并，消除 50+ 处重复样板与漏调风险）：
        /// AutoSettings → Loadout → Stats/PowerChanged → FeatureRegistry Unlocks → QuestRegistry Sync → SaveDirty → FeatureRegistry RedDots → EventBus。
        /// </summary>
        public void CommitMutation(MutationFlags flags)
        {
            if (flags == MutationFlags.None) return;
            _commitDepth++;
            try
            {
                if ((flags & MutationFlags.AutoSettings) != 0)
                    ApplyAutoSettingsToBattle();
                if ((flags & MutationFlags.Loadout) != 0)
                    SyncBattleSkillsAndSpirits();
                if ((flags & MutationFlags.Stats) != 0)
                {
                    Battle.RecalcStats((flags & MutationFlags.HealOnStats) != 0);
                    CheckPowerChange();
                }
                if ((flags & MutationFlags.Unlocks) != 0)
                    SyncStageMilestoneUnlocks(true);
                if ((flags & MutationFlags.Quests) != 0)
                    RefreshCumulativeQuestProgress();
                if ((flags & MutationFlags.Save) != 0)
                    SaveDirty = true;
                _pendingCommitFlags |= flags;
            }
            finally
            {
                _commitDepth--;
                if (_commitDepth == 0)
                {
                    var aggregated = _pendingCommitFlags;
                    _pendingCommitFlags = MutationFlags.None;
                    if ((aggregated & MutationFlags.RedDots) != 0)
                        RedDots = RedDotCalculator.Evaluate(this);
                    Events.PublishSessionMutated(aggregated);
                }
            }
        }

        public void PushLog(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            RecentLogs.Insert(0, msg);
            if (RecentLogs.Count > 24) RecentLogs.RemoveAt(RecentLogs.Count - 1);
        }

        // ==================== 远程活服配置与功能热开关 ====================

        public void ApplyLiveOpsConfig(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion)
        {
            LiveOpsConfig = cfg ?? LiveOpsConfigPayload.CreateSafeDefault();
            ActiveLiveOpsEvent = LiveOpsEvaluator.GetPrimaryActiveEvent(LiveOpsConfig, nowUtcSec, clientVersion);
            LiveOpsSoulGainMult = LiveOpsEvaluator.GetEffectiveSoulGainMult(LiveOpsConfig, nowUtcSec, clientVersion);
            LiveOpsOfflineMult = LiveOpsEvaluator.GetEffectiveOfflineMult(LiveOpsConfig, nowUtcSec, clientVersion);
            Battle.LiveOpsBossHpMult = LiveOpsEvaluator.ClampBossHpMult(LiveOpsConfig);
            Battle.LiveOpsDropRateMult = LiveOpsEvaluator.ClampDropRateMult(LiveOpsConfig);
        }

        /// <summary>查询某核心功能是否被云端活服远程紧急关停（1 分钟热熔断护栏）。</summary>
        public bool IsFeatureDisabledRemotely(FeatureId id)
        {
            var desc = FeatureRegistry.Get(id);
            return LiveOpsEvaluator.IsFeatureDisabledRemotely(LiveOpsConfig, desc.Key);
        }

        public bool CanClaimActiveLiveOpsGift()
        {
            if (ActiveLiveOpsEvent == null || ActiveLiveOpsEvent.rewards == null || ActiveLiveOpsEvent.rewards.Length == 0)
                return false;
            return !Profile.ClaimedLiveOpsEventIds.Contains(ActiveLiveOpsEvent.id);
        }

        public bool TryClaimActiveLiveOpsGift(out string summary)
        {
            summary = "";
            if (!CanClaimActiveLiveOpsGift()) return false;
            var ev = ActiveLiveOpsEvent;
            var parts = new List<string>();
            for (int i = 0; i < ev.rewards.Length; i++)
            {
                var rw = ev.rewards[i];
                if (rw == null || rw.qty <= 0 || rw.qty > LiveOpsEvaluator.MaxSafeRewardQty) continue;
                if (LiveOpsEvaluator.TryMapItemIdToCurrency(rw.itemId, out var cur))
                {
                    AddCurrency(cur, rw.qty);
                    parts.Add($"{rw.itemId} +{rw.qty}");
                }
            }
            Profile.ClaimedLiveOpsEventIds.Add(ev.id);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            summary = parts.Count > 0 ? string.Join(" · ", parts) : "已领取活动豪礼";
            PushLog($"领取限时活动【{ev.title}】豪礼！");
            return true;
        }

        // ==================== 主循环 Tick 与战斗事件联动消费 ====================

        public void Tick(float rawDt)
        {
            MetaEvents.Clear();
            if (_pendingMetaEvents.Count > 0)
            {
                MetaEvents.AddRange(_pendingMetaEvents);
                _pendingMetaEvents.Clear();
            }

            // 1. 跨天检测（含模块化扩展重置器）
            if (DailyResetService.ApplyIfNeeded(Profile, Clock))
            {
                EmitMeta(MetaEventType.DailyReset);
                Events.PublishDailyReset();
                SaveDirty = true;
            }

            // 2. 世界之树升级倒计时完工结算
            if (Profile.ForgeUpgradeFinishUtcSec > 0 && Clock.UtcNowSeconds >= Profile.ForgeUpgradeFinishUtcSec)
            {
                CompleteForgeUpgrade();
            }

            // 2.2 宗师护佑（10分钟 +25% 攻血）与剑仙传功奇遇增益到期自动退场重算 + 14日战令周期校对
            SyncBossBlessingState();
            EnsureBattlePassSeasonSynced();
            TickInkEncounters(rawDt);

            // 2.5 限时 2.0× 特权到期自动回落至 1.0×，确保内外层速度状态 100% 同步无漂移
            if (Profile.AutoSettings.SpeedScale > 1.5f && !HasSpeed2xPrivilege)
            {
                Profile.AutoSettings.SpeedScale = 1.0f;
                Battle.SpeedScale = 1.0f;
            }

            // 3. 同步战斗魂晶催化倍率（0=省石囤晶；1/2/3/5/10=真催化 (1+M) 选 1 择优 + 高品幸运倾斜！）
            Battle.SoulDropMultiplier = GetActiveSoulCatalystMultiplier();

            // 4. 驱动局内战斗一帧
            Battle.Tick(rawDt);

            // 5. 消费局内事件，实时同步货币、图鉴、主线任务与战力变化
            ProcessBattleEvents();

            // 6. 主线任务自动领奖（需已解锁且开启减负开关）
            if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && Profile.AutoSettings.AutoClaimQuest && CanClaimCurrentQuest())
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
                        RecordDailyActivityAction("daily_act_kills", 1);
                        RegisterBestiaryKill((EnemyArchetype)ev.IntParam2);
                        // 主线战斗中仅精英妖魔(+5)与关底妖王(+10，外加通关+50)明确掉落魂晶，绝不在普通小怪上静默印钞
                        if (ev.BoolParam)
                        {
                            int bossSoul = Math.Max(10, (int)Math.Round(10 * LiveOpsSoulGainMult));
                            AddCurrency(CurrencyType.SoulStone, bossSoul);
                            AddBattlePassXp(30);
                        }
                        else if (ev.BoolParam2)
                        {
                            int eliteSoul = Math.Max(5, (int)Math.Round(5 * LiveOpsSoulGainMult));
                            AddCurrency(CurrencyType.SoulStone, eliteSoul);
                        }
                        AdvanceQuestByDelta(QuestGoalType.KillEnemies, 1);
                        break;

                    case BattleEventType.EquipChanged:
                        if (ev.Item != null)
                        {
                            _sessionEquipChanges++;
                            RegisterCodexFromEquip(ev.Item, true);
                            AdvanceQuestByDelta(QuestGoalType.EquipAnyGear, 1);
                            SaveDirty = true;
                        }
                        break;

                    case BattleEventType.LootDropped:
                        if (ev.Item != null)
                            RegisterCodexFromEquip(ev.Item, false);
                        break;

                    case BattleEventType.EquipSalvaged:
                        Profile.TotalSalvages++;
                        if (ev.Item != null && ev.Item.Rarity >= Rarity.Epic)
                            AddCurrency(CurrencyType.EnhanceStone, 1);
                        AdvanceQuestByDelta(QuestGoalType.SalvageGear, 1);
                        SaveDirty = true;
                        break;

                    case BattleEventType.StageAdvanced:
                        int clearedStage = Math.Max(1, ev.IntParam - 1);
                        Profile.HighestStageCleared = Math.Max(Profile.HighestStageCleared, clearedStage);
                        SimBalance.GetStageClearRewards(clearedStage, out int clearSoul, out int clearJade);
                        AddCurrency(CurrencyType.Jade, clearJade);
                        AddCurrency(CurrencyType.SoulStone, clearSoul);
                        _lastMartialVisitUtcSec = -999999; // 过关节点刷新强化提醒静默期
                        _lastRuneTabVisitUtcSec = -999999;
                        SyncOwnedHeroSkillMilestones(true);
                        CommitMutation(MutationFlags.AutoSettings | MutationFlags.Loadout | MutationFlags.Unlocks | MutationFlags.Quests | MutationFlags.Save);
                        Events.PublishStageCleared(clearedStage);
                        break;

                    case BattleEventType.LevelUp:
                        AddCurrency(CurrencyType.TalentScroll, 2);
                        CommitMutation(MutationFlags.Loadout | MutationFlags.Save);
                        break;

                    case BattleEventType.DungeonFinished:
                        GrantDungeonRewards((BattleMode)ev.IntParam, ev.BoolParam, (long)Math.Max(0f, ev.FloatParam), ev.IntParam2);
                        break;
                }
            }
            RefreshCumulativeQuestProgress();
        }

        // ==================== 货币钱包与战力变化感知 ====================

        public int GetCurrency(CurrencyType type)
        {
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

        int ConsumeSoulForSkillCast(int wantRolls)
        {
            if (wantRolls <= 0) return 0;
            int avail = GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0) return 0;
            int use = Math.Min(avail, Math.Clamp(wantRolls, 1, Math.Max(1, GetMaxSoulCrystalMultiplier())));
            if (!SpendCurrency(CurrencyType.SoulStone, use)) return 0;
            Profile.AddExtInt("daily_soul_spent", use, monotonicMax: false);
            Profile.AddExtInt("total_soul_spent", use, monotonicMax: true);
            return use;
        }

        void CheckPowerChange()
        {
            int cur = Battle.Stats.TotalPower;
            if (cur != _lastReportedPower)
            {
                int prev = _lastReportedPower;
                int delta = cur - prev;
                _lastReportedPower = cur;
                if (cur > Profile.HighestPower) Profile.HighestPower = cur;
                EmitMeta(MetaEventType.PowerChanged, cur, delta);
                Events.PublishPowerChanged(prev, cur);
            }
        }

        /// <summary>实时获取当前角色全系统战力构成消融表（供 UI 总属性面板 / GM 诊断 / 数值测试直接复用）。</summary>
        public List<PowerBreakdownEntry> GetPowerBreakdown()
            => StatAggregator.EvaluatePowerBreakdown(Battle.HeroLevel, Battle.Equipped, Profile);

        // ==================== 存档导出、重载与云端温和合并 ====================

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
            SaveMigrator.MigrateToCurrent(Profile);
            DailyResetService.ApplyIfNeeded(Profile, Clock);
            Battle.RestoreFromSave(Profile);
            ApplyAutoSettingsToBattle();
            MigrateLegacyEquippedWingIfNeeded();
            SyncBattleSkillsAndSpirits();
            Battle.ActiveSpecAffinity = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
            Battle.HighGradeAffixBonus = Profile.TotalAdWatches >= 100;
            Battle.RecalcStats(true);
            _lastReportedPower = Battle.Stats.TotalPower;
            Profile.HighestPower = Math.Max(Profile.HighestPower, _lastReportedPower);
            SyncStageMilestoneUnlocks(false);
            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
            SaveDirty = false;
        }

        /// <summary>
        /// 运行期温和云档合并（409 STALE_UPDATE 专用）：合并更高局外进度并刷新属性/红点，
        /// 100% 保留当前战场首领、行走小怪与已弹出的装备对比弹窗，绝不强行重置战场！
        /// </summary>
        public void SoftMergeFromCloud(SaveData incoming)
        {
            if (incoming == null) return;
            SaveMigrator.MigrateToCurrent(incoming);
            var live = ExportSave();
            var merged = SaveData.MergeConflict(live, incoming);
            Profile = merged;
            SaveMigrator.MigrateToCurrent(Profile);
            DailyResetService.ApplyIfNeeded(Profile, Clock);
            Battle.SoftSyncMetaFromSave(Profile);
            ApplyAutoSettingsToBattle();
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            _lastReportedPower = Battle.Stats.TotalPower;
            Profile.HighestPower = Math.Max(Profile.HighestPower, _lastReportedPower);
            SyncStageMilestoneUnlocks(false);
            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
        }

        void EmitMeta(MetaEventType type, int a = 0, int b = 0, string text = null)
        {
            var ev = new MetaEvent { Type = type, IntA = a, IntB = b, Text = text };
            _pendingMetaEvents.Add(ev);
            Events.PublishMetaEvent(in ev);
        }
    }
}
