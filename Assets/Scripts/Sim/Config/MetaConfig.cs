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

        /// <summary>20 条递进主线任务链：全部采用真实累计口径杜绝提前完成被重置卡死，严格串联从零成长（打怪→初换装→战中爆装→世界之树→首领→强化/心法/境界→秘境/宗门/剑灵）。</summary>
        public static readonly QuestDef[] MainQuests =
        {
            new QuestDef { Id = 1,  Title = "斩杀 5 只妖魔",        GoalType = QuestGoalType.KillEnemies,      TargetValue = 5,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 4,   BonusCurrency = CurrencyType.Gold, BonusAmount = 50 },
            new QuestDef { Id = 2,  Title = "穿戴 1 件新装备",      GoalType = QuestGoalType.EquipAnyGear,     TargetValue = 1,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 4,   BonusCurrency = CurrencyType.ArcaneDust, BonusAmount = 40 },
            new QuestDef { Id = 3,  Title = "斩妖爆落 3 件装备",    GoalType = QuestGoalType.CraftFromFurnace, TargetValue = 3,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 45,  BonusCurrency = CurrencyType.Jade, BonusAmount = 30, UnlockFeatureId = (int)FeatureId.Furnace },
            new QuestDef { Id = 4,  Title = "世界之树升至 2 级",    GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 2,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 60, BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 2 },
            new QuestDef { Id = 5,  Title = "累计分解余装 2 件",    GoalType = QuestGoalType.SalvageGear,      TargetValue = 2,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 50,  BonusCurrency = CurrencyType.SoulStone, BonusAmount = 4 },
            new QuestDef { Id = 6,  Title = "累计斩杀 16 只妖魔",   GoalType = QuestGoalType.KillEnemies,      TargetValue = 16,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 120, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 4 },
            new QuestDef { Id = 7,  Title = "击败第 1 关炎魔牛王",  GoalType = QuestGoalType.ClearStage,       TargetValue = 1,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 120, BonusCurrency = CurrencyType.TalentScroll, BonusAmount = 10, UnlockFeatureId = (int)FeatureId.MartialHall },
            new QuestDef { Id = 8,  Title = "强化任意装备槽 2 次",  GoalType = QuestGoalType.EnhanceAnySlot,   TargetValue = 2,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 180, BonusCurrency = CurrencyType.ArcaneDust, BonusAmount = 100, UnlockFeatureId = (int)FeatureId.Realm },
            new QuestDef { Id = 9,  Title = "晋升境界至凡胎中期",   GoalType = QuestGoalType.RealmBreakthrough,TargetValue = 1,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 100, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 10 },
            new QuestDef { Id = 10, Title = "世界之树升至 3 级",    GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 3,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust, RewardAmount = 180, BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 2 },
            new QuestDef { Id = 11, Title = "击败第 2 关玄甲石魔将",GoalType = QuestGoalType.ClearStage,       TargetValue = 2,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 150, BonusCurrency = CurrencyType.DungeonTicket, BonusAmount = 2, UnlockFeatureId = (int)FeatureId.AutoBattle },
            new QuestDef { Id = 12, Title = "斩妖爆落 10 件装备",   GoalType = QuestGoalType.CraftFromFurnace, TargetValue = 10,    CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 320, BonusCurrency = CurrencyType.EnhanceStone, BonusAmount = 8, UnlockFeatureId = (int)FeatureId.Shop },
            new QuestDef { Id = 13, Title = "击败第 3 关血影妖狼王",GoalType = QuestGoalType.ClearStage,       TargetValue = 3,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 180, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 12, UnlockFeatureId = (int)FeatureId.Dungeon },
            new QuestDef { Id = 14, Title = "战力突破 12,000",      GoalType = QuestGoalType.ReachPower,       TargetValue = 12000, CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 150, BonusCurrency = CurrencyType.TalentScroll, BonusAmount = 15, UnlockFeatureId = (int)FeatureId.SpiritCabinet },
            new QuestDef { Id = 15, Title = "世界之树升至 4 级",    GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 4,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust, RewardAmount = 320, BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 3, UnlockFeatureId = (int)FeatureId.SectHall },
            new QuestDef { Id = 16, Title = "强化装备槽 5 次",      GoalType = QuestGoalType.EnhanceAnySlot,   TargetValue = 5,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 560, BonusCurrency = CurrencyType.EnhanceStone, BonusAmount = 12 },
            new QuestDef { Id = 17, Title = "通关第 5 关",          GoalType = QuestGoalType.ClearStage,       TargetValue = 5,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 260, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 18, UnlockFeatureId = (int)FeatureId.Arena },
            new QuestDef { Id = 18, Title = "晋升境界至炼气初阶",   GoalType = QuestGoalType.RealmBreakthrough,TargetValue = 3,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 220, BonusCurrency = CurrencyType.TalentScroll, BonusAmount = 25 },
            new QuestDef { Id = 19, Title = "世界之树升至 6 级",    GoalType = QuestGoalType.UpgradeForgeLevel,TargetValue = 6,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust, RewardAmount = 650, BonusCurrency = CurrencyType.SoulStone, BonusAmount = 22 },
            new QuestDef { Id = 20, Title = "通关第 8 关",          GoalType = QuestGoalType.ClearStage,       TargetValue = 8,     CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade, RewardAmount = 350, BonusCurrency = CurrencyType.EnhanceStone, BonusAmount = 25 },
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
                    ReqStage = i == 0 ? 0 : (i == 1 ? 1 : (int)Math.Round(1 + (i - 1) * 1.15)),
                    ReqPower = i == 0 ? 0 : (int)Math.Round(5500 * Math.Pow(1.52, i - 1)),
                    StatMultiplier = (float)Math.Round(Math.Pow(1.12, i), 3),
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

        /// <summary>
        /// 世界之树升级倒计时（秒）：
        /// - Lv.1→2 瞬时升阶（顺滑完成主线任务 4 并解锁自动穿戴）；
        /// - Lv.2→3 起立刻引入真实升阶冷却（1.5分 → 5分 → 10分 → 20分 → 30分 → 60分…最长 6 小时），
        ///   自然承接加速符（-15分）与免费激励视频（-30分）成为长线减负与 IAA 变现核心节点！
        /// </summary>
        public static int GetForgeUpgradeDurationSec(int currentLevel)
        {
            switch (currentLevel)
            {
                case 1: return 0;       // Lv.1→2 瞬时（引导破冰）
                case 2: return 90;      // Lv.2→3 1分30秒（首次感知 CD 与加速符/视频价值）
                case 3: return 300;     // Lv.3→4 5分钟
                case 4: return 600;     // Lv.4→5 10分钟
                case 5: return 1200;    // Lv.5→6 20分钟
                case 6: return 1800;    // Lv.6→7 30分钟
                case 7: return 3600;    // Lv.7→8 60分钟
                default:
                    if (currentLevel < 1) return 0;
                    return Math.Min(6 * 3600, 3600 + (currentLevel - 7) * 1800); // 最长 6 小时
            }
        }

        /// <summary>单张加速符缩减世界之树升级耗时（15 分钟）。</summary>
        public const int SpeedupTicketReduceSec = 900;

        /// <summary>单次免费激励视频缩减世界之树升级耗时（30 分钟）。</summary>
        public const int AdSpeedupReduceSec = 1800;

        /// <summary>免费游戏内灵玉直完当前世界之树冷却所需灵玉数（无任何内购，纯灵玉消耗池）。</summary>
        public static int GetForgeJadeSpeedupCost(long remainSeconds)
        {
            if (remainSeconds <= 0) return 0;
            return Math.Max(15, (int)Math.Ceiling(remainSeconds / 120.0) * 10);
        }

        /// <summary>
        /// 单槽位强化铜钱消耗（对标《无尽宝藏》《英雄没有闪》高质感梯度，100% 换装继承）：
        /// - Lv.0→1 = 120 铜（首次解锁武学正好够扎扎实实点 2~3 次，告别开局一键爆冲 +15 级通胀！）；
        /// - Lv.4→5 = 948 铜（全身 +5 共鸣为首日核心里程碑）；
        /// - Lv.10→11 = 3950 铜 + 3 强化石（D2~D3 里程碑），Lv.14+ 指数收口杜绝后期百万余钱！
        /// </summary>
        public static int GetSlotEnhanceGoldCost(int currentLevel)
        {
            int lv = Math.Max(0, currentLevel);
            double cost = 120.0 + lv * 95.0 + lv * lv * 28.0;
            if (lv >= 14) cost *= Math.Pow(1.10, lv - 13);
            return (int)Math.Round(cost);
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
