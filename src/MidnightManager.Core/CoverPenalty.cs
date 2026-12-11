using System;
using System.Collections.Generic;
using System.Linq;

namespace MidnightManager.Core
{
    /// <summary>
    /// The penalty words that close the full-screen nag. A paid cover bills its tier's interval at a speed that rises with the
    /// clock, so a night costs about the same whatever the interval. A pause prepays the covers it skips, so it is neither a
    /// cheaper way out of them nor a dearer one.
    /// </summary>
    public static class CoverPenalty
    {
        const int MostHabitCovers = 10, FewestHabitCovers = 5, MinutesPerCover = 30, OnTimeNightsPerCover = 3;
        const double LateMinutesPerSpeedStep = 30, MostWordsPerMinute = 4, TypingWordsPerMinute = 40;

        public static int FreeCovers(IReadOnlyCollection<double> lateness, double improvement) =>
            Math.Max(FewestHabitCovers, MostHabitCovers - (int)(Math.Max(0, Mean(lateness)) / MinutesPerCover))
            + (int)(improvement / MinutesPerCover)
            + lateness.Count(minutes => NightLog.Graced(minutes) <= 0) / OnTimeNightsPerCover;

        /// <param name="cover">The number of this cover tonight, from 1.</param>
        public static int Count(int cover, IReadOnlyCollection<double> lateness, double improvement, double minutesLate, int gapMinutes)
        {
            if (cover <= FreeCovers(lateness, improvement)) return 0;
            // The cap keeps a night's words in step with its length: without it they grow with the square of the lateness.
            double speed = Math.Min(MostWordsPerMinute, Math.Max(1, Math.Max(minutesLate, Habit(lateness, improvement)) / LateMinutesPerSpeedStep));
            return Math.Min(PauseLock.MaxWords, (int)Math.Round(gapMinutes * speed));
        }

        // An estimate: the next nag waits a full gap after the words, typed at an assumed speed, and the nag that a new tier
        // sends at once is skipped.
        public static int Prepay(NagScheduler schedule, IReadOnlyList<bool> fullScreens, int coversShown, IReadOnlyCollection<double> lateness,
            double improvement, DateTime from)
        {
            var ideal = schedule.IdealBedtime(from);
            var bedtime = ideal.AddMinutes(Habit(lateness, improvement));
            int words = 0, cover = coversShown;
            for (var time = from; time < bedtime && schedule.IsActive(time);)
            {
                var tier = NagLadder.TierAt(schedule.IntensityAt(time));
                int gap = schedule.IntervalMinutes[(int)tier];
                int cost = fullScreens[(int)tier] ? Count(++cover, lateness, improvement, (time - ideal).TotalMinutes, gap) : 0;
                words += cost;
                time = time.AddMinutes(gap + cost / TypingWordsPerMinute);
            }
            return words;
        }

        static double Habit(IReadOnlyCollection<double> lateness, double improvement) => Mean(lateness) - improvement;

        static double Mean(IReadOnlyCollection<double> lateness) => NightLog.HabitMean(lateness.Select(NightLog.Graced));
    }
}
