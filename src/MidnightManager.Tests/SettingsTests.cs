using System.Linq;
using MidnightManager.Core;
using Xunit;

public class SettingsTests
{
    [Fact]
    public void RoundTripsEveryField()
    {
        var original = new Settings { Device = "USB Mic", Threshold = 42, Notification = true, NagFrom = 22 * 60 + 30 };
        original.NagFullScreens[2] = true;
        original.NagSounds[0] = 5;
        original.NagVolumes[3] = 12;
        original.NagSounds[1] = Settings.CustomSound;
        original.NagSoundFiles[1] = @"C:\Sounds\bed, now.mp3";
        original.AddCustomSound(@"C:\Sounds\bed, now.mp3");
        original.AddCustomSound(@"D:\wake.wav");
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
        Assert.False(settings.Nag);
        Assert.Equal(80, settings.Volume);
    }

    [Fact]
    public void OutOfRangeValuesAreClamped()
    {
        var settings = Settings.Parse(new[] { "Threshold=500", "AlertPauseSeconds=-5", "NagFrom=9999", "SoundId=-3", "NagHarshness=150", "NagAutoStartAt=-1" });
        Assert.Equal(100, settings.Threshold);
        Assert.Equal(0, settings.AlertPauseSeconds);
        Assert.Equal(TimeWindow.MinutesPerDay - 1, settings.NagFrom);
        Assert.Equal(0, settings.SoundId);
        Assert.Equal(100, settings.NagHarshness);
        Assert.Equal(0, settings.NagAutoStartAt);
    }

    [Fact]
    public void TierIntervalsAreAtLeastOneMinute()
    {
        Assert.Equal(new[] { 1, 15, 6, TimeWindow.MinutesPerDay }, Settings.Parse(new[] { "NagIntervals=0,15,6,5000" }).NagIntervals);
    }

    [Theory]
    [InlineData(23 * 60, 23 * 60)]
    [InlineData(19 * 60, 20 * 60)]
    [InlineData(6 * 60, 20 * 60)]
    public void IdealBedtimeStaysInsideTheNagWindow(int bedtime, int expected)
    {
        Assert.Equal(expected, Settings.Parse(new[] { "NagBedtime=" + bedtime }).NagBedtime);
    }

    [Fact]
    public void TierListsAreReadableAndCoverEveryTier()
    {
        var lines = new Settings().ToLines().ToList();
        Assert.Contains("NagNotifications=True,False,False,False", lines);
        Assert.Contains("NagBanners=False,True,True,False", lines);
        Assert.Contains("NagFullScreens=False,False,False,True", lines);
        Assert.Equal(System.Enum.GetValues(typeof(NagTier)).Length, new Settings().NagVolumes.Length);
    }

    [Theory]
    [InlineData("NagVolumes=10,20,30")]
    [InlineData("NagVolumes=10,20,30,40,50")]
    [InlineData("NagVolumes=10,loud,30,40")]
    [InlineData("NagBanners=True,True,maybe,True")]
    public void TierListWithWrongLengthOrBadValueKeepsDefaults(string line)
    {
        Assert.Equal(new Settings().ToLines(), Settings.Parse(new[] { line }).ToLines());
    }

    [Fact]
    public void TierValuesAreClamped()
    {
        var settings = Settings.Parse(new[] { "NagSounds=-5,2,99,0", "NagSoundFiles=,,a.mp3,", "NagVolumes=200,-1,50,50" });
        Assert.Equal(new[] { Settings.NoSound, 2, Settings.CustomSound, 0 }, settings.NagSounds);
        Assert.Equal(new[] { 100, 0, 50, 50 }, settings.NagVolumes);
    }

    [Fact]
    public void CoverOpacitiesStayInTheirRanges()
    {
        var settings = Settings.Parse(new[]
        {
            "SoftFullScreenOpacity=150", "FullScreenOpacity=0",
            "NagSoftFullScreenOpacities=-5,0,100,150", "NagFullScreenOpacities=-5,1,100,150",
        });
        Assert.Equal(100, settings.SoftFullScreenOpacity);
        Assert.Equal(1, settings.FullScreenOpacity);
        Assert.Equal(new[] { 0, 0, 100, 100 }, settings.NagSoftFullScreenOpacities);
        Assert.Equal(new[] { 1, 1, 100, 100 }, settings.NagFullScreenOpacities);
    }

    [Fact]
    public void TextAndCounterOpacitiesStayInTheirRange()
    {
        var settings = Settings.Parse(new[] { "BannerTextOpacity=150", "FullScreenTextOpacity=-5", "NagSoftFullScreenTextOpacities=-5,0,100,150", "NagCounterOpacity=101" });
        Assert.Equal(100, settings.BannerTextOpacity);
        Assert.Equal(0, settings.FullScreenTextOpacity);
        Assert.Equal(new[] { 0, 0, 100, 100 }, settings.NagSoftFullScreenTextOpacities);
        Assert.Equal(100, settings.NagCounterOpacity);
    }

    [Fact]
    public void PositionsStayOnTheScreen()
    {
        var settings = Settings.Parse(new[] { "BannerX=-1", "FullScreenY=2", "NagSoftFullScreenYs=-0.5,0,1,1.5", "NagCounterX=1.5", "NagCounterY=-1" });
        Assert.Equal(0, settings.BannerX);
        Assert.Equal(1, settings.FullScreenY);
        Assert.Equal(new[] { 0.0, 0, 1, 1 }, settings.NagSoftFullScreenYs);
        Assert.Equal((1.0, 0.0), (settings.NagCounterX, settings.NagCounterY));
    }

    [Fact]
    public void CustomSoundWithoutAFileFallsBackToTheDefaultSound()
    {
        int custom = Settings.CustomSound;
        var settings = Settings.Parse(new[] { $"SoundId={custom}", $"NagSounds={custom},{custom},{custom},{custom}", "NagSoundFiles=,,,b.mp3" });
        var defaults = new Settings();
        Assert.Equal(defaults.SoundId, settings.SoundId);
        Assert.Equal(new[] { defaults.NagSounds[0], defaults.NagSounds[1], defaults.NagSounds[2], Settings.CustomSound }, settings.NagSounds);
    }

    [Fact]
    public void PickerFilesFromOlderSettingsJoinTheCustomSoundsOnce()
    {
        var settings = Settings.Parse(new[] { @"SoundFile=C:\a.mp3", @"NagSoundFiles=,C:\\b.mp3,c:\\A.MP3," });
        Assert.Equal(new[] { @"C:\a.mp3", @"C:\b.mp3" }, settings.CustomSounds);
    }

    [Fact]
    public void EmptyCustomSoundsRoundTrip()
    {
        Assert.Empty(Settings.Parse(new Settings().ToLines()).CustomSounds);
    }

    [Fact]
    public void AddingAKnownFileKeepsOneEntry()
    {
        var settings = new Settings();
        settings.AddCustomSound(@"C:\a.mp3");
        settings.AddCustomSound(@"c:\A.MP3");
        Assert.Equal(new[] { @"C:\a.mp3" }, settings.CustomSounds);
    }

    [Fact]
    public void RemovingACustomSoundGivesOnlyItsPickersTheirDefaultSound()
    {
        var settings = new Settings();
        settings.AddCustomSound("a.mp3");
        settings.AddCustomSound("b.mp3");
        (settings.SoundId, settings.SoundFile) = (Settings.CustomSound, "a.mp3");
        (settings.NagSounds[1], settings.NagSoundFiles[1]) = (Settings.CustomSound, "A.mp3");
        (settings.NagSounds[2], settings.NagSoundFiles[2]) = (Settings.CustomSound, "b.mp3");

        settings.RemoveCustomSound("a.mp3");

        var defaults = new Settings();
        Assert.Equal(new[] { "b.mp3" }, settings.CustomSounds);
        Assert.Equal((defaults.SoundId, ""), (settings.SoundId, settings.SoundFile));
        Assert.Equal((defaults.NagSounds[1], ""), (settings.NagSounds[1], settings.NagSoundFiles[1]));
        Assert.Equal((Settings.CustomSound, "b.mp3"), (settings.NagSounds[2], settings.NagSoundFiles[2]));
    }

    [Fact]
    public void DefaultsAreNotSharedBetweenInstances()
    {
        var first = new Settings();
        first.NagVolumes[0] = 99;
        Assert.NotEqual(99, new Settings().NagVolumes[0]);
    }

    [Theory]
    [InlineData("AlertAfterSeconds=2.5", 2.5)]
    [InlineData("AlertAfterSeconds=2.56", 2.6)]
    [InlineData("AlertAfterSeconds=3", 3.0)]
    [InlineData("AlertAfterSeconds=0", 0.0)]
    [InlineData("AlertAfterSeconds=-1", 0.0)]
    [InlineData("AlertAfterSeconds=NaN", 3.0)]
    [InlineData("AlertAfterSeconds=2,5", 3.0)]
    public void AlertTimingKeepsTenthsOfASecond(string line, double expected)
    {
        Assert.Equal(expected, Settings.Parse(new[] { line }).AlertAfterSeconds);
    }

    [Fact]
    public void TenthsAreWrittenWithADecimalPoint()
    {
        Assert.Contains("AlertAfterSeconds=2.5", new Settings { AlertAfterSeconds = 2.5 }.ToLines());
    }

    [Theory]
    [InlineData("#1a2B3c", "#1a2B3c")]
    [InlineData("red", Settings.DefaultBannerColor)]
    [InlineData("#12345", Settings.DefaultBannerColor)]
    [InlineData("#12345G", Settings.DefaultBannerColor)]
    [InlineData("", Settings.DefaultBannerColor)]
    public void BannerColorMustBeHex(string text, string expected)
    {
        Assert.Equal(expected, Settings.Parse(new[] { "BannerColor=" + text }).BannerColor);
    }

    [Fact]
    public void BadTextColorsFallBackForThatAlertOnly()
    {
        var settings = Settings.Parse(new[] { "SoftFullScreenTextColor=white", "FullScreenTextColor=#000000", "NagBannerTextColors=#000000,#12345,#111111,#222222" });
        Assert.Equal(Settings.DefaultTextColor, settings.SoftFullScreenTextColor);
        Assert.Equal("#000000", settings.FullScreenTextColor);
        Assert.Equal(new[] { "#000000", Settings.DefaultTextColor, "#111111", "#222222" }, settings.NagBannerTextColors);
    }

    [Fact]
    public void BadTierBannerColorFallsBackForThatTierOnly()
    {
        var settings = Settings.Parse(new[] { "NagBannerColors=#000000,blue,#111111,#222222" });
        Assert.Equal(new[] { "#000000", Settings.DefaultNagBannerColor(NagTier.Firm), "#111111", "#222222" }, settings.NagBannerColors);
    }

    [Fact]
    public void TierTextWithCommasAndBackslashesRoundTrips()
    {
        var original = new Settings();
        original.NagBannerTitles[1] = "Bed, now";
        original.NagFullScreenBodies[3] = @"It's {time}, C:\late\, go";
        var copy = Settings.Parse(original.ToLines());
        Assert.Equal(original.NagBannerTitles, copy.NagBannerTitles);
        Assert.Equal(original.NagFullScreenBodies, copy.NagFullScreenBodies);
    }

    [Fact]
    public void EscapedCommaStaysInsideItsItem()
    {
        Assert.Equal(new[] { "a,b", "c", "", "d" }, Settings.Parse(new[] { @"NagBannerTitles=a\,b,c,,d" }).NagBannerTitles);
    }

    [Fact]
    public void DeviceNameKeepsEqualsSigns()
    {
        Assert.Equal("Mic (A=B)", Settings.Parse(new[] { "Device=Mic (A=B)" }).Device);
    }

    [Fact]
    public void BadCounterColorsFallBack()
    {
        var settings = Settings.Parse(new[] { "NagCounterColor=white", "NagOvertimeColor=#12345" });
        Assert.Equal(Settings.DefaultNagCounterColor, settings.NagCounterColor);
        Assert.Equal(Settings.DefaultNagOvertimeColor, settings.NagOvertimeColor);
    }
}
