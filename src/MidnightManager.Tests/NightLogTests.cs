using System;
using System.Linq;
using MidnightManager.Core;
using Xunit;

public class NightLogTests
{
    static readonly DateTime Night = new DateTime(2026, 11, 28);

    static NagScheduler Schedule() => new NagScheduler { StartMinute = 22 * 60, BedtimeMinute = 23 * 60, StopMinute = 6 * 60 };

    static DateTime Evening(int hour, int minute = 0) => Night.AddHours(hour).AddMinutes(minute);
    static DateTime Morning(int hour, int minute = 0) => Night.AddDays(1).AddHours(hour).AddMinutes(minute);

    static bool See(NightLog log, DateTime input) => log.Observe(Schedule(), input < Evening(22) ? Evening(22) : input, input);

    static double LatenessOf(NightLog log) => Assert.Single(log.Lateness(Night.AddDays(1)));

    static double[] Week(double lateness) => Enumerable.Repeat(lateness, NightLog.TrustedNights).ToArray();

    [Fact]
    public void KeepsTheLatestInputOfTheNight()
    {
        var log = new NightLog();
        Assert.True(See(log, Evening(22, 30)));
        Assert.True(See(log, Evening(23, 10)));
        Assert.False(See(log, Evening(23, 5)));
        Assert.Equal(10, LatenessOf(log));
    }

    [Fact]
    public void InputAfterASleepGapDoesNotCount()
    {
        var log = new NightLog();
        See(log, Morning(1));
        Assert.False(See(log, Morning(5)));
        Assert.Equal(120, LatenessOf(log));
    }

    [Fact]
    public void ABreakBeforeTheStartTimeIsNotSleep()
    {
        var log = new NightLog();
        See(log, Evening(20));
        Assert.True(See(log, Evening(23, 30)));
        Assert.True(See(log, Morning(2)));
        Assert.Equal(180, LatenessOf(log));
    }

    [Fact]
    public void LatenessUsesTheScheduleOfThatNight()
    {
        var log = new NightLog();
        var schedule = Schedule();
        log.Observe(schedule, Evening(23, 30), Evening(23, 30));
        schedule.BedtimeMinute = 22 * 60;
        Assert.Equal(30, LatenessOf(log));
        Assert.Equal(new[] { "2026-11-28=2026-11-28 23:30,22:00,23:00,06:00" }, log.ToLines());
    }

    [Fact]
    public void LatenessStaysInsideTheWindow()
    {
        var log = NightLog.Parse(new[] { "2026-11-26=2026-11-26 20:00,22:00,23:00,06:00", "2026-11-27=2026-11-28 07:30,22:00,23:00,06:00" });
        Assert.Equal(new[] { -60.0, 420.0 }, log.Lateness(Night));
    }

    [Fact]
    public void OnlyTheMonthBeforeTonightCounts()
    {
        var log = NightLog.Parse(new[]
        {
            "2026-10-28=2026-10-28 23:00,22:00,23:00,06:00",
            "2026-10-29=2026-10-29 23:30,22:00,23:00,06:00",
            "2026-11-28=2026-11-29 02:00,22:00,23:00,06:00",
        });
        Assert.Equal(new[] { 30.0 }, log.Lateness(Night));
    }

    [Fact]
    public void ANewNightDropsNightsOlderThanNinetyNights()
    {
        var log = NightLog.Parse(new[] { "2026-08-29=2026-08-29 23:00,22:00,23:00,06:00", "2026-08-30=2026-08-30 23:30,22:00,23:00,06:00" });
        See(log, Evening(23).AddSeconds(42));
        Assert.Equal(new[] { "2026-08-30=2026-08-30 23:30,22:00,23:00,06:00", "2026-11-28=2026-11-28 23:00,22:00,23:00,06:00" }, log.ToLines());
    }

    [Fact]
    public void HistoryListsEveryNightNewestFirstWithGaps()
    {
        var log = NightLog.Parse(new[]
        {
            "2026-11-25=2026-11-26 00:15,22:00,23:00,06:00",
            "2026-11-27=2026-11-27 22:51,22:00,23:00,06:00",
            "2026-11-28=2026-11-29 01:00,22:00,23:00,06:00",
        });
        var history = log.History(Night);
        Assert.Equal(new[] { Night.AddDays(-1), Night.AddDays(-2), Night.AddDays(-3) }, history.ConvertAll(night => night.Date));
        Assert.Equal(-9.0, history[0].Lateness);
        Assert.Equal(23 * 60, history[0].IdealMinute);
        Assert.Null(history[1].Bedtime);
        Assert.Equal(75.0, history[2].Lateness);
    }

    [Theory]
    [InlineData(0, 120)]
    [InlineData(31, 89)]
    [InlineData(90, 30)]
    [InlineData(150, 30)]
    [InlineData(-60, 180)]
    [InlineData(-300, 240)]
    public void RampShrinksWithLateNightsAndStaysInBounds(double lateness, double rampMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(rampMinutes), NightLog.Ramp(Week(lateness), 50, 0));
    }

    [Fact]
    public void OneLateNightWithNoHistoryCountsAsOneOfAWeek()
    {
        Assert.Equal(TimeSpan.FromMinutes(90), NightLog.Ramp(new[] { 210.0 }, 50, 0));
    }

    [Theory]
    [InlineData(new double[0], 0)]
    [InlineData(new[] { 210.0 }, 30)]
    [InlineData(new[] { 70.0, 70, 70, 70, 70, 70, 70, 70 }, 70)]
    public void HabitMeanCountsMissingNightsAsOnTimeUntilAWeekIsRecorded(double[] lateness, double expected)
    {
        Assert.Equal(expected, NightLog.HabitMean(lateness));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    public void NightWithinTheGraceCostsNothing(double lateness)
    {
        Assert.Equal(NightLog.NeutralRamp, NightLog.Ramp(new[] { lateness }, 100, 0));
    }

    [Fact]
    public void RampIsNeutralWithNoHistory()
    {
        Assert.Equal(NightLog.NeutralRamp, NightLog.Ramp(new double[0], 100, 0));
    }

    [Theory]
    [InlineData(0, 150)]
    [InlineData(50, 120)]
    [InlineData(100, 90)]
    public void HarshnessRaisesTheCostOfALateNightOnly(int harshness, double rampMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(rampMinutes), NightLog.Ramp(new[] { 60.0, -60, 60, -60, 60, -60, 60, -60 }, harshness, 0));
    }

    [Theory]
    [InlineData("2026-11-29 00:00", 90)]
    [InlineData("2026-11-29 01:30", 0)]
    [InlineData("2026-11-29 03:00", 0)]
    public void ImprovementIsHowMuchLastNightBeatTheAverageBeforeIt(string lastNight, double minutes)
    {
        var log = NightLog.Parse(Enumerable.Range(21, 7).Select(day => $"2026-11-{day}=2026-11-{day + 1} 01:30,22:00,23:00,06:00")
            .Append("2026-11-28=" + lastNight + ",22:00,23:00,06:00"));
        Assert.Equal(minutes, log.Improvement(Night.AddDays(1)));
    }

    [Fact]
    public void NoImprovementWithoutARecordOnEitherSide()
    {
        var noLastNight = NightLog.Parse(new[] { "2026-11-27=2026-11-28 01:00,22:00,23:00,06:00" });
        var nothingBefore = NightLog.Parse(new[] { "2026-11-28=2026-11-28 23:00,22:00,23:00,06:00" });
        Assert.Equal(0, noLastNight.Improvement(Night.AddDays(1)));
        Assert.Equal(0, nothingBefore.Improvement(Night.AddDays(1)));
    }

    [Theory]
    [InlineData(180, 60, 90)]
    [InlineData(0, 30, 150)]
    [InlineData(-60, 120, 240)]
    public void ImprovementLengthensTheRampAboveTheFloor(double lateness, double improvement, double rampMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(rampMinutes), NightLog.Ramp(Week(lateness), 50, improvement));
    }

    [Fact]
    public void BrokenLinesAreSkipped()
    {
        var lines = new[] { "2026-11-27=2026-11-28 01:42,22:00,23:00,06:00", "junk", "2026-11-26=late,22:00,23:00,06:00", "2026-11-25=2026-11-26 01:00", "" };
        Assert.Equal(new[] { "2026-11-27=2026-11-28 01:42,22:00,23:00,06:00" }, NightLog.Parse(lines).ToLines());
    }

    [Fact]
    public void ClearForgetsEveryNight()
    {
        var log = NightLog.Parse(new[] { "2026-11-27=2026-11-28 01:42,22:00,23:00,06:00" });
        log.Clear();
        Assert.Empty(log.ToLines());
    }

    [Fact]
    public void APausedNightRoundTripsAndOldLinesAreNotPaused()
    {
        var lines = new[] { "2026-11-26=2026-11-26 23:10,22:00,23:00,06:00", "2026-11-27=2026-11-28 01:42,22:00,23:00,06:00,paused" };
        var log = NightLog.Parse(lines);
        Assert.Equal(lines, log.ToLines());
    }

    [Fact]
    public void AnUnknownFifthValueSkipsTheLine()
    {
        Assert.Empty(NightLog.Parse(new[] { "2026-11-27=2026-11-28 01:42,22:00,23:00,06:00,maybe" }).ToLines());
    }

    [Fact]
    public void MarkPausedCountsOncePerObservedNight()
    {
        var log = new NightLog();
        Assert.False(log.MarkPaused(Schedule(), Evening(23)));
        See(log, Evening(23));
        Assert.True(log.MarkPaused(Schedule(), Evening(23)));
        Assert.False(log.MarkPaused(Schedule(), Evening(23, 30)));
        Assert.True(Assert.Single(log.History(Night.AddDays(1))).Paused);
    }

    [Fact]
    public void ALaterInputKeepsThePause()
    {
        var log = new NightLog();
        See(log, Evening(23));
        log.MarkPaused(Schedule(), Evening(23));
        See(log, Evening(23, 40));
        Assert.Equal(new[] { "2026-11-28=2026-11-28 23:40,22:00,23:00,06:00,paused" }, log.ToLines());
    }

    [Fact]
    public void AKilledNightCountsUntilTheStopTime()
    {
        var log = new NightLog();
        Assert.False(log.MarkKilled(Night));
        See(log, Evening(23, 30));
        Assert.True(log.MarkKilled(Night));
        Assert.False(log.MarkKilled(Night));
        Assert.False(See(log, Morning(1)));
        Assert.Equal(420, LatenessOf(log));
        Assert.Equal(new[] { "2026-11-28=2026-11-29 06:00,22:00,23:00,06:00" }, log.ToLines());
    }

    [Fact]
    public void HistoryShowsWhichNightsWerePaused()
    {
        var log = NightLog.Parse(new[] { "2026-11-26=2026-11-26 23:10,22:00,23:00,06:00", "2026-11-27=2026-11-28 01:42,22:00,23:00,06:00,paused" });
        Assert.Equal(new[] { true, false }, log.History(Night).ConvertAll(night => night.Paused));
    }
}
