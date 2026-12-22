using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using OpenDive.App.ViewModels;

namespace OpenDive.App.Views;

public partial class PillWindow : Window
{
    private readonly PillViewModel _viewModel;
    private bool _allowClose;

    public PillWindow(PillViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();
        DataContext = _viewModel;
        _viewModel.HideRequested += OnHideRequested;
    }

    public event EventHandler? PositionChanged;

    public void ShowPill()
    {
        if (!IsVisible)
        {
            Show();
        }
    }

    public void ActivatePill()
    {
        Activate();
        PromptBox.Focus();
        Keyboard.Focus(PromptBox);
    }

    public void PrepareForShutdown() => _allowClose = true;

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    private void OnHideRequested(object? sender, EventArgs e) => Hide();

    private void OnDragHandleMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        try
        {
            DragMove();
            PositionChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (InvalidOperationException)
        {
            // DragMove can race with losing the mouse capture; the next drag works normally.
        }
    }

    private void OnPromptKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            return;
        }

        if (_viewModel.RunCommand.CanExecute(null))
        {
            _viewModel.RunCommand.Execute(null);
        }

        e.Handled = true;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            // The confirmation gate must stay visible until it is decided or times out.
            if (_viewModel.IsAwaitingConfirmation)
            {
                e.Handled = true;
                return;
            }

            Hide();
            e.Handled = true;
        }
    }
}
