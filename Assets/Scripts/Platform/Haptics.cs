#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX_HAPTICS
#endif
using System;
using UnityEngine;
#if MOHUO_WX_HAPTICS
using WeChatWASM;
#endif

namespace ShadowForge.Platform
{
    public enum HapticIntensity
    {
        Light = 0,
        Medium = 1,
        Heavy = 2
    }

    /// <summary>
    /// 全游统一真机触感震动服务（微信小游戏 WX.VibrateShort 分层震动 + 45ms 防手麻节流 + PlayerPrefs 持久化开关）：
    /// - Light：高频点击反馈（魂晶球释放、穿戴/分解、槽位强化、心法/剑灵连升、招财金猪连拍、战场点屏助威）；
    /// - Medium：中级高潮反馈（墨火剑意斩天、双灵合击、首领破盾、剑灵升星、史诗/传说掉落）；
    /// - Heavy：终极爆发反馈（神话/太古神装降临、十连逆袭/神话揭晓、境界渡劫、首领伏诛胜利）。
    /// </summary>
    public static class Haptics
    {
        const string PrefKey = "mohuo_haptics_enabled";
        public const float DefaultMinGapSec = 0.045f;
        public const float UpgradeOverrideGapSec = 0.020f;

        static bool _loaded;
        static bool _enabled = true;
        static float _lastPulseTime = -999f;
        static HapticIntensity _lastIntensity = HapticIntensity.Light;

        public static int TotalPulsesEmitted { get; private set; }
        public static HapticIntensity LastEmittedIntensity { get; private set; }

        public static bool Enabled
        {
            get
            {
                EnsureLoaded();
                return _enabled;
            }
            set
            {
                _loaded = true;
                _enabled = value;
                try
                {
                    PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
                    PlayerPrefs.Save();
                }
                catch (Exception) { }
            }
        }

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                _enabled = PlayerPrefs.GetInt(PrefKey, 1) != 0;
            }
            catch (Exception)
            {
                _enabled = true;
            }
        }

        public static void Light() => Pulse(HapticIntensity.Light);
        public static void Medium() => Pulse(HapticIntensity.Medium);
        public static void Heavy() => Pulse(HapticIntensity.Heavy);

        public static bool Pulse(HapticIntensity intensity)
        {
            return PulseAt(intensity, Time.unscaledTime);
        }

        /// <summary>支持确定性单测注入时间戳的节流入口。</summary>
        public static bool PulseAt(HapticIntensity intensity, float nowSec)
        {
            EnsureLoaded();
            if (!_enabled) return false;

            float gap = nowSec - _lastPulseTime;
            bool isUpgrade = intensity > _lastIntensity;
            float minGap = isUpgrade ? UpgradeOverrideGapSec : DefaultMinGapSec;
            if (gap >= 0f && gap < minGap) return false;

            _lastPulseTime = nowSec;
            _lastIntensity = intensity;
            LastEmittedIntensity = intensity;
            TotalPulsesEmitted++;

#if MOHUO_WX_HAPTICS
            try
            {
                string typeStr = intensity == HapticIntensity.Heavy ? "heavy"
                    : (intensity == HapticIntensity.Medium ? "medium" : "light");
                WX.VibrateShort(new VibrateShortOption { type = typeStr });
            }
            catch (Exception) { }
#endif
            return true;
        }

        public static void ResetStatsForTest()
        {
            _lastPulseTime = -999f;
            _lastIntensity = HapticIntensity.Light;
            TotalPulsesEmitted = 0;
            LastEmittedIntensity = HapticIntensity.Light;
        }
    }
}
