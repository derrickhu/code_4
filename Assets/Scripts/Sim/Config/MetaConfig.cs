using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 局外核心配置中心（只读表驱动）：主线任务链、24 级境界渡劫、20 级八卦炼魂炉与 7 日签到。
    /// </summary>
    public static class MetaConfig
    {
        public const int MaxForgeLevel = 20;
        public const int MaxOfflineSecondsBase = 8 * 3600;
        public const int MaxOfflineSecondsExtended = 12 * 3600;

        /// <summary>30 条递进主线任务链：串联前 30 分钟全部局内与局外功能解锁，杜绝开局堆满红点。</summary>
        public static readonly QuestDef[] MainQuests =
        {
            new QuestDef { Id = 1,  Title = "斩杀 3 只妖魔",       GoalType = QuestGoalType.KillEnemies,      TargetValue = 3,    RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 15,  BonusCurrency = CurrencyType.Gold, BonusAmount = 80 },
            new QuestDef { Id = 2,  Title = "穿戴 1 件新装备",     GoalType = QuestGoalType.EquipAnyGear,     TargetValue = 1,    RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 15,  BonusCurrency = CurrencyType.ArcaneDust, BonusAmount = 60 },
            new QuestDef { Id = 3,  Title = "消耗魂晶召唤 3 件装备",GoalType = QuestGoalType.CraftFromFurnace, TargetValue = 3,    RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 80,  BonusCurrency = CurrencyType.Jade, BonusAmount = 30, UnlockFeatureId = (int)FeatureId.Furnace },
            new QuestDef { Id = 4,  Title = "分解 2 件闲置装备",   GoalType = QuestGoalType.SalvageGear,      TargetValue = 2,    RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 100, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 12 },
            new QuestDef { Id = 5,  Title = "世界之树升至 2 级",   GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 2,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 60, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 15, UnlockFeatureId = (int)FeatureId.AutoBattle },
            new QuestDef { Id = 6,  Title = "斩杀 10 只妖魔",      GoalType = QuestGoalType.KillEnemies,      TargetValue = 10,   RewardCurrency = CurrencyType.Gold,         RewardAmount = 220, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 8 },
            new QuestDef { Id = 7,  Title = "击败第 1 关炎魔牛王", GoalType = QuestGoalType.ClearStage,       TargetValue = 1,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 120, BonusCurrency = CurrencyType.TalentScroll, BonusAmount = 10, UnlockFeatureId = (int)FeatureId.Realm },
            new QuestDef { Id = 8,  Title = "强化任意装备槽 2 次", GoalType = QuestGoalType.EnhanceAnySlot,   TargetValue = 2,    RewardCurrency = CurrencyType.Gold,         RewardAmount = 300, BonusCurrency = CurrencyType.ArcaneDust, BonusAmount = 100, UnlockFeatureId = (int)FeatureId.MartialHall },
            new QuestDef { Id = 9,  Title = "晋升境界至炼气初阶",  GoalType = QuestGoalType.RealmBreakthrough,TargetValue = 1,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 100, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 12 },
            new QuestDef { Id = 10, Title = "世界之树升至 3 级",   GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 3,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust, RewardAmount = 180, BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 2 },
            new QuestDef { Id = 11, Title = "通关第 2 关",         GoalType = QuestGoalType.ClearStage,       TargetValue = 2,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 150, BonusCurrency = CurrencyType.DungeonTicket, BonusAmount = 2, UnlockFeatureId = (int)FeatureId.Dungeon },
            new QuestDef { Id = 12, Title = "魂晶召唤装备 8 次",   GoalType = QuestGoalType.CraftFromFurnace, TargetValue = 8,    RewardCurrency = CurrencyType.Gold,         RewardAmount = 500, BonusCurrency = CurrencyType.EnhanceStone, BonusAmount = 8 },
            new QuestDef { Id = 13, Title = "通关第 3 关",         GoalType = QuestGoalType.ClearStage,       TargetValue = 3,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 180, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 15, UnlockFeatureId = (int)FeatureId.SectHall },
            new QuestDef { Id = 14, Title = "战力突破 5,000",      GoalType = QuestGoalType.ReachPower,       TargetValue = 5000, CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 150, BonusCurrency = CurrencyType.TalentScroll, BonusAmount = 15, UnlockFeatureId = (int)FeatureId.Shop },
            new QuestDef { Id = 15, Title = "世界之树升至 4 级",   GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 4,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust, RewardAmount = 320, BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 3 },
            new QuestDef { Id = 16, Title = "强化装备槽 5 次",     GoalType = QuestGoalType.EnhanceAnySlot,   TargetValue = 5,    RewardCurrency = CurrencyType.Gold,         RewardAmount = 900, BonusCurrency = CurrencyType.EnhanceStone, BonusAmount = 12 },
            new QuestDef { Id = 17, Title = "通关第 5 关解锁剑灵", GoalType = QuestGoalType.ClearStage,       TargetValue = 5,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 260, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 20, UnlockFeatureId = (int)FeatureId.SpiritCabinet },
            new QuestDef { Id = 18, Title = "境界晋升至筑基初阶",  GoalType = QuestGoalType.RealmBreakthrough,TargetValue = 4,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 220, BonusCurrency = CurrencyType.TalentScroll, BonusAmount = 25 },
            new QuestDef { Id = 19, Title = "世界之树升至 6 级",   GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 6,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust, RewardAmount = 650, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 25 },
            new QuestDef { Id = 20, Title = "通关第 8 关",         GoalType = QuestGoalType.ClearStage,       TargetValue = 8,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 350, BonusCurrency = CurrencyType.EnhanceStone, BonusAmount = 25 },
        };

        /// <summary>24 级东方武侠境界渡劫表（8 大境界 × 初/中/圆满）。</summary>
        public static readonly RealmDef[] Realms = BuildRealms();

        static RealmDef[] BuildRealms()
        {
            string[] tiers = { "凡胎", "炼气", "筑基", "金丹", "元婴", "化神", "大乘", "剑仙" };
            string[] subs = { "初阶", "中期", "圆满" };
            var arr = new RealmDef[24];
            for (int i = 0; i < 24; i++)
            {
                int major = i / 3;
                int minor = i % 3;
                string hint = "";
                if (i == 3) hint = "解锁武学心法流派槽";
                else if (i == 6) hint = "解锁第 2 剑灵助战槽";
                else if (i == 9) hint = "解锁高阶太古剑翼共鸣";
                else if (i == 15) hint = "解锁 3 倍速战斗特权";

                arr[i] = new RealmDef
                {
                    Level = i,
                    Name = $"{tiers[major]}·{subs[minor]}",
                    ReqStage = i == 0 ? 0 : Math.Max(1, i),
                    ReqPower = i == 0 ? 0 : (int)Math.Round(1200 * Math.Pow(1.35, i - 1)),
                    StatMultiplier = (float)Math.Round(Math.Pow(1.16, i), 3),
                    UnlockHint = hint
                };
            }
            return arr;
        }

        /// <summary>八卦炼魂炉 1~20 级升级所需灵尘（统一读 SimBalance.ForgeUpgradeCost）。</summary>
        public static int GetForgeUpgradeCost(int currentLevel)
        {
            if (currentLevel >= MaxForgeLevel) return 0;
            return SimBalance.ForgeUpgradeCost(currentLevel);
        }

        /// <summary>八卦炼魂炉升级倒计时（秒）：前 3 级秒升，Lv.4 起引入轻度等待，契合加速符/激励视频加速。</summary>
        public static int GetForgeUpgradeDurationSec(int currentLevel)
        {
            if (currentLevel < 4) return 0;
            return Math.Min(4 * 3600, (currentLevel - 3) * 300); // 5min, 10min, 15min... 最长 4h
        }

        /// <summary>单槽位强化铜钱消耗（100% 换装继承，鼓励放心点强化）。</summary>
        public static int GetSlotEnhanceGoldCost(int currentLevel)
        {
            return 45 + currentLevel * 32 + (currentLevel * currentLevel) * 4;
        }

        /// <summary>每 +10 级槽位突破所需强化石（其余等级为 0）。</summary>
        public static int GetSlotEnhanceStoneCost(int currentLevel)
        {
            return (currentLevel > 0 && currentLevel % 10 == 0) ? (currentLevel / 10) * 3 : 0;
        }

        /// <summary>7 日循环签到奖励表。</summary>
        public static readonly (CurrencyType Cur, int Amount, string Label)[] SignInRewards =
        {
            (CurrencyType.SoulStone,     12,  "灵火 ×12"),
            (CurrencyType.Gold,          600, "铜钱 ×600"),
            (CurrencyType.ArcaneDust,    240, "灵尘 ×240"),
            (CurrencyType.Jade,          150, "灵玉 ×150"),
            (CurrencyType.EnhanceStone,  15,  "强化石 ×15"),
            (CurrencyType.TalentScroll,  20,  "心法残卷 ×20"),
            (CurrencyType.Jade,          360, "灵玉 ×360")
        };

        /// <summary>全 IAA 侠客特权累计看广告里程碑（无逼氪月卡，越看越爽）。</summary>
        public static readonly (int ReqAds, string Title)[] AdPrivilegeTiers =
        {
            (3,  "永久解锁 2× 战斗倍速"),
            (8,  "永久解锁 自动挑战妖王"),
            (15, "永久解锁 智能低战自动分解"),
            (30, "每日免费领取 3 张免广告券")
        };
    }
}
