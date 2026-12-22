using System.Text;
using OpenDive.Core.Settings;
using OpenDive.Platform;
using OpenDive.Voice.Tts;
using OpenDive.Voice.Transcription;

namespace OpenDive.Voice.Tests;

public sealed class TranscriptionTests
{
    [Fact]
    public void WavEncoding_WritesValid16BitMonoHeader()
    {
        float[] samples = [0f, 0.5f, -0.5f];
        using var stream = WavEncoding.ToWavStream(samples);
        var bytes = stream.ToArray();

        Assert.Equal("RIFF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(bytes, 8, 4));
        Assert.Equal(16000, BitConverter.ToInt32(bytes, 24));
        Assert.Equal(1, BitConverter.ToInt16(bytes, 22));
        Assert.Equal(16, BitConverter.ToInt16(bytes, 34));
        Assert.Equal(samples.Length * 2, BitConverter.ToInt32(bytes, 40));
        Assert.Equal(44 + (samples.Length * 2), bytes.Length);
        Assert.Equal(short.MaxValue / 2, BitConverter.ToInt16(bytes, 46));
    }

    [Fact]
    public async Task Whisper_MissingModel_IsUnavailableAndFailsClearly()
    {
        var transcriber = new WhisperTranscriber(Path.Combine(
            Path.GetTempPath(),
            $"missing-whisper-{Guid.NewGuid():N}.bin"));
        try
        {
            Assert.False(transcriber.IsAvailable);
            Assert.Contains("nicht gefunden", transcriber.UnavailableReason, StringComparison.Ordinal);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => transcriber.TranscribeAsync(new float[16000]));
        }
        finally
        {
            await transcriber.DisposeAsync();
        }
    }

    [Fact]
    public async Task Sherpa_MissingModelDirectory_IsUnavailable()
    {
        var transcriber = new SherpaOnnxTranscriber(Path.Combine(
            Path.GetTempPath(),
            $"missing-sherpa-{Guid.NewGuid():N}"));
        try
        {
            Assert.False(transcriber.IsAvailable);
            Assert.Contains("unvollständig", transcriber.UnavailableReason, StringComparison.Ordinal);
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => transcriber.TranscribeAsync(new float[16000]));
        }
        finally
        {
            await transcriber.DisposeAsync();
        }
    }

    [Fact]
    public async Task TranscriberFactory_SelectsConfiguredBackendAndResolvesPaths()
    {
        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), $"opendive-voice-{Guid.NewGuid():N}"));
        var whisper = TranscriberFactory.Create(new VoiceSettings(), paths);
        var sherpa = TranscriberFactory.Create(
            new VoiceSettings { TranscriptionBackend = TranscriberFactory.SherpaBackend },
            paths);
        try
        {
            Assert.IsType<WhisperTranscriber>(whisper);
            Assert.IsType<SherpaOnnxTranscriber>(sherpa);
            Assert.Equal(
                Path.Combine(paths.ModelsDirectory, "ggml-base.bin"),
                TranscriberFactory.Resolve(paths.ModelsDirectory, "ggml-base.bin"));
            var absolute = Path.Combine(Path.GetTempPath(), "absolute-model.bin");
            Assert.Equal(absolute, TranscriberFactory.Resolve(paths.ModelsDirectory, absolute));
        }
        finally
        {
            await whisper.DisposeAsync();
            await sherpa.DisposeAsync();
        }
    }

    [Fact]
    public async Task Sapi_EmptyText_IsANoOp()
    {
        using var synthesizer = new WindowsSapiSpeechSynthesizer();
        await synthesizer.SpeakAsync(string.Empty);
        synthesizer.Stop();
    }
}
