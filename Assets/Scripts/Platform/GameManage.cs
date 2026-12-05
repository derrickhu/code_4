#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX
#endif
using System;
using System.Collections;
using UnityEngine;
#if MOHUO_WX
using WeChatWASM;
#endif

namespace ShadowForge.Platform
{
    /// <summary>
    /// 四层真机 GM 权限中心：
    /// 1. 仅认可「本地开发环境 (IsDevEnv: Editor / 微信 devtools)」或「经分通用游戏管理远程授权 (RemoteEnabled)」；
    /// 2. 广告兜底 / 演示跳过严格仅看 IsDevEnv，真机 GM 账号仍走真实广告；
    /// 3. 默认 fail-closed，任何异常均关闭远程 GM。
    /// </summary>
    public static class Gm
    {
        public static bool Force;
        public static bool RemoteEnabled { get; private set; }
        public static string RemoteScope { get; private set; } = "none";
        public static string RemoteMatchedBy { get; private set; } = "none";
        public static string RemoteRole { get; private set; } = "none";
        public static string RemoteLabel { get; private set; } = "";
        public static bool LastSyncOk { get; private set; }
        static string[] _remotePerms = Array.Empty<string>();
        static bool? _wxDevtools;

        public static event Action Changed;

        public static bool IsDevEnv
        {
            get
            {
                if (Force || Application.isEditor) return true;
#if MOHUO_WX
                if (_wxDevtools.HasValue) return _wxDevtools.Value;
                try
                {
                    var info = WX.GetSystemInfoSync();
                    _wxDevtools = info != null && string.Equals(info.platform, "devtools", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception) { _wxDevtools = false; }
                return _wxDevtools.Value;
#else
                return false;
#endif
            }
        }

        public static bool Allowed => IsDevEnv || RemoteEnabled;

        public static bool HasPermission(string perm)
        {
            if (IsDevEnv) return true;
            if (!RemoteEnabled) return false;
            if (string.IsNullOrEmpty(perm)) return true;
            for (int i = 0; i < _remotePerms.Length; i++)
            {
                if (_remotePerms[i] == "*" || string.Equals(_remotePerms[i], perm, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static string SourceSummary
        {
            get
            {
                if (RemoteEnabled)
                {
                    string sc = RemoteScope == "global" ? "全局GM" : "本游戏GM";
                    string cred = RemoteMatchedBy == "unionid" ? "·UnionID" : "";
                    string role = RemoteRole == "tester" ? "测试员" : "超级GM";
                    string tag = string.IsNullOrEmpty(RemoteLabel) ? "" : " · " + RemoteLabel;
                    return $"经分远程授权（{sc}{cred}/{role}{tag}）";
                }
                return IsDevEnv ? "开发工具环境" : "未授权";
            }
        }

        public static void ApplyRemote(bool enabled, string scope, string role, string label, string[] permissions, string matchedBy = "openid")
        {
            bool prev = Allowed;
            LastSyncOk = true;
            RemoteEnabled = enabled;
            RemoteScope = enabled && !string.IsNullOrEmpty(scope) ? scope : "none";
            RemoteMatchedBy = enabled && !string.IsNullOrEmpty(matchedBy) ? matchedBy : "none";
            RemoteRole = enabled && !string.IsNullOrEmpty(role) ? role : "none";
            RemoteLabel = enabled ? (label ?? "") : "";
            _remotePerms = enabled && permissions != null && permissions.Length > 0
                ? permissions
                : (enabled ? new[] { "*" } : Array.Empty<string>());
            if (prev != Allowed) Changed?.Invoke();
        }

        public static void ClearRemote()
        {
            bool prev = Allowed;
            LastSyncOk = false;
            RemoteEnabled = false;
            RemoteScope = "none";
            RemoteMatchedBy = "none";
            RemoteRole = "none";
            RemoteLabel = "";
            _remotePerms = Array.Empty<string>();
            if (prev != Allowed) Changed?.Invoke();
        }
    }

    /// <summary>
    /// 经分「通用游戏管理」纯旁路客户端（v1 标准）：
    /// - 异步拉取 GM 权限与 8 位客服短码；
    /// - 版本号 5 连点生成 5 分钟一次性 6 位客服认领码（后台确认方授 GM，fail-closed）。
    /// </summary>
    public sealed class GameManage : MonoBehaviour
    {
        public sealed class ClaimCodeResult
        {
            public bool Ok;
            public string ClaimCode = "";
            public int ExpiresInSec;
            public string OpenId = "";
            public string UnionId = "";
            public string PlayerCode = "";
            public string Error = "";
        }

        [Serializable]
        sealed class ConfigRequest
        {
            public string game_key, user_id, open_id, union_id, platform, app_version, device_brand, device_model, device_system;
        }

        [Serializable]
        sealed class ClaimCodeRequest
        {
            public string game_key, platform, user_id, open_id, union_id, player_code, app_version, device_brand, device_model, device_system;
        }

        [Serializable]
        sealed class IdentityPayload
        {
            public string user_id, open_id, union_id, player_code;
            public bool union_ready;
        }

        [Serializable]
        sealed class GmPayload
        {
            public bool enabled;
            public string scope, matched_by, role, label;
            public string[] permissions;
            public long expires_at;
        }

        [Serializable]
        sealed class ConfigResponse
        {
            public bool ok;
            public int ttl_sec;
            public IdentityPayload identity;
            public GmPayload gm;
            public string error;
        }

        [Serializable]
        sealed class ClaimCodeResponse
        {
            public bool ok;
            public string claim_code;
            public int expires_in_sec;
            public IdentityPayload identity;
            public string error;
        }

        [Serializable]
        sealed class CachedIdentity
        {
            public string userId = "", openId = "", unionId = "", playerCode = "";
        }

        const float UnauthRecheckSec = 30f;
        static GameManage _it;
        static bool _hooked;
        static CachedIdentity _cached;
        static bool _cacheLoaded;

        bool _fetching;
        string _lastUserId = "";
        float _lastFetchAt = -999f;
        float _ttlSec = 300f;

        public static event Action IdentityChanged;

        public static string UserId
        {
            get
            {
                if (!string.IsNullOrEmpty(CloudBackend.UserId)) return CloudBackend.UserId;
                EnsureCache();
                return _cached.userId ?? "";
            }
        }

        public static string OpenId
        {
            get
            {
                if (!string.IsNullOrEmpty(CloudBackend.OpenId)) return CloudBackend.OpenId;
                EnsureCache();
                return _cached.openId ?? "";
            }
        }

        public static string UnionId
        {
            get
            {
                if (!string.IsNullOrEmpty(CloudBackend.UnionId)) return CloudBackend.UnionId;
                EnsureCache();
                return _cached.unionId ?? "";
            }
        }

        public static string PlayerCode
        {
            get
            {
                EnsureCache();
                return _cached.playerCode ?? "";
            }
        }

        static GameManage It
        {
            get
            {
                if (_it != null) return _it;
                var go = new GameObject("MohuoGameManage");
                DontDestroyOnLoad(go);
                _it = go.AddComponent<GameManage>();
                return _it;
            }
        }

        public static void Init()
        {
            EnsureCache();
            _ = It;
            if (_hooked) return;
            _hooked = true;
            CloudBackend.AccountReady += () => Refresh(true, null);
            CloudBackend.AccountCleared += () =>
            {
                if (_it != null) { _it._lastUserId = ""; _it._lastFetchAt = -999f; }
                Gm.ClearRemote();
            };
            CloudBackend.HookShow(OnForeground);
        }

        public static void Refresh(bool force = false, Action<bool> done = null)
        {
            if (SaveManager.Volatile)
            {
                done?.Invoke(false);
                return;
            }
            It.TriggerFetch(force, done);
        }

        public static void RequestClaimCode(Action<ClaimCodeResult> done)
        {
            if (SaveManager.Volatile)
            {
                done?.Invoke(new ClaimCodeResult { Ok = false, Error = "自动化预览模式不可用" });
                return;
            }
            It.StartCoroutine(It.ClaimCodeRoutine(done));
        }

        static void OnForeground()
        {
            if (_it == null || string.IsNullOrEmpty(UserId)) return;
            float elapsed = Time.realtimeSinceStartup - _it._lastFetchAt;
            if (elapsed >= (Gm.RemoteEnabled ? _it._ttlSec : UnauthRecheckSec))
                Refresh(false, null);
        }

        void OnApplicationPause(bool paused) { if (!paused) OnForeground(); }

        void TriggerFetch(bool force, Action<bool> done)
        {
            string uid = UserId;
            if (string.IsNullOrEmpty(uid)) { done?.Invoke(false); return; }
            if (!force && uid == _lastUserId)
            {
                float elapsed = Time.realtimeSinceStartup - _lastFetchAt;
                if (elapsed < (Gm.RemoteEnabled ? _ttlSec : UnauthRecheckSec))
                {
                    done?.Invoke(Gm.LastSyncOk);
                    return;
                }
            }
            if (_fetching) { done?.Invoke(Gm.LastSyncOk); return; }
            StartCoroutine(FetchRoutine(uid, done));
        }

        IEnumerator FetchRoutine(string userId, Action<bool> done)
        {
            _fetching = true;
            CloudBackend.CollectDeviceInfo(out string brand, out string model, out string sys);
            var reqObj = new ConfigRequest
            {
                game_key = CloudConfig.GameKey,
                user_id = userId,
                open_id = OpenId,
                union_id = UnionId,
                platform = CloudBackend.DetectAnalyticsPlatform(),
                app_version = string.IsNullOrEmpty(Application.version) ? "1.0.0" : Application.version,
                device_brand = brand,
                device_model = model,
                device_system = sys,
            };

            long status = 0;
            string text = null;
            string err = null;
            yield return CloudBackend.PostJson(CloudConfig.ManageConfigPath, JsonUtility.ToJson(reqObj), null, CloudConfig.ManageTimeoutSec, (s, t, e) => { status = s; text = t; err = e; });

            bool ok = false;
            if (status == 200 && !string.IsNullOrEmpty(text))
            {
                ConfigResponse reply = null;
                try { reply = JsonUtility.FromJson<ConfigResponse>(text); }
                catch (Exception) { reply = null; }
                if (reply != null && reply.ok && reply.gm != null)
                {
                    ok = true;
                    if (reply.identity != null) MergeIdentity(reply.identity);
                    _lastUserId = userId;
                    _lastFetchAt = Time.realtimeSinceStartup;
                    if (reply.ttl_sec >= 30 && reply.ttl_sec <= 3600) _ttlSec = reply.ttl_sec;
                    Gm.ApplyRemote(reply.gm.enabled, reply.gm.scope, reply.gm.role, reply.gm.label, reply.gm.permissions, reply.gm.matched_by);
                }
            }
            if (!ok)
            {
                if (_lastUserId != userId) Gm.ClearRemote();
                Debug.LogWarning($"[GameManage] sync failed status={status} err={err}");
            }

            _fetching = false;
            done?.Invoke(ok);
        }

        IEnumerator ClaimCodeRoutine(Action<ClaimCodeResult> done)
        {
            if (string.IsNullOrEmpty(CloudBackend.UserId))
                yield return CloudBackend.EnsureToken(_ => { });
            else if (CloudBackend.IsWechatRuntime && string.IsNullOrEmpty(UnionId))
                yield return CloudBackend.ForceRelogin(_ => { });

            if (string.IsNullOrEmpty(OpenId) && string.IsNullOrEmpty(UserId))
            {
                done?.Invoke(new ClaimCodeResult { Ok = false, Error = "账号登录尚未完成，请稍后重试" });
                yield break;
            }

            CloudBackend.CollectDeviceInfo(out string brand, out string model, out string sys);
            var reqObj = new ClaimCodeRequest
            {
                game_key = CloudConfig.GameKey,
                platform = CloudBackend.DetectAnalyticsPlatform(),
                user_id = UserId,
                open_id = OpenId,
                union_id = UnionId,
                player_code = PlayerCode,
                app_version = string.IsNullOrEmpty(Application.version) ? "1.0.0" : Application.version,
                device_brand = brand,
                device_model = model,
                device_system = sys,
            };

            long status = 0;
            string text = null;
            string err = null;
            yield return CloudBackend.PostJson(CloudConfig.ManageClaimCodePath, JsonUtility.ToJson(reqObj), null, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; err = e; });

            ClaimCodeResponse reply = null;
            if (!string.IsNullOrEmpty(text))
            {
                try { reply = JsonUtility.FromJson<ClaimCodeResponse>(text); }
                catch (Exception) { reply = null; }
            }

            if (status == 200 && reply != null && reply.ok && !string.IsNullOrEmpty(reply.claim_code))
            {
                if (reply.identity != null) MergeIdentity(reply.identity);
                done?.Invoke(new ClaimCodeResult
                {
                    Ok = true,
                    ClaimCode = reply.claim_code,
                    ExpiresInSec = reply.expires_in_sec > 0 ? reply.expires_in_sec : 300,
                    OpenId = OpenId,
                    UnionId = UnionId,
                    PlayerCode = PlayerCode
                });
                yield break;
            }

            done?.Invoke(new ClaimCodeResult
            {
                Ok = false,
                Error = reply != null && !string.IsNullOrEmpty(reply.error) ? reply.error : (status == 0 ? "网络连接失败" : "请求失败 (" + status + ")")
            });
        }

        static void MergeIdentity(IdentityPayload inc)
        {
            if (inc == null) return;
            EnsureCache();
            bool ch = false;
            if (!string.IsNullOrEmpty(inc.open_id) && _cached.openId != inc.open_id) { _cached.openId = inc.open_id; ch = true; }
            if (!string.IsNullOrEmpty(inc.user_id) && _cached.userId != inc.user_id) { _cached.userId = inc.user_id; ch = true; }
            if (!string.IsNullOrEmpty(inc.union_id) && _cached.unionId != inc.union_id) { _cached.unionId = inc.union_id; ch = true; }
            if (!string.IsNullOrEmpty(inc.player_code) && _cached.playerCode != inc.player_code) { _cached.playerCode = inc.player_code; ch = true; }
            if (ch)
            {
                try { PlayerPrefs.SetString(CloudConfig.ManageIdentityKey, JsonUtility.ToJson(_cached)); PlayerPrefs.Save(); }
                catch (Exception) { }
                IdentityChanged?.Invoke();
            }
        }

        static void EnsureCache()
        {
            if (_cacheLoaded) return;
            _cacheLoaded = true;
            _cached = new CachedIdentity();
            try
            {
                string raw = PlayerPrefs.GetString(CloudConfig.ManageIdentityKey, "");
                if (!string.IsNullOrEmpty(raw)) _cached = JsonUtility.FromJson<CachedIdentity>(raw) ?? new CachedIdentity();
            }
            catch (Exception) { }
        }
    }
}
