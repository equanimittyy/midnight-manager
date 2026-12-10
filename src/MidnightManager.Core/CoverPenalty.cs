using System;
using System.Collections.Generic;
using System.Linq;

namespace MidnightManager.Core
{
    /// <summary>
    /// The penalty words that close the full-screen nag. The free covers keep the first full-screen nags of a night easy
    /// to dismiss, and a habit of late nights leaves fewer of them and makes the paid ones cost more.
    /// </summary>
    public static class CoverPenalty
    {
        public const int MostFreeCovers = 10, FewestFreeCovers = 5;
        const int MinutesPerLostCover = 30;

        public static int FreeCovers(IReadOnlyCollection<double> lateness) =>
            Math.Max(FewestFreeCovers, MostFreeCovers - (int)(Math.Max(0, Mean(lateness)) / MinutesPerLostCover));

        /// <param name="cover">The number of this cover tonight, from 1.</param>
        public static int Count(int cover, IReadOnlyCollection<double> lateness)
        {
            int free = FreeCovers(lateness);
            return cover <= free ? 0 : Math.Min(PauseLock.MaxWords, Base(lateness) + PauseLock.PenaltyPerPause * (cover - free - 1));
        }

        // A habit at or before the ideal bedtime still costs one pause step, so a paid cover never closes with one click.
        static int Base(IReadOnlyCollection<double> lateness) => Math.Max(PauseLock.PenaltyPerPause, (int)Math.Round(Mean(lateness)));

        static double Mean(IReadOnlyCollection<double> lateness) => lateness.Count == 0 ? 0 : lateness.Average();
    }
}
