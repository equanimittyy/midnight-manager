using System;
using System.Globalization;

namespace MidnightManager.Core
{
    public static class Stepping
    {
        /// <summary>Snaps to the next multiple of the step (7 goes to 10 or 5) instead of adding it (12 or 2).</summary>
        public static int Snap(int value, int step, int direction)
        {
            int below = value / step * step;
            if (direction > 0) return below + step;
            return below == value ? value - step : below;
        }

        public static int ToStop(int value, int[] stops, int direction)
        {
            if (direction > 0)
            {
                foreach (int stop in stops)
                    if (stop > value) return stop;
                return stops[stops.Length - 1];
            }
            for (int i = stops.Length - 1; i >= 0; i--)
                if (stops[i] < value) return stops[i];
            return stops[0];
        }

        public static int? ParseTenths(string text) => Parse(text, 10, "sec", "s");

        public static int? ParseMinutes(string text) => Parse(text, 1, "min", "m");

        static int? Parse(string text, int scale, params string[] units)
        {
            text = text.Trim().ToLowerInvariant();
            foreach (var unit in units)
            {
                if (!text.EndsWith(unit)) continue;
                text = text.Substring(0, text.Length - unit.Length).TrimEnd();
                break;
            }
            // Accept the decimal comma too, whatever the Windows region setting says.
            text = text.Replace(',', '.');
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || double.IsNaN(value) || double.IsInfinity(value))
                return null;
            // Bounded before the cast so a huge number cannot overflow; the caller clamps to its own range.
            return (int)Math.Round(Math.Max(-1e6, Math.Min(1e6, value)) * scale, MidpointRounding.AwayFromZero);
        }
    }
}
