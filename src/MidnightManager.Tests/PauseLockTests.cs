using System;
using System.Linq;
using MidnightManager.Core;
using Xunit;

public class PauseLockTests
{
    [Fact]
    public void WhiteSpaceRunsCountAsOneSpace()
    {
        Assert.True(PauseLock.Matches("Go to  bed\nnow.", " Go\tto bed now. "));
    }

    [Theory]
    [InlineData("go to bed now.")]
    [InlineData("Go to bed now")]
    [InlineData("Go to bed now. Please.")]
    public void EveryOtherDifferenceFails(string typed)
    {
        Assert.False(PauseLock.Matches("Go to bed now.", typed));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("Go to", 5)]
    [InlineData("Go  to ", 5)]
    [InlineData("Go tx bed", 4)]
    [InlineData("Go to bed now. Extra", 14)]
    public void MatchedCountsTheCorrectStart(string typed, int expected)
    {
        Assert.Equal(expected, PauseLock.Matched("Go to bed now.", typed));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public void EmptyTextMeansTheBuiltInText(string custom)
    {
        Assert.Equal(PauseLock.DefaultText, PauseLock.TextOf(custom));
    }

    [Fact]
    public void CustomTextLosesItsLineBreaks()
    {
        Assert.Equal("One line. Two line.", PauseLock.TextOf("One line.\r\nTwo line."));
    }

    [Theory]
    [InlineData(100, 0, 0)]
    [InlineData(100, 3, 150)]
    [InlineData(100, 8, 400)]
    [InlineData(100, 30, 400)]
    [InlineData(600, 5, 0)]
    public void PenaltyAddsFiftyWordsPerPauseUpToTheCap(int textWords, int pausedNights, int expected)
    {
        Assert.Equal(expected, PauseLock.PenaltyCount(string.Join(" ", Enumerable.Repeat("word", textWords)), pausedNights));
    }

    [Fact]
    public void WithPenaltyAppendsTheRandomWordsAfterTheText()
    {
        string text = PauseLock.WithPenalty("Go to  bed.", 2, new Random(7));
        Assert.StartsWith("Go to bed. ", text);
        Assert.Equal(3 + 2 * PauseLock.PenaltyPerPause, PauseLock.WordCount(text));
    }

    [Fact]
    public void NoPauseMeansNoPenalty()
    {
        Assert.Equal("Go to bed.", PauseLock.WithPenalty("Go to bed.", 0, new Random(7)));
    }
}
