using MidnightManager.Core;
using Xunit;

public class CoverPenaltyTests
{
    [Theory]
    [InlineData(-60, 10)]
    [InlineData(0, 10)]
    [InlineData(29, 10)]
    [InlineData(30, 9)]
    [InlineData(120, 6)]
    [InlineData(150, 5)]
    [InlineData(400, 5)]
    public void FreeCoversDropFromTenToFiveWithTheHabit(double meanLateness, int expected)
    {
        Assert.Equal(expected, CoverPenalty.FreeCovers(new[] { meanLateness }));
    }

    [Fact]
    public void NoHistoryGivesTheMostFreeCovers()
    {
        Assert.Equal(10, CoverPenalty.FreeCovers(new double[0]));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(6, 0)]
    [InlineData(7, 120)]
    [InlineData(8, 170)]
    [InlineData(11, 320)]
    public void FreeCoversThenTheHabitBaseAndFiftyMorePerCover(int cover, int expected)
    {
        Assert.Equal(expected, CoverPenalty.Count(cover, new[] { 90.0, 150.0 }));
    }

    [Fact]
    public void BaseIsAtLeastFiftyWords()
    {
        Assert.Equal(50, CoverPenalty.Count(11, new double[0]));
        Assert.Equal(50, CoverPenalty.Count(11, new[] { -60.0, 20.0 }));
    }

    [Fact]
    public void PenaltyStopsAtTheCap()
    {
        Assert.Equal(PauseLock.MaxWords, CoverPenalty.Count(200, new[] { 300.0 }));
    }
}
