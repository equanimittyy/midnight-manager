using System;
using MidnightManager.Core;
using Xunit;

public class NightLogTests
{
    const int Start = 22 * 60, Bedtime = 23 * 60, Stop = 6 * 60;
    static readonly DateTime Night = new DateTime(2026, 11, 28);
    static readonly DateTime NightStart = Night.AddHours(22);

    static DateTime Evening(int hour, int minute = 0) => Night.AddHours(hour).AddMinutes(minute);
    static DateTime Morning(int hour, int minute = 0) => Night.AddDays(1).AddHours(hour).AddMinutes(minute);

    static double LatenessOf(NightLog log) => Assert.Single(log.Lateness(Night.AddDays(1), Start, Bedtime, Stop));

    [Fact]
    public void KeepsTheLatestInputOfTheNight()
    {
        var log = new NightLog();
        Assert.True(log.Observe(NightStart, Evening(22, 30)));
        Assert.True(log.Observe(NightStart, Evening(23, 10)));
        Assert.False(log.Observe(NightStart, Evening(23, 5)));
        Assert.Equal(10, LatenessOf(log));
    }

    [Fact]
    public void InputAfterASleepGapDoesNotCount()
    {
        var log = new NightLog();
        log.Observe(NightStart, Morning(1));
        Assert.False(log.Observe(NightStart, Morning(5)));
        Assert.Equal(120, LatenessOf(log));
    }

    [Fact]
    public void ABreakBeforeTheStartTimeIsNotSleep()
    {
        var log = new NightLog();
        log.Observe(NightStart, Evening(20));
        Assert.True(log.Observe(NightStart, Evening(23, 30)));
        Assert.True(log.Observe(NightStart, Morning(2)));
        Assert.Equal(180, LatenessOf(log));
    }

    [Fact]
    public void LatenessStaysInsideTheWindow()
    {
        var log = NightLog.Parse(new[] { "2026-11-26=2026-11-26 20:00", "2026-11-27=2026-11-28 07:30" });
        Assert.Equal(new[] { -60.0, 420.0 }, log.Lateness(Night, Start, Bedtime, Stop));
    }

    [Fact]
    public void OnlyTheTwoWeeksBeforeTonightCount()
    {
        var log = NightLog.Parse(new[] { "2026-11-13=2026-11-13 23:00", "2026-11-14=2026-11-14 23:30", "2026-11-28=2026-11-29 02:00" });
        Assert.Equal(new[] { 30.0 }, log.Lateness(Night, Start, Bedtime, Stop));
    }

    [Fact]
    public void ANewNightDropsNightsOutsideTheMemory()
    {
        var log = NightLog.Parse(new[] { "2026-11-13=2026-11-13 23:00", "2026-11-14=2026-11-14 23:30" });
        log.Observe(NightStart, Evening(23).AddSeconds(42));
        Assert.Equal(new[] { "2026-11-14=2026-11-14 23:30", "2026-11-28=2026-11-28 23:00" }, log.ToLines());
    }

    [Theory]
    [InlineData(0, 120)]
    [InlineData(30, 90)]
    [InlineData(90, 30)]
    [InlineData(150, 30)]
    [InlineData(-60, 180)]
    [InlineData(-300, 240)]
    public void RampShrinksWithLateNightsAndStaysInBounds(double lateness, double rampMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(rampMinutes), NightLog.Ramp(new[] { lateness }, 50));
    }

    [Fact]
    public void RampIsNeutralWithNoHistory()
    {
        Assert.Equal(NightLog.NeutralRamp, NightLog.Ramp(new double[0], 100));
    }

    [Theory]
    [InlineData(0, 150)]
    [InlineData(50, 120)]
    [InlineData(100, 90)]
    public void HarshnessRaisesTheCostOfALateNightOnly(int harshness, double rampMinutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(rampMinutes), NightLog.Ramp(new[] { 60.0, -60.0 }, harshness));
    }

    [Fact]
    public void BrokenLinesAreSkipped()
    {
        var lines = new[] { "2026-11-27=2026-11-28 01:42", "junk", "2026-11-26=late", "" };
        Assert.Equal(new[] { "2026-11-27=2026-11-28 01:42" }, NightLog.Parse(lines).ToLines());
    }

    [Fact]
    public void ClearForgetsEveryNight()
    {
        var log = NightLog.Parse(new[] { "2026-11-27=2026-11-28 01:42" });
        log.Clear();
        Assert.Empty(log.ToLines());
    }
}
