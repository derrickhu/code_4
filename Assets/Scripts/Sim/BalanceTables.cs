using System;

namespace ShadowForge.Sim
{
    /// <summary>第一期核心 Demo 平衡数值与名称、品阶、熔炉爆率配置。</summary>
    public static class SimBalance
    {
        public static readonly string[] SetPrefixes =
        {
            "流浪", "幽林", "圣殿", "骸骨", "熔岩", "虚空"
        };

        public static readonly string[] SlotNames =
        {
            "巨剑", "战盔", "胸甲", "肩甲", "护腕", "战靴", "神翼",
            "战带", "项链", "指环", "耳坠", "圣符"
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
            1.00f, 1.32f, 1.78f, 2.45f, 3.45f, 4.90f, 6.80f
        };

        public static readonly int[] SalvageDustByRarity =
        {
            12, 24, 48, 95, 190, 380, 720
        };

        /// <summary>祝福熔炉 1~10 级爆率表（列：白/绿/蓝/紫/橙/红/太古，和为 100）。
        /// 专门调快 Demo 节奏，让玩家 3~5 分钟自然刷到 T4 熔岩与 T5 虚空神装。</summary>
        public static readonly float[,] ForgeDropTable =
        {
            //  白     绿     蓝     紫     橙     红    太古
            { 52f,  34f,  12f,   2f,   0f,   0f,   0f }, // Lv1
            { 32f,  38f,  22f,   7f,   1f,   0f,   0f }, // Lv2
            { 16f,  32f,  30f,  16f,   5f,   1f,   0f }, // Lv3
            {  6f,  22f,  32f,  25f,  12f,   3f,   0f }, // Lv4
            {  0f,  12f,  26f,  32f,  20f,   8f,   2f }, // Lv5
            {  0f,   5f,  18f,  30f,  28f,  14f,   5f }, // Lv6
            {  0f,   0f,  10f,  24f,  34f,  22f,  10f }, // Lv7
            {  0f,   0f,   4f,  18f,  34f,  28f,  16f }, // Lv8
            {  0f,   0f,   0f,  12f,  30f,  34f,  24f }, // Lv9
            {  0f,   0f,   0f,   6f,  24f,  38f,  32f }, // Lv10
        };

        public static int ForgeUpgradeCost(int currentLevel)
        {
            if (currentLevel >= 10) return 0;
            int[] costs = { 0, 50, 110, 200, 340, 520, 780, 1150, 1650, 2400 };
            return costs[Math.Clamp(currentLevel, 1, costs.Length - 1)];
        }

        public static int CalcItemPower(EquipItem item)
        {
            if (item == null) return 0;
            float p = item.Attack * 12f
                    + item.MaxHp * 1.1f
                    + item.Defense * 9f
                    + item.CritRate * 1400f
                    + item.CritDamage * 650f
                    + item.Lifesteal * 1600f
                    + item.AttackSpeed * 900f;
            return Math.Max(10, (int)Math.Round(p));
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
                default: return 5; // Mythic & Ancient -> T5 虚空神话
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
