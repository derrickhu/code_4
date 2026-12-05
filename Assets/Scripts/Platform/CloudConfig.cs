namespace ShadowForge.Platform
{
    /// <summary>
    /// 《墨火问剑》云端与发行标识配置中心（gameKey = mohuo）：
    /// 1. 登录主路径：独立高可靠 publish-auth（Gp.PublishSdk.PublishAuthClient）；
    /// 2. 云存档后端：mohuo-api（CloudBase HTTP 访问服务 + mohuo_playerData 集合）；
    /// 3. 经分上报：analytics-ingest/track（对齐 @gp/analytics-sdk）；
    /// 4. 通用游戏管理旁路：game-analysis/api/client/v1/*（fail-closed，绝不阻塞主路径）；
    /// 5. 主域固定走工作室全线白名单域名 *.service.tcloudbase.com，仅 status==0 自动回退 AltUrl。
    /// </summary>
    public static class CloudConfig
    {
        public const string GameKey = "mohuo";
        public const string GameName = "墨火问剑";
        public const string WechatAppId = "";
        public const string ShareTitle = "墨火问剑：水墨少侠扛重剑，八卦炼魂爆神装！";
        public const string ShareImageUrl = "images/share_card.jpg";

        public const string BaseUrl = "https://rosa-env-d7grf78r5dbd37323.service.tcloudbase.com";
        public const string AltUrl = "https://rosa-env-d7grf78r5dbd37323-1414200063.ap-shanghai.app.tcloudbase.com";
        public const string AssetCdn = "https://726f-rosa-env-d7grf78r5dbd37323-1414200063.tcb.qcloud.la/" + GameKey;

        public const string PublishAuthBasePath = "/publish-auth";
        public const string SavePrefix = "/" + GameKey + "-api";
        public const string PullPath = SavePrefix + "/save/pull";
        public const string PushPath = SavePrefix + "/save/push";
        public const string HealthPath = SavePrefix + "/health";

        public const string AnalyticsPath = "/analytics-ingest/track";
        public const string ManageConfigPath = "/game-analysis/api/client/v1/game-config";
        public const string ManageClaimCodePath = "/game-analysis/api/client/v1/identity/claim-code";

        public const int RequestTimeoutSec = 10;
        public const int ManageTimeoutSec = 6;
        public const int SchemaVersion = 2;

        public const string SyncMetaKey = GameKey + "_cloud_meta_v2";
        public const string ManageIdentityKey = GameKey + "_manage_identity_v1";
        public const string AnalyticsAnonKey = GameKey + "_ga_anon";
        public const string AnalyticsQueueKey = GameKey + "_ga_queue";

        public const float StartupTimeout = 6f;
        public const float DebounceSec = 2.0f;
        public const float BaseBackoffSec = 1.5f;
        public const float MaxBackoffSec = 30f;
        public const int MaxFail = 5;
        public const float RetryIntervalSec = 60f;
    }
}
