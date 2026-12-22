using System.Windows;
using System.Windows.Threading;
using OpenDive.App.Views;
using OpenDive.Core.Automation;

namespace OpenDive.App.Services;

public sealed class WpfConfirmationService : IConfirmationService
{
    public Task<ConfirmationResult> ConfirmAsync(
        ConfirmationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(new ConfirmationResult(ConfirmationDecision.Cancelled));
        }

        var completion = new TaskCompletionSource<ConfirmationResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        try
        {
            dispatcher.BeginInvoke(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    completion.TrySetResult(new ConfirmationResult(ConfirmationDecision.Cancelled));
                    return;
                }

                var window = new ConfirmationWindow(request);
                if (Application.Current?.MainWindow is { } owner
                    && owner.IsVisible
                    && !ReferenceEquals(owner, window))
                {
                    window.Owner = owner;
                }

                using var registration = cancellationToken.Register(
                    () => window.Dispatcher.BeginInvoke(window.CancelFromToken));
                try
                {
                    _ = window.ShowDialog();
                    completion.TrySetResult(
                        window.Result ?? new ConfirmationResult(ConfirmationDecision.Denied));
                }
                catch (Exception exception)
                {
                    completion.TrySetResult(new ConfirmationResult(
                        ConfirmationDecision.Denied,
                        exception.Message));
                }
            });
        }
        catch (InvalidOperationException exception)
        {
            completion.TrySetResult(new ConfirmationResult(
                ConfirmationDecision.Denied,
                exception.Message));
        }

        return completion.Task;
    }
}
