using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>12 个装备槽位：前 7 个为实时可视换装部位，后 5 个为纯数值饰品槽。</summary>
    public enum EquipSlot
    {
        Weapon = 0,     // 武器（最大视觉重心）
        Helmet = 1,     // 头盔
        Chest = 2,      // 胸甲
        Shoulder = 3,   // 肩甲
        Gloves = 4,     // 护腕/手甲
        Boots = 5,      // 战靴
        Wing = 6,       // 光翼（高阶视觉高潮）
        Belt = 7,       // 腰带（饰品）
        Necklace = 8,   // 项链（饰品）
        Ring = 9,       // 戒指（饰品）
        Earring = 10,   // 耳环（饰品）
        Charm = 11,     // 护符（饰品）
    }

    /// <summary>7 阶装备品级（严格对齐暗黑刷宝与视频色彩阶梯）。</summary>
    public enum Rarity
    {
        Common = 0,     // 普通 · 白
        Uncommon = 1,   // 精良 · 绿
        Rare = 2,       // 稀有 · 蓝
        Epic = 3,       // 史诗 · 紫
        Legendary = 4,  // 传说 · 橙
        Mythic = 5,     // 神话 · 红
        Ancient = 6,    // 太古虚空 · 紫金
    }

    [Serializable]
    public sealed class EquipItem
    {
        public int Id;
        public EquipSlot Slot;
        public Rarity Rarity;
        public int Level;
        /// <summary>外观套装阶梯 0..5（对应 T0 流浪新兵 → T5 虚空神话）。</summary>
        public int VisualTier;
        public string Name;
        public string ArtKey;

        public int Attack;
        public int MaxHp;
        public int Defense;
        public float CritRate;      // 0..1
        public float CritDamage;    // 额外暴击倍率（基础 1.6 + CritDamage）
        public float Lifesteal;     // 0..1
        public float AttackSpeed;   // 额外攻速加成
        public EquipSetId SetId;    // 紫装起归属流派套装
        public int AncientPerkId;   // 太古紫金装必带 1 条【太古秘技词条】（1..6，0表示无）
        public List<EquipAffix> Affixes = new List<EquipAffix>();

        public int Power => SimBalance.CalcItemPower(this);

        public bool IsVisualSlot => (int)Slot <= (int)EquipSlot.Wing;
    }

    public sealed class HeroStats
    {
        public int MaxHp;
        public int Attack;
        public int Defense;
        public float CritRate;
        public float CritMult;
        public float Lifesteal;
        public float AttackSpeed;
        public float SkillDamageBonus;
        public float BossDamageBonus;
        public int TotalPower;
    }

    public enum SkillId
    {
        HeavySlash = 0,  // 破空焰斩（低怒高频剑气波）
        Whirlwind = 1,   // 墨火旋风（多段清屏吸血神技）
        EarthCleave = 2, // 崩山裂地（跃起砸地重击+眩晕）
        IronShield = 3,  // 金钟血怒（护盾/狂暴攻速吸血/反震）
        SwordRain = 4    // 万剑归宗（满怒终极全屏剑雨）
    }

    public sealed class SkillSlotState
    {
        public SkillId Id;          // 槽位索引 0..4（固定 5 个主动技能槽）
        public int SkillBookId;     // 当前槽位装配的神技秘籍 ID（0..14，支持 15 招自由切换！）
        public string Name;
        public string IconKey;
        public Rarity Rarity = Rarity.Rare;
        public string RoleTag = "";
        public string FeelSummary = "";
        public string ElementHex = "FF7A38";
        public float Cooldown;
        public float CooldownLeft;
        public float RageCost;
        public bool Unlocked;
        public float DamageMult;
        public int Level = 1;
        public int Star = 1;        // 1..5 星（藏经阁重复秘籍自动升星，大幅提威能与永久图鉴属性！）
        public int RuneIndex = 0;   // 0 / 1 / 2 对应 3 选 1 视觉变身符文
    }
}
