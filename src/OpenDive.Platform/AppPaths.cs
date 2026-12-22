using OpenDive.Core;

namespace OpenDive.Platform;

/// <summary>
/// Canonical per-user data locations. The installer never writes into these paths;
/// the application owns them at runtime.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        RootDirectory = Path.GetFullPath(rootDirectory);
    }

    public string RootDirectory { get; }

    public string SettingsFile => Path.Combine(RootDirectory, "settings.json");

    public string SecretsFile => Path.Combine(RootDirectory, "secrets.dat");

    public string LogsDirectory => Path.Combine(RootDirectory, "logs");

    public string ModelsDirectory => Path.Combine(RootDirectory, "models");

    public string CacheDirectory => Path.Combine(RootDirectory, "cache");

    public string SessionsDirectory => Path.Combine(RootDirectory, "sessions");

    public static AppPaths CreateDefault() =>
        new(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppInfo.Name));

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ModelsDirectory);
        Directory.CreateDirectory(CacheDirectory);
        Directory.CreateDirectory(SessionsDirectory);
    }
}
