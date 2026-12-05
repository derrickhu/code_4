using System;
using System.Collections;
using UnityEngine;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《墨火问剑》CloudBase 双向云存档同步引擎（对接 mohuo-api + publish-auth JWT）：
    /// 1. 启动序：PublishAuthClient 登录 -> Analytics.BindUser -> PullOnStartup（超时 6s 降级 cacheOnly 禁上行）；
    /// 2. 空云档保留本地并标脏上行，绝不以空档覆盖真机/工具已有存档；
    /// 3. 乐观并发冲突（409 STALE_UPDATE）自动改为下行择优合并；
    /// 4. 2.0s 本地变更防抖上行 + 指数退避重试 + WX.OnHide / OnApplicationPause 立刻落盘上行。
    /// </summary>
    public sealed class CloudSync : MonoBehaviour
    {
        enum Authority { Unknown, Confirmed, CacheOnly }

        [Serializable]
        sealed class SyncMeta
        {
            public long updatedAt;
            public long baseRemote;
            public bool dirty;
        }

        public static event Action Imported;
        public static event Action StateChanged;

        static CloudSync _it;
        static bool _armed;

        Authority _auth = Authority.Unknown;
        SyncMeta _m;
        bool _booted;
        bool _initDone;
        bool _ready;
        bool _syncing;
        bool _pending;
        bool _disabled;
        bool _hideHooked;
        int _fail;
        float _pushAt = -1f;
        float _retryAt = -1f;

        public static string StatusSummary
        {
            get
            {
                if (!_armed || _it == null) return "本地模式";
                if (_it._syncing) return "云端同步中...";
                if (_it._auth == Authority.CacheOnly) return "离线缓存（保护云档）";
                if (_it._auth == Authority.Confirmed) return _it._m.dirty ? "待上行同步" : "云端已同步";
                return "连接中...";
            }
        }

        static CloudSync It
        {
            get
            {
                if (_it != null) return _it;
                var go = new GameObject("MohuoCloudSync");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<CloudSync>();
                _it.LoadMeta();
                return _it;
            }
        }

        public static void Startup(Action ready)
        {
            if (SaveManager.Volatile || !SaveManager.Enabled)
            {
                ready?.Invoke();
                return;
            }
            _armed = true;
            It.StartCoroutine(It.RunStartup(ready));
        }

        public static void Touch()
        {
            if (!_armed || SaveManager.Volatile || !SaveManager.Enabled) return;
            var s = It;
            s._m.updatedAt = Math.Max(CloudBackend.NowMs(), s._m.updatedAt + 1);
            s._m.dirty = true;
            s.WriteMeta();
            s.Schedule("dirty");
            StateChanged?.Invoke();
        }

        public static void FlushNow(string reason)
        {
            if (!_armed || SaveManager.Volatile) return;
            var s = It;
            if (!s._ready || s._auth == Authority.CacheOnly) return;
            s._pushAt = -1f;
            s.StartCoroutine(s.Push(reason, true));
        }

        IEnumerator RunStartup(Action ready)
        {
            HookHide();
            GameManage.Init();

            bool done = false;
            StartCoroutine(Initialize(() => done = true));
            float until = Time.realtimeSinceStartup + CloudConfig.StartupTimeout;
            while (!done && Time.realtimeSinceStartup < until) yield return null;
            if (!done) EnterCacheOnly("startup-timeout");

            Analytics.BindUser(_ready ? CloudBackend.UserId : "");
            _booted = true;
            StateChanged?.Invoke();
            ready?.Invoke();
        }

        IEnumerator Initialize(Action done)
        {
            string err = null;
            yield return CloudBackend.EnsureToken(e => err = e);
            _ready = err == null && !string.IsNullOrEmpty(CloudBackend.UserId);
            if (!_ready)
            {
                Debug.LogWarning("[CloudSync] login failed, keep local save: " + err);
                EnterCacheOnly("login-failed");
            }
            else
            {
                Analytics.BindUser(CloudBackend.UserId);
                GameManage.Refresh(false, null);
                yield return PullOnStartup();
            }

            _initDone = true;
            done();
            if (_pending && _ready)
            {
                _pending = false;
                Schedule("pending-after-init");
            }
        }

        IEnumerator PullOnStartup()
        {
            CloudReply reply = null;
            string err = null;
            yield return CloudBackend.CallSaveApi(CloudConfig.PullPath, "{}", (s, r, e) => { reply = r; err = e; });
            if (err != null)
            {
                Debug.LogWarning("[CloudSync] startup pull failed, keep local save: " + err);
                EnterCacheOnly("startup-pull-failed");
                yield break;
            }

            CloudSaveData d = reply != null ? reply.data : null;
            bool hasLocal = SaveManager.HasLocal;
            string raw = d != null && d.payload != null ? d.payload.save : null;
            long remoteAt = d != null ? d.updatedAt : 0L;

            if (d == null || !d.exists || string.IsNullOrEmpty(raw))
            {
                Confirm();
                if (!hasLocal) yield break;
                if (!_m.dirty) Touch();
                else Schedule("startup-no-remote");
                yield break;
            }

            if (!hasLocal || remoteAt > _m.updatedAt)
            {
                Import(remoteAt, raw, "startup");
                yield break;
            }

            Confirm();
            if (_m.updatedAt > remoteAt && !_m.dirty) Touch();
            else if (_m.dirty) Schedule("startup-local-newer");
        }

        void Schedule(string reason)
        {
            if (_auth == Authority.CacheOnly || !_initDone)
            {
                _pending = true;
                return;
            }
            if (!_ready || _disabled) return;
            float delay = _fail > 0
                ? Mathf.Min(CloudConfig.BaseBackoffSec * Mathf.Pow(2f, _fail - 1), CloudConfig.MaxBackoffSec)
                : CloudConfig.DebounceSec;
            _pushAt = Time.realtimeSinceStartup + delay;
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (_pushAt > 0f && now >= _pushAt)
            {
                _pushAt = -1f;
                StartCoroutine(Push("debounce", false));
            }
            if (_disabled && _retryAt > 0f && now >= _retryAt)
            {
                _retryAt = now + CloudConfig.RetryIntervalSec;
                if (!_syncing && _m.dirty) StartCoroutine(Push("retry-interval", true));
            }
        }

        IEnumerator Push(string reason, bool force)
        {
            if (!_ready || (!force && _disabled)) yield break;
            if (_auth == Authority.CacheOnly || _syncing)
            {
                _pending = true;
                yield break;
            }
            if (!_m.dirty) yield break;
            string raw = SaveManager.RawJson;
            if (string.IsNullOrEmpty(raw)) yield break;

            _syncing = true;
            StateChanged?.Invoke();
            long sent = _m.updatedAt;
            var body = new PushBody
            {
                schemaVersion = CloudConfig.SchemaVersion,
                updatedAt = sent,
                baseRemoteUpdatedAt = _m.baseRemote,
                clientFingerprint = Fingerprint(),
                payload = new CloudPayload { save = raw }
            };

            CloudReply reply = null;
            string err = null;
            yield return CloudBackend.CallSaveApi(CloudConfig.PushPath, JsonUtility.ToJson(body), (s, r, e) => { reply = r; err = e; });

            if (err == null)
            {
                _m.baseRemote = reply != null && reply.data != null && reply.data.updatedAt > 0L ? reply.data.updatedAt : sent;
                if (_m.updatedAt == sent) _m.dirty = false;
                WriteMeta();
                PlayerPrefs.Save();
                Confirm();
                _fail = 0;
                _disabled = false;
                _retryAt = -1f;
            }
            else if (reply != null && reply.code == "STALE_UPDATE" && reply.data != null && reply.data.remote != null)
            {
                var remote = reply.data.remote;
                string meta = remote.payload != null ? remote.payload.save : null;
                _fail = 0;
                _disabled = false;
                if (string.IsNullOrEmpty(meta))
                    Debug.LogWarning("[CloudSync] STALE_UPDATE with empty remote, keep local");
                else
                {
                    Debug.LogWarning("[CloudSync] remote is newer, merge cloud save");
                    Import(remote.updatedAt > 0L ? remote.updatedAt : CloudBackend.NowMs(), meta, "stale-update");
                }
            }
            else
            {
                _fail++;
                if (_fail <= 3) Debug.LogWarning($"[CloudSync] push failed ({_fail}/{CloudConfig.MaxFail}) {reason}: {err}");
                if (_fail >= CloudConfig.MaxFail)
                {
                    _disabled = true;
                    _retryAt = Time.realtimeSinceStartup + CloudConfig.RetryIntervalSec;
                }
                else if (_m.dirty) Schedule("retry-after-fail");
            }

            _syncing = false;
            StateChanged?.Invoke();
            if (_pending && !_disabled)
            {
                _pending = false;
                Schedule("pending-resume");
            }
        }

        void Import(long remoteAt, string raw, string reason)
        {
            if (!SaveManager.ApplyCloud(raw))
            {
                Debug.LogWarning("[CloudSync] remote save rejected, keep local");
                Confirm();
                return;
            }
            _m.updatedAt = remoteAt;
            _m.baseRemote = remoteAt;
            _m.dirty = false;
            WriteMeta();
            PlayerPrefs.Save();
            Confirm();
            Debug.Log("[CloudSync] save restored from cloud reason=" + reason);
            if (_booted) Imported?.Invoke();
        }

        void Confirm()
        {
            _auth = Authority.Confirmed;
            StateChanged?.Invoke();
        }

        void EnterCacheOnly(string reason)
        {
            if (_auth == Authority.CacheOnly) return;
            _auth = Authority.CacheOnly;
            Debug.LogWarning("[CloudSync] cacheOnly, push disabled reason=" + reason);
            StateChanged?.Invoke();
        }

        void HookHide()
        {
            if (_hideHooked) return;
            _hideHooked = CloudBackend.HookHide(() =>
            {
                Analytics.OnHide("wx-hide");
                FlushNow("hide");
            });
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !_hideHooked)
            {
                Analytics.OnHide("app-pause");
                FlushNow("pause");
            }
        }

        void LoadMeta()
        {
            string raw = PlayerPrefs.GetString(CloudConfig.SyncMetaKey, "");
            _m = null;
            if (!string.IsNullOrEmpty(raw))
            {
                try { _m = JsonUtility.FromJson<SyncMeta>(raw); }
                catch (Exception) { _m = null; }
            }
            if (_m == null) _m = new SyncMeta();
        }

        void WriteMeta() => PlayerPrefs.SetString(CloudConfig.SyncMetaKey, JsonUtility.ToJson(_m));

        static string Fingerprint()
        {
            string s = SystemInfo.deviceModel + "|" + SystemInfo.operatingSystem;
            return s.Length > 160 ? s.Substring(0, 160) : s;
        }
    }
}
