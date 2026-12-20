using System;
using MidnightManager.Core;
using Xunit;

public class SleepDeadlineTests
{
    static readonly DateTime Night = new DateTime(2026, 12, 21);
    static readonly DateTime Eleven = Night.AddHours(23);

    [Fact]
    public void ANewNightOffersExtraTimeTwiceAndHasNoSleepTime()
    {
        var deadline = new SleepDeadline(Night);
        Assert.Equal(2, deadline.OffersLeft);
        Assert.Null(deadline.SleepAt);
        Assert.False(deadline.InExtraTime(Eleven));
    }

    [Fact]
    public void ExtraTimeRunsUntilTheSleepTime()
    {
        var deadline = new SleepDeadline(Night);
        deadline.Take(Eleven, 30);
        Assert.Equal(Eleven.AddMinutes(30), deadline.SleepAt);
        Assert.True(deadline.InExtraTime(Eleven.AddMinutes(29)));
        Assert.False(deadline.InExtraTime(Eleven.AddMinutes(30)));
        Assert.Equal(1, deadline.OffersLeft);
    }

    [Fact]
    public void TheSecondExtraTimeIsTheLast()
    {
        var deadline = new SleepDeadline(Night);
        deadline.Take(Eleven, 30);
        deadline.Take(Eleven.AddMinutes(30), 15);
        Assert.Equal(Eleven.AddMinutes(45), deadline.SleepAt);
        Assert.Equal(0, deadline.OffersLeft);
    }

    [Fact]
    public void TheStoredLineKeepsTheNightTheSleepTimeAndTheOffersTaken()
    {
        var deadline = new SleepDeadline(Night.AddHours(22));
        deadline.Take(Eleven.AddSeconds(37), 30);
        Assert.Equal("2026-12-21=2026-12-21 23:30:37,1", deadline.ToLine());

        var read = SleepDeadline.Parse(deadline.ToLine());
        Assert.Equal(Night, read.Night);
        Assert.Equal(deadline.SleepAt, read.SleepAt);
        Assert.Equal(1, read.OffersLeft);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-12-21")]
    [InlineData("2026-12-21=2026-12-21 23:30:37")]
    [InlineData("2026-12-21=late,1")]
    [InlineData("2026-12-21=2026-12-21 23:30:37,0")]
    [InlineData("2026-12-21=2026-12-21 23:30:37,3")]
    public void ALineThatDoesNotParseGivesNothing(string line)
    {
        Assert.Null(SleepDeadline.Parse(line));
    }
}
