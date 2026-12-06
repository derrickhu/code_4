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

        // ==================== 妖窟秘境实机进入与一键扫荡 ====================

        public bool TryEnterDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3) return false;
            if (Battle.Mode != BattleMode.MainCampaign) return false;

            if (dungeonIdx != 2)
            {
                if (Profile.DailyDungeonLeft[dungeonIdx] <= 0) return false;
                Profile.DailyDungeonLeft[dungeonIdx]--;
            }

            var mode = dungeonIdx switch
            {
                0 => BattleMode.DungeonDustMine,
                1 => BattleMode.DungeonBossBounty,
                2 => BattleMode.DungeonEndlessTower,
                _ => BattleMode.DungeonArena
            };
            bool ok = Battle.EnterDungeon(mode, Profile.EndlessTowerFloor + 1);
            if (ok && dungeonIdx != 3) Profile.TotalDungeonRuns++;
            if (ok && dungeonIdx == 3) Profile.TotalArenaBattles++;
            CommitMutation(MutationPresets.MetaProgress);
            return ok;
        }

        public bool TrySweepDungeon(int dungeonIdx)
        {
            if (dungeonIdx < 0 || dungeonIdx > 3 || dungeonIdx == 2) return false;
            if (Profile.DailyDungeonLeft[dungeonIdx] <= 0) return false;
            Profile.DailyDungeonLeft[dungeonIdx]--;
            if (dungeonIdx == 3) Profile.TotalArenaBattles++;
            else Profile.TotalDungeonRuns++;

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
            if (mode == BattleMode.DungeonDustMine)
            {
                int dust = 160 + Math.Min(600, damageDealt / 55);
                int gold = 140 + Math.Min(420, damageDealt / 75);
                AddCurrency(CurrencyType.ArcaneDust, dust);
                AddCurrency(CurrencyType.Gold, gold);
                EmitMeta(MetaEventType.DungeonCleared, 0, dust, $"灵尘矿脉结算：灵尘+{dust} 铜钱+{gold}");
            }
            else if (mode == BattleMode.DungeonBossBounty)
            {
                if (victory)
                {
                    AddCurrency(CurrencyType.EnhanceStone, 4);
                    AddCurrency(CurrencyType.ArcaneDust, 140);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    var loot = Battle.RollEquipDrop(2);
                    Battle.EquipDirect(loot);
                    EmitMeta(MetaEventType.DungeonCleared, 1, 4, $"妖王悬赏通关：精铁+4 唤灵符+1 爆[{loot.Name}]");
                }
                else
                {
                    AddCurrency(CurrencyType.ArcaneDust, 60);
                    EmitMeta(MetaEventType.DungeonCleared, 1, 60, "妖王悬赏撤退：获得保底灵尘+60");
                }
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                if (victory)
                {
                    Profile.EndlessTowerFloor++;
                    AddCurrency(CurrencyType.Jade, 45);
                    AddCurrency(CurrencyType.TalentScroll, 3);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 2, Profile.EndlessTowerFloor, $"无尽剑塔第 {Profile.EndlessTowerFloor} 层首通！灵玉+45");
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
                    AddCurrency(CurrencyType.Jade, 35);
                    AddCurrency(CurrencyType.Gold, 240);
                    AddCurrency(CurrencyType.SummonTicket, 1);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 35, "演武场切磋获胜！灵玉+35 唤灵符+1");
                }
                else
                {
                    AddCurrency(CurrencyType.Gold, 80);
                    EmitMeta(MetaEventType.DungeonCleared, 3, 0, "演武场惜败，获鼓励铜钱+80");
                }
            }
            else if (mode == BattleMode.DungeonGuildBoss)
            {
                int effDmg = Math.Max(1500, damageDealt);
                if (effDmg > Profile.GuildBossBestDamage) Profile.GuildBossBestDamage = effDmg;
                int contribGain = 95 + Profile.GuildLevel * 20 + Math.Min(120, effDmg / 4000);
                int soulGain = 12 + Profile.GuildLevel * 3 + Math.Min(12, effDmg / 10000);
                int dustGain = 150 + Profile.GuildLevel * 30 + Math.Min(260, effDmg / 2500);
                Profile.GuildContrib += contribGain;
                AddCurrency(CurrencyType.SoulStone, soulGain);
                AddCurrency(CurrencyType.ArcaneDust, dustGain);
                EmitMeta(MetaEventType.DungeonCleared, 4, effDmg, $"仙盟魔尊实机讨伐：伤害 {effDmg:N0}！魂晶+{soulGain} 盟贡+{contribGain}");
            }
            SaveDirty = true;
        }
    }
}
