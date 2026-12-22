using Microsoft.Extensions.Logging;
using OpenDive.Core.Automation;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.UiAutomation;

/// <summary>
/// Validates a previously used target against a fresh-enough UIA tree. A cached tree is
/// reused for a few hundred milliseconds, then replaced before trusting old coordinates.
/// </summary>
public sealed class UiAutomationTargetValidator : ITargetValidator, IDisposable
{
    private readonly IUiAutomationService _uiAutomation;
    private readonly ILogger<UiAutomationTargetValidator> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeSpan _cacheDuration = TimeSpan.FromMilliseconds(250);
    private UiTreeSnapshot? _cachedTree;
    private long? _cachedWindowHandle;
    private DateTimeOffset _cachedAt;
    private bool _disposed;

    public UiAutomationTargetValidator(
        IUiAutomationService uiAutomation,
        ILogger<UiAutomationTargetValidator> logger)
    {
        _uiAutomation = uiAutomation ?? throw new ArgumentNullException(nameof(uiAutomation));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<TargetResolution> ValidateAsync(
        TrackedTarget target,
        long? expectedWindowHandle,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(target);
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var cacheExpired = DateTimeOffset.UtcNow - _cachedAt > _cacheDuration;
            var windowChanged = expectedWindowHandle is not null && _cachedWindowHandle != expectedWindowHandle;
            if (_cachedTree is null || cacheExpired || windowChanged)
            {
                _cachedTree = await _uiAutomation.CaptureAsync(
                    new UiCaptureOptions
                    {
                        ForegroundWindowOnly = expectedWindowHandle is null,
                        WindowHandle = expectedWindowHandle,
                        MaxDepth = 20,
                        MaxNodes = 500,
                        Timeout = TimeSpan.FromSeconds(1),
                    },
                    cancellationToken).ConfigureAwait(false);
                _cachedWindowHandle = expectedWindowHandle;
                _cachedAt = DateTimeOffset.UtcNow;
            }

            if (expectedWindowHandle is not null && _cachedTree.RootWindowHandle != expectedWindowHandle.Value)
            {
                return new TargetResolution(
                    TargetFreshness.InvalidWindow,
                    null,
                    null,
                    "The target window is no longer the UIA root.");
            }

            var resolution = TargetResolver.Resolve(target, _cachedTree);
            if (!resolution.IsUsable && _cachedTree.TimedOut)
            {
                return resolution with { Message = $"UIA timed out. {resolution.Message}" };
            }

            if (!resolution.IsUsable)
            {
                _logger.LogDebug("Target validation failed: {Message}", resolution.Message);
            }

            return resolution;
        }
        finally
        {
            _gate.Release();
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
