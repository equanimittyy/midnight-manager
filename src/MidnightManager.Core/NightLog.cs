using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MidnightManager.Core
{
    /// <summary>
    /// The observed bedtime of each night (its last keyboard or mouse input, or its stop time when the app was killed while
    /// nags ran) and whether nags were paused that night, keyed by the date on which the night's nag window starts, and the
    /// nag ramp that the recent nights call for. Each night keeps the schedule that was in effect then, so a later change to
    /// the schedule does not rewrite how late past nights were. Only these values are stored, and they never leave the PC.
    /// </summary>
    public sealed class NightLog
    {
        public const int MemoryNights = 30;
        public const int TrustedNights = 7;
        public const int KeptNights = 90;
        /// <summary>An idle gap this long that starts inside the window is sleep, so later input is an early start to the day.</summary>
        public static readonly TimeSpan SleepGap = TimeSpan.FromHours(3);
        public static readonly TimeSpan NeutralRamp = TimeSpan.FromHours(2);
        public const double GraceMinutes = 30;
        public static readonly TimeSpan ShortestRamp = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan LongestRamp = TimeSpan.FromHours(4);
        const string NightFormat = "yyyy-MM-dd", BedtimeFormat = "yyyy-MM-dd HH:mm", ClockFormat = @"hh\:mm", PausedMark = "paused";

        struct Night
        {
            public DateTime Bedtime;
            public int StartMinute, BedtimeMinute, StopMinute;
            public bool Paused;
        }

        readonly SortedDictionary<DateTime, Night> nights = new SortedDictionary<DateTime, Night>();

        /// <summary>A line that does not parse is skipped, so a damaged file loses only that night.</summary>
        public static NightLog Parse(IEnumerable<string> lines)
        {
            var log = new NightLog();
            foreach (var line in lines)
            {
                var parts = line.Split('=');
                if (parts.Length != 2 || !DateTime.TryParseExact(parts[0].Trim(), NightFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    continue;
                var values = parts[1].Split(',');
                bool paused = values.Length == 5 && values[4].Trim() == PausedMark;
                if ((values.Length == 4 || paused)
                    && DateTime.TryParseExact(values[0].Trim(), BedtimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var bedtime)
                    && TryClock(values[1], out int start) && TryClock(values[2], out int ideal) && TryClock(values[3], out int stop))
                    log.nights[date] = new Night { Bedtime = bedtime, StartMinute = start, BedtimeMinute = ideal, StopMinute = stop, Paused = paused };
            }
            return log;
        }

        static bool TryClock(string text, out int minute)
        {
            bool parsed = TimeSpan.TryParseExact(text.Trim(), ClockFormat, CultureInfo.InvariantCulture, out var time);
            minute = (int)time.TotalMinutes;
            return parsed;
        }

        static string Clock(int minute) => TimeSpan.FromMinutes(minute).ToString(ClockFormat, CultureInfo.InvariantCulture);

        public IEnumerable<string> ToLines() => nights.Select(pair => pair.Key.ToString(NightFormat, CultureInfo.InvariantCulture) + "=" + string.Join(",",
            pair.Value.Bedtime.ToString(BedtimeFormat, CultureInfo.InvariantCulture), Clock(pair.Value.StartMinute), Clock(pair.Value.BedtimeMinute), Clock(pair.Value.StopMinute))
            + (pair.Value.Paused ? "," + PausedMark : ""));

        public void Clear() => nights.Clear();

        /// <summary>
        /// Takes the last input time during tonight's window and returns true when the night's bedtime changed. The stored
        /// bedtime is always the latest input, so a new input that is a <see cref="SleepGap"/> or more after it proves an idle
        /// gap, and the rule survives a restart or a sleeping PC. A gap that starts before the start time is a break in the
        /// evening, not sleep.
        /// </summary>
        public bool Observe(NagScheduler schedule, DateTime now, DateTime lastInput)
        {
            lastInput = lastInput.AddTicks(-(lastInput.Ticks % TimeSpan.TicksPerMinute));
            var date = schedule.StartOfNight(now).Date;
            if (nights.TryGetValue(date, out var night))
            {
                if (lastInput <= night.Bedtime) return false;
                if (night.Bedtime >= date.AddMinutes(night.StartMinute) && lastInput - night.Bedtime >= SleepGap) return false;
            }
            else
            {
                foreach (var old in nights.Keys.Where(key => key < date.AddDays(-KeptNights)).ToList()) nights.Remove(old);
            }
            nights[date] = new Night
            {
                Bedtime = lastInput, StartMinute = schedule.StartMinute, BedtimeMinute = schedule.BedtimeMinute, StopMinute = schedule.StopMinute,
                Paused = night.Paused,
            };
            return true;
        }

        /// <summary>Marks tonight as paused and returns true the first time. Tonight has a record once it has been observed.</summary>
        public bool MarkPaused(NagScheduler schedule, DateTime now)
        {
            var date = schedule.StartOfNight(now).Date;
            if (!nights.TryGetValue(date, out var night) || night.Paused) return false;
            night.Paused = true;
            nights[date] = night;
            return true;
        }

        /// <summary>
        /// Moves the bedtime of a night on which the app was killed while nags ran to the night's stop time, and returns true
        /// when that changed it. The app sees no input after a kill, so without this the kill time would count as the bedtime
        /// and the kill would make the next nights gentler.
        /// </summary>
        public bool MarkKilled(DateTime date)
        {
            if (!nights.TryGetValue(date, out var night)) return false;
            var end = date.AddMinutes(night.StartMinute) + TimeWindow.Length(night.StartMinute, night.StopMinute);
            if (night.Bedtime >= end) return false;
            night.Bedtime = end;
            nights[date] = night;
            return true;
        }

        /// <summary>The lateness of each recorded night in the <see cref="MemoryNights"/> nights before tonight. Tonight is left out, so its ramp stays the same all night.</summary>
        public List<double> Lateness(DateTime tonight) => nights
            .Where(pair => pair.Key >= tonight.Date.AddDays(-MemoryNights) && pair.Key < tonight.Date)
            .Select(pair => LatenessOf(pair.Key, pair.Value)).ToList();

        /// <summary>Every calendar night from the one before tonight back to the oldest stored night, newest first. A night with no record has only its date.</summary>
        public List<(DateTime Date, DateTime? Bedtime, int? IdealMinute, double? Lateness, bool Paused)> History(DateTime tonight)
        {
            var history = new List<(DateTime, DateTime?, int?, double?, bool)>();
            if (nights.Count == 0) return history;
            for (var date = tonight.Date.AddDays(-1); date >= nights.Keys.First(); date = date.AddDays(-1))
                history.Add(nights.TryGetValue(date, out var night)
                    ? (date, night.Bedtime, night.BedtimeMinute, LatenessOf(date, night), night.Paused)
                    : (date, null, null, null, false));
            return history;
        }

        /// <summary>Minutes past the night's ideal bedtime, limited to its window, so a PC left idle all evening counts as in bed at the start time.</summary>
        static double LatenessOf(DateTime date, Night night)
        {
            var start = date.AddMinutes(night.StartMinute);
            var end = start + TimeWindow.Length(night.StartMinute, night.StopMinute);
            var ideal = start + TimeWindow.Elapsed(night.StartMinute, TimeSpan.FromMinutes(night.BedtimeMinute));
            var bedtime = night.Bedtime < start ? start : night.Bedtime > end ? end : night.Bedtime;
            return (bedtime - ideal).TotalMinutes;
        }

        /// <summary>
        /// Minutes by which the night before tonight beat the mean lateness of the nights before it, or 0. It compares the user
        /// with their own habit, not with the ideal bedtime, so a night that is still late but earlier than usual counts.
        /// </summary>
        public double Improvement(DateTime tonight)
        {
            var lastNight = tonight.Date.AddDays(-1);
            var before = Lateness(lastNight);
            if (before.Count == 0 || !nights.TryGetValue(lastNight, out var night)) return 0;
            return Math.Max(0, HabitMean(before) - LatenessOf(lastNight, night));
        }

        // Dividing by at least a week pads with on-time nights, so one bad night with no history behind it is not a late habit.
        public static double HabitMean(IEnumerable<double> minutes)
        {
            var list = minutes.ToList();
            return list.Sum() / Math.Max(list.Count, TrustedNights);
        }

        // Past the grace a night counts its full lateness, not only the excess, so the grace rewards near-on-time nights only.
        public static double Graced(double lateness) => lateness > 0 && lateness <= GraceMinutes ? 0 : lateness;

        /// <summary>
        /// A late minute costs 2 × harshness / 100 minutes of ramp, and an early minute gives one back. The cost is applied
        /// to each night before the mean, so at a high harshness one late night outweighs an early night of the same size.
        /// The improvement is added above the floor, because a habit far past the ideal bedtime would otherwise hide it.
        /// </summary>
        public static TimeSpan Ramp(IReadOnlyCollection<double> lateness, int harshness, double improvement)
        {
            double habit = HabitMean(lateness.Select(Graced).Select(minutes => minutes > 0 ? minutes * 2 * harshness / 100.0 : minutes));
            var ramp = NeutralRamp - TimeSpan.FromMinutes(habit);
            if (ramp < ShortestRamp) ramp = ShortestRamp;
            ramp += TimeSpan.FromMinutes(improvement);
            return ramp > LongestRamp ? LongestRamp : ramp;
        }
    }
}
