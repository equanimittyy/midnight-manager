using MidnightManager.Core;
using Xunit;

public class CoverPenaltyTests
{
    [Theory]
    [InlineData(-60, 10)]
    [InlineData(0, 10)]
    [InlineData(30, 10)]
    [InlineData(31, 9)]
    [InlineData(120, 6)]
    [InlineData(150, 5)]
    [InlineData(400, 5)]
    public void HabitGivesTenToFiveFreeCovers(double meanLateness, int expected)
    {
        Assert.Equal(expected, CoverPenalty.FreeCovers(new[] { meanLateness }, 0));
    }

    [Fact]
    public void NoHistoryGivesTenFreeCovers()
    {
        Assert.Equal(10, CoverPenalty.FreeCovers(new double[0], 0));
    }

    [Fact]
    public void EachThreeOnTimeNightsAddAFreeCover()
    {
        Assert.Equal(12, CoverPenalty.FreeCovers(new[] { 10.0, -20, 30, 0, 25, 5 }, 0));
        Assert.Equal(9, CoverPenalty.FreeCovers(new[] { 200.0, 200, 10, 10, 10 }, 0));
    }

    [Fact]
    public void ImprovementAddsAFreeCoverPerThirtyMinutesAboveTheFloor()
    {
        Assert.Equal(7, CoverPenalty.FreeCovers(new[] { 300.0 }, 60));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(6, 0)]
    [InlineData(7, 120)]
    [InlineData(8, 170)]
    [InlineData(11, 320)]
    public void FreeCoversThenTheHabitBaseAndFiftyMorePerCover(int cover, int expected)
    {
        Assert.Equal(expected, CoverPenalty.Count(cover, new[] { 90.0, 150.0 }, 0));
    }

    [Fact]
    public void ImprovementLowersTheBase()
    {
        Assert.Equal(90, CoverPenalty.Count(8, new[] { 150.0 }, 60));
    }

    [Fact]
    public void BaseIsAtLeastFiftyWords()
    {
        Assert.Equal(50, CoverPenalty.Count(11, new double[0], 0));
        Assert.Equal(50, CoverPenalty.Count(11, new[] { -60.0, 20.0 }, 0));
        Assert.Equal(50, CoverPenalty.Count(10, new[] { 60.0 }, 45));
    }

    [Fact]
    public void PenaltyStopsAtTheCap()
    {
        Assert.Equal(PauseLock.MaxWords, CoverPenalty.Count(200, new[] { 300.0 }, 0));
    }
}
