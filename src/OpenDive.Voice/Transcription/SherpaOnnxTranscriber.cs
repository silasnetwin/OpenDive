using OpenDive.Core.Voice;
using SherpaOnnx;

namespace OpenDive.Voice.Transcription;

/// <summary>
/// Optional Sherpa-ONNX transducer backend (e.g. NVIDIA Parakeet TDT v3). It is used
/// only when the model directory contains encoder, decoder, joiner and tokens files.
/// </summary>
public sealed class SherpaOnnxTranscriber : ISpeechTranscriber
{
    private readonly string _modelDirectory;
    private readonly int _threads;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private OfflineRecognizer? _recognizer;
    private bool _disposed;

    public SherpaOnnxTranscriber(string modelDirectory, int threads = 4)
    {
        _modelDirectory = modelDirectory ?? string.Empty;
        _threads = Math.Clamp(threads, 1, 16);
    }

    public string Name => "Sherpa-ONNX (Parakeet)";

    public bool IsAvailable => ResolveFiles() is not null;

    public string? UnavailableReason => IsAvailable
        ? null
        : $"Sherpa-ONNX-Modell unvollständig: {_modelDirectory}";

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
            _recognizer ??= CreateRecognizer();
            using var stream = _recognizer.CreateStream();
            stream.AcceptWaveform(16000, samples.ToArray());
            _recognizer.Decode(stream);
            return new TranscriptionResult(
                stream.Result.Text.Trim(),
                null,
                TimeSpan.FromSeconds((double)samples.Length / 16000),
                IsFinal: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    private OfflineRecognizer CreateRecognizer()
    {
        var files = ResolveFiles()
            ?? throw new InvalidOperationException(UnavailableReason);
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = 16000;
        config.FeatConfig.FeatureDim = 80;
        config.DecodingMethod = "greedy_search";
        config.ModelConfig.Transducer.Encoder = files.Encoder;
        config.ModelConfig.Transducer.Decoder = files.Decoder;
        config.ModelConfig.Transducer.Joiner = files.Joiner;
        config.ModelConfig.Tokens = files.Tokens;
        config.ModelConfig.ModelType = "nemo_transducer";
        config.ModelConfig.NumThreads = _threads;
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.Debug = 0;
        return new OfflineRecognizer(config);
    }

    private ModelFiles? ResolveFiles()
    {
        if (string.IsNullOrWhiteSpace(_modelDirectory) || !Directory.Exists(_modelDirectory))
        {
            return null;
        }

        var encoder = FirstExisting("encoder.onnx", "encoder.int8.onnx");
        var decoder = FirstExisting("decoder.onnx", "decoder.int8.onnx");
        var joiner = FirstExisting("joiner.onnx", "joiner.int8.onnx");
        var tokens = FirstExisting("tokens.txt");
        return encoder is null || decoder is null || joiner is null || tokens is null
            ? null
            : new ModelFiles(encoder, decoder, joiner, tokens);
    }

    private string? FirstExisting(params string[] names) =>
        names
            .Select(name => Path.Combine(_modelDirectory, name))
            .FirstOrDefault(File.Exists);

    public ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return ValueTask.CompletedTask;
        }

        _disposed = true;
        _recognizer?.Dispose();
        _recognizer = null;
        _gate.Dispose();
        return ValueTask.CompletedTask;
    }

    private sealed record ModelFiles(string Encoder, string Decoder, string Joiner, string Tokens);
}
