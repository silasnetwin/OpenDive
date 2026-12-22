using System.Windows.Threading;
using Microsoft.Extensions.Logging;
using OpenDive.App.ViewModels;
using OpenDive.App.Views;
using OpenDive.Core.Automation;

namespace OpenDive.App.Services;

/// <summary>
/// Routes Safety Confirmation Gates into the pill when it is visible, with a
/// default-deny timeout. With no visible pill it falls back to the modal window,
/// so the gate can never be skipped.
/// </summary>
public sealed class PillConfirmationService : IConfirmationService, IDisposable
{
    private readonly IConfirmationService _fallback;
    private readonly ILogger<PillConfirmationService> _logger;
    private readonly Dispatcher? _dispatcher;
    private PillViewModel? _pill;
    private PillWindow? _pillWindow;
    private TaskCompletionSource<ConfirmationResult>? _pending;
    private Timer? _countdown;
    private bool _disposed;

    public PillConfirmationService(
        WpfConfirmationService fallback,
        ILogger<PillConfirmationService> logger)
    {
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _dispatcher = System.Windows.Application.Current?.Dispatcher;
    }

    public void Attach(PillViewModel pill, PillWindow pillWindow)
    {
        ArgumentNullException.ThrowIfNull(pill);
        ArgumentNullException.ThrowIfNull(pillWindow);
        if (_pill is not null)
        {
            _pill.ConfirmationDecision -= OnDecision;
        }

        _pill = pill;
        _pillWindow = pillWindow;
        _pill.ConfirmationDecision += OnDecision;
    }

    public async Task<ConfirmationResult> ConfirmAsync(
        ConfirmationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_pill is null || _pillWindow?.IsVisible != true || _dispatcher is null)
        {
            return await _fallback.ConfirmAsync(request, cancellationToken).ConfigureAwait(false);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return new ConfirmationResult(ConfirmationDecision.Cancelled);
        }

        var pending = new TaskCompletionSource<ConfirmationResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _pending = pending;
        var timeout = request.Timeout ?? TimeSpan.FromSeconds(30);
        var deadline = DateTimeOffset.UtcNow + timeout;
        _dispatcher.Invoke(() => _pill.ShowConfirmation(request, (int)Math.Ceiling(timeout.TotalSeconds)));
        _countdown = new Timer(
            _ =>
            {
                var remaining = deadline - DateTimeOffset.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    pending.TrySetResult(new ConfirmationResult(ConfirmationDecision.TimedOut));
                    return;
                }

                var seconds = (int)Math.Ceiling(remaining.TotalSeconds);
                _ = _dispatcher.BeginInvoke(() => _pill?.UpdateConfirmationCountdown(seconds));
            },
            state: null,
            dueTime: TimeSpan.FromSeconds(1),
            period: TimeSpan.FromSeconds(1));

        using var registration = cancellationToken.Register(
            () => pending.TrySetResult(new ConfirmationResult(ConfirmationDecision.Cancelled)));
        try
        {
            var result = await pending.Task.ConfigureAwait(false);
            _logger.LogInformation(
                "Pill confirmation for '{Title}' resolved as {Decision}.",
                request.Title,
                result.Decision);
            return result;
        }
        finally
        {
            _countdown?.Dispose();
            _countdown = null;
            _pending = null;
            if (_dispatcher.CheckAccess())
            {
                _pill.HideConfirmation();
            }
            else
            {
                _ = _dispatcher.BeginInvoke(() => _pill?.HideConfirmation());
            }
        }
    }

    private void OnDecision(object? sender, bool approved) =>
        _pending?.TrySetResult(new ConfirmationResult(
            approved ? ConfirmationDecision.Approved : ConfirmationDecision.Denied));

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _countdown?.Dispose();
        if (_pill is not null)
        {
            _pill.ConfirmationDecision -= OnDecision;
        }
    }
}
