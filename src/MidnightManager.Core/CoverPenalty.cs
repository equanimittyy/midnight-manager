using System;
using System.Collections.Generic;
using System.Linq;

namespace MidnightManager.Core
{
    /// <summary>
    /// The penalty words that close the full-screen nag. The free covers keep the first full-screen nags of a night easy
    /// to dismiss, and a habit of late nights leaves fewer of them and makes the paid ones cost more. Near-on-time nights
    /// and a night earlier than usual earn free covers back, so a better habit pays off before the mean catches up.
    /// </summary>
    public static class CoverPenalty
    {
        const int MostHabitCovers = 10, FewestHabitCovers = 5, MinutesPerCover = 30, OnTimeNightsPerCover = 3;

        public static int FreeCovers(IReadOnlyCollection<double> lateness, double improvement) =>
            Math.Max(FewestHabitCovers, MostHabitCovers - (int)(Math.Max(0, Mean(lateness)) / MinutesPerCover))
            + (int)(improvement / MinutesPerCover)
            + lateness.Count(minutes => NightLog.Graced(minutes) <= 0) / OnTimeNightsPerCover;

        /// <param name="cover">The number of this cover tonight, from 1.</param>
        public static int Count(int cover, IReadOnlyCollection<double> lateness, double improvement)
        {
            int free = FreeCovers(lateness, improvement);
            return cover <= free ? 0
                : Math.Min(PauseLock.MaxWords, Base(lateness, improvement) + PauseLock.PenaltyPerPause * (cover - free - 1));
        }

        // A habit at or before the ideal bedtime still costs one pause step, so a paid cover never closes with one click.
        static int Base(IReadOnlyCollection<double> lateness, double improvement) =>
            Math.Max(PauseLock.PenaltyPerPause, (int)Math.Round(Mean(lateness) - improvement));

        static double Mean(IReadOnlyCollection<double> lateness) => lateness.Count == 0 ? 0 : lateness.Average(NightLog.Graced);
    }
}
