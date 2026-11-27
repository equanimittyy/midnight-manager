using System;
using MidnightManager.Core;
using Xunit;

public class LoudnessTests
{
    static short[] Sine(double amplitude, short offset = 0)
    {
        var samples = new short[1600];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (short)(offset + amplitude * 32767 * Math.Sin(2 * Math.PI * 440 * i / 16000.0));
        return samples;
    }

    [Fact]
    public void SilenceIsZero()
    {
        Assert.Equal(0, Loudness.Level(new short[1600], 1600));
    }

    [Fact]
    public void FullScaleIsNearTheTop()
    {
        // A full-scale sine has an RMS of -3 dBFS.
        Assert.InRange(Loudness.Level(Sine(1.0), 1600), 94, 96);
    }

    [Fact]
    public void ThirtyDecibelsDownIsHalfway()
    {
        double amplitude = Math.Sqrt(2) * Math.Pow(10, -30 / 20.0);
        Assert.InRange(Loudness.Level(Sine(amplitude), 1600), 49.5, 50.5);
    }

    [Fact]
    public void ConstantOffsetIsIgnored()
    {
        var quiet = Sine(0.01);
        var shifted = Sine(0.01, offset: 3000);
        Assert.InRange(Loudness.Level(shifted, 1600), Loudness.Level(quiet, 1600) - 0.5, Loudness.Level(quiet, 1600) + 0.5);
    }

    [Fact]
    public void FlatDetectsCutSignalOnly()
    {
        Assert.True(Loudness.IsFlat(new short[1600], 1600));
        Assert.False(Loudness.IsFlat(Sine(0.0005), 1600));
    }

    [Fact]
    public void EmptyBufferIsZero()
    {
        Assert.Equal(0, Loudness.Level(new short[0], 0));
    }
}
