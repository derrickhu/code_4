using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 《墨火问剑》统一数值真源表（对齐《无尽宝藏》×《英雄没有闪》商业 14 日长线刷宝模型）：
    /// 1. 完整 20 级八卦炼魂炉爆率曲线（每行严格和为 100%）+ 防非酋保底；
    /// 2. 指数级关卡/妖王缩放曲线（1.30^n / 1.34^n）+ 双曲线防御减伤公式（防线性减防崩溃）；
    /// 3. 唯一 HeroPower 战力评估入口（BattleSim 与 StatAggregator 共用，0 口径漂移）。
    /// </summary>
    public static class SimBalance
    {
        public static readonly string[] SetPrefixes =
        {
            "青衫", "游侠", "沧澜", "玄竹", "赤焰", "太古"
        };

        public static readonly string[] SlotNames =
        {
            "重剑", "冠笠", "武服", "护肩", "护臂", "快靴", "剑翼",
            "腰带", "玉佩", "扳指", "符箓", "道印"
        };

        public static readonly string[] RarityNames =
        {
            "普通", "精良", "稀有", "史诗", "传说", "神话", "太古"
        };

        public static readonly string[] RarityHex =
        {
            "D8DCE2", // 白
            "4BE06E", // 绿
            "4AA3FF", // 蓝
            "C36BFF", // 紫
            "FF9E2C", // 橙
            "FF4757", // 红
            "FFCC33", // 太古金
        };

        public static readonly float[] RarityStatMult =
        {
            1.00f, 1.30f, 1.72f, 2.32f, 3.20f, 4.45f, 6.20f
        };

        public static readonly int[] SalvageDustByRarity =
        {
            12, 24, 46, 90, 180, 350, 680
        };

        // 战力与属性硬上限（严格区分加区与乘区，杜绝无敌吸血/必暴通胀崩盘）
        public const float MaxCritRate = 0.78f;
        public const float MaxCritMult = 4.20f;
        public const float MaxLifesteal = 0.28f;
        public const float MaxTempLifesteal = 0.42f;
        public const float MaxAttackSpeed = 2.50f;
        public const float MaxSkillDamageBonus = 2.50f;
        public const float MaxBossDamageBonus = 2.00f;
        public const float MaxDefReduction = 0.72f;
        public const float DefCurveK = 160f;

        /// <summary>小怪指数缩放：1.30^(stage-1)，平滑匹配玩家装备+境界+炉阶成长。</summary>
        public static float StageMobScale(int stage) => (float)Math.Pow(1.30, Math.Max(0, stage - 1));

        /// <summary>妖王指数缩放：1.34^(stage-1)，保证 20 管血 Boss 战稳定在 12s~32s 爽快心跳窗口。</summary>
        public static float StageBossScale(int stage) => (float)Math.Pow(1.34, Math.Max(0, stage - 1));

        /// <summary>双曲线防御减伤：DR = def / (def + 160 * stageScale)，平滑递减永不崩坏。</summary>
        public static float CalcDefenseReduction(int defense, int stage)
        {
            float d = Math.Max(0, defense);
            float k = DefCurveK * StageMobScale(stage);
            return Math.Clamp(d / (d + k), 0f, MaxDefReduction);
        }

        /// <summary>
        /// 八卦炼魂炉 1~20 级商业爆率表（列：白/绿/蓝/紫/橙/红/太古，严格每行之和 = 100.0）：
        /// - Lv1~3（前 10 分钟）：白/绿/蓝起步 + 首次紫/橙惊喜钩子；
        /// - Lv4~6（首日）：蓝/紫为主流，稳定冲击传说橙装；
        /// - Lv7~12（D2~D5）：紫/橙为主，逐步解锁神话红装与初见太古；
        /// - Lv13~20（D6~长线）：红/太古毕业与 6 件套词缀洗炼追求。
        /// </summary>
        public static readonly float[,] ForgeDropTable =
        {
            //   白      绿      蓝      紫      橙      红     太古
            { 62.0f,  30.0f,   8.0f,   0.0f,   0.0f,   0.0f,   0.0f }, // Lv1
            { 42.0f,  36.0f,  18.0f,   4.0f,   0.0f,   0.0f,   0.0f }, // Lv2
            { 24.0f,  36.0f,  28.0f,  11.0f,   1.0f,   0.0f,   0.0f }, // Lv3
            { 12.0f,  28.0f,  34.0f,  20.0f,   5.5f,   0.5f,   0.0f }, // Lv4
            {  4.0f,  20.0f,  34.0f,  28.0f,  12.0f,   2.0f,   0.0f }, // Lv5
            {  0.0f,  12.0f,  30.0f,  33.0f,  19.0f,   5.5f,   0.5f }, // Lv6
            {  0.0f,   6.0f,  24.0f,  34.0f,  25.0f,   9.5f,   1.5f }, // Lv7
            {  0.0f,   2.0f,  18.0f,  32.0f,  30.0f,  15.0f,   3.0f }, // Lv8
            {  0.0f,   0.0f,  12.0f,  29.0f,  34.0f,  20.0f,   5.0f }, // Lv9
            {  0.0f,   0.0f,   8.0f,  25.0f,  36.0f,  24.0f,   7.0f }, // Lv10
            {  0.0f,   0.0f,   4.0f,  21.0f,  37.0f,  28.0f,  10.0f }, // Lv11
            {  0.0f,   0.0f,   1.0f,  17.0f,  36.0f,  33.0f,  13.0f }, // Lv12
            {  0.0f,   0.0f,   0.0f,  14.0f,  34.0f,  36.0f,  16.0f }, // Lv13
            {  0.0f,   0.0f,   0.0f,  11.0f,  32.0f,  38.0f,  19.0f }, // Lv14
            {  0.0f,   0.0f,   0.0f,   8.0f,  29.0f,  41.0f,  22.0f }, // Lv15
            {  0.0f,   0.0f,   0.0f,   6.0f,  26.0f,  42.0f,  26.0f }, // Lv16
            {  0.0f,   0.0f,   0.0f,   4.0f,  23.0f,  43.0f,  30.0f }, // Lv17
            {  0.0f,   0.0f,   0.0f,   3.0f,  20.0f,  43.0f,  34.0f }, // Lv18
            {  0.0f,   0.0f,   0.0f,   2.0f,  18.0f,  42.0f,  38.0f }, // Lv19
            {  0.0f,   0.0f,   0.0f,   2.0f,  16.0f,  40.0f,  42.0f }, // Lv20
        };

        public static int ForgeUpgradeCost(int currentLevel)
        {
            if (currentLevel >= 20) return 0;
            int[] baseCosts = { 0, 45, 100, 210, 380, 620, 980, 1480, 2180, 3150 };
            if (currentLevel < baseCosts.Length)
                return baseCosts[Math.Clamp(currentLevel, 1, baseCosts.Length - 1)];
            return (int)Math.Round(3150 * Math.Pow(1.38, currentLevel - 9));
        }

        public static int CalcItemPower(EquipItem item)
        {
            if (item == null) return 0;
            float p = item.Attack * 12f
                    + item.MaxHp * 1.1f
                    + item.Defense * 9f
                    + item.CritRate * 1500f
                    + item.CritDamage * 650f
                    + item.Lifesteal * 1800f
                    + item.AttackSpeed * 950f;
            if (item.Affixes != null)
            {
                for (int i = 0; i < item.Affixes.Count; i++)
                {
                    var af = item.Affixes[i];
                    if (af.Type == AffixType.SkillDamage) p += af.Value * 1100f;
                    else if (af.Type == AffixType.BossDamage) p += af.Value * 800f;
                    else if (af.Type == AffixType.CritRate) p += af.Value * 1500f;
                    else if (af.Type == AffixType.CritDamage) p += af.Value * 650f;
                    else if (af.Type == AffixType.Lifesteal) p += af.Value * 1800f;
                    else if (af.Type == AffixType.AttackSpeed) p += af.Value * 950f;
                }
            }
            return Math.Max(10, (int)Math.Round(p));
        }

        /// <summary>唯一主角综合战力公式（BattleSim 与 StatAggregator 统一复用，0 口径偏差）。</summary>
        public static int CalcHeroPower(HeroStats s)
        {
            if (s == null) return 100;
            double p = s.Attack * 14.0
                     + s.MaxHp * 1.25
                     + s.Defense * 10.0
                     + s.CritRate * 1800.0
                     + s.CritMult * 650.0
                     + s.Lifesteal * 2000.0
                     + s.AttackSpeed * 450.0
                     + s.SkillDamageBonus * 1400.0
                     + s.BossDamageBonus * 900.0;
            return Math.Max(100, (int)Math.Min(int.MaxValue / 2, Math.Round(p)));
        }

        public static int RarityToVisualTier(Rarity r)
        {
            switch (r)
            {
                case Rarity.Common: return 0;
                case Rarity.Uncommon: return 1;
                case Rarity.Rare: return 2;
                case Rarity.Epic: return 3;
                case Rarity.Legendary: return 4;
                default: return 5;
            }
        }

        public static string GetArtKey(EquipSlot slot, int visualTier)
        {
            int t = Math.Clamp(visualTier, 0, 5);
            switch (slot)
            {
                case EquipSlot.Weapon: return $"Equip/wp_t{t}";
                case EquipSlot.Helmet: return t == 0 ? "" : $"Equip/helm_t{t}";
                case EquipSlot.Chest: return $"Equip/chest_t{t}";
                case EquipSlot.Shoulder: return t == 0 ? "" : $"Equip/shld_t{t}";
                case EquipSlot.Gloves: return $"Equip/glv_t{t}";
                case EquipSlot.Boots: return $"Equip/boot_t{t}";
                case EquipSlot.Wing: return t < 4 ? "" : $"Equip/wing_t{t}";
                case EquipSlot.Belt: return "Icons/acc_belt";
                case EquipSlot.Necklace: return "Icons/acc_neck";
                case EquipSlot.Ring: return "Icons/acc_ring";
                case EquipSlot.Earring: return "Icons/acc_ear";
                case EquipSlot.Charm: return "Icons/acc_charm";
                default: return "";
            }
        }
    }
}
