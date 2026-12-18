using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 独立灵翼背饰 + 活动限定光武 + 纯 IAA 累看视觉里程碑 + 观影免费锁词条洗炼领域（GameSession.Wings）：
    /// - 羽翼彻底移出普通掉落池：拥有即永久全局叠加攻/血/暴/王伤，支持羽魂升星（1★→5★）与 0 耗自由幻化；
    /// - 终身累计观影里程碑（3/8/15/30/60/100）+ 14 日战令 Lv.14 尊享线自动挂钩羽翼与限定光武；
    /// - 老存档身上若已穿戴原 EquipSlot.Wing 装备，自动无损迁移为对应已解锁 1★ 羽翼，严守零降战红线！
    /// </summary>
    public sealed partial class GameSession
    {
        public const int DailyAdLockedReforgeMax = 3;

        // ==================== 1. 灵翼状态查询、解锁与升星 ====================

        public static int ReadWingStarFromProfile(SaveData profile, int wingId)
        {
            if (profile == null || wingId < 0 || wingId >= WingAndCosmeticConfig.Wings.Length) return 0;
            return Math.Clamp(profile.GetExtInt($"wing_star_{wingId}", 0), 0, 5);
        }

        public static bool ReadLimitedCosmeticOwned(SaveData profile, int cosId)
        {
            if (profile == null || cosId < 0 || cosId >= WingAndCosmeticConfig.LimitedCosmetics.Length) return false;
            return profile.GetExtInt($"cosmetic_owned_{cosId}", 0) > 0;
        }

        public int GetWingStar(int wingId) => ReadWingStarFromProfile(Profile, wingId);
        public bool IsWingUnlocked(int wingId) => GetWingStar(wingId) > 0;
        public int GetWingShards(int wingId) => wingId < 0 || wingId >= WingAndCosmeticConfig.Wings.Length ? 0 : Math.Max(0, Profile.GetExtInt($"wing_shards_{wingId}", 0));

        public int GetOwnedWingCount()
        {
            int c = 0;
            for (int i = 0; i < WingAndCosmeticConfig.Wings.Length; i++)
                if (IsWingUnlocked(i)) c++;
            return c;
        }

        /// <summary>返回当前穿戴展示中的灵翼 ID（-1 表示尚未拥有或主动隐藏）。</summary>
        public int GetActiveWingId()
        {
            int raw = Profile.GetExtInt("active_wing_id", -1);
            if (raw >= 0 && raw < WingAndCosmeticConfig.Wings.Length && IsWingUnlocked(raw))
                return raw;
            // 若已拥有任意灵翼且未显式隐藏(-2)，默认展示最高阶已拥有灵翼
            if (raw == -2) return -1;
            for (int i = WingAndCosmeticConfig.Wings.Length - 1; i >= 0; i--)
                if (IsWingUnlocked(i)) return i;
            return -1;
        }

        public bool IsLimitedCosmeticOwned(int cosId) => ReadLimitedCosmeticOwned(Profile, cosId);

        public int GetActiveWeaponCosmeticId()
        {
            int raw = Profile.GetExtInt("active_weapon_cosmetic_id", -1);
            if (raw >= 0 && raw < WingAndCosmeticConfig.LimitedCosmetics.Length && IsLimitedCosmeticOwned(raw))
                return raw;
            return -1;
        }

        /// <summary>静态纯函数汇总全部已解锁灵翼 + 限定光武的永久全局属性加成（StatAggregator 与 UI 共用单一真源）。</summary>
        public static void CalcTotalWingAndCosmeticBonuses(
            SaveData profile,
            out float totalAtkPct, out float totalHpPct,
            out float totalCrit, out float totalCritDmg,
            out float totalBossDmg, out float totalSkillDmg)
        {
            totalAtkPct = totalHpPct = totalCrit = totalCritDmg = totalBossDmg = totalSkillDmg = 0f;
            if (profile == null) return;

            for (int i = 0; i < WingAndCosmeticConfig.Wings.Length; i++)
            {
                int star = ReadWingStarFromProfile(profile, i);
                if (star <= 0) continue;
                WingAndCosmeticConfig.CalcSingleWingBonus(i, star, out float a, out float h, out float cr, out float cd, out float bd, out float sd);
                totalAtkPct += a;
                totalHpPct += h;
                totalCrit += cr;
                totalCritDmg += cd;
                totalBossDmg += bd;
                totalSkillDmg += sd;
            }

            for (int i = 0; i < WingAndCosmeticConfig.LimitedCosmetics.Length; i++)
            {
                if (!ReadLimitedCosmeticOwned(profile, i)) continue;
                var c = WingAndCosmeticConfig.LimitedCosmetics[i];
                totalAtkPct += c.AtkPct;
                totalHpPct += c.HpPct;
                totalCritDmg += c.CritDmgBonus;
            }
        }

        public bool GrantWingOrShards(int wingId, int duplicateShards = 10, bool emitLog = true)
        {
            if (wingId < 0 || wingId >= WingAndCosmeticConfig.Wings.Length) return false;
            var def = WingAndCosmeticConfig.Wings[wingId];
            int curStar = GetWingStar(wingId);
            bool changed = false;

            if (curStar <= 0)
            {
                Profile.SetExtInt($"wing_star_{wingId}", 1, monotonicMax: true);
                if (GetActiveWingId() < 0)
                    Profile.SetExtInt("active_wing_id", wingId, monotonicMax: false);
                changed = true;
                if (emitLog)
                    PushLog($"★ 解锁灵翼【{def.Name}】(1★)！永久全局攻+{def.BaseAtkPct * 100f:0}% · 血+{def.BaseHpPct * 100f:0}%！");
            }
            else if (duplicateShards > 0)
            {
                int shards = GetWingShards(wingId) + duplicateShards;
                int starsGained = 0;
                while (curStar < 5)
                {
                    int need = WingAndCosmeticConfig.GetWingStarUpNeed(curStar);
                    if (shards < need) break;
                    shards -= need;
                    curStar++;
                    starsGained++;
                }
                Profile.SetExtInt($"wing_star_{wingId}", curStar, monotonicMax: true);
                Profile.SetExtInt($"wing_shards_{wingId}", shards, monotonicMax: false);
                changed = true;
                if (emitLog)
                {
                    PushLog(starsGained > 0
                        ? $"★ 灵翼【{def.Name}】羽魂满溢，突破至 {curStar}★！全队战力暴涨！"
                        : $"获得【{def.Name}】羽魂 ×{duplicateShards}（距下星 {shards}/{WingAndCosmeticConfig.GetWingStarUpNeed(curStar)}）");
                }
            }

            if (changed)
            {
                Battle.BumpEquipVisualRevision();
                CommitMutation(MutationPresets.CombatGrowth);
            }
            return changed;
        }

        public bool TryStarUpWing(int wingId, out string msg)
        {
            msg = "";
            if (wingId < 0 || wingId >= WingAndCosmeticConfig.Wings.Length) { msg = "无效灵翼"; return false; }
            var def = WingAndCosmeticConfig.Wings[wingId];
            int star = GetWingStar(wingId);
            if (star <= 0) { msg = $"尚未拥有【{def.Name}】"; return false; }
            if (star >= 5) { msg = $"【{def.Name}】已满 5★"; return false; }
            int need = WingAndCosmeticConfig.GetWingStarUpNeed(star);
            int cur = GetWingShards(wingId);
            if (cur < need) { msg = $"羽魂不足（{cur}/{need}）"; return false; }

            int pBefore = Battle.Stats.TotalPower;
            Profile.SetExtInt($"wing_shards_{wingId}", cur - need, monotonicMax: false);
            Profile.SetExtInt($"wing_star_{wingId}", star + 1, monotonicMax: true);
            Battle.BumpEquipVisualRevision();
            CommitMutation(MutationPresets.CombatGrowth);
            int gain = Math.Max(0, Battle.Stats.TotalPower - pBefore);
            msg = gain > 0 ? $"【{def.Name}】升至 {star + 1}★ · 战力 +{gain:N0}" : $"【{def.Name}】升至 {star + 1}★";
            return true;
        }

        public bool TryEquipWing(int wingId, out string msg)
        {
            msg = "";
            if (wingId < 0)
            {
                Profile.SetExtInt("active_wing_id", -2, monotonicMax: false);
                Battle.BumpEquipVisualRevision();
                CommitMutation(MutationFlags.Save);
                msg = "已隐藏羽翼外观（全局属性依然 100% 生效！）";
                return true;
            }
            if (wingId >= WingAndCosmeticConfig.Wings.Length) { msg = "无效灵翼"; return false; }
            var def = WingAndCosmeticConfig.Wings[wingId];
            if (!IsWingUnlocked(wingId)) { msg = $"尚未解锁：{def.AcquireHint}"; return false; }

            Profile.SetExtInt("active_wing_id", wingId, monotonicMax: false);
            Battle.BumpEquipVisualRevision();
            CommitMutation(MutationFlags.Save);
            msg = $"已穿戴【{def.Name}】（全部已解锁灵翼属性叠加生效！）";
            return true;
        }

        public bool GrantLimitedCosmetic(int cosId, bool emitLog = true)
        {
            if (cosId < 0 || cosId >= WingAndCosmeticConfig.LimitedCosmetics.Length) return false;
            var def = WingAndCosmeticConfig.LimitedCosmetics[cosId];
            if (IsLimitedCosmeticOwned(cosId)) return false;

            Profile.SetExtInt($"cosmetic_owned_{cosId}", 1, monotonicMax: true);
            if (def.Slot == EquipSlot.Weapon && GetActiveWeaponCosmeticId() < 0)
                Profile.SetExtInt("active_weapon_cosmetic_id", cosId, monotonicMax: false);
            Battle.BumpEquipVisualRevision();
            CommitMutation(MutationPresets.CombatGrowth);
            if (emitLog)
                PushLog($"★ 获赠限定外观【{def.Name}】！永久全局攻+{def.AtkPct * 100f:0}% · 暴伤+{def.CritDmgBonus * 100f:0}%！");
            return true;
        }

        public bool TryEquipWeaponCosmetic(int cosId, out string msg)
        {
            msg = "";
            if (cosId < 0)
            {
                Profile.SetExtInt("active_weapon_cosmetic_id", -1, monotonicMax: false);
                Battle.BumpEquipVisualRevision();
                CommitMutation(MutationFlags.Save);
                msg = "已恢复重剑原装外观（限定光武全局属性依然生效！）";
                return true;
            }
            if (cosId >= WingAndCosmeticConfig.LimitedCosmetics.Length) { msg = "无效光武"; return false; }
            var def = WingAndCosmeticConfig.LimitedCosmetics[cosId];
            if (!IsLimitedCosmeticOwned(cosId)) { msg = $"尚未解锁：{def.AcquireHint}"; return false; }
            Profile.SetExtInt("active_weapon_cosmetic_id", cosId, monotonicMax: false);
            Battle.BumpEquipVisualRevision();
            CommitMutation(MutationFlags.Save);
            msg = $"已幻化穿戴【{def.Name}】！";
            return true;
        }

        // ==================== 2. 终身观影视觉大奖 & 老存档零降战迁移 ====================

        public bool IsHonorMilestoneRewardClaimed(int tierIndex)
        {
            if (tierIndex < 0 || tierIndex >= MetaConfig.AdPrivilegeTiers.Length) return true;
            int mask = Profile.GetExtInt("wing_honor_claimed_mask", 0);
            return (mask & (1 << tierIndex)) != 0;
        }

        public bool CanClaimStarterWingByDay3()
            => !IsWingUnlocked(0) && (Profile.TotalAdWatches >= 3 || GetAccountAgeDay() >= 3);

        public bool CanClaimAnyHonorVisualReward()
        {
            if (CanClaimStarterWingByDay3()) return true;
            for (int i = 0; i < MetaConfig.AdPrivilegeTiers.Length; i++)
            {
                if (!IsHonorMilestoneRewardClaimed(i) && Profile.TotalAdWatches >= MetaConfig.AdPrivilegeTiers[i].ReqAds)
                    return true;
            }
            return false;
        }

        /// <summary>同步老存档已穿戴原羽翼为独立灵翼（零降战无损迁移）并检查可领红点。</summary>
        public void MigrateLegacyEquippedWingIfNeeded()
        {
            var oldWing = Battle.Equipped[(int)EquipSlot.Wing];
            if (oldWing == null) return;
            int targetWingId = oldWing.VisualTier >= 5 ? 2 : 1;
            if (!IsWingUnlocked(targetWingId))
            {
                Profile.SetExtInt($"wing_star_{targetWingId}", 1, monotonicMax: true);
                if (GetActiveWingId() < 0)
                    Profile.SetExtInt("active_wing_id", targetWingId, monotonicMax: false);
                SaveDirty = true;
            }
        }

        /// <summary>领取终身累计观影荣誉节点（0=3次墨羽青翎翼, 1=8次传说套装礼, 2=15次青龙偃月重剑, 3=30次太古万剑翼, 4=60次羽魂×20, 5=100次羽魂×40）。</summary>
        public bool TryClaimHonorMilestoneReward(int tierIndex, out string msg)
        {
            msg = "";
            if (tierIndex < 0 || tierIndex >= MetaConfig.AdPrivilegeTiers.Length) { msg = "无效荣誉档位"; return false; }
            var tier = MetaConfig.AdPrivilegeTiers[tierIndex];
            if (IsHonorMilestoneRewardClaimed(tierIndex)) { msg = "该荣誉大奖已领取"; return false; }

            bool eligible = Profile.TotalAdWatches >= tier.ReqAds || (tierIndex == 0 && GetAccountAgeDay() >= 3);
            if (!eligible)
            {
                msg = $"还差 {Math.Max(1, tier.ReqAds - Profile.TotalAdWatches)} 次观影即可领取";
                return false;
            }

            int mask = Profile.GetExtInt("wing_honor_claimed_mask", 0) | (1 << tierIndex);
            Profile.SetExtInt("wing_honor_claimed_mask", mask, monotonicMax: false);

            switch (tierIndex)
            {
                case 0:
                    GrantWingOrShards(0, 10, true);
                    msg = "获得稀有灵翼【墨羽青翎翼】！";
                    break;
                case 1:
                    // 赠送匹配当前流派的传说宗师套装武器/甲胚（直接进入装备对比或自动穿戴！）
                    int activeSpec = Math.Clamp(Profile.ActiveSpecIndex, 0, 2);
                    EquipSlot pickSlot = (EquipSlot)(activeSpec == 0 ? 0 : (activeSpec == 1 ? 4 : 2));
                    var bonusItem = Battle.CreatePresetItem(pickSlot, Rarity.Legendary, Math.Max(1, Battle.HeroLevel + Battle.StageIndex), 4);
                    bonusItem.SetId = activeSpec == 0 ? EquipSetId.ChiyanBurst : (activeSpec == 1 ? EquipSetId.CanglanWind : EquipSetId.XuanjiaGuard);
                    Battle.DeliverCraftedLoot(bonusItem, bypassAutoSalvage: true, fromSoulCrystal: false);
                    AddCurrency(CurrencyType.Jade, 120);
                    msg = $"获赠传说套装【{bonusItem.Name}】+ 灵玉×120！";
                    break;
                case 2:
                    GrantLimitedCosmetic(0, true);
                    msg = "获赠限定光武【青龙偃月重剑】！";
                    break;
                case 3:
                    GrantWingOrShards(2, 10, true);
                    msg = "获赠神话圣翼【太古万剑翼】！";
                    break;
                case 4:
                    GrantWingOrShards(2, 20, true);
                    msg = "获赠【太古万剑翼】羽魂 ×20！";
                    break;
                default:
                    GrantWingOrShards(2, 40, true);
                    msg = "获赠【太古万剑翼】羽魂 ×40！";
                    break;
            }
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        // ==================== 3. 高转化纯 IAA 点位：每日 3 次观影免费洗炼 + 白送锁 1 条词条 ====================

        public int DailyAdLockedReforgeLeft
        {
            get
            {
                int today = Profile.LastDailyResetDay;
                int used = Profile.GetExtInt("daily_ad_lock_rf_day", 0) == today
                    ? Profile.GetExtInt("daily_ad_lock_rf_used", 0)
                    : 0;
                return Math.Max(0, DailyAdLockedReforgeMax - used);
            }
        }

        /// <summary>观看 1 次激励视频：0 红晶 0 灵玉免费洗炼，并免除最多 1 条核心词条的锁词条灵玉消耗！</summary>
        public bool TryAdLockedReforgeEquipAffixes(EquipSlot slot, int lockMask, out string summary)
        {
            summary = "";
            var item = Battle.Equipped[(int)slot];
            if (item == null || item.Rarity < Rarity.Uncommon)
            {
                summary = "请穿戴精良及以上装备后再洗炼";
                return false;
            }
            if (DailyAdLockedReforgeLeft <= 0)
            {
                summary = "今日观影锁词洗炼已用完（明日零点重置）";
                return false;
            }
            int lockedCount = 0;
            int effMask = lockMask;
            for (int i = 0; i < 4; i++)
                if ((effMask & (1 << i)) != 0) lockedCount++;
            if (lockedCount > 1)
            {
                // 仅免 1 条锁词玉费，超出部分仍按常规收取
                int extraJade = (lockedCount - 1) * 25;
                if (GetCurrency(CurrencyType.Jade) < extraJade)
                {
                    summary = $"超出 1 条锁词需额外 {extraJade} 灵玉";
                    return false;
                }
                SpendCurrency(CurrencyType.Jade, extraJade);
            }

            int today = Profile.LastDailyResetDay;
            int prevUsed = Profile.GetExtInt("daily_ad_lock_rf_day", 0) == today
                ? Profile.GetExtInt("daily_ad_lock_rf_used", 0)
                : 0;
            Profile.SetExtInt("daily_ad_lock_rf_day", today, monotonicMax: true);
            Profile.SetExtInt("daily_ad_lock_rf_used", prevUsed + 1, monotonicMax: false);

            int pBefore = Battle.Stats.TotalPower;
            if (!Battle.RerollEquipAffixes(item, effMask))
            {
                summary = "所有词条均已锁定，请至少留 1 条未锁词条";
                return false;
            }

            RecordAdWatched("equip_lock_reforge");
            Profile.TotalReforges++;
            CheckPowerChange();
            int delta = Battle.Stats.TotalPower - pBefore;
            summary = delta >= 0 ? $"观影免玉锁洗成功！战力 +{delta}" : $"观影免玉锁洗完成（战力 {delta}）";
            PushLog($"【{item.Name}】观影锁词洗炼完成，{summary}");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }
    }
}
