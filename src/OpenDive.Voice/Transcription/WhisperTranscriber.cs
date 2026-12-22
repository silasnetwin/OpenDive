using System.Text;
using OpenDive.Core.Voice;
using Whisper.net;

namespace OpenDive.Voice.Transcription;

/// <summary>
/// Local Whisper transcription through Whisper.net. The ggml model is loaded lazily
/// from the models directory; without it the transcriber reports why it is unavailable.
/// </summary>
public sealed class WhisperTranscriber : ISpeechTranscriber
{
    private readonly string _modelPath;
    private readonly string _language;
    private readonly int _threads;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private WhisperFactory? _factory;
    private bool _disposed;

    public WhisperTranscriber(string modelPath, string language = "auto", int threads = 4)
    {
        _modelPath = modelPath ?? string.Empty;
        _language = string.IsNullOrWhiteSpace(language) ? "auto" : language;
        _threads = Math.Clamp(threads, 1, 16);
    }

    public string Name => "Whisper.net";

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_modelPath) && File.Exists(_modelPath);

    public string? UnavailableReason => IsAvailable
        ? null
        : $"Whisper-Modell nicht gefunden: {_modelPath}";

    public async Task<TranscriptionResult> TranscribeAsync(
        ReadOnlyMemory<float> samples,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsAvailable)
        {
            throw new InvalidOperationException(UnavailableReason);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _factory ??= WhisperFactory.FromPath(_modelPath);
            var builder = _factory.CreateBuilder()
                .WithThreads(_threads)
                .WithNoContext();
            builder = _language == "auto"
                ? builder.WithLanguageDetection()
                : builder.WithLanguage(_language);
            using var processor = builder.Build();
            using var audio = WavEncoding.ToWavStream(samples.Span);
            var text = new StringBuilder();
            await foreach (var segment in processor
                .ProcessAsync(audio, cancellationToken)
                .ConfigureAwait(false))
            {
                text.Append(segment.Text);
            }

            return new TranscriptionResult(
                text.ToString().Trim(),
                _language == "auto" ? null : _language,
                TimeSpan.FromSeconds((double)samples.Length / 16000),
                IsFinal: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        _factory?.Dispose();
        _factory = null;
        _gate.Dispose();
        return ValueTask.CompletedTask;
    }
}
