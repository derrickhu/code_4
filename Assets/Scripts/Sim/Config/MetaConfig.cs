using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 局外核心配置中心（只读表驱动）：主线任务链、36 阶境界渡劫、20 级世界之树与 7 日签到。
    /// </summary>
    public static class MetaConfig
    {
        public const int MaxForgeLevel = 20;
        public const int MaxOfflineSecondsBase = 8 * 3600;
        public const int MaxOfflineSecondsExtended = 12 * 3600;

        /// <summary>
        /// 43 条循序渐进主线任务链（覆盖第 1~8 关全 10 大系统解锁与上手闭环，后续无缝衔接无尽递进主线 GetQuestDef）：
        /// 1. 严格 +1 连续不跳步：世界之树 2→3→4→5→6→7→…→20、关底首领 1→2→3→4→5→6→7→8→…、境界 1→2→3→4→5→6→…→23 绝不跳级！
        /// 2. 全系统联动：每解锁一项核心殿堂（世界之树/武学殿/境界/坊市/秘境/剑灵阁/宗门/演武场/仙盟），紧接安排对应上手任务并支持一键直达！
        /// 3. 全量累计口径（CumulativeFromProfile = true）：超前推进的玩家立即可领奖不卡死，顺序跟进的玩家每一步都有清晰指引。
        /// </summary>
        public static readonly QuestDef[] MainQuests =
        {
            // ---- 第一章：初入江湖 · 爆装启蒙（Q01~Q07，保持 0..6 引导锚点兼容）----
            new QuestDef { Id = 1,  Title = "斩杀 5 只妖魔",        GoalType = QuestGoalType.KillEnemies,       TargetValue = 5,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 4,    BonusCurrency = CurrencyType.Gold,          BonusAmount = 50 },
            new QuestDef { Id = 2,  Title = "穿戴 1 件新装备",      GoalType = QuestGoalType.EquipAnyGear,      TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 4,    BonusCurrency = CurrencyType.ArcaneDust,    BonusAmount = 40 },
            new QuestDef { Id = 3,  Title = "斩妖爆落 3 件装备",    GoalType = QuestGoalType.CraftFromFurnace,  TargetValue = 3,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 45,   BonusCurrency = CurrencyType.Jade,          BonusAmount = 30, UnlockFeatureId = (int)FeatureId.Furnace },
            new QuestDef { Id = 4,  Title = "世界之树升至 2 级",    GoalType = QuestGoalType.UpgradeForgeLevel, TargetValue = 2,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 60,   BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 2 },
            new QuestDef { Id = 5,  Title = "累计分解余装 2 件",    GoalType = QuestGoalType.SalvageGear,       TargetValue = 2,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 50,   BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 4 },
            new QuestDef { Id = 6,  Title = "累计斩杀 16 只妖魔",   GoalType = QuestGoalType.KillEnemies,       TargetValue = 16,  CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 120,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 4 },
            new QuestDef { Id = 7,  Title = "击败第1关炎魔牛王",    GoalType = QuestGoalType.ClearStage,        TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 120,  BonusCurrency = CurrencyType.TalentScroll,  BonusAmount = 10, UnlockFeatureId = (int)FeatureId.MartialHall },

            // ---- 第二章：武学筑基 · 境界初开（Q08~Q11，保持 7..10 锚点兼容）----
            new QuestDef { Id = 8,  Title = "强化装备槽 2 次",      GoalType = QuestGoalType.EnhanceAnySlot,    TargetValue = 2,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 180,  BonusCurrency = CurrencyType.ArcaneDust,    BonusAmount = 100, UnlockFeatureId = (int)FeatureId.Realm },
            new QuestDef { Id = 9,  Title = "晋升境界至凡胎中期",   GoalType = QuestGoalType.RealmBreakthrough, TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 100,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 10 },
            new QuestDef { Id = 10, Title = "世界之树升至 3 级",    GoalType = QuestGoalType.UpgradeForgeLevel, TargetValue = 3,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 180,  BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 2 },
            new QuestDef { Id = 11, Title = "击败第2关玄甲魔将",    GoalType = QuestGoalType.ClearStage,        TargetValue = 2,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 150,  BonusCurrency = CurrencyType.TalentScroll,  BonusAmount = 12, UnlockFeatureId = (int)FeatureId.AutoBattle },

            // ---- 第三章：心法赐福 · 坊市开张（Q12~Q17，严格衔接 R2 与第 3 关）----
            new QuestDef { Id = 12, Title = "研习武学心法 1 次",    GoalType = QuestGoalType.StudyTalent,       TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.TalentScroll, RewardAmount = 12,   BonusCurrency = CurrencyType.Gold,          BonusAmount = 240 },
            new QuestDef { Id = 13, Title = "分配经脉赐福 3 点",    GoalType = QuestGoalType.AllocateBlessing,  TargetValue = 3,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 260,  BonusCurrency = CurrencyType.EnhanceStone,  BonusAmount = 6,  UnlockFeatureId = (int)FeatureId.Shop },
            new QuestDef { Id = 14, Title = "坊市领取每日礼",       GoalType = QuestGoalType.ClaimShopGift,     TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.SoulStone,    RewardAmount = 8,    BonusCurrency = CurrencyType.Jade,          BonusAmount = 80 },
            new QuestDef { Id = 15, Title = "藏经阁参悟神技 1 次",  GoalType = QuestGoalType.UpgradeRuneTotal,  TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.TalentScroll, RewardAmount = 12,   BonusCurrency = CurrencyType.Jade,          BonusAmount = 100 },
            new QuestDef { Id = 16, Title = "晋升境界至凡胎圆满",   GoalType = QuestGoalType.RealmBreakthrough, TargetValue = 2,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 130,  BonusCurrency = CurrencyType.DungeonTicket, BonusAmount = 2 },
            new QuestDef { Id = 17, Title = "击败第 3 关妖狼王",    GoalType = QuestGoalType.ClearStage,        TargetValue = 3,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 180,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 12, UnlockFeatureId = (int)FeatureId.Dungeon },

            // ---- 第四章：妖窟探矿 · 剑灵结契（Q18~Q23，严格衔接树 4 级与第 4 关）----
            new QuestDef { Id = 18, Title = "挑战妖窟秘境 1 次",    GoalType = QuestGoalType.ClearDungeon,      TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 420,  BonusCurrency = CurrencyType.ArcaneDust,    BonusAmount = 260 },
            new QuestDef { Id = 19, Title = "灵脉探矿寻晶 1 次",    GoalType = QuestGoalType.ExploreCavern,     TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 100,  BonusCurrency = CurrencyType.EnhanceStone,  BonusAmount = 8 },
            new QuestDef { Id = 20, Title = "世界之树升至 4 级",    GoalType = QuestGoalType.UpgradeForgeLevel, TargetValue = 4,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 320,  BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 3,  UnlockFeatureId = (int)FeatureId.SpiritCabinet },
            new QuestDef { Id = 21, Title = "唤灵抽剑灵 1 次",      GoalType = QuestGoalType.SummonSpirit,      TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.SummonTicket, RewardAmount = 2,    BonusCurrency = CurrencyType.ArcaneDust,    BonusAmount = 280 },
            new QuestDef { Id = 22, Title = "升级任意剑灵 2 次",    GoalType = QuestGoalType.UpgradeSpirit,     TargetValue = 2,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 480,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 12 },
            new QuestDef { Id = 23, Title = "击败第 4 关首领",      GoalType = QuestGoalType.ClearStage,        TargetValue = 4,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 200,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 14, UnlockFeatureId = (int)FeatureId.SectHall },

            // ---- 第五章：宗门签到 · 炼气飞升（Q24~Q29，严格衔接 R3、树 5 级与第 5 关）----
            new QuestDef { Id = 24, Title = "宗门每日签到 1 次",    GoalType = QuestGoalType.SectSignIn,        TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 120,  BonusCurrency = CurrencyType.Gold,          BonusAmount = 560 },
            new QuestDef { Id = 25, Title = "升级或装配神技 1 次",  GoalType = QuestGoalType.UseHeroSkill,      TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.TalentScroll, RewardAmount = 14,   BonusCurrency = CurrencyType.Gold,          BonusAmount = 600 },
            new QuestDef { Id = 26, Title = "晋升境界至炼气初阶",   GoalType = QuestGoalType.RealmBreakthrough, TargetValue = 3,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 220,  BonusCurrency = CurrencyType.TalentScroll,  BonusAmount = 20 },
            new QuestDef { Id = 27, Title = "世界之树升至 5 级",    GoalType = QuestGoalType.UpgradeForgeLevel, TargetValue = 5,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 480,  BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 3 },
            new QuestDef { Id = 28, Title = "研习武学心法 4 次",    GoalType = QuestGoalType.StudyTalent,       TargetValue = 4,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.TalentScroll, RewardAmount = 20,   BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 14 },
            new QuestDef { Id = 29, Title = "击败第 5 关首领",      GoalType = QuestGoalType.ClearStage,        TargetValue = 5,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 240,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 16, UnlockFeatureId = (int)FeatureId.Arena },

            // ---- 第六章：演武争锋 · 六关破境（Q30~Q34，严格衔接 R4、树 6 级与第 6 关）----
            new QuestDef { Id = 30, Title = "演武场切磋 1 次",      GoalType = QuestGoalType.ArenaChallenge,    TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 160,  BonusCurrency = CurrencyType.SummonTicket,  BonusAmount = 2 },
            new QuestDef { Id = 31, Title = "强化装备槽 12 次",     GoalType = QuestGoalType.EnhanceAnySlot,    TargetValue = 12,  CumulativeFromProfile = true, RewardCurrency = CurrencyType.EnhanceStone, RewardAmount = 16,   BonusCurrency = CurrencyType.Gold,          BonusAmount = 900 },
            new QuestDef { Id = 32, Title = "晋升境界至炼气中期",   GoalType = QuestGoalType.RealmBreakthrough, TargetValue = 4,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 240,  BonusCurrency = CurrencyType.TalentScroll,  BonusAmount = 24 },
            new QuestDef { Id = 33, Title = "世界之树升至 6 级",    GoalType = QuestGoalType.UpgradeForgeLevel, TargetValue = 6,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 680,  BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 3 },
            new QuestDef { Id = 34, Title = "击败第 6 关首领",      GoalType = QuestGoalType.ClearStage,        TargetValue = 6,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 280,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 18 },

            // ---- 第七章：镇魔试炼 · 七关克敌（Q35~Q39，严格衔接镇魔试炼、心法精进、R5 与第 7 关）----
            new QuestDef { Id = 35, Title = "挑战镇魔试炼 1 次",    GoalType = QuestGoalType.DemonTrial,        TargetValue = 1,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Gold,         RewardAmount = 1200, BonusCurrency = CurrencyType.Jade,          BonusAmount = 180 },
            new QuestDef { Id = 36, Title = "研习武学心法 8 次",    GoalType = QuestGoalType.StudyTalent,       TargetValue = 8,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 800,  BonusCurrency = CurrencyType.TalentScroll,  BonusAmount = 25 },
            new QuestDef { Id = 37, Title = "升级剑灵 6 次",        GoalType = QuestGoalType.UpgradeSpirit,     TargetValue = 6,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.SummonTicket, RewardAmount = 2,    BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 18 },
            new QuestDef { Id = 38, Title = "晋升境界至炼气圆满",   GoalType = QuestGoalType.RealmBreakthrough, TargetValue = 5,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 280,  BonusCurrency = CurrencyType.EnhanceStone,  BonusAmount = 20 },
            new QuestDef { Id = 39, Title = "击败第 7 关首领",      GoalType = QuestGoalType.ClearStage,        TargetValue = 7,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 320,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 20 },

            // ---- 第八章：筑基大成 · 八关通幽（Q40~Q44，严格衔接树 7 级、符文、R6 与第 8 关）----
            new QuestDef { Id = 40, Title = "世界之树升至 7 级",    GoalType = QuestGoalType.UpgradeForgeLevel, TargetValue = 7,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.ArcaneDust,   RewardAmount = 980,  BonusCurrency = CurrencyType.SpeedupTicket, BonusAmount = 4 },
            new QuestDef { Id = 41, Title = "藏经阁参悟神技 3 次",  GoalType = QuestGoalType.UpgradeRuneTotal,  TargetValue = 3,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.TalentScroll, RewardAmount = 24,   BonusCurrency = CurrencyType.Gold,          BonusAmount = 1400 },
            new QuestDef { Id = 42, Title = "强化装备槽 20 次",     GoalType = QuestGoalType.EnhanceAnySlot,    TargetValue = 20,  CumulativeFromProfile = true, RewardCurrency = CurrencyType.EnhanceStone, RewardAmount = 24,   BonusCurrency = CurrencyType.Gold,          BonusAmount = 1600 },
            new QuestDef { Id = 43, Title = "晋升境界至筑基初阶",   GoalType = QuestGoalType.RealmBreakthrough, TargetValue = 6,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 340,  BonusCurrency = CurrencyType.SummonTicket,  BonusAmount = 3 },
            new QuestDef { Id = 44, Title = "击败第 8 关首领",      GoalType = QuestGoalType.ClearStage,        TargetValue = 8,   CumulativeFromProfile = true, RewardCurrency = CurrencyType.Jade,         RewardAmount = 380,  BonusCurrency = CurrencyType.SoulStone,     BonusAmount = 24 },
        };

        /// <summary>
        /// 唯一主线任务定义解析器（前 44 步走精编 10 大系统启蒙链，第 45 步起无缝接入无尽循序渐进主线）：
        /// 保证世界之树(8→9→…→20)、境界(7→8→…→23)、关底首领(9→10→11→…) 永远按 +1 严格步进，永不断档、永不跳关！
        /// </summary>
        public static QuestDef GetQuestDef(int questIndex)
        {
            if (questIndex < 0) questIndex = 0;
            if (questIndex < MainQuests.Length) return MainQuests[questIndex];

            int offset = questIndex - MainQuests.Length;
            int cycle = offset / 5;   // 0 -> 第 9 关 / 树 8 级 / 境界 7
            int step = offset % 5;
            int id = questIndex + 1;
            int targetStage = 9 + cycle;
            int targetTree = 8 + cycle;
            int targetRealm = 7 + cycle;
            float econScale = GetStageEconomyScale(targetStage);
            int jadeScaled = Math.Min(1200, 380 + cycle * 35);
            int dustScaled = Math.Min(380000, (int)Math.Round((1100 + cycle * 180) * econScale));
            int goldScaled = Math.Min(260000, (int)Math.Round((2000 + cycle * 450) * econScale));
            int soulScaled = Math.Min(120, 24 + cycle * 3);

            switch (step)
            {
                case 0:
                    if (targetTree <= MaxForgeLevel)
                    {
                        return new QuestDef
                        {
                            Id = id,
                            Title = $"世界之树升至 {targetTree} 级",
                            GoalType = QuestGoalType.UpgradeForgeLevel,
                            TargetValue = targetTree,
                            CumulativeFromProfile = true,
                            RewardCurrency = CurrencyType.ArcaneDust,
                            RewardAmount = dustScaled,
                            BonusCurrency = CurrencyType.SpeedupTicket,
                            BonusAmount = 3
                        };
                    }
                    int dropGoal = 120 + (targetTree - MaxForgeLevel) * 45;
                    return new QuestDef
                    {
                        Id = id,
                        Title = $"斩妖爆落 {dropGoal} 件",
                        GoalType = QuestGoalType.CraftFromFurnace,
                        TargetValue = dropGoal,
                        CumulativeFromProfile = true,
                        RewardCurrency = CurrencyType.ArcaneDust,
                        RewardAmount = dustScaled,
                        BonusCurrency = CurrencyType.SoulStone,
                        BonusAmount = soulScaled
                    };

                case 1:
                    if (cycle % 2 == 0)
                    {
                        int enhGoal = 26 + (cycle / 2) * 10;
                        return new QuestDef
                        {
                            Id = id,
                            Title = $"强化装备槽 {enhGoal} 次",
                            GoalType = QuestGoalType.EnhanceAnySlot,
                            TargetValue = enhGoal,
                            CumulativeFromProfile = true,
                            RewardCurrency = CurrencyType.EnhanceStone,
                            RewardAmount = Math.Min(80, 24 + cycle * 3),
                            BonusCurrency = CurrencyType.Gold,
                            BonusAmount = goldScaled
                        };
                    }
                    else
                    {
                        int spGoal = 10 + (cycle / 2) * 6;
                        return new QuestDef
                        {
                            Id = id,
                            Title = $"升级剑灵 {spGoal} 次",
                            GoalType = QuestGoalType.UpgradeSpirit,
                            TargetValue = spGoal,
                            CumulativeFromProfile = true,
                            RewardCurrency = CurrencyType.SummonTicket,
                            RewardAmount = 2,
                            BonusCurrency = CurrencyType.ArcaneDust,
                            BonusAmount = dustScaled
                        };
                    }

                case 2:
                    if (targetRealm < Realms.Length)
                    {
                        string rName = Realms[targetRealm].Name.Replace("·", "");
                        return new QuestDef
                        {
                            Id = id,
                            Title = $"晋升境界至{rName}",
                            GoalType = QuestGoalType.RealmBreakthrough,
                            TargetValue = targetRealm,
                            CumulativeFromProfile = true,
                            RewardCurrency = CurrencyType.Jade,
                            RewardAmount = jadeScaled,
                            BonusCurrency = CurrencyType.TalentScroll,
                            BonusAmount = Math.Min(80, 24 + cycle * 4)
                        };
                    }
                    int blessGoal = 80 + (targetRealm - Realms.Length + 1) * 18;
                    return new QuestDef
                    {
                        Id = id,
                        Title = $"分配经脉赐福 {blessGoal} 点",
                        GoalType = QuestGoalType.AllocateBlessing,
                        TargetValue = blessGoal,
                        CumulativeFromProfile = true,
                        RewardCurrency = CurrencyType.Jade,
                        RewardAmount = jadeScaled,
                        BonusCurrency = CurrencyType.SoulStone,
                        BonusAmount = soulScaled
                    };

                case 3:
                    int rot = cycle % 3;
                    if (rot == 0)
                    {
                        int talGoal = 12 + (cycle / 3) * 6;
                        return new QuestDef
                        {
                            Id = id,
                            Title = $"研习心法 {talGoal} 次",
                            GoalType = QuestGoalType.StudyTalent,
                            TargetValue = talGoal,
                            CumulativeFromProfile = true,
                            RewardCurrency = CurrencyType.TalentScroll,
                            RewardAmount = Math.Min(70, 22 + cycle * 3),
                            BonusCurrency = CurrencyType.SoulStone,
                            BonusAmount = soulScaled
                        };
                    }
                    if (rot == 1)
                    {
                        int cavGoal = 6 + (cycle / 3) * 4;
                        return new QuestDef
                        {
                            Id = id,
                            Title = $"灵脉探矿 {cavGoal} 次",
                            GoalType = QuestGoalType.ExploreCavern,
                            TargetValue = cavGoal,
                            CumulativeFromProfile = true,
                            RewardCurrency = CurrencyType.Jade,
                            RewardAmount = jadeScaled,
                            BonusCurrency = CurrencyType.EnhanceStone,
                            BonusAmount = Math.Min(60, 20 + cycle * 2)
                        };
                    }
                    int runeGoal = 4 + (cycle / 3) * 4;
                    return new QuestDef
                    {
                        Id = id,
                        Title = $"参悟神技 {runeGoal} 次",
                        GoalType = QuestGoalType.UpgradeRuneTotal,
                        TargetValue = runeGoal,
                        CumulativeFromProfile = true,
                        RewardCurrency = CurrencyType.TalentScroll,
                        RewardAmount = Math.Min(70, 24 + cycle * 3),
                        BonusCurrency = CurrencyType.Jade,
                        BonusAmount = jadeScaled
                    };

                default:
                    return new QuestDef
                    {
                        Id = id,
                        Title = $"击败第 {targetStage} 关首领",
                        GoalType = QuestGoalType.ClearStage,
                        TargetValue = targetStage,
                        CumulativeFromProfile = true,
                        RewardCurrency = CurrencyType.Jade,
                        RewardAmount = jadeScaled + 40,
                        BonusCurrency = CurrencyType.SoulStone,
                        BonusAmount = soulScaled
                    };
            }
        }

        /// <summary>
        /// 全系统阶段动态经济缩放系数（单一真源：副本矿脉/妖王悬赏/每日签到/坊市铜钱红晶礼包共用）：
        /// 根治“静态常数奖励在 D3 后贬值 98% 沦为废系统”的结构缺陷，确保 D1~D30 全部 10 大系统始终具备真实经济价值！
        /// Stage 1 = 1.0× | Stage 10 = 3.52× | Stage 20 = 6.32× | Stage 35+ = 10.52×（封顶 13.0×）。
        /// </summary>
        public static float GetStageEconomyScale(int stageIndex)
        {
            int st = Math.Max(1, stageIndex);
            return 1.0f + Math.Min(12.0f, (st - 1) * 0.28f);
        }

        /// <summary>36 级东方武侠长线境界渡劫表（12 大境界 × 初/中/圆满，无断层支撑 D1~D30+ 成长跑道且杜绝 D7 满境）。</summary>
        public static readonly RealmDef[] Realms = BuildRealms();

        static RealmDef[] BuildRealms()
        {
            string[] tiers = { "凡胎", "炼气", "筑基", "金丹", "元婴", "化神", "大乘", "剑仙", "渡劫", "大罗", "鸿蒙", "太初" };
            string[] subs = { "初阶", "中期", "圆满" };
            var arr = new RealmDef[36];
            for (int i = 0; i < 36; i++)
            {
                int major = i / 3;
                int minor = i % 3;
                string hint = "";
                if (i == 3) hint = "破境持续赠 +5 经脉赐福点";
                else if (i == 6) hint = "离线聚灵产率永久 +15%";
                else if (i == 12) hint = "秘境与坊市阶段产率持续跃升";
                else if (i == 18) hint = "特权期间解锁 2.5× 极速档位";
                else if (i == 24) hint = "迈入渡劫飞升 · 长线终极修为";

                // 校准 30 日节奏（严守制作人 55/80/15 红线）：
                // 前 6 阶保 D1 顺滑破境；7~18 阶按 1.56× 稳健拉升使 D7 标准落位 R18~20(≤57%)/肝帝 ≤R24(≤69%)；
                // 19~35 阶平滑至 1.22× 支撑 D14→D30 顺畅推进至 R29~33 且永不卡死 R20！
                int reqStage = i == 0 ? 0
                    : (i <= 3 ? i
                    : (int)Math.Round(3 + (i - 3) * 1.26));

                double base6 = 5500.0 * Math.Pow(1.78, 5);
                double base18 = base6 * Math.Pow(1.61, 12);
                double reqPow = i == 0 ? 0
                    : (i <= 6 ? 5500.0 * Math.Pow(1.78, i - 1)
                    : (i <= 18 ? base6 * Math.Pow(1.61, i - 6)
                    : base18 * Math.Pow(1.18, i - 18)));

                // 乘区倍率：前 12 阶 1.12^i，13 阶起 1.092^(i-12)，35 阶约 29.5×（严防 D30 战力突破 int32 上限）
                double mult = i <= 12
                    ? Math.Pow(1.12, i)
                    : Math.Pow(1.12, 12) * Math.Pow(1.092, i - 12);

                arr[i] = new RealmDef
                {
                    Level = i,
                    Name = $"{tiers[major]}·{subs[minor]}",
                    ReqStage = reqStage,
                    ReqPower = (int)Math.Min(1500000000.0, Math.Round(reqPow)),
                    StatMultiplier = (float)Math.Round(mult, 3),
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

        /// <summary>7 日循环签到奖励表（统一使用魂晶/红晶/强化精铁现行术语，与 500 魂晶基准对齐）。</summary>
        public static readonly (CurrencyType Cur, int Amount, string Label)[] SignInRewards =
        {
            (CurrencyType.SoulStone,     60,  "魂晶 ×60"),
            (CurrencyType.Gold,          600, "铜钱 ×600"),
            (CurrencyType.ArcaneDust,    240, "红晶 ×240"),
            (CurrencyType.Jade,          150, "灵玉 ×150"),
            (CurrencyType.EnhanceStone,  15,  "强化精铁 ×15"),
            (CurrencyType.TalentScroll,  20,  "心法残卷 ×20"),
            (CurrencyType.Jade,          360, "灵玉 ×360")
        };

        /// <summary>纯 IAA 每日观影阶梯宝箱（每日 UTC+8 零点重置，破除 60% 零广告多数并稳步拉升 ARPDAU）。</summary>
        public static readonly (int ReqTodayAds, string Title, CurrencyType Cur1, int Amt1, CurrencyType Cur2, int Amt2)[] DailyAdMilestones =
        {
            (1, "首观破冰礼", CurrencyType.SummonTicket, 1, CurrencyType.SoulStone,    12),
            (3, "三观聚宝礼", CurrencyType.DungeonTicket,1, CurrencyType.Jade,         90),
            (6, "六观宗师礼", CurrencyType.SummonTicket, 2, CurrencyType.EnhanceStone, 14),
            (9, "九观圆满礼", CurrencyType.SummonTicket, 3, CurrencyType.Jade,        240)
        };

        /// <summary>纯 IAA 累计观影终身荣誉（6 档长线视觉大奖 + 真实特权，100% 实装生效、零空壳承诺）。</summary>
        public static readonly (int ReqAds, string Title)[] AdPrivilegeTiers =
        {
            (3,   "赠灵翼【墨羽青翎翼】· 离线扩至12小时"),
            (8,   "赠【宗师传说套装】· 免费洗炼 +1 次/日"),
            (15,  "赠光武【青龙偃月重剑】· 免费参悟 +1 次/日"),
            (30,  "赠圣翼【太古万剑翼】· 离线秘境产出 +20%"),
            (60,  "赠【太古万剑翼】羽魂×20 · 升星战力暴涨"),
            (100, "赠【太古万剑翼】羽魂×40 · 洗炼极品率 +20%")
        };
    }
}
