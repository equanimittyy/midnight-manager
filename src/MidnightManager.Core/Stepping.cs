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

        public static int? ParseTenths(string text)
        {
            text = text.Trim().ToLowerInvariant();
            foreach (var unit in new[] { "sec", "s" })
            {
                if (!text.EndsWith(unit)) continue;
                text = text.Substring(0, text.Length - unit.Length).TrimEnd();
                break;
            }
            // Accept the decimal comma too, whatever the Windows region setting says.
            text = text.Replace(',', '.');
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) || double.IsNaN(seconds) || double.IsInfinity(seconds))
                return null;
            // Bounded before the cast so a huge number cannot overflow; the caller clamps to its own range.
            return (int)Math.Round(Math.Max(-1e6, Math.Min(1e6, seconds)) * 10, MidpointRounding.AwayFromZero);
        }
    }
}
