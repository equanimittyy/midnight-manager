using System;
using MidnightManager.Core;
using Xunit;

public class NaggingTests
{
    static readonly DateTime Night = new DateTime(2026, 11, 28);

    static NagScheduler Scheduler() => new NagScheduler { BedtimeMinute = 23 * 60, StopMinute = 6 * 60, RampLength = TimeSpan.FromHours(3) };

    [Theory]
    [InlineData(23, 0, NagTier.Gentle)]
    [InlineData(23, 59, NagTier.Gentle)]
    [InlineData(0, 0, NagTier.Firm)]
    [InlineData(1, 0, NagTier.Harsh)]
    [InlineData(1, 59, NagTier.Harsh)]
    [InlineData(2, 0, NagTier.Relentless)]
    [InlineData(5, 30, NagTier.Relentless)]
    public void TierClimbsWithTheClock(int hour, int minute, NagTier expected)
    {
        var day = hour < 12 ? Night.AddDays(1) : Night;
        Assert.Equal(expected, Scheduler().Poll(day.AddHours(hour).AddMinutes(minute)));
    }

    [Fact]
    public void IntervalShrinksFromSlowestToFastest()
    {
        Assert.Equal(NagLadder.SlowestInterval, NagLadder.IntervalAt(0));
        Assert.Equal(NagLadder.FastestInterval.TotalSeconds, NagLadder.IntervalAt(1).TotalSeconds, 6);
        for (double t = 0; t < 1; t += 0.05)
            Assert.True(NagLadder.IntervalAt(t + 0.05) < NagLadder.IntervalAt(t));
    }

    [Fact]
    public void NoNagOutsideTheWindow()
    {
        var scheduler = Scheduler();
        Assert.Null(scheduler.Poll(Night.AddHours(22).AddMinutes(59)));
        Assert.Null(scheduler.Poll(Night.AddDays(1).AddHours(6)));
        Assert.Null(scheduler.Poll(Night.AddHours(15)));
    }

    [Fact]
    public void FirstNagComesAtBedtimeThenWaitsForTheInterval()
    {
        var scheduler = Scheduler();
        var bedtime = Night.AddHours(23);
        Assert.Equal(NagTier.Gentle, scheduler.Poll(bedtime));
        Assert.Null(scheduler.Poll(bedtime.AddMinutes(1)));

        var next = scheduler.NextNag.Value;
        Assert.Equal(bedtime + NagLadder.SlowestInterval, next);
        Assert.Null(scheduler.Poll(next.AddSeconds(-1)));
        Assert.Equal(NagTier.Gentle, scheduler.Poll(next));
    }

    [Fact]
    public void NagsComeFasterLaterInTheNight()
    {
        var scheduler = Scheduler();
        var start = Night.AddHours(23);
        var nags = new System.Collections.Generic.List<DateTime>();
        for (var t = start; t < start.AddHours(7); t = t.AddSeconds(10))
            if (scheduler.Poll(t) != null) nags.Add(t);

        int firstHour = nags.FindAll(t => t < start.AddHours(1)).Count;
        int lastHour = nags.FindAll(t => t >= start.AddHours(6)).Count;
        Assert.InRange(firstHour, 2, 4);
        Assert.InRange(lastHour, 19, 21);
    }

    [Fact]
    public void ClockMovingBackDoesNotSilenceNags()
    {
        var scheduler = Scheduler();
        var late = Night.AddDays(1).AddHours(2).AddMinutes(30);
        Assert.NotNull(scheduler.Poll(late));
        Assert.NotNull(scheduler.Poll(late.AddHours(-1)));
    }

    [Fact]
    public void LeavingTheWindowStartsTheNextNightFresh()
    {
        var scheduler = Scheduler();
        Assert.NotNull(scheduler.Poll(Night.AddDays(1).AddHours(5).AddMinutes(59)));
        Assert.Null(scheduler.Poll(Night.AddDays(1).AddHours(6)));
        Assert.Equal(NagTier.Gentle, scheduler.Poll(Night.AddDays(1).AddHours(23)));
    }

    [Fact]
    public void LaterTiersStartAtThirdsOfTheRamp()
    {
        Assert.Equal(NagTier.Firm, NagLadder.TierAt(NagLadder.TierStart(NagTier.Firm)));
        Assert.Equal(NagTier.Harsh, NagLadder.TierAt(NagLadder.TierStart(NagTier.Harsh)));
        Assert.Equal(NagTier.Relentless, NagLadder.TierAt(NagLadder.TierStart(NagTier.Relentless)));
    }

    [Fact]
    public void MessagesExistForEveryTierAndShowTheTime()
    {
        var random = new Random(1);
        foreach (NagTier tier in Enum.GetValues(typeof(NagTier)))
        {
            Assert.False(string.IsNullOrWhiteSpace(NagMessages.Title(tier, random)));
            bool sawTime = false;
            for (int i = 0; i < 50; i++)
                sawTime |= NagMessages.Body(tier, random, "02:14").Contains("02:14");
            Assert.True(sawTime);
        }
    }
}
