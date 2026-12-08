using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 全游统一大数中文单位格式化器（纯逻辑层，确定性向下截断防虚标）：
    /// - 0 ~ 9,999：原样精确整数（如 850、9999）
    /// - 1万 ~ 9.99万：保留至多 2 位有效小数（如 1万、1.25万、9.99万）
    /// - 10万 ~ 999.9万：保留至多 1 位有效小数（如 12.5万、999.9万）
    /// - 1000万 ~ 9999万：整数万（如 5670万）
    /// - 1亿 ~ 9.99亿：保留至多 2 位有效小数（如 1亿、1.25亿）
    /// - 10亿 ~ 999.9亿：保留至多 1 位有效小数（如 12.5亿）
    /// - 1000亿 ~ 9999亿：整数亿；>= 1兆：带「兆」单位。
    /// </summary>
    public static class NumberFormat
    {
        public static string FormatCompact(int n) => FormatCompact((long)n);

        public static string FormatCompact(long n)
        {
            if (n < 0)
            {
                if (n == long.MinValue) return "-922万兆";
                return "-" + FormatCompact(-n);
            }
            if (n < 10_000L) return n.ToString();
            if (n < 100_000L) return FormatTruncatedUnit(n, 10_000L, 2, "万");
            if (n < 10_000_000L) return FormatTruncatedUnit(n, 10_000L, 1, "万");
            if (n < 100_000_000L) return $"{n / 10_000L}万";
            if (n < 1_000_000_000L) return FormatTruncatedUnit(n, 100_000_000L, 2, "亿");
            if (n < 100_000_000_000L) return FormatTruncatedUnit(n, 100_000_000L, 1, "亿");
            if (n < 1_000_000_000_000L) return $"{n / 100_000_000L}亿";
            return FormatTruncatedUnit(n, 1_000_000_000_000L, 2, "兆");
        }

        /// <summary>战力大数格式化：10万以下精确千分位（如 45,451，前期每点提升清晰可感），10万起带清晰中文单位（如 38万、280.1万、1.25亿）。</summary>
        public static string FormatPower(long n)
        {
            if (n < 0) return "-" + FormatPower(-n);
            if (n < 100_000L) return n.ToString("N0");
            return FormatCompact(n);
        }

        static string FormatTruncatedUnit(long n, long unit, int maxDecimals, string suffix)
        {
            long whole = n / unit;
            long rem = n % unit;
            if (maxDecimals <= 0 || rem == 0) return $"{whole}{suffix}";
            long scale = maxDecimals == 2 ? 100L : 10L;
            long frac = (rem * scale) / unit;
            if (frac <= 0) return $"{whole}{suffix}";
            if (maxDecimals == 2)
            {
                if (frac % 10 == 0) return $"{whole}.{frac / 10}{suffix}";
                return $"{whole}.{frac:00}{suffix}";
            }
            return $"{whole}.{frac}{suffix}";
        }
    }
}
