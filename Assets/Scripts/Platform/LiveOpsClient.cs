using System;
using System.Collections;
using Gp.PublishSdk;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《墨火问剑》轻量远程活服配置客户端：
    /// - 启动异步拉取 mohuo-api/liveops/config（复用 CloudBackend 双域白名单）；
    /// - 本地 PlayerPrefs 缓存兜底，断网/超时 0 阻塞进游戏；
    /// - 支持 1 分钟熔断（killSwitch）、全局数值微调、限时活动与备案后远程热下发激励视频广告位 ID。
    /// </summary>
    public static class LiveOpsClient
    {
        const string CacheKey = CloudConfig.GameKey + "_liveops_cache_v1";

        [Serializable]
        sealed class ApiEnvelope
        {
            public bool ok;
            public LiveOpsConfigPayload data;
            public string error;
        }

        static LiveOpsConfigPayload _current;
        static bool _cacheLoaded;
        static bool _fetching;
        static long _serverTimeOffsetSec;

        public static event Action<LiveOpsConfigPayload> Updated;

        public static LiveOpsConfigPayload Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        public static bool IsLiveSynced { get; private set; }

        /// <summary>以服务端校时后的 UTC 秒（若离线则退回本机 UTC）。</summary>
        public static long ServerNowUtcSec => DateTimeOffset.UtcNow.ToUnixTimeSeconds() + _serverTimeOffsetSec;

        public static string ClientVersion => AppVersionInfo.RawVersion;

        static void EnsureLoaded()
        {
            if (_cacheLoaded) return;
            _cacheLoaded = true;
            _current = LiveOpsConfigPayload.CreateSafeDefault();
            try
            {
                string raw = PlayerPrefs.GetString(CacheKey, "");
                if (!string.IsNullOrEmpty(raw))
                {
                    var cached = JsonUtility.FromJson<LiveOpsConfigPayload>(raw);
                    if (cached != null && cached.schemaVersion >= 1)
                    {
                        EnsureNonNullSubObjects(cached);
                        _current = cached;
                    }
                }
            }
            catch (Exception) { }
        }

        public static void ApplyOverrideForTest(LiveOpsConfigPayload payload)
        {
            _cacheLoaded = true;
            _current = payload ?? LiveOpsConfigPayload.CreateSafeDefault();
            EnsureNonNullSubObjects(_current);
            Updated?.Invoke(_current);
        }

        public static void FetchAsync(MonoBehaviour host)
        {
            EnsureLoaded();
            if (host == null || _fetching || SaveManager.Volatile) return;
            host.StartCoroutine(FetchRoutine());
        }

        static IEnumerator FetchRoutine()
        {
            _fetching = true;
            long status = 0;
            string body = "";
            yield return CloudBackend.PostJson(CloudConfig.LiveOpsConfigPath, "{}", null, 6, (s, txt, _) =>
            {
                status = s;
                body = txt ?? "";
            });
            _fetching = false;

            if (status < 200 || status >= 300 || string.IsNullOrEmpty(body))
            {
                Debug.Log($"[LiveOps] Remote fetch skipped/fallback (status={status}), using {_current.configVersion}");
                yield break;
            }

            try
            {
                var env = JsonUtility.FromJson<ApiEnvelope>(body);
                if (env != null && env.ok && env.data != null && env.data.schemaVersion >= 1)
                {
                    EnsureNonNullSubObjects(env.data);
                    _current = env.data;
                    IsLiveSynced = true;
                    if (env.data.serverUtcSec > 1_700_000_000L)
                        _serverTimeOffsetSec = env.data.serverUtcSec - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    PlayerPrefs.SetString(CacheKey, JsonUtility.ToJson(_current));
                    PlayerPrefs.Save();
                    Analytics.SetConfigVersion(_current.configVersion);
                    Debug.Log($"[LiveOps] Synced v={_current.configVersion} src={_current.source} kill={_current.killSwitch} events={_current.events.Length}");
                    Updated?.Invoke(_current);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LiveOps] Parse error: " + e.Message);
            }
        }

        static void EnsureNonNullSubObjects(LiveOpsConfigPayload p)
        {
            if (p.tuning == null) p.tuning = new LiveOpsTuning();
            if (p.ads == null) p.ads = new LiveOpsAdUnits();
            if (p.events == null) p.events = Array.Empty<LiveOpsEventDef>();
            if (p.giftCodes == null) p.giftCodes = Array.Empty<LiveOpsGiftCodeDef>();
            if (p.mails == null) p.mails = Array.Empty<LiveOpsMailDef>();
        }
    }
}
