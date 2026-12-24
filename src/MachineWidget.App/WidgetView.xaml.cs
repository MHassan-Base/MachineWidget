using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MachineWidget.App;

public partial class WidgetView : UserControl
{
    public WidgetView()
    {
        InitializeComponent();
        DataContextChanged += (_, change) =>
        {
            if (change.OldValue is WidgetViewModel before) before.PropertyChanged -= OnWidgetChanged;
            if (change.NewValue is not WidgetViewModel widget) return;
            widget.PropertyChanged += OnWidgetChanged;
            ShowMode(widget.Mode);
        };
    }

    /// <summary>Raised when the person takes hold of the widget to move it.</summary>
    public event EventHandler? Grabbed;

    private void OnWidgetChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(WidgetViewModel.Mode)) ShowMode(((WidgetViewModel)sender!).Mode);
    }

    private void ShowMode(WidgetMode mode)
    {
        var isPill = mode == WidgetMode.Pill;
        CardPanel.Visibility = isPill ? Visibility.Collapsed : Visibility.Visible;
        SidePanel.Visibility = mode == WidgetMode.More ? Visibility.Visible : Visibility.Collapsed;
        PillPanel.Visibility = isPill ? Visibility.Visible : Visibility.Collapsed;
        Surface.CornerRadius = new CornerRadius(isPill ? 15 : 18);
        Header.CornerRadius = new CornerRadius(18, mode == WidgetMode.More ? 0 : 18, 0, 0);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (DataContext is WidgetViewModel { Settings: { IsRecording: true } settings })
        {
            // Alt combinations arrive as a system key.
            settings.Press(Keyboard.Modifiers, e.Key == Key.System ? e.SystemKey : e.Key);
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>Looking elsewhere ends the wait for a new shortcut, or the old one would stay switched off.</summary>
    protected override void OnIsKeyboardFocusWithinChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsKeyboardFocusWithinChanged(e);
        if (!IsKeyboardFocusWithin && DataContext is WidgetViewModel widget) widget.Settings.StopRecording();
    }

    private void Grab(object sender, MouseButtonEventArgs e) => Grabbed?.Invoke(this, EventArgs.Empty);
}
