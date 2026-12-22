namespace OpenDive.Core.Display;

public interface IMonitorService
{
    IReadOnlyList<MonitorLayout> GetMonitors();

    ScreenPoint GetCursorPosition();
}
