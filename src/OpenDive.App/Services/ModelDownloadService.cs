using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using OpenDive.Platform;

namespace OpenDive.App.Services;

public enum ModelCategory
{
    Speech,
    Vad,
    Vision,
}

public enum ModelArtifactKind
{
    File,
    TarBz2Archive,
}

/// <summary>
/// A locally usable model. Every entry carries the SHA256 of the exact artifact
/// served by the provider; downloads are rejected when the hash differs.
/// </summary>
public sealed record ModelCatalogEntry(
    string Id,
    string DisplayName,
    string FileName,
    string Url,
    string Sha256,
    long SizeBytes,
    ModelCategory Category,
    ModelArtifactKind Kind = ModelArtifactKind.File,
    string? TargetDirectory = null)
{
    public string SizeText => SizeBytes >= 1024L * 1024 * 1024
        ? $"{SizeBytes / (1024.0 * 1024 * 1024):0.0} GB"
        : $"{SizeBytes / (1024.0 * 1024):0} MB";
}

public sealed record ModelDownloadProgress(
    string ModelId,
    string Phase,
    long BytesReceived,
    long TotalBytes,
    double Fraction,
    double BytesPerSecond,
    string Message);

public sealed record ModelInstallResult(bool Success, string Message);

public static class ModelCatalog
{
    public static IReadOnlyList<ModelCatalogEntry> Entries { get; } =
    [
        new(
            "whisper-base",
            "Whisper Base",
            "ggml-base.bin",
            "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin",
            "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe",
            147951465,
            ModelCategory.Speech),
        new(
            "whisper-small",
            "Whisper Small",
            "ggml-small.bin",
            "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.bin",
            "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b",
            487601967,
            ModelCategory.Speech),
        new(
            "silero-vad",
            "Silero VAD",
            "silero_vad.onnx",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/silero_vad.onnx",
            "9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6",
            643854,
            ModelCategory.Vad),
        new(
            "parakeet-tdt-v3",
            "Parakeet TDT v3 (int8)",
            "sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2",
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2",
            "a2bc508667e1016024d4a335627c1f3d866a0b9e70a2279fed299b18e756e3d1",
            488251891,
            ModelCategory.Speech,
            ModelArtifactKind.TarBz2Archive,
            "parakeet-tdt-0.6b-v3"),
    ];
}

/// <summary>
/// Downloads models into the app's models directory with live progress and a
/// mandatory SHA256 check before anything becomes usable.
/// </summary>
public sealed class ModelDownloadService
{
    private readonly HttpClient _http;
    private readonly AppPaths _paths;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public ModelDownloadService(HttpClient http, AppPaths paths)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    }

    public string ModelsDirectory => _paths.ModelsDirectory;

    public bool IsInstalled(ModelCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Kind == ModelArtifactKind.TarBz2Archive)
        {
            var directory = Path.Combine(_paths.ModelsDirectory, entry.TargetDirectory ?? entry.FileName);
            return Directory.Exists(directory)
                && Directory.EnumerateFiles(directory, "encoder*.onnx").Any();
        }

        return File.Exists(Path.Combine(_paths.ModelsDirectory, entry.FileName));
    }

    public async Task<ModelInstallResult> InstallAsync(
        ModelCatalogEntry entry,
        IProgress<ModelDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(_paths.ModelsDirectory);
            if (IsInstalled(entry))
            {
                Report(progress, entry, "Fertig", entry.SizeBytes, entry.SizeBytes, 0, "Bereits installiert.");
                return new ModelInstallResult(true, $"{entry.DisplayName} ist bereits installiert.");
            }

            return entry.Kind == ModelArtifactKind.TarBz2Archive
                ? await InstallArchiveAsync(entry, progress, cancellationToken).ConfigureAwait(false)
                : await InstallFileAsync(entry, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Report(progress, entry, "Abgebrochen", 0, entry.SizeBytes, 0, "Download abgebrochen.");
            throw;
        }
        catch (Exception exception)
        {
            Report(progress, entry, "Fehler", 0, entry.SizeBytes, 0, exception.Message);
            return new ModelInstallResult(false, exception.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<ModelInstallResult> InstallFileAsync(
        ModelCatalogEntry entry,
        IProgress<ModelDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        var destination = Path.Combine(_paths.ModelsDirectory, entry.FileName);
        var partial = $"{destination}.partial";
        var hash = await DownloadAsync(entry, partial, progress, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(hash, entry.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(partial);
            Report(progress, entry, "Fehler", 0, entry.SizeBytes, 0, "SHA256 stimmt nicht überein.");
            return new ModelInstallResult(false, "SHA256 stimmt nicht überein; Datei wurde verworfen.");
        }

        File.Move(partial, destination, overwrite: true);
        Report(progress, entry, "Fertig", entry.SizeBytes, entry.SizeBytes, 0, "Installiert.");
        return new ModelInstallResult(true, $"{entry.DisplayName} installiert.");
    }

    private async Task<ModelInstallResult> InstallArchiveAsync(
        ModelCatalogEntry entry,
        IProgress<ModelDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        var archive = Path.Combine(_paths.ModelsDirectory, entry.FileName);
        var hash = await DownloadAsync(entry, archive, progress, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(hash, entry.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(archive);
            Report(progress, entry, "Fehler", 0, entry.SizeBytes, 0, "SHA256 stimmt nicht überein.");
            return new ModelInstallResult(false, "SHA256 stimmt nicht überein; Archiv wurde verworfen.");
        }

        Report(progress, entry, "Entpacke", entry.SizeBytes, entry.SizeBytes, 0, "Archiv wird entpackt …");
        await ExtractAsync(archive, entry, cancellationToken).ConfigureAwait(false);
        File.Delete(archive);
        Report(progress, entry, "Fertig", entry.SizeBytes, entry.SizeBytes, 0, "Installiert.");
        return new ModelInstallResult(true, $"{entry.DisplayName} installiert.");
    }

    private async Task<string> DownloadAsync(
        ModelCatalogEntry entry,
        string destination,
        IProgress<ModelDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        Report(progress, entry, "Verbinde", 0, entry.SizeBytes, 0, "Verbindung wird aufgebaut …");
        using var response = await _http
            .GetAsync(entry.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var total = response.Content.Headers.ContentLength ?? entry.SizeBytes;
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var target = new FileStream(
            destination,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        long received = 0;
        var stopwatch = Stopwatch.StartNew();
        var lastReport = TimeSpan.Zero;
        int read;
        while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            hasher.AppendData(buffer, 0, read);
            received += read;
            if (stopwatch.Elapsed - lastReport >= TimeSpan.FromMilliseconds(150))
            {
                lastReport = stopwatch.Elapsed;
                var speed = received / Math.Max(0.001, stopwatch.Elapsed.TotalSeconds);
                Report(progress, entry, "Lädt", received, total, (double)received / Math.Max(1, total), speed, "Wird heruntergeladen …");
            }
        }

        await target.FlushAsync(cancellationToken).ConfigureAwait(false);
        Report(progress, entry, "Verifiziere", received, total, 1, 0, "SHA256 wird geprüft …");
        return Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
    }

    private static async Task ExtractAsync(
        string archive,
        ModelCatalogEntry entry,
        CancellationToken cancellationToken)
    {
        var modelsDirectory = Path.GetDirectoryName(archive)
            ?? throw new InvalidOperationException("The archive has no directory.");
        var startInfo = new ProcessStartInfo("tar.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("-xjf");
        startInfo.ArgumentList.Add(archive);
        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(modelsDirectory);
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("tar.exe konnte nicht gestartet werden.");
        var error = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Archiv konnte nicht entpackt werden: {error.Trim()}");
        }

        var target = Path.Combine(modelsDirectory, entry.TargetDirectory ?? entry.FileName);
        var extracted = Directory.EnumerateDirectories(modelsDirectory)
            .FirstOrDefault(directory =>
                directory != target
                && Directory.EnumerateFiles(directory, "encoder*.onnx", SearchOption.AllDirectories).Any())
            ?? throw new InvalidOperationException("Im Archiv wurde kein Transducer-Modell gefunden.");
        MergeDirectory(extracted, target);
        Directory.Delete(extracted, recursive: true);
    }

    private static void MergeDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(file, target, overwrite: true);
        }
    }

    private static void Report(
        IProgress<ModelDownloadProgress>? progress,
        ModelCatalogEntry entry,
        string phase,
        long received,
        long total,
        double fraction,
        string message) =>
        Report(progress, entry, phase, received, total, fraction, 0, message);

    private static void Report(
        IProgress<ModelDownloadProgress>? progress,
        ModelCatalogEntry entry,
        string phase,
        long received,
        long total,
        double fraction,
        double speed,
        string message) =>
        progress?.Report(new ModelDownloadProgress(
            entry.Id,
            phase,
            received,
            total,
            Math.Clamp(fraction, 0, 1),
            speed,
            message));
}
