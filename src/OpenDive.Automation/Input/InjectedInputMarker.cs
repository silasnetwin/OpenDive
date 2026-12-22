namespace OpenDive.Automation.Input;

/// <summary>
/// Marker written into SendInput's dwExtraInfo. Low-level hooks ignore only our own
/// injected events, never user activity.
/// </summary>
public static class InjectedInputMarker
{
    public const long NumericValue = 0x4F440001;

    public static readonly IntPtr Value = new(NumericValue);
}
