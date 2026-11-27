using System.Linq;
using MidnightManager.Core;
using Xunit;

public class SettingsTests
{
    [Fact]
    public void RoundTripsEveryField()
    {
        var original = new Settings { Device = "USB Mic", Threshold = 42, Notification = true, NagFrom = 22 * 60 + 30, NagSound = false };
        var copy = Settings.Parse(original.ToLines());
        Assert.Equal(original.ToLines(), copy.ToLines());
    }

    [Fact]
    public void MissingFileGivesDefaults()
    {
        Assert.Equal(new Settings().ToLines(), Settings.Parse(new string[0]).ToLines());
    }

    [Fact]
    public void BrokenAndUnknownLinesAreIgnored()
    {
        var settings = Settings.Parse(new[] { "Threshold=loud", "Nag=maybe", "Bogus=1", "no equals sign", "=5", "Volume = 80 " });
        Assert.Equal(new Settings().Threshold, settings.Threshold);
        Assert.True(settings.Nag);
        Assert.Equal(80, settings.Volume);
    }

    [Fact]
    public void OutOfRangeValuesAreClamped()
    {
        var settings = Settings.Parse(new[] { "Threshold=500", "AlertPauseSeconds=1", "NagFrom=9999", "SoundId=-3", "NagRampMinutes=0" });
        Assert.Equal(100, settings.Threshold);
        Assert.Equal(5, settings.AlertPauseSeconds);
        Assert.Equal(TimeWindow.MinutesPerDay - 1, settings.NagFrom);
        Assert.Equal(0, settings.SoundId);
        Assert.Equal(30, settings.NagRampMinutes);
    }

    [Fact]
    public void DeviceNameKeepsEqualsSigns()
    {
        Assert.Equal("Mic (A=B)", Settings.Parse(new[] { "Device=Mic (A=B)" }).Device);
    }
}
