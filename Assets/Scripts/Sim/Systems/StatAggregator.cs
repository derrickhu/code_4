using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 《刷宝大侠》唯一属性与战力汇总器（v2.2 业界顶级主数值架构 · 零稀释 · 零超溢浪费 · 100% 口径统一）：
    /// - 桶 1（平直与槽位放大区）：基础等级 + 12 装备 + 12 槽位强化（固定底座 + 每级+3.0%所穿装备增幅，封顶+120%，100%继承）+ 心法 + 剑灵 + 符文 + 经脉赐福 + 灵脉灵晶；
    /// - 桶 2（局外百分比加区，严格相加防叠乘）：锻体共鸣(+8%/阶，封顶+60%) + 剑灵全队羁绊光环(封顶+38%) + 心法修为比例(封顶+24%) + 符文共鸣(封顶+22%) + 灵晶共振(封顶+22%) + 神兵图鉴(封顶+50%) + 妖魔图鉴(封顶+25%) + 仙盟科技(封顶+60%) + 经脉比例(封顶+40%) + 2/4/6 套装羁绊 + 吸血超溢转气血(封顶+20%)；
    /// - 桶 3（境界独立乘区）：1.12^RealmLevel（24 阶）；
    /// - 软超溢转化：暴击率超出 78% 部分按 1.8× 自动转为暴伤（封顶 520%）；吸血超出 28% 部分按 2.0× 自动转为最大生命%（封顶 +20%），确保后期每一份养成永不白费！
    /// </summary>
    public static class StatAggregator
    {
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
        public static HeroStats EvaluateHeroStatsSnapshot(int heroLevel, EquipItem[] equipped, SaveData profile)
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

            ApplyMetaBonuses(stats, profile, equipped);
            return stats;
        }

        public static void ApplyMetaBonuses(HeroStats stats, SaveData profile, EquipItem[] equipped)
        {
            if (stats == null || profile == null) return;
            profile.EnsureArrayIntegrity();

            // 1. 12 槽位强化混合加成（厚固定底座 + 每级+3.0%当前槽位所穿装备基础属性，封顶+120%，换装 100% 继承！）
            int minSlotLv = int.MaxValue;
            int enhanceAtk = 0, enhanceDef = 0, enhanceHp = 0;
            for (int i = 0; i < 12; i++)
            {
                int lv = Math.Max(0, profile.SlotEnhanceLevels[i]);
                if (lv < minSlotLv) minSlotLv = lv;
                if (lv == 0) continue;

                var slot = (EquipSlot)i;
                if (slot == EquipSlot.Weapon || slot == EquipSlot.Gloves || slot == EquipSlot.Ring || slot == EquipSlot.Charm)
                    enhanceAtk += lv * 14 + (lv / 10) * 48;
                else if (slot == EquipSlot.Helmet || slot == EquipSlot.Chest || slot == EquipSlot.Shoulder || slot == EquipSlot.Boots)
                    enhanceDef += lv * 6 + (lv / 10) * 22;
                else
                    enhanceHp += lv * 95 + (lv / 10) * 320;

                if (equipped != null && i < equipped.Length && equipped[i] != null)
                {
                    float slotPct = Math.Min(1.20f, lv * 0.030f);
                    var eq = equipped[i];
                    enhanceAtk += (int)Math.Round(eq.Attack * slotPct);
                    enhanceDef += (int)Math.Round(eq.Defense * slotPct);
                    enhanceHp += (int)Math.Round(eq.MaxHp * slotPct);
                }
            }
            stats.Attack += enhanceAtk;
            stats.Defense += enhanceDef;
            stats.MaxHp += enhanceHp;

            // 2. 装备附加词条与 2/4/6 套装羁绊
            int canglan = 0, chiyan = 0, xuanjia = 0;
            if (equipped != null)
            {
                for (int i = 0; i < equipped.Length; i++)
                {
                    var eq = equipped[i];
                    if (eq == null) continue;
                    if (eq.SetId == EquipSetId.CanglanWind) canglan++;
                    else if (eq.SetId == EquipSetId.ChiyanBurst) chiyan++;
                    else if (eq.SetId == EquipSetId.XuanjiaGuard) xuanjia++;

                    if (eq.Affixes != null)
                    {
                        for (int a = 0; a < eq.Affixes.Count; a++)
                        {
                            var af = eq.Affixes[a];
                            switch (af.Type)
                            {
                                case AffixType.CritRate: stats.CritRate += af.Value; break;
                                case AffixType.CritDamage: stats.CritMult += af.Value; break;
                                case AffixType.Lifesteal: stats.Lifesteal += af.Value; break;
                                case AffixType.AttackSpeed: stats.AttackSpeed += af.Value; break;
                                case AffixType.SkillDamage: stats.SkillDamageBonus += af.Value; break;
                                case AffixType.BossDamage: stats.BossDamageBonus += af.Value; break;
                            }
                        }
                    }
                }
            }

            // 2.5 武学心法树（当前专精 100% + 其余两系 20% 融会贯通 + 每点专精心法 +0.45% 全攻血修为，防中后期稀释）
            int activeSpec = Math.Clamp(profile.ActiveSpecIndex, 0, 2);
            int activeTalentPoints = 0;
            for (int n = 0; n < SkillAndTalentConfig.TalentNodes.Length; n++)
            {
                int lv = profile.TalentNodeLevels[n];
                if (lv <= 0) continue;
                var def = SkillAndTalentConfig.TalentNodes[n];
                bool isActive = def.SpecIndex == activeSpec;
                if (isActive) activeTalentPoints += lv;
                float weight = isActive ? 1.0f : 0.20f;
                float val = def.PerLevelValue * lv * weight;
                switch (def.StatKind)
                {
                    case TalentStatKind.AttackFlat: stats.Attack += (int)Math.Round(val); break;
                    case TalentStatKind.MaxHpFlat: stats.MaxHp += (int)Math.Round(val); break;
                    case TalentStatKind.DefenseFlat: stats.Defense += (int)Math.Round(val); break;
                    case TalentStatKind.CritRate: stats.CritRate += val; break;
                    case TalentStatKind.CritDamage: stats.CritMult += val; break;
                    case TalentStatKind.Lifesteal: stats.Lifesteal += val; break;
                    case TalentStatKind.AttackSpeed: stats.AttackSpeed += val; break;
                    case TalentStatKind.SkillDamage: stats.SkillDamageBonus += val; break;
                    case TalentStatKind.BossDamage: stats.BossDamageBonus += val; break;
                }
            }
            float talentPct = Math.Min(0.24f, activeTalentPoints * 0.0045f);

            // 2.6 2.5D 水墨剑灵属性与全队羁绊光环（主战/助战 100% + 图鉴常驻 30%，零稀释且不吞噬装备主轴）
            float spiritAuraSum = 0f;
            float spiritSkillSum = 0f;
            for (int i = 0; i < profile.OwnedSpiritIds.Count; i++)
            {
                int sid = profile.OwnedSpiritIds[i];
                if (sid < 0 || sid >= SkillAndTalentConfig.Spirits.Length) continue;
                int star = i < profile.OwnedSpiritStars.Count ? Math.Max(1, profile.OwnedSpiritStars[i]) : 1;
                int spLv = i < profile.OwnedSpiritLevels.Count ? Math.Max(1, profile.OwnedSpiritLevels[i]) : 1;
                bool equippedSp = profile.EquippedSpiritIds[0] == sid || profile.EquippedSpiritIds[1] == sid;
                CalcSpiritContribution(sid, spLv, star, equippedSp, out int spAtk, out int spHp, out float spAura, out float spSk);
                stats.Attack += spAtk;
                stats.MaxHp += spHp;
                spiritAuraSum += spAura;
                spiritSkillSum += spSk;
            }
            float spiritPct = Math.Min(0.38f, spiritAuraSum);
            stats.SkillDamageBonus += Math.Min(0.24f, spiritSkillSum);

            // 2.7 符文刻印修为（平直 + 技伤 + 符文共鸣比例）
            int totalRuneLevels = 0;
            for (int r = 0; r < 15; r++)
            {
                int rLv = Math.Max(1, profile.RuneLevels[r]) - 1;
                if (rLv <= 0) continue;
                totalRuneLevels += rLv;
                stats.Attack += rLv * 18;
                stats.MaxHp += rLv * 105;
                stats.SkillDamageBonus += rLv * 0.009f;
            }
            float runePct = Math.Min(0.22f, totalRuneLevels * 0.0016f);

            // 2.8 经脉赐福 8 维加点（攻/防/血三主属性均附温和比例增幅，防后期稀释）
            stats.Attack += profile.BlessingPoints[0] * 20;
            stats.Defense += profile.BlessingPoints[1] * 11;
            stats.MaxHp += profile.BlessingPoints[2] * 160;
            stats.CritRate += profile.BlessingPoints[3] * 0.007f;
            stats.CritMult += profile.BlessingPoints[4] * 0.035f;
            stats.Lifesteal += profile.BlessingPoints[5] * 0.004f;
            stats.AttackSpeed += profile.BlessingPoints[6] * 0.012f;
            stats.SkillDamageBonus += profile.BlessingPoints[7] * 0.025f;
            float blessAtkPct = Math.Min(0.40f, profile.BlessingPoints[0] * 0.006f);
            float blessDefPct = Math.Min(0.40f, profile.BlessingPoints[1] * 0.006f);
            float blessHpPct = Math.Min(0.40f, profile.BlessingPoints[2] * 0.006f);

            // 2.9 灵脉洞穴 5 座共鸣灵晶（平直 + 暴击/技伤 + 灵脉总共振比例）
            int totalCrystalPwr = 0;
            for (int c = 0; c < 5; c++)
            {
                int pwr = Math.Max(0, profile.ResonatedCrystalPower[c]);
                if (pwr <= 0) continue;
                totalCrystalPwr += pwr;
                switch (c)
                {
                    case 0: stats.Attack += (int)Math.Round(pwr * 1.4f); break;
                    case 1: stats.MaxHp += pwr * 12; break;
                    case 2: stats.Defense += Math.Max(2, (int)Math.Round(pwr * 0.7f)); break;
                    case 3: stats.CritRate += Math.Min(0.16f, pwr * 0.0005f); stats.Attack += pwr / 2; break;
                    case 4: stats.SkillDamageBonus += Math.Min(0.42f, pwr * 0.0012f); stats.MaxHp += pwr * 5; break;
                }
            }
            float crystalPct = Math.Min(0.22f, (totalCrystalPwr / 5f) * 0.0006f);

            // 2.10 仙盟科技加成（0盟威攻击 / 1盟佑气血 / 2盟锋暴击 / 3盟运爆率在炉阶生效）
            float guildAtkPct = Math.Min(0.60f, Math.Clamp(profile.GuildTechLevels[0], 0, 20) * 0.035f);
            float guildHpPct = Math.Min(0.60f, Math.Clamp(profile.GuildTechLevels[1], 0, 20) * 0.035f);
            stats.CritRate += Math.Clamp(profile.GuildTechLevels[2], 0, 20) * 0.010f;

            // 2.11 套装羁绊（完整 2 / 4 / 6 件套，终局 6 件套附带标志性主属性跃升！）
            float setAtkPct = 0f, setHpPct = 0f, setDefPct = 0f;
            if (canglan >= 2) stats.AttackSpeed += 0.12f;
            if (canglan >= 4) setAtkPct += 0.16f;
            if (canglan >= 6) { stats.SkillDamageBonus += 0.35f; setAtkPct += 0.10f; }

            if (chiyan >= 2) stats.CritRate += 0.07f;
            if (chiyan >= 4) stats.CritMult += 0.40f;
            if (chiyan >= 6) { stats.BossDamageBonus += 0.40f; setAtkPct += 0.14f; }

            if (xuanjia >= 2) setHpPct += 0.18f;
            if (xuanjia >= 4) stats.Lifesteal += 0.06f;
            if (xuanjia >= 6) { setDefPct += 0.28f; setHpPct += 0.22f; }

            // 2.12 软超溢转化（零属性浪费：暴击率溢出转暴伤 1.8×，吸血溢出转气血上限 2.0×封顶+20%）
            if (stats.CritRate > SimBalance.MaxCritRate)
                stats.CritMult += (stats.CritRate - SimBalance.MaxCritRate) * 1.80f;
            float overflowHpPct = stats.Lifesteal > SimBalance.MaxLifesteal
                ? Math.Min(0.20f, (stats.Lifesteal - SimBalance.MaxLifesteal) * 2.0f)
                : 0f;

            // 3. 局外百分比加区合并（严格相加防叠乘失控）
            int resonanceTier = minSlotLv == int.MaxValue ? 0 : (minSlotLv / 10);
            float resonancePct = Math.Min(0.60f, resonanceTier * 0.08f);
            int codexCount = profile.UnlockedCodexKeys != null ? profile.UnlockedCodexKeys.Count : 0;
            float codexPct = Math.Min(0.50f, codexCount * 0.015f);
            int bestiaryCount = profile.UnlockedBestiaryIds != null ? profile.UnlockedBestiaryIds.Count : 0;
            float bestiaryPct = Math.Min(0.25f, bestiaryCount * 0.010f);

            // 4. 境界渡劫独立乘区（1.12^RealmLevel）
            int realmIdx = Math.Clamp(profile.RealmLevel, 0, MetaConfig.Realms.Length - 1);
            float realmMult = MetaConfig.Realms[realmIdx].StatMultiplier;

            float sharedPct = resonancePct + codexPct + bestiaryPct + spiritPct + talentPct + runePct + crystalPct;
            float atkMult = (1f + sharedPct + guildAtkPct + blessAtkPct + setAtkPct) * realmMult;
            float hpMult = (1f + sharedPct + guildHpPct + blessHpPct + setHpPct + overflowHpPct) * realmMult;
            float defMult = (1f + resonancePct + codexPct + bestiaryPct + blessDefPct + crystalPct + setDefPct) * realmMult;

            stats.Attack = Math.Max(10, (int)Math.Round(stats.Attack * atkMult));
            stats.MaxHp = Math.Max(100, (int)Math.Round(stats.MaxHp * hpMult));
            stats.Defense = Math.Max(1, (int)Math.Round(stats.Defense * defMult));

            // 5. 严格数值硬上限封顶
            stats.CritRate = Math.Clamp(stats.CritRate, 0.05f, SimBalance.MaxCritRate);
            stats.CritMult = Math.Clamp(stats.CritMult, 1.50f, SimBalance.MaxCritMult);
            stats.Lifesteal = Math.Clamp(stats.Lifesteal, 0.05f, SimBalance.MaxLifesteal);
            stats.AttackSpeed = Math.Clamp(stats.AttackSpeed, 0.80f, SimBalance.MaxAttackSpeed);
            stats.SkillDamageBonus = Math.Clamp(stats.SkillDamageBonus, 0f, SimBalance.MaxSkillDamageBonus);
            stats.BossDamageBonus = Math.Clamp(stats.BossDamageBonus, 0f, SimBalance.MaxBossDamageBonus);

            stats.TotalPower = SimBalance.CalcHeroPower(stats);
        }
    }
}
