using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenDive.Core.Agent;
using OpenDive.Platform;

namespace OpenDive.Agent.Secrets;

/// <summary>
/// Per-user DPAPI secret storage. Plaintext keys never touch disk, logs or settings JSON.
/// The file lives under the user's LocalAppData and inherits its per-user ACL.
/// </summary>
public sealed class DpapiSecretStore : ISecretStore, IDisposable
{
    private static readonly byte[] Entropy = SHA256.HashData(Encoding.UTF8.GetBytes("OpenDive.SecretStore.v1"));
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, string>? _secrets;
    private bool _disposed;

    public DpapiSecretStore(AppPaths paths)
        : this(paths?.SecretsFile ?? throw new ArgumentNullException(nameof(paths)))
    {
    }

    public DpapiSecretStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = Path.GetFullPath(filePath);
    }

    public async Task<string?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var secrets = await LoadAsync(cancellationToken).ConfigureAwait(false);
            if (!secrets.TryGetValue(name, out var protectedValue))
            {
                return null;
            }

            return Unprotect(protectedValue);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SetAsync(string name, string value, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var secrets = await LoadAsync(cancellationToken).ConfigureAwait(false);
            secrets[name] = Protect(value);
            await SaveAsync(secrets, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteAsync(string name, CancellationToken cancellationToken = default)
    {
        ValidateName(name);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var secrets = await LoadAsync(cancellationToken).ConfigureAwait(false);
            if (secrets.Remove(name))
            {
                await SaveAsync(secrets, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<Dictionary<string, string>> LoadAsync(CancellationToken cancellationToken)
    {
        if (_secrets is not null)
        {
            return _secrets;
        }

        if (!File.Exists(_filePath))
        {
            return _secrets = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        try
        {
            await using var stream = new FileStream(
                _filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            _secrets = await JsonSerializer
                .DeserializeAsync<Dictionary<string, string>>(stream, JsonOptions, cancellationToken)
                .ConfigureAwait(false) ?? new Dictionary<string, string>(StringComparer.Ordinal);
            return _secrets;
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("The secret store is corrupted.", exception);
        }
    }

    private async Task SaveAsync(Dictionary<string, string> secrets, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporary = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(
                temporary,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer
                    .SerializeAsync(stream, secrets, JsonOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(temporary, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    private static string Protect(string value) =>
        Convert.ToBase64String(ProtectedData.Protect(
            Encoding.UTF8.GetBytes(value),
            Entropy,
            DataProtectionScope.CurrentUser));

    private static string Unprotect(string value)
    {
        try
        {
            var bytes = ProtectedData.Unprotect(
                Convert.FromBase64String(value),
                Entropy,
                DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            throw new InvalidOperationException("A stored secret could not be decrypted.", exception);
        }
    }

    private static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Any(character => char.IsControl(character)))
        {
            throw new ArgumentException("Secret names must not contain control characters.", nameof(name));
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
    }
}
