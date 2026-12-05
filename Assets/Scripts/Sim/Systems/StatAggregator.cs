using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 《墨火问剑》唯一属性与战力汇总器（严格区分加区与乘区，彻底消除叠乘爆炸）：
    /// - 桶 1（平直加区）：基础等级 + 12 装备 + 12 槽位强化 + 心法 + 剑灵 + 符文 + 经脉赐福 + 灵脉灵晶；
    /// - 桶 2（局外百分比加区）：锻体共鸣(+8%/阶) + 神兵图鉴(+1.5%/件, 封顶+60%) + 仙盟科技(+4%/级) + 2/4/6 套装羁绊；
    /// - 桶 3（境界独立乘区）：1.16^RealmLevel；
    /// - 硬上限封顶：暴击≤78%、暴伤≤420%、吸血≤28%、攻速≤2.5×、技伤≤250%、妖王伤≤200%。
    /// </summary>
    public static class StatAggregator
    {
        public static void ApplyMetaBonuses(HeroStats stats, SaveData profile, EquipItem[] equipped)
        {
            if (stats == null || profile == null) return;
            profile.EnsureArrayIntegrity();

            // 1. 12 槽位强化固定加成（换装 100% 继承）
            int minSlotLv = int.MaxValue;
            int enhanceAtk = 0, enhanceDef = 0, enhanceHp = 0;
            for (int i = 0; i < 12; i++)
            {
                int lv = Math.Max(0, profile.SlotEnhanceLevels[i]);
                if (lv < minSlotLv) minSlotLv = lv;
                if (lv == 0) continue;

                var slot = (EquipSlot)i;
                if (slot == EquipSlot.Weapon || slot == EquipSlot.Gloves || slot == EquipSlot.Ring || slot == EquipSlot.Charm)
                    enhanceAtk += lv * 9 + (lv / 10) * 32;
                else if (slot == EquipSlot.Helmet || slot == EquipSlot.Chest || slot == EquipSlot.Shoulder || slot == EquipSlot.Boots)
                    enhanceDef += lv * 4 + (lv / 10) * 14;
                else
                    enhanceHp += lv * 64 + (lv / 10) * 220;
            }
            stats.Attack += enhanceAtk;
            stats.Defense += enhanceDef;
            stats.MaxHp += enhanceHp;

            // 2. 装备附加词条与 2/4/6 套装羁绊（对齐《无尽宝藏》套装 BD 深度）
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

            // 2.5 武学心法树（当前专精 100% + 其余两系 20% 融会贯通）
            int activeSpec = Math.Clamp(profile.ActiveSpecIndex, 0, 2);
            for (int n = 0; n < SkillAndTalentConfig.TalentNodes.Length; n++)
            {
                int lv = profile.TalentNodeLevels[n];
                if (lv <= 0) continue;
                var def = SkillAndTalentConfig.TalentNodes[n];
                float weight = def.SpecIndex == activeSpec ? 1.0f : 0.20f;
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

            // 2.6 水墨剑灵属性加成（上阵 100% / 图鉴收集 30%）
            for (int i = 0; i < profile.OwnedSpiritIds.Count; i++)
            {
                int sid = profile.OwnedSpiritIds[i];
                if (sid < 0 || sid >= SkillAndTalentConfig.Spirits.Length) continue;
                var spDef = SkillAndTalentConfig.Spirits[sid];
                int star = i < profile.OwnedSpiritStars.Count ? Math.Max(1, profile.OwnedSpiritStars[i]) : 1;
                int spLv = i < profile.OwnedSpiritLevels.Count ? Math.Max(1, profile.OwnedSpiritLevels[i]) : 1;
                bool equippedSp = profile.EquippedSpiritIds[0] == sid || profile.EquippedSpiritIds[1] == sid;
                float mult = (1f + (star - 1) * 0.40f) * (1f + (spLv - 1) * 0.14f) * (equippedSp ? 1.0f : 0.30f);
                stats.Attack += (int)Math.Round(spDef.BaseAtk * mult);
                stats.MaxHp += (int)Math.Round(spDef.BaseHp * mult);
            }

            // 2.7 符文刻印修为
            for (int r = 0; r < 15; r++)
            {
                int rLv = Math.Max(1, profile.RuneLevels[r]) - 1;
                if (rLv <= 0) continue;
                stats.Attack += rLv * 14;
                stats.MaxHp += rLv * 85;
                stats.SkillDamageBonus += rLv * 0.008f;
            }

            // 2.8 经脉赐福 8 维加点
            stats.Attack += profile.BlessingPoints[0] * 18;
            stats.Defense += profile.BlessingPoints[1] * 10;
            stats.MaxHp += profile.BlessingPoints[2] * 145;
            stats.CritRate += profile.BlessingPoints[3] * 0.007f;
            stats.CritMult += profile.BlessingPoints[4] * 0.035f;
            stats.Lifesteal += profile.BlessingPoints[5] * 0.004f;
            stats.AttackSpeed += profile.BlessingPoints[6] * 0.012f;
            stats.SkillDamageBonus += profile.BlessingPoints[7] * 0.025f;

            // 2.9 灵脉洞穴 5 座共鸣灵晶
            for (int c = 0; c < 5; c++)
            {
                int pwr = Math.Max(0, profile.ResonatedCrystalPower[c]);
                if (pwr <= 0) continue;
                switch (c)
                {
                    case 0: stats.Attack += pwr; break;
                    case 1: stats.MaxHp += pwr * 9; break;
                    case 2: stats.Defense += Math.Max(2, pwr / 2); break;
                    case 3: stats.CritRate += Math.Min(0.16f, pwr * 0.0005f); stats.Attack += pwr / 2; break;
                    case 4: stats.SkillDamageBonus += Math.Min(0.42f, pwr * 0.0012f); stats.MaxHp += pwr * 4; break;
                }
            }

            // 2.10 仙盟科技加成（0盟威攻击 / 1盟佑气血 / 2盟锋暴击 / 3盟运爆率在炉阶生效）
            float guildAtkPct = Math.Clamp(profile.GuildTechLevels[0], 0, 20) * 0.04f;
            float guildHpPct = Math.Clamp(profile.GuildTechLevels[1], 0, 20) * 0.04f;
            stats.CritRate += Math.Clamp(profile.GuildTechLevels[2], 0, 20) * 0.012f;

            // 2.11 套装羁绊（完整 2 / 4 / 6 件套！）
            float setAtkPct = 0f, setHpPct = 0f, setDefPct = 0f;
            if (canglan >= 2) stats.AttackSpeed += 0.12f;
            if (canglan >= 4) setAtkPct += 0.16f;
            if (canglan >= 6) stats.SkillDamageBonus += 0.35f;

            if (chiyan >= 2) stats.CritRate += 0.07f;
            if (chiyan >= 4) stats.CritMult += 0.40f;
            if (chiyan >= 6) stats.BossDamageBonus += 0.40f;

            if (xuanjia >= 2) setHpPct += 0.18f;
            if (xuanjia >= 4) stats.Lifesteal += 0.06f;
            if (xuanjia >= 6) { setDefPct += 0.28f; setHpPct += 0.22f; }

            // 3. 局外百分比加区合并（锻体共鸣 + 图鉴封顶 + 仙盟科技 + 套装）— 杜绝多乘区失控爆炸！
            int resonanceTier = minSlotLv == int.MaxValue ? 0 : (minSlotLv / 10);
            float resonancePct = Math.Min(0.80f, resonanceTier * 0.08f);
            int codexCount = profile.UnlockedCodexKeys != null ? profile.UnlockedCodexKeys.Count : 0;
            float codexPct = Math.Min(0.60f, codexCount * 0.015f);

            // 4. 境界渡劫独立乘区（1.16^RealmLevel）
            int realmIdx = Math.Clamp(profile.RealmLevel, 0, MetaConfig.Realms.Length - 1);
            float realmMult = MetaConfig.Realms[realmIdx].StatMultiplier;

            float atkMult = (1f + resonancePct + codexPct + guildAtkPct + setAtkPct) * realmMult;
            float hpMult = (1f + resonancePct + codexPct + guildHpPct + setHpPct) * realmMult;
            float defMult = (1f + resonancePct + codexPct + setDefPct) * realmMult;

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
