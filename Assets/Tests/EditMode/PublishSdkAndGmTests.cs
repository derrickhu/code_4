using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Gp.PublishSdk;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 《刷宝大侠》Publish SDK v0.4 全链路能力 + 细粒度权限 GM 工坊 + 工作室 v2.0 统一启动 Loading 标准 自动化单测套件。
    /// 全部采用确定性内存存储与可控 HTTP 传输 Mock（零真实网络依赖），可随时在本地与 CI/影子工程秒级回归。
    /// </summary>
    [TestFixture]
    public sealed class PublishSdkAndGmTests
    {
        // ==================== 确定性测试替身 ====================

        sealed class MemoryStorage : IPublishStorage
        {
            public readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.Ordinal);
            public string GetString(string key) => !string.IsNullOrEmpty(key) && Map.TryGetValue(key, out var v) ? v : null;
            public void SetString(string key, string value) { if (!string.IsNullOrEmpty(key)) Map[key] = value ?? ""; }
            public void Remove(string key) { if (!string.IsNullOrEmpty(key)) Map.Remove(key); }
        }

        sealed class RecordedRequest
        {
            public string Url;
            public string Body;
            public Dictionary<string, string> Headers;
        }

        sealed class MockHttpTransport : IPublishHttpTransport
        {
            public readonly List<RecordedRequest> Requests = new List<RecordedRequest>();
            public Func<string, string, PublishHttpResponse> Handler;

            public Task<PublishHttpResponse> PostJsonAsync(
                string url,
                string jsonBody,
                Dictionary<string, string> headers = null,
                int timeoutMs = PublishSdkConfig.DefaultRequestTimeoutMs)
            {
                Requests.Add(new RecordedRequest { Url = url, Body = jsonBody, Headers = headers });
                var resp = Handler != null
                    ? Handler(url, jsonBody)
                    : new PublishHttpResponse { StatusCode = 200, RawText = "{\"ok\":true}" };
                return Task.FromResult(resp);
            }
        }

        sealed class MockWxDriver : IWxPlatformDriver
        {
            public bool IsWeChatRuntime { get; set; } = true;
            public string EnvVersion { get; set; } = "trial";
            public string OnlineVersion { get; set; } = "1.0.5";
            public int HideLoadingCalls { get; private set; }
            public string LastCopiedText { get; private set; } = "";

            public void Login(Action<string> onCode, Action<string> onFail) => onCode?.Invoke("mock_wx_code");
            public void GetPrivacySetting(Action<bool> onAgreed) => onAgreed?.Invoke(true);
            public void RequirePrivacyAuthorize(Action<bool> onAgreed, Action<string> onFail) => onAgreed?.Invoke(true);
            public bool SetClipboardData(string text, Action onDone = null, Action onFail = null)
            {
                LastCopiedText = text;
                onDone?.Invoke();
                return true;
            }
            public void HideLoadingPage() => HideLoadingCalls++;
            public bool TryGetAccountInfo(out string envVersion, out string onlineVersion)
            {
                envVersion = EnvVersion;
                onlineVersion = OnlineVersion;
                return true;
            }
            public INativeOverlayHandle CreateUserInfoButton(Rect screenRect, Action<string, string> onProfile, Action onDenied = null) => null;
        }

        MemoryStorage _storage;
        MockHttpTransport _transport;

        [SetUp]
        public void SetUp()
        {
            PublishSdk.ResetForTest();
            WxPlatformBridge.ResetForTest();
            _storage = new MemoryStorage();
            _transport = new MockHttpTransport();
        }

        [TearDown]
        public void TearDown()
        {
            PublishSdk.ResetForTest();
            WxPlatformBridge.ResetForTest();
        }

        void InitTestSdk(bool isDevtools = false, string uid = "wx:o_test_open_01", string unionId = "u_test_union_01")
        {
            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = "mohuo",
                AppVersion = "1.0.5",
                PrimaryOrigin = "https://primary.test.invalid",
                FallbackOrigin = "https://fallback.test.invalid",
                ManageIdentityCacheKey = "mohuo_test_manage_identity",
                Storage = _storage,
                Transport = _transport,
                IsDevtoolsProvider = () => isDevtools,
                IsWeChatProvider = () => true,
                PlatformNameProvider = () => "wechat",
                UserIdProvider = () => uid,
                OpenIdProvider = () => uid.StartsWith("wx:") ? uid.Substring(3) : uid,
                UnionIdProvider = () => unionId,
                DeviceInfoProvider = () => new PublishDeviceInfo
                {
                    Brand = "Apple",
                    Model = "iPhone 15 Pro",
                    System = "iOS 17.5",
                    SdkVersion = "3.4.0",
                    ScreenWidth = 1179,
                    ScreenHeight = 2556,
                    Network = "wifi",
                    BenchmarkLevel = 42,
                    DeviceTier = "high",
                    IsDevtools = isDevtools,
                },
            });
        }

        static GameSession CreateFreshSession(int seed = 202612)
        {
            var clock = new ManualSimClock(1_760_000_000L);
            return new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, seed);
        }

        // ==================== Suite A: Publish SDK v0.4 全链路能力 ====================

        [Test]
        public void A01_PublishSdk_Init_WiresAuthAnalyticsManageAndConfig()
        {
            InitTestSdk();
            Assert.IsTrue(PublishSdk.Initialized);
            Assert.AreEqual("mohuo", PublishSdk.GameKey);
            Assert.AreEqual("mohuo", PublishAuthClient.GameKey);
            Assert.AreEqual("mohuo", PublishSdk.Analytics.GameKey);
            Assert.AreEqual("1.0.5", PublishSdk.Analytics.ResolvedVersion);
            Assert.IsTrue(PublishSdk.Manage.IsInitialized);
            Assert.AreEqual("https://primary.test.invalid", PublishSdk.Http.ActiveOrigin);
        }

        [Test]
        public void A02_CloudBaseHttp_FailoverOnStatusZero_AndNoFailoverOn4xx5xx()
        {
            var http = new CloudBaseHttpClient("https://primary.test.invalid", "https://fallback.test.invalid", _transport);
            _transport.Handler = (url, body) =>
            {
                if (url.StartsWith("https://primary.test.invalid"))
                    return new PublishHttpResponse { StatusCode = 0, Error = "dns_blocked" };
                return new PublishHttpResponse { StatusCode = 200, RawText = "{\"ok\":true}" };
            };

            var r1 = http.PostPathAsync("/publish-auth/v1/ping", "{}").GetAwaiter().GetResult();
            Assert.AreEqual(200, r1.StatusCode);
            Assert.AreEqual(2, _transport.Requests.Count, "StatusCode=0 时应自动主备切换");
            Assert.AreEqual("https://fallback.test.invalid", http.ActiveOrigin, "会话内应记住可用备域");

            // 后续请求直接命中备域（不再重复主域超时）
            var r2 = http.PostPathAsync("/publish-auth/v1/ping", "{}").GetAwaiter().GetResult();
            Assert.AreEqual(200, r2.StatusCode);
            Assert.AreEqual(3, _transport.Requests.Count);
            Assert.IsTrue(_transport.Requests[2].Url.StartsWith("https://fallback.test.invalid"));

            // 业务 4xx/5xx 不触发切域
            http.ResetActiveOrigin();
            _transport.Requests.Clear();
            _transport.Handler = (url, body) => new PublishHttpResponse { StatusCode = 403, RawText = "{\"error\":\"forbidden\"}" };
            var r3 = http.PostPathAsync("/publish-auth/v1/ping", "{}").GetAwaiter().GetResult();
            Assert.AreEqual(403, r3.StatusCode);
            Assert.AreEqual(1, _transport.Requests.Count, "HTTP 403 不得触发无意义切域");
            Assert.AreEqual("https://primary.test.invalid", http.ActiveOrigin);
        }

        [Test]
        public void A03_PublishAuth_SyncSessionPersistsAndClearsCleanly()
        {
            InitTestSdk();
            PublishSession changed = null;
            Action<PublishSession> onChanged = s => changed = s;
            PublishAuthClient.SessionChanged += onChanged;
            try
            {
                var session = new PublishSession
                {
                    gameKey = "mohuo",
                    platform = "wechat",
                    userId = "wx:o_alpha_99",
                    openId = "o_alpha_99",
                    unionId = "u_union_99",
                    token = "tok_xyz",
                    expiresAt = 9_999_999_999L,
                };
                PublishAuthClient.SyncSession(session, persist: true);

                Assert.IsNotNull(changed);
                Assert.AreEqual("wx:o_alpha_99", PublishAuthClient.UserId);
                Assert.AreEqual("o_alpha_99", PublishAuthClient.OpenId);
                Assert.AreEqual("u_union_99", PublishAuthClient.UnionId);
                Assert.IsTrue(PublishAuthClient.UnionReady);
                bool persisted = false;
                foreach (var k in _storage.Map.Keys)
                    if (k.StartsWith("gp_publish_auth_mohuo_", StringComparison.Ordinal)) persisted = true;
                Assert.IsTrue(persisted, "会话应持久化至统一存储键");

                PublishAuthClient.ClearSession();
                Assert.AreEqual("", PublishAuthClient.UserId);
                Assert.IsFalse(PublishAuthClient.UnionReady);
                foreach (var k in _storage.Map.Keys)
                    Assert.IsFalse(k.StartsWith("gp_publish_auth_mohuo_", StringComparison.Ordinal));
            }
            finally
            {
                PublishAuthClient.SessionChanged -= onChanged;
            }
        }

        [Test]
        public void A04_LocalDualSlotStore_RotatesBackupAndRecoversCorruptedPrimary()
        {
            const string primaryKey = "mohuo_save_v1";
            const string backupKey = "mohuo_save_v1_bak";

            LocalDualSlotStore.WriteWithBackupRotation(_storage, primaryKey, backupKey, "{\"stage\":1,\"gold\":100}");
            LocalDualSlotStore.WriteWithBackupRotation(_storage, primaryKey, backupKey, "{\"stage\":2,\"gold\":250}");

            Assert.AreEqual("{\"stage\":2,\"gold\":250}", _storage.GetString(primaryKey));
            Assert.AreEqual("{\"stage\":1,\"gold\":100}", _storage.GetString(backupKey), "写入新档前须将上一份有效档轮转至 _bak");

            // 模拟进程强杀导致主槽半写损坏
            _storage.SetString(primaryKey, "{\"stage\":2,\"gold\":TRUNCATED");
            string recovered = LocalDualSlotStore.ReadWithBackupFallback(_storage, primaryKey, backupKey);
            Assert.AreEqual("{\"stage\":1,\"gold\":100}", recovered, "主槽 JSON 损坏时必须无缝回退备份槽");

            LocalDualSlotStore.RemoveBoth(_storage, primaryKey, backupKey);
            Assert.IsNull(LocalDualSlotStore.ReadWithBackupFallback(_storage, primaryKey, backupKey));
        }

        [Test]
        public void A05_Analytics_FullFunnel_BootDedupe_TutorialDedupe_ConfigVersion_AndFlush()
        {
            InitTestSdk();
            var analytics = PublishSdk.Analytics;
            analytics.SetConfigVersion("liveops_2026_12_05");
            analytics.SetUserId("wx:o_player_01", trackLogin: true, flushImmediately: false);
            analytics.TrackSessionStart("main_boot", "cloud_newer");

            // 启动里程碑去重：同名只报一次
            analytics.TrackBootMilestone("first_frame", 120);
            analytics.TrackBootMilestone("first_frame", 999);
            analytics.TrackBootMilestone("hud_interactive", 480);

            // 新手引导同会话去重
            analytics.TrackTutorialStep("q0_claim");
            analytics.TrackTutorialStep("q0_claim");

            // 关卡 + 广告全漏斗 + 经济产销 + 分享 + 前后台
            analytics.TrackLevelStart("1");
            analytics.TrackLevelClear("1", 12500);
            analytics.TrackLevelFail("2", "timeout", 40000);
            analytics.TrackAdEntryShow("offline_2x", "rewarded");
            analytics.TrackAdRequest("offline_2x", "rewarded", "adunit-test-1");
            analytics.TrackAdShow("offline_2x", "rewarded", "adunit-test-1");
            analytics.TrackAdClose("offline_2x", true, "rewarded", "adunit-test-1");
            analytics.TrackAdError("offline_2x", 1004, "no_fill", "rewarded", "adunit-test-1");
            analytics.TrackCurrencyChange("soul_stone", 20, 45, "boss_clear");
            analytics.TrackCurrencyChange("soul_stone", -10, 35, "furnace_summon");
            analytics.TrackShare("timeline");
            analytics.TrackAppShow(3200);
            analytics.TrackSessionEnd("app-hide", 60000);

            Assert.GreaterOrEqual(analytics.PendingCount, 17);

            bool flushed = analytics.FlushAsync("unit-test").GetAwaiter().GetResult();
            Assert.IsTrue(flushed);
            Assert.AreEqual(0, analytics.PendingCount);
            Assert.AreEqual(1, _transport.Requests.Count);

            string payload = _transport.Requests[0].Body;
            var root = PublishJson.DeserializeObject(payload);
            var eventsObj = root["batch"] as List<object>;
            Assert.IsNotNull(eventsObj);

            int firstFrameCount = 0;
            int tutorialCount = 0;
            var seenNames = new HashSet<string>();
            bool allHaveConfigVersion = true;

            foreach (var item in eventsObj)
            {
                var ev = item as Dictionary<string, object>;
                string name = PublishJson.GetString(ev, "event_name");
                var p = PublishJson.GetObject(ev, "params");
                seenNames.Add(name);
                if (name == "boot_milestone" && PublishJson.GetString(p, "stage") == "first_frame") firstFrameCount++;
                if (name == "tutorial_step" && PublishJson.GetString(p, "step_id") == "q0_claim") tutorialCount++;
                if (PublishJson.GetString(p, "config_version") != "liveops_2026_12_05") allHaveConfigVersion = false;
            }

            Assert.AreEqual(1, firstFrameCount, "boot_milestone 同阶段同会话应去重");
            Assert.AreEqual(1, tutorialCount, "tutorial_step 同步骤同会话应去重");
            Assert.IsTrue(allHaveConfigVersion, "所有事件均应自动携带 SetConfigVersion 标识");
            foreach (var required in new[]
            {
                "login", "session_start", "boot_milestone", "tutorial_step",
                "level_start", "level_clear", "level_fail",
                "ad_entry_show", "ad_request", "ad_show", "ad_close", "ad_error",
                "currency_change", "share_app_message", "app_show", "session_end"
            })
            {
                Assert.IsTrue(seenNames.Contains(required), $"缺少标准事件: {required}");
            }
        }

        [Test]
        public void A06_Analytics_LaunchAttribution_ParsesTencentAdsAndShareInviter()
        {
            InitTestSdk();
            PublishSdk.Analytics.CaptureLaunchAttribution(new PublishLaunchOptions
            {
                Scene = "1045",
                Query = new Dictionary<string, string>
                {
                    ["gdt_vid"] = "gdt_123456",
                    ["campaign_id"] = "camp_88",
                    ["creative_id"] = "cr_99",
                },
            }, isReengagement: false);

            PublishSdk.Analytics.CaptureLaunchAttribution(new PublishLaunchOptions
            {
                Scene = "1007",
                Query = new Dictionary<string, string>
                {
                    ["inviter_id"] = "u_friend_01",
                    ["share_scene"] = "boss_victory",
                },
            }, isReengagement: true);

            Assert.IsTrue(PublishSdk.Analytics.FlushAsync("attr-test").GetAwaiter().GetResult());
            var root = PublishJson.DeserializeObject(_transport.Requests[0].Body);
            var eventsObj = root["batch"] as List<object>;
            Assert.AreEqual(2, eventsObj.Count);

            var p0 = PublishJson.GetObject(eventsObj[0] as Dictionary<string, object>, "params");
            Assert.AreEqual("tencent_ads", PublishJson.GetString(p0, "provider"));
            Assert.AreEqual("gdt_vid", PublishJson.GetString(p0, "match_source"));
            Assert.IsTrue(PublishJson.GetBool(p0, "is_first_touch"));

            var p1 = PublishJson.GetObject(eventsObj[1] as Dictionary<string, object>, "params");
            Assert.AreEqual("share", PublishJson.GetString(p1, "provider"));
            Assert.AreEqual("u_friend_01", PublishJson.GetString(p1, "inviter_id"));
            Assert.IsFalse(PublishJson.GetBool(p1, "is_first_touch"));
        }

        [Test]
        public void A07_Analytics_DeadLetterRecovery_OnNetworkFailure()
        {
            InitTestSdk();
            PublishSdk.Analytics.TrackSessionStart("boot", "local");

            _transport.Handler = (url, body) => new PublishHttpResponse { StatusCode = 503, Error = "service_unavailable" };
            bool failFlush = PublishSdk.Analytics.FlushAsync("fail-503").GetAwaiter().GetResult();
            Assert.IsFalse(failFlush);
            Assert.IsFalse(string.IsNullOrEmpty(_storage.GetString(PublishAnalyticsClient.DeadLetterKey)), "5xx 失败批次应落盘死信队列");

            _transport.Requests.Clear();
            _transport.Handler = (url, body) => new PublishHttpResponse { StatusCode = 200, RawText = "{\"ok\":true}" };
            bool recovered = PublishSdk.Analytics.FlushAsync("retry-200").GetAwaiter().GetResult();
            Assert.IsTrue(recovered);
            Assert.AreEqual(1, _transport.Requests.Count, "下次 Flush 应自动补发死信队列");
            Assert.IsNull(_storage.GetString(PublishAnalyticsClient.DeadLetterKey));
        }

        [Test]
        public void A08_GameManage_DefaultFailClosed_AndDevtoolsDualTrack()
        {
            // 非开发工具环境默认 fail-closed（零泄漏）
            InitTestSdk(isDevtools: false);
            Assert.IsFalse(PublishSdk.Manage.GmAllowed);
            Assert.IsFalse(PublishSdk.Manage.HasPermission(GmCommandService.PermGrant));
            Assert.AreEqual("未授权", PublishSdk.Manage.GmSourceSummary);

            // 开发工具环境允许本地 GM（不依赖远程）
            PublishSdk.ResetForTest();
            InitTestSdk(isDevtools: true);
            Assert.IsTrue(PublishSdk.Manage.GmAllowed);
            Assert.IsTrue(PublishSdk.Manage.HasPermission(GmCommandService.PermWipe));
            Assert.AreEqual("开发工具环境", PublishSdk.Manage.GmSourceSummary);
        }

        [Test]
        public void A09_GameManage_RemoteGmGrant_GlobalUnionId_ScopeRolePermissions_AndRevocation()
        {
            InitTestSdk(isDevtools: false);
            int gmChangeEvents = 0;
            PublishSdk.Manage.GmChanged += () => gmChangeEvents++;

            _transport.Handler = (url, body) => new PublishHttpResponse
            {
                StatusCode = 200,
                RawText = "{\"ok\":true,\"ttl_sec\":300," +
                          "\"identity\":{\"user_id\":\"wx:o_test_open_01\",\"open_id\":\"o_test_open_01\",\"union_id\":\"u_test_union_01\",\"player_code\":\"ABCD1234\"}," +
                          "\"gm\":{\"enabled\":true,\"scope\":\"global\",\"matched_by\":\"unionid\",\"role\":\"tester\",\"label\":\"QA手机\",\"permissions\":[\"grant\",\"battle_gm\"]}," +
                          "\"release_control\":{\"min_version\":\"1.0.0\",\"latest_version\":\"1.0.5\",\"force_update\":false,\"maintenance_mode\":false}}"
            };

            bool ok = PublishSdk.Manage.RefreshAsync(force: true).GetAwaiter().GetResult();
            Assert.IsTrue(ok);
            Assert.IsTrue(PublishSdk.Manage.GmAllowed);
            Assert.IsTrue(PublishSdk.Manage.RemoteGmEnabled);
            Assert.AreEqual("global", PublishSdk.Manage.RemoteScope);
            Assert.AreEqual("unionid", PublishSdk.Manage.RemoteMatchedBy);
            Assert.AreEqual("tester", PublishSdk.Manage.RemoteRole);
            Assert.AreEqual("QA手机", PublishSdk.Manage.RemoteLabel);
            Assert.AreEqual("ABCD1234", PublishSdk.Manage.PlayerCode);
            Assert.AreEqual("ABCD1234", PublishSdk.Manage.ResolveNeutralPlayerId());
            Assert.IsTrue(PublishSdk.Manage.HasPermission("grant"));
            Assert.IsTrue(PublishSdk.Manage.HasPermission("battle_gm"));
            Assert.IsFalse(PublishSdk.Manage.HasPermission("wipe"), "未下发 wipe 权限时必须严格拒绝");
            Assert.IsFalse(PublishSdk.Manage.HasPermission("skip_stage"));
            Assert.AreEqual(1, gmChangeEvents);
            StringAssert.Contains("全局GM", PublishSdk.Manage.GmSourceSummary);
            StringAssert.Contains("UnionID", PublishSdk.Manage.GmSourceSummary);

            // 模拟后台撤销 GM 白名单
            _transport.Handler = (url, body) => new PublishHttpResponse
            {
                StatusCode = 200,
                RawText = "{\"ok\":true,\"ttl_sec\":300,\"gm\":{\"enabled\":false}}"
            };
            Assert.IsTrue(PublishSdk.Manage.RefreshAsync(force: true).GetAwaiter().GetResult());
            Assert.IsFalse(PublishSdk.Manage.GmAllowed);
            Assert.IsFalse(PublishSdk.Manage.HasPermission("grant"));
            Assert.AreEqual(2, gmChangeEvents, "撤销权限时应触发 GmChanged 事件实时关闭 UI");
        }

        [Test]
        public void A10_GameManage_RequestClaimCode_Returns6DigitCodeAndCachesPlayerCode()
        {
            InitTestSdk(isDevtools: false);
            _transport.Handler = (url, body) =>
            {
                StringAssert.Contains("/identity/claim-code", url);
                return new PublishHttpResponse
                {
                    StatusCode = 200,
                    RawText = "{\"ok\":true,\"claim_code\":\"849201\",\"expires_in_sec\":300," +
                              "\"identity\":{\"open_id\":\"o_test_open_01\",\"union_id\":\"u_test_union_01\",\"player_code\":\"XY789012\"}}"
                };
            };

            var res = PublishSdk.Manage.RequestClaimCodeAsync().GetAwaiter().GetResult();
            Assert.IsTrue(res.Ok);
            Assert.AreEqual("849201", res.ClaimCode);
            Assert.AreEqual(300, res.ExpiresInSec);
            Assert.AreEqual("XY789012", res.PlayerCode);
            Assert.AreEqual("XY789012", PublishSdk.Manage.PlayerCode, "短码应自动缓存并立即生效");
        }

        [Test]
        public void A11_GameManage_EvaluateVersionGate_EnforcesMinVersionForceUpdate_AndMaintenanceGmBypass()
        {
            InitTestSdk(isDevtools: false);
            ReleaseControlInfo capturedRc = null;
            PublishSdk.Manage.ReleaseControlChanged += rc => capturedRc = rc;

            // 场景 1：低于最低版本 + 强更拦截普通玩家
            _transport.Handler = (url, body) => new PublishHttpResponse
            {
                StatusCode = 200,
                RawText = "{\"ok\":true,\"gm\":{\"enabled\":false}," +
                          "\"release_control\":{\"min_version\":\"1.2.0\",\"latest_version\":\"1.3.0\",\"force_update\":true,\"maintenance_mode\":false,\"notice\":\"请更新至最新江湖版本\"}}"
            };
            Assert.IsTrue(PublishSdk.Manage.RefreshAsync(force: true).GetAwaiter().GetResult());
            Assert.IsNotNull(capturedRc);

            var gateLow = PublishSdk.Manage.EvaluateVersionGate("1.0.5");
            Assert.IsFalse(gateLow.Allowed);
            Assert.IsTrue(gateLow.ForceUpdate);
            Assert.IsTrue(gateLow.NeedsUpdate);
            Assert.AreEqual("请更新至最新江湖版本", gateLow.Notice);

            var gateOk = PublishSdk.Manage.EvaluateVersionGate("1.3.0");
            Assert.IsTrue(gateOk.Allowed);
            Assert.IsFalse(gateOk.NeedsUpdate);

            // 场景 2：停服维护拦截普通玩家，但 GM 白名单自动豁免可进服验收
            _transport.Handler = (url, body) => new PublishHttpResponse
            {
                StatusCode = 200,
                RawText = "{\"ok\":true,\"gm\":{\"enabled\":false}," +
                          "\"release_control\":{\"min_version\":\"1.0.0\",\"latest_version\":\"1.0.5\",\"maintenance_mode\":true,\"notice\":\"停服维护中\"}}"
            };
            PublishSdk.Manage.RefreshAsync(force: true).GetAwaiter().GetResult();
            var maintNormal = PublishSdk.Manage.EvaluateVersionGate("1.0.5");
            Assert.IsFalse(maintNormal.Allowed);
            Assert.IsTrue(maintNormal.MaintenanceMode);

            PublishSdk.Manage.ApplyRemote(true, "global", "super_gm", "验收号", new[] { "*" }, "unionid");
            var maintGm = PublishSdk.Manage.EvaluateVersionGate("1.0.5");
            Assert.IsTrue(maintGm.Allowed, "停服维护期间远程 GM 白名单应放行以便线上验收");
            Assert.AreEqual(-1, GameManageClient.CompareSemver("1.0.5", "1.0.10"));
            Assert.AreEqual(0, GameManageClient.CompareSemver("v1.0.5", "1.0.5"));
            Assert.AreEqual(1, GameManageClient.CompareSemver("1.2.0", "1.1.9"));
        }

        [Test]
        public void A12_ComplianceHelpers_FiveTap_WxProfileFilter_HealthNotice_AndAppVersionInfo()
        {
            // 3 秒 5 连点状态机
            var tap = new FiveTapTrigger(5, 3f);
            Assert.IsFalse(tap.RecordTap(10.0f));
            Assert.IsFalse(tap.RecordTap(10.4f));
            Assert.IsFalse(tap.RecordTap(10.8f));
            Assert.IsFalse(tap.RecordTap(11.2f));
            Assert.IsTrue(tap.RecordTap(11.6f), "3 秒内第 5 次点击必须触发");
            Assert.IsFalse(tap.RecordTap(12.0f), "触发后计数应清零");
            Assert.IsFalse(tap.RecordTap(16.0f), "超过时间窗计数应重置");

            // 微信占位昵称过滤
            Assert.IsTrue(WxProfileNameFilter.IsPlaceholder("微信用户"));
            Assert.IsTrue(WxProfileNameFilter.IsPlaceholder("WeChat User"));
            Assert.IsTrue(WxProfileNameFilter.IsPlaceholder("   "));
            Assert.AreEqual("", WxProfileNameFilter.Sanitize("微信用户"));
            Assert.AreEqual("重剑无锋", WxProfileNameFilter.Sanitize("  重剑无锋  "));

            // 48 字健康游戏忠告完整无缺
            StringAssert.Contains("抵制不良游戏，拒绝盗版游戏。", ComplianceConstants.HealthGameNotice);
            StringAssert.Contains("合理安排时间，享受健康生活。", ComplianceConstants.HealthGameNotice);

            // 动态版本号与微信 release/trial 环境联动
            var wx = new MockWxDriver { EnvVersion = "release", OnlineVersion = "1.0.5" };
            WxPlatformBridge.Register(wx);
            AppVersionInfo.ResetForTest();
            Assert.AreEqual("release", AppVersionInfo.EnvVersion);
            Assert.AreEqual("1.0.5", AppVersionInfo.RawVersion);
            Assert.AreEqual("v1.0.5", AppVersionInfo.ShortDisplay);
            Assert.AreEqual("v1.0.5", AppVersionInfo.Display, "正式版不得附带测试环境后缀");
            StringAssert.Contains("刷宝大侠 v1.0.5", AppVersionInfo.FormatFooter("刷宝大侠", "ABCD1234"));
        }

        [Test]
        public void A13_WxLoadingPage_AndClipboard_RouteThroughWeChatDriver()
        {
            var wx = new MockWxDriver();
            WxPlatformBridge.Register(wx);

            WxLoadingPage.Hide();
            Assert.AreEqual(1, wx.HideLoadingCalls);

            bool done = false;
            Assert.IsTrue(WxClipboard.Copy("ABCD1234", () => done = true));
            Assert.IsTrue(done);
            Assert.AreEqual("ABCD1234", wx.LastCopiedText);
        }

        // ==================== Suite B: GmCommandService 全 13 项指令与细粒度权限校验 ====================

        [Test]
        public void B01_Gm_GrantResources_AndWorldTreeUpgrade_RequireGrantPermission()
        {
            var session = CreateFreshSession();
            int goldBefore = session.GetCurrency(CurrencyType.Gold);
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            int forgeBefore = session.Profile.ForgeLevel;

            // 无权限严格拒绝且零状态突变
            var denied1 = GmCommandService.GrantTestResources(session, _ => false);
            var denied2 = GmCommandService.UpgradeWorldTree(session, 2, _ => false);
            Assert.IsFalse(denied1.Ok);
            Assert.AreEqual(GmCommandService.PermGrant, denied1.DeniedPermission);
            Assert.IsFalse(denied2.Ok);
            Assert.AreEqual(goldBefore, session.GetCurrency(CurrencyType.Gold));
            Assert.AreEqual(forgeBefore, session.Profile.ForgeLevel);

            // 有 grant 权限正常生效
            var ok1 = GmCommandService.GrantTestResources(session, p => p == GmCommandService.PermGrant);
            var ok2 = GmCommandService.UpgradeWorldTree(session, 2, p => p == GmCommandService.PermGrant);
            Assert.IsTrue(ok1.Ok);
            Assert.IsTrue(ok2.Ok);
            Assert.AreEqual(goldBefore + 5000, session.GetCurrency(CurrencyType.Gold));
            Assert.AreEqual(soulBefore + 50, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(forgeBefore + 2, session.Profile.ForgeLevel);
            Assert.AreEqual(forgeBefore + 2, session.Battle.ForgeLevel);
        }

        [Test]
        public void B02_Gm_EquipTierSet_AndPromoteRealmEnhanceAll_UpdatePowerAndRequireGrant()
        {
            var session = CreateFreshSession();
            int powerBefore = session.Battle.Stats.TotalPower;

            Assert.IsFalse(GmCommandService.EquipTierSet(session, 5, _ => false).Ok);
            Assert.IsFalse(GmCommandService.PromoteRealmAndEnhanceAll(session, 5, _ => false).Ok);
            Assert.AreEqual(powerBefore, session.Battle.Stats.TotalPower);

            var eqRes = GmCommandService.EquipTierSet(session, 5, p => p == GmCommandService.PermGrant);
            Assert.IsTrue(eqRes.Ok);
            Assert.Greater(session.Battle.Stats.TotalPower, powerBefore * 5, "穿戴 T5 太古全套后战力应大幅提升");
            for (int i = 0; i < 12; i++)
                Assert.IsNotNull(session.Battle.Equipped[i], $"12 装备槽位第 {i} 格应已穿戴");

            int realmBefore = session.Profile.RealmLevel;
            var enhRes = GmCommandService.PromoteRealmAndEnhanceAll(session, 5, p => p == GmCommandService.PermGrant);
            Assert.IsTrue(enhRes.Ok);
            Assert.AreEqual(realmBefore + 1, session.Profile.RealmLevel);
            for (int i = 0; i < 12; i++)
                Assert.GreaterOrEqual(session.Profile.SlotEnhanceLevels[i], 5);
        }

        [Test]
        public void B03_Gm_UnlockAllSpirits_AndResetDailyLimits_RequireGrantPermission()
        {
            var session = CreateFreshSession();
            session.Profile.SignedInToday = true;
            session.Profile.DailyShopRefreshLeft = 0;
            session.Profile.CavernStamina = 0;

            Assert.IsFalse(GmCommandService.UnlockAllSpirits(session, _ => false).Ok);
            Assert.IsFalse(GmCommandService.ResetDailyLimits(session, _ => false).Ok);

            Assert.IsTrue(GmCommandService.UnlockAllSpirits(session, p => p == GmCommandService.PermGrant).Ok);
            Assert.AreEqual(SkillAndTalentConfig.Spirits.Length, session.Profile.OwnedSpiritIds.Count);
            Assert.GreaterOrEqual(session.Profile.EquippedSpiritIds[0], 0);

            Assert.IsTrue(GmCommandService.ResetDailyLimits(session, p => p == GmCommandService.PermGrant).Ok);
            Assert.IsFalse(session.Profile.SignedInToday);
            Assert.AreEqual(2, session.Profile.DailyShopRefreshLeft);
            Assert.AreEqual(10, session.Profile.CavernStamina);
        }

        [Test]
        public void B04_Gm_SkipStages_AndUnlockAllFeatures_RequireSkipStagePermission()
        {
            var session = CreateFreshSession();
            int st0 = session.Battle.StageIndex;

            var d1 = GmCommandService.SkipStages(session, 5, p => p == GmCommandService.PermGrant);
            var d2 = GmCommandService.UnlockAllFeatures(session, p => p == GmCommandService.PermGrant);
            Assert.IsFalse(d1.Ok);
            Assert.AreEqual(GmCommandService.PermSkipStage, d1.DeniedPermission);
            Assert.IsFalse(d2.Ok);
            Assert.AreEqual(st0, session.Battle.StageIndex);

            var ok1 = GmCommandService.SkipStages(session, 5, p => p == GmCommandService.PermSkipStage);
            Assert.IsTrue(ok1.Ok);
            Assert.AreEqual(st0 + 5, session.Battle.StageIndex);
            Assert.AreEqual(st0 + 5, session.Profile.StageIndex);
            Assert.GreaterOrEqual(session.Profile.HighestStageCleared, st0 + 4);
            Assert.Greater(session.Battle.Enemies.Count, 0, "跳关后应立刻刷新目标关首波怪物");

            var ok2 = GmCommandService.UnlockAllFeatures(session, p => p == GmCommandService.PermSkipStage);
            Assert.IsTrue(ok2.Ok);
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Shop));
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.SectHall));
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Arena));
        }

        [Test]
        public void B05_Gm_TriggerBossNow_AndInstantClearCurrentWave_RequireBattleGmPermission()
        {
            var session = CreateFreshSession();

            var d1 = GmCommandService.TriggerBossNow(session, p => p == GmCommandService.PermGrant);
            var d2 = GmCommandService.InstantClearCurrentWave(session, p => p == GmCommandService.PermGrant);
            Assert.IsFalse(d1.Ok);
            Assert.AreEqual(GmCommandService.PermBattleGm, d1.DeniedPermission);
            Assert.IsFalse(d2.Ok);

            var bossRes = GmCommandService.TriggerBossNow(session, p => p == GmCommandService.PermBattleGm);
            Assert.IsTrue(bossRes.Ok);
            Assert.IsTrue(session.Battle.Phase == BattlePhase.BossIntro || session.Battle.Phase == BattlePhase.BossFight);
            Assert.AreEqual(1, session.Battle.Enemies.Count);
            Assert.IsTrue(session.Battle.Enemies[0].IsBoss);

            var clearRes = GmCommandService.InstantClearCurrentWave(session, p => p == GmCommandService.PermBattleGm);
            Assert.IsTrue(clearRes.Ok);
            Assert.IsTrue(session.Battle.Enemies[0].Dead, "瞬间清波应击溃在场所有妖魔/首领");
        }

        [Test]
        public void B06_Gm_ResetGuide_AndSkipGuideToMidgame_RequireGuidePermission()
        {
            var session = CreateFreshSession();
            Assert.IsFalse(GmCommandService.SkipGuideToMidgame(session, _ => false).Ok);
            Assert.IsFalse(GmCommandService.ResetGuide(session, _ => false).Ok);

            Assert.IsTrue(GmCommandService.SkipGuideToMidgame(session, p => p == GmCommandService.PermGuide).Ok);
            Assert.GreaterOrEqual(session.Profile.CurrentQuestIndex, 12);
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.MartialHall));

            Assert.IsTrue(GmCommandService.ResetGuide(session, p => p == GmCommandService.PermGuide).Ok);
            Assert.AreEqual(0, session.Profile.CurrentQuestIndex);
            Assert.AreEqual(0, session.Profile.CurrentQuestProgress);
        }

        [Test]
        public void B07_Gm_ResetFreshSave_InvokesClearStorage_AndRequiresWipePermission()
        {
            var session = CreateFreshSession();
            GmCommandService.SkipStages(session, 4, _ => true);
            bool cleared = false;

            var denied = GmCommandService.ResetFreshSave(session, p => p != GmCommandService.PermWipe, () => cleared = true);
            Assert.IsFalse(denied.Ok);
            Assert.AreEqual(GmCommandService.PermWipe, denied.DeniedPermission);
            Assert.IsFalse(cleared);
            Assert.AreEqual(5, session.Battle.StageIndex);

            var ok = GmCommandService.ResetFreshSave(session, p => p == GmCommandService.PermWipe, () => cleared = true);
            Assert.IsTrue(ok.Ok);
            Assert.IsTrue(cleared, "清档重置必须执行本地存储清除回调");
            Assert.AreEqual(1, session.Battle.StageIndex);
            Assert.AreEqual(1, session.Profile.StageIndex);
        }

        [Test]
        public void B08_Gm_EndToEnd_WithPublishSdkManageHasPermission_EnforcesRemoteWhitelistMatrix()
        {
            InitTestSdk(isDevtools: false);
            var session = CreateFreshSession();

            // 仅授予测试员 grant + battle_gm，不授予 skip_stage / guide / wipe
            PublishSdk.Manage.ApplyRemote(true, "game", "tester", "外部QA", new[] { "grant", "battle_gm" }, "openid");

            Func<string, bool> permCheck = PublishSdk.Manage.HasPermission;
            Assert.IsTrue(GmCommandService.GrantTestResources(session, permCheck).Ok);
            Assert.IsTrue(GmCommandService.TriggerBossNow(session, permCheck).Ok);
            Assert.IsFalse(GmCommandService.SkipStages(session, 1, permCheck).Ok);
            Assert.IsFalse(GmCommandService.ResetGuide(session, permCheck).Ok);
            Assert.IsFalse(GmCommandService.ResetFreshSave(session, permCheck, null).Ok);

            // 撤销远程白名单后全部指令即时失效
            PublishSdk.Manage.ClearRemote();
            Assert.IsFalse(GmCommandService.GrantTestResources(session, permCheck).Ok);
            Assert.IsFalse(GmCommandService.TriggerBossNow(session, permCheck).Ok);
        }

        // ==================== Suite C: 工作室 Loading v2.0 统一标准与双端像素对齐回归门禁 ====================

        static string ResolveRepoRoot()
        {
            string projRoot = Directory.GetParent(Application.dataPath)?.FullName ?? "";
            if (File.Exists(Path.Combine(projRoot, "loading-cover.json")))
                return projRoot;
            // 影子目录回退查找
            string envRoot = Environment.GetEnvironmentVariable("CODE4_REPO_ROOT");
            if (!string.IsNullOrEmpty(envRoot) && File.Exists(Path.Combine(envRoot, "loading-cover.json")))
                return envRoot;
            return projRoot;
        }

        [Test]
        public void C01_LoadingStandardV2_ConfigAndAssets_MatchStudioSpecAndNoFakeQualifications()
        {
            string root = ResolveRepoRoot();
            string cfgPath = Path.Combine(root, "loading-cover.json");
            Assert.IsTrue(File.Exists(cfgPath), $"缺少工作室 v2.0 封面配置文件: {cfgPath}");

            var cfg = PublishJson.DeserializeObject(File.ReadAllText(cfgPath));
            Assert.IsNotNull(cfg);
            Assert.AreEqual("gold", PublishJson.GetString(cfg, "theme"));
            Assert.AreEqual("12+", PublishJson.GetString(cfg, "ageRating"), "《刷宝大侠》为 ARPG 刷宝，必须使用官方蓝色 12+ 适龄标识");

            var bar = PublishJson.GetObject(cfg, "barLayout");
            Assert.IsNotNull(bar);
            Assert.AreEqual(720, PublishJson.GetInt(bar, "designWidth"));
            Assert.AreEqual(1280, PublishJson.GetInt(bar, "designHeight"));
            Assert.AreEqual(400, PublishJson.GetInt(bar, "barW"));
            Assert.AreEqual(12, PublishJson.GetInt(bar, "barH"));
            Assert.AreEqual(246, PublishJson.GetInt(bar, "barBottom"));

            var comp = PublishJson.GetObject(cfg, "compliance");
            Assert.IsNotNull(comp);
            Assert.AreEqual("深圳幸运呱科技有限公司", PublishJson.GetString(comp, "copyrightOwner"));

            // 严禁伪造未拿到的软著/备案/版号资质
            Assert.IsEmpty(PublishJson.GetString(comp, "softcopyrightNo"));
            Assert.IsEmpty(PublishJson.GetString(comp, "icpFilingNo"));
            Assert.IsEmpty(PublishJson.GetString(comp, "approvalNo"));
            Assert.IsEmpty(PublishJson.GetString(comp, "isbn"));

            // 核心产物齐全（Unity 运行期封面 + 流光进度条 + 微信封面底图）
            Assert.IsTrue(File.Exists(Path.Combine(root, "Assets/Resources/Art/UI/loading_logo.png")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "Assets/Resources/Art/UI/loading_cover.jpg")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "Assets/Resources/Art/UI/loading_bar_fill.png")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "Assets/Resources/Art/UI/loading_bar_head.png")));
            Assert.IsTrue(File.Exists(Path.Combine(root, "tools/wx_assets/background.jpg")));
        }

        [Test]
        public void C02_LoadingStandardV2_UnityOverlayAndWeChatGameJs_ShareExactGeometryAndNoBorderScaling()
        {
            string root = ResolveRepoRoot();
            string overlaySrc = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/UI/LoadingOverlayView.cs"));

            // Unity LoadingOverlayView 严格按 1080x1920（720x1280 × 1.5）等比参数 + noBorder + 微信 86% 平滑接棒
            StringAssert.Contains("const float ArtW = 1080f;", overlaySrc);
            StringAssert.Contains("const float ArtH = 1920f;", overlaySrc);
            StringAssert.Contains("const float BarW = 600f;", overlaySrc);
            StringAssert.Contains("const float BarH = 18f;", overlaySrc);
            StringAssert.Contains("const float BarBottomPx = 369f;", overlaySrc);
            StringAssert.Contains("Mathf.Max(sz.x / ArtW, sz.y / ArtH)", overlaySrc, "必须采用 noBorder 等比铺满，避免异形屏拉伸/裁切错位");
            StringAssert.Contains("WxLoadingPage.Hide()", overlaySrc);
            StringAssert.Contains("loading_cover", overlaySrc);

            // 检查微信导出 game.js（若当前目录含导出产物）
            string gameJsPath = Path.Combine(root, "wechat-minigame/minigame/game.js");
            if (File.Exists(gameJsPath))
            {
                string gameJs = File.ReadAllText(gameJsPath);
                Assert.IsTrue(Regex.IsMatch(gameJs, @"designWidth\s*:\s*720"), "game.js 必须设置 designWidth: 720 杜绝首屏二次跳变");
                Assert.IsTrue(Regex.IsMatch(gameJs, @"designHeight\s*:\s*1280"), "game.js 必须设置 designHeight: 1280");
                StringAssert.Contains("scaleMode.noBorder", gameJs, "game.js 必须使用 scaleMode.noBorder 与 Unity 一致");
                Assert.IsTrue(Regex.IsMatch(gameJs, @"hideAfterCallmain\s*:\s*false"), "game.js 须设 hideAfterCallmain: false 由 Unity 首帧接棒无缝揭幕");
            }
        }

        [Test]
        public void C03_PublishSdkWiring_PlatformLayerUsesUnifiedSdkV04Hooks()
        {
            string root = ResolveRepoRoot();
            string backend = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/CloudBackend.cs"));
            string analytics = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/Analytics.cs"));
            string manage = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/GameManage.cs"));
            string app = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/GameApp.cs"));
            string rewardGate = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/RewardGate.cs"));

            StringAssert.Contains("InstallUnityErrorHook", backend);
            StringAssert.Contains("TrackBootMilestone", analytics);
            StringAssert.Contains("TrackAdEntryShow", analytics);
            StringAssert.Contains("TrackCurrencyChange", analytics);
            StringAssert.Contains("TrackAppShow", analytics);
            StringAssert.Contains("CaptureLaunchAttribution", analytics);
            StringAssert.Contains("EvaluateVersionGate", manage);
            StringAssert.Contains("ReleaseControlChanged", app);
            StringAssert.Contains("BootMilestone(\"first_frame\")", app);
            StringAssert.Contains("multiton = true", rewardGate);
            StringAssert.Contains("ad.Load(", rewardGate, "微信 multiton 首次创建必须 Load->OnLoad->Show 避免双倍拉取浪费");
            StringAssert.Contains("WxRuntimeDriver.EnsureRegistered()", backend, "必须在 #if MOHUO_WX 中建立对 Gp.PublishSdk.WeChat 的强引用防止 UnityLinker 静态裁剪");
            Assert.IsTrue(File.Exists(Path.Combine(root, "Assets/link.xml")), "必须存在 Assets/link.xml 保留 Gp.PublishSdk.WeChat 程序集");
            StringAssert.Contains("Gp.PublishSdk.WeChat", File.ReadAllText(Path.Combine(root, "Assets/link.xml")));
        }

        [Test]
        public void C04_UnionIdArrival_ViaSessionChanged_ImmediatelyUnlocksGlobalGm()
        {
            _transport.Handler = (url, body) => new PublishHttpResponse
            {
                StatusCode = 200,
                RawText = "{\"ok\":true,\"ttl_sec\":300,\"identity\":{\"user_id\":\"wx:o_u_1\",\"open_id\":\"o_u_1\",\"union_id\":\"oboFW2_REAL_UNION\",\"player_code\":\"GM889999\"},\"gm\":{\"enabled\":true,\"scope\":\"global\",\"matched_by\":\"unionid\",\"role\":\"admin\",\"label\":\"OwnerPhone\",\"permissions\":[\"*\"]}}"
            };

            PublishSdk.Init(new PublishSdkInitOptions
            {
                GameKey = "mohuo",
                AppVersion = "1.0.8",
                PrimaryOrigin = "https://primary.test.invalid",
                FallbackOrigin = "https://fallback.test.invalid",
                ManageIdentityCacheKey = "mohuo_test_union_gm_unlock",
                Storage = _storage,
                Transport = _transport,
                IsDevtoolsProvider = () => false,
                IsWeChatProvider = () => true,
                PlatformNameProvider = () => "wechat",
            });

            Assert.IsFalse(PublishSdk.Manage.GmAllowed, "未登录前默认 fail-closed");

            // 模拟后台静默补刷或微信登录返回了统一 UnionID -> PublishSdk 自动触发 Manage.RefreshAsync(true) 亮起全局 GM！
            PublishAuthClient.SyncSession(new PublishSession
            {
                gameKey = "mohuo",
                platform = "wechat",
                userId = "wx:o_u_1",
                openId = "o_u_1",
                unionId = "oboFW2_REAL_UNION",
                token = "jwt_ok",
                expiresAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + 3600_000,
            }, persist: false);

            Assert.IsTrue(PublishSdk.Manage.RemoteGmEnabled, "UnionID 到达后必须立刻匹配全局 GM 白名单");
            Assert.IsTrue(PublishSdk.Manage.GmAllowed, "真机授权后 GmAllowed 必须立即为 true");
            Assert.AreEqual("unionid", PublishSdk.Manage.RemoteMatchedBy);
            Assert.AreEqual("global", PublishSdk.Manage.RemoteScope);
            Assert.AreEqual("GM889999", PublishSdk.Manage.PlayerCode);
        }

        [Test]
        public void C05_AllFiveActiveSkills_HaveConsistentPainterlyVfxAssets_ZeroProceduralShortcut()
        {
            string root = ResolveRepoRoot();
            string fxDir = Path.Combine(root, "Assets/Resources/Art/Fx");
            string[] requiredAssets =
            {
                // Skill 1 破空焰斩
                "fx_wave_0.png", "fx_wave_1.png", "fx_wave_2.png", "fx_wave_3.png",
                // Skill 2 墨火旋风
                "fx_whirl_0.png", "fx_whirl_1.png", "fx_whirl_2.png", "fx_whirl_3.png",
                // Skill 3 崩山裂地
                "fx_earth_cleave_0.png", "fx_earth_cleave_1.png", "fx_earth_cleave_2.png", "fx_earth_cleave_3.png", "fx_cleave_fissure.png",
                // Skill 4 金钟血怒
                "fx_shield_vortex.png", "fx_shield_bell.png", "fx_shield_burst.png", "fx_shield_seal.png",
                // Skill 5 万剑归宗
                "fx_sword_rain_blade.png", "fx_sword_rain_seal.png", "fx_sword_rain_impact.png", "fx_sword_rain_ground.png",
            };
            foreach (var asset in requiredAssets)
            {
                string full = Path.Combine(fxDir, asset);
                Assert.IsTrue(File.Exists(full), $"技能特效一致性红线失败：缺少全手绘 VFX 资产 {asset}");
                Assert.Greater(new FileInfo(full).Length, 8000, $"VFX 资产 {asset} 体积异常偏小，疑似占位空图");
            }

            string stageCode = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/BattleStageView.cs"));
            StringAssert.Contains("CreateVolumetricShieldMaterial", stageCode);
            Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "Resources", "Shaders", "VolumetricShield.shader")),
                "5 层立体体积护盾着色器 VolumetricShield.shader 必须存在");
            StringAssert.Contains("ArtLib.SwordRainBlade", stageCode);
            StringAssert.Contains("ArtLib.SwordRainSeal", stageCode);
            StringAssert.Contains("ArtLib.SwordRainImpact", stageCode);
            StringAssert.Contains("ArtLib.SwordRainGround", stageCode);
            int rainIdx = stageCode.IndexOf("void SpawnSwordRainWave", StringComparison.Ordinal);
            Assert.Greater(rainIdx, 0);
            string rainBody = stageCode.Substring(rainIdx, Math.Min(2500, stageCode.Length - rainIdx));
            StringAssert.DoesNotContain("ArtLib.CircleSoft", rainBody, "万剑归宗严禁再用拉伸 CircleSoft 冒充飞剑！");
        }

        [Test]
        public void C06_AllDrawersAndHud_Enforce26PxPortraitTypographyFloor()
        {
            string root = ResolveRepoRoot();
            string gameDir = Path.Combine(root, "Assets/Scripts/Game");
            var targets = new List<string>(Directory.GetFiles(gameDir, "*.cs", SearchOption.AllDirectories));

            var violations = new List<string>();
            var rxSizeTag = new System.Text.RegularExpressions.Regex(@"<size=(\d+)>");
            var rxAddText = new System.Text.RegularExpressions.Regex(@"AddText\([^;]*?,\s*(\d{1,2})\s*,");
            var rxBtnOrPill = new System.Text.RegularExpressions.Regex(@"(?:MakeComicButton|MakeButton|MakeColoredPill)\([^;]*?,\s*(\d{1,2})\s*(?:,|\))");
            var rxFontSizeProp = new System.Text.RegularExpressions.Regex(@"\.fontSize\s*=\s*(\d{1,2})\b");

            foreach (var file in targets)
            {
                string rel = Path.GetFileName(file);
                if (rel == "UiTokens.cs") continue; // Token 定义本身包含 FontLegalMin = 20
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string code = lines[i].Split(new[] { "//" }, StringSplitOptions.None)[0];
                    // 仅豁免启动页底部合规版权与版本号静态脚标（与微信封面 y=1880 逐像素对齐）
                    if (rel == "LoadingOverlayView.cs" &&
                        (code.Contains("_versionTxt") || code.Contains("AgeRatingLabel") || code.Contains("BuildFallbackComplianceBlock") || code.Contains("UiTokens.AddText(rt, txt, 20")))
                    {
                        continue;
                    }

                    foreach (System.Text.RegularExpressions.Match m in rxSizeTag.Matches(code))
                    {
                        int sz = int.Parse(m.Groups[1].Value);
                        if (sz < 26) violations.Add($"{rel}:L{i + 1} <size={sz}> (< 26px)");
                    }
                    foreach (System.Text.RegularExpressions.Match m in rxAddText.Matches(code))
                    {
                        int sz = int.Parse(m.Groups[1].Value);
                        if (sz >= 10 && sz < 26) violations.Add($"{rel}:L{i + 1} AddText fontSize={sz} (< 26px)");
                    }
                    foreach (System.Text.RegularExpressions.Match m in rxBtnOrPill.Matches(code))
                    {
                        int sz = int.Parse(m.Groups[1].Value);
                        if (sz >= 10 && sz < 26) violations.Add($"{rel}:L{i + 1} Button/Pill fontSize={sz} (< 26px)");
                    }
                    foreach (System.Text.RegularExpressions.Match m in rxFontSizeProp.Matches(code))
                    {
                        int sz = int.Parse(m.Groups[1].Value);
                        if (sz >= 10 && sz < 26) violations.Add($"{rel}:L{i + 1} .fontSize={sz} (< 26px)");
                    }
                }
            }

            Assert.IsEmpty(violations,
                "竖屏移动端 1080x1920 v2.0 可读性字号硬底线违例（严禁在非启动合规脚标中出现 < 26px 微缩字）：\n  - " + string.Join("\n  - ", violations));
        }

        [Test]
        public void C07_GmFullWipe_ClearsBothLocalDualSlotAndRemoteCloud_WithTwoStepConfirm()
        {
            string root = ResolveRepoRoot();
            string config = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/CloudConfig.cs"));
            string backend = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/CloudBackend.cs"));
            string sync = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/CloudSync.cs"));
            string saveMgr = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/SaveManager.cs"));
            string settings = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/UI/MetaDrawerHost.Settings.cs"));

            StringAssert.Contains("/save/wipe", config, "CloudConfig 必须定义远程物理删档路径 /save/wipe");
            StringAssert.Contains("forceOverwrite", backend, "CloudBackend PushBody 必须支持 forceOverwrite 强制覆写字段");
            StringAssert.Contains("wipeEpoch", backend, "CloudBackend 必须支持多端防复活 wipeEpoch 代际号");
            StringAssert.Contains("WipeRemoteAndLocal", sync, "CloudSync 必须提供本地+远端一体化清档接口");
            StringAssert.Contains("WIPED_BY_OTHER_CLIENT", sync, "CloudSync 必须识别多端清档拦截码并自动重置陈旧终端");
            StringAssert.Contains("WipedRemotely", sync, "CloudSync 必须暴露 WipedRemotely 事件通知主进程清零内存");
            StringAssert.Contains("ReplaceWithCloudAuthoritative", saveMgr, "SaveManager 必须提供无合并权威覆盖接口防止清档后 MergeCloudSave 复活旧档");
            StringAssert.Contains("OpenConfirmWipeModal", settings, "GM 清档必须具备二次防误触确认弹窗");
            StringAssert.Contains("CloudSync.WipeRemoteAndLocal", settings, "GM 清档确认后必须同时触发远端云档清理");

            string apiPath = Path.Combine(root, "cloudfunctions/mohuo-api/index.js");
            if (File.Exists(apiPath))
            {
                string api = File.ReadAllText(apiPath);
                StringAssert.Contains("'POST /save/wipe'", api, "云函数必须提供 /save/wipe 物理删除远端存档路由");
                StringAssert.Contains("WIPED_BY_OTHER_CLIENT", api, "云函数必须基于单调递增 wipeEpoch 拒收旧终端回写防多端复活");
                StringAssert.Contains("forceOverwrite", api, "云函数 /save/push 必须支持 forceOverwrite 强制覆写防旧档复活");
            }
        }

        [Test]
        public void C08_WorldTreeCountdown_NeverResetsOnCloudMerge()
        {
            long now = 1796500000L;
            var local = SaveData.CreateFresh(now, 20261206);
            local.HighestStageCleared = 1;
            local.RealmLevel = 1;
            local.HighestPower = 20000;
            local.TotalKills = 1320;
            local.ForgeLevel = 2;
            local.ForgeUpgradeFinishUtcSec = now + 90; // 玩家刚点完 2→3 级升阶倒计时

            // 模拟云端返回略微多杀了几只怪但 ForgeUpgradeFinishUtcSec 仍为 0 的并发旧快照（曾导致 409 合并把倒计时打回 0！）
            var staleCloud = SaveData.CreateFresh(now, 20261206);
            staleCloud.HighestStageCleared = 1;
            staleCloud.RealmLevel = 1;
            staleCloud.HighestPower = 20000;
            staleCloud.TotalKills = 1345;
            staleCloud.ForgeLevel = 2;
            staleCloud.ForgeUpgradeFinishUtcSec = 0;

            var merged = SaveData.MergeConflict(local, staleCloud);
            Assert.AreEqual(2, merged.ForgeLevel);
            Assert.AreEqual(now + 90, merged.ForgeUpgradeFinishUtcSec,
                "云端合并绝不得把本地正在进行的世界之树 Lv.2→3 升阶倒计时重置归零！");

            // 若其中一端使用了加速符使完工时间戳提前，合并必须保留更早完工时间戳（不回退加速进度）
            staleCloud.ForgeUpgradeFinishUtcSec = now + 30;
            var mergedSpeed = SaveData.MergeConflict(local, staleCloud);
            Assert.AreEqual(now + 30, mergedSpeed.ForgeUpgradeFinishUtcSec, "双端都在倒计时时应保留更早完工时间，不丢失加速符进度");

            // 若其中一端已经升到 3 级，合并必须单调保留 3 级
            staleCloud.ForgeLevel = 3;
            staleCloud.ForgeUpgradeFinishUtcSec = 0;
            var mergedLv3 = SaveData.MergeConflict(local, staleCloud);
            Assert.AreEqual(3, mergedLv3.ForgeLevel, "世界之树等级合并必须单调递增，不得被 2 级旧档降级");

            string root = ResolveRepoRoot();
            string saveMgr = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Platform/SaveManager.cs"));
            StringAssert.Contains("LiveSnapshotProvider", saveMgr, "SaveManager 必须支持 LiveSnapshotProvider 合并最新内存态");
            StringAssert.Contains("SaveData.MergeConflict", saveMgr, "SaveManager.MergeCloudSave 必须复用 SaveData.MergeConflict");
        }

        [Test]
        public void C09_SoftMergeFromCloud_PreservesBossFight_LiveMobs_And_ActiveLootModal()
        {
            long now = 1796505000L;
            var clock = new ManualSimClock(now);
            var session = new GameSession(null, clock, 7788);
            session.Battle.GmJumpToStage(2);
            session.Profile.CurrentQuestIndex = 10; // 第 2 关首领主线节点
            session.Battle.AutoEquipBetter = false;

            // 1. 模拟玩家正在挑战第 2 关首领（玄甲石魔将），同时界面弹出了一件待替换装备
            session.Battle.TriggerBossFight();
            Assert.AreEqual(BattlePhase.BossIntro, session.Battle.Phase);
            Assert.AreEqual(1, session.Battle.Enemies.Count);
            Assert.IsTrue(session.Battle.Enemies[0].IsBoss);
            int bossId = session.Battle.Enemies[0].Id;

            var drop = session.Battle.RollEquipDrop(2);
            session.Battle.DeliverCraftedLoot(drop, bypassAutoSalvage: true, fromSoulCrystal: false);
            Assert.IsNotNull(session.Battle.ActiveModalLoot, "应存在待玩家点击确认的装备对比弹窗");
            int lootId = session.Battle.ActiveModalLoot.Id;

            // 2. 模拟后台 409 STALE_UPDATE 触发 SoftMergeFromCloud（带来更高红晶与世界之树等级）
            var cloud = session.ExportSave();
            var cloudCopy = SaveData.CreateFresh(now, 20261206);
            cloudCopy.StageIndex = 2;
            cloudCopy.HighestStageCleared = 1;
            cloudCopy.ForgeLevel = 3;
            cloudCopy.Currencies[(int)CurrencyType.ArcaneDust] = 950;
            cloudCopy.TotalKills = cloud.TotalKills + 20;

            session.SoftMergeFromCloud(cloudCopy);

            // 断言：首领完好无损在场，装备对比弹窗未被凭空抹掉，且云端更优红晶/世界之树已生效！
            Assert.AreEqual(BattlePhase.BossIntro, session.Battle.Phase, "运行期云档合并严禁打断正在进行的首领战！");
            Assert.AreEqual(1, session.Battle.Enemies.Count, "运行期云档合并严禁清空当前首领！");
            Assert.AreEqual(bossId, session.Battle.Enemies[0].Id, "首领实体必须保持原样不消失！");
            Assert.IsNotNull(session.Battle.ActiveModalLoot, "运行期云档合并严禁抹掉尚未点击的装备对比弹窗！");
            Assert.AreEqual(lootId, session.Battle.ActiveModalLoot.Id, "待决策装备 ID 必须保持不变！");
            Assert.AreEqual(3, session.Battle.ForgeLevel, "云端更高世界之树等级应成功温和并入");
            Assert.GreaterOrEqual(session.Battle.ArcaneDust, 950, "云端更高红晶应成功温和并入");

            string root = ResolveRepoRoot();
            string appCs = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/GameApp.cs"));
            StringAssert.Contains("SoftMergeFromCloud", appCs, "GameApp.OnCloudSaveImported 运行期必须走 SoftMergeFromCloud 防止清怪/清首领/清装备弹窗");
        }

        [Test]
        public void C10_AllMainQuestsAndGuideTips_FitSingleLineWithoutOverflow()
        {
            // 1. 校验前 100 步全部主线及无尽递进任务标题在 270px 宽 @ 26px 粗体下严格单行不折行、不超框（视觉权重 <= 9.6 汉字宽）
            var tooLong = new List<string>();
            for (int i = 0; i < 100; i++)
            {
                var q = MetaConfig.GetQuestDef(i);
                Assert.IsNotNull(q, $"第 {i} 步主线任务不能为空");
                float units = 0f;
                foreach (char ch in q.Title)
                {
                    if (ch >= 0x4E00 && ch <= 0x9FFF) units += 1.0f;
                    else if (ch == ' ') units += 0.30f;
                    else if (char.IsDigit(ch) || (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')) units += 0.56f;
                    else units += 0.55f;
                }
                if (units > 9.6f)
                    tooLong.Add($"Q{q.Id}: \"{q.Title}\" (units={units:0.00} > 9.6)");
            }
            Assert.IsEmpty(tooLong,
                "主线任务标题过长，在底栏任务卡 270px@26px 下将折行顶出框体：\n  - " + string.Join("\n  - ", tooLong));

            // 2. 校验底栏任务卡 QTitle/QProg 与引导横牌 TipPill 均开启 Truncate 严防破框、内缩安全边距及按宽度动态扩框
            string root = ResolveRepoRoot();
            string layoutCs = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/BattleHudView.Layout.cs"));
            string tickCs = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/BattleHudView.Tick.cs"));
            StringAssert.Contains("_txtQuestTitle.verticalOverflow = VerticalWrapMode.Truncate", layoutCs, "QTitle 必须开启 Truncate 杜绝越界");
            StringAssert.Contains("_txtQuestProg.verticalOverflow = VerticalWrapMode.Truncate", layoutCs, "QProg 必须开启 Truncate 杜绝越界");
            StringAssert.Contains("_ftueGuideTxt.verticalOverflow = VerticalWrapMode.Truncate", layoutCs, "TipPill 引导横牌必须开启 Truncate 防长指引超框");
            StringAssert.Contains("MakeStretch(\"Txt\", _ftuePillRt", layoutCs, "TipPill 文字必须内缩安全边距，不得贴边破框");
            StringAssert.Contains("GetPreferredWidth", tickCs, "TipPill 必须按引导文案实测宽度动态扩框");
        }

        sealed class MockTelemetryWxDriver : IWxPlatformDriver, IWxTelemetryDriver
        {
            public bool IsWeChatRuntime => true;
            public PublishLaunchOptions LaunchOptions = new PublishLaunchOptions
            {
                Scene = "1106",
                ReferrerAppId = "wx62d9035fd4fd2059",
                Query = new Dictionary<string, string>(),
            };
            public void Login(Action<string> onCode, Action<string> onFail) => onCode?.Invoke("mock_wx_code");
            public void GetPrivacySetting(Action<bool> onAgreed) => onAgreed?.Invoke(true);
            public void RequirePrivacyAuthorize(Action<bool> onAgreed, Action<string> onFail) => onAgreed?.Invoke(true);
            public bool SetClipboardData(string text, Action onDone = null, Action onFail = null) { onDone?.Invoke(); return true; }
            public void HideLoadingPage() { }
            public bool TryGetAccountInfo(out string envVersion, out string onlineVersion) { envVersion = "release"; onlineVersion = "1.0.40"; return true; }
            public INativeOverlayHandle CreateUserInfoButton(Rect screenRect, Action<string, string> onProfile, Action onDenied = null) => null;
            public bool TryGetLaunchOptions(out PublishLaunchOptions launchOptions) { launchOptions = LaunchOptions; return true; }
            public bool TryGetSystemDeviceInfo(out PublishDeviceInfo deviceInfo) { deviceInfo = new PublishDeviceInfo(); return true; }
            public void GetNetworkType(Action<string> onNetworkType) => onNetworkType?.Invoke("wifi");
        }

        [Test]
        public void C11_BootInitOrder_And_EnsureDefaultInitRecovery_PreserveLaunchSceneAndGameKey()
        {
            // 1. 源码守卫：GameApp.Awake 必须在 _loading.Init 之前显式初始化 CloudBackend，避免 loading_handoff 抢先触发空 game_key
            string root = ResolveRepoRoot();
            string appCs = File.ReadAllText(Path.Combine(root, "Assets/Scripts/Game/GameApp.cs"));
            int initIdx = appCs.IndexOf("CloudBackend.Init()", StringComparison.Ordinal);
            int loadingIdx = appCs.IndexOf("_loading.Init(", StringComparison.Ordinal);
            Assert.Greater(initIdx, 0, "GameApp.cs 必须显式调用 CloudBackend.Init()");
            Assert.Greater(loadingIdx, 0, "GameApp.cs 应存在 _loading.Init(...)");
            Assert.Less(initIdx, loadingIdx, "CloudBackend.Init() 必须在 _loading.Init(...) 之前执行，确保冷启动 launch_scene 与 boot_milestone 归因完整");

            // 2. 纵深防御：即使 Init() 前已有早发事件触发 EnsureDefaultInit()，正式 PublishSdk.Init 仍须补写 game_key 并捕获 launch_scene
            var drv = new MockTelemetryWxDriver();
            WxPlatformBridge.Register(drv);
            PublishSdk.Analytics.TrackBootMilestone("loading_handoff", 5);
            Assert.AreEqual(1, PublishSdk.Analytics.PendingCount);

            InitTestSdk(isDevtools: false);
            Assert.AreEqual("mohuo", PublishSdk.Analytics.GameKey);
            Assert.AreEqual("1106", PublishSdk.Analytics.LatestLaunchScene);

            PublishSdk.Analytics.TrackSessionStart("main", "confirmed");
            PublishSdk.Analytics.FlushAsync("test").GetAwaiter().GetResult();
            Assert.GreaterOrEqual(_transport.Requests.Count, 1);
            string joined = string.Join("\n", _transport.Requests.ConvertAll(r => r.Body));
            StringAssert.Contains("\"game_key\":\"mohuo\"", joined);
            StringAssert.Contains("\"launch_scene\":\"1106\"", joined);
            StringAssert.Contains("\"channel_group\":\"official_pool\"", joined);
            StringAssert.DoesNotContain("\"game_key\":\"\"", joined);
        }
    }
}
