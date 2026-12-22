using OpenDive.Core.Voice;
using OpenDive.Voice.Audio;

namespace OpenDive.Voice.Tests;

public sealed class AudioMathTests
{
    [Fact]
    public void PcmDecoder_16BitStereo_DownmixesToMono()
    {
        short[] samples = [32767, 32767, 16384, -16384];
        var bytes = samples.SelectMany(BitConverter.GetBytes).ToArray();
        var format = new AudioSampleFormat(48000, 2, 16, IsFloat: false);

        var mono = PcmDecoder.DecodeToMono(bytes, format);

        Assert.Equal(2, mono.Length);
        Assert.InRange(mono[0], 0.99f, 1f);
        Assert.InRange(mono[1], -0.01f, 0.01f);
    }

    [Fact]
    public void PcmDecoder_32BitFloat_IsReadDirectly()
    {
        var bytes = BitConverter.GetBytes(0.5f);
        var format = new AudioSampleFormat(16000, 1, 32, IsFloat: true);

        var mono = PcmDecoder.DecodeToMono(bytes, format);

        Assert.Equal(0.5f, mono[0]);
    }

    [Fact]
    public void PcmDecoder_24Bit_SignExtends()
    {
        byte[] half = [0x00, 0x00, 0x40];
        var format = new AudioSampleFormat(16000, 1, 24, IsFloat: false);

        var mono = PcmDecoder.DecodeToMono(half, format);

        Assert.InRange(mono[0], 0.49f, 0.51f);
    }

    [Fact]
    public void PcmDecoder_InvalidFormat_Throws()
    {
        var format = new AudioSampleFormat(0, 1, 16, IsFloat: false);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => PcmDecoder.DecodeToMono(new byte[4], format));
    }

    [Fact]
    public void StreamingResampler_48kTo16k_KeepsContinuityAcrossBlocks()
    {
        var resampler = new StreamingResampler();
        var first = Enumerable.Range(0, 300).Select(index => (float)index).ToArray();
        var second = Enumerable.Range(300, 300).Select(index => (float)index).ToArray();

        var firstOutput = resampler.Process(first, 48000, 16000);
        var secondOutput = resampler.Process(second, 48000, 16000);

        Assert.InRange(firstOutput.Length, 99, 101);
        Assert.InRange(secondOutput.Length, 99, 101);
        // A ramp must continue smoothly instead of restarting at the block boundary.
        Assert.InRange(secondOutput[0], 295f, 305f);
        Assert.True(secondOutput[0] > firstOutput[^1]);
    }

    [Fact]
    public void StreamingResampler_ConstantSignal_StaysConstant()
    {
        var resampler = new StreamingResampler();
        var block = Enumerable.Repeat(0.25f, 480).ToArray();

        var output = resampler.Process(block, 48000, 16000);

        Assert.All(output, sample => Assert.InRange(sample, 0.249f, 0.251f));
    }

    [Fact]
    public void AudioLevelMeter_ComputesRmsAndPeak()
    {
        float[] samples = [0.5f, -0.5f, 0.5f, -0.5f];

        var level = AudioLevelMeter.Measure(samples);

        Assert.InRange(level.Rms, 0.49f, 0.51f);
        Assert.Equal(0.5f, level.Peak);
        Assert.InRange(level.Decibels, -6.1f, -5.9f);
        Assert.Equal(0f, AudioLevelMeter.Measure([]).Rms);
    }

    [Fact]
    public void AudioLevelMeter_Display_IsMonotonic()
    {
        Assert.Equal(0f, AudioLevelMeter.ToDisplay(0f));
        Assert.True(AudioLevelMeter.ToDisplay(0.1f) < AudioLevelMeter.ToDisplay(0.5f));
        Assert.InRange(AudioLevelMeter.ToDisplay(1f), 0.99f, 1f);
    }

    [Fact]
    public void SpectrumAnalyzer_PutsAToneInTheExpectedBand()
    {
        var analyzer = new SpectrumAnalyzer(bandCount: 18, fftSize: 512);
        var tone = Enumerable.Range(0, 512)
            .Select(index => 0.5f * MathF.Sin(2 * MathF.PI * 1000 * index / 16000))
            .ToArray();

        float[] levels = [];
        for (var frame = 0; frame < 6; frame++)
        {
            levels = analyzer.Process(tone);
        }

        var maximum = Array.IndexOf(levels, levels.Max());
        Assert.InRange(maximum, 8, 10);
        Assert.True(levels[maximum] > 0.5f);
    }

    [Fact]
    public void SpectrumAnalyzer_DecaysToSilence()
    {
        var analyzer = new SpectrumAnalyzer();
        var tone = Enumerable.Range(0, 512).Select(index => 0.5f * MathF.Sin(index * 0.4f)).ToArray();
        analyzer.Process(tone);

        for (var frame = 0; frame < 40; frame++)
        {
            analyzer.Process(new float[512]);
        }

        Assert.All(analyzer.Levels, level => Assert.InRange(level, 0f, 0.02f));
    }
}
