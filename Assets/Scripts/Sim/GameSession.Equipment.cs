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

        /// <summary>随世界之树阶数逐步开放高倍魂晶连爆（树1~7级:3× / 树8~11级:5× / 树12~15级:8× / 树16+级:10×），彻底消化中后期魂晶囤积并拉满出红装爽感！</summary>
        public int GetMaxSoulCrystalMultiplier()
        {
            int flv = Profile.ForgeLevel;
            if (flv >= 16) return 10;
            if (flv >= 12) return 8;
            if (flv >= 8) return 5;
            return 3;
        }

        public bool SummonFromSoulCrystal(
            out EquipItem bestItem, out int usedCount,
            out bool wasEquipped, out int dustGained,
            bool directResolveNoModal = false,
            bool bypassAutoSalvage = false)
        {
            bestItem = null;
            usedCount = 0;
            wasEquipped = false;
            dustGained = 0;
            int avail = GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0) return false;

            int mult = Math.Clamp(Profile.AutoSettings.SoulCrystalMultiplier, 1, GetMaxSoulCrystalMultiplier());
            usedCount = Math.Min(avail, mult);
            if (!SpendCurrency(CurrencyType.SoulStone, usedCount)) return false;

            int dustBefore = Battle.ArcaneDust;
            EquipItem top = null;
            for (int i = 0; i < usedCount; i++)
            {
                var rolled = Battle.RollEquipDrop(0);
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
                    Battle.DeliverCraftedLoot(top, bypassAutoSalvage, fromSoulCrystal: true);
                    wasEquipped = Battle.Equipped[(int)top.Slot] != null && Battle.Equipped[(int)top.Slot].Id == top.Id;
                }

                Profile.TotalCrafts += usedCount;
                RegisterCodexFromEquip(top, true);
                AdvanceQuestByDelta(QuestGoalType.CraftFromFurnace, usedCount);
                if (top.Rarity >= Rarity.Epic)
                    PushLog($"魂晶显灵！炼出 [{SimBalance.RarityNames[(int)top.Rarity]}] {top.Name}（战力 {top.Power}）！");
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
    }
}
