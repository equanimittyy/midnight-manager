using System;
using System.Linq;
using MidnightManager.Core;
using Xunit;

public class CoverPenaltyTests
{
    static readonly DateTime Night = new DateTime(2026, 11, 28);
    static readonly double[] NoNights = new double[0];
    static readonly bool[] RelentlessCovers = { false, false, false, true };

    static double[] Week(double lateness) => Enumerable.Repeat(lateness, NightLog.TrustedNights).ToArray();

    static NagScheduler ScheduleOfATwoHourHabit() => new NagScheduler { RampLength = TimeSpan.FromMinutes(30) };

    [Theory]
    [InlineData(31, 9)]
    [InlineData(60, 8)]
    [InlineData(120, 6)]
    [InlineData(150, 5)]
    [InlineData(400, 5)]
    public void HabitGivesTenToFiveFreeCovers(double lateness, int expected)
    {
        Assert.Equal(expected, CoverPenalty.FreeCovers(Week(lateness), 0));
    }

    [Fact]
    public void NoHistoryGivesTenFreeCovers()
    {
        Assert.Equal(10, CoverPenalty.FreeCovers(NoNights, 0));
    }

    [Fact]
    public void OneLateNightWithNoHistoryIsNotALateHabit()
    {
        Assert.Equal(10, CoverPenalty.FreeCovers(new[] { 180.0 }, 0));
    }

    [Fact]
    public void EachThreeOnTimeNightsAddAFreeCover()
    {
        Assert.Equal(12, CoverPenalty.FreeCovers(new[] { 10.0, -20, 30, 0, 25, 5 }, 0));
        Assert.Equal(8, CoverPenalty.FreeCovers(new[] { 200.0, 200, 200, 200, 10, 10, 10 }, 0));
    }

    [Fact]
    public void ImprovementAddsAFreeCoverPerThirtyMinutesAboveTheFloor()
    {
        Assert.Equal(7, CoverPenalty.FreeCovers(Week(300), 60));
    }

    [Fact]
    public void FreeCoversCostNothing()
    {
        Assert.Equal(0, CoverPenalty.Count(10, NoNights, 0, 120, 3));
    }

    [Theory]
    [InlineData(60, 3, 6)]
    [InlineData(120, 3, 12)]
    [InlineData(120, 10, 40)]
    public void APaidCoverBillsItsGapAtTheSpeedOfTheClock(double minutesLate, int gap, int expected)
    {
        Assert.Equal(expected, CoverPenalty.Count(11, NoNights, 0, minutesLate, gap));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(-30)]
    public void SpeedIsAtLeastOneWordAMinute(double minutesLate)
    {
        Assert.Equal(3, CoverPenalty.Count(11, NoNights, 0, minutesLate, 3));
    }

    [Theory]
    [InlineData(180)]
    [InlineData(300)]
    public void SpeedStopsAtFourWordsAMinute(double minutesLate)
    {
        Assert.Equal(12, CoverPenalty.Count(11, NoNights, 0, minutesLate, 3));
    }

    [Fact]
    public void ALateHabitSetsTheStartingSpeedAndTheClockTakesOver()
    {
        Assert.Equal(6, CoverPenalty.Count(9, Week(60), 0, 30, 3));
        Assert.Equal(9, CoverPenalty.Count(9, Week(60), 0, 90, 3));
    }

    [Fact]
    public void ImprovementLowersTheStartingSpeed()
    {
        Assert.Equal(9, CoverPenalty.Count(8, Week(150), 60, 30, 3));
    }

    [Fact]
    public void PenaltyStopsAtTheCap()
    {
        Assert.Equal(PauseLock.MaxWords, CoverPenalty.Count(11, NoNights, 0, 480, 1000));
    }

    [Fact]
    public void APausePrepaysThePaidCoversUntilTheUsualBedtime()
    {
        Assert.Equal(20 * 12, CoverPenalty.Prepay(ScheduleOfATwoHourHabit(), RelentlessCovers, 6, Week(120), 0, Night.AddHours(22)));
    }

    [Fact]
    public void APauseDoesNotPrepayTheFreeCoversLeft()
    {
        Assert.Equal(14 * 12, CoverPenalty.Prepay(ScheduleOfATwoHourHabit(), RelentlessCovers, 0, Week(120), 0, Night.AddHours(22)));
    }

    [Fact]
    public void APauseAtTheUsualBedtimePrepaysNothing()
    {
        Assert.Equal(0, CoverPenalty.Prepay(ScheduleOfATwoHourHabit(), RelentlessCovers, 6, Week(120), 0, Night.AddHours(23)));
    }

    [Fact]
    public void APausePrepaysNothingWhenNoTierShowsTheCover()
    {
        Assert.Equal(0, CoverPenalty.Prepay(ScheduleOfATwoHourHabit(), new bool[4], 6, Week(120), 0, Night.AddHours(22)));
    }
}
