using System;

namespace ShadowForge.Sim
{
    /// <summary>太古神兵专属秘技词条（紫金太古装必带 1 条，同类取最高不无限叠乘）。</summary>
    public enum AncientPerkId
    {
        None = 0,
        GodSlayer = 1,    // 【斩神】首领伤害 +28%
        InkFlow = 2,      // 【墨韵】技能伤害 +22%
        SwiftEdge = 3,    // 【疾影】攻速 +14% · 攻击 +8%
        ImmortalBell = 4, // 【不灭】气血 +22% · 防御 +18%
        ChainArt = 5,     // 【连诀】暴击 +6% · 技伤 +18%
        SoulLeech = 6     // 【噬灵】吸血 +4% · 暴伤 +26%
    }

    public sealed class AncientPerkDef
    {
        public AncientPerkId Id;
        public string Name;
        public string ShortDesc;
    }

    public sealed class WingDef
    {
        public int Id;
        public string Name;
        public Rarity Rarity;
        public int VisualTier;
        public string ArtKey;
        public string ShortTag;
        public string AcquireHint;
        public float BaseAtkPct;
        public float BaseHpPct;
        public float StarAtkStep;
        public float StarHpStep;
        public float CritBonus;
        public float CritDmgBonus;
        public float BossDmgBonus;
        public float SkillDmgBonus;
    }

    public sealed class LimitedCosmeticDef
    {
        public int Id;
        public EquipSlot Slot;
        public string Name;
        public Rarity Rarity;
        public string ArtKey;
        public string ShortTag;
        public string AcquireHint;
        public float AtkPct;
        public float HpPct;
        public float CritDmgBonus;
    }

    /// <summary>
    /// 四层金字塔装备体系 × 独立灵翼背饰与活动限定神兵只读配置真源（docs/16 方案落地）：
    /// - 装备 4 大档次：凡品主装(白/绿/蓝) → 宗师套装(紫/橙) → 神话神兵(红) → 太古秘宝(紫金·自带太古秘技)；
    /// - 独立灵翼系统（移出普通掉落池）：拥有即永久全局叠加属性 + 羽魂升星(1★→5★) + 0 耗自由幻化；
    /// - 词缀 4 档极品评级：良 / 优 / 极 / 满(金)。
    /// </summary>
    public static class WingAndCosmeticConfig
    {
        public static readonly WingDef[] Wings =
        {
            new WingDef
            {
                Id = 0,
                Name = "墨羽青翎翼",
                Rarity = Rarity.Rare,
                VisualTier = 1,
                ArtKey = "Equip/wing_t1",
                ShortTag = "入门灵翼",
                AcquireHint = "累计观影 3 次 或 登录第 3 天免费领",
                BaseAtkPct = 0.05f,
                BaseHpPct = 0.05f,
                StarAtkStep = 0.025f,
                StarHpStep = 0.025f,
                CritBonus = 0.01f,
                CritDmgBonus = 0f,
                BossDmgBonus = 0f,
                SkillDmgBonus = 0.03f
            },
            new WingDef
            {
                Id = 1,
                Name = "赤焰焚天翼",
                Rarity = Rarity.Legendary,
                VisualTier = 4,
                ArtKey = "Equip/wing_t4",
                ShortTag = "战令仙翼",
                AcquireHint = "14日墨韵战令 Lv.14 尊享线终极大奖",
                BaseAtkPct = 0.12f,
                BaseHpPct = 0.10f,
                StarAtkStep = 0.030f,
                StarHpStep = 0.025f,
                CritBonus = 0.02f,
                CritDmgBonus = 0.20f,
                BossDmgBonus = 0f,
                SkillDmgBonus = 0.08f
            },
            new WingDef
            {
                Id = 2,
                Name = "太古万剑翼",
                Rarity = Rarity.Mythic,
                VisualTier = 5,
                ArtKey = "Equip/wing_t5",
                ShortTag = "荣誉圣翼",
                AcquireHint = "终身累计观影 30 次直领（60/100次赠升星羽魂）",
                BaseAtkPct = 0.18f,
                BaseHpPct = 0.15f,
                StarAtkStep = 0.040f,
                StarHpStep = 0.035f,
                CritBonus = 0.05f,
                CritDmgBonus = 0.15f,
                BossDmgBonus = 0.18f,
                SkillDmgBonus = 0.10f
            }
        };

        public static readonly LimitedCosmeticDef[] LimitedCosmetics =
        {
            new LimitedCosmeticDef
            {
                Id = 0,
                Slot = EquipSlot.Weapon,
                Name = "青龙偃月重剑",
                Rarity = Rarity.Legendary,
                ArtKey = "Equip/wp_limited_dragon",
                ShortTag = "限定光武",
                AcquireHint = "终身累计观影 15 次直领（拥有即永久加攻）",
                AtkPct = 0.08f,
                HpPct = 0.06f,
                CritDmgBonus = 0.12f
            }
        };

        public static readonly AncientPerkDef[] AncientPerks =
        {
            new AncientPerkDef { Id = AncientPerkId.None,         Name = "",     ShortDesc = "" },
            new AncientPerkDef { Id = AncientPerkId.GodSlayer,    Name = "斩神", ShortDesc = "首领伤 +28%" },
            new AncientPerkDef { Id = AncientPerkId.InkFlow,      Name = "墨韵", ShortDesc = "技伤 +22%" },
            new AncientPerkDef { Id = AncientPerkId.SwiftEdge,    Name = "疾影", ShortDesc = "攻速+14% 攻+8%" },
            new AncientPerkDef { Id = AncientPerkId.ImmortalBell, Name = "不灭", ShortDesc = "血+22% 防+18%" },
            new AncientPerkDef { Id = AncientPerkId.ChainArt,     Name = "连诀", ShortDesc = "暴+6% 技伤+18%" },
            new AncientPerkDef { Id = AncientPerkId.SoulLeech,    Name = "噬灵", ShortDesc = "吸+4% 暴伤+26%" }
        };

        public static WingDef GetWing(int wingId)
        {
            if (wingId < 0 || wingId >= Wings.Length) return Wings[0];
            return Wings[wingId];
        }

        public static LimitedCosmeticDef GetLimitedCosmetic(int id)
        {
            if (id < 0 || id >= LimitedCosmetics.Length) return LimitedCosmetics[0];
            return LimitedCosmetics[id];
        }

        public static AncientPerkDef GetAncientPerk(int perkId)
        {
            if (perkId <= 0 || perkId >= AncientPerks.Length) return AncientPerks[0];
            return AncientPerks[perkId];
        }

        public static int GetWingStarUpNeed(int curStar) => Math.Max(10, curStar * 10);

        public static void CalcSingleWingBonus(
            int wingId, int star,
            out float atkPct, out float hpPct,
            out float crit, out float critDmg,
            out float bossDmg, out float skillDmg)
        {
            atkPct = hpPct = crit = critDmg = bossDmg = skillDmg = 0f;
            if (star <= 0 || wingId < 0 || wingId >= Wings.Length) return;
            var w = Wings[wingId];
            int st = Math.Clamp(star, 1, 5);
            int extra = st - 1;
            atkPct = w.BaseAtkPct + extra * w.StarAtkStep;
            hpPct = w.BaseHpPct + extra * w.StarHpStep;
            crit = w.CritBonus * (1f + extra * 0.25f);
            critDmg = w.CritDmgBonus * (1f + extra * 0.25f);
            bossDmg = w.BossDmgBonus * (1f + extra * 0.25f);
            skillDmg = w.SkillDmgBonus * (1f + extra * 0.25f);
        }

        /// <summary>返回装备大档次标签（第一层凡品主装 / 第二层宗师套装 / 第三层神话神兵 / 第四层太古秘宝）。</summary>
        public static string GetEquipTierBadge(Rarity r) => r switch
        {
            Rarity.Common => "凡品",
            Rarity.Uncommon => "凡品",
            Rarity.Rare => "名器",
            Rarity.Epic => "宗师套",
            Rarity.Legendary => "宗师套",
            Rarity.Mythic => "神话",
            _ => "太古秘宝"
        };

        /// <summary>返回词缀的 4 档极品评级（0良 / 1优 / 2极 / 3满），与词缀 Roll 区间（0.90x~1.22x）严格对齐。</summary>
        public static int EvaluateAffixGrade(Rarity rarity, EquipAffix af)
        {
            float baseRef = af.Type switch
            {
                AffixType.CritRate => 0.016f + (int)rarity * 0.006f,
                AffixType.CritDamage => 0.07f + (int)rarity * 0.026f,
                AffixType.Lifesteal => 0.011f + (int)rarity * 0.004f,
                AffixType.AttackSpeed => 0.024f + (int)rarity * 0.0085f,
                AffixType.SkillDamage => 0.055f + (int)rarity * 0.0215f,
                _ => 0.075f + (int)rarity * 0.026f
            };
            float ratio = baseRef > 0.0001f ? af.Value / baseRef : 1f;
            if (ratio >= 1.24f) return 3; // 满
            if (ratio >= 1.08f) return 2; // 极
            if (ratio >= 0.94f) return 1; // 优
            return 0;                     // 良
        }

        public static string GetAffixGradeLabel(int grade) => grade switch
        {
            3 => "满",
            2 => "极",
            1 => "优",
            _ => "良"
        };

        public static string GetAffixGradeHex(int grade) => grade switch
        {
            3 => "B85A00", // 鎏金满条
            2 => "7C2AB8", // 史诗极品
            1 => "1E64A8", // 精良优品
            _ => "5C5248"  // 普通良品
        };
    }
}
