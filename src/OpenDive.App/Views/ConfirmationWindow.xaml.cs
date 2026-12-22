using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using OpenDive.Core.Automation;

namespace OpenDive.App.Views;

public partial class ConfirmationWindow : Window
{
    private readonly ConfirmationRequest _request;
    private readonly DispatcherTimer _timer;
    private DateTimeOffset _deadline;

    public ConfirmationWindow(ConfirmationRequest request)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        InitializeComponent();
        DataContext = _request;
        ConfigureRiskBadge();
        _deadline = DateTimeOffset.UtcNow + (_request.Timeout ?? TimeSpan.FromSeconds(30));
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Normal, OnTimerTick, Dispatcher);
        Loaded += OnLoaded;
        Closed += (_, _) => _timer.Stop();
    }

    public ConfirmationResult? Result { get; private set; }

    public void CancelFromToken()
    {
        if (!IsVisible)
        {
            return;
        }

        Result = new ConfirmationResult(ConfirmationDecision.Cancelled);
        Close();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        DenyButton.Focus();
        _timer.Start();
        UpdateTimeoutText();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (DateTimeOffset.UtcNow >= _deadline)
        {
            Result = new ConfirmationResult(ConfirmationDecision.TimedOut);
            Close();
            return;
        }

        UpdateTimeoutText();
    }

    private void UpdateTimeoutText()
    {
        var remaining = _deadline - DateTimeOffset.UtcNow;
        TimeoutText.Text = remaining <= TimeSpan.Zero
            ? "Zeit abgelaufen – Aktion wird abgelehnt."
            : $"Zeitlimit: {Math.Ceiling(remaining.TotalSeconds):F0}s – Standard ist Ablehnen.";
    }

    private void OnApproveClick(object sender, RoutedEventArgs e)
    {
        Result = new ConfirmationResult(ConfirmationDecision.Approved);
        Close();
    }

    private void OnDenyClick(object sender, RoutedEventArgs e)
    {
        Result = new ConfirmationResult(ConfirmationDecision.Denied);
        Close();
    }

    private void ConfigureRiskBadge()
    {
        var (background, label) = _request.Risk switch
        {
            ActionRisk.Low => (Color.FromRgb(22, 78, 99), "Niedrig"),
            ActionRisk.Medium => (Color.FromRgb(30, 64, 175), "Mittel"),
            ActionRisk.High => (Color.FromRgb(154, 52, 18), "Hoch"),
            _ => (Color.FromRgb(127, 29, 29), "Kritisch"),
        };
        RiskBadge.Background = new SolidColorBrush(background);
        RiskText.Text = label;
    }
}
