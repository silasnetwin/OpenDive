using System.Security.Cryptography;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.Observation;

public sealed record ObservationChangeOptions
{
    public int MinimumDirtyArea { get; init; } = 64;

    public int MaximumReportedRects { get; init; } = 64;
}

public sealed record ObservationDelta(
    bool HasRelevantChange,
    bool ShouldSendImage,
    bool UiTreeChanged,
    bool ForegroundWindowChanged,
    IReadOnlyList<string> ChangedElementIds,
    IReadOnlyList<string> RemovedElementKeys,
    IReadOnlyList<string> ChangedMonitorDeviceNames,
    IReadOnlyList<ScreenRect> RelevantDirtyRects);

/// <summary>
/// Stateful change detector for consecutive observations. It suppresses stale
/// screenshots and caret-blink-sized noise before anything reaches a model.
/// </summary>
public sealed class ObservationChangeTracker
{
    private readonly ObservationChangeOptions _options;
    private SnapshotFingerprint? _previous;

    public ObservationChangeTracker(ObservationChangeOptions? options = null)
    {
        _options = options ?? new ObservationChangeOptions();
        if (_options.MinimumDirtyArea < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MinimumDirtyArea must not be negative.");
        }

        if (_options.MaximumReportedRects <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaximumReportedRects must be positive.");
        }
    }

    public ObservationDelta Update(ScreenObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        var current = CreateFingerprint(observation);

        if (_previous is null)
        {
            _previous = current;
            return new ObservationDelta(
                HasRelevantChange: true,
                ShouldSendImage: observation.Monitors.Count > 0,
                UiTreeChanged: true,
                ForegroundWindowChanged: true,
                ChangedElementIds: [],
                RemovedElementKeys: [],
                ChangedMonitorDeviceNames: current.MonitorHashes.Keys.ToArray(),
                RelevantDirtyRects: observation.Monitors
                    .SelectMany(monitor => monitor.DirtyRects)
                    .Where(rect => rect.Area >= _options.MinimumDirtyArea)
                    .Distinct()
                    .Take(_options.MaximumReportedRects)
                    .ToArray());
        }

        var previous = _previous;
        var changedElementIds = new List<string>();
        foreach (var (key, entry) in current.Elements)
        {
            if (!previous.Elements.TryGetValue(key, out var old) || old.Signature != entry.Signature)
            {
                changedElementIds.Add(entry.Id);
            }
        }

        var removedElementKeys = previous.Elements.Keys
            .Where(key => !current.Elements.ContainsKey(key))
            .Order(StringComparer.Ordinal)
            .ToArray();
        var uiTreeChanged = changedElementIds.Count > 0 || removedElementKeys.Length > 0;
        var foregroundWindowChanged = current.ForegroundWindowHandle != previous.ForegroundWindowHandle
            || current.ProcessId != previous.ProcessId
            || !string.Equals(current.WindowTitle, previous.WindowTitle, StringComparison.Ordinal);

        var changedMonitors = new List<string>();
        var relevantDirtyRects = new List<ScreenRect>();
        var shouldSendImage = false;
        foreach (var monitor in observation.Monitors)
        {
            var name = monitor.Monitor.DeviceName;
            var hash = Hash(monitor.Image.Data);
            if (previous.MonitorHashes.TryGetValue(name, out var oldHash)
                && string.Equals(oldHash, hash, StringComparison.Ordinal))
            {
                continue;
            }

            changedMonitors.Add(name);
            var relevant = monitor.DirtyRects
                .Where(rect => rect.Area >= _options.MinimumDirtyArea)
                .ToArray();
            if (relevant.Length == 0 && monitor.DirtyRects.Count == 0)
            {
                relevant = [monitor.Monitor.Bounds];
            }

            if (relevant.Length > 0)
            {
                shouldSendImage = true;
                relevantDirtyRects.AddRange(relevant);
            }
        }

        _previous = current;
        return new ObservationDelta(
            HasRelevantChange: uiTreeChanged || foregroundWindowChanged || shouldSendImage,
            ShouldSendImage: shouldSendImage,
            UiTreeChanged: uiTreeChanged,
            ForegroundWindowChanged: foregroundWindowChanged,
            ChangedElementIds: changedElementIds,
            RemovedElementKeys: removedElementKeys,
            ChangedMonitorDeviceNames: changedMonitors,
            RelevantDirtyRects: relevantDirtyRects
                .Distinct()
                .Take(_options.MaximumReportedRects)
                .ToArray());
    }

    public void Reset() => _previous = null;

    private static SnapshotFingerprint CreateFingerprint(ScreenObservation observation)
    {
        var duplicateCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var elements = new Dictionary<string, ElementEntry>(StringComparer.Ordinal);
        foreach (var element in observation.Ui.Elements)
        {
            var baseKey = element.RuntimeId
                ?? $"{element.ControlType}|{element.AutomationId}|{element.Name}|{element.Bounds.X},{element.Bounds.Y},{element.Bounds.Width},{element.Bounds.Height}";
            duplicateCounts.TryGetValue(baseKey, out var duplicateIndex);
            duplicateCounts[baseKey] = duplicateIndex + 1;
            var key = duplicateIndex == 0 ? baseKey : $"{baseKey}#{duplicateIndex}";
            elements[key] = new ElementEntry(
                element.Id,
                new ElementSignature(
                    element.ControlType,
                    element.Name,
                    element.AutomationId,
                    element.Bounds,
                    element.IsEnabled,
                    element.IsPassword,
                    element.IsPassword ? null : element.Value));
        }

        var monitorHashes = observation.Monitors.ToDictionary(
            monitor => monitor.Monitor.DeviceName,
            monitor => Hash(monitor.Image.Data),
            StringComparer.OrdinalIgnoreCase);
        return new SnapshotFingerprint(
            elements,
            monitorHashes,
            observation.Ui.ForegroundWindowHandle,
            observation.Ui.ProcessId,
            observation.Ui.WindowTitle);
    }

    private static string Hash(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data));

    private sealed record SnapshotFingerprint(
        Dictionary<string, ElementEntry> Elements,
        Dictionary<string, string> MonitorHashes,
        long ForegroundWindowHandle,
        int ProcessId,
        string? WindowTitle);

    private sealed record ElementEntry(string Id, ElementSignature Signature);

    private readonly record struct ElementSignature(
        string ControlType,
        string? Name,
        string? AutomationId,
        ScreenRect Bounds,
        bool IsEnabled,
        bool IsPassword,
        string? Value);
}
