using System.Runtime.InteropServices;

namespace OpenDive.Platform.Windows;

/// <summary>
/// Detects the UAC/lock secure desktop. Overlays must never be shown there.
/// </summary>
public static partial class SecureDesktopDetector
{
    private const uint DesktopReadObjects = 0x0001;
    private const int UserObjectName = 2;

    public static bool IsSecureDesktopActive()
    {
        var desktop = OpenInputDesktop(0, false, DesktopReadObjects);
        if (desktop == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            _ = GetUserObjectInformation(desktop, UserObjectName, IntPtr.Zero, 0, out var needed);
            if (needed == 0)
            {
                return false;
            }

            var buffer = Marshal.AllocHGlobal((int)needed);
            try
            {
                if (!GetUserObjectInformation(desktop, UserObjectName, buffer, needed, out _))
                {
                    return false;
                }

                var name = Marshal.PtrToStringUni(buffer);
                return IsSecureDesktopName(name);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            _ = CloseDesktop(desktop);
        }
    }

    public static bool IsSecureDesktopName(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && !name.Equals("Default", StringComparison.OrdinalIgnoreCase);

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr OpenInputDesktop(
        uint flags,
        [MarshalAs(UnmanagedType.Bool)] bool inherit,
        uint desiredAccess);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseDesktop(IntPtr desktop);

    [LibraryImport("user32.dll", EntryPoint = "GetUserObjectInformationW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetUserObjectInformation(
        IntPtr handle,
        int index,
        IntPtr information,
        uint length,
        out uint lengthNeeded);
}
