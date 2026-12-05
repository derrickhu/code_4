using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《墨火问剑》经分上报客户端（game_key = mohuo，信封严格对齐 @gp/analytics-sdk -> analytics-ingest/track）：
    /// 1. 严格遵循 setAnalyticsUserId (BindUser) -> session_start 顺序，杜绝 DAU 双计；
    /// 2. 编辑器 / 自动化验收（Volatile）自动静默不污染正式报表；
    /// 3. 离线 PlayerPrefs 队列持久化 + 15s 周期冲刷 + OnHide/Quit 落盘，复用 CloudBackend 双域主备容灾。
    /// </summary>
    public static class Analytics
    {
        const string SdkVersion = "0.2.0-cs";
        const int Bulk = 20;
        const int MaxQueue = 200;

        static bool _ready;
        static bool _sessionStarted;
        static string _userId = "";
        static bool _sending;
        static string _anonId;
        static string _sessionId;
        static int _seq;
        static int _levelId;
        static string _levelName = "";
        static string _mode = "main";
        static bool _mainLevel;
        static float _levelAt;
        static bool _levelOpen;
        static float _lastEndAt = -10f;
        static readonly List<string> Queue = new List<string>();
        static Pump _pump;

        public static void BindUser(string userId)
        {
            Ensure();
            if (!string.IsNullOrEmpty(userId) && string.IsNullOrEmpty(_userId))
            {
                _userId = userId;
                Track("login", Param.Of("from_anonymous", true));
                Flush();
            }
            if (_sessionStarted) return;
            _sessionStarted = true;
            Track("session_start", Param.Of("entry", "main").Bool("with_user_id", !string.IsNullOrEmpty(_userId)));
            Flush();
        }

        public static void LevelStart(int levelId, string name, string mode = "main")
        {
            if (!_sessionStarted) return;
            if (_levelOpen) LevelFail("quit", 0, 0);
            _mainLevel = mode == "main";
            _mode = string.IsNullOrEmpty(mode) ? "main" : mode;
            _levelOpen = true;
            _levelId = levelId;
            _levelName = name ?? "";
            _levelAt = Time.realtimeSinceStartup;
            Track(_mainLevel ? "level_start" : "mode_start", LevelParams(null, 0, 0));
        }

        public static void LevelClear(int wave, int kills)
        {
            if (!_sessionStarted || !_levelOpen) return;
            _levelOpen = false;
            Track(_mainLevel ? "level_clear" : "mode_clear", LevelParams(null, wave, kills));
        }

        public static void LevelFail(string reason, int wave, int kills)
        {
            if (!_sessionStarted || !_levelOpen) return;
            _levelOpen = false;
            Track(_mainLevel ? "level_fail" : "mode_fail", LevelParams(string.IsNullOrEmpty(reason) ? "lose" : reason, wave, kills));
        }

        public static void AdRequest(string scene, string unitId = null, string adType = "reward")
            => Ad("ad_request", scene, null, unitId, adType, null);

        public static void AdShow(string scene, string unitId = null, string adType = "reward")
            => Ad("ad_show", scene, null, unitId, adType, null);

        public static void AdClose(string scene, bool ended, string unitId = null, string adType = "reward")
            => Ad("ad_close", scene, ended, unitId, adType, null);

        public static void AdError(string scene, string err, string unitId = null, string adType = "reward")
            => Ad("ad_error", scene, null, unitId, adType, err);

        public static void GuideStep(string step, int stage, int cleared)
        {
            if (!_sessionStarted) return;
            Track("guide_step", Param.Of("step", step ?? "").Num("stage", stage).Num("cleared", cleared));
        }

        public static void EconomyEvent(string eventName, string detail, int amount, int balance)
        {
            if (!_sessionStarted) return;
            Track(eventName, Param.Of("detail", detail ?? "").Num("amount", amount).Num("balance", balance));
        }

        public static void ProgressionEvent(string eventName, int stage, int power, int paramInt, string label = "")
        {
            if (!_sessionStarted) return;
            var p = Param.Of("stage", stage).Num("power", power).Num("val", paramInt);
            if (!string.IsNullOrEmpty(label)) p.Str("label", label);
            Track(eventName, p);
        }

        static void Ad(string name, string scene, bool? ended, string unitId, string adType, string err)
        {
            if (!_sessionStarted) return;
            string type = string.IsNullOrEmpty(adType) ? "reward" : adType;
            string unit = string.IsNullOrEmpty(unitId) ? type : unitId;
            Param p = Param.Of("ad_unit_id", unit)
                .Str("ad_type", type)
                .Str("scene", string.IsNullOrEmpty(scene) ? "unknown" : scene);
            if (_levelOpen) p.Num("level_id", _levelId).Str("mode", _mode);
            if (ended.HasValue) p.Bool("is_ended", ended.Value);
            if (!string.IsNullOrEmpty(err)) p.Str("err_msg", err);
            Track(name, p);
        }

        static Param LevelParams(string reason, int wave, int kills)
        {
            int duration = Mathf.Max(0, Mathf.RoundToInt((Time.realtimeSinceStartup - _levelAt) * 1000f));
            Param p = Param.Of("level_id", _levelId).Str("level_name", _levelName).Str("mode", _mode);
            if (reason != null) p.Num("duration_ms", duration).Str("reason", reason).Num("wave", wave).Num("kills", kills);
            else if (!_levelOpen) p.Num("duration_ms", duration).Num("wave", wave).Num("kills", kills);
            return p;
        }

        static void Ensure()
        {
            if (_ready) return;
            _anonId = PlayerPrefs.GetString(CloudConfig.AnalyticsAnonKey, "");
            if (string.IsNullOrEmpty(_anonId))
            {
                _anonId = NewId();
                PlayerPrefs.SetString(CloudConfig.AnalyticsAnonKey, _anonId);
                PlayerPrefs.Save();
            }
            _sessionId = NewId();
            Restore();
            var go = new GameObject("MohuoAnalytics");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _pump = go.AddComponent<Pump>();
            _ready = true;
        }

        public static void OnHide(string reason)
        {
            if (!_ready || !_sessionStarted) return;
            if (Time.realtimeSinceStartup - _lastEndAt < 1f)
            {
                Flush();
                return;
            }
            _lastEndAt = Time.realtimeSinceStartup;
            Track("session_end", Param.Of("reason", reason));
            Flush();
        }

        static void Track(string name, Param param)
        {
            if (Application.isEditor || SaveManager.Volatile || !_ready || string.IsNullOrEmpty(name)) return;
            _seq++;
            Queue.Add(Envelope(name, param));
            while (Queue.Count > MaxQueue) Queue.RemoveAt(0);
            if (Queue.Count >= Bulk) Flush();
        }

        public static void Flush()
        {
            if (!_ready || _pump == null || _sending || Queue.Count == 0) return;
            Persist();
            _pump.StartCoroutine(Send());
        }

        static IEnumerator Send()
        {
            _sending = true;
            int n = Mathf.Min(Bulk, Queue.Count);
            var body = new StringBuilder(256 * n);
            body.Append("{\"batch\":[");
            for (int i = 0; i < n; i++)
            {
                if (i > 0) body.Append(',');
                body.Append(Queue[i]);
            }
            body.Append("]}");

            long status = 0;
            yield return CloudBackend.PostJson(CloudConfig.AnalyticsPath, body.ToString(), null, 8, (s, _, __) => status = s);

            bool clientErr = status >= 400 && status < 500;
            bool ok = status >= 200 && status < 300;
            if (ok || clientErr)
            {
                int drop = Mathf.Min(n, Queue.Count);
                if (drop > 0) Queue.RemoveRange(0, drop);
                if (clientErr) Debug.LogWarning("[Analytics] drop batch status=" + status);
            }
            Persist();
            _sending = false;
            if (ok && Queue.Count >= Bulk) Flush();
        }

        static string Envelope(string name, Param param)
        {
            string ver = string.IsNullOrEmpty(Application.version) ? "1.0.0" : Application.version;
            CloudBackend.CollectDeviceInfo(out string brand, out string model, out string sys);
            var sb = new StringBuilder(512);
            sb.Append("{\"event_id\":").Append(Json(NewId()));
            sb.Append(",\"event_name\":").Append(Json(name));
            sb.Append(",\"event_ts\":").Append(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"game_key\":").Append(Json(CloudConfig.GameKey));
            sb.Append(",\"app_version\":").Append(Json(ver));
            sb.Append(",\"sdk_version\":").Append(Json(SdkVersion));
            sb.Append(",\"platform\":").Append(Json(CloudBackend.DetectAnalyticsPlatform()));
            sb.Append(",\"user_id\":").Append(Json(_userId ?? ""));
            sb.Append(",\"anonymous_id\":").Append(Json(_anonId));
            sb.Append(",\"session_id\":").Append(Json(_sessionId));
            sb.Append(",\"session_seq\":").Append(_seq.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"device\":{");
            sb.Append("\"brand\":").Append(Json(brand));
            sb.Append(",\"model\":").Append(Json(model));
            sb.Append(",\"system\":").Append(Json(sys));
            sb.Append(",\"sdk_version\":\"\"");
            sb.Append(",\"screen_w\":").Append(Screen.width.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"screen_h\":").Append(Screen.height.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"network\":\"unknown\"}");
            sb.Append(",\"params\":").Append(param.Json());
            sb.Append('}');
            return sb.ToString();
        }

        static void Restore()
        {
            string raw = PlayerPrefs.GetString(CloudConfig.AnalyticsQueueKey, "");
            if (string.IsNullOrEmpty(raw) || raw.Length < 2 || raw[0] != '[') return;
            int i = 1;
            while (i < raw.Length)
            {
                while (i < raw.Length && (raw[i] == ',' || raw[i] == ' ' || raw[i] == '\n')) i++;
                if (i >= raw.Length || raw[i] == ']') break;
                if (raw[i] != '{') break;
                int depth = 0, start = i;
                bool str = false, esc = false;
                for (; i < raw.Length; i++)
                {
                    char c = raw[i];
                    if (str)
                    {
                        if (esc) esc = false;
                        else if (c == '\\') esc = true;
                        else if (c == '"') str = false;
                        continue;
                    }
                    if (c == '"') str = true;
                    else if (c == '{') depth++;
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            i++;
                            Queue.Add(raw.Substring(start, i - start));
                            break;
                        }
                    }
                }
            }
        }

        static void Persist()
        {
            int from = Mathf.Max(0, Queue.Count - 40);
            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = from; i < Queue.Count; i++)
            {
                if (i > from) sb.Append(',');
                sb.Append(Queue[i]);
            }
            sb.Append(']');
            string raw = sb.ToString();
            if (raw.Length > 48000) raw = "[]";
            PlayerPrefs.SetString(CloudConfig.AnalyticsQueueKey, raw);
            PlayerPrefs.Save();
        }

        static string NewId()
        {
            const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var bytes = Guid.NewGuid().ToByteArray();
            var sb = new StringBuilder(22);
            for (int i = 0; i < 22; i++) sb.Append(chars[bytes[i % bytes.Length] % chars.Length]);
            return sb.ToString();
        }

        static string Json(string v)
        {
            if (string.IsNullOrEmpty(v)) return "\"\"";
            var sb = new StringBuilder(v.Length + 2);
            sb.Append('"');
            for (int i = 0; i < v.Length && sb.Length < 500; i++)
            {
                char c = v[i];
                if (c == '\\' || c == '"') sb.Append('\\').Append(c);
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c < 32) continue;
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        sealed class Param
        {
            readonly StringBuilder _sb = new StringBuilder("{");
            bool _first = true;

            public static Param Of(string k, string v) => new Param().Str(k, v);
            public static Param Of(string k, bool v) => new Param().Bool(k, v);
            public static Param Of(string k, int v) => new Param().Num(k, v);

            public Param Str(string key, string v) { Add(key); _sb.Append(Analytics.Json(v)); return this; }
            public Param Num(string key, int v) { Add(key); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); return this; }
            public Param Bool(string key, bool v) { Add(key); _sb.Append(v ? "true" : "false"); return this; }

            void Add(string key)
            {
                if (!_first) _sb.Append(',');
                _first = false;
                _sb.Append(Analytics.Json(key)).Append(':');
            }

            public string Json() { _sb.Append('}'); return _sb.ToString(); }
        }

        sealed class Pump : MonoBehaviour
        {
            float _next;

            void Update()
            {
                if (Time.realtimeSinceStartup < _next) return;
                _next = Time.realtimeSinceStartup + 15f;
                Flush();
            }

            void OnApplicationPause(bool paused) { if (paused) OnHide("app-pause"); }
            void OnApplicationQuit() { OnHide("quit"); }
        }
    }
}
