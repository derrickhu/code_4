using System;
using System.Collections.Generic;
using Gp.PublishSdk;
using UnityEngine;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《刷宝大侠》业务埋点薄适配层（100% 委托至 com.gp.publish-sdk v0.4 PublishSdk.Analytics）：
    /// - 严格遵循 SetUserId -> TrackSessionStart 时序防 DAU 双计；
    /// - 全链路采用 Publish SDK 标准事件 API（boot_milestone / level_* / ad_entry_show / ad_request / ad_show / ad_close / ad_error /
    ///   currency_change / tutorial_step / share_app_message / app_show / session_end / app_error）；
    /// - 自动化沙盒态（SaveManager.Volatile）静默不污染正式经分报表。
    /// </summary>
    public static class Analytics
    {
        static bool _sessionStarted;
        static int _levelId;
        static string _levelName = "";
        static string _mode = "main";
        static bool _mainLevel;
        static float _levelAt;
        static bool _levelOpen;
        static float _lastEndAt = -10f;
        static long _lastHideMs;

        public static void BindUser(string userId)
        {
            if (SaveManager.Volatile) return;
            CloudBackend.Init();
            if (!string.IsNullOrEmpty(userId))
            {
                PublishSdk.Analytics.SetUserId(userId, trackLogin: true, flushImmediately: true);
            }
            if (_sessionStarted) return;
            _sessionStarted = true;
            PublishSdk.Analytics.TrackSessionStart("main_boot", CloudSync.StatusSummary);
            _ = PublishSdk.Analytics.FlushAsync("session-start");
        }

        public static void BootMilestone(string stage, Dictionary<string, object> extra = null)
        {
            if (SaveManager.Volatile) return;
            CloudBackend.Init();
            PublishSdk.Analytics.TrackBootMilestone(stage, -1L, extra);
        }

        public static void SetConfigVersion(string version)
        {
            if (SaveManager.Volatile || string.IsNullOrEmpty(version)) return;
            CloudBackend.Init();
            PublishSdk.Analytics.SetConfigVersion(version);
        }

        public static void LevelStart(int levelId, string name, string mode = "main")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            if (_levelOpen) LevelFail("quit", 0, 0);
            _mainLevel = mode == "main";
            _mode = string.IsNullOrEmpty(mode) ? "main" : mode;
            _levelOpen = true;
            _levelId = levelId;
            _levelName = name ?? "";
            _levelAt = Time.realtimeSinceStartup;
            if (_mainLevel)
                PublishSdk.Analytics.TrackLevelStart(levelId.ToString(), LevelExtra(0, 0));
            else
                PublishSdk.Analytics.Track("mode_start", LevelExtra(0, 0, includeLevelId: true));
        }

        public static void LevelClear(int wave, int kills)
        {
            if (!_sessionStarted || !_levelOpen || SaveManager.Volatile) return;
            _levelOpen = false;
            long durMs = ElapsedLevelMs();
            if (_mainLevel)
                PublishSdk.Analytics.TrackLevelClear(_levelId.ToString(), durMs, LevelExtra(wave, kills));
            else
            {
                var p = LevelExtra(wave, kills, includeLevelId: true);
                p["duration_ms"] = durMs;
                PublishSdk.Analytics.Track("mode_clear", p);
            }
        }

        public static void LevelFail(string reason, int wave, int kills)
        {
            if (!_sessionStarted || !_levelOpen || SaveManager.Volatile) return;
            _levelOpen = false;
            long durMs = ElapsedLevelMs();
            string safeReason = string.IsNullOrEmpty(reason) ? "lose" : reason;
            if (_mainLevel)
                PublishSdk.Analytics.TrackLevelFail(_levelId.ToString(), safeReason, durMs, LevelExtra(wave, kills));
            else
            {
                var p = LevelExtra(wave, kills, includeLevelId: true);
                p["duration_ms"] = durMs;
                p["reason"] = safeReason;
                PublishSdk.Analytics.Track("mode_fail", p);
            }
        }

        public static void AdEntryShow(string scene, string adType = "rewarded")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackAdEntryShow(scene, NormalizeAdType(adType), BuildLevelExtra());
        }

        public static void AdRequest(string scene, string unitId = null, string adType = "rewarded")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackAdRequest(scene, NormalizeAdType(adType), unitId ?? "", BuildLevelExtra());
        }

        public static void AdShow(string scene, string unitId = null, string adType = "rewarded")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackAdShow(scene, NormalizeAdType(adType), unitId ?? "", BuildLevelExtra());
        }

        public static void AdClose(string scene, bool ended, string unitId = null, string adType = "rewarded")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackAdClose(scene, ended, NormalizeAdType(adType), unitId ?? "", BuildLevelExtra());
        }

        public static void AdError(string scene, string err, string unitId = null, string adType = "rewarded", int errCode = -1)
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackAdError(scene, errCode, err ?? "ad_error", NormalizeAdType(adType), unitId ?? "", BuildLevelExtra());
        }

        public static void CurrencyChange(string currency, long delta, long balanceAfter, string reason)
        {
            if (!_sessionStarted || SaveManager.Volatile || delta == 0L) return;
            PublishSdk.Analytics.TrackCurrencyChange(currency, delta, balanceAfter, reason);
        }

        public static void Share(string scene = "default")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackShare(scene);
        }

        public static void GuideStep(string step, int stage, int cleared)
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.TrackTutorialStep(step ?? "", new Dictionary<string, object>
            {
                ["stage"] = stage,
                ["cleared"] = cleared,
            });
        }

        public static void EconomyEvent(string eventName, string detail, int amount, int balance)
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            PublishSdk.Analytics.Track(eventName, new Dictionary<string, object>
            {
                ["detail"] = detail ?? "",
                ["amount"] = amount,
                ["balance"] = balance,
            });
        }

        public static void ProgressionEvent(string eventName, int stage, int power, int paramInt, string label = "")
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            var p = new Dictionary<string, object>
            {
                ["stage"] = stage,
                ["power"] = power,
                ["val"] = paramInt,
            };
            if (!string.IsNullOrEmpty(label)) p["label"] = label;
            PublishSdk.Analytics.Track(eventName, p);
        }

        public static void OnHide(string reason)
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            _lastHideMs = CloudBackend.NowMs();
            if (Time.realtimeSinceStartup - _lastEndAt < 1f)
            {
                _ = PublishSdk.Analytics.FlushAsync(reason ?? "hide");
                return;
            }
            _lastEndAt = Time.realtimeSinceStartup;
            PublishSdk.Analytics.TrackSessionEnd(reason ?? "app-hide");
        }

        public static void OnShow()
        {
            if (!_sessionStarted || SaveManager.Volatile) return;
            long bgMs = _lastHideMs > 0L ? Math.Max(0L, CloudBackend.NowMs() - _lastHideMs) : 0L;
            _lastHideMs = 0L;
            PublishSdk.Analytics.TrackAppShow(bgMs);
            PublishSdk.Analytics.CaptureLaunchAttribution(null, true);
        }

        static string NormalizeAdType(string adType)
        {
            if (string.IsNullOrEmpty(adType) || adType == "reward") return "rewarded";
            return adType;
        }

        static long ElapsedLevelMs() =>
            Mathf.Max(0, Mathf.RoundToInt((Time.realtimeSinceStartup - _levelAt) * 1000f));

        static Dictionary<string, object> BuildLevelExtra()
        {
            if (!_levelOpen) return null;
            return new Dictionary<string, object>
            {
                ["level_id"] = _levelId,
                ["mode"] = _mode,
            };
        }

        static Dictionary<string, object> LevelExtra(int wave, int kills, bool includeLevelId = false)
        {
            var p = new Dictionary<string, object>
            {
                ["level_name"] = _levelName,
                ["mode"] = _mode,
            };
            if (includeLevelId) p["level_id"] = _levelId;
            if (wave > 0) p["wave"] = wave;
            if (kills > 0) p["kills"] = kills;
            return p;
        }
    }
}
