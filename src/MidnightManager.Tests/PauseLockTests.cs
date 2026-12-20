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
    [InlineData("", 0)]
    [InlineData("Go", 1)]
    [InlineData("Go t", 1)]
    [InlineData("Go  to ", 2)]
    [InlineData("Go tx bed", 1)]
    [InlineData("Go to bed now", 3)]
    [InlineData("Go to bed now. Extra", 4)]
    public void MatchedWordsCountsOnlyWholeWords(string typed, int expected)
    {
        Assert.Equal(expected, PauseLock.MatchedWords("Go to bed now.", typed));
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
    [InlineData(0, "0 words")]
    [InlineData(1, "1 word")]
    [InlineData(2, "2 words")]
    public void OneWordIsSingular(int count, string expected)
    {
        Assert.Equal(expected, PauseLock.WordsText(count));
    }
}
