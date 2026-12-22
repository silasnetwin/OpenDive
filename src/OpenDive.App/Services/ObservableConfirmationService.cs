using OpenDive.Core.Automation;

namespace OpenDive.App.Services;

/// <summary>
/// Decorates the confirmation gate so the pill can display that an action is
/// waiting for the user while the modal dialog is open. The decision stays with
/// the wrapped service; this type never approves anything by itself.
/// </summary>
public sealed class ObservableConfirmationService : IConfirmationService
{
    private readonly IConfirmationService _inner;

    public ObservableConfirmationService(IConfirmationService inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public event EventHandler<ConfirmationRequest>? ConfirmationRequested;

    public event EventHandler<ConfirmationResult>? ConfirmationResolved;

    public async Task<ConfirmationResult> ConfirmAsync(
        ConfirmationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ConfirmationRequested?.Invoke(this, request);
        ConfirmationResult result;
        try
        {
            result = await _inner.ConfirmAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = new ConfirmationResult(ConfirmationDecision.Cancelled);
            ConfirmationResolved?.Invoke(this, result);
            throw;
        }
        catch (Exception exception)
        {
            result = new ConfirmationResult(ConfirmationDecision.Denied, exception.Message);
            ConfirmationResolved?.Invoke(this, result);
            throw;
        }

        ConfirmationResolved?.Invoke(this, result);
        return result;
    }
}
