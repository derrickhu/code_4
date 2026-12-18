using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 装备召唤、世界之树升阶加速与神兵图鉴领域（GameSession.Equipment）。
    /// 所有状态变更经 CommitMutation 原子触发战力/解锁/任务/红点联动。
    /// </summary>
    public sealed partial class GameSession
    {
        public bool CraftFromFurnace() => SummonFromSoulCrystal(out _, out _);

        public bool SummonFromSoulCrystal(out EquipItem bestItem, out int usedCount)
            => SummonFromSoulCrystal(out bestItem, out usedCount, out _, out _, false);

        public const int DailySoulAdSupplyMax = 3;
        public const int SoulAdSupplyBaseAmount = 100;

        public int DailySoulAdSupplyLeft => Math.Max(0, DailySoulAdSupplyMax - Profile.GetExtInt("daily_soul_ad_used", 0));
        public int TodaySoulSpent => Profile.GetExtInt("daily_soul_spent", 0);

        /// <summary>
        /// 点击底部中央雕龙【魂晶】大球释放技能（1:1 复刻《无尽宝藏》）：
        /// - 主线刷怪有魂晶时立刻消耗 M 颗魂晶放技能（同步赋予 M 倍掉落与经验）；
        /// - 主线 0 魂晶时返回 outOfSoul=true，前端直接弹出极简《补充魂晶》窗；
        /// - 首领战/秘境副本放技能 100% 免费不扣魂晶。
        /// </summary>
        public bool TryTriggerOrbSkill(out int soulSpent, out bool outOfSoul, out bool noEnemy)
        {
            bool ok = Battle.TryTriggerOrbSkill(out soulSpent, out outOfSoul, out noEnemy);
            if (ok)
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots | MutationFlags.Quests);
            return ok;
        }

        /// <summary>
        /// 魂晶放技能消耗倍率阶梯上限（1/2/3/5/10 倍，与《自动战斗》共享唯一真相源）：
        /// - 开局：1倍（每次放技耗1晶，正常爆装与经验）；
        /// - 通1关或树3级：2倍；通3关或树4级：3倍；树8级：5倍；树12级+：10倍。
        /// </summary>
        public int GetMaxSoulCrystalMultiplier()
        {
            int flv = Profile.ForgeLevel;
            if (flv >= 12) return 10;
            if (flv >= 8) return 5;
            if (_allSkillsUnlockedForInspect || Profile.HighestStageCleared >= 3 || flv >= 4) return 3;
            if (Profile.HighestStageCleared >= 1 || flv >= 3) return 2;
            return 1;
        }

        public bool IsSoulCatalystTierUnlocked(int tier, out string lockHint)
        {
            lockHint = SimBalance.GetSoulCatalystUnlockHint(tier);
            if (tier <= 1) return true;
            return tier <= GetMaxSoulCrystalMultiplier();
        }

        /// <summary>当前生效的魂晶消耗倍率（1/2/3/5/10 倍，同时作为掉落倍数与经验倍数）。</summary>
        public int GetActiveSoulCatalystMultiplier()
        {
            int raw = Profile.AutoSettings.SoulCrystalMultiplier;
            int maxM = GetMaxSoulCrystalMultiplier();
            return Math.Clamp(raw <= 0 ? 1 : raw, 1, maxM);
        }

        /// <summary>统一设置魂晶消耗倍率（1/2/3/5/10 倍，与《自动战斗》掉落/经验倍数同步）。</summary>
        public bool TrySetSoulCatalystMultiplier(int targetMult, out string failReason)
        {
            failReason = "";
            if (targetMult < 1 || targetMult > 10)
            {
                failReason = "请选择 1~10 倍魂晶消耗";
                return false;
            }
            if (!IsSoulCatalystTierUnlocked(targetMult, out string hint))
            {
                failReason = $"【{targetMult}倍消耗】需{hint}";
                return false;
            }
            ApplyAutoSettings(s =>
            {
                s.SoulCrystalMultiplier = targetMult;
                if (targetMult >= 2 && IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _))
                    s.AutoCraftFurnace = true;
                else if (targetMult == 1)
                    s.AutoCraftFurnace = false;
            });
            return true;
        }

        /// <summary>纯 IAA 免费补充魂晶（每日 3 次，每次 +100 魂晶，活服双倍活动期间 +200，跨 UTC+8 零点重置）。</summary>
        public bool TryClaimSoulAdSupply(out int gained)
        {
            gained = 0;
            if (DailySoulAdSupplyLeft <= 0) return false;
            int used = Profile.GetExtInt("daily_soul_ad_used", 0);
            Profile.SetExtInt("daily_soul_ad_used", used + 1, monotonicMax: false);
            gained = Math.Max(SoulAdSupplyBaseAmount, (int)Math.Round(SoulAdSupplyBaseAmount * LiveOpsSoulGainMult));
            AddCurrency(CurrencyType.SoulStone, gained);
            RecordAdWatched("soul_supply");
            PushLog($"补充魂晶到账！获得 魂晶 +{gained}（今日余 {DailySoulAdSupplyLeft}/{DailySoulAdSupplyMax} 次）");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool SummonFromSoulCrystal(
            out EquipItem bestItem, out int usedCount,
            out bool wasEquipped, out int dustGained,
            bool directResolveNoModal = false,
            bool bypassAutoSalvage = false)
        {
            int mult = Math.Clamp(Profile.AutoSettings.SoulCrystalMultiplier, 1, 10);
            return SummonFromSoulCrystalBurst(mult, out bestItem, out usedCount, out wasEquipped, out dustGained, out _, directResolveNoModal, bypassAutoSalvage);
        }

        /// <summary>
        /// 《魂晶聚灵台》主动「聚魂爆发」（单次消耗 1/5/10 魂晶即刻择优炼装）：
        /// - 享受与战斗催化一致的高品幸运倾向与保底推进；
        /// - 弱于现装的白绿蓝装自动静默化红晶（不乱弹垃圾分解窗），仅空槽/战力提升/史诗以上才呈交对比卡或自动穿戴！
        /// </summary>
        public bool SummonFromSoulCrystalBurst(
            int burstCount,
            out EquipItem bestItem, out int usedCount,
            out bool wasEquipped, out int dustGained, out bool openedModal,
            bool directResolveNoModal = false,
            bool bypassAutoSalvage = false)
        {
            bestItem = null;
            usedCount = 0;
            wasEquipped = false;
            dustGained = 0;
            openedModal = false;
            int avail = GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0) return false;

            int want = Math.Clamp(burstCount, 1, 10);
            usedCount = Math.Min(avail, want);
            if (!SpendCurrency(CurrencyType.SoulStone, usedCount)) return false;
            Profile.AddExtInt("daily_soul_spent", usedCount, monotonicMax: false);

            float luckBonus = SimBalance.GetSoulCatalystLuckBonus(usedCount);
            int dustBefore = Battle.ArcaneDust;
            EquipItem top = null;
            for (int i = 0; i < usedCount; i++)
            {
                var rolled = Battle.RollEquipDrop(0, luckBonus);
                if (top == null)
                {
                    top = rolled;
                }
                else if (rolled.Power > top.Power)
                {
                    Battle.SalvageItem(top, true);
                    top = rolled;
                }
                else
                {
                    Battle.SalvageItem(rolled, true);
                }
            }

            bestItem = top;
            if (top != null)
            {
                var cur = Battle.Equipped[(int)top.Slot];
                bool isBetter = cur == null || Battle.PreviewEquipPowerDelta(top) > 0;
                if (directResolveNoModal)
                {
                    if (isBetter)
                    {
                        Battle.EquipDirect(top);
                        wasEquipped = true;
                    }
                    else
                    {
                        Battle.SalvageItem(top, true);
                        wasEquipped = false;
                    }
                }
                else
                {
                    var prevModal = Battle.ActiveModalLoot;
                    Battle.DeliverCraftedLoot(top, bypassAutoSalvage, fromSoulCrystal: true);
                    wasEquipped = Battle.Equipped[(int)top.Slot] != null && Battle.Equipped[(int)top.Slot].Id == top.Id;
                    openedModal = Battle.ActiveModalLoot != null && Battle.ActiveModalLoot == top && prevModal != top;
                }

                Profile.TotalCrafts += usedCount;
                RegisterCodexFromEquip(top, true);
                AdvanceQuestByDelta(QuestGoalType.CraftFromFurnace, usedCount);
                if (top.Rarity >= Rarity.Epic)
                    PushLog($"聚魂爆发显灵！炼出 [{SimBalance.RarityNames[(int)top.Rarity]}] {top.Name}（战力 {top.Power:N0}）！");
            }
            dustGained = Math.Max(0, Battle.ArcaneDust - dustBefore);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots | MutationFlags.Quests);
            return top != null;
        }

        public bool TryUpgradeForge()
        {
            if (Profile.ForgeLevel >= MetaConfig.MaxForgeLevel) return false;
            if (Profile.ForgeUpgradeFinishUtcSec > 0) return false;

            int cost = MetaConfig.GetForgeUpgradeCost(Profile.ForgeLevel);
            if (!SpendCurrency(CurrencyType.ArcaneDust, cost)) return false;

            int durSec = MetaConfig.GetForgeUpgradeDurationSec(Profile.ForgeLevel);
            if (durSec <= 0)
            {
                CompleteForgeUpgrade();
            }
            else
            {
                Profile.ForgeUpgradeFinishUtcSec = Clock.UtcNowSeconds + durSec;
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            }
            return true;
        }

        public bool TrySpeedupForge(bool useTicket, int reduceSeconds = MetaConfig.SpeedupTicketReduceSec)
        {
            if (Profile.ForgeUpgradeFinishUtcSec <= 0) return false;
            if (useTicket && !SpendCurrency(CurrencyType.SpeedupTicket, 1)) return false;

            Profile.ForgeUpgradeFinishUtcSec -= reduceSeconds;
            if (Profile.ForgeUpgradeFinishUtcSec <= Clock.UtcNowSeconds)
                CompleteForgeUpgrade();
            else
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        /// <summary>消耗游戏内免费产出灵玉立即完成世界之树当前冷却（全 IAA 无内购）。</summary>
        public bool TrySpeedupForgeWithJade()
        {
            long left = GetForgeCountdownLeftSec();
            if (left <= 0) return false;
            int jadeCost = MetaConfig.GetForgeJadeSpeedupCost(left);
            if (!SpendCurrency(CurrencyType.Jade, jadeCost)) return false;
            CompleteForgeUpgrade();
            return true;
        }

        public long GetForgeCountdownLeftSec()
        {
            if (Profile.ForgeUpgradeFinishUtcSec <= 0) return 0;
            return Math.Max(0, Profile.ForgeUpgradeFinishUtcSec - Clock.UtcNowSeconds);
        }

        void CompleteForgeUpgrade()
        {
            Profile.ForgeUpgradeFinishUtcSec = 0;
            Profile.ForgeLevel = Math.Min(MetaConfig.MaxForgeLevel, Profile.ForgeLevel + 1);
            Battle.SetForgeLevel(Profile.ForgeLevel);
            CommitMutation(MutationFlags.AutoSettings | MutationFlags.Unlocks | MutationFlags.Quests | MutationFlags.Save | MutationFlags.RedDots);
            Events.PublishForgeLevelChanged(Profile.ForgeLevel);
        }

        void RegisterCodexFromEquip(EquipItem item, bool grantReward)
        {
            if (item == null || string.IsNullOrEmpty(item.ArtKey)) return;
            string key = $"{item.Slot}_{item.VisualTier}";
            if (Profile.UnlockedCodexKeys.Contains(key)) return;
            Profile.UnlockedCodexKeys.Add(key);
            if (grantReward)
            {
                AddCurrency(CurrencyType.Jade, 20);
                EmitMeta(MetaEventType.CodexUnlocked, Profile.UnlockedCodexKeys.Count, 20, item.Name);
            }
            CommitMutation(MutationFlags.Stats | MutationFlags.Save);
        }

        // ==================== 微创新 #2A：墨火剑意 · 一指斩天接口 ====================

        public bool TryCastSwordIntentUltimate(bool manualTap = true)
        {
            bool ok = Battle.TryCastSwordIntentUltimate(manualTap);
            if (ok)
                CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return ok;
        }

        // ==================== 微创新 #2B：神兵衣柜 · 外观自由幻化（0 战力损失 · 云存档同步） ====================

        public static bool IsVisualTransmogSlot(EquipSlot slot)
            => (int)slot >= 0 && (int)slot <= (int)EquipSlot.Wing;

        public static void GetVisualTierRange(EquipSlot slot, out int minTier, out int maxTier)
        {
            switch (slot)
            {
                case EquipSlot.Helmet:
                case EquipSlot.Shoulder:
                    minTier = 1; maxTier = 5; break;
                case EquipSlot.Wing:
                    minTier = 4; maxTier = 5; break;
                default:
                    minTier = 0; maxTier = 5; break;
            }
        }

        public static string FormatVisualCodexKey(EquipSlot slot, int tier)
            => $"{slot}_{Math.Clamp(tier, 0, 5)}";

        public static string GetVisualStyleName(EquipSlot slot, int tier)
            => $"{SimBalance.SetPrefixes[Math.Clamp(tier, 0, 5)]}{SimBalance.SlotNames[(int)slot]}";

        /// <summary>某可视部位的外观造型是否已收集解锁（已入图鉴或当前正穿戴均视为已解锁，且基础 T0 重剑默认拥有）。</summary>
        public bool IsVisualStyleUnlocked(EquipSlot slot, int tier)
        {
            if (!IsVisualTransmogSlot(slot)) return false;
            GetVisualTierRange(slot, out int minT, out int maxT);
            if (tier < minT || tier > maxT) return false;
            if (slot == EquipSlot.Weapon && tier == 0) return true;
            var eq = Battle.Equipped[(int)slot];
            if (eq != null && eq.VisualTier == tier) return true;
            return Profile.UnlockedCodexKeys.Contains(FormatVisualCodexKey(slot, tier));
        }

        /// <summary>返回当前某部位锁定的幻化外观阶位；-1 表示跟随实穿装备原貌。</summary>
        public int GetTransmogTier(EquipSlot slot)
        {
            if (!IsVisualTransmogSlot(slot)) return -1;
            string raw = Profile.GetExtString("transmog_tier_" + (int)slot, "");
            if (string.IsNullOrEmpty(raw)) return -1;
            if (!int.TryParse(raw, out int t)) return -1;
            GetVisualTierRange(slot, out int minT, out int maxT);
            if (t < minT || t > maxT) return -1;
            return t;
        }

        /// <summary>自由锁定或解除某部位的外观幻化（纯外观 0 成本、绝不影响任何属性与战力，换高战新装自动保持心仪造型！）。</summary>
        public bool TrySetTransmogTier(EquipSlot slot, int tier, out string message)
        {
            message = "";
            if (!IsVisualTransmogSlot(slot))
            {
                message = "仅 7 大可视部位（武器/头/胸/肩/手/靴/羽翼）支持外观幻化";
                return false;
            }
            string key = "transmog_tier_" + (int)slot;
            if (tier < 0)
            {
                Profile.SetExtString(key, "");
                Battle.BumpEquipVisualRevision();
                CommitMutation(MutationFlags.Save);
                message = $"已恢复【{SimBalance.SlotNames[(int)slot]}】原装外观";
                return true;
            }
            GetVisualTierRange(slot, out int minT, out int maxT);
            if (tier < minT || tier > maxT)
            {
                message = "该部位不存在此阶外观";
                return false;
            }
            if (!IsVisualStyleUnlocked(slot, tier))
            {
                message = $"需先获得一次【{GetVisualStyleName(slot, tier)}】解锁外观";
                return false;
            }
            Profile.SetExtString(key, tier.ToString());
            Battle.BumpEquipVisualRevision();
            CommitMutation(MutationFlags.Save);
            message = $"已幻化为【{GetVisualStyleName(slot, tier)}】（保留现装全部属性！）";
            return true;
        }

        /// <summary>统计全部 7 大可视部位的已收集外观数 / 总外观数（36 款全手绘国潮装备）。</summary>
        public void GetVisualWardrobeProgress(out int unlockedCount, out int totalCount)
        {
            unlockedCount = 0;
            totalCount = 0;
            for (int s = 0; s <= (int)EquipSlot.Wing; s++)
            {
                var slot = (EquipSlot)s;
                GetVisualTierRange(slot, out int minT, out int maxT);
                for (int t = minT; t <= maxT; t++)
                {
                    totalCount++;
                    if (IsVisualStyleUnlocked(slot, t)) unlockedCount++;
                }
            }
        }

        /// <summary>解析主角某可视部位当前应渲染的最终外观（支持独立灵翼系统、限定光武外观与 0 耗普通部位幻化）。</summary>
        public EquipItem GetEffectiveVisualItem(EquipSlot slot)
        {
            int idx = (int)slot;
            var equipped = (idx >= 0 && idx < Battle.Equipped.Length) ? Battle.Equipped[idx] : null;

            // 独立灵翼系统优先驱动主角背后翅膀渲染（兼容老档已穿 Wing 装备）
            if (slot == EquipSlot.Wing)
            {
                int activeWing = GetActiveWingId();
                if (activeWing >= 0)
                {
                    var wDef = WingAndCosmeticConfig.GetWing(activeWing);
                    return new EquipItem
                    {
                        Id = -200 - activeWing,
                        Slot = EquipSlot.Wing,
                        Rarity = wDef.Rarity,
                        Level = 1,
                        VisualTier = wDef.VisualTier,
                        Name = wDef.Name,
                        ArtKey = wDef.ArtKey
                    };
                }
                if (Profile.GetExtInt("active_wing_id", -1) == -2)
                    return null;
                return equipped;
            }

            // 限定光武外观优先于普通武器幻化
            if (slot == EquipSlot.Weapon)
            {
                int activeCos = GetActiveWeaponCosmeticId();
                if (activeCos >= 0)
                {
                    var cDef = WingAndCosmeticConfig.GetLimitedCosmetic(activeCos);
                    return new EquipItem
                    {
                        Id = -300 - activeCos,
                        Slot = EquipSlot.Weapon,
                        Rarity = cDef.Rarity,
                        Level = equipped != null ? equipped.Level : 1,
                        VisualTier = 5,
                        Name = cDef.Name,
                        ArtKey = cDef.ArtKey
                    };
                }
            }

            int tmTier = GetTransmogTier(slot);
            if (tmTier < 0) return equipped;
            return new EquipItem
            {
                Id = equipped != null ? equipped.Id : -100 - idx,
                Slot = slot,
                Rarity = equipped != null ? equipped.Rarity : (Rarity)Math.Clamp(tmTier, 0, 5),
                Level = equipped != null ? equipped.Level : 1,
                VisualTier = tmTier,
                Name = GetVisualStyleName(slot, tmTier),
                ArtKey = SimBalance.GetArtKey(slot, tmTier)
            };
        }
    }
}
