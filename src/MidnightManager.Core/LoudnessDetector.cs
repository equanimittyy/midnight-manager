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
        /// <summary>How long one alert lasts on screen and in the speakers. The pause starts when it ends, so alerts never overlap.</summary>
        public double AlertLengthSeconds { get; set; }

        /// <summary>How full the bucket is, from 0 to 1.</summary>
        public double Progress => AlertAfterSeconds > 0 ? loudSeconds / AlertAfterSeconds : 0;

        public double SecondsSinceAlert => secondsSinceAlert;

        /// <summary>Feeds one measurement that covers <paramref name="seconds"/>. Returns true when an alert is due.</summary>
        public bool Update(double level, double seconds)
        {
            secondsSinceAlert += seconds;
            bool loud = level >= Threshold;
            loudSeconds = loud
                ? Math.Min(AlertAfterSeconds, loudSeconds + seconds)
                : Math.Max(0, loudSeconds - seconds * DrainRate);

            // With a zero hold time the bucket is always "full", so only a loud reading may fire.
            if (!loud || loudSeconds + Epsilon < AlertAfterSeconds || secondsSinceAlert + Epsilon < AlertLengthSeconds + PauseSeconds)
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
