#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX_AD
#endif
using System;
using System.Collections.Generic;
using ShadowForge.Platform;
using UnityEngine;
#if MOHUO_WX_AD
using WeChatWASM;
#endif

namespace ShadowForge
{
    /// <summary>
    /// 《墨火问剑》全 IAA 激励视频广告位与统一权益网关：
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

        public static bool HasAdFreePass { get; set; }
        public static int AdSkipTickets { get; set; }
        public static bool IsAdShowing { get; private set; }

#if MOHUO_WX_AD
        static readonly Dictionary<string, WXRewardedVideoAd> _adPool = new Dictionary<string, WXRewardedVideoAd>();
        static Action _pendingGrant;
        static Action _pendingCancel;
        static string _pendingScene;
        static string _pendingUnit;
#endif

        public static string ResolveAdUnitId(string sceneId)
        {
            string id = "";
            if (sceneId == "offline_double") id = UnitOfflineDouble;
            else if (sceneId == "auto_privilege") id = UnitAutoPrivilege;
            else if (sceneId == "forge_speedup") id = UnitForgeSpeedup;
            else if (sceneId == "cavern_stamina") id = UnitCavernStamina;
            else if (sceneId == "equip_reforge") id = UnitEquipReforge;
            else if (!string.IsNullOrEmpty(sceneId) && sceneId.StartsWith("shop_")) id = UnitShopSupply;
            return !string.IsNullOrEmpty(id) ? id : DefaultRewardedUnitId;
        }

        public static void RequestReward(string sceneId, Action onGranted, Action onCancelled = null)
        {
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
            Analytics.AdRequest(sceneId, string.IsNullOrEmpty(unitId) ? "reward_default" : unitId);

#if MOHUO_WX_AD
            if (!string.IsNullOrEmpty(unitId))
            {
                ShowWechatRewarded(sceneId, unitId, onGranted, onCancelled);
                return;
            }
            if (!Gm.IsDevEnv)
            {
                Analytics.AdError(sceneId, "ad_unit_not_configured", "reward_default");
                Debug.LogWarning($"[RewardGate] Rewarded ad unit not configured for scene={sceneId}");
                onCancelled?.Invoke();
                return;
            }
#endif
            // 编辑器 / 微信开发者工具无广告位时演示发放
            Analytics.AdShow(sceneId, "dev_mock");
            Analytics.AdClose(sceneId, true, "dev_mock");
            Debug.Log($"[RewardGate] DevEnv mock granted scene={sceneId}");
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

            if (!_adPool.TryGetValue(unitId, out var ad) || ad == null)
            {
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
                    Analytics.AdError(_pendingScene, err != null ? err.errMsg : "ad_error", _pendingUnit);
                    var cancel = _pendingCancel;
                    _pendingGrant = null;
                    _pendingCancel = null;
                    cancel?.Invoke();
                });
                _adPool[unitId] = ad;
            }

            ad.Show(
                _ => Analytics.AdShow(sceneId, unitId),
                _ => ad.Load(
                    __ => ad.Show(___ => Analytics.AdShow(sceneId, unitId), err =>
                    {
                        AudioListener.pause = false;
                        IsAdShowing = false;
                        Analytics.AdError(sceneId, err != null ? err.errMsg : "show_fail", unitId);
                        var cancel = _pendingCancel;
                        _pendingGrant = null;
                        _pendingCancel = null;
                        cancel?.Invoke();
                    }),
                    err =>
                    {
                        AudioListener.pause = false;
                        IsAdShowing = false;
                        Analytics.AdError(sceneId, err != null ? err.errMsg : "load_fail", unitId);
                        var cancel = _pendingCancel;
                        _pendingGrant = null;
                        _pendingCancel = null;
                        cancel?.Invoke();
                    }));
        }
#endif
    }
}
