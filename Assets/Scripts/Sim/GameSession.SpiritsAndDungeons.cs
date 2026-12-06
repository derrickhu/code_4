using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 剑灵阁（首赠/保底召唤/碎片升星/双槽上阵）与妖窟秘境（实机进入/扫荡/奖励结算）领域（GameSession.SpiritsAndDungeons）。
    /// </summary>
    public sealed partial class GameSession
    {
        public const int StarterSpiritId = 0;            // 解锁剑灵阁即送首发剑灵【青霜剑灵】自动出战
        public const int StarterSpiritBonusTickets = 3;  // 同步附赠 3 张唤灵符让玩家立即可体验免费唤灵

        public bool GrantStarterSpiritGiftIfEligible(bool emitEvent = true)
        {
            if (!IsFeatureUnlocked(FeatureId.SpiritCabinet) || Profile.StarterSpiritGifted)
                return false;

            Profile.StarterSpiritGifted = true;
            bool grantedSpirit = false;
            if (Profile.OwnedSpiritIds.Count == 0)
            {
                GrantSpiritOrShards(StarterSpiritId);
                grantedSpirit = true;
            }
            else if (Profile.EquippedSpiritIds[0] < 0 && Profile.EquippedSpiritIds[1] < 0)
            {
                Profile.EquippedSpiritIds[0] = Profile.OwnedSpiritIds[0];
            }

            AddCurrency(CurrencyType.SummonTicket, StarterSpiritBonusTickets);
            if (emitEvent)
            {
                string spName = SkillAndTalentConfig.Spirits[StarterSpiritId].Name;
                PushLog(grantedSpirit
                    ? $"★ 初结剑灵契约：获赠【{spName}】自动随行出战，并附赠唤灵符 ×{StarterSpiritBonusTickets}！"
                    : $"★ 剑灵阁开阁礼：获赠唤灵符 ×{StarterSpiritBonusTickets}！");
            }
            CommitMutation(MutationFlags.Loadout | MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public int FindOwnedSpiritIndex(int spiritId) => Profile.OwnedSpiritIds.IndexOf(spiritId);

        public int GetSpiritStar(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            return idx >= 0 ? Math.Max(1, Profile.OwnedSpiritStars[idx]) : 0;
        }

        public int GetSpiritShards(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            return idx >= 0 ? Profile.OwnedSpiritShards[idx] : 0;
        }

        public int GetSpiritStarUpNeed(int curStar) => Math.Max(10, curStar * 10);

        public readonly struct SpiritPullRecord
        {
            public readonly int SpiritId;
            public readonly bool IsNew;
            public readonly int GainShards;

            public SpiritPullRecord(int spiritId, bool isNew, int gainShards)
            {
                SpiritId = spiritId;
                IsNew = isNew;
                GainShards = gainShards;
            }
        }

        public bool TrySummonSpirit(bool tenPull, out List<int> results)
        {
            results = new List<int>();
            if (!TrySummonSpiritDetailed(tenPull, out var detailed))
                return false;
            for (int i = 0; i < detailed.Count; i++)
                results.Add(detailed[i].SpiritId);
            return true;
        }

        public bool TrySummonSpiritDetailed(bool tenPull, out List<SpiritPullRecord> results)
        {
            results = new List<SpiritPullRecord>();
            int pulls = tenPull ? 10 : 1;
            int ticketCost = pulls;
            int jadeCost = tenPull ? 1080 : 120;

            if (GetCurrency(CurrencyType.SummonTicket) >= ticketCost)
                SpendCurrency(CurrencyType.SummonTicket, ticketCost);
            else if (GetCurrency(CurrencyType.Jade) >= jadeCost)
                SpendCurrency(CurrencyType.Jade, jadeCost);
            else
                return false;

            for (int p = 0; p < pulls; p++)
            {
                int sid = RollOneSpiritId();
                bool isNew = GrantSpiritOrShards(sid);
                results.Add(new SpiritPullRecord(sid, isNew, isNew ? 0 : 10));
            }
            Profile.TotalSpiritSummons += pulls;
            RecordDailyActivityAction("daily_act_spirits", pulls);
            CommitMutation(MutationPresets.CombatLoadout);
            return true;
        }

        int RollOneSpiritId()
        {
            Profile.SpiritPityCounter++;
            Profile.SpiritOrangePity++;

            Rarity targetMin = Rarity.Rare;
            if (Profile.SpiritOrangePity >= 80)
            {
                targetMin = Rarity.Legendary;
                Profile.SpiritOrangePity = 0;
                Profile.SpiritPityCounter = 0;
            }
            else if (Profile.SpiritPityCounter >= 30)
            {
                targetMin = Rarity.Epic;
                Profile.SpiritPityCounter = 0;
            }
            else
            {
                double r = _metaRng.NextDouble();
                if (r < 0.015) { targetMin = Rarity.Mythic; Profile.SpiritOrangePity = 0; Profile.SpiritPityCounter = 0; }
                else if (r < 0.085) { targetMin = Rarity.Legendary; Profile.SpiritOrangePity = 0; Profile.SpiritPityCounter = 0; }
                else if (r < 0.30) { targetMin = Rarity.Epic; Profile.SpiritPityCounter = 0; }
                else targetMin = Rarity.Rare;
            }

            var pool = new List<int>(8);
            for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
                if (SkillAndTalentConfig.Spirits[i].Rarity == targetMin)
                    pool.Add(i);
            if (pool.Count == 0)
            {
                for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
                    if (SkillAndTalentConfig.Spirits[i].Rarity >= targetMin) pool.Add(i);
            }
            return pool.Count > 0 ? pool[_metaRng.Next(pool.Count)] : 0;
        }

        bool GrantSpiritOrShards(int sid)
        {
            int idx = FindOwnedSpiritIndex(sid);
            if (idx < 0)
            {
                Profile.OwnedSpiritIds.Add(sid);
                Profile.OwnedSpiritStars.Add(1);
                Profile.OwnedSpiritShards.Add(0);
                Profile.OwnedSpiritLevels.Add(1);
                if (Profile.EquippedSpiritIds[0] < 0) Profile.EquippedSpiritIds[0] = sid;
                else if (Profile.EquippedSpiritIds[1] < 0 && Profile.EquippedSpiritIds[0] != sid) Profile.EquippedSpiritIds[1] = sid;
                EmitMeta(MetaEventType.SpiritObtained, sid, 1, SkillAndTalentConfig.Spirits[sid].Name);
                return true;
            }
            else
            {
                Profile.OwnedSpiritShards[idx] += 10;
                EmitMeta(MetaEventType.SpiritObtained, sid, 0, $"{SkillAndTalentConfig.Spirits[sid].Name}碎片+10");
                return false;
            }
        }

        public bool TryStarUpSpirit(int spiritId)
        {
            int idx = FindOwnedSpiritIndex(spiritId);
            if (idx < 0) return false;
            int star = Profile.OwnedSpiritStars[idx];
            if (star >= 5) return false;
            int need = GetSpiritStarUpNeed(star);
            if (Profile.OwnedSpiritShards[idx] < need) return false;

            Profile.OwnedSpiritShards[idx] -= need;
            Profile.OwnedSpiritStars[idx] = star + 1;
            RecordDailyActivityAction("daily_act_spirits", 1);
            CommitMutation(MutationPresets.CombatLoadout);
            return true;
        }

        public bool EquipSpirit(int slotIdx, int spiritId)
        {
            slotIdx = Math.Clamp(slotIdx, 0, 1);
            if (spiritId >= 0 && FindOwnedSpiritIndex(spiritId) < 0) return false;

            int other = slotIdx == 0 ? 1 : 0;
            if (spiritId >= 0 && Profile.EquippedSpiritIds[other] == spiritId)
                Profile.EquippedSpiritIds[other] = Profile.EquippedSpiritIds[slotIdx];

            Profile.EquippedSpiritIds[slotIdx] = spiritId;
            CommitMutation(MutationFlags.Loadout | MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // ==================== 妖窟秘境实机进入与一键扫荡（打通秘境令消耗 + 阶段动态收益缩放） ====================

        public bool CanEnterOrSweepDungeon(int dungeonIdx, out bool willUseTicket)
        {
            willUseTicket = false;
            if (dungeonIdx < 0 || dungeonIdx > 3) return false;
            if (dungeonIdx == 2) return true; // 无尽剑塔不限次
            if (Profile.DailyDungeonLeft[dungeonIdx] > 0) return true;
            if (dungeonIdx != 3 && GetCurrency(CurrencyType.DungeonTicket) >= 1)
            {
                willUseTicket = true;
                return true;
            }
            return false;
        }

        bool TryConsumeDungeonEntry(int dungeonIdx)
        {
            if (dungeonIdx == 2) return true;
            if (Profile.DailyDungeonLeft[dungeonIdx] > 0)
            {
                Profile.DailyDungeonLeft[dungeonIdx]--;
                return true;
            }
            if (dungeonIdx != 3 && SpendCurrency(CurrencyType.DungeonTicket, 1))
                return true;
            return false;
        }

        public bool TryEnterDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3) return false;
            if (Battle.Mode != BattleMode.MainCampaign) return false;
            if (!CanEnterOrSweepDungeon(dungeonIdx, out _)) return false;
            if (!TryConsumeDungeonEntry(dungeonIdx)) return false;

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                2 => BattleMode.DungeonEndlessTower,
                _ => BattleMode.DungeonArena
            };
            bool ok = Battle.EnterDungeon(mode, Profile.EndlessTowerFloor + 1);
            if (ok && dungeonIdx != 3) { Profile.TotalDungeonRuns++; RecordDailyActivityAction("daily_act_dungeons", 1); }
            if (ok && dungeonIdx == 3) { Profile.TotalArenaBattles++; RecordDailyActivityAction("daily_act_shop_arena", 1); }
            CommitMutation(MutationPresets.MetaProgress);
            return ok;
        }

        public bool TrySweepDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3 || dungeonIdx == 2) return false;
            if (!CanEnterOrSweepDungeon(dungeonIdx, out _)) return false;
            if (!TryConsumeDungeonEntry(dungeonIdx)) return false;

            if (dungeonIdx == 3) { Profile.TotalArenaBattles++; RecordDailyActivityAction("daily_act_shop_arena", 1); }
            else { Profile.TotalDungeonRuns++; RecordDailyActivityAction("daily_act_dungeons", 1); }

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                _ => BattleMode.DungeonArena
            };
            GrantDungeonRewards(mode, true, Battle.Stats.Attack * 80);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        void GrantDungeonRewards(BattleMode mode, bool victory, int damageDealt)
        {
            float stScale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            float honorScale = Profile.TotalAdWatches >= 30 ? 1.20f : 1.0f;
            float totalScale = stScale * honorScale;

            if (mode == BattleMode.DungeonDustMine)
            {
                // 随关卡与打柱伤害平滑放大（彻底消除旧版硬封顶 760 红晶导致 D4 起变废本的缺陷！）
                int baseDust = 160 + Math.Min(600, damageDealt / 55);
                int baseGold = 140 + Math.Min(420, damageDealt / 75);
                int dust = (int)Math.Round(baseDust * totalScale);
                int gold = (int)Math.Round(baseGold * totalScale);
                AddCurrency(CurrencyType.ArcaneDust, dust);
                AddCurrency(CurrencyType.Gold, gold);
                EmitMeta(MetaEventType.DungeonCleared, 0, dust, $"灵尘矿脉结算：红晶+{dust} 铜钱+{gold}");
            }
            else if (mode == BattleMode.DungeonBossBounty)
            {
                if (victory)
                {
                    int stones = Math.Max(4, (int)Math.Round(4 * (1f + Math.Min(3.0f, (stScale - 1f) * 0.35f)) * honorScale));
                    int dust = (int)Math.Round(150 * totalScale);
                    AddCurrency(CurrencyType.EnhanceStone, stones);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    var loot = Battle.RollEquipDrop(2);
                    var curEq = Battle.Equipped[(int)loot.Slot];
                    bool equippedLoot = curEq == null || Battle.PreviewEquipPowerDelta(loot) > 0;
                    if (equippedLoot)
                        Battle.EquipDirect(loot);
                    else
                        Battle.SalvageItem(loot, true);
                    EmitMeta(MetaEventType.DungeonCleared, 1, stones,
                        equippedLoot
                            ? $"妖王悬赏通关：精铁+{stones} 红晶+{dust} 唤灵符+1 换装[{loot.Name}]"
                            : $"妖王悬赏通关：精铁+{stones} 红晶+{dust} 唤灵符+1 [{loot.Name}]已自动化红晶");
                }
                else
                {
                    int dust = (int)Math.Round(60 * totalScale);
                    AddCurrency(CurrencyType.ArcaneDust, dust);
                    EmitMeta(MetaEventType.DungeonCleared, 1, dust, $"妖王悬赏撤退：获得保底红晶+{dust}");
                }
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                if (victory)
                {
                    Profile.EndlessTowerFloor++;
                    int jade = 45 + Math.Min(80, Profile.EndlessTowerFloor * 3);
                    int scrolls = 3 + Math.Min(12, Profile.EndlessTowerFloor / 3);
                    AddCurrency(CurrencyType.Jade, jade);
                    AddCurrency(CurrencyType.TalentScroll, scrolls);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 2, Profile.EndlessTowerFloor, $"无尽剑塔第 {Profile.EndlessTowerFloor} 层首通！灵玉+{jade}");
                }
                else
                {
                    EmitMeta(MetaEventType.DungeonCleared, 2, 0, "无尽剑塔挑战未通过，提升战力后再试");
                }
            }
            else if (mode == BattleMode.DungeonArena)
            {
                if (victory)
                {
                    int gold = (int)Math.Round(240 * totalScale);
                    AddCurrency(CurrencyType.Jade, 35);
                    AddCurrency(CurrencyType.Gold, gold);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 35, $"演武场切磋获胜！灵玉+35 铜钱+{gold} 唤灵符+1");
                }
                else
                {
                    int gold = (int)Math.Round(80 * totalScale);
                    AddCurrency(CurrencyType.Gold, gold);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 0, $"演武场惜败，获鼓励铜钱+{gold}");
                }
            }
            else if (mode == BattleMode.DungeonGuildBoss)
            {
                int effDmg = Math.Max(1500, damageDealt);
                if (effDmg > Profile.GuildBossBestDamage) Profile.GuildBossBestDamage = effDmg;
                int contribGain = 95 + Profile.GuildLevel * 20 + Math.Min(140, effDmg / 4000);
                int soulGain = 12 + Profile.GuildLevel * 3 + Math.Min(16, effDmg / 10000);
                int dustGain = (int)Math.Round((160 + Profile.GuildLevel * 30 + Math.Min(260, effDmg / 2500)) * (1f + Math.Min(4f, (stScale - 1f) * 0.45f)) * honorScale);
                Profile.GuildContrib += contribGain;
                AddCurrency(CurrencyType.SoulStone, soulGain);
                AddCurrency(CurrencyType.ArcaneDust, dustGain);
                EmitMeta(MetaEventType.DungeonCleared, 4, effDmg, $"仙盟魔尊实机讨伐：伤害 {effDmg:N0}！魂晶+{soulGain} 盟贡+{contribGain} 红晶+{dustGain}");
            }
            SaveDirty = true;
        }
    }
}
