using System;
using MidnightManager.Core;
using Xunit;

public class NaggingTests
{
    static readonly DateTime Night = new DateTime(2026, 11, 28);

    static NagScheduler Scheduler(double rampHours = 2) =>
        new NagScheduler { StartMinute = 22 * 60, BedtimeMinute = 23 * 60, StopMinute = 6 * 60, RampLength = TimeSpan.FromHours(rampHours) };

    static DateTime At(int hour, int minute = 0) => (hour < 12 ? Night.AddDays(1) : Night).AddHours(hour).AddMinutes(minute);

    [Theory]
    [InlineData(22, 0, NagTier.Gentle)]
    [InlineData(22, 59, NagTier.Gentle)]
    [InlineData(23, 0, NagTier.Firm)]
    [InlineData(23, 59, NagTier.Firm)]
    [InlineData(0, 0, NagTier.Harsh)]
    [InlineData(0, 59, NagTier.Harsh)]
    [InlineData(1, 0, NagTier.Relentless)]
    [InlineData(5, 30, NagTier.Relentless)]
    public void TierClimbsWithTheClock(int hour, int minute, NagTier expected)
    {
        Assert.Equal(expected, Scheduler().Poll(At(hour, minute)));
    }

    [Fact]
    public void ShorterRampBringsFullForceSooner()
    {
        Assert.Equal(NagTier.Harsh, Scheduler(0.5).Poll(At(23, 15)));
        Assert.Equal(NagTier.Relentless, Scheduler(0.5).Poll(At(23, 30)));
    }

    [Fact]
    public void NoGentlePhaseWhenTheStartIsTheIdealBedtime()
    {
        var scheduler = Scheduler();
        scheduler.StartMinute = 23 * 60;
        Assert.Null(scheduler.Poll(At(22, 30)));
        Assert.Equal(NagTier.Firm, scheduler.Poll(At(23)));
    }

    [Fact]
    public void TiersStartAtTheIdealBedtimeAndThroughTheRamp()
    {
        var scheduler = Scheduler();
        Assert.Equal(TimeSpan.Zero, scheduler.TierOffset(NagTier.Gentle));
        Assert.Equal(TimeSpan.FromHours(1), scheduler.TierOffset(NagTier.Firm));
        Assert.Equal(TimeSpan.FromHours(2), scheduler.TierOffset(NagTier.Harsh));
        Assert.Equal(TimeSpan.FromHours(3), scheduler.TierOffset(NagTier.Relentless));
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
        Assert.Null(scheduler.Poll(At(21, 59)));
        Assert.Null(scheduler.Poll(At(6)));
        Assert.Null(scheduler.Poll(At(15)));
    }

    [Fact]
    public void FirstNagComesAtTheStartTimeThenWaitsForTheInterval()
    {
        var scheduler = Scheduler();
        var start = At(22);
        Assert.Equal(NagTier.Gentle, scheduler.Poll(start));
        Assert.Null(scheduler.Poll(start.AddMinutes(1)));

        var next = scheduler.NextNag.Value;
        Assert.Equal(start + NagLadder.SlowestInterval, next);
        Assert.Null(scheduler.Poll(next.AddSeconds(-1)));
        Assert.Equal(NagTier.Gentle, scheduler.Poll(next));
    }

    [Fact]
    public void NagsComeFasterLaterInTheNight()
    {
        var scheduler = Scheduler();
        var start = At(22);
        var nags = new System.Collections.Generic.List<DateTime>();
        for (var t = start; t < start.AddHours(8); t = t.AddSeconds(10))
            if (scheduler.Poll(t) != null) nags.Add(t);

        int firstHour = nags.FindAll(t => t < start.AddHours(1)).Count;
        int lastHour = nags.FindAll(t => t >= start.AddHours(7)).Count;
        Assert.InRange(firstHour, 2, 4);
        Assert.InRange(lastHour, 19, 21);
    }

    [Fact]
    public void ClockMovingBackDoesNotSilenceNags()
    {
        var scheduler = Scheduler();
        var late = At(2, 30);
        Assert.NotNull(scheduler.Poll(late));
        Assert.NotNull(scheduler.Poll(late.AddHours(-1)));
    }

    [Fact]
    public void LeavingTheWindowStartsTheNextNightFresh()
    {
        var scheduler = Scheduler();
        Assert.NotNull(scheduler.Poll(At(5, 59)));
        Assert.Null(scheduler.Poll(At(6)));
        Assert.Equal(NagTier.Gentle, scheduler.Poll(At(22).AddDays(1)));
    }

    [Fact]
    public void NightOfIsTheDateOfTheRunningOrNextWindow()
    {
        var scheduler = Scheduler();
        Assert.Equal(Night, scheduler.NightOf(At(21, 59)));
        Assert.Equal(Night, scheduler.NightOf(At(22)));
        Assert.Equal(Night, scheduler.NightOf(At(1)));
        Assert.Equal(Night.AddDays(1), scheduler.NightOf(At(15).AddDays(1)));
    }

    [Fact]
    public void StartOfNightIsTheLatestStartTime()
    {
        Assert.Equal(Night.AddHours(22), Scheduler().StartOfNight(At(1, 30)));
    }

    [Fact]
    public void EachTierStartsAtItsOwnIntensity()
    {
        Assert.Equal(NagTier.Firm, NagLadder.TierAt(NagLadder.TierStart(NagTier.Firm)));
        Assert.Equal(NagTier.Harsh, NagLadder.TierAt(NagLadder.TierStart(NagTier.Harsh)));
        Assert.Equal(NagTier.Relentless, NagLadder.TierAt(NagLadder.TierStart(NagTier.Relentless)));
    }

    [Fact]
    public void EveryAlertInEveryTierHasATitleAndAMessageThatShowsTheTime()
    {
        const int alerts = 4;
        foreach (NagTier tier in Enum.GetValues(typeof(NagTier)))
            for (int alert = 0; alert < alerts; alert++)
            {
                Assert.False(string.IsNullOrWhiteSpace(NagMessages.Title(tier, alert)));
                Assert.Contains("{time}", NagMessages.Body(tier, alert));
            }
    }
}
