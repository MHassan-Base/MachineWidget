using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MachineWidget.App;

/// <summary>A rounded bar that fills, with the largest app's part in a stronger colour.</summary>
public sealed class Gauge : FrameworkElement
{
    /// <summary>Smaller changes jump, so an idle PC does not keep the renderer awake.</summary>
    private const double WorthAnimating = 0.02;
    private const int FrameRate = 30;
    private static readonly Duration Glide = TimeSpan.FromSeconds(0.8);

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(double), typeof(Gauge), new PropertyMetadata(0.0, (d, e) => ((Gauge)d).MoveTo((double)e.NewValue)));

    private static readonly DependencyProperty ShownProperty = Painted("Shown", 0.0);
    public static readonly DependencyProperty TopShareProperty = Painted(nameof(TopShare), 0.0);
    public static readonly DependencyProperty TrackProperty = Painted<Brush?>(nameof(Track), null);
    public static readonly DependencyProperty LowProperty = Painted<Brush?>(nameof(Low), null);
    public static readonly DependencyProperty HighProperty = Painted<Brush?>(nameof(High), null);
    public static readonly DependencyProperty RadiusProperty = Painted(nameof(Radius), 9.0);
    public static readonly DependencyProperty IsVerticalProperty = Painted(nameof(IsVertical), false);

    public double Fill { get => (double)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public double TopShare { get => (double)GetValue(TopShareProperty); set => SetValue(TopShareProperty, value); }
    public Brush? Track { get => (Brush?)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public Brush? Low { get => (Brush?)GetValue(LowProperty); set => SetValue(LowProperty, value); }
    public Brush? High { get => (Brush?)GetValue(HighProperty); set => SetValue(HighProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    public bool IsVertical { get => (bool)GetValue(IsVerticalProperty); set => SetValue(IsVerticalProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        var all = new Rect(RenderSize);
        drawing.PushClip(new RectangleGeometry(all, Radius, Radius));
        drawing.DrawRectangle(Track, null, all);
        var shown = (double)GetValue(ShownProperty);
        drawing.DrawRectangle(Low, null, Part(shown));
        drawing.DrawRectangle(High, null, Part(shown * TopShare));
        drawing.Pop();
    }

    private Rect Part(double share) => IsVertical
        ? new Rect(0, ActualHeight * (1 - share), ActualWidth, ActualHeight * share)
        : new Rect(0, 0, ActualWidth * share, ActualHeight);

    private void MoveTo(double fill)
    {
        var from = (double)GetValue(ShownProperty);
        var animate = IsVisible && IsLoaded && SystemParameters.ClientAreaAnimation && Math.Abs(fill - from) > WorthAnimating;
        SetValue(ShownProperty, fill);
        if (!animate)
        {
            BeginAnimation(ShownProperty, null);
            return;
        }

        var glide = new DoubleAnimation(from, fill, Glide, FillBehavior.Stop);
        Timeline.SetDesiredFrameRate(glide, FrameRate);
        BeginAnimation(ShownProperty, glide);
    }

    private static DependencyProperty Painted<T>(string name, T value) => DependencyProperty.Register(
        name, typeof(T), typeof(Gauge), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));
}
