using System;

namespace MidnightManager.Core
{
    /// <summary>
    /// A daily window given as minutes after midnight. It may wrap past midnight, and a window
    /// whose start equals its end covers the whole day.
    /// </summary>
    public static class TimeWindow
    {
        public const int MinutesPerDay = 24 * 60;

        static readonly TimeSpan Day = TimeSpan.FromDays(1);

        public static TimeSpan Elapsed(int fromMinute, TimeSpan timeOfDay)
        {
            var elapsed = timeOfDay - TimeSpan.FromMinutes(fromMinute);
            return elapsed < TimeSpan.Zero ? elapsed + Day : elapsed;
        }

        public static TimeSpan Length(int fromMinute, int toMinute)
        {
            return fromMinute == toMinute ? Day : Elapsed(fromMinute, TimeSpan.FromMinutes(toMinute));
        }

        public static bool Contains(int fromMinute, int toMinute, TimeSpan timeOfDay)
        {
            return Elapsed(fromMinute, timeOfDay) < Length(fromMinute, toMinute);
        }

        public static DateTime NextAt(DateTime after, int minute)
        {
            var next = after.Date.AddMinutes(minute);
            return next > after ? next : next.AddDays(1);
        }

        public static string Format(int minute)
        {
            minute = ((minute % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
            int hour = minute / 60 % 12;
            return (hour == 0 ? 12 : hour) + ":" + (minute % 60).ToString("00") + (minute < 12 * 60 ? " AM" : " PM");
        }
    }
}
