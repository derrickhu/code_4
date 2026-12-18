using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>JsonUtility 友好的可扩展整数扩展槽（供未来新系统/赛季/限时活动持久化而无需频繁破坏主存档结构）。</summary>
    [Serializable]
    public struct SaveIntEntry
    {
        public string Key;
        public int Value;
        public bool MonotonicMax; // true 表示云端冲突合档时严格取两者最大值（如累计进度/等级/最高分）
    }

    /// <summary>JsonUtility 友好的可扩展字符串扩展槽。</summary>
    [Serializable]
    public struct SaveStringEntry
    {
        public string Key;
        public string Value;
    }

    /// <summary>
    /// 版本化根存档数据（严格遵守 Unity JsonUtility 序列化规则：仅使用 public 字段、定长数组与 List，零 Dictionary）。
    /// 支持本地原子存盘、SaveMigrator 幂等版本号迁移、可扩展模块包以及 CloudBase 云存档双向冲突合并。
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 4;

        public int Version = CurrentVersion;
        public long CreatedUtcSec;
        public long LastSaveUtcSec;
        public int LastDailyResetDay; // UTC+8 自然日序号 (YYYYMMDD)

        // 1. 关卡与成长核心进度
        public int StageIndex = 1;
        public int WaveInStage = 0;
        public int HighestStageCleared = 0;
        public int HeroLevel = 1;
        public int HeroExp = 0;
        public int RealmLevel = 0;      // 0..23（凡胎初阶 -> 剑仙圆满）
        public int HighestPower = 0;

        // 2. 9 种货币背包（按 CurrencyType 枚举索引）
        public int[] Currencies = new int[9];

        // 3. 装备与槽位强化（12 槽位强化等级 100% 换装继承）
        public EquipItem[] Equipped = new EquipItem[12];
        public int[] SlotEnhanceLevels = new int[12];

        // 4. 八卦炼魂炉状态（含 20 级炉阶与防非酋双保底计数）
        public int ForgeLevel = 1;
        public long ForgeUpgradeFinishUtcSec = 0; // >0 表示正在升级倒计时中
        public int ForgeEpicPity = 0;
        public int ForgeLegPity = 0;

        // 5. 武学心法、15招神技秘籍池、视觉变身符文与 3 套流派预设（全部 100% JsonUtility 友好扁平数组）
        public int ActiveSpecIndex = 0; // 0=狂刃 1=墨风 2=霸体
        public int ActivePresetIndex = 0; // 0..2
        public int[] SkillLevels = new int[] { 1, 1, 1, 1, 1 };
        public int[] SkillRunes = new int[] { 0, 0, 0, 0, 0 };
        public int[] EquippedSkillIds = new int[] { 0, 1, 2, 3, 4 }; // 5 个主动槽位当前装配的神技 ID（0..14）
        public int[] OwnedSkillStars = new int[15];                  // 15 招神技星级（0=未习得，1..5=已习得星级）
        public int[] OwnedSkillShards = new int[15];                 // 15 招神技升星残页
        public int[] OwnedSkillLevels = new int[15];                 // 15 招神技各自等级（1..20，0..4 与 SkillLevels 镜像同步）
        public int[] OwnedSkillRunes = new int[15];                  // 15 招神技各自装配的视觉变身符文（0..2）
        public int[] PresetSkillIds = new int[] { 0, 1, 2, 3, 4, 0, 1, 2, 3, 4, 0, 1, 2, 3, 4 }; // 3 套预设 × 5 槽装配神技 ID
        public int SkillGachaPityEpic = 0;                           // 藏经阁 10 抽保底史诗+ 神技计数
        public int SkillGachaPityLeg = 0;                            // 藏经阁 30 抽保底传说/神话神技计数
        public int TotalSkillDraws = 0;                              // 藏经阁累计参悟次数
        public int[] RuneLevels = new int[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }; // 5核心技×3符文各自等级
        public int[] RuneShards = new int[15];
        public int EngravingPityCounter = 0;
        public int DailyFreeEngravingLeft = 2;
        public bool SkipEngravingAnim = false;
        public int[] BlessingPoints = new int[8]; // 经脉赐福 8 大属性加点
        public int[] TalentNodeLevels = new int[36]; // 3系 × 12节点
        public int[] PresetSpecs = new int[] { 0, 1, 2 };
        public int[] PresetRunes = new int[15]; // 3预设 × 5技能符文

        // 6. 剑灵拥有、等级、升星碎片与上阵（2 槽）
        public int[] EquippedSpiritIds = new int[] { -1, -1 };
        public List<int> OwnedSpiritIds = new List<int>();
        public List<int> OwnedSpiritStars = new List<int>();
        public List<int> OwnedSpiritShards = new List<int>();
        public List<int> OwnedSpiritLevels = new List<int>();
        public int SpiritPityCounter = 0;
        public int SpiritOrangePity = 0;
        public bool StarterSpiritGifted = false; // 解锁剑灵阁首次赠送【青霜剑灵】+ 唤灵符×3 幂等位

        // 6.5 灵脉洞穴：探矿、6槽打磨队列与5座共鸣灵阵
        public int CavernStamina = 30;
        public int DailyCavernRefillLeft = 3;
        public int CavernLevel = 1;
        public int CavernExp = 0;
        public int PolishLevel = 1;
        public int PolishExp = 0;
        public int[] CrystalQueueRarity = new int[6];   // 0=空 1..5=蓝/紫/橙/红/古
        public int[] CrystalQueueProgress = new int[6]; // 0..40 打磨进度
        public int[] ResonatedCrystalTier = new int[5]; // 5座灵阵槽已共鸣灵晶品阶
        public int[] ResonatedCrystalPower = new int[5];// 5座灵阵槽已共鸣战力值
        public bool SkipCavernAnim = false;

        // 7. 主线任务链、功能解锁与统计
        public int CurrentQuestIndex = 0;
        public int CurrentQuestProgress = 0;
        public int UnlockedFeatureMask = 0; // bitmask of FeatureId
        public int SeenGuidesMask = 0;      // bitmask of GuideTopic（首次进入各功能自然迎新气泡已读记录）
        public int TotalKills = 0;
        public int TotalDrops = 0;
        public int TotalSalvages = 0;
        public int TotalCrafts = 0;
        public int TotalEnhances = 0;
        public int TotalShopClaims = 0;
        public int TotalDungeonRuns = 0;
        public int TotalCavernExplores = 0;
        public int TotalSpiritSummons = 0;
        public int TotalArenaBattles = 0;
        public int TotalGuildDonates = 0;

        // 8. 宗门图鉴、妖魔图鉴、签到、7 日目标、成就、副本每日次数与坊市状态
        public List<string> UnlockedCodexKeys = new List<string>();
        public List<int> UnlockedBestiaryIds = new List<int>();
        public int SignInDaysClaimed = 0;
        public bool SignedInToday = false;
        public int ClaimedAchievementMask = 0;
        public int ClaimedSevenDayMask = 0;
        public int[] DailyDungeonLeft = new int[] { 2, 2, 0, 5 }; // 红晶矿洞/妖王悬赏/无尽剑塔(无限)/演武试炼
        public int[] DungeonClearedTier = new int[4];             // 各秘境已手动首通最高层级（0=未首通，严禁直接扫荡！）
        public int EndlessTowerFloor = 0;
        public int DailyShopRefreshLeft = 2;
        public int[] DailyShopBought = new int[6];
        public int ClaimedMilestonePackMask = 0;
        public int DailyFreeShopClaimedMask = 0;

        // 9. 仙盟（公会）与演武场（竞技场）深度成长数据（对齐《无尽宝藏》全系统！）
        public string GuildName = "侠客仙盟";
        public int GuildLevel = 1;
        public int GuildExp = 0;
        public int GuildContrib = 160;
        public int DailyGuildDonateLeft = 3;
        public int DailyGuildBossLeft = 2;
        public int GuildBossBestDamage = 0;
        public int[] GuildTechLevels = new int[4];       // 0盟威攻击 1盟佑气血 2盟锋暴击 3盟运爆率
        public int[] DailyGuildShopBought = new int[4];

        public int ArenaScore = 1000;
        public int ArenaRank = 188;
        public int ArenaHonor = 120;
        public int[] DailyArenaShopBought = new int[4];

        // 10. 自动挂机设置、洗炼与兑换码统计、音效与全 IAA 累计特权
        public AutoBattleSettings AutoSettings = new AutoBattleSettings();
        public int TotalAdWatches = 0;
        public long SpeedPrivilegeUntilUtcSec = 0;
        public long BossBlessingUntilUtcSec = 0; // 首领惜败观影激活【宗师护佑】（10分钟 全攻血+25%）
        public bool BossBlessingActive = false;  // 由 GameSession 实时同步供纯函数 StatAggregator 读取
        public int TotalReforges = 0;
        public int DailyFreeReforgeLeft = 2;
        public int RedeemedCodeMask = 0;
        public bool AudioMuted = false;
        public List<string> ClaimedLiveOpsEventIds = new List<string>();

        // 11. 长线扩展模块键值包（100% JsonUtility 友好，支持未来新增赛季/法宝/坐骑/限时活动零侵入持久化与自动合档）
        public List<SaveIntEntry> ExtensionInts = new List<SaveIntEntry>();
        public List<SaveStringEntry> ExtensionStrings = new List<SaveStringEntry>();

        public int GetExtInt(string key, int defaultValue = 0)
        {
            if (string.IsNullOrEmpty(key) || ExtensionInts == null) return defaultValue;
            for (int i = 0; i < ExtensionInts.Count; i++)
                if (string.Equals(ExtensionInts[i].Key, key, StringComparison.Ordinal))
                    return ExtensionInts[i].Value;
            return defaultValue;
        }

        public void SetExtInt(string key, int value, bool monotonicMax = true)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (ExtensionInts == null) ExtensionInts = new List<SaveIntEntry>();
            for (int i = 0; i < ExtensionInts.Count; i++)
            {
                if (string.Equals(ExtensionInts[i].Key, key, StringComparison.Ordinal))
                {
                    ExtensionInts[i] = new SaveIntEntry { Key = key, Value = value, MonotonicMax = monotonicMax };
                    return;
                }
            }
            ExtensionInts.Add(new SaveIntEntry { Key = key, Value = value, MonotonicMax = monotonicMax });
        }

        public int AddExtInt(string key, int delta, bool monotonicMax = true)
        {
            int next = GetExtInt(key, 0) + delta;
            SetExtInt(key, next, monotonicMax);
            return next;
        }

        public string GetExtString(string key, string defaultValue = "")
        {
            if (string.IsNullOrEmpty(key) || ExtensionStrings == null) return defaultValue;
            for (int i = 0; i < ExtensionStrings.Count; i++)
                if (string.Equals(ExtensionStrings[i].Key, key, StringComparison.Ordinal))
                    return ExtensionStrings[i].Value ?? defaultValue;
            return defaultValue;
        }

        public void SetExtString(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (ExtensionStrings == null) ExtensionStrings = new List<SaveStringEntry>();
            for (int i = 0; i < ExtensionStrings.Count; i++)
            {
                if (string.Equals(ExtensionStrings[i].Key, key, StringComparison.Ordinal))
                {
                    ExtensionStrings[i] = new SaveStringEntry { Key = key, Value = value ?? "" };
                    return;
                }
            }
            ExtensionStrings.Add(new SaveStringEntry { Key = key, Value = value ?? "" });
        }

        public static SaveData CreateFresh(long nowUtcSec, int dayKey)
        {
            var s = new SaveData
            {
                Version = CurrentVersion,
                CreatedUtcSec = nowUtcSec,
                LastSaveUtcSec = nowUtcSec,
                LastDailyResetDay = dayKey,
                StageIndex = 1,
                WaveInStage = 0,
                HeroLevel = 1,
                ForgeLevel = 1
            };
            // 1:1 对标《无尽宝藏》开局赠送 500 魂晶：进游戏即可畅爽连放技能砍怪约 20 分钟，彻底理解「花魂晶放技能」直觉循环！
            s.Currencies[(int)CurrencyType.Gold] = 100;
            s.Currencies[(int)CurrencyType.ArcaneDust] = 20;
            s.Currencies[(int)CurrencyType.SoulStone] = 500;
            s.Currencies[(int)CurrencyType.Jade] = 80;
            s.Currencies[(int)CurrencyType.SpeedupTicket] = 3;
            return s;
        }

        public void EnsureArrayIntegrity()
        {
            if (Currencies == null || Currencies.Length < 9)
            {
                var next = new int[9];
                if (Currencies != null) Array.Copy(Currencies, next, Math.Min(Currencies.Length, 9));
                Currencies = next;
            }
            if (Equipped == null || Equipped.Length != 12)
            {
                var next = new EquipItem[12];
                if (Equipped != null) Array.Copy(Equipped, next, Math.Min(Equipped.Length, 12));
                Equipped = next;
            }
            if (SlotEnhanceLevels == null || SlotEnhanceLevels.Length != 12)
            {
                var next = new int[12];
                if (SlotEnhanceLevels != null) Array.Copy(SlotEnhanceLevels, next, Math.Min(SlotEnhanceLevels.Length, 12));
                SlotEnhanceLevels = next;
            }
            if (SkillLevels == null || SkillLevels.Length != 5) SkillLevels = new int[] { 1, 1, 1, 1, 1 };
            if (SkillRunes == null || SkillRunes.Length != 5) SkillRunes = new int[] { 0, 0, 0, 0, 0 };
            if (EquippedSkillIds == null || EquippedSkillIds.Length != 5)
                EquippedSkillIds = new int[] { 0, 1, 2, 3, 4 };
            if (OwnedSkillStars == null || OwnedSkillStars.Length != 15)
            {
                var next = new int[15];
                if (OwnedSkillStars != null) Array.Copy(OwnedSkillStars, next, Math.Min(OwnedSkillStars.Length, 15));
                OwnedSkillStars = next;
            }
            if (OwnedSkillStars[0] < 1) OwnedSkillStars[0] = 1; // 初始必拥【破空焰斩】
            if (OwnedSkillShards == null || OwnedSkillShards.Length != 15)
            {
                var next = new int[15];
                if (OwnedSkillShards != null) Array.Copy(OwnedSkillShards, next, Math.Min(OwnedSkillShards.Length, 15));
                OwnedSkillShards = next;
            }
            if (OwnedSkillLevels == null || OwnedSkillLevels.Length != 15)
            {
                var next = new int[15];
                for (int i = 0; i < 15; i++) next[i] = 1;
                if (OwnedSkillLevels != null) Array.Copy(OwnedSkillLevels, next, Math.Min(OwnedSkillLevels.Length, 15));
                for (int i = 0; i < 5; i++) next[i] = Math.Max(1, Math.Max(next[i], SkillLevels[i]));
                OwnedSkillLevels = next;
            }
            else
            {
                for (int i = 0; i < 15; i++) if (OwnedSkillLevels[i] < 1) OwnedSkillLevels[i] = 1;
                for (int i = 0; i < 5; i++)
                {
                    int m = Math.Max(1, Math.Max(OwnedSkillLevels[i], SkillLevels[i]));
                    OwnedSkillLevels[i] = m;
                    SkillLevels[i] = m;
                }
            }
            if (OwnedSkillRunes == null || OwnedSkillRunes.Length != 15)
            {
                var next = new int[15];
                if (OwnedSkillRunes != null) Array.Copy(OwnedSkillRunes, next, Math.Min(OwnedSkillRunes.Length, 15));
                for (int i = 0; i < 5; i++) next[i] = Math.Clamp(SkillRunes[i], 0, 2);
                OwnedSkillRunes = next;
            }
            bool presetSkillsBad = PresetSkillIds == null || PresetSkillIds.Length != 15;
            if (!presetSkillsBad)
            {
                // 根治旧档因 new int[15] 默认全 0 导致三套流派方案全显示「破空焰斩 ×5」的实机 Bug
                for (int p = 0; p < 3; p++)
                {
                    bool allSameZero = true;
                    for (int s = 0; s < 5; s++)
                    {
                        if (PresetSkillIds[p * 5 + s] != 0) { allSameZero = false; break; }
                    }
                    if (allSameZero) { presetSkillsBad = true; break; }
                }
            }
            if (presetSkillsBad)
            {
                PresetSkillIds = new int[15];
                for (int p = 0; p < 3; p++)
                    for (int s = 0; s < 5; s++)
                        PresetSkillIds[p * 5 + s] = s;
            }
            // 防老档/异常档把未拥有或重复技能装入槽位：保持合法 0..14 且无重复
            for (int s = 0; s < 5; s++)
            {
                int id = EquippedSkillIds[s];
                if (id < 0 || id >= 15) EquippedSkillIds[s] = s;
            }
            if (RuneLevels == null || RuneLevels.Length != 15)
            {
                RuneLevels = new int[15];
                for (int i = 0; i < 15; i++) RuneLevels[i] = 1;
            }
            if (RuneShards == null || RuneShards.Length != 15) RuneShards = new int[15];
            if (BlessingPoints == null || BlessingPoints.Length != 8) BlessingPoints = new int[8];
            if (TalentNodeLevels == null || TalentNodeLevels.Length != 36) TalentNodeLevels = new int[36];
            if (PresetSpecs == null || PresetSpecs.Length != 3) PresetSpecs = new int[] { 0, 1, 2 };
            if (PresetRunes == null || PresetRunes.Length != 15)
            {
                PresetRunes = new int[] { 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 0, 0, 0, 0, 0 };
            }
            else
            {
                bool allZeroRunes = true;
                for (int i = 0; i < 15; i++) if (PresetRunes[i] != 0) { allZeroRunes = false; break; }
                if (allZeroRunes) PresetRunes = new int[] { 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 0, 0, 0, 0, 0 };
            }
            if (EquippedSpiritIds == null || EquippedSpiritIds.Length != 2) EquippedSpiritIds = new int[] { -1, -1 };
            if (DailyDungeonLeft == null || DailyDungeonLeft.Length != 4) DailyDungeonLeft = new int[] { 2, 2, 0, 5 };
            if (DungeonClearedTier == null || DungeonClearedTier.Length != 4) DungeonClearedTier = new int[4];
            if (EndlessTowerFloor > DungeonClearedTier[2]) DungeonClearedTier[2] = EndlessTowerFloor;
            if (DailyShopBought == null || DailyShopBought.Length != 6) DailyShopBought = new int[6];
            if (OwnedSpiritIds == null) OwnedSpiritIds = new List<int>();
            if (OwnedSpiritStars == null) OwnedSpiritStars = new List<int>();
            if (OwnedSpiritShards == null) OwnedSpiritShards = new List<int>();
            if (OwnedSpiritLevels == null) OwnedSpiritLevels = new List<int>();
            while (OwnedSpiritStars.Count < OwnedSpiritIds.Count) OwnedSpiritStars.Add(1);
            while (OwnedSpiritShards.Count < OwnedSpiritIds.Count) OwnedSpiritShards.Add(0);
            while (OwnedSpiritLevels.Count < OwnedSpiritIds.Count) OwnedSpiritLevels.Add(1);
            if (CrystalQueueRarity == null || CrystalQueueRarity.Length != 6) CrystalQueueRarity = new int[6];
            if (CrystalQueueProgress == null || CrystalQueueProgress.Length != 6) CrystalQueueProgress = new int[6];
            if (ResonatedCrystalTier == null || ResonatedCrystalTier.Length != 5) ResonatedCrystalTier = new int[5];
            if (ResonatedCrystalPower == null || ResonatedCrystalPower.Length != 5) ResonatedCrystalPower = new int[5];
            if (CavernLevel < 1) CavernLevel = 1;
            if (PolishLevel < 1) PolishLevel = 1;
            if (UnlockedCodexKeys == null) UnlockedCodexKeys = new List<string>();
            if (UnlockedBestiaryIds == null) UnlockedBestiaryIds = new List<int>();
            if (string.IsNullOrEmpty(GuildName) || GuildName == "墨剑仙盟" || GuildName == "墨火仙盟") GuildName = "侠客仙盟";
            if (GuildLevel < 1) GuildLevel = 1;
            if (GuildTechLevels == null || GuildTechLevels.Length != 4) GuildTechLevels = new int[4];
            if (DailyGuildShopBought == null || DailyGuildShopBought.Length != 4) DailyGuildShopBought = new int[4];
            if (DailyArenaShopBought == null || DailyArenaShopBought.Length != 4) DailyArenaShopBought = new int[4];
            if (ArenaRank <= 0) ArenaRank = 188;
            if (ArenaScore <= 0) ArenaScore = 1000;
            if (AutoSettings == null) AutoSettings = new AutoBattleSettings();
            if (AutoSettings.SoulCrystalMultiplier < 1 || AutoSettings.SoulCrystalMultiplier > 10)
                AutoSettings.SoulCrystalMultiplier = 1;
            if (ClaimedLiveOpsEventIds == null) ClaimedLiveOpsEventIds = new List<string>();
            if (ExtensionInts == null) ExtensionInts = new List<SaveIntEntry>();
            if (ExtensionStrings == null) ExtensionStrings = new List<SaveStringEntry>();
        }

        /// <summary>
        /// 云端/双端冲突择优合并纯逻辑真源（0 UnityEngine 依赖，供 SaveManager 与单元测试共用）：
        /// 优先更高通关 -> 更高境界 -> 更高世界之树等级 -> 更高战力 -> 更多击杀；
        /// 同步单调保留世界之树等级、活跃中/更早完工的升级倒计时以及全部只增不减账号位，彻底杜绝 Lv.2→3 倒计时被并发云快照重置归零！
        /// </summary>
        public static SaveData MergeConflict(SaveData local, SaveData cloud)
        {
            if (local == null) return cloud;
            if (cloud == null) return local;

            SaveData winner;
            SaveData other;
            if (cloud.HighestStageCleared != local.HighestStageCleared)
            {
                winner = cloud.HighestStageCleared > local.HighestStageCleared ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else if (cloud.RealmLevel != local.RealmLevel)
            {
                winner = cloud.RealmLevel > local.RealmLevel ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else if (cloud.ForgeLevel != local.ForgeLevel)
            {
                winner = cloud.ForgeLevel > local.ForgeLevel ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else if (cloud.HighestPower != local.HighestPower)
            {
                winner = cloud.HighestPower > local.HighestPower ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else if (cloud.TotalKills != local.TotalKills)
            {
                winner = cloud.TotalKills > local.TotalKills ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else if (cloud.CurrentQuestIndex != local.CurrentQuestIndex)
            {
                winner = cloud.CurrentQuestIndex > local.CurrentQuestIndex ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else if (cloud.SignInDaysClaimed != local.SignInDaysClaimed)
            {
                winner = cloud.SignInDaysClaimed > local.SignInDaysClaimed ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else
            {
                // 关键防回滚：全部主进度指标相同时默认保留本地最新实时态，绝不让旧云快照覆盖刚完成的签到/任务！
                winner = local.LastSaveUtcSec >= cloud.LastSaveUtcSec ? local : cloud;
                other = ReferenceEquals(winner, local) ? cloud : local;
            }

            if (other.ForgeLevel > winner.ForgeLevel)
            {
                winner.ForgeLevel = other.ForgeLevel;
                winner.ForgeUpgradeFinishUtcSec = other.ForgeUpgradeFinishUtcSec;
            }
            else if (other.ForgeLevel == winner.ForgeLevel)
            {
                if (winner.ForgeUpgradeFinishUtcSec <= 0 && other.ForgeUpgradeFinishUtcSec > 0)
                    winner.ForgeUpgradeFinishUtcSec = other.ForgeUpgradeFinishUtcSec;
                else if (winner.ForgeUpgradeFinishUtcSec > 0 && other.ForgeUpgradeFinishUtcSec > 0)
                    winner.ForgeUpgradeFinishUtcSec = Math.Min(winner.ForgeUpgradeFinishUtcSec, other.ForgeUpgradeFinishUtcSec);
            }

            // 防签到/主线任务被云同步旧快照静默回滚（彻底根治“宗门签到要签两次才生效”Bug！）
            winner.SignInDaysClaimed = Math.Max(winner.SignInDaysClaimed, other.SignInDaysClaimed);
            if (winner.LastDailyResetDay == other.LastDailyResetDay)
            {
                winner.SignedInToday = winner.SignedInToday || other.SignedInToday;
            }
            else if (other.LastDailyResetDay > winner.LastDailyResetDay)
            {
                winner.LastDailyResetDay = other.LastDailyResetDay;
                winner.SignedInToday = other.SignedInToday;
            }
            if (other.CurrentQuestIndex > winner.CurrentQuestIndex)
            {
                winner.CurrentQuestIndex = other.CurrentQuestIndex;
                winner.CurrentQuestProgress = other.CurrentQuestProgress;
            }
            else if (other.CurrentQuestIndex == winner.CurrentQuestIndex)
            {
                winner.CurrentQuestProgress = Math.Max(winner.CurrentQuestProgress, other.CurrentQuestProgress);
            }
            winner.TotalKills = Math.Max(winner.TotalKills, other.TotalKills);
            winner.TotalDrops = Math.Max(winner.TotalDrops, other.TotalDrops);
            winner.TotalSalvages = Math.Max(winner.TotalSalvages, other.TotalSalvages);
            winner.TotalCrafts = Math.Max(winner.TotalCrafts, other.TotalCrafts);
            winner.TotalEnhances = Math.Max(winner.TotalEnhances, other.TotalEnhances);

            winner.UnlockedFeatureMask |= other.UnlockedFeatureMask;
            winner.SeenGuidesMask |= other.SeenGuidesMask;
            winner.StarterSpiritGifted |= other.StarterSpiritGifted;
            winner.ClaimedAchievementMask |= other.ClaimedAchievementMask;
            winner.ClaimedSevenDayMask |= other.ClaimedSevenDayMask;
            winner.ClaimedMilestonePackMask |= other.ClaimedMilestonePackMask;
            winner.RedeemedCodeMask |= other.RedeemedCodeMask;
            winner.TotalAdWatches = Math.Max(winner.TotalAdWatches, other.TotalAdWatches);
            winner.SpeedPrivilegeUntilUtcSec = Math.Max(winner.SpeedPrivilegeUntilUtcSec, other.SpeedPrivilegeUntilUtcSec);
            winner.BossBlessingUntilUtcSec = Math.Max(winner.BossBlessingUntilUtcSec, other.BossBlessingUntilUtcSec);
            winner.BossBlessingActive = winner.BossBlessingActive || other.BossBlessingActive;
            winner.GuildBossBestDamage = Math.Max(winner.GuildBossBestDamage, other.GuildBossBestDamage);
            winner.TotalShopClaims = Math.Max(winner.TotalShopClaims, other.TotalShopClaims);
            winner.TotalDungeonRuns = Math.Max(winner.TotalDungeonRuns, other.TotalDungeonRuns);
            winner.EndlessTowerFloor = Math.Max(winner.EndlessTowerFloor, other.EndlessTowerFloor);
            if (winner.DungeonClearedTier == null || winner.DungeonClearedTier.Length != 4) winner.DungeonClearedTier = new int[4];
            if (other.DungeonClearedTier != null && other.DungeonClearedTier.Length == 4)
            {
                for (int i = 0; i < 4; i++)
                    winner.DungeonClearedTier[i] = Math.Max(winner.DungeonClearedTier[i], other.DungeonClearedTier[i]);
            }
            winner.TotalCavernExplores = Math.Max(winner.TotalCavernExplores, other.TotalCavernExplores);
            winner.TotalSpiritSummons = Math.Max(winner.TotalSpiritSummons, other.TotalSpiritSummons);
            winner.TotalSkillDraws = Math.Max(winner.TotalSkillDraws, other.TotalSkillDraws);
            winner.EnsureArrayIntegrity();
            other.EnsureArrayIntegrity();
            for (int i = 0; i < 15; i++)
            {
                winner.OwnedSkillStars[i] = Math.Max(winner.OwnedSkillStars[i], other.OwnedSkillStars[i]);
                winner.OwnedSkillShards[i] = Math.Max(winner.OwnedSkillShards[i], other.OwnedSkillShards[i]);
                winner.OwnedSkillLevels[i] = Math.Max(winner.OwnedSkillLevels[i], other.OwnedSkillLevels[i]);
                winner.RuneLevels[i] = Math.Max(winner.RuneLevels[i], other.RuneLevels[i]);
                winner.RuneShards[i] = Math.Max(winner.RuneShards[i], other.RuneShards[i]);
            }
            for (int i = 0; i < 5; i++)
                winner.SkillLevels[i] = Math.Max(winner.SkillLevels[i], winner.OwnedSkillLevels[i]);
            winner.TotalArenaBattles = Math.Max(winner.TotalArenaBattles, other.TotalArenaBattles);
            winner.TotalGuildDonates = Math.Max(winner.TotalGuildDonates, other.TotalGuildDonates);
            if (winner.UnlockedBestiaryIds == null) winner.UnlockedBestiaryIds = new List<int>();
            if (other.UnlockedBestiaryIds != null)
            {
                for (int i = 0; i < other.UnlockedBestiaryIds.Count; i++)
                {
                    int bid = other.UnlockedBestiaryIds[i];
                    if (!winner.UnlockedBestiaryIds.Contains(bid))
                        winner.UnlockedBestiaryIds.Add(bid);
                }
            }
            if (winner.ExtensionInts == null) winner.ExtensionInts = new List<SaveIntEntry>();
            if (other.ExtensionInts != null)
            {
                for (int i = 0; i < other.ExtensionInts.Count; i++)
                {
                    var oe = other.ExtensionInts[i];
                    if (string.IsNullOrEmpty(oe.Key)) continue;
                    int found = -1;
                    for (int j = 0; j < winner.ExtensionInts.Count; j++)
                        if (string.Equals(winner.ExtensionInts[j].Key, oe.Key, StringComparison.Ordinal)) { found = j; break; }
                    if (found < 0)
                    {
                        winner.ExtensionInts.Add(oe);
                    }
                    else if (winner.ExtensionInts[found].MonotonicMax || oe.MonotonicMax)
                    {
                        var we = winner.ExtensionInts[found];
                        we.Value = Math.Max(we.Value, oe.Value);
                        we.MonotonicMax = true;
                        winner.ExtensionInts[found] = we;
                    }
                }
            }
            if (winner.ExtensionStrings == null) winner.ExtensionStrings = new List<SaveStringEntry>();
            if (other.ExtensionStrings != null)
            {
                for (int i = 0; i < other.ExtensionStrings.Count; i++)
                {
                    var os = other.ExtensionStrings[i];
                    if (string.IsNullOrEmpty(os.Key)) continue;
                    bool exists = false;
                    for (int j = 0; j < winner.ExtensionStrings.Count; j++)
                        if (string.Equals(winner.ExtensionStrings[j].Key, os.Key, StringComparison.Ordinal)) { exists = true; break; }
                    if (!exists) winner.ExtensionStrings.Add(os);
                }
            }
            return winner;
        }
    }
}
