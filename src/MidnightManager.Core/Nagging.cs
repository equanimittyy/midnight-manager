using System;

namespace MidnightManager.Core
{
    public enum NagTier { Gentle, Firm, Harsh, Relentless }

    /// <summary>
    /// How hard to nag, as a function of how far the night has gone. Intensity climbs linearly from 0 at
    /// the start time to 1/3 at the ideal bedtime, so the Gentle tier covers the wind-down and the Firm tier
    /// starts at the ideal bedtime. It then climbs to 1 ("full force", the Relentless tier) over the ramp.
    /// </summary>
    public static class NagLadder
    {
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
    }

    /// <summary>
    /// Decides, poll by poll, whether a nag is due now. The clock picks the tier, and the tier's interval sets the
    /// gap to the next nag. A new tier nags at once, so its first nag lands on its start time instead of waiting
    /// out the previous tier's longer gap.
    /// </summary>
    public sealed class NagScheduler
    {
        DateTime? lastNag;
        NagTier lastTier;

        public int StartMinute { get; set; } = 20 * 60;
        public int BedtimeMinute { get; set; } = 21 * 60;
        public int StopMinute { get; set; } = 5 * 60;
        public TimeSpan RampLength { get; set; } = NightLog.NeutralRamp;
        /// <summary>Minutes between nags in each tier, Gentle first.</summary>
        public int[] IntervalMinutes { get; set; } = { 30, 15, 6, 3 };

        public bool IsActive(DateTime now) => TimeWindow.Contains(StartMinute, StopMinute, now.TimeOfDay);

        TimeSpan UntilBedtime => TimeWindow.Elapsed(StartMinute, TimeSpan.FromMinutes(BedtimeMinute));

        public double IntensityAt(DateTime now) =>
            NagLadder.Intensity(TimeWindow.Elapsed(StartMinute, now.TimeOfDay), UntilBedtime, RampLength);

        public TimeSpan TierOffset(NagTier tier) =>
            tier == NagTier.Gentle ? TimeSpan.Zero : UntilBedtime + TimeSpan.FromMinutes(RampLength.TotalMinutes * ((int)tier - 1) / 2);

        /// <summary>The latest start time at or before <paramref name="now"/>.</summary>
        public DateTime StartOfNight(DateTime now) => now - TimeWindow.Elapsed(StartMinute, now.TimeOfDay);

        /// <summary>The ideal bedtime of the night that started at <see cref="StartOfNight"/>.</summary>
        public DateTime IdealBedtime(DateTime now) => StartOfNight(now) + UntilBedtime;

        /// <summary>The date of the night that is running now, or of the next night when none is.</summary>
        public DateTime NightOf(DateTime now) => (IsActive(now) ? StartOfNight(now) : StartOfNight(now).AddDays(1)).Date;

        public NagTier? Poll(DateTime now)
        {
            if (!IsActive(now))
            {
                lastNag = null;
                return null;
            }

            var tier = NagLadder.TierAt(IntensityAt(now));
            // The clock can move back (daylight saving ends during the night), so a nag "in the future" counts as stale.
            bool due = lastNag == null || now < lastNag.Value || tier > lastTier || now - lastNag.Value >= Gap(lastTier);
            if (!due) return null;

            lastNag = now;
            lastTier = tier;
            return tier;
        }

        /// <summary>
        /// Without this, a gap or a tier start that passed while a cover held the screen would make the next nag due at
        /// once, and the covers would chain.
        /// </summary>
        public void RestartGap(DateTime now)
        {
            lastNag = now;
            lastTier = NagLadder.TierAt(IntensityAt(now));
        }

        TimeSpan Gap(NagTier tier) => TimeSpan.FromMinutes(IntervalMinutes[(int)tier]);

        /// <summary>When the next nag is due, or null when none was sent tonight.</summary>
        public DateTime? NextNag
        {
            get
            {
                if (lastNag == null) return null;
                var next = lastNag.Value + Gap(lastTier);
                if (lastTier == NagTier.Relentless) return next;
                var nextTier = StartOfNight(lastNag.Value) + TierOffset(lastTier + 1);
                return nextTier < next ? nextTier : next;
            }
        }
    }
}
