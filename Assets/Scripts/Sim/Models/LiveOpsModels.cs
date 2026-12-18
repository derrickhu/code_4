using System;
using System.Collections.Generic;
using System.Globalization;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 远程活服配置纯逻辑模型（零 UnityEngine 依赖，完整支持 NUnit 确定性边界单测与旧客户端向前兼容）：
    /// - 所有数值倍率强制做安全上下界 Clamp，防手抖多敲 0 导致线上经济崩盘；
    /// - 严格按带时区 ISO-8601（如 +08:00）与服务端 UTC 时间戳判定活动生效窗；
    /// - 未知活动 type 静默忽略，killSwitch=true 时 1 分钟熔断全部活动与临时倍率。
    /// </summary>
    [Serializable]
    public sealed class LiveOpsTuning
    {
        public float bossHpMult = 1.0f;
        public float soulGainMult = 1.0f;
        public float offlineRewardMult = 1.0f;
        public float dropRateMult = 1.0f;
    }

    [Serializable]
    public sealed class LiveOpsAdUnits
    {
        public bool enabled = true;
        public bool allowPreFilingFreeClaim = true;
        public string defaultUnitId = "";
        public string offlineDoubleUnitId = "";
        public string autoPrivilegeUnitId = "";
        public string worldTreeSpeedupUnitId = "";
        public string cavernStaminaUnitId = "";
        public string shopSupplyUnitId = "";
        public string equipReforgeUnitId = "";
        public string battlePassUnitId = "";
        public string encounterUnitId = "";
        public string bossBlessingUnitId = "";
        public string lockedReforgeUnitId = "";
    }

    [Serializable]
    public sealed class LiveOpsRewardItem
    {
        public string itemId = "";
        public int qty = 0;
    }

    [Serializable]
    public sealed class LiveOpsGiftCodeDef
    {
        public string code = "";
        public string title = "";
        public string expiresAt = "";
        public LiveOpsRewardItem[] rewards;
    }

    [Serializable]
    public sealed class LiveOpsMailDef
    {
        public string id = "";
        public string title = "";
        public string body = "";
        public string sender = "宗门掌教";
        public string startAt = "";
        public string expiresAt = "";
        public LiveOpsRewardItem[] rewards;
    }

    [Serializable]
    public sealed class LiveOpsEventDef
    {
        public string id = "";
        public string type = "";
        public string title = "";
        public string subtitle = "";
        public string badge = "";
        public string minClientVersion = "1.0.0";
        public string exclusiveGroup = "";
        public string startAt = "";
        public string endAt = "";
        public float soulBonusMult = 1.0f;
        public float offlineBonusMult = 1.0f;
        public LiveOpsRewardItem[] rewards;
    }

    [Serializable]
    public sealed class LiveOpsConfigPayload
    {
        public int schemaVersion = 1;
        public string configVersion = "builtin";
        public string timezone = "Asia/Shanghai";
        public bool killSwitch = false;
        public string notice = "";
        public string source = "builtin";
        public long serverUtcSec = 0;
        public LiveOpsTuning tuning = new LiveOpsTuning();
        public LiveOpsAdUnits ads = new LiveOpsAdUnits();
        public LiveOpsEventDef[] events = Array.Empty<LiveOpsEventDef>();
        public LiveOpsGiftCodeDef[] giftCodes = Array.Empty<LiveOpsGiftCodeDef>();
        public LiveOpsMailDef[] mails = Array.Empty<LiveOpsMailDef>();
        public string[] disabledFeatures = Array.Empty<string>(); // 远程 1 分钟热熔断指定功能键（如 "arena"/"guild"）

        public static LiveOpsConfigPayload CreateSafeDefault()
        {
            return new LiveOpsConfigPayload
            {
                schemaVersion = 1,
                configVersion = "builtin-default",
                timezone = "Asia/Shanghai",
                killSwitch = false,
                notice = "",
                source = "builtin",
                tuning = new LiveOpsTuning(),
                ads = new LiveOpsAdUnits(),
                events = Array.Empty<LiveOpsEventDef>(),
                giftCodes = Array.Empty<LiveOpsGiftCodeDef>(),
                mails = Array.Empty<LiveOpsMailDef>(),
                disabledFeatures = Array.Empty<string>()
            };
        }
    }

    /// <summary>活服配置确定性求值器（隔离一切时间、版本与倍率边界逻辑）。</summary>
    public static class LiveOpsEvaluator
    {
        public const int MaxSafeRewardQty = 50000;

        static readonly HashSet<string> SupportedEventTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "double_soul_drop",
            "weekend_sprint",
            "festival_gift"
        };

        public static bool IsFeatureDisabledRemotely(LiveOpsConfigPayload cfg, string featureKey)
        {
            if (cfg == null || cfg.killSwitch || cfg.disabledFeatures == null || string.IsNullOrEmpty(featureKey))
                return false;
            for (int i = 0; i < cfg.disabledFeatures.Length; i++)
            {
                if (string.Equals(cfg.disabledFeatures[i], featureKey, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static float ClampBossHpMult(LiveOpsConfigPayload cfg)
        {
            if (cfg == null || cfg.killSwitch || cfg.tuning == null) return 1.0f;
            return ClampRange(cfg.tuning.bossHpMult, 0.60f, 2.00f, 1.0f);
        }

        public static float ClampDropRateMult(LiveOpsConfigPayload cfg)
        {
            if (cfg == null || cfg.killSwitch || cfg.tuning == null) return 1.0f;
            return ClampRange(cfg.tuning.dropRateMult, 0.50f, 2.50f, 1.0f);
        }

        public static float GetEffectiveSoulGainMult(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion)
        {
            if (cfg == null || cfg.killSwitch) return 1.0f;
            float baseMult = cfg.tuning != null ? ClampRange(cfg.tuning.soulGainMult, 0.50f, 3.00f, 1.0f) : 1.0f;
            var active = GetPrimaryActiveEvent(cfg, nowUtcSec, clientVersion);
            float evMult = active != null ? ClampRange(active.soulBonusMult, 1.00f, 3.00f, 1.0f) : 1.0f;
            return Math.Min(3.00f, baseMult * evMult);
        }

        public static float GetEffectiveOfflineMult(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion)
        {
            if (cfg == null || cfg.killSwitch) return 1.0f;
            float baseMult = cfg.tuning != null ? ClampRange(cfg.tuning.offlineRewardMult, 0.50f, 3.00f, 1.0f) : 1.0f;
            var active = GetPrimaryActiveEvent(cfg, nowUtcSec, clientVersion);
            float evMult = active != null ? ClampRange(active.offlineBonusMult, 1.00f, 2.50f, 1.0f) : 1.0f;
            return Math.Min(3.00f, baseMult * evMult);
        }

        public static LiveOpsEventDef GetPrimaryActiveEvent(LiveOpsConfigPayload cfg, long nowUtcSec, string clientVersion)
        {
            if (cfg == null || cfg.killSwitch || cfg.events == null || cfg.events.Length == 0) return null;
            for (int i = 0; i < cfg.events.Length; i++)
            {
                var ev = cfg.events[i];
                if (IsEventActive(ev, nowUtcSec, clientVersion))
                    return ev;
            }
            return null;
        }

        public static bool IsEventActive(LiveOpsEventDef ev, long nowUtcSec, string clientVersion)
        {
            if (ev == null || string.IsNullOrEmpty(ev.id) || string.IsNullOrEmpty(ev.type)) return false;
            // 向下兼容铁律：旧客户端不认识的新活动 type 静默跳过，绝不报错
            if (!SupportedEventTypes.Contains(ev.type)) return false;
            if (!MeetsMinVersion(clientVersion, ev.minClientVersion)) return false;
            if (!TryParseIsoUtcSec(ev.startAt, out long startUtc) || !TryParseIsoUtcSec(ev.endAt, out long endUtc))
                return false;
            if (startUtc >= endUtc) return false;
            return nowUtcSec >= startUtc && nowUtcSec <= endUtc;
        }

        public static long GetEventRemainingSec(LiveOpsEventDef ev, long nowUtcSec)
        {
            if (ev == null || !TryParseIsoUtcSec(ev.endAt, out long endUtc)) return 0;
            return Math.Max(0, endUtc - nowUtcSec);
        }

        public static bool TryMapItemIdToCurrency(string itemId, out CurrencyType cur)
        {
            cur = CurrencyType.Gold;
            if (string.IsNullOrEmpty(itemId)) return false;
            switch (itemId.Trim().ToLowerInvariant())
            {
                case "gold": cur = CurrencyType.Gold; return true;
                case "arcane_dust": cur = CurrencyType.ArcaneDust; return true;
                case "soul_stone": cur = CurrencyType.SoulStone; return true;
                case "jade": cur = CurrencyType.Jade; return true;
                case "enhance_stone": cur = CurrencyType.EnhanceStone; return true;
                case "talent_scroll": cur = CurrencyType.TalentScroll; return true;
                case "summon_ticket": cur = CurrencyType.SummonTicket; return true;
                case "speedup_ticket": cur = CurrencyType.SpeedupTicket; return true;
                case "dungeon_ticket": cur = CurrencyType.DungeonTicket; return true;
                default: return false;
            }
        }

        public static string ResolveAdUnitId(LiveOpsConfigPayload cfg, string sceneId)
        {
            if (cfg == null || cfg.ads == null) return "";
            var a = cfg.ads;
            string id = "";
            if (sceneId == "offline_double") id = a.offlineDoubleUnitId;
            else if (sceneId == "auto_privilege") id = a.autoPrivilegeUnitId;
            else if (sceneId == "forge_speedup" || sceneId == "worldtree_speedup") id = a.worldTreeSpeedupUnitId;
            else if (sceneId == "cavern_stamina") id = a.cavernStaminaUnitId;
            else if (sceneId == "equip_reforge") id = a.equipReforgeUnitId;
            else if (sceneId == "locked_reforge") id = !string.IsNullOrEmpty(a.lockedReforgeUnitId) ? a.lockedReforgeUnitId : a.equipReforgeUnitId;
            else if (sceneId == "battlepass_premium") id = a.battlePassUnitId;
            else if (sceneId == "boss_blessing") id = a.bossBlessingUnitId;
            else if (!string.IsNullOrEmpty(sceneId) && sceneId.StartsWith("encounter_", StringComparison.Ordinal)) id = a.encounterUnitId;
            else if (!string.IsNullOrEmpty(sceneId) && sceneId.StartsWith("shop_", StringComparison.Ordinal)) id = a.shopSupplyUnitId;
            return !string.IsNullOrEmpty(id) ? id : (a.defaultUnitId ?? "");
        }

        public static bool IsAdNoFillError(int errCode, string errMsg)
        {
            if (errCode == 1004 || errCode == 1005 || errCode == 1006 || errCode == 1007 || errCode == 1008)
                return true;
            if (string.IsNullOrEmpty(errMsg)) return false;
            return errMsg.Contains("1004") || errMsg.IndexOf("no ad", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsWithinOptionalWindow(string startAt, string endAt, long nowUtcSec)
        {
            if (!string.IsNullOrEmpty(startAt))
            {
                if (!TryParseIsoUtcSec(startAt, out long startUtc) || nowUtcSec < startUtc)
                    return false;
            }
            if (!string.IsNullOrEmpty(endAt))
            {
                if (!TryParseIsoUtcSec(endAt, out long endUtc) || nowUtcSec > endUtc)
                    return false;
            }
            return true;
        }

        public static LiveOpsGiftCodeDef FindActiveGiftCode(LiveOpsConfigPayload cfg, string normalizedCode, long nowUtcSec)
        {
            if (cfg == null || cfg.killSwitch || cfg.giftCodes == null || string.IsNullOrEmpty(normalizedCode))
                return null;
            for (int i = 0; i < cfg.giftCodes.Length; i++)
            {
                var gc = cfg.giftCodes[i];
                if (gc == null || string.IsNullOrEmpty(gc.code)) continue;
                if (!string.Equals(gc.code.Trim(), normalizedCode, StringComparison.OrdinalIgnoreCase)) continue;
                if (!IsWithinOptionalWindow(null, gc.expiresAt, nowUtcSec)) return null;
                return gc;
            }
            return null;
        }

        public static List<LiveOpsMailDef> GetActiveMails(LiveOpsConfigPayload cfg, long nowUtcSec)
        {
            var list = new List<LiveOpsMailDef>(4);
            if (cfg == null || cfg.killSwitch || cfg.mails == null) return list;
            for (int i = 0; i < cfg.mails.Length; i++)
            {
                var m = cfg.mails[i];
                if (m == null || string.IsNullOrEmpty(m.id) || string.IsNullOrEmpty(m.title)) continue;
                if (!IsWithinOptionalWindow(m.startAt, m.expiresAt, nowUtcSec)) continue;
                list.Add(m);
            }
            return list;
        }

        public static bool TryParseIsoUtcSec(string iso, out long utcSec)
        {
            utcSec = 0;
            if (string.IsNullOrEmpty(iso)) return false;
            // 强校验显式时区（Z 或 +HH:MM / -HH:MM），防止裸时间错位
            bool hasTz = iso.EndsWith("Z", StringComparison.OrdinalIgnoreCase)
                      || (iso.Length >= 6 && (iso[iso.Length - 6] == '+' || iso[iso.Length - 6] == '-') && iso[iso.Length - 3] == ':');
            if (!hasTz) return false;
            if (!DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                return false;
            utcSec = dto.ToUnixTimeSeconds();
            return true;
        }

        public static bool MeetsMinVersion(string clientVer, string minVer)
        {
            if (string.IsNullOrEmpty(minVer)) return true;
            if (string.IsNullOrEmpty(clientVer)) return true;
            int[] c = ParseSemver(clientVer);
            int[] m = ParseSemver(minVer);
            for (int i = 0; i < 3; i++)
            {
                if (c[i] != m[i]) return c[i] > m[i];
            }
            return true;
        }

        static int[] ParseSemver(string v)
        {
            var res = new int[3];
            var parts = v.Split('.');
            for (int i = 0; i < 3 && i < parts.Length; i++)
            {
                int dash = parts[i].IndexOf('-');
                string num = dash >= 0 ? parts[i].Substring(0, dash) : parts[i];
                int.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out res[i]);
            }
            return res;
        }

        static float ClampRange(float val, float min, float max, float fallback)
        {
            if (float.IsNaN(val) || float.IsInfinity(val) || val <= 0f) return fallback;
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }
}
