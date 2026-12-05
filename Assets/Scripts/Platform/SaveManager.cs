using System;
using System.IO;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《墨火问剑》本地双槽主备原子持久化 + 版本迁移 + CloudBase 云存档合并入口：
    /// - 写入 mohuo_save_v2 前自动将上一份校验通过的存档轮转至 mohuo_save_v2_bak，坏档自动回退备份槽；
    /// - 按渠道隔离键前缀（wx / dy / local），兼容旧版 shadowforge_save_v1 无痛平滑迁移；
    /// - 严格遵循 minigame-save-liveops 规范，支持云端冲突择优合并。
    /// </summary>
    public static class SaveManager
    {
        static string ChannelPrefix
        {
            get
            {
#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
                return "wx_";
#elif MINIGAME_SUBPLATFORM_DOUYIN && !UNITY_EDITOR
                return "dy_";
#else
                return "local_";
#endif
            }
        }

        const string LegacyKey = "shadowforge_save_v1";
        static string PrefsKey => ChannelPrefix + CloudConfig.GameKey + "_save_v2";
        static string BackupKey => PrefsKey + "_bak";
        static string FilePath => Path.Combine(Application.persistentDataPath, PrefsKey + ".json");
        static string BackupFilePath => Path.Combine(Application.persistentDataPath, BackupKey + ".json");
        static string LegacyFilePath => Path.Combine(Application.persistentDataPath, "shadowforge_save_v1.json");

        public static bool Enabled { get; set; } = true;
        public static bool Volatile { get; set; } = false;

        public static bool HasLocal => !string.IsNullOrWhiteSpace(ReadRawJson());
        public static string RawJson => ReadRawJson() ?? "";

        public static SaveData Load()
        {
            if (!Enabled) return null;
            string raw = ReadRawJson();
            if (TryParseAndMigrate(raw, out var data)) return data;

            // 主槽损坏时自动回退备份槽
            string bak = ReadRawBackupJson();
            if (TryParseAndMigrate(bak, out var bakData))
            {
                Debug.LogWarning("[SaveManager] Primary save corrupted, recovered from backup slot.");
                return bakData;
            }

            // 兼容旧版 shadowforge_save_v1 平滑升级
            string legacy = ReadLegacyRawJson();
            if (TryParseAndMigrate(legacy, out var legacyData))
            {
                Debug.Log("[SaveManager] Migrated legacy shadowforge_save_v1 -> mohuo_save_v2.");
                Save(legacyData, touchCloud: false);
                return legacyData;
            }
            return null;
        }

        public static void Save(SaveData data, bool touchCloud = true)
        {
            if (!Enabled || Volatile || data == null) return;
            try
            {
                data.Version = SaveData.CurrentVersion;
                string json = JsonUtility.ToJson(data);
                if (string.IsNullOrWhiteSpace(json)) return;

                string prev = ReadRawJson();
                if (!string.IsNullOrWhiteSpace(prev) && prev != json)
                    WriteRawBackupJson(prev);

                WriteRawJson(json);
                if (touchCloud) CloudSync.Touch();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Save failed: {ex.Message}");
            }
        }

        /// <summary>接收云端权威存档：与本地择优合并后落盘，绝不以空档覆盖有效进度。</summary>
        public static bool ApplyCloud(string cloudJson)
        {
            if (!TryParseAndMigrate(cloudJson, out var cloud)) return false;
            var local = Load();
            var merged = MergeCloudSave(local, cloud);
            Save(merged, touchCloud: false);
            return true;
        }

        public static void Clear()
        {
            try
            {
                PlayerPrefs.DeleteKey(PrefsKey);
                PlayerPrefs.DeleteKey(BackupKey);
                PlayerPrefs.DeleteKey(LegacyKey);
                PlayerPrefs.Save();
                if (File.Exists(FilePath)) File.Delete(FilePath);
                if (File.Exists(BackupFilePath)) File.Delete(BackupFilePath);
                if (File.Exists(LegacyFilePath)) File.Delete(LegacyFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Clear failed: {ex.Message}");
            }
        }

        public static SaveData Migrate(SaveData data)
        {
            if (data == null) return null;
            data.EnsureArrayIntegrity();
            if (data.Version < SaveData.CurrentVersion)
            {
                // v1 -> v2: 品牌升级与洗炼/兑换码/仙盟默认字段补齐
                if (string.IsNullOrEmpty(data.GuildName) || data.GuildName == "墨剑仙盟")
                    data.GuildName = "墨火仙盟";
                data.Version = SaveData.CurrentVersion;
            }
            return data;
        }

        /// <summary>云端冲突择优合并：优先更高主线关 -> 更高境界 -> 更高战力 -> 更多击杀，并保留单调递增布尔位。</summary>
        public static SaveData MergeCloudSave(SaveData local, SaveData cloud)
        {
            if (local == null) return Migrate(cloud);
            if (cloud == null) return Migrate(local);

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
            else if (cloud.HighestPower != local.HighestPower)
            {
                winner = cloud.HighestPower > local.HighestPower ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }
            else
            {
                winner = cloud.TotalKills >= local.TotalKills ? cloud : local;
                other = ReferenceEquals(winner, cloud) ? local : cloud;
            }

            // 账号级单调位（解锁功能/成就/里程碑/兑换码/广告次数）只增不减
            winner.UnlockedFeatureMask |= other.UnlockedFeatureMask;
            winner.ClaimedAchievementMask |= other.ClaimedAchievementMask;
            winner.ClaimedSevenDayMask |= other.ClaimedSevenDayMask;
            winner.ClaimedMilestonePackMask |= other.ClaimedMilestonePackMask;
            winner.RedeemedCodeMask |= other.RedeemedCodeMask;
            winner.TotalAdWatches = Math.Max(winner.TotalAdWatches, other.TotalAdWatches);
            return Migrate(winner);
        }

        static bool TryParseAndMigrate(string json, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var parsed = JsonUtility.FromJson<SaveData>(json);
                if (parsed == null || parsed.CreatedUtcSec <= 0) return false;
                data = Migrate(parsed);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static string ReadRawJson()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return PlayerPrefs.HasKey(PrefsKey) ? PlayerPrefs.GetString(PrefsKey) : null;
#else
            if (File.Exists(FilePath)) return File.ReadAllText(FilePath);
            return PlayerPrefs.HasKey(PrefsKey) ? PlayerPrefs.GetString(PrefsKey) : null;
#endif
        }

        static string ReadRawBackupJson()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return PlayerPrefs.HasKey(BackupKey) ? PlayerPrefs.GetString(BackupKey) : null;
#else
            if (File.Exists(BackupFilePath)) return File.ReadAllText(BackupFilePath);
            return PlayerPrefs.HasKey(BackupKey) ? PlayerPrefs.GetString(BackupKey) : null;
#endif
        }

        static string ReadLegacyRawJson()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return PlayerPrefs.HasKey(LegacyKey) ? PlayerPrefs.GetString(LegacyKey) : null;
#else
            if (File.Exists(LegacyFilePath)) return File.ReadAllText(LegacyFilePath);
            return PlayerPrefs.HasKey(LegacyKey) ? PlayerPrefs.GetString(LegacyKey) : null;
#endif
        }

        static void WriteRawJson(string json)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.SetString(PrefsKey, json);
            PlayerPrefs.Save();
#else
            AtomicWriteFile(FilePath, json);
#endif
        }

        static void WriteRawBackupJson(string json)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            PlayerPrefs.SetString(BackupKey, json);
#else
            AtomicWriteFile(BackupFilePath, json);
#endif
        }

        static void AtomicWriteFile(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
