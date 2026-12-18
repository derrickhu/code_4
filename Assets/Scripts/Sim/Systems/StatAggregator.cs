using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 《刷宝大侠》模块化属性与战力聚合管线（v2.3 业界顶级主数值架构 · 可插拔 IStatContributor · 零稀释 · 零超溢浪费）：
    /// - 所有养成模块通过 IStatContributor 管道有序叠加至零 GC StatBuildContext，新增任意第 N 套成长系统只需注册 1 个贡献器；
    /// - 同步自动赋能：实时 HeroStats / 0 误差 Preview 战力预演 / EvaluatePowerBreakdown 实时战力构成消融分析；
    /// - 软超溢转化：暴击率 > 78% 按 1.8× 转暴伤（封顶 520%）；吸血 > 28% 按 2.0× 转最大生命%（封顶 +20%）。
    /// </summary>
    public static class StatAggregator
    {
        static readonly List<IStatContributor> BuiltInContributors = new List<IStatContributor>
        {
            new SlotEnhanceStatContributor(),
            new EquipAffixAndSetStatContributor(),
            new TalentTreeStatContributor(),
            new SpiritStatContributor(),
            new RuneStatContributor(),
            new BlessingStatContributor(),
            new CavernCrystalStatContributor(),
            new CodexAndBestiaryStatContributor(),
            new WingAndCosmeticStatContributor(),
            new RealmMultiplierStatContributor(),
            new BossBlessingStatContributor()
        };

        static readonly List<IStatContributor> CustomContributors = new List<IStatContributor>();

        public static IReadOnlyList<IStatContributor> BuiltIns => BuiltInContributors;

        /// <summary>注册外部/未来扩展养成系统贡献器（自动参与战斗属性、Preview 战力预演与战力拆解审计）。</summary>
        public static void RegisterCustomContributor(IStatContributor contributor)
        {
            if (contributor == null || string.IsNullOrEmpty(contributor.Id)) return;
            UnregisterCustomContributor(contributor.Id);
            CustomContributors.Add(contributor);
        }

        public static void UnregisterCustomContributor(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = CustomContributors.Count - 1; i >= 0; i--)
                if (string.Equals(CustomContributors[i].Id, id, StringComparison.Ordinal))
                    CustomContributors.RemoveAt(i);
        }

        /// <summary>
        /// 单只剑灵属性唯一计算真源（StatAggregator / GameSession / 剑灵阁 UI 三端绝对统一，0 口径偏差）：
        /// 分段等级成长（Lv1~15 每级 +15%，Lv16+ 每级 +8.5%）+ 星级倍率（每星 +42%）+ 全队羁绊百分比光环（上阵 100% / 图鉴 30%）+ 上阵技伤加成。
        /// </summary>
        public static void CalcSpiritContribution(
            int spiritId, int level, int star, bool equipped,
            out int atk, out int hp, out float auraPct, out float skillDmgBonus)
        {
            atk = 0;
            hp = 0;
            auraPct = 0f;
            skillDmgBonus = 0f;
            if (spiritId < 0 || spiritId >= SkillAndTalentConfig.Spirits.Length) return;

            var spDef = SkillAndTalentConfig.Spirits[spiritId];
            int lv = Math.Max(1, level);
            int st = Math.Max(1, star);
            float w = equipped ? 1.0f : 0.30f;

            float lvMult = 1f + Math.Min(lv - 1, 14) * 0.15f + Math.Max(0, lv - 15) * 0.085f;
            float starMult = 1f + (st - 1) * 0.42f;
            float mult = starMult * lvMult * w;

            atk = (int)Math.Round(spDef.BaseAtk * mult);
            hp = (int)Math.Round(spDef.BaseHp * mult);

            float rarityTier = spDef.Rarity >= Rarity.Mythic ? 1.78f
                : spDef.Rarity >= Rarity.Legendary ? 1.48f
                : spDef.Rarity >= Rarity.Epic ? 1.22f : 1.00f;

            float lvAura = Math.Min(lv - 1, 14) * 0.0020f + Math.Max(0, lv - 15) * 0.0011f;
            auraPct = (0.014f + lvAura + (st - 1) * 0.015f) * rarityTier * w;
            skillDmgBonus = equipped ? (0.018f + (st - 1) * 0.014f) * rarityTier : 0f;
        }

        /// <summary>纯函数评估任意存档与装备快照的完整面板属性与战力（用于升级前 100% 精准战力预览与数值审计，零副作用！）。</summary>
        public static HeroStats EvaluateHeroStatsSnapshot(int heroLevel, EquipItem[] equipped, SaveData profile, string excludeContributorId = null)
        {
            var stats = new HeroStats
            {
                MaxHp = 420 + (Math.Max(1, heroLevel) - 1) * 85,
                Attack = 36 + (Math.Max(1, heroLevel) - 1) * 8,
                Defense = 10 + (Math.Max(1, heroLevel) - 1) * 3,
                CritRate = 0.10f,
                CritMult = 1.60f,
                Lifesteal = 0.06f,
                AttackSpeed = 1.0f,
                SkillDamageBonus = 0f,
                BossDamageBonus = 0f,
            };

            if (equipped != null)
            {
                for (int i = 0; i < equipped.Length; i++)
                {
                    var eq = equipped[i];
                    if (eq == null) continue;
                    stats.MaxHp += eq.MaxHp;
                    stats.Attack += eq.Attack;
                    stats.Defense += eq.Defense;
                    stats.CritRate += eq.CritRate;
                    stats.CritMult += eq.CritDamage;
                    stats.Lifesteal += eq.Lifesteal;
                    stats.AttackSpeed += eq.AttackSpeed;
                }
            }

            ApplyMetaBonuses(stats, profile, equipped, excludeContributorId);
            return stats;
        }

        public static void ApplyMetaBonuses(HeroStats stats, SaveData profile, EquipItem[] equipped, string excludeContributorId = null)
        {
            if (stats == null || profile == null) return;
            profile.EnsureArrayIntegrity();

            var ctx = new StatBuildContext(stats, profile, equipped);

            // 1. 执行全部内置养成贡献器（零堆分配）
            for (int i = 0; i < BuiltInContributors.Count; i++)
            {
                var c = BuiltInContributors[i];
                if (excludeContributorId != null && string.Equals(c.Id, excludeContributorId, StringComparison.Ordinal))
                    continue;
                c.Apply(ref ctx);
            }

            // 2. 执行所有已注册的扩展贡献器（新赛季/新养成系统）
            for (int i = 0; i < CustomContributors.Count; i++)
            {
                var c = CustomContributors[i];
                if (excludeContributorId != null && string.Equals(c.Id, excludeContributorId, StringComparison.Ordinal))
                    continue;
                c.Apply(ref ctx);
            }

            // 3. 软超溢转化（零属性浪费：暴击率溢出转暴伤 1.8×，吸血溢出转气血上限 2.0×封顶+20%）
            if (stats.CritRate > SimBalance.MaxCritRate)
                stats.CritMult += (stats.CritRate - SimBalance.MaxCritRate) * 1.80f;
            float overflowHpPct = stats.Lifesteal > SimBalance.MaxLifesteal
                ? Math.Min(0.20f, (stats.Lifesteal - SimBalance.MaxLifesteal) * 2.0f)
                : 0f;

            // 4. 桶 2 加区 × 桶 3 境界独立乘区统一合算
            float realmMult = Math.Max(0.1f, ctx.RealmMultiplier);
            float atkMult = (1f + ctx.AtkPct) * realmMult;
            float hpMult = (1f + ctx.HpPct + overflowHpPct) * realmMult;
            float defMult = (1f + ctx.DefPct) * realmMult;

            stats.Attack = Math.Max(10, (int)Math.Round(stats.Attack * atkMult));
            stats.MaxHp = Math.Max(100, (int)Math.Round(stats.MaxHp * hpMult));
            stats.Defense = Math.Max(1, (int)Math.Round(stats.Defense * defMult));

            // 5. 严格数值硬上限封顶与诚实乘区战力计算
            stats.CritRate = Math.Clamp(stats.CritRate, 0.05f, SimBalance.MaxCritRate);
            stats.CritMult = Math.Clamp(stats.CritMult, 1.50f, SimBalance.MaxCritMult);
            stats.Lifesteal = Math.Clamp(stats.Lifesteal, 0.05f, SimBalance.MaxLifesteal);
            stats.AttackSpeed = Math.Clamp(stats.AttackSpeed, 0.80f, SimBalance.MaxAttackSpeed);
            stats.SkillDamageBonus = Math.Clamp(stats.SkillDamageBonus, 0f, SimBalance.MaxSkillDamageBonus);
            stats.BossDamageBonus = Math.Clamp(stats.BossDamageBonus, 0f, SimBalance.MaxBossDamageBonus);

            stats.TotalPower = SimBalance.CalcHeroPower(stats);
        }

        /// <summary>
        /// 实时战力构成消融拆解（供主数值审计、GM 诊断与总属性面板复用，零公式重复）：
        /// 逐个屏蔽单一贡献器，测算每个养成系统对当前总战力的精确边际贡献与占比！
        /// </summary>
        public static List<PowerBreakdownEntry> EvaluatePowerBreakdown(int heroLevel, EquipItem[] equipped, SaveData profile)
        {
            var result = new List<PowerBreakdownEntry>(BuiltInContributors.Count + CustomContributors.Count + 1);
            if (profile == null) return result;

            int fullPower = EvaluateHeroStatsSnapshot(heroLevel, equipped, profile).TotalPower;
            if (fullPower <= 0) return result;

            // 先计算装备本体基础属性贡献
            int noEquipPower = EvaluateHeroStatsSnapshot(heroLevel, null, profile).TotalPower;
            int equipDelta = Math.Max(0, fullPower - noEquipPower);
            result.Add(new PowerBreakdownEntry("equip_base", "12 槽神装本体", equipDelta, (float)equipDelta / fullPower));

            for (int i = 0; i < BuiltInContributors.Count; i++)
            {
                var c = BuiltInContributors[i];
                int without = EvaluateHeroStatsSnapshot(heroLevel, equipped, profile, c.Id).TotalPower;
                int delta = Math.Max(0, fullPower - without);
                result.Add(new PowerBreakdownEntry(c.Id, c.DisplayName, delta, (float)delta / fullPower));
            }
            for (int i = 0; i < CustomContributors.Count; i++)
            {
                var c = CustomContributors[i];
                int without = EvaluateHeroStatsSnapshot(heroLevel, equipped, profile, c.Id).TotalPower;
                int delta = Math.Max(0, fullPower - without);
                result.Add(new PowerBreakdownEntry(c.Id, c.DisplayName, delta, (float)delta / fullPower));
            }
            return result;
        }
    }
}
