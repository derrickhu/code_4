using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 零 GC 栈上属性构筑上下文：统一承载桶 1 平直属性、桶 2 局外百分比加区与桶 3 独立乘区，
    /// 让全部 10 大养成系统与未来扩展的新系统通过同一契约接入战力、预览与消融审计！
    /// </summary>
    public struct StatBuildContext
    {
        public readonly HeroStats Stats;
        public readonly SaveData Profile;
        public readonly EquipItem[] Equipped;
        public float AtkPct;
        public float HpPct;
        public float DefPct;
        public float RealmMultiplier;

        public StatBuildContext(HeroStats stats, SaveData profile, EquipItem[] equipped)
        {
            Stats = stats;
            Profile = profile;
            Equipped = equipped;
            AtkPct = 0f;
            HpPct = 0f;
            DefPct = 0f;
            RealmMultiplier = 1f;
        }

        /// <summary>向攻/血/防三项同时追加局外加区百分比（如锻体共鸣、神兵图鉴、妖魔图鉴、灵脉共振）。</summary>
        public void AddSharedAllPct(float pct)
        {
            AtkPct += pct;
            HpPct += pct;
            DefPct += pct;
        }

        /// <summary>向攻/血两项追加局外加区百分比（如心法修为、剑灵光环、符文共鸣）。</summary>
        public void AddOffenseVitalPct(float pct)
        {
            AtkPct += pct;
            HpPct += pct;
        }
    }

    /// <summary>可插拔养成属性贡献器契约（未来新增法宝/坐骑/飞升等系统只需实现此接口并注册 1 行代码）。</summary>
    public interface IStatContributor
    {
        string Id { get; }
        string DisplayName { get; }
        void Apply(ref StatBuildContext ctx);
    }

    public readonly struct PowerBreakdownEntry
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly int PowerDelta;
        public readonly float SharePct;

        public PowerBreakdownEntry(string id, string displayName, int powerDelta, float sharePct)
        {
            Id = id;
            DisplayName = displayName;
            PowerDelta = powerDelta;
            SharePct = sharePct;
        }
    }

    internal sealed class SlotEnhanceStatContributor : IStatContributor
    {
        public string Id => "slot_enhance";
        public string DisplayName => "槽位强化与锻体共鸣";

        public void Apply(ref StatBuildContext ctx)
        {
            var profile = ctx.Profile;
            var equipped = ctx.Equipped;
            var stats = ctx.Stats;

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

            int resonanceTier = minSlotLv == int.MaxValue ? 0 : (minSlotLv / 10);
            float resonancePct = Math.Min(0.60f, resonanceTier * 0.08f);
            ctx.AddSharedAllPct(resonancePct);
        }
    }

    internal sealed class EquipAffixAndSetStatContributor : IStatContributor
    {
        public string Id => "equip_affix_set";
        public string DisplayName => "装备词缀与套装羁绊";

        public void Apply(ref StatBuildContext ctx)
        {
            var equipped = ctx.Equipped;
            var stats = ctx.Stats;
            if (equipped == null) return;

            int canglan = 0, chiyan = 0, xuanjia = 0;
            int ancientPerkMask = 0;
            for (int i = 0; i < equipped.Length; i++)
            {
                var eq = equipped[i];
                if (eq == null) continue;
                if (eq.SetId == EquipSetId.CanglanWind) canglan++;
                else if (eq.SetId == EquipSetId.ChiyanBurst) chiyan++;
                else if (eq.SetId == EquipSetId.XuanjiaGuard) xuanjia++;
                if (eq.AncientPerkId >= 1 && eq.AncientPerkId <= 6)
                    ancientPerkMask |= (1 << eq.AncientPerkId);

                if (eq.Affixes == null) continue;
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

            if (canglan >= 2) stats.AttackSpeed += 0.12f;
            if (canglan >= 4) ctx.AtkPct += 0.16f;
            if (canglan >= 6) { stats.SkillDamageBonus += 0.35f; ctx.AtkPct += 0.10f; }

            if (chiyan >= 2) stats.CritRate += 0.07f;
            if (chiyan >= 4) stats.CritMult += 0.40f;
            if (chiyan >= 6) { stats.BossDamageBonus += 0.40f; ctx.AtkPct += 0.14f; }

            if (xuanjia >= 2) ctx.HpPct += 0.18f;
            if (xuanjia >= 4) stats.Lifesteal += 0.06f;
            if (xuanjia >= 6) { ctx.DefPct += 0.28f; ctx.HpPct += 0.22f; }

            // 太古秘技词条（紫金太古装专属机制质变，同类去重生效，数值绝对可控）
            if ((ancientPerkMask & (1 << (int)AncientPerkId.GodSlayer)) != 0)
                stats.BossDamageBonus += 0.28f;
            if ((ancientPerkMask & (1 << (int)AncientPerkId.InkFlow)) != 0)
                stats.SkillDamageBonus += 0.22f;
            if ((ancientPerkMask & (1 << (int)AncientPerkId.SwiftEdge)) != 0)
            {
                stats.AttackSpeed += 0.14f;
                ctx.AtkPct += 0.08f;
            }
            if ((ancientPerkMask & (1 << (int)AncientPerkId.ImmortalBell)) != 0)
            {
                ctx.HpPct += 0.22f;
                ctx.DefPct += 0.18f;
            }
            if ((ancientPerkMask & (1 << (int)AncientPerkId.ChainArt)) != 0)
            {
                stats.CritRate += 0.06f;
                stats.SkillDamageBonus += 0.18f;
            }
            if ((ancientPerkMask & (1 << (int)AncientPerkId.SoulLeech)) != 0)
            {
                stats.Lifesteal += 0.04f;
                stats.CritMult += 0.26f;
            }
        }
    }

    internal sealed class TalentTreeStatContributor : IStatContributor
    {
        public string Id => "talent_tree";
        public string DisplayName => "武学心法树";

        public void Apply(ref StatBuildContext ctx)
        {
            var profile = ctx.Profile;
            var stats = ctx.Stats;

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
            ctx.AddOffenseVitalPct(Math.Min(0.24f, activeTalentPoints * 0.0045f));
        }
    }

    internal sealed class SpiritStatContributor : IStatContributor
    {
        public string Id => "spirit_cabinet";
        public string DisplayName => "2.5D 水墨剑灵";

        public void Apply(ref StatBuildContext ctx)
        {
            var profile = ctx.Profile;
            var stats = ctx.Stats;

            float spiritAuraSum = 0f;
            float spiritSkillSum = 0f;
            for (int i = 0; i < profile.OwnedSpiritIds.Count; i++)
            {
                int sid = profile.OwnedSpiritIds[i];
                if (sid < 0 || sid >= SkillAndTalentConfig.Spirits.Length) continue;
                int star = i < profile.OwnedSpiritStars.Count ? Math.Max(1, profile.OwnedSpiritStars[i]) : 1;
                int spLv = i < profile.OwnedSpiritLevels.Count ? Math.Max(1, profile.OwnedSpiritLevels[i]) : 1;
                bool equippedSp = profile.EquippedSpiritIds[0] == sid || profile.EquippedSpiritIds[1] == sid;
                StatAggregator.CalcSpiritContribution(sid, spLv, star, equippedSp, out int spAtk, out int spHp, out float spAura, out float spSk);
                stats.Attack += spAtk;
                stats.MaxHp += spHp;
                spiritAuraSum += spAura;
                spiritSkillSum += spSk;
            }
            ctx.AddOffenseVitalPct(Math.Min(0.38f, spiritAuraSum));
            stats.SkillDamageBonus += Math.Min(0.24f, spiritSkillSum);
            // 微创新 #3：双灵合击羁绊（主战+助战凑齐 4 组搭档之一立即生效！）
            GameSession.ApplySpiritBondStats(profile, ref ctx);
        }
    }

    internal sealed class RuneStatContributor : IStatContributor
    {
        public string Id => "skill_runes";
        public string DisplayName => "技能符文刻印";

        public void Apply(ref StatBuildContext ctx)
        {
            var profile = ctx.Profile;
            var stats = ctx.Stats;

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
            if (totalRuneLevels > 0)
                ctx.AddOffenseVitalPct(Math.Min(0.22f, totalRuneLevels * 0.0016f));

            // 主动技能等级修为 + 15 招神技秘籍图鉴星级永久加成（新秘籍 1★ 立涨、首发技 2★+ 升星立涨！）
            for (int s = 0; s < SkillAndTalentConfig.TotalHeroSkills; s++)
            {
                bool owned = s < 5 || (profile.OwnedSkillStars != null && s < profile.OwnedSkillStars.Length && profile.OwnedSkillStars[s] > 0);
                if (!owned) continue;
                int ownedLv = (profile.OwnedSkillLevels != null && s < profile.OwnedSkillLevels.Length) ? profile.OwnedSkillLevels[s] : 1;
                int legacyLv = (s < 5 && profile.SkillLevels != null && s < profile.SkillLevels.Length) ? profile.SkillLevels[s] : 1;
                int skLv = Math.Max(1, Math.Max(ownedLv, legacyLv)) - 1;
                if (skLv > 0)
                {
                    stats.Attack += skLv * 14;
                    stats.SkillDamageBonus += skLv * 0.012f;
                }
            }

            if (profile.OwnedSkillStars != null)
            {
                int bonusBooks = 0;
                for (int s = 0; s < SkillAndTalentConfig.TotalHeroSkills && s < profile.OwnedSkillStars.Length; s++)
                {
                    int star = profile.OwnedSkillStars[s];
                    if (star <= 0) continue;
                    if (s < 5 && star <= 1) continue;
                    bonusBooks++;
                    SkillAndTalentConfig.CalcHeroSkillCodexBonus(s, star, out int cAtk, out int cHp, out float cSk);
                    stats.Attack += cAtk;
                    stats.MaxHp += cHp;
                    stats.SkillDamageBonus += cSk;
                }
                if (bonusBooks > 0)
                    ctx.AddOffenseVitalPct(Math.Min(0.24f, bonusBooks * 0.015f));
            }
        }
    }

    internal sealed class BlessingStatContributor : IStatContributor
    {
        public string Id => "blessing";
        public string DisplayName => "经脉赐福";

        public void Apply(ref StatBuildContext ctx)
        {
            var bp = ctx.Profile.BlessingPoints;
            var stats = ctx.Stats;

            stats.Attack += bp[0] * 20;
            stats.Defense += bp[1] * 11;
            stats.MaxHp += bp[2] * 160;
            stats.CritRate += bp[3] * 0.007f;
            stats.CritMult += bp[4] * 0.035f;
            stats.Lifesteal += bp[5] * 0.004f;
            stats.AttackSpeed += bp[6] * 0.012f;
            stats.SkillDamageBonus += bp[7] * 0.025f;

            ctx.AtkPct += Math.Min(0.40f, bp[0] * 0.006f);
            ctx.DefPct += Math.Min(0.40f, bp[1] * 0.006f);
            ctx.HpPct += Math.Min(0.40f, bp[2] * 0.006f);
        }
    }

    public sealed class CavernCrystalStatContributor : IStatContributor
    {
        public string Id => "cavern_crystal";
        public string DisplayName => "灵脉灵晶共鸣";

        /// <summary>5 座共鸣灵阵属性唯一计算真源（StatAggregator 与灵脉洞穴 UI 100% 共用，零口径偏差）。</summary>
        public static void CalcCavernTotals(
            SaveData profile,
            out int atk, out int hp, out int def, out float critRate, out float skillBonus, out float sharedPct)
        {
            atk = 0; hp = 0; def = 0; critRate = 0f; skillBonus = 0f; sharedPct = 0f;
            if (profile == null || profile.ResonatedCrystalPower == null) return;

            int totalCrystalPwr = 0;
            for (int c = 0; c < 5 && c < profile.ResonatedCrystalPower.Length; c++)
            {
                int pwr = Math.Max(0, profile.ResonatedCrystalPower[c]);
                if (pwr <= 0) continue;
                totalCrystalPwr += pwr;
                switch (c)
                {
                    case 0: atk += (int)Math.Round(pwr * 1.4f); break;
                    case 1: hp += pwr * 12; break;
                    case 2: def += Math.Max(2, (int)Math.Round(pwr * 0.7f)); break;
                    case 3: critRate += Math.Min(0.16f, pwr * 0.0005f); atk += pwr / 2; break;
                    case 4: skillBonus += Math.Min(0.42f, pwr * 0.0012f); hp += pwr * 5; break;
                }
            }
            sharedPct = Math.Min(0.22f, (totalCrystalPwr / 5f) * 0.0006f);
        }

        public void Apply(ref StatBuildContext ctx)
        {
            CalcCavernTotals(ctx.Profile, out int atk, out int hp, out int def, out float crit, out float sk, out float shared);
            ctx.Stats.Attack += atk;
            ctx.Stats.MaxHp += hp;
            ctx.Stats.Defense += def;
            ctx.Stats.CritRate += crit;
            ctx.Stats.SkillDamageBonus += sk;
            ctx.AddSharedAllPct(shared);
        }
    }

    internal sealed class GuildTechStatContributor : IStatContributor
    {
        public string Id => "guild_tech";
        public string DisplayName => "仙盟科技";

        public void Apply(ref StatBuildContext ctx)
        {
            var gt = ctx.Profile.GuildTechLevels;
            ctx.AtkPct += Math.Min(0.60f, Math.Clamp(gt[0], 0, 20) * 0.035f);
            ctx.HpPct += Math.Min(0.60f, Math.Clamp(gt[1], 0, 20) * 0.035f);
            ctx.Stats.CritRate += Math.Clamp(gt[2], 0, 20) * 0.010f;
        }
    }

    internal sealed class CodexAndBestiaryStatContributor : IStatContributor
    {
        public string Id => "codex_bestiary";
        public string DisplayName => "神兵与妖魔图鉴";

        public void Apply(ref StatBuildContext ctx)
        {
            int codexCount = ctx.Profile.UnlockedCodexKeys != null ? ctx.Profile.UnlockedCodexKeys.Count : 0;
            float codexPct = Math.Min(0.50f, codexCount * 0.015f);
            int bestiaryCount = ctx.Profile.UnlockedBestiaryIds != null ? ctx.Profile.UnlockedBestiaryIds.Count : 0;
            float bestiaryPct = Math.Min(0.25f, bestiaryCount * 0.010f);
            ctx.AddSharedAllPct(codexPct + bestiaryPct);
        }
    }

    internal sealed class RealmMultiplierStatContributor : IStatContributor
    {
        public string Id => "realm_breakthrough";
        public string DisplayName => "境界渡劫乘区";

        public void Apply(ref StatBuildContext ctx)
        {
            int realmIdx = Math.Clamp(ctx.Profile.RealmLevel, 0, MetaConfig.Realms.Length - 1);
            ctx.RealmMultiplier *= MetaConfig.Realms[realmIdx].StatMultiplier;
        }
    }

    internal sealed class BossBlessingStatContributor : IStatContributor
    {
        public string Id => "boss_blessing";
        public string DisplayName => "宗师护佑增益";

        public void Apply(ref StatBuildContext ctx)
        {
            if (ctx.Profile != null && ctx.Profile.BossBlessingActive)
            {
                ctx.AtkPct += 0.25f;
                ctx.HpPct += 0.25f;
            }
            if (ctx.Profile != null && ctx.Profile.GetExtInt("encounter_atk_buff_active", 0) > 0)
            {
                ctx.AtkPct += 0.20f;
            }
            if (ctx.Profile != null && ctx.Profile.GetExtInt("encounter_frenzy_active", 0) > 0)
            {
                ctx.Stats.AttackSpeed = Math.Min(SimBalance.MaxAttackSpeed, ctx.Stats.AttackSpeed + 0.25f);
            }
            if (ctx.Profile != null && ctx.Profile.GetExtInt("friend_assist_active", 0) > 0)
            {
                ctx.AtkPct += 0.12f;
                ctx.HpPct += 0.12f;
                ctx.Stats.BossDamageBonus += 0.15f;
            }
        }
    }

    internal sealed class WingAndCosmeticStatContributor : IStatContributor
    {
        public string Id => "wing_cosmetic";
        public string DisplayName => "灵翼背饰与限定光武";

        public void Apply(ref StatBuildContext ctx)
        {
            if (ctx.Profile == null) return;
            GameSession.CalcTotalWingAndCosmeticBonuses(
                ctx.Profile,
                out float atkPct, out float hpPct,
                out float crit, out float critDmg,
                out float bossDmg, out float skillDmg);
            ctx.AtkPct += atkPct;
            ctx.HpPct += hpPct;
            ctx.Stats.CritRate += crit;
            ctx.Stats.CritMult += critDmg;
            ctx.Stats.BossDamageBonus += bossDmg;
            ctx.Stats.SkillDamageBonus += skillDmg;
        }
    }
}
