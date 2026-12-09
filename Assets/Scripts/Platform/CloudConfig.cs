using Gp.PublishSdk;

namespace ShadowForge.Platform
{
    /// <summary>
    /// 《刷宝大侠》游戏专属云端与发行标识配置（gameKey = mohuo）：
    /// 通用 CloudBase 主备域名与登录/经分/GameManage 端点统一由工作室唯一包 com.gp.publish-sdk (PublishSdkConfig) 提供。
    /// </summary>
    public static class CloudConfig
    {
        public const string GameKey = "mohuo";
        public const string GameName = "刷宝大侠";
        public const string WechatAppId = "wx4a84339b407db603";
        public const string ShareTitle = "刷宝大侠：水墨大侠扛重剑，挂机狂砍爆神装！";
        public const string ShareImageUrl = "images/share_card.jpg";

        public static string BaseUrl => PublishSdkConfig.DefaultCloudBaseOrigin;
        public static string AltUrl => PublishSdkConfig.FallbackCloudBaseOrigin;
        public const string AssetCdn = "https://726f-rosa-env-d7grf78r5dbd37323-1414200063.tcb.qcloud.la/" + GameKey;

        public const string SavePrefix = "/" + GameKey + "-api";
        public const string PullPath = SavePrefix + "/save/pull";
        public const string PushPath = SavePrefix + "/save/push";
        public const string WipePath = SavePrefix + "/save/wipe";
        public const string HealthPath = SavePrefix + "/health";
        public const string LiveOpsConfigPath = SavePrefix + "/liveops/config";
        public const string ArenaRivalsPath = SavePrefix + "/arena/rivals";
        public const string LeaderboardPath = SavePrefix + "/leaderboard";

        public const int RequestTimeoutSec = 10;
        public const int ManageTimeoutSec = 6;
        public const int SchemaVersion = 2;

        public const string SyncMetaKey = GameKey + "_cloud_meta_v2";
        public const string ManageIdentityKey = GameKey + "_manage_identity_v1";

        public const float StartupTimeout = 6f;
        public const float DebounceSec = 2.0f;
        public const float BaseBackoffSec = 1.5f;
        public const float MaxBackoffSec = 30f;
        public const int MaxFail = 5;
        public const float RetryIntervalSec = 60f;
    }
}
