#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX
#endif
using System;
using System.Collections;
using System.Text;
using Gp.PublishSdk;
using UnityEngine;
using UnityEngine.Networking;
#if MOHUO_WX
using WeChatWASM;
#endif

namespace ShadowForge.Platform
{
    [Serializable]
    public sealed class CloudPayload
    {
        public string save;
    }

    [Serializable]
    public sealed class CloudRemote
    {
        public int schemaVersion;
        public long updatedAt;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class CloudSaveData
    {
        public string userId;
        public string platform;
        public bool exists;
        public int schemaVersion;
        public long updatedAt;
        public CloudPayload payload;
        public CloudRemote remote;
    }

    [Serializable]
    public sealed class CloudReply
    {
        public bool ok;
        public string code;
        public string error;
        public CloudSaveData data;
    }

    [Serializable]
    public sealed class PushBody
    {
        public int schemaVersion;
        public long updatedAt;
        public long baseRemoteUpdatedAt;
        public string clientFingerprint;
        public CloudPayload payload;
    }

    /// <summary>
    /// 《墨火问剑》发行登录、统一双域网络请求与微信小游戏宿主桥接：
    /// 1. 登录主路径唯一委托给 Gp.PublishSdk.PublishAuthClient（独立 publish-auth 无状态云函数，零重复 wx.login）；
    /// 2. 所有云请求共用主备双域（*.service.tcloudbase.com -> status==0 回退 *.ap-shanghai.app.tcloudbase.com 并记住本会话可用域）；
    /// 3. 每次登录就绪（含命中本地 7 天缓存）必打 [Identity] 本地日志，确保 Unity Console / 开发者工具 / vConsole 1 秒可查；
    /// 4. 封装启动即开转发（ShowShareMenu / OnShareAppMessage / OnShareTimeline）、剪切板复制、前后台事件钩子。
    /// </summary>
    public static class CloudBackend
    {
        static bool _inited;
        static bool _announced;
        static bool _shareInited;
        static string _activeBaseUrl = CloudConfig.BaseUrl;

        public static string UserId => PublishAuthClient.UserId;
        public static string OpenId => PublishAuthClient.OpenId;
        public static string UnionId => PublishAuthClient.UnionId;
        public static string Token => PublishAuthClient.Token;
        public static bool UnionReady => PublishAuthClient.UnionReady;
        public static bool LoggingIn => PublishAuthClient.LoggingIn;
        public static bool LoginFailed { get; private set; }
        public static string LastError { get; private set; } = "";

#if MOHUO_WX
        public static bool IsWechatRuntime => true;
#else
        public static bool IsWechatRuntime => false;
#endif

        public static event Action AccountReady;
        public static event Action AccountFailed;
        public static event Action AccountCleared;

        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        public static void Init()
        {
            if (_inited) return;
            _inited = true;
            PublishAuthClient.Init(
                CloudConfig.GameKey,
                CloudConfig.BaseUrl + CloudConfig.PublishAuthBasePath,
                CloudConfig.RequestTimeoutSec);

            if (PublishAuthClient.Session != null && !string.IsNullOrEmpty(PublishAuthClient.UserId))
            {
                LogLocalIdentity("cache", PublishAuthClient.Session);
                AnnounceReady();
            }
        }

        public static IEnumerator EnsureToken(Action<string> done, bool forceRefresh = false)
        {
            Init();
            if (!forceRefresh && PublishAuthClient.Session != null && PublishAuthClient.Session.IsValid(NowMs()))
            {
                if (!_announced)
                {
                    LogLocalIdentity("cache", PublishAuthClient.Session);
                    AnnounceReady();
                }
                done?.Invoke(null);
                yield break;
            }

            bool finished = false;
            PublishSession session = null;
            string err = null;
            PublishAuthClient.Login((s, e) =>
            {
                session = s;
                err = e;
                finished = true;
            }, forceRefresh);

            while (!finished) yield return null;

            if (err == null && session != null && !string.IsNullOrEmpty(session.userId))
            {
                LoginFailed = false;
                LastError = "";
                LogLocalIdentity("login", session);
                AnnounceReady();
                done?.Invoke(null);
                yield break;
            }

            LastError = err ?? "login failed";
            if (string.IsNullOrEmpty(UserId))
            {
                LoginFailed = true;
                AccountFailed?.Invoke();
            }
            done?.Invoke(LastError);
        }

        public static IEnumerator ForceRelogin(Action<string> done)
        {
            yield return EnsureToken(done, true);
        }

        public static void ClearToken()
        {
            _announced = false;
            PublishAuthClient.ClearSession();
            AccountCleared?.Invoke();
        }

        /// <summary>调用 mohuo-api 云存档接口，自动携带 publish-auth JWT 并在 401 时强制刷新一次。</summary>
        public static IEnumerator CallSaveApi(string path, string json, Action<long, CloudReply, string> done)
        {
            string err = null;
            yield return EnsureToken(e => err = e);
            if (err != null)
            {
                done?.Invoke(0, null, err);
                yield break;
            }

            long status = 0;
            string text = null;
            string netErr = null;
            yield return PostJson(path, json, Token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });

            if (status == 401)
            {
                ClearToken();
                yield return EnsureToken(e => err = e, true);
                if (err != null)
                {
                    done?.Invoke(401, null, err);
                    yield break;
                }
                yield return PostJson(path, json, Token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });
            }

            CloudReply reply = null;
            if (!string.IsNullOrEmpty(text))
            {
                try { reply = JsonUtility.FromJson<CloudReply>(text); }
                catch (Exception) { reply = null; }
            }

            bool ok = status == 200 && reply != null && reply.ok;
            string desc = ok
                ? null
                : (reply != null && !string.IsNullOrEmpty(reply.error)
                    ? reply.error
                    : (status == 0 && !string.IsNullOrEmpty(netErr) ? netErr : "HTTP " + status));
            done?.Invoke(status, reply, desc);
        }

        /// <summary>
        /// 全游戏统一 JSON POST（登录主路径、云存档、经分上报、GameManage 旁路共享同源主备容灾）：
        /// 优先发 BaseUrl (*.service.tcloudbase.com)，仅 status == 0 时回退 AltUrl 并记住当前会话可用域名。
        /// </summary>
        public static IEnumerator PostJson(string path, string json, string bearerToken, int timeoutSec, Action<long, string, string> done)
        {
            string primary = string.IsNullOrEmpty(_activeBaseUrl) ? CloudConfig.BaseUrl : _activeBaseUrl;
            long status = 0;
            string text = null;
            string netErr = null;
            yield return PostRawOnce(primary + path, json, bearerToken, timeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });

            if (status == 0)
            {
                string fallback = primary == CloudConfig.BaseUrl ? CloudConfig.AltUrl : CloudConfig.BaseUrl;
                if (!string.IsNullOrEmpty(fallback) && fallback != primary)
                {
                    Debug.LogWarning($"[CloudBackend] {primary}{path} unreachable (status=0, err={netErr}), fallback to {fallback}");
                    long fbStatus = 0;
                    string fbText = null;
                    string fbErr = null;
                    yield return PostRawOnce(fallback + path, json, bearerToken, timeoutSec, (s, t, e) => { fbStatus = s; fbText = t; fbErr = e; });
                    if (fbStatus > 0)
                    {
                        _activeBaseUrl = fallback;
                        status = fbStatus;
                        text = fbText;
                        netErr = fbErr;
                    }
                }
            }

            done?.Invoke(status, text, netErr);
        }

        static IEnumerator PostRawOnce(string url, string json, string bearerToken, int timeoutSec, Action<long, string, string> done)
        {
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json ?? "{}"));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(bearerToken))
                    req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
                req.timeout = Math.Max(3, timeoutSec);
                yield return req.SendWebRequest();
                done?.Invoke(req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : null, req.error);
            }
        }

        static void LogLocalIdentity(string source, PublishSession s)
        {
            if (s == null || string.IsNullOrEmpty(s.userId)) return;
            string unionText = string.IsNullOrEmpty(s.unionId) ? "(none)" : s.unionId;
            Debug.Log($"[Identity] source={source} platform={s.platform} openId={s.openId} userId={s.userId} unionId={unionText}");
        }

        static void AnnounceReady()
        {
            if (string.IsNullOrEmpty(UserId)) return;
            LoginFailed = false;
            if (_announced) return;
            _announced = true;
            AccountReady?.Invoke();
        }

        // ==================== 微信小游戏宿主能力（转发 / 剪切板 / 前后台） ====================

        /// <summary>首帧渲染后立刻调用，确保右上胶囊转发与朋友圈分享立即可用。</summary>
        public static void InitShareMenu()
        {
            if (_shareInited) return;
            _shareInited = true;
#if MOHUO_WX
            try
            {
                WX.ShowShareMenu(new ShowShareMenuOption
                {
                    withShareTicket = true,
                    menus = new[] { "shareAppMessage", "shareTimeline" }
                });
                WX.OnShareAppMessage(new WXShareAppMessageParam
                {
                    title = CloudConfig.ShareTitle,
                    imageUrl = CloudConfig.ShareImageUrl,
                    query = "from=share_card"
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CloudBackend] InitShareMenu failed: " + ex.Message);
            }
#endif
        }

        public static void CopyToClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
#if MOHUO_WX
            try
            {
                WX.SetClipboardData(new SetClipboardDataOption { data = text });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CloudBackend] SetClipboardData failed: " + ex.Message);
            }
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        public static bool HookHide(Action onHide)
        {
#if MOHUO_WX
            if (onHide == null) return false;
            WX.OnHide(_ => onHide());
            return true;
#else
            return false;
#endif
        }

        public static bool HookShow(Action onShow)
        {
#if MOHUO_WX
            if (onShow == null) return false;
            WX.OnShow(_ => onShow());
            return true;
#else
            return false;
#endif
        }

        public static void CollectDeviceInfo(out string brand, out string model, out string system)
        {
            brand = "";
            model = "";
            system = "";
#if MOHUO_WX
            try
            {
                var info = WX.GetDeviceInfo();
                if (info != null)
                {
                    brand = (info.brand ?? "").Trim();
                    model = (info.model ?? "").Trim();
                    system = (info.system ?? "").Trim();
                }
            }
            catch (Exception) { }
#endif
            if (string.IsNullOrEmpty(model)) model = SystemInfo.deviceModel ?? "";
            if (string.IsNullOrEmpty(system)) system = SystemInfo.operatingSystem ?? "";
            if (brand.Length > 60) brand = brand.Substring(0, 60);
            if (model.Length > 120) model = model.Substring(0, 120);
            if (system.Length > 60) system = system.Substring(0, 60);
        }

        public static string DetectAnalyticsPlatform()
        {
#if MOHUO_WX
            return "wechat";
#elif MINIGAME_SUBPLATFORM_DOUYIN
            return "douyin";
#else
            return "h5";
#endif
        }
    }
}
