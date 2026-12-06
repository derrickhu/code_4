using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 幂等版本化存档迁移管道（支持 180 天+ 长线运营不断加系统而不炸老存档）：
    /// 每次读取本地档、云端档或老版本快照后统一流经 MigrateToCurrent(save)，
    /// 按 v1 → v2 → v3 → v4 顺序补齐结构、清洗历史遗留文案、回填累计统计基线并升级版本号。
    /// </summary>
    public static class SaveMigrator
    {
        public static bool MigrateToCurrent(SaveData save)
        {
            if (save == null) return false;
            save.EnsureArrayIntegrity();
            int startVersion = save.Version;

            if (save.Version < 2)
            {
                // v1 -> v2: 补齐自动分解默认开启与灵脉基础等级
                if (save.CavernLevel < 1) save.CavernLevel = 1;
                if (save.PolishLevel < 1) save.PolishLevel = 1;
                save.Version = 2;
            }

            if (save.Version < 3)
            {
                // v2 -> v3: 统一仙盟默认名称、补齐演武场与仙盟初始值
                if (string.IsNullOrEmpty(save.GuildName) || save.GuildName == "墨剑仙盟" || save.GuildName == "墨火仙盟")
                    save.GuildName = "侠客仙盟";
                if (save.ArenaRank <= 0) save.ArenaRank = 188;
                if (save.ArenaScore <= 0) save.ArenaScore = 1000;
                save.Version = 3;
            }

            if (save.Version < 4)
            {
                // v3 -> v4: 补齐系统联动累计计数基线（确保老玩家平滑接入 44 步+无尽主线零软锁）与扩展模块包
                int shopFallback = CountBits(save.DailyFreeShopClaimedMask);
                for (int i = 0; i < save.DailyShopBought.Length; i++) shopFallback += Math.Max(0, save.DailyShopBought[i]);
                save.TotalShopClaims = Math.Max(save.TotalShopClaims, shopFallback);

                int dungFallback = Math.Max(0, 2 - save.DailyDungeonLeft[0])
                                 + Math.Max(0, 2 - save.DailyDungeonLeft[1])
                                 + Math.Max(0, save.EndlessTowerFloor);
                save.TotalDungeonRuns = Math.Max(save.TotalDungeonRuns, dungFallback);

                int cavFallback = Math.Max(0, (save.CavernLevel - 1) * 3 + save.CavernExp);
                save.TotalCavernExplores = Math.Max(save.TotalCavernExplores, cavFallback);

                int spFallback = Math.Max(0, save.OwnedSpiritIds.Count - (save.StarterSpiritGifted ? 1 : 0))
                               + Math.Max(0, save.SpiritPityCounter);
                save.TotalSpiritSummons = Math.Max(save.TotalSpiritSummons, spFallback);

                int arenaFallback = Math.Max(0, 5 - save.DailyDungeonLeft[3]) + (save.ArenaScore != 1000 ? 1 : 0);
                save.TotalArenaBattles = Math.Max(save.TotalArenaBattles, arenaFallback);

                int guildFallback = Math.Max(0, 3 - save.DailyGuildDonateLeft) + (save.GuildLevel > 1 || save.GuildExp > 0 ? 1 : 0);
                save.TotalGuildDonates = Math.Max(save.TotalGuildDonates, guildFallback);

                save.Version = SaveData.CurrentVersion;
            }

            save.EnsureArrayIntegrity();
            return save.Version != startVersion;
        }

        static int CountBits(int mask)
        {
            int c = 0;
            uint v = (uint)mask;
            while (v != 0) { c += (int)(v & 1u); v >>= 1; }
            return c;
        }
    }
}
