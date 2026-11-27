using MidnightManager.Core;
using Xunit;

public class LoudnessDetectorTests
{
    const double Tick = 0.1;

    static LoudnessDetector Detector() => new LoudnessDetector { Threshold = 60, AlertAfterSeconds = 3, PauseSeconds = 20 };

    static int Feed(LoudnessDetector detector, double level, double seconds)
    {
        int alerts = 0;
        for (int i = 0; i < (int)System.Math.Round(seconds / Tick); i++)
            if (detector.Update(level, Tick)) alerts++;
        return alerts;
    }

    [Fact]
    public void SingleLaughDoesNotAlert()
    {
        var detector = Detector();
        Assert.Equal(0, Feed(detector, 90, 1.5));
        Assert.Equal(0, Feed(detector, 20, 10));
    }

    [Fact]
    public void SustainedLoudnessAlertsAfterTheHoldTime()
    {
        var detector = Detector();
        Assert.Equal(0, Feed(detector, 70, 2.9));
        Assert.Equal(1, Feed(detector, 70, 0.1));
    }

    [Fact]
    public void ShortPausesBetweenSentencesStillCount()
    {
        var detector = Detector();
        int alerts = 0;
        for (int i = 0; i < 4; i++)
        {
            alerts += Feed(detector, 70, 1.0);
            alerts += Feed(detector, 30, 0.4);
        }
        Assert.Equal(1, alerts);
    }

    [Fact]
    public void LevelExactlyAtThresholdCountsAsLoud()
    {
        Assert.Equal(1, Feed(Detector(), 60, 3));
    }

    [Fact]
    public void PauseBetweenAlertsHoldsBackTheNextOne()
    {
        var detector = Detector();
        Assert.Equal(1, Feed(detector, 80, 3));
        Assert.Equal(0, Feed(detector, 80, 19.9));
        Assert.Equal(1, Feed(detector, 80, 0.1));
    }

    [Fact]
    public void ZeroHoldAlertsOnTheFirstLoudReadingButNeverInSilence()
    {
        var detector = new LoudnessDetector { Threshold = 60, AlertAfterSeconds = 0, PauseSeconds = 20 };
        Assert.Equal(0, Feed(detector, 10, 30));
        Assert.True(detector.Update(70, Tick));
    }

    [Fact]
    public void ZeroHoldAndZeroPauseAlertOnEveryLoudReading()
    {
        var detector = new LoudnessDetector { Threshold = 60, AlertAfterSeconds = 0, PauseSeconds = 0 };
        Assert.Equal(10, Feed(detector, 70, 1));
        Assert.Equal(0, Feed(detector, 10, 1));
    }

    [Fact]
    public void NextAlertWaitsForThePreviousOneToFinish()
    {
        var detector = new LoudnessDetector { Threshold = 60, AlertAfterSeconds = 0, PauseSeconds = 0, AlertLengthSeconds = 4 };
        Assert.Equal(3, Feed(detector, 70, 10));
    }

    [Fact]
    public void PauseCountsFromTheEndOfTheAlert()
    {
        var detector = new LoudnessDetector { Threshold = 60, AlertAfterSeconds = 0, PauseSeconds = 2, AlertLengthSeconds = 4 };
        Assert.Equal(1, Feed(detector, 70, 0.1));
        Assert.Equal(0, Feed(detector, 70, 5.9));
        Assert.Equal(1, Feed(detector, 70, 0.1));
    }

    [Fact]
    public void ResetEmptiesTheBucket()
    {
        var detector = Detector();
        Feed(detector, 80, 2.5);
        detector.Reset();
        Assert.Equal(0, detector.Progress);
        Assert.Equal(0, Feed(detector, 80, 2.5));
    }
}
