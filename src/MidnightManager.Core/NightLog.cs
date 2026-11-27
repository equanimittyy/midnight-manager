using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MidnightManager.Core
{
    /// <summary>
    /// The observed bedtime of each night (its last keyboard or mouse input), keyed by the date on which the
    /// night's nag window starts, and the nag ramp that the recent nights call for. Only these times are
    /// stored, and they never leave the PC.
    /// </summary>
    public sealed class NightLog
    {
        public const int MemoryNights = 14;
        /// <summary>An idle gap this long that starts inside the window is sleep, so later input is an early start to the day.</summary>
        public static readonly TimeSpan SleepGap = TimeSpan.FromHours(3);
        public static readonly TimeSpan NeutralRamp = TimeSpan.FromHours(2);
        public static readonly TimeSpan ShortestRamp = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan LongestRamp = TimeSpan.FromHours(4);
        const string NightFormat = "yyyy-MM-dd", BedtimeFormat = "yyyy-MM-dd HH:mm";

        readonly SortedDictionary<DateTime, DateTime> bedtimes = new SortedDictionary<DateTime, DateTime>();

        /// <summary>A line that does not parse is skipped, so a damaged file loses only that night.</summary>
        public static NightLog Parse(IEnumerable<string> lines)
        {
            var log = new NightLog();
            foreach (var line in lines)
            {
                var parts = line.Split('=');
                if (parts.Length == 2
                    && DateTime.TryParseExact(parts[0].Trim(), NightFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var night)
                    && DateTime.TryParseExact(parts[1].Trim(), BedtimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var bedtime))
                    log.bedtimes[night] = bedtime;
            }
            return log;
        }

        public IEnumerable<string> ToLines() => bedtimes.Select(pair =>
            pair.Key.ToString(NightFormat, CultureInfo.InvariantCulture) + "=" + pair.Value.ToString(BedtimeFormat, CultureInfo.InvariantCulture));

        public void Clear() => bedtimes.Clear();

        /// <summary>
        /// Takes the last input time during the night that started at <paramref name="nightStart"/>, and returns true
        /// when the night's bedtime changed. The stored bedtime is always the latest input, so a new input that is a
        /// <see cref="SleepGap"/> or more after it proves an idle gap, and the rule survives a restart or a sleeping PC.
        /// A gap that starts before the start time is a break in the evening, not sleep.
        /// </summary>
        public bool Observe(DateTime nightStart, DateTime lastInput)
        {
            lastInput = lastInput.AddTicks(-(lastInput.Ticks % TimeSpan.TicksPerMinute));
            var night = nightStart.Date;
            if (bedtimes.TryGetValue(night, out var bedtime))
            {
                if (lastInput <= bedtime) return false;
                if (bedtime >= nightStart && lastInput - bedtime >= SleepGap) return false;
            }
            else
            {
                foreach (var old in bedtimes.Keys.Where(key => key < night.AddDays(-MemoryNights)).ToList()) bedtimes.Remove(old);
            }
            bedtimes[night] = lastInput;
            return true;
        }

        /// <summary>
        /// The minutes past the ideal bedtime of each recorded night in the <see cref="MemoryNights"/> nights before
        /// <paramref name="tonight"/>. Each value is limited to the window, so a PC left idle all evening counts as
        /// in bed at the start time. Tonight is left out, so its ramp stays the same all night.
        /// </summary>
        public List<double> Lateness(DateTime tonight, int startMinute, int bedtimeMinute, int stopMinute)
        {
            var lateness = new List<double>();
            foreach (var pair in bedtimes)
            {
                if (pair.Key < tonight.Date.AddDays(-MemoryNights) || pair.Key >= tonight.Date) continue;
                var start = pair.Key.AddMinutes(startMinute);
                var end = start + TimeWindow.Length(startMinute, stopMinute);
                var ideal = start + TimeWindow.Elapsed(startMinute, TimeSpan.FromMinutes(bedtimeMinute));
                var bedtime = pair.Value < start ? start : pair.Value > end ? end : pair.Value;
                lateness.Add((bedtime - ideal).TotalMinutes);
            }
            return lateness;
        }

        /// <summary>
        /// A late minute costs 2 × harshness / 100 minutes of ramp, and an early minute gives one back. The cost is applied
        /// to each night before the mean, so at a high harshness one late night outweighs an early night of the same size.
        /// </summary>
        public static TimeSpan Ramp(IReadOnlyCollection<double> lateness, int harshness)
        {
            if (lateness.Count == 0) return NeutralRamp;
            double habit = lateness.Average(minutes => minutes > 0 ? minutes * 2 * harshness / 100.0 : minutes);
            var ramp = NeutralRamp - TimeSpan.FromMinutes(habit);
            return ramp < ShortestRamp ? ShortestRamp : ramp > LongestRamp ? LongestRamp : ramp;
        }
    }
}
