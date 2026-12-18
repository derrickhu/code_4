#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX_AD
#endif
using System;
using System.Collections.Generic;
using ShadowForge.Platform;
using ShadowForge.Sim;
using UnityEngine;
#if MOHUO_WX_AD
using WeChatWASM;
#endif

namespace ShadowForge
{
    /// <summary>
    /// 《刷宝大侠》全 IAA 激励视频广告位与统一权益网关：
    /// 1. 微信多广告位铁律：按 adUnitId 缓存实例且必传 multiton = true；
    /// 2. isAdShowing 全局互斥锁防重入 + 播放期间静音 + 严格校验 res.isEnded == true 才发奖；
    /// 3. 全链路同步上报经分 Analytics.AdRequest / AdShow / AdClose / AdError；
    /// 4. 仅在本地开发环境（Gm.IsDevEnv）且广告位尚未填写时允许演示直领，真机绝不静默白给。
    /// </summary>
    public static class RewardGate
    {
        public const string DefaultRewardedUnitId = "";
        public const string UnitOfflineDouble = "";
        public const string UnitAutoPrivilege = "";
        public const string UnitForgeSpeedup = "";
        public const string UnitCavernStamina = "";
        public const string UnitShopSupply = "";
        public const string UnitEquipReforge = "";
        public const string UnitBattlePass = "";
        public const string UnitEncounter = "";
        public const string UnitBossBlessing = "";
        public const string UnitLockedReforge = "";

        public const int MaxDailyNoFillShareFallback = 2;
        const string FallbackDayKey = "mohuo_ad_fb_day";
        const string FallbackCntKey = "mohuo_ad_fb_cnt";

        public static bool HasAdFreePass { get; set; }
        public static int AdSkipTickets { get; set; }
        public static bool IsAdShowing { get; private set; }
        public static event Action<string> OnAdNotice;

#if MOHUO_WX_AD
        static readonly Dictionary<string, WXRewardedVideoAd> _adPool = new Dictionary<string, WXRewardedVideoAd>();
        static Action _pendingGrant;
        static Action _pendingCancel;
        static string _pendingScene;
        static string _pendingUnit;
#endif

        public static string ResolveAdUnitId(string sceneId)
        {
            // 优先使用远程活服热下发的广告位 ID（过审拿到微信流量主广告位后，免发包 60 秒热切全场景分账！）
            string remote = LiveOpsEvaluator.ResolveAdUnitId(LiveOpsClient.Current, sceneId);
            if (!string.IsNullOrEmpty(remote)) return remote;

            string id = "";
            if (sceneId == "offline_double") id = UnitOfflineDouble;
            else if (sceneId == "auto_privilege") id = UnitAutoPrivilege;
            else if (sceneId == "forge_speedup" || sceneId == "worldtree_speedup") id = UnitForgeSpeedup;
            else if (sceneId == "cavern_stamina") id = UnitCavernStamina;
            else if (sceneId == "equip_reforge") id = UnitEquipReforge;
            else if (sceneId == "locked_reforge") id = !string.IsNullOrEmpty(UnitLockedReforge) ? UnitLockedReforge : UnitEquipReforge;
            else if (sceneId == "battlepass_premium") id = UnitBattlePass;
            else if (sceneId == "boss_blessing") id = UnitBossBlessing;
            else if (!string.IsNullOrEmpty(sceneId) && sceneId.StartsWith("encounter_", StringComparison.Ordinal)) id = UnitEncounter;
            else if (!string.IsNullOrEmpty(sceneId) && sceneId.StartsWith("shop_", StringComparison.Ordinal)) id = UnitShopSupply;
            return !string.IsNullOrEmpty(id) ? id : DefaultRewardedUnitId;
        }

        public static bool IsNoFillError(int errCode, string errMsg) =>
            LiveOpsEvaluator.IsAdNoFillError(errCode, errMsg);

        static int GetTodayDayKeyUtc8()
        {
            var utc8 = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
            return utc8.Year * 10000 + utc8.Month * 100 + utc8.Day;
        }

        static bool TryConsumeDailyNoFillShareQuota(out int usedAfter)
        {
            int today = GetTodayDayKeyUtc8();
            int savedDay = PlayerPrefs.GetInt(FallbackDayKey, 0);
            int cnt = savedDay == today ? PlayerPrefs.GetInt(FallbackCntKey, 0) : 0;
            if (cnt >= MaxDailyNoFillShareFallback)
            {
                usedAfter = cnt;
                return false;
            }
            cnt++;
            PlayerPrefs.SetInt(FallbackDayKey, today);
            PlayerPrefs.SetInt(FallbackCntKey, cnt);
            PlayerPrefs.Save();
            usedAfter = cnt;
            return true;
        }

        static void HandleAdFailureWithFallback(string sceneId, string unitId, int errCode, string errMsg, Action grant, Action cancel)
        {
            Analytics.AdError(sceneId, string.IsNullOrEmpty(errMsg) ? "ad_error" : errMsg, unitId, "rewarded", errCode);
            if (IsNoFillError(errCode, errMsg) && grant != null && TryConsumeDailyNoFillShareQuota(out int used))
            {
                Analytics.EconomyEvent("ad_fallback_share", sceneId ?? "default", used, MaxDailyNoFillShareFallback - used);
                CloudBackend.TriggerShareCard(
                    "水墨重剑免费刷神装！我在《刷宝大侠》等你同闯江湖！",
                    $"from=ad_fallback&scene={sceneId}",
                    () =>
                    {
                        OnAdNotice?.Invoke($"广告库存暂缺，已通过分享免费领奖（今日兜底 {used}/{MaxDailyNoFillShareFallback}）");
                        grant.Invoke();
                    });
                return;
            }
            OnAdNotice?.Invoke("广告加载中或库存暂缺，请稍后再试");
            cancel?.Invoke();
        }

        public static void RequestReward(string sceneId, Action onGranted, Action onCancelled = null)
        {
            var liveAds = LiveOpsClient.Current != null ? LiveOpsClient.Current.ads : null;
            if (liveAds != null && !liveAds.enabled)
            {
                Analytics.AdError(sceneId, "liveops_ads_killswitch", "disabled");
                onCancelled?.Invoke();
                return;
            }
            if (IsAdShowing)
            {
                onCancelled?.Invoke();
                return;
            }
            if (HasAdFreePass)
            {
                onGranted?.Invoke();
                return;
            }
            if (AdSkipTickets > 0)
            {
                AdSkipTickets--;
                onGranted?.Invoke();
                return;
            }

            string unitId = ResolveAdUnitId(sceneId);
            Analytics.AdRequest(sceneId, string.IsNullOrEmpty(unitId) ? "reward_reserved" : unitId);

#if MOHUO_WX_AD
            if (!string.IsNullOrEmpty(unitId))
            {
                ShowWechatRewarded(sceneId, unitId, onGranted, onCancelled);
                return;
            }
            bool preFilingAllow = liveAds != null && liveAds.allowPreFilingFreeClaim;
            if (!Gm.IsDevEnv && !preFilingAllow)
            {
                Analytics.AdError(sceneId, "ad_unit_not_configured", "reward_reserved");
                Debug.LogWarning($"[RewardGate] Rewarded ad unit not configured for scene={sceneId}");
                onCancelled?.Invoke();
                return;
            }
#endif
            // 编辑器 / 开发者工具 / 备案前广告位预留模式（allowPreFilingFreeClaim=true）直发演示并记录漏斗
            string mockUnit = Gm.IsDevEnv ? "dev_mock" : "pre_filing_reserved";
            Analytics.AdShow(sceneId, mockUnit);
            Analytics.AdClose(sceneId, true, mockUnit);
            Debug.Log($"[RewardGate] Reserved/Dev granted scene={sceneId} mode={mockUnit}");
            onGranted?.Invoke();
        }

#if MOHUO_WX_AD
        static void ShowWechatRewarded(string sceneId, string unitId, Action onGranted, Action onCancelled)
        {
            IsAdShowing = true;
            _pendingScene = sceneId;
            _pendingUnit = unitId;
            _pendingGrant = onGranted;
            _pendingCancel = onCancelled;
            AudioListener.pause = true;

            bool createdNow = false;
            if (!_adPool.TryGetValue(unitId, out var ad) || ad == null)
            {
                createdNow = true;
                ad = WX.CreateRewardedVideoAd(new WXCreateRewardedVideoAdParam
                {
                    adUnitId = unitId,
                    multiton = true
                });
                ad.OnClose(res =>
                {
                    AudioListener.pause = false;
                    IsAdShowing = false;
                    bool ended = res != null && res.isEnded;
                    Analytics.AdClose(_pendingScene, ended, _pendingUnit);
                    var grant = _pendingGrant;
                    var cancel = _pendingCancel;
                    _pendingGrant = null;
                    _pendingCancel = null;
                    if (ended) grant?.Invoke();
                    else cancel?.Invoke();
                });
                ad.OnError(err =>
                {
                    AudioListener.pause = false;
                    IsAdShowing = false;
                    int code = err != null ? (int)err.errCode : -1;
                    string msg = err != null ? err.errMsg : "ad_error";
                    var grant = _pendingGrant;
                    var cancel = _pendingCancel;
                    string sc = _pendingScene;
                    string un = _pendingUnit;
                    _pendingGrant = null;
                    _pendingCancel = null;
                    HandleAdFailureWithFallback(sc, un, code, msg, grant, cancel);
                });
                _adPool[unitId] = ad;
            }

            // 微信 multiton 首建实例须先 Load 再 Show，避免盲调 Show 触发双倍请求导致曝光率腰斩（AD_DOUBLE_LOAD_WASTE 防线）
            if (createdNow)
            {
                ad.Load(
                    _ => ad.Show(__ => Analytics.AdShow(sceneId, unitId), err =>
                    {
                        AudioListener.pause = false;
                        IsAdShowing = false;
                        var grant = _pendingGrant;
                        var cancel = _pendingCancel;
                        _pendingGrant = null;
                        _pendingCancel = null;
                        HandleAdFailureWithFallback(sceneId, unitId, -1, err != null ? err.errMsg : "show_failed", grant, cancel);
                    }),
                    err =>
                    {
                        AudioListener.pause = false;
                        IsAdShowing = false;
                        var grant = _pendingGrant;
                        var cancel = _pendingCancel;
                        _pendingGrant = null;
                        _pendingCancel = null;
                        HandleAdFailureWithFallback(sceneId, unitId, -1, err != null ? err.errMsg : "load_failed", grant, cancel);
                    });
                return;
            }

            ad.Show(
                _ => Analytics.AdShow(sceneId, unitId),
                _ => ad.Load(
                    __ => ad.Show(___ => Analytics.AdShow(sceneId, unitId), err =>
                    {
                        AudioListener.pause = false;
                        IsAdShowing = false;
                        var grant = _pendingGrant;
                        var cancel = _pendingCancel;
                        _pendingGrant = null;
                        _pendingCancel = null;
                        HandleAdFailureWithFallback(sceneId, unitId, -1, err != null ? err.errMsg : "show_fail", grant, cancel);
                    }),
                    err =>
                    {
                        AudioListener.pause = false;
                        IsAdShowing = false;
                        var grant = _pendingGrant;
                        var cancel = _pendingCancel;
                        _pendingGrant = null;
                        _pendingCancel = null;
                        HandleAdFailureWithFallback(sceneId, unitId, -1, err != null ? err.errMsg : "load_fail", grant, cancel);
                    }));
        }
#endif
    }
}
