using OpenDive.Core.Voice;

namespace OpenDive.Voice.Audio;

/// <summary>Describes a raw PCM layout without depending on a capture library.</summary>
public readonly record struct AudioSampleFormat(int SampleRate, int Channels, int BitsPerSample, bool IsFloat)
{
    public void Validate()
    {
        if (SampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(SampleRate));
        }

        if (Channels <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Channels));
        }

        if (BitsPerSample is not (8 or 16 or 24 or 32))
        {
            throw new ArgumentOutOfRangeException(nameof(BitsPerSample), "Only 8, 16, 24 and 32 bit PCM is supported.");
        }

        if (IsFloat && BitsPerSample != 32)
        {
            throw new ArgumentException("Float samples must be 32 bit.", nameof(IsFloat));
        }
    }
}

/// <summary>Decodes interleaved PCM into mono float samples in [-1, 1].</summary>
public static class PcmDecoder
{
    public static float[] DecodeToMono(ReadOnlySpan<byte> data, AudioSampleFormat format)
    {
        format.Validate();
        var bytesPerSample = format.BitsPerSample / 8;
        var frameSize = bytesPerSample * format.Channels;
        var frames = data.Length / frameSize;
        if (frames == 0)
        {
            return [];
        }

        var output = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            var sum = 0f;
            for (var channel = 0; channel < format.Channels; channel++)
            {
                var offset = (frame * frameSize) + (channel * bytesPerSample);
                sum += ReadSample(data[offset..], format);
            }

            output[frame] = Math.Clamp(sum / format.Channels, -1f, 1f);
        }

        return output;
    }

    private static float ReadSample(ReadOnlySpan<byte> sample, AudioSampleFormat format)
    {
        if (format.IsFloat)
        {
            return BitConverter.ToSingle(sample[..4]);
        }

        return format.BitsPerSample switch
        {
            8 => (sample[0] - 128) / 128f,
            16 => BitConverter.ToInt16(sample[..2]) / 32768f,
            24 => ((sample[0] | (sample[1] << 8) | (sample[2] << 16)) << 8 >> 8) / 8388608f,
            _ => BitConverter.ToInt32(sample[..4]) / 2147483648f,
        };
    }
}

/// <summary>
/// Streaming linear resampler. It keeps the fractional read position and the last
/// input sample between blocks, so consecutive buffers produce a continuous signal.
/// </summary>
public sealed class StreamingResampler
{
    private readonly List<float> _buffer = [];
    private double _position;

    public float[] Process(ReadOnlySpan<float> input, int sourceRate, int targetRate)
    {
        if (sourceRate <= 0 || targetRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceRate), "Sample rates must be positive.");
        }

        if (input.Length == 0)
        {
            return [];
        }

        _buffer.AddRange(input.ToArray());
        var ratio = (double)sourceRate / targetRate;
        var output = new List<float>((int)Math.Ceiling(input.Length / ratio) + 2);
        while (_position + 1 < _buffer.Count)
        {
            var index = (int)_position;
            var fraction = (float)(_position - index);
            output.Add((_buffer[index] * (1 - fraction)) + (_buffer[index + 1] * fraction));
            _position += ratio;
        }

        var consumed = (int)_position;
        if (consumed > 0)
        {
            _buffer.RemoveRange(0, consumed);
            _position -= consumed;
        }

        return output.ToArray();
    }

    public void Reset()
    {
        _buffer.Clear();
        _position = 0;
    }
}

public static class AudioLevelMeter
{
    public static AudioLevel Measure(ReadOnlySpan<float> samples)
    {
        if (samples.Length == 0)
        {
            return AudioLevel.Silence;
        }

        var sum = 0f;
        var peak = 0f;
        foreach (var sample in samples)
        {
            var absolute = Math.Abs(sample);
            sum += sample * sample;
            if (absolute > peak)
            {
                peak = absolute;
            }
        }

        return new AudioLevel(MathF.Sqrt(sum / samples.Length), peak);
    }

    /// <summary>Maps RMS to a 0..1 display value on a perceptual curve.</summary>
    public static float ToDisplay(float rms)
    {
        if (rms <= 0.000001f)
        {
            return 0f;
        }

        var decibels = 20f * MathF.Log10(rms);
        var normalized = Math.Clamp((decibels + 60f) / 60f, 0f, 1f);
        return MathF.Sqrt(normalized);
    }
}

/// <summary>
/// Small real-input FFT spectrum for the pill's 18-bar waveform. Bands are
/// log-spaced and smoothed with a fast attack and a slow release.
/// </summary>
public sealed class SpectrumAnalyzer
{
    private readonly int _bandCount;
    private readonly int _fftSize;
    private readonly float[] _real;
    private readonly float[] _imaginary;
    private readonly float[] _window;
    private readonly float[] _smoothed;
    private readonly int[] _bandBins;

    public SpectrumAnalyzer(int bandCount = 18, int fftSize = 512)
    {
        if (bandCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bandCount));
        }

        if (fftSize < 64 || (fftSize & (fftSize - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fftSize), "The FFT size must be a power of two >= 64.");
        }

        _bandCount = bandCount;
        _fftSize = fftSize;
        _real = new float[fftSize];
        _imaginary = new float[fftSize];
        _window = new float[fftSize];
        _smoothed = new float[bandCount];
        for (var index = 0; index < fftSize; index++)
        {
            _window[index] = 0.5f - (0.5f * MathF.Cos(2 * MathF.PI * index / (fftSize - 1)));
        }

        _bandBins = BuildBandBins(bandCount, fftSize);
    }

    public IReadOnlyList<float> Levels => _smoothed;

    public float[] Process(ReadOnlySpan<float> samples)
    {
        Array.Clear(_real);
        Array.Clear(_imaginary);
        var count = Math.Min(samples.Length, _fftSize);
        for (var index = 0; index < count; index++)
        {
            _real[index] = samples[index] * _window[index];
        }

        Transform(_real, _imaginary);
        for (var band = 0; band < _bandCount; band++)
        {
            var start = _bandBins[band];
            var end = _bandBins[band + 1];
            var energy = 0f;
            for (var bin = start; bin < end; bin++)
            {
                energy += (_real[bin] * _real[bin]) + (_imaginary[bin] * _imaginary[bin]);
            }

            var magnitude = MathF.Sqrt(energy / Math.Max(1, end - start));
            var decibels = magnitude <= 0.000001f ? -90f : 20f * MathF.Log10(magnitude);
            var normalized = Math.Clamp((decibels + 70f) / 60f, 0f, 1f);
            _smoothed[band] = normalized > _smoothed[band]
                ? _smoothed[band] + ((normalized - _smoothed[band]) * 0.65f)
                : _smoothed[band] * 0.82f;
        }

        return _smoothed;
    }

    public void Reset() => Array.Clear(_smoothed);

    private static int[] BuildBandBins(int bandCount, int fftSize)
    {
        // 80 Hz .. 7.6 kHz, log-spaced, clamped to the usable FFT bins.
        const double minimum = 80;
        const double maximum = 7600;
        var bins = new int[bandCount + 1];
        for (var band = 0; band <= bandCount; band++)
        {
            var frequency = minimum * Math.Pow(maximum / minimum, (double)band / bandCount);
            var bin = (int)Math.Round(frequency / (VoiceAudioFormat.ModelInput.SampleRate / 2.0) * (fftSize / 2.0));
            bins[band] = Math.Clamp(bin, 1, (fftSize / 2) - 1);
        }

        for (var band = 1; band <= bandCount; band++)
        {
            if (bins[band] <= bins[band - 1])
            {
                bins[band] = Math.Min(bins[band - 1] + 1, (fftSize / 2) - 1);
            }
        }

        return bins;
    }

    private static void Transform(float[] real, float[] imaginary)
    {
        var size = real.Length;
        for (int index = 1, reversed = 0; index < size; index++)
        {
            var bit = size >> 1;
            for (; (reversed & bit) != 0; bit >>= 1)
            {
                reversed ^= bit;
            }

            reversed ^= bit;
            if (index < reversed)
            {
                (real[index], real[reversed]) = (real[reversed], real[index]);
                (imaginary[index], imaginary[reversed]) = (imaginary[reversed], imaginary[index]);
            }
        }

        for (var length = 2; length <= size; length <<= 1)
        {
            var angle = -2 * MathF.PI / length;
            var wReal = MathF.Cos(angle);
            var wImaginary = MathF.Sin(angle);
            for (var start = 0; start < size; start += length)
            {
                var currentReal = 1f;
                var currentImaginary = 0f;
                for (var offset = 0; offset < length / 2; offset++)
                {
                    var even = start + offset;
                    var odd = even + (length / 2);
                    var oddReal = (real[odd] * currentReal) - (imaginary[odd] * currentImaginary);
                    var oddImaginary = (real[odd] * currentImaginary) + (imaginary[odd] * currentReal);
                    real[odd] = real[even] - oddReal;
                    imaginary[odd] = imaginary[even] - oddImaginary;
                    real[even] += oddReal;
                    imaginary[even] += oddImaginary;
                    var nextReal = (currentReal * wReal) - (currentImaginary * wImaginary);
                    currentImaginary = (currentReal * wImaginary) + (currentImaginary * wReal);
                    currentReal = nextReal;
                }
            }
        }
    }
}
