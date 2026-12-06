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

        // 远程活服配置实时态（免发包热调倍率、限时双倍魂晶活动与 1 分钟熔断）
        public LiveOpsConfigPayload LiveOpsConfig { get; private set; } = LiveOpsConfigPayload.CreateSafeDefault();
        public LiveOpsEventDef ActiveLiveOpsEvent { get; private set; }
        public float LiveOpsSoulGainMult { get; private set; } = 1.0f;
        public float LiveOpsOfflineMult { get; private set; } = 1.0f;

        public void ApplyLiveOpsConfig(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion)
        {
            LiveOpsConfig = cfg ?? LiveOpsConfigPayload.CreateSafeDefault();
            ActiveLiveOpsEvent = LiveOpsEvaluator.GetPrimaryActiveEvent(LiveOpsConfig, nowUtcSec, clientVersion);
            LiveOpsSoulGainMult = LiveOpsEvaluator.GetEffectiveSoulGainMult(LiveOpsConfig, nowUtcSec, clientVersion);
            LiveOpsOfflineMult = LiveOpsEvaluator.GetEffectiveOfflineMult(LiveOpsConfig, nowUtcSec, clientVersion);
            Battle.LiveOpsBossHpMult = LiveOpsEvaluator.ClampBossHpMult(LiveOpsConfig);
            Battle.LiveOpsDropRateMult = LiveOpsEvaluator.ClampDropRateMult(LiveOpsConfig);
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
            SaveDirty = true;
            summary = parts.Count > 0 ? string.Join(" · ", parts) : "已领取活动豪礼";
            PushLog($"领取限时活动【{ev.title}】豪礼！");
            return true;
        }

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
            Battle.CanChallengeBossHook = () => CanChallengeCurrentStageBoss(out _);
            Battle.ConsumeSoulForBattleDropHook = ConsumeSoulForBattleDrop;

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

            SyncStageMilestoneUnlocks(false);
            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
            PushLog("踏入墨韵竹林，斩妖爆装即穿即强，魂晶自动增幅爆率！");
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

            // 2.5 限时 2.0× 特权到期自动回落至 1.0×，确保内外层速度状态 100% 同步无漂移
            if (Profile.AutoSettings.SpeedScale > 1.5f && !HasSpeed2xPrivilege)
            {
                Profile.AutoSettings.SpeedScale = 1.0f;
                Battle.SpeedScale = 1.0f;
            }

            // 3. 同步战斗魂晶多倍催化参数（严格受渐进自动模块 AutoSoulBoost 解锁门控，装备 100% 由战斗击杀现场爆出！）
            Battle.SoulDropMultiplier = (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && Profile.AutoSettings.AutoCraftFurnace)
                ? Math.Clamp(Profile.AutoSettings.SoulCrystalMultiplier, 1, 3)
                : 1;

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
                        RegisterBestiaryKill((EnemyArchetype)ev.IntParam2);
                        // 魂晶为稀缺多倍爆装资源：战斗中仅由精英妖魔(+1)与关底妖王(+5)明确掉落（取消普通小怪每3杀无感刷屏通胀）
                        if (ev.BoolParam)
                        {
                            int bossSoul = Math.Max(5, (int)Math.Round(5 * LiveOpsSoulGainMult));
                            AddCurrency(CurrencyType.SoulStone, bossSoul);
                        }
                        else if (ev.BoolParam2)
                        {
                            int eliteSoul = Math.Max(1, (int)Math.Round(1 * LiveOpsSoulGainMult));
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
                        SyncStageMilestoneUnlocks(true);
                        ApplyAutoSettingsToBattle();
                        SyncBattleSkillsAndSpirits();
                        SaveDirty = true;
                        break;

                    case BattleEventType.LevelUp:
                        AddCurrency(CurrencyType.TalentScroll, 2);
                        SyncBattleSkillsAndSpirits();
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
                int gold = 140 + Math.Min(420, damageDealt / 75);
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
            else if (mode == BattleMode.DungeonGuildBoss)
            {
                int effDmg = Math.Max(1500, damageDealt);
                if (effDmg > Profile.GuildBossBestDamage) Profile.GuildBossBestDamage = effDmg;
                int contribGain = 95 + Profile.GuildLevel * 20 + Math.Min(120, effDmg / 4000);
                int soulGain = 12 + Profile.GuildLevel * 3 + Math.Min(12, effDmg / 10000);
                int dustGain = 150 + Profile.GuildLevel * 30 + Math.Min(260, effDmg / 2500);
                Profile.GuildContrib += contribGain;
                AddCurrency(CurrencyType.SoulStone, soulGain);
                AddCurrency(CurrencyType.ArcaneDust, dustGain);
                EmitMeta(MetaEventType.DungeonCleared, 4, effDmg, $"仙盟魔尊实机讨伐：伤害 {effDmg:N0}！魂晶+{soulGain} 盟贡+{contribGain}");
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

        int ConsumeSoulForBattleDrop(int wantRolls)
        {
            int avail = GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0) return 0;
            int use = Math.Min(avail, Math.Clamp(wantRolls, 1, 3));
            if (!SpendCurrency(CurrencyType.SoulStone, use)) return 0;
            Profile.TotalCrafts += use;
            return use;
        }

        // ==================== 主线任务与关底首领挑战唯一门控 ====================

        /// <summary>
        /// 统一判定当前是否允许手动/自动挑战本关首领（杜绝前置主线未完成或波次未满时提前跳进 Boss 战！）：
        /// 1. 非秘境、非激战/结算态；
        /// 2. 若主线任务链为本关设定了 ClearStage 节点，必须推进至该主线（即全部前置主线已完成领奖）；
        /// 3. 本关前置波次必须清满（WaveInStage >= WavesPerStage）。
        /// </summary>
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

            // 主线前置任务门控：若本关有对应通关主线任务，禁止在前置任务未完成时越级偷打首领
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
            // 仅对新手启蒙前 2 关（炎魔牛王、玄甲石魔将）施加主线前置门控，确保新玩家完成穿装/世界之树/强化/破境启蒙后再打王；
            // 第 3 关起不再被世界之树倒计时或支线殿堂硬锁，满 5 波即可自由迎战，且主线 ClearStage(3→4→5→…) 仍按 +1 循序渐进并自动累计完成！
            if (stageIndex > 2) return -1;
            for (int i = 0; i < MetaConfig.MainQuests.Length; i++)
            {
                var q = MetaConfig.MainQuests[i];
                if (q.GoalType == QuestGoalType.ClearStage && q.TargetValue == stageIndex)
                    return i;
            }
            return -1;
        }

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

        // ==================== 魂晶直召装备 & 世界之树（装备掉落概率升级） ====================

        public bool CraftFromFurnace() => SummonFromSoulCrystal(out _, out _);

        /// <summary>
        /// 点击底部中央【魂晶】大球：直接按当前消耗倍数（1x/2x/3x）扣除魂晶，按世界之树等级爆率原地召唤神装！
        /// 多倍召唤时自动保留最高战力装备弹出对比/穿戴，其余自动分解化为红晶灵尘！
        /// </summary>
        public bool SummonFromSoulCrystal(out EquipItem bestItem, out int usedCount)
            => SummonFromSoulCrystal(out bestItem, out usedCount, out _, out _, false);

        /// <summary>
        /// 点击底部中央【魂晶】大球：按当前消耗倍数（1x/2x/3x）扣除魂晶，按世界之树等级爆率原地召唤神装！
        /// - 多倍召唤时自动保留最高战力装备，其余自动分解化为红晶灵尘；
        /// - 当 directResolveNoModal=true（主界面快捷点击魂晶直穿/直拆）或自动开关开启时：
        ///   高战力直接穿戴实时换装并飘战力飙升，低战力白/绿/蓝直接化尘为红晶，**绝不弹出装备对比窗打断战斗节奏**！
        ///   （仅未开直穿且遇到高战提升/空槽/史诗以上时弹窗确认，或玩家可在自动设置里自由开关）
        /// </summary>
        public bool SummonFromSoulCrystal(
            out EquipItem bestItem, out int usedCount,
            out bool wasEquipped, out int dustGained,
            bool directResolveNoModal = false,
            bool bypassAutoSalvage = false)
        {
            bestItem = null;
            usedCount = 0;
            wasEquipped = false;
            dustGained = 0;
            int avail = GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0) return false;

            int mult = Math.Clamp(Profile.AutoSettings.SoulCrystalMultiplier, 1, 3);
            usedCount = Math.Min(avail, mult);
            if (!SpendCurrency(CurrencyType.SoulStone, usedCount)) return false;

            int dustBefore = Battle.ArcaneDust;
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
                    Battle.SalvageItem(top, true);
                    top = rolled;
                }
                else
                {
                    Battle.SalvageItem(rolled, true);
                }
            }

            bestItem = top;
            if (top != null)
            {
                var cur = Battle.Equipped[(int)top.Slot];
                bool isBetter = cur == null || Battle.PreviewEquipPowerDelta(top) > 0;
                if (directResolveNoModal)
                {
                    if (isBetter)
                    {
                        Battle.EquipDirect(top);
                        wasEquipped = true;
                    }
                    else
                    {
                        Battle.SalvageItem(top, true);
                        wasEquipped = false;
                    }
                }
                else
                {
                    // 遵循《无尽宝藏》《英雄没有闪》核心法则：
                    // 空槽 / 强装提升 / 史诗以上词条装 -> 清晰展示于下半屏装备对比卡（含魂晶炼装来源说明）；
                    // 弱装白绿蓝且开启自动分解 -> 静默化红晶喂养世界之树并由 HUD 飘字交代，绝不强弹令人困惑的“分解窗”！
                    Battle.DeliverCraftedLoot(top, bypassAutoSalvage, fromSoulCrystal: true);
                    wasEquipped = Battle.Equipped[(int)top.Slot] != null && Battle.Equipped[(int)top.Slot].Id == top.Id;
                }

                Profile.TotalCrafts += usedCount;
                RegisterCodexFromEquip(top, true);
                AdvanceQuestByDelta(QuestGoalType.CraftFromFurnace, usedCount);
                if (top.Rarity >= Rarity.Epic)
                    PushLog($"魂晶显灵！炼出 [{SimBalance.RarityNames[(int)top.Rarity]}] {top.Name}（战力 {top.Power}）！");
            }
            dustGained = Math.Max(0, Battle.ArcaneDust - dustBefore);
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

        public bool TrySpeedupForge(bool useTicket, int reduceSeconds = MetaConfig.SpeedupTicketReduceSec)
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

        /// <summary>消耗游戏内免费产出灵玉立即完成世界之树当前冷却（全 IAA 无内购，提供额外灵玉消耗出口）。</summary>
        public bool TrySpeedupForgeWithJade()
        {
            long left = GetForgeCountdownLeftSec();
            if (left <= 0) return false;
            int jadeCost = MetaConfig.GetForgeJadeSpeedupCost(left);
            if (!SpendCurrency(CurrencyType.Jade, jadeCost)) return false;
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
            ApplyAutoSettingsToBattle();
            SyncStageMilestoneUnlocks(true);
            RefreshCumulativeQuestProgress();
            SaveDirty = true;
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

        /// <summary>
        /// 返回当前最推荐强化的单个装备槽位索引（当前等级最低且资源足够的可强化槽位；无则返回 -1）：
        /// 遵循业界顶级“单焦点引导”原则，彻底告别 12 张卡满屏红点焦虑！
        /// </summary>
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

        /// <summary>玩家关闭或离开武学殿时记录时间戳，触发 45 秒红点呼吸静默期，杜绝战斗挂机期间每隔几秒反复刷红点！</summary>
        public void MarkMartialVisited()
        {
            _lastMartialVisitUtcSec = Clock.UtcNowSeconds;
            RedDots = RedDotCalculator.Evaluate(this);
        }

        public void MarkRuneTabVisited()
        {
            _lastRuneTabVisitUtcSec = Clock.UtcNowSeconds;
            RedDots = RedDotCalculator.Evaluate(this);
        }

        /// <summary>
        /// 无副作用推演当前铜钱与强化石可连续均衡强化的步数（用于强化红点批量成组节奏控制）：
        /// 内部单槽与一键强化按钮仍随时可点，仅外层提示红点按“成组爽感阈值”节律亮起！
        /// </summary>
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

        /// <summary>判断当前手头资源是否刚好足够触发下一档全身 +5/+10/+15 锻体共鸣飞跃。</summary>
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

        /// <summary>
        /// 武学殿 5 个子页签（0心法 / 1符文 / 2刻印 / 3赐福 / 4强化）红点单一真相源（严格克制、节奏呼吸感优先）：
        /// - 0 心法：新手前 4 级有 1 点即亮；后续需累计可升 >=2 阶或可点亮核心圆章(Keystone)才亮，防每升1级残卷就扰民；
        /// - 1 符文：存在专属碎片足够升级的符文（或心法无可升时技能可升）；
        /// - 2 刻印：今日有免费刻印；
        /// - 3 赐福：剩余赐福点 >= 3；
        /// - 4 强化：新手强化期（累计强化 < 2 或当前主线要求强化）有 1 步即亮；进入持续推关后，须攒足「一键 4 连强」或可触发下一档全身共鸣，且避开刚离开武学殿的 45 秒静默冷却（攒满 8 步自动破默）！
        /// </summary>
        public bool[] GetMartialTabRedDots()
        {
            bool[] dots = new bool[5];
            int scrolls = GetCurrency(CurrencyType.TalentScroll);
            int activeSpec = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
            int baseIdx = activeSpec * 12;

            // 0. 心法树：前期敏锐，中后期防 1 点残卷频繁打扰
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

            // 1. 技能符文：专属符文碎片足够升级必亮；用残卷升级技能仅在心法无需残卷且未刚查看过符文页时温和提示
            bool runeScrollCooldown = (Clock.UtcNowSeconds - _lastRuneTabVisitUtcSec) < 60;
            for (int s = 0; s < 5; s++)
            {
                var sid = (SkillId)s;
                if (HasDedicatedRuneShardUpgrade(sid) || (!dots[0] && !runeScrollCooldown && CanUpgradeSkillOnly(sid)))
                {
                    dots[1] = true;
                    break;
                }
            }
            // 2. 符文刻印：今日有免费刻印
            dots[2] = Profile.DailyFreeEngravingLeft > 0;
            // 3. 经脉赐福：积累 >= 3 点再提示（主线明确要求赐福时有 1 点即亮）
            bool questNeedsBlessing = CurrentQuest != null && CurrentQuest.GoalType == QuestGoalType.AllocateBlessing && !CanClaimCurrentQuest();
            dots[3] = GetFreeBlessingPoints() >= (questNeedsBlessing ? 1 : 3);

            // 4. 槽位强化：新手引导期即时响应；持续刷怪期采用「成组 3 连强/全身共鸣 + 45s 离开静默窗」彻底根治高频红点疲劳！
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
            int bestLv = int.MaxValue;
            for (int s = 0; s < 5; s++)
            {
                if (CanUpgradeSkillOnly((SkillId)s) && Profile.SkillLevels[s] < bestLv)
                {
                    bestLv = Profile.SkillLevels[s];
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

        /// <summary>无副作用预览一键均衡强化本次将提升的级数与铜钱/精铁总消耗（让玩家点前一眼心里有数！）。</summary>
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

        /// <summary>一键均衡强化（每次最多稳步连升 5 级，优先强化当前等级最低槽位，有质感不失控爆升！）。</summary>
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
            Battle.RecalcStats(false);
            CheckPowerChange();
            AdvanceQuestByDelta(QuestGoalType.EnhanceAnySlot, 1);
            RefreshCumulativeQuestProgress();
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

        public QuestDef CurrentQuest => MetaConfig.GetQuestDef(Profile.CurrentQuestIndex);

        /// <summary>
        /// 主线任务「一键直达」唯一路由真源（供主界面任务条点击与各殿堂智能落点子页签共用，零硬编码分散）：
        /// drawerId 对应 DrawerKind（0None 1Sect 2Spirit 3Martial 4WorldTree 5Dungeon 6Realm 7Shop 8AutoSettings 9Guild 10Arena）。
        /// </summary>
        public static bool GetQuestTargetRoute(QuestDef q, out int reqFeatureId, out int drawerId, out int subTab)
        {
            reqFeatureId = -1;
            drawerId = 0;
            subTab = -1;
            if (q == null) return false;
            switch (q.GoalType)
            {
                case QuestGoalType.UpgradeForgeLevel:
                    reqFeatureId = (int)FeatureId.Furnace; drawerId = 4; return true;
                case QuestGoalType.EnhanceAnySlot:
                    reqFeatureId = (int)FeatureId.MartialHall; drawerId = 3; subTab = 4; return true;
                case QuestGoalType.StudyTalent:
                    reqFeatureId = (int)FeatureId.MartialHall; drawerId = 3; subTab = 0; return true;
                case QuestGoalType.UpgradeRuneTotal:
                    reqFeatureId = (int)FeatureId.MartialHall; drawerId = 3; subTab = 1; return true;
                case QuestGoalType.AllocateBlessing:
                    reqFeatureId = (int)FeatureId.MartialHall; drawerId = 3; subTab = 3; return true;
                case QuestGoalType.RealmBreakthrough:
                    reqFeatureId = (int)FeatureId.Realm; drawerId = 6; return true;
                case QuestGoalType.ClaimShopGift:
                    reqFeatureId = (int)FeatureId.Shop; drawerId = 7; subTab = 0; return true;
                case QuestGoalType.ClearDungeon:
                    reqFeatureId = (int)FeatureId.Dungeon; drawerId = 5; subTab = 0; return true;
                case QuestGoalType.ExploreCavern:
                    reqFeatureId = (int)FeatureId.Dungeon; drawerId = 5; subTab = 1; return true;
                case QuestGoalType.SummonSpirit:
                    reqFeatureId = (int)FeatureId.SpiritCabinet; drawerId = 2; subTab = 2; return true;
                case QuestGoalType.UpgradeSpirit:
                    reqFeatureId = (int)FeatureId.SpiritCabinet; drawerId = 2; subTab = 1; return true;
                case QuestGoalType.SectSignIn:
                    reqFeatureId = (int)FeatureId.SectHall; drawerId = 1; return true;
                case QuestGoalType.ArenaChallenge:
                    reqFeatureId = (int)FeatureId.Arena; drawerId = 10; subTab = 0; return true;
                case QuestGoalType.GuildDonate:
                    reqFeatureId = (int)FeatureId.Guild; drawerId = 9; subTab = 0; return true;
                case QuestGoalType.GuildTech:
                    reqFeatureId = (int)FeatureId.Guild; drawerId = 9; subTab = 1; return true;
                default:
                    return false;
            }
        }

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
            SyncStageMilestoneUnlocks(true);
            RefreshCumulativeQuestProgress();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool IsFeatureUnlocked(FeatureId id)
        {
            return (Profile.UnlockedFeatureMask & (1 << (int)id)) != 0;
        }

        public const int StarterSpiritId = 0;            // 解锁剑灵阁即送首发剑灵【青霜剑灵】自动出战
        public const int StarterSpiritBonusTickets = 3;  // 同步附赠 3 张唤灵符让玩家立即可体验免费唤灵！

        public void UnlockFeature(FeatureId id, bool emitEvent = true)
        {
            if (IsFeatureUnlocked(id)) return;
            Profile.UnlockedFeatureMask |= (1 << (int)id);
            if (id == FeatureId.SpiritCabinet)
                GrantStarterSpiritGiftIfEligible(emitEvent);
            if (emitEvent)
            {
                GetFeatureDisplayInfo(id, out string nm, out _, out _);
                EmitMeta(MetaEventType.FeatureUnlocked, (int)id, 0, nm);
                PushLog($"★ 解锁新功能【{nm}】！");
            }
            SaveDirty = true;
        }

        /// <summary>
        /// 剑灵阁解锁首赠礼（幂等、防重发）：
        /// 开启剑灵阁第一时间免费送出首发水墨剑灵【青霜剑灵】并自动主战出战 + 附赠唤灵符 ×3，
        /// 让玩家无需面对空壳界面，立刻看到剑灵伴飞斩妖并顺手体验免费唤灵与升级核心主流程！
        /// </summary>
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
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            CheckPowerChange();
            if (emitEvent)
            {
                string spName = SkillAndTalentConfig.Spirits[StarterSpiritId].Name;
                PushLog(grantedSpirit
                    ? $"★ 初结剑灵契约：获赠【{spName}】自动随行出战，并附赠唤灵符 ×{StarterSpiritBonusTickets}！"
                    : $"★ 剑灵阁开阁礼：获赠唤灵符 ×{StarterSpiritBonusTickets}！");
            }
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        /// <summary>按任务/关卡/炉阶同步渐进式解锁（每个节点最多解锁 1 项核心系统，与主线链/提示文案 100% 单一真源对齐！）。</summary>
        public void SyncStageMilestoneUnlocks(bool emitEvents)
        {
            int qi = Profile.CurrentQuestIndex;
            int st = Profile.HighestStageCleared;
            int flv = Profile.ForgeLevel;

            if (qi >= 3 || flv >= 2 || st >= 1) UnlockFeature(FeatureId.Furnace, emitEvents);
            if (qi >= 7 || st >= 1) UnlockFeature(FeatureId.MartialHall, emitEvents);
            if (qi >= 8 || st >= 2) UnlockFeature(FeatureId.Realm, emitEvents);
            if (qi >= 11 || st >= 2) UnlockFeature(FeatureId.AutoBattle, emitEvents);
            if (qi >= 13 || st >= 3) UnlockFeature(FeatureId.Shop, emitEvents);
            if (qi >= 17 || st >= 3) UnlockFeature(FeatureId.Dungeon, emitEvents);
            if (qi >= 20 || flv >= 4 || st >= 4 || Profile.OwnedSpiritIds.Count > 0) UnlockFeature(FeatureId.SpiritCabinet, emitEvents);
            if (qi >= 23 || st >= 4) UnlockFeature(FeatureId.SectHall, emitEvents);
            if (qi >= 29 || st >= 5) UnlockFeature(FeatureId.Arena, emitEvents);
            if (qi >= 34 || st >= 6) UnlockFeature(FeatureId.Guild, emitEvents);

            // 兼容老存档：已解锁剑灵阁但尚未领取开阁首赠的账号自动补发首发剑灵与唤灵符
            if (IsFeatureUnlocked(FeatureId.SpiritCabinet) && !Profile.StarterSpiritGifted)
                GrantStarterSpiritGiftIfEligible(emitEvents);
        }

        /// <summary>供自动化验收或 GM 调试一键全解全部局外入口与 5 大主动技能。</summary>
        public void UnlockAllFeaturesForInspect()
        {
            for (int i = 0; i <= (int)FeatureId.Arena; i++)
                Profile.UnlockedFeatureMask |= (1 << i);
            _allSkillsUnlockedForInspect = true;
            ApplyAutoSettingsToBattle();
            SyncBattleSkillsAndSpirits();
            RedDots = RedDotCalculator.Evaluate(this);
        }

        public static void GetFeatureDisplayInfo(FeatureId id, out string name, out string unlockHint, out string perkDesc)
        {
            GetFeatureDetailInfo(id, out name, out unlockHint, out _, out string b1, out _, out _);
            perkDesc = b1;
        }

        /// <summary>
        /// 渐进式功能解锁详细说明（用于「新功能解锁 · 能力展示卡」与未解锁预告提示）：
        /// 让玩家在解锁瞬间一眼看懂：1) 这个系统能干什么；2) 对当前战力/减负有什么直接收益；3) 一键直达体验。
        /// targetDrawerId 映射 DrawerKind 枚举值（0None 1Sect 2Spirit 3Martial 4WorldTree 5Dungeon 6Realm 7Shop 8AutoSettings 9Guild 10Arena）。
        /// </summary>
        public static void GetFeatureDetailInfo(FeatureId id, out string name, out string unlockHint, out string iconKey,
            out string bullet1, out string bullet2, out int targetDrawerId)
        {
            switch (id)
            {
                case FeatureId.Furnace:
                    name = "世界之树"; unlockHint = "完成主线 3"; iconKey = "badge_worldtree"; targetDrawerId = 4;
                    bullet1 = "升阶古树，拔高紫/橙/红神装掉率";
                    bullet2 = "可用加速符或视频缩短升阶耗时";
                    break;
                case FeatureId.AutoBattle:
                    name = "自动战斗"; unlockHint = "通关第 2 关"; iconKey = "badge_auto"; targetDrawerId = 8;
                    bullet1 = "解锁主线自动领奖与 2× 战斗倍速";
                    bullet2 = "随推关逐步开启多倍魂晶、自动换装与挑王";
                    break;
                case FeatureId.MartialHall:
                    name = "武学殿"; unlockHint = "通关第 1 关"; iconKey = "nav_martial"; targetDrawerId = 3;
                    bullet1 = "槽位强化 100% 换装继承，战力直涨";
                    bullet2 = "三系心法克制妖王，符文刻印常驻加成";
                    break;
                case FeatureId.Realm:
                    name = "境界渡劫"; unlockHint = "完成强化任务"; iconKey = "badge_realm"; targetDrawerId = 6;
                    bullet1 = "突破境界，全属性按倍率跃升";
                    bullet2 = "每次破境另赠 +5 经脉赐福点";
                    break;
                case FeatureId.Shop:
                    name = "江湖坊市"; unlockHint = "完成主线 13"; iconKey = "nav_shop"; targetDrawerId = 7;
                    bullet1 = "每日领灵玉、魂晶与加速符";
                    bullet2 = "铜钱坊按日上新残卷与精铁";
                    break;
                case FeatureId.Dungeon:
                    name = "妖窟秘境"; unlockHint = "通关第 3 关"; iconKey = "nav_dungeon"; targetDrawerId = 5;
                    bullet1 = "矿脉产红晶铜钱，悬赏必掉精铁";
                    bullet2 = "灵脉掘晶打磨，激活五座共鸣灵阵";
                    break;
                case FeatureId.Arena:
                    name = "演武场"; unlockHint = "通关第 5 关"; iconKey = "badge_arena"; targetDrawerId = 10;
                    bullet1 = "切磋侠客升段，赢荣誉与魂晶";
                    bullet2 = "荣誉宝阁每日兑换残卷、唤灵符";
                    break;
                case FeatureId.SectHall:
                    name = "宗门仙山"; unlockHint = "通关第 4 关"; iconKey = "nav_sect"; targetDrawerId = 1;
                    bullet1 = "每日签到、七日豪礼与神兵图鉴";
                    bullet2 = "离线聚灵自动积攒铜钱、红晶、魂晶";
                    break;
                case FeatureId.Guild:
                    name = "仙盟"; unlockHint = "通关第 6 关"; iconKey = "nav_guild"; targetDrawerId = 9;
                    bullet1 = "香火捐献攒盟贡，研习四系科技";
                    bullet2 = "共讨赤焰魔皇，同享魂晶与红晶";
                    break;
                default:
                    name = "剑灵阁"; unlockHint = "树4级或通4关"; iconKey = "nav_spirit"; targetDrawerId = 2;
                    bullet1 = "赠【青霜剑灵】自动出战，附赠唤灵符 ×3";
                    bullet2 = "双灵随行斩妖护法，全图鉴常驻 30% 加成";
                    break;
            }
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
                case QuestGoalType.KillEnemies: return Profile.TotalKills;
                case QuestGoalType.EquipAnyGear:
                    return Math.Max(_sessionEquipChanges,
                        Math.Max(Battle.EquippedSlotCount - 1, Profile.UnlockedCodexKeys.Count - 1));
                case QuestGoalType.CraftFromFurnace:
                    return Math.Max(Battle.TotalDrops, Profile.TotalCrafts);
                case QuestGoalType.SalvageGear: return Profile.TotalSalvages;
                case QuestGoalType.EnhanceAnySlot: return Profile.TotalEnhances;
                case QuestGoalType.UpgradeForgeLevel: return Profile.ForgeLevel;
                case QuestGoalType.ClearStage: return Profile.HighestStageCleared;
                case QuestGoalType.RealmBreakthrough: return Profile.RealmLevel;
                case QuestGoalType.ReachPower: return Battle.Stats.TotalPower;
                case QuestGoalType.StudyTalent:
                {
                    int sum = 0;
                    for (int i = 0; i < Profile.TalentNodeLevels.Length; i++)
                        sum += Math.Max(0, Profile.TalentNodeLevels[i]);
                    return sum;
                }
                case QuestGoalType.AllocateBlessing:
                    return GetSpentBlessingPoints();
                case QuestGoalType.ClaimShopGift:
                {
                    int fallback = CountSetBits(Profile.DailyFreeShopClaimedMask);
                    for (int i = 0; i < Profile.DailyShopBought.Length; i++)
                        fallback += Math.Max(0, Profile.DailyShopBought[i]);
                    return Math.Max(Profile.TotalShopClaims, fallback);
                }
                case QuestGoalType.ClearDungeon:
                {
                    int fallback = Math.Max(0, 2 - Profile.DailyDungeonLeft[0])
                                 + Math.Max(0, 2 - Profile.DailyDungeonLeft[1])
                                 + Math.Max(0, Profile.EndlessTowerFloor);
                    return Math.Max(Profile.TotalDungeonRuns, fallback);
                }
                case QuestGoalType.ExploreCavern:
                {
                    int fallback = Math.Max(0, (Profile.CavernLevel - 1) * 3 + Profile.CavernExp);
                    for (int i = 0; i < Profile.CrystalQueueRarity.Length; i++)
                        if (Profile.CrystalQueueRarity[i] > 0) fallback = Math.Max(fallback, 1);
                    for (int i = 0; i < Profile.ResonatedCrystalTier.Length; i++)
                        if (Profile.ResonatedCrystalTier[i] > 0) fallback = Math.Max(fallback, 1);
                    return Math.Max(Profile.TotalCavernExplores, fallback);
                }
                case QuestGoalType.SummonSpirit:
                {
                    int fallback = Math.Max(0, Profile.OwnedSpiritIds.Count - (Profile.StarterSpiritGifted ? 1 : 0))
                                 + Math.Max(0, Profile.SpiritPityCounter);
                    return Math.Max(Profile.TotalSpiritSummons, fallback);
                }
                case QuestGoalType.UpgradeSpirit:
                {
                    int sum = 0;
                    for (int i = 0; i < Profile.OwnedSpiritLevels.Count; i++)
                        sum += Math.Max(0, Profile.OwnedSpiritLevels[i] - 1);
                    return sum;
                }
                case QuestGoalType.SectSignIn:
                    return Math.Max(Profile.SignInDaysClaimed, Profile.SignedInToday ? 1 : 0);
                case QuestGoalType.ArenaChallenge:
                {
                    int fallback = Math.Max(0, 5 - Profile.DailyDungeonLeft[3])
                                 + (Profile.ArenaScore != 1000 ? 1 : 0);
                    return Math.Max(Profile.TotalArenaBattles, fallback);
                }
                case QuestGoalType.GuildDonate:
                {
                    int fallback = Math.Max(0, 3 - Profile.DailyGuildDonateLeft)
                                 + (Profile.GuildLevel > 1 || Profile.GuildExp > 0 ? 1 : 0);
                    return Math.Max(Profile.TotalGuildDonates, fallback);
                }
                case QuestGoalType.GuildTech:
                {
                    int sum = 0;
                    for (int i = 0; i < Profile.GuildTechLevels.Length; i++)
                        sum += Math.Max(0, Profile.GuildTechLevels[i]);
                    return sum;
                }
                case QuestGoalType.UpgradeRuneTotal:
                {
                    int sum = 0;
                    for (int i = 0; i < Profile.RuneLevels.Length; i++)
                        sum += Math.Max(0, Profile.RuneLevels[i] - 1);
                    return sum;
                }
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
            RefreshCumulativeQuestProgress();
            EmitMeta(MetaEventType.SignInClaimed, Profile.SignInDaysClaimed, r.Amount, r.Label);
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return true;
        }

        public bool ClaimOfflineReward(bool doubleByAd)
        {
            if (PendingOfflineReward == null || !PendingOfflineReward.HasReward) return false;
            float mult = (doubleByAd ? 2f : 1f) * Math.Clamp(LiveOpsOfflineMult, 0.5f, 3.0f);
            int gold = Math.Max(1, (int)Math.Round(PendingOfflineReward.Gold * mult));
            int dust = Math.Max(1, (int)Math.Round(PendingOfflineReward.ArcaneDust * mult));
            int soul = Math.Max(1, (int)Math.Round(PendingOfflineReward.SoulStone * mult));
            int exp = Math.Max(1, (int)Math.Round(PendingOfflineReward.HeroExp * mult));
            AddCurrency(CurrencyType.Gold, gold);
            AddCurrency(CurrencyType.ArcaneDust, dust);
            AddCurrency(CurrencyType.SoulStone, soul);
            Battle.GrantBonusExp(exp);

            EmitMeta(MetaEventType.OfflineClaimed, gold, dust);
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

        /// <summary>返回 2.0× 特权剩余秒数（-1 表示已累计观影 ≥3 次永久生效，0 表示未激活）。</summary>
        public long GetSpeed2xPrivilegeLeftSec()
        {
            if (Profile.TotalAdWatches >= 3) return -1;
            return Math.Max(0, Profile.SpeedPrivilegeUntilUtcSec - Clock.UtcNowSeconds);
        }

        /// <summary>
        /// 战斗倍速唯一真相切换接口（主界面外层 SpeedChip 与自动战斗弹窗内 Toggle2x 必须共同调用，彻底杜绝内外不一致！）：
        /// - 若当前 ≥1.5×，直接切回 1.0×；
        /// - 若已拥有 2.0× 特权（永久或限时内），直接切为 2.0×；
        /// - 若未拥有特权，返回 false 且 needsPrivilege = true，严禁越权白给！
        /// </summary>
        public bool TryToggleBattleSpeed2x(out bool needsPrivilege)
        {
            needsPrivilege = false;
            if (Profile.AutoSettings.SpeedScale >= 1.5f)
            {
                ApplyAutoSettings(s => s.SpeedScale = 1.0f);
                return true;
            }
            if (!HasSpeed2xPrivilege)
            {
                needsPrivilege = true;
                return false;
            }
            ApplyAutoSettings(s => s.SpeedScale = 2.0f);
            return true;
        }

        /// <summary>
        /// 自动托管五阶渐进解锁（前期充分保留手动换装对比与过关打王爽感，中后期随推关逐步开启自动化托管）：
        /// - AutoSalvageWorse：开局已解锁（过滤低战垃圾装不刷屏）；
        /// - AutoClaimQuest：通关第 2 关解锁；
        /// - AutoSoulBoost：通关第 3 关 / 世界之树 4 级解锁；
        /// - AutoEquipBetter：通关第 4 关 / 世界之树 5 级解锁（让玩家前 4 关充分享受手动换装变帅爽感！）；
        /// - AutoChallengeBoss：通关第 5 关 / 世界之树 6 级解锁。
        /// </summary>
        public bool IsAutoModuleUnlocked(AutoModuleId id, out string unlockHint)
        {
            bool inspectAll = _allSkillsUnlockedForInspect;
            switch (id)
            {
                case AutoModuleId.AutoSalvageWorse:
                    unlockHint = "开局已解锁";
                    return true;
                case AutoModuleId.AutoClaimQuest:
                    unlockHint = "通关第 2 关解锁";
                    return inspectAll || Profile.HighestStageCleared >= 2;
                case AutoModuleId.AutoSoulBoost:
                    unlockHint = "3关 / 树4级解锁";
                    return inspectAll || Profile.HighestStageCleared >= 3 || Profile.ForgeLevel >= 4;
                case AutoModuleId.AutoEquipBetter:
                    unlockHint = "4关 / 树5级解锁";
                    return inspectAll || Profile.HighestStageCleared >= 4 || Profile.ForgeLevel >= 5;
                case AutoModuleId.AutoChallengeBoss:
                    unlockHint = "5关 / 树6级解锁";
                    return inspectAll || Profile.HighestStageCleared >= 5 || Profile.ForgeLevel >= 6;
                default:
                    unlockHint = "";
                    return false;
            }
        }

        public int GetUnlockedAutoModuleCount()
        {
            int c = 0;
            for (int i = 0; i <= (int)AutoModuleId.AutoChallengeBoss; i++)
                if (IsAutoModuleUnlocked((AutoModuleId)i, out _)) c++;
            return c;
        }

        public int GetEnabledAutoModuleCount()
        {
            var a = Profile.AutoSettings;
            int c = 0;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _) && a.AutoSalvageWorse) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _) && a.AutoEquipBetter) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && a.AutoClaimQuest) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && a.AutoCraftFurnace) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _) && a.AutoChallengeBoss) c++;
            return c;
        }

        /// <summary>有新解锁的自动减负模块且尚未开启时亮温和红点，提醒玩家打开自动战斗享受新减负。</summary>
        public bool HasAnyUnenabledUnlockedAutoModule()
        {
            int unlocked = GetUnlockedAutoModuleCount();
            if (unlocked <= _lastVisitedAutoUnlockCount) return false;
            var a = Profile.AutoSettings;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _) && !a.AutoEquipBetter) return true;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && !a.AutoClaimQuest) return true;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && !a.AutoCraftFurnace) return true;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _) && !a.AutoChallengeBoss) return true;
            return false;
        }

        public void MarkAutoSettingsVisited()
        {
            _lastVisitedAutoUnlockCount = Math.Max(_lastVisitedAutoUnlockCount, GetUnlockedAutoModuleCount());
            RedDots = RedDotCalculator.Evaluate(this);
        }

        /// <summary>一键开启当前所有已解锁的自动减负模块。</summary>
        public void EnableAllUnlockedAutoModules()
        {
            ApplyAutoSettings(s =>
            {
                s.AutoCastSkills = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _)) s.AutoSalvageWorse = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _)) s.AutoEquipBetter = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _)) s.AutoClaimQuest = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _))
                {
                    s.AutoCraftFurnace = true;
                    if (s.SoulCrystalMultiplier < 2) s.SoulCrystalMultiplier = 2;
                }
                if (IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _)) s.AutoChallengeBoss = true;
            });
            MarkAutoSettingsVisited();
        }

        // ==================== 首次进入自然迎新气泡与按需详情（兴趣钩子 → 体验即懂 → 按需探索） ====================

        public bool HasSeenGuide(GuideTopic topic)
            => (Profile.SeenGuidesMask & (1 << (int)topic)) != 0;

        public void MarkGuideSeen(GuideTopic topic)
        {
            int bit = 1 << (int)topic;
            if ((Profile.SeenGuidesMask & bit) != 0) return;
            Profile.SeenGuidesMask |= bit;
            SaveDirty = true;
        }

        public static void GetGuideOnboardingInfo(
            GuideTopic topic, out string headline, out string pitch, out string actionTip, out string exploreDetail)
        {
            switch (topic)
            {
                case GuideTopic.WorldTree:
                    headline = "世界之树";
                    pitch = "消耗红晶升阶，直接抬升神装爆率。";
                    actionTip = "点【开始升阶】提升掉率";
                    exploreDetail = "· 红晶来源：分解多余装备、灵尘矿脉。\n· 升阶耗时：可用加速符（-15分）或视频（-30分）缩短。\n· 保底：2 级起 10 抽必紫，4 级起 28 抽必橙。";
                    break;
                case GuideTopic.AutoSettings:
                    headline = "自动战斗";
                    pitch = "随推关逐步解锁自动托管与 2× 倍速。";
                    actionTip = "按需开关自动技能与挂机选项";
                    exploreDetail = "· 已解锁技能均按各自冷却自动轮放。\n· 关闭自动放技后可手动把握破盾时机。\n· 累计观影 3 次永久激活 2.0× 倍速。";
                    break;
                case GuideTopic.MartialTalent:
                    headline = "武学心法";
                    pitch = "三系心法随时切换，克制不同妖王。";
                    actionTip = "点亮节点加属性，按首领切流派";
                    exploreDetail = "· 狂刃：暴击叠印记，专破护盾。\n· 墨风：墨焰真伤，穿透玄铁金身。\n· 霸体：自动护盾反震，克四连妖王。";
                    break;
                case GuideTopic.MartialRunes:
                    headline = "技能符文";
                    pitch = "每技 3 枚符文随换，改变冷却与特效。";
                    actionTip = "点符文即切换，点右侧升阶";
                    exploreDetail = "· 5 大主动技随等级与关卡逐步解锁。\n· 残卷升技能等级，碎片升符文等级。\n· 符文切换无消耗，随时调整。";
                    break;
                case GuideTopic.MartialEngraving:
                    headline = "符文刻印";
                    pitch = "抽取符文结晶，永久加攻血技伤。";
                    actionTip = "每日享 2 次免费刻印";
                    exploreDetail = "· 每日重置 2 次免费刻印。\n· 每 10 抽必出传奇结晶，碎片用于升符文。";
                    break;
                case GuideTopic.MartialBlessing:
                    headline = "经脉赐福";
                    pitch = "自由分配升级与渡劫所获属性点。";
                    actionTip = "点【一键加点】或手动微调";
                    exploreDetail = "· 每次升级 +3 点，每次渡劫 +5 点。\n· 支持随时全额重置，按流派自由配点。";
                    break;
                case GuideTopic.MartialEnhance:
                    headline = "槽位强化";
                    pitch = "强化装备槽位，换新装 100% 继承。";
                    actionTip = "点【一键强化】均衡升级";
                    exploreDetail = "· 强化绑定槽位，换装无损继承。\n· 10 级起需精铁（妖王悬赏产出）。\n· 12 槽每齐升 10 级触发全身共鸣。";
                    break;
                case GuideTopic.Spirit:
                    headline = "剑灵阁";
                    pitch = "双剑灵随行助战，图鉴常驻 30% 属性。";
                    actionTip = "安排主战与护法双灵出战";
                    exploreDetail = "· 最多上阵 1 主战 + 1 护法，战斗自动助战。\n· 重复获得化为 10 枚升星碎片。";
                    break;
                case GuideTopic.Dungeon:
                    headline = "妖窟秘境";
                    pitch = "矿脉刷铜钱红晶，悬赏刷精铁，剑塔刷残卷。";
                    actionTip = "优先扫荡有剩余次数的秘境";
                    exploreDetail = "· 灵尘矿脉：24 秒测伤，产红晶与铜钱。\n· 妖王悬赏：必掉高阶强化精铁。\n· 无尽剑塔：不限次数，破层领残卷灵玉。";
                    break;
                case GuideTopic.Cavern:
                    headline = "灵脉洞穴";
                    pitch = "掘原晶、磨满 40 点，入阵永久加战。";
                    actionTip = "先探矿掘晶，再打磨入阵";
                    exploreDetail = "· 探矿与打磨等级越高，灵晶品阶越高。\n· 5 座灵阵自动取最高灵晶共鸣。";
                    break;
                case GuideTopic.Sect:
                    headline = "宗门山门";
                    pitch = "五座仙殿汇集签到、成就、七日礼与图鉴。";
                    actionTip = "聚灵宝殿每日签到领俸禄";
                    exploreDetail = "· 神兵图鉴：首次穿新阶装备自动点亮 +1.5% 全属性。\n· 离线聚灵：按当前关卡累计铜钱、红晶、魂晶。";
                    break;
                case GuideTopic.Shop:
                    headline = "江湖坊市";
                    pitch = "每日俸禄、推关豪礼、铜钱坊与侠客特权。";
                    actionTip = "每日先领免费江湖俸禄";
                    exploreDetail = "· 铜钱坊每日以铜钱/灵玉换残卷、精铁、魂晶。\n· 累计观影可永久解锁 2× 倍速等侠客特权。";
                    break;
                case GuideTopic.Guild:
                    headline = "仙盟";
                    pitch = "捐献攒盟贡，研习四系科技与讨伐魔尊。";
                    actionTip = "每日香火捐献并研习科技";
                    exploreDetail = "· 仙盟科技永久加攻击、气血、暴击与爆率。\n· 每日 2 次讨伐魔尊得魂晶、盟贡与红晶。";
                    break;
                case GuideTopic.Arena:
                    headline = "演武场";
                    pitch = "切磋冲段赢荣誉，宝阁兑换稀缺养成材。";
                    actionTip = "挑绿色战力对手稳拿首胜";
                    exploreDetail = "· 每日 5 次切磋，胜负皆得荣誉。\n· 荣誉宝阁每日刷新魂晶、残卷与唤灵符。";
                    break;
                default:
                    headline = "境界渡劫";
                    pitch = "破境全属性倍率跃升，另赠 +5 赐福点。";
                    actionTip = "达标即刻渡劫晋升";
                    exploreDetail = "· 共 24 重武道境界，逐阶乘算增幅。\n· 每次渡劫另赠 5 点经脉赐福点。";
                    break;
            }
        }

        public bool IsBattlePaused => Battle.IsPaused;

        public void SetBattlePaused(bool paused)
        {
            Battle.IsPaused = paused;
        }

        public bool ToggleBattlePaused()
        {
            Battle.IsPaused = !Battle.IsPaused;
            return Battle.IsPaused;
        }

        public void ApplyAutoSettings(Action<AutoBattleSettings> mutate)
        {
            bool prevSoulBoost = Profile.AutoSettings.AutoCraftFurnace;
            mutate?.Invoke(Profile.AutoSettings);
            // 若玩家刚打开「战斗自动耗多倍魂晶爆装」且倍数仍停留在 1×，自动升为 2× 确保开关立即可感知生效！
            if (!prevSoulBoost && Profile.AutoSettings.AutoCraftFurnace && Profile.AutoSettings.SoulCrystalMultiplier < 2)
                Profile.AutoSettings.SoulCrystalMultiplier = 2;
            ApplyAutoSettingsToBattle();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
        }

        void ApplyAutoSettingsToBattle()
        {
            var a = Profile.AutoSettings;
            float clampedSpd = HasSpeed2xPrivilege ? Math.Clamp(a.SpeedScale, 1f, 3f) : 1.0f;
            a.SpeedScale = clampedSpd;
            Battle.SpeedScale = clampedSpd;
            Battle.AutoCastSkills = a.AutoCastSkills;
            a.AutoChallengeBoss = IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _) && a.AutoChallengeBoss;
            a.AutoEquipBetter = IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _) && a.AutoEquipBetter;
            a.AutoSalvageWorse = IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _) && a.AutoSalvageWorse;
            a.AutoClaimQuest = IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && a.AutoClaimQuest;
            a.AutoCraftFurnace = IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && a.AutoCraftFurnace;
            Battle.AutoChallengeBoss = a.AutoChallengeBoss;
            Battle.AutoEquipBetter = a.AutoEquipBetter;
            Battle.AutoSalvageWorse = a.AutoSalvageWorse;
            Battle.MinKeepRarity = Math.Clamp(a.MinKeepRarity, 0, 6);
            Battle.SoulDropMultiplier = a.AutoCraftFurnace ? Math.Clamp(a.SoulCrystalMultiplier, 1, 5) : 1;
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
                EmitMeta(MetaEventType.CodexUnlocked, Profile.UnlockedCodexKeys.Count, 20, item.Name);
            }
            Battle.RecalcStats(false);
            CheckPowerChange();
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
            Battle.SetActiveSpec(specIdx);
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
            RefreshCumulativeQuestProgress();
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
            Battle.SetActiveSpec(Profile.ActiveSpecIndex);
            Battle.ForgeLuckBoost = Math.Clamp(Profile.GuildTechLevels[3], 0, 20) * 0.03f;
            Battle.SyncSkillsAndSpirits(
                Profile.SkillLevels, Profile.SkillRunes,
                sp0, GetSpiritStar(sp0),
                sp1, GetSpiritStar(sp1));
            for (int i = 0; i < Battle.Skills.Count; i++)
                Battle.Skills[i].Unlocked = IsSkillUnlocked((SkillId)i);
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

            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            CheckPowerChange();
            RefreshCumulativeQuestProgress();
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

        bool GrantSpiritOrShards(int sid)
        {
            int idx = FindOwnedSpiritIndex(sid);
            if (idx < 0)
            {
                Profile.OwnedSpiritIds.Add(sid);
                Profile.OwnedSpiritStars.Add(1);
                Profile.OwnedSpiritShards.Add(0);
                Profile.OwnedSpiritLevels.Add(1);
                // 自动填充空闲上阵槽，玩家抽到第一/二只剑灵立刻能看见主战伴飞或助战护法生效！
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
            if (ok && dungeonIdx != 3) Profile.TotalDungeonRuns++;
            if (ok && dungeonIdx == 3) Profile.TotalArenaBattles++;
            RefreshCumulativeQuestProgress();
            SaveDirty = true;
            RedDots = RedDotCalculator.Evaluate(this);
            return ok;
        }

        public bool TrySweepDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3 || dungeonIdx == 2) return false;
            if (Profile.DailyDungeonLeft[dungeonIdx] <= 0) return false;
            Profile.DailyDungeonLeft[dungeonIdx]--;
            if (dungeonIdx == 3) Profile.TotalArenaBattles++;
            else Profile.TotalDungeonRuns++;

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                _ => BattleMode.DungeonArena
            };
            GrantDungeonRewards(mode, true, Battle.Stats.Attack * 80);
            RefreshCumulativeQuestProgress();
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
            Profile.TotalShopClaims++;
            AddCurrency(offer.RewardCur, offer.RewardAmt);
            RefreshCumulativeQuestProgress();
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

        /// <summary>
        /// 运行期温和云档合并（409 STALE_UPDATE 专用）：合并更高局外进度并刷新属性/红点，
        /// 100% 保留当前战场首领、行走小怪与已弹出的装备对比弹窗，绝不强行重置战场！
        /// </summary>
        public void SoftMergeFromCloud(SaveData incoming)
        {
            if (incoming == null) return;
            var live = ExportSave();
            var merged = SaveData.MergeConflict(live, incoming);
            Profile = merged;
            Profile.EnsureArrayIntegrity();
            DailyResetService.ApplyIfNeeded(Profile, Clock);
            Battle.SoftSyncMetaFromSave(Profile);
            ApplyAutoSettingsToBattle();
            SyncBattleSkillsAndSpirits();
            Battle.RecalcStats(false);
            _lastReportedPower = Battle.Stats.TotalPower;
            Profile.HighestPower = Math.Max(Profile.HighestPower, _lastReportedPower);
            RefreshCumulativeQuestProgress();
            RedDots = RedDotCalculator.Evaluate(this);
        }

        void EmitMeta(MetaEventType type, int a = 0, int b = 0, string text = null)
        {
            _pendingMetaEvents.Add(new MetaEvent { Type = type, IntA = a, IntB = b, Text = text });
        }
    }
}
