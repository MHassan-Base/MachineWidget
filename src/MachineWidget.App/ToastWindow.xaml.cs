using System.Windows;

namespace MachineWidget.App;

/// <summary>The stack of pop-ups in the bottom-right corner. It exists on screen only while something is open.</summary>
public partial class ToastWindow : Window
{
    private const double BottomGap = 16;

    public ToastWindow(AlertPresenter presenter)
    {
        InitializeComponent();
        DataContext = presenter;
        SourceInitialized += (_, _) => ToolWindow.Apply(this, neverActive: true);
        SizeChanged += (_, _) =>
        {
            StayInCorner();
            TellArea();
        };
        // Opening the window in the middle of a change would draw the new alert twice: once for the window, once for the change.
        presenter.Open.CollectionChanged += (_, _) => Dispatcher.BeginInvoke(() => ShowWhen(presenter.Open.Count > 0));
    }

    /// <summary>Raised when the pop-ups cover another part of the screen, or none.</summary>
    public event EventHandler? AreaChanged;

    /// <summary>The part of the screen the pop-ups cover, in physical pixels, or null while none is open.</summary>
    public Rect? Area { get; private set; }

    private void ShowWhen(bool hasAlerts)
    {
        if (hasAlerts) Show();
        else Hide();
        TellArea();
    }

    private void TellArea()
    {
        Rect? area = IsVisible ? WindowBounds.Of(this) : null;
        if (area == Area) return;
        Area = area;
        AreaChanged?.Invoke(this, EventArgs.Empty);
    }

    private void StayInCorner()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth;
        Top = area.Bottom - ActualHeight - BottomGap;
    }
}
