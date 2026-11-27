using System;

namespace MidnightManager.Core
{
    /// <summary>
    /// Decides when sustained loudness deserves an alert. Loud time builds up while the level is at
    /// or above the threshold and drains at half that rate while it is below. A single laugh never
    /// fills the bucket, but the short pauses between loud sentences do not empty it either.
    /// </summary>
    public sealed class LoudnessDetector
    {
        const double DrainRate = 0.5;
        const double Epsilon = 1e-6;

        double loudSeconds;
        double secondsSinceAlert = double.PositiveInfinity;

        public int Threshold { get; set; } = 65;
        public double AlertAfterSeconds { get; set; } = 3;
        public double PauseSeconds { get; set; } = 30;

        /// <summary>How full the bucket is, from 0 to 1.</summary>
        public double Progress => AlertAfterSeconds > 0 ? loudSeconds / AlertAfterSeconds : 0;

        public double SecondsSinceAlert => secondsSinceAlert;

        /// <summary>Feeds one measurement that covers <paramref name="seconds"/>. Returns true when an alert is due.</summary>
        public bool Update(double level, double seconds)
        {
            secondsSinceAlert += seconds;
            loudSeconds = level >= Threshold
                ? Math.Min(AlertAfterSeconds, loudSeconds + seconds)
                : Math.Max(0, loudSeconds - seconds * DrainRate);

            if (loudSeconds + Epsilon < AlertAfterSeconds || secondsSinceAlert + Epsilon < PauseSeconds)
                return false;

            loudSeconds = 0;
            secondsSinceAlert = 0;
            return true;
        }

        public void Reset()
        {
            loudSeconds = 0;
        }
    }
}
