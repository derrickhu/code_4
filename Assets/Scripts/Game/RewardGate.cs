using System;
using UnityEngine;

namespace ShadowForge
{
    /// <summary>
    /// 全 IAA / 未来 IAP 混合变现统一权益网关（第一期 Demo 桩实现）：
    /// - 全 IAA 期对接微信流量主激励视频；
    /// - 未来扩展 IAP 时仅需在此检查 HasAdFreePass / AdSkipTickets，即可让全部广告点零改动转为直领。
    /// </summary>
    public static class RewardGate
    {
        public static bool HasAdFreePass { get; set; }
        public static int AdSkipTickets { get; set; }

        public static void RequestReward(string sceneId, Action onGranted, Action onCancelled = null)
        {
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
            // Demo 期免外网阻塞直接发放；第三期接入 WeChatWASM RewardedVideoAd
            Debug.Log($"[RewardGate] Demo granted scene={sceneId}");
            onGranted?.Invoke();
        }
    }
}
