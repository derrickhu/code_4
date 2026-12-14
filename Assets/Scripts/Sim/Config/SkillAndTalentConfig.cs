using System;

namespace ShadowForge.Sim
{
    public enum TalentStatKind
    {
        AttackFlat = 0,
        MaxHpFlat = 1,
        DefenseFlat = 2,
        CritRate = 3,
        CritDamage = 4,
        Lifesteal = 5,
        AttackSpeed = 6,
        SkillDamage = 7,
        BossDamage = 8
    }

    public sealed class TalentNodeDef
    {
        public int SpecIndex;     // 0=狂刃 1=墨风 2=霸体
        public int NodeIndex;     // 0..11
        public string Name;
        public string Desc;
        public int MaxLevel;
        public int ReqPrevNode;   // -1 表示根节点
        public TalentStatKind StatKind;
        public float PerLevelValue;
        public int BaseScrollCost;
        public bool IsKeystone;   // 大节点
    }

    public sealed class SkillRuneDef
    {
        public SkillId Skill;
        public int RuneIndex; // 0..2
        public string Name;
        public string Desc;
        public string VisualTag;    // 直观告诉玩家切符文后战斗画面会怎么变！
        public string TintHex;      // 战斗特效真实变色十六进制
        public int RecommendedSpec; // 0=狂刃 1=墨风 2=霸体（直观告诉玩家每枚符文最配哪个流派）
    }

    /// <summary>15 招可收集主角神技秘籍（对标《无尽宝藏》《英雄没有闪》：独立品阶/体感标签/视觉变身符文/图鉴常驻属性/5槽自由上阵）。</summary>
    public sealed class HeroSkillBookDef
    {
        public int Id;               // 0..14
        public string Name;
        public Rarity Rarity;
        public string IconKey;       // Icons/skill_*
        public string RoleTag;       // 4~5字定位标签（如「天雷·破招」「神话·斩神」）
        public string FeelLine;      // 一句话大白话战斗体感（让玩家看一眼就知道有多爽！）
        public string DetailDesc;    // 详细机制说明
        public string ElementHex;    // 主元素色
        public float Cooldown;
        public float DamageMult;
        public int RecommendedSpec;  // 0=狂刃 1=墨风 2=霸体
        public int MilestoneStage;   // >0 表示通关该关免费额外赠送该秘籍（0表示藏经阁参悟或初始自带）
        public int CodexAtk;         // 拥有即永久生效的基础攻击（随星级大幅成长）
        public int CodexHp;          // 拥有即永久生效的基础气血
        public float CodexSkillDmg;  // 拥有即永久生效的技伤加成
        public SkillRuneDef[] Runes; // 每招专属 3 枚视觉变身符文
    }

    public enum SpiritRole
    {
        Burst = 0,   // 剑气齐射爆发
        Heal = 1,    // 治愈回血+攻速
        Shield = 2   // 金钟护盾+破甲
    }

    public sealed class SpiritDef
    {
        public int Id;
        public string Name;
        public Rarity Rarity;
        public SpiritRole Role;
        public string ColorHex;
        public string SkillName;
        public string SkillDesc;
        public float Cooldown;
        public float PowerMult; // 攻击倍率 / 治疗比例 / 护盾比例
        public int BaseAtk;
        public int BaseHp;
    }

    public sealed class AchievementDef
    {
        public int Id;
        public string Title;
        public string Metric; // kills / salvages / crafts / stage / power
        public int Target;
        public int RewardJade;
    }

    public sealed class SevenDayTaskDef
    {
        public int Day;   // 1..7
        public int Id;
        public string Title;
        public string Metric;
        public int Target;
        public CurrencyType RewardCur;
        public int RewardAmt;
    }

    public sealed class ShopOfferDef
    {
        public int SlotIdx;
        public string Name;
        public CurrencyType CostCur;
        public int CostAmt;
        public CurrencyType RewardCur;
        public int RewardAmt;
        public int DailyLimit;
    }

    /// <summary>Stage 2/3 深度 BD 与局外玩法全配置表：3系心法树、5技×3符文、8水墨剑灵、成就/7日目标、坊市货架。</summary>
    public static class SkillAndTalentConfig
    {
        public static readonly string[] SpecNames = { "狂刃", "墨风", "霸体" };
        public static readonly string[] SpecSubtitles =
        {
            "极暴破甲 · 刀刀烈火",
            "墨焰蚀骨 · 怒气永动",
            "玄甲反震 · 越残越勇"
        };
        public static readonly string[] SpecMechanicTitles =
        {
            "炽刃印记 · 破盾爆斩",
            "墨焰蚀骨 · 真伤引爆",
            "玄甲反震 · 不灭战魂"
        };
        public static readonly string[] SpecMechanicDescs =
        {
            "暴击 4 层炸出炽金爆斩 · 专破首领护盾",
            "叠墨焰真伤穿透金身 · 引爆极速回怒连放",
            "自动凝盾受击强力反伤 · 残血反杀越战越猛"
        };
        public static readonly string[] SpecFeelLines =
        {
            "刀刀红字暴击 → 4 暴击炸穿妖王护盾，秒杀快感拉满！",
            "攻速飞起叠墨焰 → 灼烧穿甲真伤，技能大招连放不停！",
            "硬吃妖王大招不掉血 → 挨打反震弹死 Boss，站撸无敌！"
        };
        public static readonly string[] SpecCounterTags =
        {
            "克制【狂怒护盾】首领",
            "克制【玄铁金身】首领",
            "克制【嗜血狂攻】首领"
        };

        /// <summary>15 招可收集国潮神技全池（5 招首发启蒙 + 10 招稀世秘籍，全部支持自由装配至 5 个战斗槽与实机试招！）。</summary>
        public static readonly HeroSkillBookDef[] HeroSkills = BuildHeroSkills();

        public const int TotalHeroSkills = 15;

        public static HeroSkillBookDef GetHeroSkill(int skillBookId)
        {
            int id = Math.Clamp(skillBookId, 0, HeroSkills.Length - 1);
            return HeroSkills[id];
        }

        public static SkillRuneDef GetHeroSkillRune(int skillBookId, int runeIdx)
        {
            var sk = GetHeroSkill(skillBookId);
            return sk.Runes[Math.Clamp(runeIdx, 0, 2)];
        }

        public static int GetSkillStarUpNeed(int curStar) => Math.Max(6, curStar * 6);

        /// <summary>计算单本神技秘籍的永久图鉴属性（10 招新秘籍 1★ 即永久加战；5 招首发技从 2★ 起享图鉴升星加成，保持前期数值曲线丝滑零通胀！）。</summary>
        public static void CalcHeroSkillCodexBonus(int skillBookId, int star, out int atk, out int hp, out float skillDmg)
        {
            atk = 0; hp = 0; skillDmg = 0f;
            if (star <= 0 || skillBookId < 0 || skillBookId >= HeroSkills.Length) return;
            var def = HeroSkills[skillBookId];
            int clampedStar = Math.Clamp(star, 1, 5);
            if (skillBookId < 5 && clampedStar <= 1) return; // 首发 5 招 1★ 为基础门槛，升至 2★~5★ 起暴涨永久图鉴战力
            float starMult = skillBookId < 5
                ? (clampedStar - 1) * 0.55f
                : (1f + (clampedStar - 1) * 0.48f);
            atk = (int)Math.Round(def.CodexAtk * starMult);
            hp = (int)Math.Round(def.CodexHp * starMult);
            skillDmg = def.CodexSkillDmg * starMult;
        }

        /// <summary>按流派返回推荐的 5 招神技优先级池（供「一键配齐流派神技」自动挑玩家已拥有的最强 5 招）。</summary>
        public static int[] GetRecommendedSkillPriorityForSpec(int specIdx) => Math.Clamp(specIdx, 0, 2) switch
        {
            0 => new[] { 14, 12, 10, 7, 6, 4, 2, 0, 1, 3, 13, 11, 8, 5, 9 }, // 狂刃：诛仙太古剑/修罗分身/天雷/瞬影/炎龙
            1 => new[] { 13, 11, 10, 6, 4, 1, 7, 0, 2, 3, 14, 12, 5, 9, 8 }, // 墨风：焚天陨星/太极剑域/天雷/炎龙/万剑/旋风
            _ => new[] { 14, 11, 9, 8, 5, 3, 2, 1, 0, 4, 13, 10, 12, 6, 7 }, // 霸体：诛仙/太极剑域/青莲阵/噬血刃/寒霜/金钟
        };

        static SkillRuneDef R(int id, int idx, string name, string desc, string visualTag, string tintHex, int recSpec) =>
            new SkillRuneDef { Skill = (SkillId)Math.Clamp(id, 0, 4), RuneIndex = idx, Name = name, Desc = desc, VisualTag = visualTag, TintHex = tintHex, RecommendedSpec = recSpec };

        static HeroSkillBookDef[] BuildHeroSkills()
        {
            return new[]
            {
                // 0..4：经典首发 5 招（随等级/关卡自动解锁，兼容老档与教学节奏）
                new HeroSkillBookDef
                {
                    Id = 0, Name = "破空焰斩", Rarity = Rarity.Rare, IconKey = "Icons/skill_slash",
                    RoleTag = "剑气·高频", FeelLine = "挥出炽焰剑气贯穿前排，短冷却高频补刀",
                    DetailDesc = "朝前方斩出两段推进式烈焰剑气，击退小怪并迅速积累战意怒气。",
                    ElementHex = "FF6E24", Cooldown = 2.8f, DamageMult = 2.55f, RecommendedSpec = 0, MilestoneStage = 0,
                    CodexAtk = 22, CodexHp = 140, CodexSkillDmg = 0.010f,
                    Runes = new[]
                    {
                        R(0, 0, "疾风符", "冷却 -25%", "青岚疾风剑波", "3CE8FF", 2),
                        R(0, 1, "破甲符", "5秒易伤 +25%", "赤金裂甲烈波", "FFB838", 0),
                        R(0, 2, "聚怒符", "额外回怒 +18", "炎阳赤焰怒波", "FF4828", 1),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 1, Name = "墨火旋风", Rarity = Rarity.Rare, IconKey = "Icons/skill_whirlwind",
                    RoleTag = "群攻·旋斩", FeelLine = "原地化身剑刃风暴，6~8 段高速绞杀身边妖潮",
                    DetailDesc = "挥动重剑卷起贴地旋风，连续 6 段切割周围所有敌人，清小怪极快。",
                    ElementHex = "34D8F0", Cooldown = 6.8f, DamageMult = 0.76f, RecommendedSpec = 1, MilestoneStage = 0,
                    CodexAtk = 24, CodexHp = 160, CodexSkillDmg = 0.012f,
                    Runes = new[]
                    {
                        R(1, 0, "墨岚符", "旋风 +2 段斩", "青碧极速风暴", "38F0FF", 1),
                        R(1, 1, "炽焰符", "每段伤 +28%", "熔岩炽焰旋风", "FF6E24", 0),
                        R(1, 2, "噬魂符", "旋风吸血翻倍", "血红噬魂涡流", "FF385C", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 2, Name = "崩山裂地", Rarity = Rarity.Rare, IconKey = "Icons/skill_cleave",
                    RoleTag = "重击·破招", FeelLine = "腾空巨剑砸地引爆岩刺，震飞眩晕打断妖王蓄力",
                    DetailDesc = "跃起猛劈地面引爆三道岩刺，击退并可打断妖王可打断大招。",
                    ElementHex = "FF8C24", Cooldown = 9.8f, DamageMult = 3.35f, RecommendedSpec = 2, MilestoneStage = 0,
                    CodexAtk = 28, CodexHp = 190, CodexSkillDmg = 0.014f,
                    Runes = new[]
                    {
                        R(2, 0, "震岳符", "命中眩晕 2秒", "鎏金震地眩晕波", "FFD84A", 2),
                        R(2, 1, "余震符", "追加二次震波", "紫雷二段裂地", "C46BFF", 1),
                        R(2, 2, "斩妖符", "首领伤 +35%", "赤红熔岩断岳", "FF4228", 0),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 3, Name = "金钟血怒", Rarity = Rarity.Rare, IconKey = "Icons/skill_shield",
                    RoleTag = "护盾·保命", FeelLine = "撑起立体金钟结界硬抗大招，残血救急不暴毙",
                    DetailDesc = "展开 5 层立体护体结界吸收巨量伤害，可切换狂暴或瞬间回血形态。",
                    ElementHex = "FFD84A", Cooldown = 12.2f, DamageMult = 0.35f, RecommendedSpec = 2, MilestoneStage = 0,
                    CodexAtk = 20, CodexHp = 260, CodexSkillDmg = 0.010f,
                    Runes = new[]
                    {
                        R(3, 0, "金钟符", "35% 生命护盾", "鎏金金刚罩", "FFD85E", 1),
                        R(3, 1, "血怒符", "攻速+35% 吸+12%", "赤焰血怒战甲", "FF5A36", 0),
                        R(3, 2, "回春符", "回24%血 +20%盾", "翠玉甘霖护壁", "4BF27C", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 4, Name = "万剑归宗", Rarity = Rarity.Epic, IconKey = "Icons/skill_rain",
                    RoleTag = "全屏·剑雨", FeelLine = "天空展开太极剑阵，万剑倾泻清扫全屏妖群",
                    DetailDesc = "悬空凝聚太极剑阵降下多波青金灵剑，覆盖整个屏幕所有敌群。",
                    ElementHex = "46E6FF", Cooldown = 14.5f, DamageMult = 1.38f, RecommendedSpec = 1, MilestoneStage = 0,
                    CodexAtk = 46, CodexHp = 300, CodexSkillDmg = 0.020f,
                    Runes = new[]
                    {
                        R(4, 0, "万剑符", "4波高频剑雨", "青金极速万剑", "46E8FF", 2),
                        R(4, 1, "诛仙符", "2波极爆 · 王+35%", "赤金诛仙重剑雨", "FFAA32", 0),
                        R(4, 2, "灵脉符", "余技冷却 -45%", "碧玉回流灵剑", "58FF9A", 1),
                    }
                },

                // 5..14：10 招全新可收集神技秘籍（蓝/紫/橙/红四阶完整覆盖，全部独立手绘图标与光学特效！）
                new HeroSkillBookDef
                {
                    Id = 5, Name = "寒霜裂冰斩", Rarity = Rarity.Rare, IconKey = "Icons/skill_frost",
                    RoleTag = "冰控·冻结", FeelLine = "引爆极寒冰晶剑刺，冻结前方妖群稳稳控场",
                    DetailDesc = "释放寒霜新星并拔起玄冰剑刺，造成大范围冰伤并冰冻眩晕 1.5 秒。",
                    ElementHex = "5CE8FF", Cooldown = 7.4f, DamageMult = 3.05f, RecommendedSpec = 2, MilestoneStage = 4,
                    CodexAtk = 32, CodexHp = 240, CodexSkillDmg = 0.015f,
                    Runes = new[]
                    {
                        R(5, 0, "冰封符", "冰冻延长至 2.2秒", "深冰寒霜巨刺", "38D4FF", 2),
                        R(5, 1, "碎冰符", "暴击伤额外 +35%", "晶白爆裂冰棱", "B8F6FF", 0),
                        R(5, 2, "霜甲符", "附赠 18% 冰晶护盾", "碧蓝玄冰战盾", "58FFE0", 1),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 6, Name = "烈焰炎龙波", Rarity = Rarity.Epic, IconKey = "Icons/skill_dragon",
                    RoleTag = "火龙·灼烧", FeelLine = "召唤咆哮火龙直贯全屏，引燃妖群持续烧穿金身",
                    DetailDesc = "斩出一道巨型炽焰龙波横贯战场，命中即叠加 3 层墨焰灼烧真伤。",
                    ElementHex = "FF5E1E", Cooldown = 6.4f, DamageMult = 3.45f, RecommendedSpec = 1, MilestoneStage = 7,
                    CodexAtk = 54, CodexHp = 340, CodexSkillDmg = 0.022f,
                    Runes = new[]
                    {
                        R(6, 0, "焚城符", "额外多叠 3 层灼烧", "赤橙焚天炎龙", "FF6818", 1),
                        R(6, 1, "龙威符", "破首领护盾 ×2.6", "赤金破盾真龙", "FFD238", 0),
                        R(6, 2, "龙息符", "附带 15% 灼伤回血", "绯红涅槃火龙", "FF3848", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 7, Name = "瞬影五连斩", Rarity = Rarity.Epic, IconKey = "Icons/skill_phantom",
                    RoleTag = "高频·必暴", FeelLine = "化作紫影瞬劈 5 段月牙刀光，狂叠暴击印记",
                    DetailDesc = "极速斩出 5 段紫电残影弧光，自带 +25% 暴击率，狂刃流派绝配。",
                    ElementHex = "C268FF", Cooldown = 5.8f, DamageMult = 0.88f, RecommendedSpec = 0, MilestoneStage = 0,
                    CodexAtk = 58, CodexHp = 310, CodexSkillDmg = 0.024f,
                    Runes = new[]
                    {
                        R(7, 0, "断魂符", "本招暴击伤 +45%", "绯紫绝杀剑弧", "FF48B8", 0),
                        R(7, 1, "残影符", "连斩追加至 7 段", "幽紫幻影极速斩", "B86BFF", 1),
                        R(7, 2, "疾影符", "每段回怒 +5 · 吸血翻倍", "青电瞬影刀光", "58E8FF", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 8, Name = "噬血魔刃", Rarity = Rarity.Epic, IconKey = "Icons/skill_blood",
                    RoleTag = "血月·站撸", FeelLine = "巨幅血月十字斩横扫吸血，越残越猛绝不倒下",
                    DetailDesc = "斩出猩红血月十字魔刃，造成高额范围伤害并将 35% 伤害化为自身气血。",
                    ElementHex = "F03248", Cooldown = 8.2f, DamageMult = 3.55f, RecommendedSpec = 2, MilestoneStage = 0,
                    CodexAtk = 52, CodexHp = 420, CodexSkillDmg = 0.020f,
                    Runes = new[]
                    {
                        R(8, 0, "血祭符", "吸血提至 55% · 满血转盾", "深绯血月巨斩", "E82040", 2),
                        R(8, 1, "嗜血符", "5秒攻速 +32%", "赤焰狂暴魔刃", "FF5C28", 0),
                        R(8, 2, "蚀骨符", "挂 5 秒易伤 +25%", "紫红破甲血斩", "D840B8", 1),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 9, Name = "碧玉青莲阵", Rarity = Rarity.Epic, IconKey = "Icons/skill_lotus",
                    RoleTag = "莲阵·回血", FeelLine = "绽放巨幅翠玉圣莲，连跳 4 次回血并震伤周围妖魔",
                    DetailDesc = "在脚下盛开翠玉青莲法阵，连续 4 次大额回复气血并对全场敌群造成灵波伤害。",
                    ElementHex = "3CE898", Cooldown = 11.0f, DamageMult = 1.15f, RecommendedSpec = 2, MilestoneStage = 0,
                    CodexAtk = 44, CodexHp = 460, CodexSkillDmg = 0.020f,
                    Runes = new[]
                    {
                        R(9, 0, "甘霖符", "每次回血 +35%", "翠玉圣光青莲", "46FF9A", 2),
                        R(9, 1, "净世符", "全屏挂 5 秒易伤", "青金净世灵莲", "52F2FF", 1),
                        R(9, 2, "莲华符", "立即叠加 24% 护盾", "鎏金护心莲阵", "FFE066", 0),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 10, Name = "紫霄天雷引", Rarity = Rarity.Legendary, IconKey = "Icons/skill_thunder",
                    RoleTag = "天雷·破招", FeelLine = "连召 5 道九霄紫雷轰劈全场，麻痹打断妖王大招",
                    DetailDesc = "引动九霄天雷连续劈击战场，附带 1.6 秒麻痹眩晕与高额破盾，清群打王全能。",
                    ElementHex = "B86BFF", Cooldown = 9.5f, DamageMult = 1.52f, RecommendedSpec = 0, MilestoneStage = 0,
                    CodexAtk = 115, CodexHp = 680, CodexSkillDmg = 0.036f,
                    Runes = new[]
                    {
                        R(10, 0, "雷链符", "首领破盾 ×3.2 · 伤+30%", "赤金破盾劫雷", "FFCF48", 0),
                        R(10, 1, "雷神符", "全技剩余冷却 -28%", "电青极速奔雷", "46E8FF", 1),
                        R(10, 2, "天罚符", "追加 2 道落雷 · 晕 2.2秒", "紫霄九重天雷", "C468FF", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 11, Name = "太极剑域", Rarity = Rarity.Legendary, IconKey = "Icons/skill_taiji",
                    RoleTag = "领域·增伤", FeelLine = "展开巨幅水墨太极八卦阵，5 波剑罡绞杀并狂涨输出",
                    DetailDesc = "铺开水墨太极剑域持续 5 跳全屏剑气斩击，期间叠加易伤与剑意回复。",
                    ElementHex = "FFE066", Cooldown = 12.2f, DamageMult = 1.32f, RecommendedSpec = 1, MilestoneStage = 0,
                    CodexAtk = 108, CodexHp = 760, CodexSkillDmg = 0.040f,
                    Runes = new[]
                    {
                        R(11, 0, "镇魔符", "域内首领易伤 +30%", "赤金镇魔太极", "FFA630", 0),
                        R(11, 1, "阴阳符", "领域延长至 7 跳", "青金阴阳剑域", "64F0FF", 1),
                        R(11, 2, "无极符", "每跳回血 6% + 护盾", "翠金无极生息阵", "68FF9A", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 12, Name = "修罗分身斩", Rarity = Rarity.Legendary, IconKey = "Icons/skill_clone",
                    RoleTag = "分身·必暴", FeelLine = "唤出墨影剑侠分身双刀十字必暴齐斩，爆发炸屏",
                    DetailDesc = "凝聚墨影分身同步挥出 3 段必暴十字交叉剑罡，无视部分减伤并猛涨剑意。",
                    ElementHex = "FF5442", Cooldown = 10.2f, DamageMult = 1.78f, RecommendedSpec = 0, MilestoneStage = 0,
                    CodexAtk = 124, CodexHp = 640, CodexSkillDmg = 0.038f,
                    Runes = new[]
                    {
                        R(12, 0, "破军符", "无视玄铁金身 · 首领+35%", "赤金双刃绝斩", "FF5228", 0),
                        R(12, 1, "聚气符", "直接回复 +35 剑意", "青紫流光双影", "5CE0FF", 1),
                        R(12, 2, "影舞符", "追加第 4 段高额吸血斩", "暗金修罗影舞", "FFD854", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 13, Name = "焚天陨星坠", Rarity = Rarity.Mythic, IconKey = "Icons/skill_meteor",
                    RoleTag = "神话·灭世", FeelLine = "撕裂苍穹砸落 4 颗焚天巨陨，全屏烈焰毁灭清场",
                    DetailDesc = "神话绝学！从九天召唤 4 颗熔岩巨陨连续轰炸全屏，附带强力眩晕与破盾爆发。",
                    ElementHex = "FF4422", Cooldown = 13.5f, DamageMult = 2.05f, RecommendedSpec = 1, MilestoneStage = 0,
                    CodexAtk = 220, CodexHp = 1350, CodexSkillDmg = 0.060f,
                    Runes = new[]
                    {
                        R(13, 0, "灭世符", "必暴且暴伤 +50%", "炽金灭世火陨", "FF6618", 0),
                        R(13, 1, "天火符", "追加第 5 颗核心巨陨", "熔红连环陨火", "FF2E22", 1),
                        R(13, 2, "星核符", "全屏眩晕 2.4秒 + 25%盾", "紫金星核陨落", "D858FF", 2),
                    }
                },
                new HeroSkillBookDef
                {
                    Id = 14, Name = "诛仙太古剑", Rarity = Rarity.Mythic, IconKey = "Icons/skill_godsword",
                    RoleTag = "神话·斩神", FeelLine = "凝聚巨型太古神剑从天劈落，一剑斩碎妖王金身",
                    DetailDesc = "神话绝学！凝聚百丈太古黄金神剑贯云斩下，直接削减 30% 首领护盾并触发全游戏最高单发斩杀！",
                    ElementHex = "FFD84A", Cooldown = 14.8f, DamageMult = 7.40f, RecommendedSpec = 0, MilestoneStage = 0,
                    CodexAtk = 260, CodexHp = 1420, CodexSkillDmg = 0.068f,
                    Runes = new[]
                    {
                        R(14, 0, "斩仙符", "对首领与精英伤 +60%", "圣金诛仙巨剑", "FFE058", 0),
                        R(14, 1, "剑尊符", "击杀或破盾返还 40% 冷却", "青金剑尊神罚", "52F0FF", 1),
                        R(14, 2, "破界符", "直削 45% 护盾 + 回25%血", "赤金破界圣剑", "FF7832", 2),
                    }
                },
            };
        }

        public static readonly TalentNodeDef[] TalentNodes = BuildTalentNodes();

        public static int GetTalentNodeScrollCost(TalentNodeDef def, int curLv)
        {
            if (def == null) return 999;
            return Math.Max(1, def.BaseScrollCost + curLv * 2);
        }

        static TalentNodeDef[] BuildTalentNodes()
        {
            var list = new TalentNodeDef[36];
            // Spec 0: 狂刃（暴击/暴伤/Boss斩杀）
            string[] n0 = { "锋芒初露", "裂空劲", "致命直觉", "★狂刀奥义", "破军斩", "焚心怒", "百炼刃", "★修罗暴君", "断岳力", "绝命刺", "天煞威", "★剑破苍穹" };
            TalentStatKind[] k0 = { TalentStatKind.AttackFlat, TalentStatKind.CritRate, TalentStatKind.CritDamage, TalentStatKind.SkillDamage, TalentStatKind.AttackFlat, TalentStatKind.BossDamage, TalentStatKind.CritRate, TalentStatKind.CritDamage, TalentStatKind.AttackFlat, TalentStatKind.SkillDamage, TalentStatKind.BossDamage, TalentStatKind.CritDamage };
            float[] v0 = { 28f, 0.015f, 0.08f, 0.12f, 45f, 0.06f, 0.02f, 0.18f, 70f, 0.10f, 0.09f, 0.28f };

            // Spec 1: 墨风（攻速/旋风技能增伤/吸血）
            string[] n1 = { "御风步", "疾风斩", "流云诀", "★墨火旋岚", "灵脉涌", "青岚体", "连环剑", "★风暴主宰", "瞬影袭", "风卷残云", "神行诀", "★无极剑风" };
            TalentStatKind[] k1 = { TalentStatKind.AttackSpeed, TalentStatKind.AttackFlat, TalentStatKind.SkillDamage, TalentStatKind.AttackSpeed, TalentStatKind.Lifesteal, TalentStatKind.CritRate, TalentStatKind.SkillDamage, TalentStatKind.SkillDamage, TalentStatKind.AttackSpeed, TalentStatKind.AttackFlat, TalentStatKind.Lifesteal, TalentStatKind.SkillDamage };
            float[] v1 = { 0.03f, 24f, 0.07f, 0.07f, 0.012f, 0.015f, 0.09f, 0.16f, 0.05f, 62f, 0.02f, 0.24f };

            // Spec 2: 霸体（血量/防御/高吸血心跳血条）
            string[] n2 = { "铁骨功", "玄甲护", "嗜血脉", "★金刚不坏", "磐石志", "回春诀", "镇岳盾", "★不灭战魂", "龙象力", "血海生", "不动明王", "★太古圣体" };
            TalentStatKind[] k2 = { TalentStatKind.MaxHpFlat, TalentStatKind.DefenseFlat, TalentStatKind.Lifesteal, TalentStatKind.MaxHpFlat, TalentStatKind.DefenseFlat, TalentStatKind.Lifesteal, TalentStatKind.AttackFlat, TalentStatKind.Lifesteal, TalentStatKind.MaxHpFlat, TalentStatKind.DefenseFlat, TalentStatKind.BossDamage, TalentStatKind.MaxHpFlat };
            float[] v2 = { 220f, 14f, 0.015f, 520f, 24f, 0.02f, 38f, 0.035f, 680f, 36f, 0.08f, 1100f };

            FillSpec(list, 0, n0, k0, v0);
            FillSpec(list, 1, n1, k1, v1);
            FillSpec(list, 2, n2, k2, v2);
            return list;
        }

        static void FillSpec(TalentNodeDef[] dst, int spec, string[] names, TalentStatKind[] kinds, float[] vals)
        {
            for (int i = 0; i < 12; i++)
            {
                bool key = (i == 3 || i == 7 || i == 11);
                dst[spec * 12 + i] = new TalentNodeDef
                {
                    SpecIndex = spec,
                    NodeIndex = i,
                    Name = names[i],
                    Desc = FormatStatDesc(kinds[i], vals[i]),
                    MaxLevel = key ? 3 : 5,
                    ReqPrevNode = i == 0 ? -1 : i - 1,
                    StatKind = kinds[i],
                    PerLevelValue = vals[i],
                    BaseScrollCost = 2 + i * 2 + (key ? 4 : 0),
                    IsKeystone = key
                };
            }
        }

        static string FormatStatDesc(TalentStatKind k, float v)
        {
            switch (k)
            {
                case TalentStatKind.AttackFlat: return $"攻击 +{v:0}";
                case TalentStatKind.MaxHpFlat: return $"生命 +{v:0}";
                case TalentStatKind.DefenseFlat: return $"防御 +{v:0}";
                case TalentStatKind.CritRate: return $"暴击 +{v * 100f:0.#}%";
                case TalentStatKind.CritDamage: return $"暴伤 +{v * 100f:0}%";
                case TalentStatKind.Lifesteal: return $"吸血 +{v * 100f:0.#}%";
                case TalentStatKind.AttackSpeed: return $"攻速 +{v * 100f:0}%";
                case TalentStatKind.SkillDamage: return $"技能伤 +{v * 100f:0}%";
                default: return $"妖王伤 +{v * 100f:0}%";
            }
        }

        public static readonly SkillRuneDef[] SkillRunes =
        {
            new SkillRuneDef { Skill = SkillId.HeavySlash,  RuneIndex = 0, Name = "疾风符", Desc = "冷却 -25%",         RecommendedSpec = 2 },
            new SkillRuneDef { Skill = SkillId.HeavySlash,  RuneIndex = 1, Name = "破甲符", Desc = "5秒易伤 +25%",      RecommendedSpec = 0 },
            new SkillRuneDef { Skill = SkillId.HeavySlash,  RuneIndex = 2, Name = "聚怒符", Desc = "额外回怒 +18",      RecommendedSpec = 1 },

            new SkillRuneDef { Skill = SkillId.Whirlwind,   RuneIndex = 0, Name = "墨岚符", Desc = "旋风 +2 段斩",      RecommendedSpec = 1 },
            new SkillRuneDef { Skill = SkillId.Whirlwind,   RuneIndex = 1, Name = "炽焰符", Desc = "每段伤 +28%",       RecommendedSpec = 0 },
            new SkillRuneDef { Skill = SkillId.Whirlwind,   RuneIndex = 2, Name = "噬魂符", Desc = "旋风吸血翻倍",      RecommendedSpec = 2 },

            new SkillRuneDef { Skill = SkillId.EarthCleave, RuneIndex = 0, Name = "震岳符", Desc = "命中眩晕 2秒",      RecommendedSpec = 2 },
            new SkillRuneDef { Skill = SkillId.EarthCleave, RuneIndex = 1, Name = "余震符", Desc = "二次震地波",        RecommendedSpec = 1 },
            new SkillRuneDef { Skill = SkillId.EarthCleave, RuneIndex = 2, Name = "斩妖符", Desc = "首领伤 +35%",       RecommendedSpec = 0 },

            new SkillRuneDef { Skill = SkillId.IronShield,  RuneIndex = 0, Name = "金钟符", Desc = "35% 生命护盾",      RecommendedSpec = 1 },
            new SkillRuneDef { Skill = SkillId.IronShield,  RuneIndex = 1, Name = "血怒符", Desc = "速+35% 吸+12%",     RecommendedSpec = 0 },
            new SkillRuneDef { Skill = SkillId.IronShield,  RuneIndex = 2, Name = "回春符", Desc = "回24%血 +20%盾",    RecommendedSpec = 2 },

            new SkillRuneDef { Skill = SkillId.SwordRain,   RuneIndex = 0, Name = "万剑符", Desc = "4波高频剑雨",       RecommendedSpec = 2 },
            new SkillRuneDef { Skill = SkillId.SwordRain,   RuneIndex = 1, Name = "诛仙符", Desc = "2波极爆 · 王+35%",  RecommendedSpec = 0 },
            new SkillRuneDef { Skill = SkillId.SwordRain,   RuneIndex = 2, Name = "灵脉符", Desc = "余技冷却 -45%",     RecommendedSpec = 1 },
        };

        /// <summary>返回指定流派（0狂刃/1墨风/2霸体）的一键推荐 5 技符文组合，供新手指引与流派启用联动复用。</summary>
        public static int[] GetRecommendedRunesForSpec(int specIdx)
        {
            int s = Math.Clamp(specIdx, 0, 2);
            var res = new int[5];
            for (int sk = 0; sk < 5; sk++)
            {
                res[sk] = 0;
                for (int r = 0; r < 3; r++)
                {
                    if (SkillRunes[sk * 3 + r].RecommendedSpec == s) { res[sk] = r; break; }
                }
            }
            return res;
        }

        public static SkillRuneDef GetRune(SkillId skill, int runeIdx)
        {
            int idx = (int)skill * 3 + Math.Clamp(runeIdx, 0, 2);
            return SkillRunes[Math.Clamp(idx, 0, SkillRunes.Length - 1)];
        }

        public static readonly SpiritDef[] Spirits =
        {
            new SpiritDef { Id = 0, Name = "青霜剑灵", Rarity = Rarity.Rare,      Role = SpiritRole.Burst,  ColorHex = "22E2FF", SkillName = "霜刃齐射", SkillDesc = "4.2秒 · 160% 冰剑气", Cooldown = 4.2f, PowerMult = 1.60f, BaseAtk = 32,  BaseHp = 280 },
            new SpiritDef { Id = 1, Name = "玄甲灵龟", Rarity = Rarity.Rare,      Role = SpiritRole.Shield, ColorHex = "5CE698", SkillName = "玄水结界", SkillDesc = "6.5秒 · 14% 生命护盾", Cooldown = 6.5f, PowerMult = 0.14f, BaseAtk = 20,  BaseHp = 480 },
            new SpiritDef { Id = 2, Name = "墨影灵狐", Rarity = Rarity.Epic,      Role = SpiritRole.Burst,  ColorHex = "B96BFF", SkillName = "幽狐三矢", SkillDesc = "3.8秒 · 210% 破甲影刃", Cooldown = 3.8f, PowerMult = 2.10f, BaseAtk = 58,  BaseHp = 420 },
            new SpiritDef { Id = 3, Name = "碧玉青鸾", Rarity = Rarity.Epic,      Role = SpiritRole.Heal,   ColorHex = "32F0A8", SkillName = "青莲甘霖", SkillDesc = "5.5秒 · 回复 15% 生命", Cooldown = 5.5f, PowerMult = 0.15f, BaseAtk = 44,  BaseHp = 560 },
            new SpiritDef { Id = 4, Name = "赤霄火灵", Rarity = Rarity.Legendary, Role = SpiritRole.Burst,  ColorHex = "FF6E24", SkillName = "焚天剑羽", SkillDesc = "3.4秒 · 290% 赤焰剑气", Cooldown = 3.4f, PowerMult = 2.90f, BaseAtk = 110, BaseHp = 780 },
            new SpiritDef { Id = 5, Name = "镇岳金鳌", Rarity = Rarity.Legendary, Role = SpiritRole.Shield, ColorHex = "FFC842", SkillName = "不动金钟", SkillDesc = "5.8秒 · 22% 生命护盾", Cooldown = 5.8f, PowerMult = 0.22f, BaseAtk = 76,  BaseHp = 1120 },
            new SpiritDef { Id = 6, Name = "幽冥玄凤", Rarity = Rarity.Mythic,    Role = SpiritRole.Heal,   ColorHex = "FF4B82", SkillName = "涅槃圣焰", SkillDesc = "4.8秒 · 22% 疗伤+火羽", Cooldown = 4.8f, PowerMult = 0.22f, BaseAtk = 165, BaseHp = 1480 },
            new SpiritDef { Id = 7, Name = "太古剑魂", Rarity = Rarity.Mythic,    Role = SpiritRole.Burst,  ColorHex = "FFD954", SkillName = "诛仙剑意", SkillDesc = "3.0秒 · 420% 太古神剑", Cooldown = 3.0f, PowerMult = 4.20f, BaseAtk = 230, BaseHp = 1600 },
        };

        /// <summary>16 项阶梯式长线成就（贯通 D1~D30 成长全周期，杜绝首日 10 分钟清空）。</summary>
        public static readonly AchievementDef[] Achievements =
        {
            new AchievementDef { Id = 0,  Title = "初试锋芒：累计斩妖 30 只",      Metric = "kills",    Target = 30,        RewardJade = 80 },
            new AchievementDef { Id = 1,  Title = "百妖斩：累计斩妖 300 只",       Metric = "kills",    Target = 300,       RewardJade = 180 },
            new AchievementDef { Id = 2,  Title = "千魔伏诛：累计斩妖 2,000 只",   Metric = "kills",    Target = 2000,      RewardJade = 360 },
            new AchievementDef { Id = 3,  Title = "魂晶施法：累计消耗 100 魂晶", Metric = "soul_spent", Target = 100,   RewardJade = 100 },
            new AchievementDef { Id = 4,  Title = "断舍离：分解装备 80 件",        Metric = "salvages", Target = 80,        RewardJade = 140 },
            new AchievementDef { Id = 5,  Title = "破境先锋：通关第 3 关",         Metric = "stage",    Target = 3,         RewardJade = 160 },
            new AchievementDef { Id = 6,  Title = "十关宗师：通关第 10 关",        Metric = "stage",    Target = 10,        RewardJade = 260 },
            new AchievementDef { Id = 7,  Title = "廿关剑圣：通关第 20 关",        Metric = "stage",    Target = 20,        RewardJade = 420 },
            new AchievementDef { Id = 8,  Title = "卅关无双：通关第 32 关",        Metric = "stage",    Target = 32,        RewardJade = 680 },
            new AchievementDef { Id = 9,  Title = "古树参天：世界之树达到 6 级",   Metric = "forge",    Target = 6,         RewardJade = 220 },
            new AchievementDef { Id = 10, Title = "神木通天：世界之树达到 14 级",  Metric = "forge",    Target = 14,        RewardJade = 520 },
            new AchievementDef { Id = 11, Title = "名震江湖：战力达到 50 万",      Metric = "power",    Target = 500000,    RewardJade = 240 },
            new AchievementDef { Id = 12, Title = "武林至尊：战力达到 1,000 万",   Metric = "power",    Target = 10000000,  RewardJade = 450 },
            new AchievementDef { Id = 13, Title = "万古剑帝：战力达到 1 亿",       Metric = "power",    Target = 100000000, RewardJade = 800 },
            new AchievementDef { Id = 14, Title = "群灵共鸣：拥有 5 只水墨剑灵",   Metric = "spirit",   Target = 5,         RewardJade = 360 },
            new AchievementDef { Id = 15, Title = "万妖图录：解锁 18 席妖魔图鉴",  Metric = "bestiary", Target = 18,        RewardJade = 500 },
        };

        /// <summary>真 7 日侠客行（14 项每日 2 目标，严格对齐真实 D1~D7 成长曲线，建立强劲 7 日回流拉力）。</summary>
        public static readonly SevenDayTaskDef[] SevenDayTasks =
        {
            new SevenDayTaskDef { Day = 1, Id = 0,  Title = "第1日 · 击杀 20 只妖魔",       Metric = "kills",  Target = 20,       RewardCur = CurrencyType.SoulStone,     RewardAmt = 60 },
            new SevenDayTaskDef { Day = 1, Id = 1,  Title = "第1日 · 世界之树达到 2 级",    Metric = "forge",  Target = 2,        RewardCur = CurrencyType.Jade,          RewardAmt = 120 },
            new SevenDayTaskDef { Day = 2, Id = 2,  Title = "第2日 · 通关第 4 关",          Metric = "stage",  Target = 4,        RewardCur = CurrencyType.SummonTicket,  RewardAmt = 3 },
            new SevenDayTaskDef { Day = 2, Id = 3,  Title = "第2日 · 强化装备槽 12 次",     Metric = "enh",    Target = 12,       RewardCur = CurrencyType.EnhanceStone,  RewardAmt = 18 },
            new SevenDayTaskDef { Day = 3, Id = 4,  Title = "第3日 · 世界之树达到 4 级",    Metric = "forge",  Target = 4,        RewardCur = CurrencyType.SpeedupTicket, RewardAmt = 4 },
            new SevenDayTaskDef { Day = 3, Id = 5,  Title = "第3日 · 拥有 3 只水墨剑灵",    Metric = "spirit", Target = 3,        RewardCur = CurrencyType.Jade,          RewardAmt = 240 },
            new SevenDayTaskDef { Day = 4, Id = 6,  Title = "第4日 · 通关第 10 关",         Metric = "stage",  Target = 10,       RewardCur = CurrencyType.TalentScroll,  RewardAmt = 35 },
            new SevenDayTaskDef { Day = 4, Id = 7,  Title = "第4日 · 境界达到筑基圆满",     Metric = "realm",  Target = 8,        RewardCur = CurrencyType.Jade,          RewardAmt = 300 },
            new SevenDayTaskDef { Day = 5, Id = 8,  Title = "第5日 · 世界之树达到 7 级",    Metric = "forge",  Target = 7,        RewardCur = CurrencyType.DungeonTicket, RewardAmt = 3 },
            new SevenDayTaskDef { Day = 5, Id = 9,  Title = "第5日 · 强化装备槽 36 次",     Metric = "enh",    Target = 36,       RewardCur = CurrencyType.EnhanceStone,  RewardAmt = 30 },
            new SevenDayTaskDef { Day = 6, Id = 10, Title = "第6日 · 通关第 16 关",         Metric = "stage",  Target = 16,       RewardCur = CurrencyType.SummonTicket,  RewardAmt = 5 },
            new SevenDayTaskDef { Day = 6, Id = 11, Title = "第6日 · 战力突破 500 万",      Metric = "power",  Target = 5000000,  RewardCur = CurrencyType.Jade,          RewardAmt = 450 },
            new SevenDayTaskDef { Day = 7, Id = 12, Title = "第7日 · 通关第 22 关",         Metric = "stage",  Target = 22,       RewardCur = CurrencyType.SummonTicket,  RewardAmt = 8 },
            new SevenDayTaskDef { Day = 7, Id = 13, Title = "第7日 · 战力突破 2,000 万",    Metric = "power",  Target = 20000000, RewardCur = CurrencyType.Jade,          RewardAmt = 800 },
        };

        public static readonly ShopOfferDef[] DailyShopOffers =
        {
            new ShopOfferDef { SlotIdx = 0, Name = "魂晶袋 ×30",     CostCur = CurrencyType.Gold, CostAmt = 260, RewardCur = CurrencyType.SoulStone,     RewardAmt = 30,  DailyLimit = 3 },
            new ShopOfferDef { SlotIdx = 1, Name = "强化精铁 ×6",    CostCur = CurrencyType.Gold, CostAmt = 340, RewardCur = CurrencyType.EnhanceStone,  RewardAmt = 6,   DailyLimit = 3 },
            new ShopOfferDef { SlotIdx = 2, Name = "心法残卷 ×8",    CostCur = CurrencyType.Gold, CostAmt = 380, RewardCur = CurrencyType.TalentScroll,  RewardAmt = 8,   DailyLimit = 3 },
            new ShopOfferDef { SlotIdx = 3, Name = "红晶宝箱 ×260",  CostCur = CurrencyType.Jade, CostAmt = 45,  RewardCur = CurrencyType.ArcaneDust,    RewardAmt = 260, DailyLimit = 3 },
            new ShopOfferDef { SlotIdx = 4, Name = "加速符 ×3",      CostCur = CurrencyType.Jade, CostAmt = 40,  RewardCur = CurrencyType.SpeedupTicket, RewardAmt = 3,   DailyLimit = 3 },
            new ShopOfferDef { SlotIdx = 5, Name = "秘境令 ×2",      CostCur = CurrencyType.Jade, CostAmt = 60,  RewardCur = CurrencyType.DungeonTicket, RewardAmt = 2,   DailyLimit = 2 },
        };
    }
}
