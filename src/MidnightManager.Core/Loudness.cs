using System;

namespace MidnightManager.Core
{
    public static class Loudness
    {
        /// <summary>The quietest level the meter shows. A typical room at night sits near it.</summary>
        public const double FloorDb = -60;

        /// <summary>Maps the RMS of 16-bit samples from FloorDb..0 dBFS onto 0..100.</summary>
        public static double Level(short[] samples, int count)
        {
            if (count <= 0) return 0;

            double mean = 0;
            for (int i = 0; i < count; i++) mean += samples[i];
            mean /= count;

            // Some USB microphones add a DC offset that would otherwise read as constant noise.
            double sumSquares = 0;
            for (int i = 0; i < count; i++)
            {
                double centered = samples[i] - mean;
                sumSquares += centered * centered;
            }

            double rms = Math.Sqrt(sumSquares / count) / 32768.0;
            if (rms <= 0) return 0;
            double db = 20 * Math.Log10(rms);
            return Math.Max(0, Math.Min(100, (db - FloorDb) / -FloorDb * 100));
        }

        /// <summary>
        /// True when every sample is the same value. A real microphone always picks up some noise, so a flat
        /// signal usually means a mute switch, or Windows privacy settings that block desktop apps. A virtual
        /// microphone with a noise gate can also go flat in a quiet room, so this is a hint, not a failure.
        /// </summary>
        public static bool IsFlat(short[] samples, int count)
        {
            for (int i = 1; i < count; i++)
                if (samples[i] != samples[0]) return false;
            return true;
        }
    }
}
