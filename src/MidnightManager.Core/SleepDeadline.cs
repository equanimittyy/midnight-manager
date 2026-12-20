using System;
using System.Globalization;

namespace MidnightManager.Core
{
    /// <summary>
    /// The limit of the Relentless tier on one night: the user takes extra time at most twice, and when it runs out, the PC
    /// sleeps. It is stored with its night, because a restart of the app would otherwise offer new extra time.
    /// </summary>
    public sealed class SleepDeadline
    {
        public const int MostMinutes = 30, DefaultMinutes = 15, Offers = 2;
        const string NightFormat = "yyyy-MM-dd", SleepFormat = "yyyy-MM-dd HH:mm:ss";

        public SleepDeadline(DateTime night) => Night = night.Date;

        public DateTime Night { get; }
        public DateTime? SleepAt { get; private set; }
        public int Taken { get; private set; }

        public int OffersLeft => Offers - Taken;

        public bool InExtraTime(DateTime now) => SleepAt != null && now < SleepAt.Value;

        public void Take(DateTime now, int minutes)
        {
            SleepAt = now.AddMinutes(minutes);
            Taken++;
        }

        public string ToLine() =>
            Night.ToString(NightFormat, CultureInfo.InvariantCulture) + "=" + SleepAt.Value.ToString(SleepFormat, CultureInfo.InvariantCulture) + "," + Taken;

        public static SleepDeadline Parse(string line)
        {
            var parts = line?.Split('=', ',');
            if (parts == null || parts.Length != 3
                || !DateTime.TryParseExact(parts[0], NightFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var night)
                || !DateTime.TryParseExact(parts[1], SleepFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var sleepAt)
                || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int taken)
                || taken < 1 || taken > Offers)
                return null;
            return new SleepDeadline(night) { SleepAt = sleepAt, Taken = taken };
        }
    }
}
