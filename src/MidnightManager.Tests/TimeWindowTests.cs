using System;
using MidnightManager.Core;
using Xunit;

public class TimeWindowTests
{
    static TimeSpan At(int hour, int minute = 0) => new TimeSpan(hour, minute, 0);

    [Theory]
    [InlineData(9, 0, true)]
    [InlineData(16, 59, true)]
    [InlineData(17, 0, false)]
    [InlineData(8, 59, false)]
    public void SameDayWindow(int hour, int minute, bool expected)
    {
        Assert.Equal(expected, TimeWindow.Contains(9 * 60, 17 * 60, At(hour, minute)));
    }

    [Theory]
    [InlineData(22, 0, true)]
    [InlineData(23, 59, true)]
    [InlineData(0, 0, true)]
    [InlineData(6, 59, true)]
    [InlineData(7, 0, false)]
    [InlineData(12, 0, false)]
    [InlineData(21, 59, false)]
    public void WindowWrapsPastMidnight(int hour, int minute, bool expected)
    {
        Assert.Equal(expected, TimeWindow.Contains(22 * 60, 7 * 60, At(hour, minute)));
    }

    [Fact]
    public void EqualStartAndEndCoverTheWholeDay()
    {
        for (int hour = 0; hour < 24; hour++)
            Assert.True(TimeWindow.Contains(8 * 60, 8 * 60, At(hour)));
    }

    [Fact]
    public void ElapsedWrapsPastMidnight()
    {
        Assert.Equal(TimeSpan.FromMinutes(150), TimeWindow.Elapsed(23 * 60, At(1, 30)));
    }

    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(23 * 60 + 5, "23:05")]
    [InlineData(TimeWindow.MinutesPerDay + 30, "00:30")]
    public void FormatsAsTwentyFourHourClock(int minute, string expected)
    {
        Assert.Equal(expected, TimeWindow.Format(minute));
    }
}
