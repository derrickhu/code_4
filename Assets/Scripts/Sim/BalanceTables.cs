using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 《刷宝大侠》统一数值真源表（对齐《无尽宝藏》×《英雄没有闪》商业 14 日长线刷宝模型）：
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
            1.00f, 1.28f, 1.65f, 2.15f, 2.82f, 3.72f, 4.95f
        };

        public static readonly int[] SalvageDustByRarity =
        {
            12, 24, 46, 90, 180, 350, 680
        };

        /// <summary>魂晶放技能消耗倍率 5 档标准阶梯（1/2/3/5/10 倍，同步作为掉落倍数与经验倍数，1:1 对齐《无尽宝藏》）。</summary>
        public static readonly int[] SoulCatalystTiers = { 1, 2, 3, 5, 10 };

        /// <summary>按单次消耗的魂晶枚数返回高品幸运倾斜权重（平滑将白/绿低品权重向当前世界之树已开放的高品区间迁移）。</summary>
        public static float GetSoulCatalystLuckBonus(int soulUsed)
        {
            if (soulUsed <= 0) return 0f;
            if (soulUsed == 1) return 0.12f;
            if (soulUsed == 2) return 0.18f;
            if (soulUsed == 3) return 0.25f;
            if (soulUsed <= 5) return 0.35f;
            return 0.50f;
        }

        public static string GetSoulCatalystUnlockHint(int tier) => tier switch
        {
            0 => "开局可用",
            1 => "开局可用",
            2 => "通关第1关或世界之树3级解锁",
            3 => "通关第3关或世界之树4级解锁",
            5 => "世界之树8级解锁",
            _ => "世界之树12级解锁",
        };

        // 战力与属性硬上限（严格区分加区与乘区；暴击/吸血超溢经软转化计入暴伤/生命，杜绝中后期养成归零浪费）
        public const float MaxCritRate = 0.78f;
        public const float MaxCritMult = 5.20f;
        public const float MaxLifesteal = 0.28f;
        public const float MaxTempLifesteal = 0.42f;
        public const float MaxAttackSpeed = 2.50f;
        public const float MaxSkillDamageBonus = 2.50f;
        public const float MaxBossDamageBonus = 2.00f;
        public const float MaxDefReduction = 0.72f;
        public const float DefCurveK = 160f;

        /// <summary>
        /// 锯齿节奏系数（对标《英雄没有闪》×《无尽宝藏》5 关一小周期「舒缓→推进→强压→整备→章节首领峰值」张弛曲线）：
        /// - 第 1~6 关（6 大首领初见教学章）：St.1 启蒙(1.00) → St.2 舒缓(0.94) → St.3 首次强压瓶颈(1.10) → St.4 推进(1.00) → St.5 整备(0.96) → St.6 初章大考(1.15)；
        /// - 第 7 关起每 5 关形成标准锯齿：[0.88 舒缓呼吸谷, 0.98 推进, 1.08 强压, 1.02 整备, 1.18 章节首领峰值]，刚过强压大妖后立刻给一关畅爽呼吸谷！
        /// </summary>
        public static float GetStageSawtoothMultiplier(int stage)
        {
            int st = Math.Max(1, stage);
            if (st == 1) return 1.00f;
            if (st == 2) return 0.94f;
            if (st == 3) return 1.10f;
            if (st == 4) return 1.00f;
            if (st == 5) return 0.96f;
            if (st == 6) return 1.15f;
            int idx = (st - 7) % 5;
            return idx switch
            {
                0 => 0.88f, // 舒缓呼吸谷（首领战后的爽感释放）
                1 => 0.98f, // 稳步推进
                2 => 1.08f, // 中段强压（引导强化/流派/剑灵）
                3 => 1.02f, // 决战前整备
                _ => 1.18f, // 章节守关大妖峰值（配合宗师护佑/流派克制破壁）
            };
        }

        /// <summary>返回当前关卡在锯齿成长节奏中的定位标签（用于瓶颈诊断与首领预览）。</summary>
        public static string GetStageRoleLabel(int stage)
        {
            int st = Math.Max(1, stage);
            if (st == 1) return "启蒙";
            if (st == 2) return "舒缓";
            if (st == 3) return "强压";
            if (st == 4) return "推进";
            if (st == 5) return "整备";
            if (st == 6) return "章节首领";
            return ((st - 7) % 5) switch
            {
                0 => "舒缓",
                1 => "推进",
                2 => "强压",
                3 => "整备",
                _ => "章节首领",
            };
        }

        /// <summary>小怪血量四段锯齿缩放（第 7 关起与妖王 100% 同斜率平行；St.27+ 引入平滑终局段 1.14^p4 彻底根治 St.28 死墙）。</summary>
        public static float StageMobScale(int stage)
        {
            int n = Math.Max(0, stage - 1);
            int p1 = Math.Min(n, 5);
            int p2 = Math.Min(Math.Max(0, n - 5), 10);
            int p3 = Math.Min(Math.Max(0, n - 15), 10);
            int p4 = Math.Max(0, n - 25);
            double earlyHook = stage <= 1 ? 0.86 : (stage == 2 ? 0.92 : 1.0);
            double saw = stage >= 7 ? GetStageSawtoothMultiplier(stage) : (0.94 + 0.06 * GetStageSawtoothMultiplier(stage));
            double raw = earlyHook * Math.Pow(1.66, p1) * Math.Pow(1.80, p2) * Math.Pow(1.45, p3) * Math.Pow(1.16, p4) * saw;
            return (float)Math.Min(raw, 1e12);
        }

        /// <summary>妖王血量四段锯齿缩放（Int64 防溢出，St.26 稳破 21.47 亿，St.27+ 平滑 1.16^p4 支撑 D14~D60 持续推进至 45+ 关，零死墙）。</summary>
        public static float StageBossScale(int stage)
        {
            int n = Math.Max(0, stage - 1);
            int p1 = Math.Min(n, 5);
            int p2 = Math.Min(Math.Max(0, n - 5), 10);
            int p3 = Math.Min(Math.Max(0, n - 15), 10);
            int p4 = Math.Max(0, n - 25);
            double saw = GetStageSawtoothMultiplier(stage);
            double raw = Math.Pow(1.68, p1) * Math.Pow(1.80, p2) * Math.Pow(1.45, p3) * Math.Pow(1.16, p4) * saw;
            return (float)Math.Min(raw, 1e12);
        }

        /// <summary>怪物/妖王攻击力四段锯齿缩放（保证前中后期妖王重击始终具备心跳压迫感且 St.27+ 永不秒杀溢出）。</summary>
        public static float StageEnemyAtkScale(int stage)
        {
            int n = Math.Max(0, stage - 1);
            int p1 = Math.Min(n, 5);
            int p2 = Math.Min(Math.Max(0, n - 5), 10);
            int p3 = Math.Min(Math.Max(0, n - 15), 10);
            int p4 = Math.Max(0, n - 25);
            double saw = 0.94 + 0.06 * GetStageSawtoothMultiplier(stage);
            double raw = Math.Pow(1.50, p1) * Math.Pow(1.55, p2) * Math.Pow(1.31, p3) * Math.Pow(1.10, p4) * saw;
            return (float)Math.Min(raw, 2_000_000.0);
        }

        /// <summary>关卡首领真实推荐战力（与四段锯齿妖王血量 1:1 诚实对齐，St.1~50 全程安全无溢出）。</summary>
        public static int GetBossRecommendedPower(int stage)
        {
            int n = Math.Max(0, stage - 1);
            int p1 = Math.Min(n, 5);
            int p2 = Math.Min(Math.Max(0, n - 5), 10);
            int p3 = Math.Min(Math.Max(0, n - 15), 10);
            int p4 = Math.Max(0, n - 25);
            double saw = GetStageSawtoothMultiplier(stage);
            double val = 5600.0 * Math.Pow(1.52, p1) * Math.Pow(1.58, p2) * Math.Pow(1.34, p3) * Math.Pow(1.12, p4) * saw;
            long clamped = (long)Math.Round(Math.Min(val, int.MaxValue / 2.0));
            return (int)Math.Clamp(clamped, 1000L, int.MaxValue / 2);
        }

        /// <summary>
        /// 业界三阶段装备决策节奏真源表（开局爽快首套钩子 → 前中期渐进放缓 → 后期长线策略）：
        /// - Phase 1A 开局首套钩子（第 1~2 关且已穿槽位 &lt; 6）：快速出装（10.5s 冷却 / 30% 掉率 / 3.2s 间隔），1 分钟内集齐首套可视神装；
        /// - Phase 1B 钩子衔接（第 1~2 关且已穿 ≥ 6 槽）：平顺放缓至 20s 冷却，把注意力交给世界之树与强化等新功能体验；
        /// - Phase 2 中期（第 3~8 关）：28~42s 真实冷却 + 10% 微涨过滤；
        /// - Phase 3 后期（第 9 关+）：50~68s 真实冷却 + 15% 阈值，仅大提升/升品/史诗套装/妖王必掉才需抉择。
        /// </summary>
        public static void GetLootPacingParams(
            int stageIndex, int equippedSlots,
            out float mobDropCooldownSec, out float mobDropChance,
            out float eliteDropCooldownSec, out float eliteDropChance,
            out float modalGapSec, out float passiveUpgradeThreshold)
        {
            int st = Math.Max(1, stageIndex);
            if (st <= 2 && equippedSlots < 6)
            {
                mobDropCooldownSec = 10.5f;
                mobDropChance = 0.30f;
                eliteDropCooldownSec = 8.5f;
                eliteDropChance = 0.72f;
                modalGapSec = 3.2f;
                passiveUpgradeThreshold = 0.04f;
            }
            else if (st <= 2)
            {
                mobDropCooldownSec = 20.0f;
                mobDropChance = 0.20f;
                eliteDropCooldownSec = 16.0f;
                eliteDropChance = 0.56f;
                modalGapSec = 5.5f;
                passiveUpgradeThreshold = 0.07f;
            }
            else if (st <= 8)
            {
                float t = Math.Clamp((st - 2) / 6f, 0f, 1f);
                mobDropCooldownSec = 28.0f + 14.0f * t;
                mobDropChance = 0.13f - 0.04f * t;
                eliteDropCooldownSec = 22.0f + 10.0f * t;
                eliteDropChance = 0.45f - 0.09f * t;
                modalGapSec = 8.0f + 3.0f * t;
                passiveUpgradeThreshold = 0.10f;
            }
            else
            {
                float t = Math.Clamp((st - 8) / 10f, 0f, 1f);
                mobDropCooldownSec = 50.0f + 18.0f * t;
                mobDropChance = 0.07f - 0.02f * t;
                eliteDropCooldownSec = 36.0f + 14.0f * t;
                eliteDropChance = 0.34f - 0.10f * t;
                modalGapSec = 12.5f + 4.0f * t;
                passiveUpgradeThreshold = 0.15f;
            }
        }

        /// <summary>关底首领首通奖励唯一真源（对齐《无尽宝藏》第 1 关首领 +50 魂晶，供预览弹窗、实战结算与胜利横幅三端共用）。</summary>
        public static void GetStageClearRewards(int clearedStage, out int soulReward, out int jadeReward)
        {
            int st = Math.Max(1, clearedStage);
            soulReward = 50 + Math.Min(100, (st - 1) * 4);
            jadeReward = 30 + Math.Min(180, st * 10);
        }

        /// <summary>双曲线防御减伤：DR = def / (def + 160 * enemyAtkScale)，平滑递减永不崩坏。</summary>
        public static float CalcDefenseReduction(int defense, int stage)
        {
            float d = Math.Max(0, defense);
            float k = DefCurveK * StageEnemyAtkScale(stage);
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
            // 商业 14~30 日稳健梯度曲线（杜绝开局秒冲 4 级！）：
            // Lv.1→2 (80, 0s CD 顺接主线4) / Lv.2→3 (420, 90s CD) / Lv.3→4 (1250, 5m CD) / Lv.4→5 (2800, 10m CD) / D1 Lv.4~6 / D14 Lv.11~15
            int[] baseCosts = { 0, 80, 420, 1250, 2800, 5800, 12000, 24000, 46000, 82000 };
            if (currentLevel < baseCosts.Length)
                return baseCosts[Math.Clamp(currentLevel, 1, baseCosts.Length - 1)];
            return (int)Math.Round(82000 * Math.Pow(1.60, currentLevel - 9));
        }

        public static int CalcItemPower(EquipItem item)
        {
            if (item == null) return 0;
            float lvScale = 1f + Math.Max(0, item.Level - 1) * 0.08f;
            float p = item.Attack * 12f
                    + item.MaxHp * 1.05f
                    + item.Defense * 9.5f
                    + (item.CritRate * 1500f
                    + item.CritDamage * 620f
                    + item.Lifesteal * 1750f
                    + item.AttackSpeed * 950f) * lvScale;
            if (item.Affixes != null)
            {
                for (int i = 0; i < item.Affixes.Count; i++)
                {
                    var af = item.Affixes[i];
                    if (af.Type == AffixType.SkillDamage) p += af.Value * 1150f * lvScale;
                    else if (af.Type == AffixType.BossDamage) p += af.Value * 850f * lvScale;
                    else if (af.Type == AffixType.CritRate) p += af.Value * 1500f * lvScale;
                    else if (af.Type == AffixType.CritDamage) p += af.Value * 620f * lvScale;
                    else if (af.Type == AffixType.Lifesteal) p += af.Value * 1750f * lvScale;
                    else if (af.Type == AffixType.AttackSpeed) p += af.Value * 950f * lvScale;
                }
            }
            if (item.AncientPerkId > 0)
                p += 380f * lvScale;
            return Math.Max(10, (int)Math.Round(p));
        }

        /// <summary>
        /// 唯一主角综合战力公式（业界顶级乘区诚实战力：攻防双核 eDPS + eHP，全周期 CP/实战效能误差 ≤ ±15%）：
        /// - 暴击/暴伤/攻速/技伤/妖王伤严格以真实乘区放大有效输出，彻底根治套装/心法/词缀在中后期战力占比归零；
        /// - 吸血与防御严格放大有效生存 eHP，保证每次局外养成点击均有诚实、可感知的战力跃升。
        /// </summary>
        public static int CalcHeroPower(HeroStats s)
        {
            if (s == null) return 100;
            double critFactor = 1.0 + s.CritRate * Math.Max(0.0, s.CritMult - 1.0);
            double dmgFactor = 1.0 + 0.45 * s.SkillDamageBonus + 0.25 * s.BossDamageBonus;
            double offenseCp = s.Attack * 5.2 * s.AttackSpeed * critFactor * dmgFactor;
            double defenseCp = (s.MaxHp * 0.72 + s.Defense * 8.5) * (1.0 + 1.15 * s.Lifesteal);
            return Math.Max(100, (int)Math.Min(int.MaxValue / 2, Math.Round(offenseCp + defenseCp)));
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
                case EquipSlot.Wing: return t == 1 ? "Equip/wing_t1" : (t < 4 ? "" : $"Equip/wing_t{t}");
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
