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

    /// <summary>Raised after the person has moved the widget.</summary>
    public event EventHandler? Dragged;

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

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        Window.GetWindow(this)?.DragMove();
        Dragged?.Invoke(this, EventArgs.Empty);
    }
}
