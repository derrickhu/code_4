using System;
using System.IO;
using Gp.PublishSdk;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《刷宝大侠》本地双槽主备原子持久化 + 版本迁移 + CloudBase 云存档合并入口：
    /// - 统一经 com.gp.publish-sdk 的 LocalDualSlotStore 驱动主备双槽轮转（_bak）与损坏自动回退；
    /// - 按渠道隔离键前缀（wx / dy / local），兼容旧版 shadowforge_save_v1 无痛平滑迁移；
    /// - 严格遵循 minigame-save-liveops 规范，支持云端冲突择优合并。
    /// </summary>
    public static class SaveManager
    {
        sealed class DualSlotBackendStorage : IPublishStorage
        {
            public static readonly DualSlotBackendStorage Instance = new DualSlotBackendStorage();

            public string GetString(string key)
            {
                if (string.IsNullOrEmpty(key)) return null;
#if UNITY_WEBGL && !UNITY_EDITOR
                return PlayerPrefsPublishStorage.Default.GetString(key);
#else
                string filePath = Path.Combine(Application.persistentDataPath, key + ".json");
                if (File.Exists(filePath)) return File.ReadAllText(filePath);
                return PlayerPrefsPublishStorage.Default.GetString(key);
#endif
            }

            public void SetString(string key, string value)
            {
                if (string.IsNullOrEmpty(key)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
                PlayerPrefsPublishStorage.Default.SetString(key, value);
#else
                string filePath = Path.Combine(Application.persistentDataPath, key + ".json");
                AtomicWriteFile(filePath, value ?? "");
#endif
            }

            public void Remove(string key)
            {
                if (string.IsNullOrEmpty(key)) return;
                PlayerPrefsPublishStorage.Default.Remove(key);
#if !UNITY_WEBGL || UNITY_EDITOR
                string filePath = Path.Combine(Application.persistentDataPath, key + ".json");
                if (File.Exists(filePath)) File.Delete(filePath);
#endif
            }
        }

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

        public static bool Enabled { get; set; } = true;
        public static bool Volatile { get; set; } = false;
        /// <summary>运行中会话实时快照提供器：云档合并时优先以最新内存态作本地基线，杜绝 3 秒自动存盘窗口内丢失刚发起的世界之树倒计时/操作！</summary>
        public static Func<SaveData> LiveSnapshotProvider { get; set; }

        public static bool HasLocal => !string.IsNullOrWhiteSpace(ReadValidatedRawJson());
        public static string RawJson => ReadValidatedRawJson() ?? "";

        public static SaveData Load()
        {
            if (!Enabled) return null;
            string raw = LocalDualSlotStore.ReadWithBackupFallback(
                DualSlotBackendStorage.Instance,
                PrefsKey,
                BackupKey,
                IsValidSaveJson);
            if (TryParseAndMigrate(raw, out var data)) return data;

            // 兼容旧版 shadowforge_save_v1 平滑升级
            string legacy = DualSlotBackendStorage.Instance.GetString(LegacyKey);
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

                LocalDualSlotStore.WriteWithBackupRotation(
                    DualSlotBackendStorage.Instance,
                    PrefsKey,
                    BackupKey,
                    json,
                    IsValidSaveJson);
                if (touchCloud) CloudSync.Touch();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Save failed: {ex.Message}");
            }
        }

        /// <summary>接收云端权威存档：与最新内存态（回退本地磁盘态）择优合并后落盘，绝不以空档覆盖有效进度或重置进行中的升阶倒计时。</summary>
        public static bool ApplyCloud(string cloudJson)
        {
            return ApplyCloud(cloudJson, out _);
        }

        public static bool ApplyCloud(string cloudJson, out bool changedFromLocal)
        {
            changedFromLocal = true;
            if (!TryParseAndMigrate(cloudJson, out var cloud)) return false;
            var local = LiveSnapshotProvider != null ? LiveSnapshotProvider() : null;
            if (local == null) local = Load();
            string beforeJson = local != null ? JsonUtility.ToJson(local) : "";
            var merged = MergeCloudSave(local, cloud);
            string afterJson = merged != null ? JsonUtility.ToJson(merged) : "";
            changedFromLocal = !string.Equals(beforeJson, afterJson, StringComparison.Ordinal);
            Save(merged, touchCloud: false);
            return true;
        }

        /// <summary>强制采用云端权威清档结果覆盖本地（绝不与旧本地档合并复活旧进度）。</summary>
        public static bool ReplaceWithCloudAuthoritative(string cloudJson)
        {
            Clear();
            if (!TryParseAndMigrate(cloudJson, out var cloud)) return false;
            Save(cloud, touchCloud: false);
            return true;
        }

        public static void Clear()
        {
            try
            {
                // 微信 WebGL 侧 storage.js 的 removeStorage 异步队列在极短时间窗口内可能与读回竞态，
                // 先以空串覆写再移除双槽与旧版键，确保立即可见为「无有效档」。
                DualSlotBackendStorage.Instance.SetString(PrefsKey, "");
                DualSlotBackendStorage.Instance.SetString(BackupKey, "");
                DualSlotBackendStorage.Instance.SetString(LegacyKey, "");
                LocalDualSlotStore.RemoveBoth(DualSlotBackendStorage.Instance, PrefsKey, BackupKey);
                DualSlotBackendStorage.Instance.Remove(LegacyKey);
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
                if (string.IsNullOrEmpty(data.GuildName) || data.GuildName == "墨剑仙盟" || data.GuildName == "墨火仙盟")
                    data.GuildName = "侠客仙盟";
                // v2 -> v3: 新增独立技能自动释放开关 AutoCastSkills（老存档平滑默认开启）
                if (data.Version < 3 && data.AutoSettings != null)
                    data.AutoSettings.AutoCastSkills = true;
                data.Version = SaveData.CurrentVersion;
            }
            return data;
        }

        /// <summary>云端冲突择优合并：委托 SaveData.MergeConflict 保证世界之树等级与进行中倒计时单调不回滚，再执行版本迁移。</summary>
        public static SaveData MergeCloudSave(SaveData local, SaveData cloud)
        {
            if (local == null) return Migrate(cloud);
            if (cloud == null) return Migrate(local);
            return Migrate(SaveData.MergeConflict(local, cloud));
        }

        static bool IsValidSaveJson(string json)
        {
            return TryParseAndMigrate(json, out _);
        }

        static string ReadValidatedRawJson()
        {
            return LocalDualSlotStore.ReadWithBackupFallback(
                DualSlotBackendStorage.Instance,
                PrefsKey,
                BackupKey,
                IsValidSaveJson);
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
