using MidnightManager.Core;
using Xunit;

public class SteppingTests
{
    [Theory]
    [InlineData(73, 50, 1, 100)]
    [InlineData(73, 50, -1, 50)]
    [InlineData(50, 50, 1, 100)]
    [InlineData(50, 50, -1, 0)]
    [InlineData(10, 50, -1, 0)]
    [InlineData(1410, 30, 1, 1440)]
    [InlineData(0, 30, -1, -30)]
    public void SnapsToTheNextMultiple(int value, int step, int direction, int expected)
    {
        Assert.Equal(expected, Stepping.Snap(value, step, direction));
    }

    static readonly int[] Stops = { 0, 10, 20, 30, 50, 100 };

    [Theory]
    [InlineData(0, 1, 10)]
    [InlineData(10, 1, 20)]
    [InlineData(30, 1, 50)]
    [InlineData(25, 1, 30)]
    [InlineData(25, -1, 20)]
    [InlineData(50, -1, 30)]
    [InlineData(70, -1, 50)]
    [InlineData(100, 1, 100)]
    [InlineData(0, -1, 0)]
    public void MovesBetweenStops(int value, int direction, int expected)
    {
        Assert.Equal(expected, Stepping.ToStop(value, Stops, direction));
    }

    [Theory]
    [InlineData("2.5", 25)]
    [InlineData("2,5", 25)]
    [InlineData(" 2.5 sec ", 25)]
    [InlineData("2.5s", 25)]
    [InlineData("3", 30)]
    [InlineData("2.56", 26)]
    [InlineData("0.05", 1)]
    [InlineData("1e9", 10000000)]
    public void ReadsTypedSeconds(string text, int expected)
    {
        Assert.Equal(expected, Stepping.ParseTenths(text));
    }

    [Theory]
    [InlineData("15", 15)]
    [InlineData(" 15 min ", 15)]
    [InlineData("15m", 15)]
    [InlineData("2.5", 3)]
    public void ReadsTypedMinutes(string text, int expected)
    {
        Assert.Equal(expected, Stepping.ParseMinutes(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void RejectsTextThatIsNotANumber(string text)
    {
        Assert.Null(Stepping.ParseTenths(text));
    }
}
