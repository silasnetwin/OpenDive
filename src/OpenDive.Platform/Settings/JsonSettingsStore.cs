using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using OpenDive.Core.Settings;

namespace OpenDive.Platform.Settings;

/// <summary>
/// JSON settings store with atomic replacement. Secrets are deliberately not part of this file.
/// </summary>
public sealed class JsonSettingsStore : ISettingsStore, IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        WriteIndented = true,
    };

    private readonly AppPaths _paths;
    private readonly ILogger<JsonSettingsStore> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonSettingsStore(AppPaths paths, ILogger<JsonSettingsStore> logger)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_paths.SettingsFile))
            {
                return new AppSettings();
            }

            await using var stream = new FileStream(
                _paths.SettingsFile,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);

            var settings = await JsonSerializer
                .DeserializeAsync<AppSettings>(stream, SerializerOptions, cancellationToken)
                .ConfigureAwait(false);

            if (settings is null)
            {
                _logger.LogWarning("Settings file was empty; using defaults.");
                return new AppSettings();
            }

            if (settings.SchemaVersion > AppSettings.CurrentSchemaVersion)
            {
                _logger.LogWarning(
                    "Settings schema {Found} is newer than supported schema {Supported}; using defaults.",
                    settings.SchemaVersion,
                    AppSettings.CurrentSchemaVersion);
                return new AppSettings();
            }

            return settings;
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "Settings file is invalid JSON; using defaults.");
            return new AppSettings();
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Settings file could not be read; using defaults.");
            return new AppSettings();
        }
        catch (UnauthorizedAccessException exception)
        {
            _logger.LogWarning(exception, "Settings file access was denied; using defaults.");
            return new AppSettings();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var temporaryFile = $"{_paths.SettingsFile}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(_paths.RootDirectory);

            await using (var stream = new FileStream(
                temporaryFile,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer
                    .SerializeAsync(stream, settings, SerializerOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporaryFile, _paths.SettingsFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryFile))
            {
                File.Delete(temporaryFile);
            }

            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();
}
