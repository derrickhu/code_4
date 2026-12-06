using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 集中式状态变更联动标记（替代在 50+ 个业务方法里手工散落复制 RecalcStats / CheckPowerChange / Unlock / Quest / RedDots / SaveDirty）：
    /// 任意系统（包括未来扩展的第 11、12 套新养成系统）在改动状态后只需调用一次 GameSession.CommitMutation(flags)，
    /// 即可原子化触发完整跨系统联动链，彻底消除“漏写一行导致不涨战力/不推进任务/不亮红点/不存盘”的耦合隐患！
    /// </summary>
    [Flags]
    public enum MutationFlags
    {
        None = 0,
        Save = 1 << 0,          // 标记存档脏位，触发防抖落盘与云同步
        RedDots = 1 << 1,       // 通过 FeatureRegistry 统一重算全界面红点树
        Quests = 1 << 2,        // 通过 QuestGoalRegistry 同步主线/无尽任务累计进度
        Unlocks = 1 << 3,       // 通过 FeatureRegistry 判定并触发渐进功能解锁与首赠钩子
        Stats = 1 << 4,         // 通过 StatAggregator 管线重算英雄属性、诚实战力并广播 PowerChanged
        HealOnStats = 1 << 5,   // 随属性重算同步回满生命（如境界突破/开局还原）
        Loadout = 1 << 6,       // 同步主动技能等级/符文与上阵剑灵至 BattleSim
        AutoSettings = 1 << 7   // 同步自动挂机与魂晶催化设置至 BattleSim
    }

    public static class MutationPresets
    {
        /// <summary>纯局外交互推进（签到、坊市领礼、秘境、探矿、仙盟捐献、演武切磋、领主线等）。</summary>
        public const MutationFlags MetaProgress =
            MutationFlags.Save | MutationFlags.RedDots | MutationFlags.Quests | MutationFlags.Unlocks;

        /// <summary>影响英雄属性与战力的养成变更（强化、心法、剑灵升级/升星、符文、赐福、灵晶共鸣、仙盟科技等）。</summary>
        public const MutationFlags CombatGrowth =
            MutationFlags.Save | MutationFlags.RedDots | MutationFlags.Quests | MutationFlags.Unlocks | MutationFlags.Stats;

        /// <summary>同时影响战斗上阵配置与属性的重型变更（流派切换、技能/符文装配、剑灵上阵/换位等）。</summary>
        public const MutationFlags CombatLoadout =
            CombatGrowth | MutationFlags.Loadout;

        /// <summary>重大突破/整档恢复（境界渡劫等，同步补满血量）。</summary>
        public const MutationFlags Breakthrough =
            CombatGrowth | MutationFlags.HealOnStats;
    }

    /// <summary>
    /// 纯 C# 零 UnityEngine 依赖的强类型领域事件总线（挂载于 GameSession.Events）：
    /// - 支撑 UI、音频、经分埋点、活服活动、成就与未来新系统以低耦合订阅模式实时响应状态变化；
    /// - 与向后兼容的帧级缓冲列表 MetaEvents 并行工作，杜绝帧末清空导致事件漏消费。
    /// </summary>
    public sealed class SessionEventBus
    {
        public event Action<MetaEvent> MetaEventEmitted;
        public event Action<int, int> PowerChanged;           // (oldPower, newPower)
        public event Action<FeatureId> FeatureUnlocked;       // featureId
        public event Action<int, string> QuestClaimed;        // (questId, title)
        public event Action<int> StageCleared;                // clearedStageIndex
        public event Action<int> ForgeLevelChanged;           // newForgeLevel
        public event Action DailyResetOccurred;
        public event Action<MutationFlags> SessionMutated;

        internal void PublishMetaEvent(in MetaEvent evt)
        {
            MetaEventEmitted?.Invoke(evt);
        }

        internal void PublishPowerChanged(int oldPower, int newPower)
        {
            PowerChanged?.Invoke(oldPower, newPower);
        }

        internal void PublishFeatureUnlocked(FeatureId feature)
        {
            FeatureUnlocked?.Invoke(feature);
        }

        internal void PublishQuestClaimed(int questId, string title)
        {
            QuestClaimed?.Invoke(questId, title);
        }

        internal void PublishStageCleared(int clearedStage)
        {
            StageCleared?.Invoke(clearedStage);
        }

        internal void PublishForgeLevelChanged(int newForgeLevel)
        {
            ForgeLevelChanged?.Invoke(newForgeLevel);
        }

        internal void PublishDailyReset()
        {
            DailyResetOccurred?.Invoke();
        }

        internal void PublishSessionMutated(MutationFlags flags)
        {
            SessionMutated?.Invoke(flags);
        }

        public void ClearAllSubscribers()
        {
            MetaEventEmitted = null;
            PowerChanged = null;
            FeatureUnlocked = null;
            QuestClaimed = null;
            StageCleared = null;
            ForgeLevelChanged = null;
            DailyResetOccurred = null;
            SessionMutated = null;
        }
    }
}
