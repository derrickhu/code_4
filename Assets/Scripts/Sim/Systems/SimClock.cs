using System;

namespace ShadowForge.Sim
{
    /// <summary>可注入仿真时钟：生产使用系统 UTC，单元测试可精确快进任意小时/跨天。</summary>
    public interface ISimClock
    {
        long UtcNowSeconds { get; }
        int LocalDayKeyUtc8 { get; } // YYYYMMDD（北京时间跨天基准）
    }

    public sealed class SystemSimClock : ISimClock
    {
        public long UtcNowSeconds => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public int LocalDayKeyUtc8
        {
            get
            {
                var dt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8));
                return dt.Year * 10000 + dt.Month * 100 + dt.Day;
            }
        }
    }

    public sealed class ManualSimClock : ISimClock
    {
        long _utcSec;

        public ManualSimClock(long startUtcSec = 1796294400) // 2026-12-03 16:00 UTC = 2026-12-04 00:00 UTC+8
        {
            _utcSec = startUtcSec;
        }

        public long UtcNowSeconds => _utcSec;

        public int LocalDayKeyUtc8
        {
            get
            {
                var dt = DateTimeOffset.FromUnixTimeSeconds(_utcSec).ToOffset(TimeSpan.FromHours(8));
                return dt.Year * 10000 + dt.Month * 100 + dt.Day;
            }
        }

        public void AdvanceSeconds(long seconds) => _utcSec += Math.Max(0, seconds);
        public void AdvanceHours(double hours) => AdvanceSeconds((long)Math.Round(hours * 3600.0));
        public void AdvanceDays(int days) => AdvanceSeconds(days * 86400L);
    }
}
