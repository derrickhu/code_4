#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gp.PublishSdk;
using UnityEngine;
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
        public int wipeEpoch;
        public bool wiped;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class CloudSaveData
    {
        public string userId;
        public string platform;
        public bool exists;
        public bool wiped;
        public int wipeEpoch;
        public int deletedCount;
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
        public int wipeEpoch;
        public bool forceOverwrite;
        public string clientFingerprint;
        public CloudPayload payload;
    }

    [Serializable]
    public sealed class WipeBody
    {
        public string reason;
        public string freshSave;
        public int schemaVersion;
        public string clientFingerprint;
    }

    [Serializable]
    public sealed class ArenaRivalsReqBody
    {
        public int power;
        public int rank;
        public int score;
    }

    [Serializable]
    public sealed class CloudArenaRivalDto
    {
        public string mirrorId;
        public string name;
        public int realmLevel;
        public int stage;
        public int specIndex;
        public int power;
        public int score;
        public int rank;
        public bool isRealPlayer;
    }

    [Serializable]
    public sealed class CloudArenaRivalsData
    {
        public CloudArenaRivalDto[] rivals;
        public int realCount;
        public int poolSize;
        public long serverTs;
    }

    [Serializable]
    public sealed class CloudArenaRivalsReply
    {
        public bool ok;
        public string code;
        public string error;
        public CloudArenaRivalsData data;
    }

    [Serializable]
    public sealed class LeaderboardReqBody
    {
        public string board;
        public int limit;
    }

    [Serializable]
    public sealed class CloudLeaderboardItem
    {
        public int rank;
        public string mirrorId;
        public string name;
        public int realmLevel;
        public int stage;
        public int specIndex;
        public int power;
        public int demonDamage;
        public bool isRealPlayer;
        public bool isSelf;
    }

    [Serializable]
    public sealed class CloudLeaderboardData
    {
        public string board;
        public CloudLeaderboardItem[] entries;
        public int myRank;
        public int realCount;
        public bool isWeekendCup;
        public long serverTs;
    }

    [Serializable]
    public sealed class CloudLeaderboardReply
    {
        public bool ok;
        public string code;
        public string error;
        public CloudLeaderboardData data;
    }

    /// <summary>
    /// 《刷宝大侠》极薄平台适配层（100% 经工作室唯一统一包 com.gp.publish-sdk 驱动）：
    /// - 统一初始化 PublishSdk（登录、CloudBase 双域容灾 HTTP、经分埋点、旁路 GameManage）；
    /// - 封装游戏专属 mohuo-api 云存档调用、首帧转发菜单与前后台事件钩子。
    /// </summary>
    public static class CloudBackend
    {
        static bool _inited;
        static bool _announced;
        static bool _shareInited;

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

#if MOHUO_WX
            // 建立 Assembly-CSharp → Gp.PublishSdk.WeChat 的显式强引用并确保微信驱动第一时间就绪，
            // 100% 杜绝 UnityLinker 静态裁剪导致微信真机退化为 anon 匿名登录并丢失 UnionID / GM 权限！
            Gp.PublishSdk.WeChat.WxRuntimeDriver.EnsureRegistered();
#endif

            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = CloudConfig.GameKey,
                AppVersion = AppVersionInfo.RawVersion,
                ManageIdentityCacheKey = CloudConfig.ManageIdentityKey,
                IsDevtoolsProvider = () => Gm.IsDevEnv,
                IsWeChatProvider = () => IsWechatRuntime,
                PlatformNameProvider = DetectAnalyticsPlatform,
                DeviceInfoProvider = BuildDeviceInfo,
                EnsureIdentityAsync = EnsureIdentityForManageAsync,
            });
            PublishSdk.Analytics.InstallUnityErrorHook();
            if (LiveOpsClient.Current != null && !string.IsNullOrEmpty(LiveOpsClient.Current.configVersion))
                PublishSdk.Analytics.SetConfigVersion(LiveOpsClient.Current.configVersion);

            if (PublishAuthClient.Session != null && !string.IsNullOrEmpty(PublishAuthClient.UserId))
            {
                PublishAuthClient.LogIdentity("cache", PublishAuthClient.Session);
                AnnounceReady();
            }
        }

        static Task EnsureIdentityForManageAsync(bool forceRefresh)
        {
            var tcs = new TaskCompletionSource<bool>();
            PublishAuthClient.Login((s, err) =>
            {
                if (err == null && s != null && !string.IsNullOrEmpty(s.userId))
                {
                    PublishAuthClient.LogIdentity("manage-refresh", s);
                    AnnounceReady();
                }
                tcs.TrySetResult(err == null);
            }, forceRefresh);
            return tcs.Task;
        }

        public static IEnumerator EnsureToken(Action<string> done, bool forceRefresh = false)
        {
            Init();
            if (!forceRefresh && PublishAuthClient.Session != null && PublishAuthClient.Session.IsValid(NowMs()))
            {
                if (!_announced)
                {
                    PublishAuthClient.LogIdentity("cache", PublishAuthClient.Session);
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
                PublishAuthClient.LogIdentity("login", session);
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

        /// <summary>拉取云端真实玩家异步镜像（用于演武场 1v1 实机对战；冷启动不足 3 人时由前端以【宗师幻影】透明补位）。</summary>
        public static IEnumerator FetchArenaRivals(int myPower, int myRank, int myScore, Action<CloudArenaRivalsData, string> done)
        {
            string err = null;
            yield return EnsureToken(e => err = e);
            if (err != null)
            {
                done?.Invoke(null, err);
                yield break;
            }

            string json = JsonUtility.ToJson(new ArenaRivalsReqBody
            {
                power = Math.Max(1200, myPower),
                rank = Math.Max(1, myRank),
                score = Math.Max(1000, myScore),
            });

            long status = 0;
            string text = null;
            string netErr = null;
            yield return PostJson(CloudConfig.ArenaRivalsPath, json, Token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });

            if (status == 401)
            {
                ClearToken();
                yield return EnsureToken(e => err = e, true);
                if (err != null)
                {
                    done?.Invoke(null, err);
                    yield break;
                }
                yield return PostJson(CloudConfig.ArenaRivalsPath, json, Token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });
            }

            CloudArenaRivalsReply reply = null;
            if (!string.IsNullOrEmpty(text))
            {
                try { reply = JsonUtility.FromJson<CloudArenaRivalsReply>(text); }
                catch (Exception) { reply = null; }
            }

            if (status == 200 && reply != null && reply.ok && reply.data != null)
                done?.Invoke(reply.data, null);
            else
                done?.Invoke(null, reply != null && !string.IsNullOrEmpty(reply.error) ? reply.error : (netErr ?? $"HTTP {status}"));
        }

        /// <summary>拉取云端全服 Top-30 天榜（战力榜 power / 推关榜 stage / 周末镇魔杯 demon），可选携带 JWT 自动标识我方排名。</summary>
        public static IEnumerator FetchLeaderboard(string boardType, Action<CloudLeaderboardData, string> done)
        {
            Init();
            string token = Token;
            if (string.IsNullOrEmpty(token))
            {
                string ignoreErr = null;
                yield return EnsureToken(e => ignoreErr = e);
                token = Token;
            }

            string json = JsonUtility.ToJson(new LeaderboardReqBody
            {
                board = string.IsNullOrEmpty(boardType) ? "power" : boardType,
                limit = 30,
            });

            long status = 0;
            string text = null;
            string netErr = null;
            yield return PostJson(CloudConfig.LeaderboardPath, json, token, CloudConfig.RequestTimeoutSec, (s, t, e) => { status = s; text = t; netErr = e; });

            CloudLeaderboardReply reply = null;
            if (!string.IsNullOrEmpty(text))
            {
                try { reply = JsonUtility.FromJson<CloudLeaderboardReply>(text); }
                catch (Exception) { reply = null; }
            }

            if (status == 200 && reply != null && reply.ok && reply.data != null)
                done?.Invoke(reply.data, null);
            else
                done?.Invoke(null, reply != null && !string.IsNullOrEmpty(reply.error) ? reply.error : (netErr ?? $"HTTP {status}"));
        }

        /// <summary>统一走 PublishSdk.Http（主备双域容灾），供 mohuo-api 云存档与活服配置复用。</summary>
        public static IEnumerator PostJson(string path, string json, string bearerToken, int timeoutSec, Action<long, string, string> done)
        {
            Init();
            Dictionary<string, string> headers = null;
            if (!string.IsNullOrEmpty(bearerToken))
                headers = new Dictionary<string, string> { ["Authorization"] = "Bearer " + bearerToken };

            var task = PublishSdk.Http.PostPathAsync(path, json ?? "{}", headers, Math.Max(3, timeoutSec) * 1000);
            while (!task.IsCompleted) yield return null;

            if (task.IsFaulted || task.Result == null)
            {
                string err = task.Exception?.GetBaseException()?.Message ?? "http_faulted";
                done?.Invoke(0, null, err);
                yield break;
            }
            done?.Invoke(task.Result.StatusCode, task.Result.RawText, task.Result.Error);
        }

        static void AnnounceReady()
        {
            if (string.IsNullOrEmpty(UserId)) return;
            LoginFailed = false;
            if (_announced) return;
            _announced = true;
            PublishSdk.Manage.OnAccountResolved(UserId);
            AccountReady?.Invoke();
        }

        // ==================== 微信小游戏宿主能力（转发 / 剪贴板 / 前后台） ====================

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
                WX.OnShareTimeline(resolve =>
                {
                    Analytics.Share("timeline");
                    resolve?.Invoke(new OnShareTimelineListenerResult
                    {
                        title = CloudConfig.ShareTitle,
                        imageUrl = CloudConfig.ShareImageUrl,
                        query = "from=share_timeline"
                    });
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
            WxClipboard.Copy(text);
        }

        /// <summary>主动拉起微信好友炫耀分享卡（非微信端安全回退并立刻触发回调，绝不阻断交互）。</summary>
        public static void TriggerShareCard(string title, string query, Action onTriggered)
        {
            Analytics.Share(string.IsNullOrEmpty(query) ? "share_card" : query);
#if MOHUO_WX
            try
            {
                WX.ShareAppMessage(new ShareAppMessageOption
                {
                    title = string.IsNullOrEmpty(title) ? CloudConfig.ShareTitle : title,
                    imageUrl = CloudConfig.ShareImageUrl,
                    query = string.IsNullOrEmpty(query) ? "from=share_card" : query,
                });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CloudBackend] ShareAppMessage failed: " + ex.Message);
            }
#endif
            onTriggered?.Invoke();
        }

        /// <summary>读取微信小游戏启动 scene 场景值（1104=我的小程序 / 1089=最近使用下拉 / 1103 / 1001），用于发放每日回访豪礼。</summary>
        public static int GetWeChatLaunchScene()
        {
#if MOHUO_WX
            try
            {
                var opt = WX.GetLaunchOptionsSync();
                if (opt != null) return (int)opt.scene;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CloudBackend] GetLaunchOptionsSync failed: " + ex.Message);
            }
#endif
            return 0;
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

        static PublishDeviceInfo BuildDeviceInfo()
        {
            var dev = PublishDeviceInfo.CollectDefault();
#if MOHUO_WX
            try
            {
                var info = WX.GetDeviceInfo();
                if (info != null)
                {
                    if (!string.IsNullOrEmpty(info.brand)) dev.Brand = info.brand.Trim();
                    if (!string.IsNullOrEmpty(info.model)) dev.Model = info.model.Trim();
                    if (!string.IsNullOrEmpty(info.system)) dev.System = info.system.Trim();
                }
            }
            catch (Exception) { }
#endif
            return dev;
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
