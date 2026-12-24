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
        PillPanel.Visibility = isPill ? Visibility.Visible : Visibility.Collapsed;
        Surface.CornerRadius = new CornerRadius(isPill ? 15 : 18);
    }

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        Window.GetWindow(this)?.DragMove();
        Dragged?.Invoke(this, EventArgs.Empty);
    }
}
