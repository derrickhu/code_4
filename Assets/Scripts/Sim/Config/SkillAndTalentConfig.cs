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
        public int RecommendedSpec; // 0=狂刃 1=墨风 2=霸体（直观告诉玩家每枚符文最配哪个流派）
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
            "暴击 4 层触发炽刃爆斩 · 专破首领护盾",
            "叠墨焰真伤穿透金身 · 引爆极速回怒",
            "自动凝盾受击强力反伤 · 越残越猛"
        };
        public static readonly string[] SpecCounterTags =
        {
            "克制【狂怒护盾】首领",
            "克制【玄铁金身】首领",
            "克制【嗜血狂攻】首领"
        };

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
