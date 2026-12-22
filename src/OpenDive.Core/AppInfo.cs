namespace OpenDive.Core;

/// <summary>
/// Product-level constants that are shared by every OpenDive module.
/// </summary>
public static class AppInfo
{
    public const string Name = "OpenDive";
    public const string ProductName = "OpenDive";
    public const string RepositoryUrl = "https://github.com/silasnetwin/OpenDive";

    public static Version Version => typeof(AppInfo).Assembly.GetName().Version ?? new Version(0, 1, 0, 0);

    public static string VersionText => Version.ToString(3);
}
