using System;

namespace MidnightManager.Core
{
    public enum NagTier { Gentle, Firm, Harsh, Relentless }

    /// <summary>
    /// How hard to nag, as a function of how far the night has gone. Intensity climbs linearly from 0 at
    /// the start time to 1/3 at the ideal bedtime, so the Gentle tier covers the wind-down and the Firm tier
    /// starts at the ideal bedtime. It then climbs to 1 ("full force", the Relentless tier) over the ramp.
    /// The gap between nags shrinks geometrically, so each step of intensity feels like the same squeeze.
    /// </summary>
    public static class NagLadder
    {
        public static readonly TimeSpan SlowestInterval = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan FastestInterval = TimeSpan.FromMinutes(3);

        public static double Intensity(TimeSpan sinceStart, TimeSpan untilBedtime, TimeSpan ramp)
        {
            if (sinceStart < untilBedtime) return sinceStart.TotalMinutes / untilBedtime.TotalMinutes / 3;
            return Math.Min(1, 1 / 3.0 + 2 / 3.0 * (sinceStart - untilBedtime).TotalMinutes / ramp.TotalMinutes);
        }

        public static NagTier TierAt(double intensity)
        {
            if (intensity >= 1) return NagTier.Relentless;
            if (intensity >= 2 / 3.0) return NagTier.Harsh;
            if (intensity >= 1 / 3.0) return NagTier.Firm;
            return NagTier.Gentle;
        }

        public static double TierStart(NagTier tier)
        {
            return (int)tier / 3.0;
        }

        public static TimeSpan IntervalAt(double intensity)
        {
            double ratio = FastestInterval.TotalMinutes / SlowestInterval.TotalMinutes;
            return TimeSpan.FromMinutes(SlowestInterval.TotalMinutes * Math.Pow(ratio, intensity));
        }
    }

    /// <summary>
    /// Decides, poll by poll, whether a nag is due now. Each nag fixes the gap to the next one from the
    /// intensity at the moment it fires, so the "next nag" time the UI shows is exact.
    /// </summary>
    public sealed class NagScheduler
    {
        DateTime? lastNag;
        TimeSpan gap;

        public int StartMinute { get; set; } = 22 * 60;
        public int BedtimeMinute { get; set; } = 23 * 60;
        public int StopMinute { get; set; } = 6 * 60;
        public TimeSpan RampLength { get; set; } = NightLog.NeutralRamp;

        public bool IsActive(DateTime now) => TimeWindow.Contains(StartMinute, StopMinute, now.TimeOfDay);

        TimeSpan UntilBedtime => TimeWindow.Elapsed(StartMinute, TimeSpan.FromMinutes(BedtimeMinute));

        public double IntensityAt(DateTime now) =>
            NagLadder.Intensity(TimeWindow.Elapsed(StartMinute, now.TimeOfDay), UntilBedtime, RampLength);

        public TimeSpan TierOffset(NagTier tier) =>
            tier == NagTier.Gentle ? TimeSpan.Zero : UntilBedtime + TimeSpan.FromMinutes(RampLength.TotalMinutes * ((int)tier - 1) / 2);

        /// <summary>The latest start time at or before <paramref name="now"/>.</summary>
        public DateTime StartOfNight(DateTime now) => now - TimeWindow.Elapsed(StartMinute, now.TimeOfDay);

        /// <summary>The date of the night that is running now, or of the next night when none is.</summary>
        public DateTime NightOf(DateTime now) => (IsActive(now) ? StartOfNight(now) : StartOfNight(now).AddDays(1)).Date;

        public NagTier? Poll(DateTime now)
        {
            if (!IsActive(now))
            {
                lastNag = null;
                return null;
            }

            // The clock can move back (daylight saving ends during the night), so a nag "in the future" counts as stale.
            bool due = lastNag == null || now < lastNag.Value || now - lastNag.Value >= gap;
            if (!due) return null;

            double intensity = IntensityAt(now);
            lastNag = now;
            gap = NagLadder.IntervalAt(intensity);
            return NagLadder.TierAt(intensity);
        }

        /// <summary>When the next nag is due, or null when none was sent tonight.</summary>
        public DateTime? NextNag => lastNag + gap;
    }
}
