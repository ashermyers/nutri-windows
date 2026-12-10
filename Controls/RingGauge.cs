using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace nutri.Controls;

/// <summary>
/// A circular progress ring with rounded caps, drawn with an ArcSegment so it
/// scales crisply at any DPI. Content placed inside is centered in the ring.
/// </summary>
public sealed partial class RingGauge : Grid
{
    private readonly Ellipse _track = new();
    private readonly Path _arc = new() { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    private readonly Path _overflow = new() { StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };

    public RingGauge()
    {
        Children.Add(_track);
        Children.Add(_arc);
        Children.Add(_overflow);
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) =>
        {
            _track.Stroke ??= nutri.Services.ThemeRes.Brush(this, "ControlStrokeColorDefaultBrush");
            Redraw();
        };
    }

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(RingGauge), new PropertyMetadata(0d, OnChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(RingGauge), new PropertyMetadata(100d, OnChanged));

    public static readonly DependencyProperty ThicknessProperty =
        DependencyProperty.Register(nameof(Thickness), typeof(double), typeof(RingGauge), new PropertyMetadata(14d, OnChanged));

    public static readonly DependencyProperty ArcBrushProperty =
        DependencyProperty.Register(nameof(ArcBrush), typeof(Brush), typeof(RingGauge), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty OverflowBrushProperty =
        DependencyProperty.Register(nameof(OverflowBrush), typeof(Brush), typeof(RingGauge), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty TrackBrushProperty =
        DependencyProperty.Register(nameof(TrackBrush), typeof(Brush), typeof(RingGauge), new PropertyMetadata(null, OnChanged));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public Brush? ArcBrush { get => (Brush?)GetValue(ArcBrushProperty); set => SetValue(ArcBrushProperty, value); }
    public Brush? OverflowBrush { get => (Brush?)GetValue(OverflowBrushProperty); set => SetValue(OverflowBrushProperty, value); }
    public Brush? TrackBrush { get => (Brush?)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((RingGauge)d).Redraw();

    private void Redraw()
    {
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        var t = Thickness;
        var r = (size - t) / 2;
        var center = new Point(ActualWidth / 2, ActualHeight / 2);

        _track.Width = _track.Height = size - t;
        _track.StrokeThickness = t;
        if (TrackBrush is not null) _track.Stroke = TrackBrush;
        _track.HorizontalAlignment = HorizontalAlignment.Center;
        _track.VerticalAlignment = VerticalAlignment.Center;

        var ratio = Maximum > 0 ? Math.Max(0, Value / Maximum) : 0;
        _arc.Stroke = ArcBrush ?? nutri.Services.ThemeRes.Brush(this, "AccentFillColorDefaultBrush");
        _arc.StrokeThickness = t;
        _arc.Data = ArcGeometry(center, r, Math.Min(ratio, 0.9999));
        _arc.Visibility = ratio > 0.001 ? Visibility.Visible : Visibility.Collapsed;

        _overflow.Stroke = OverflowBrush ?? _arc.Stroke;
        _overflow.StrokeThickness = t;
        var over = ratio - 1;
        _overflow.Data = ArcGeometry(center, r, Math.Min(over, 0.9999));
        _overflow.Visibility = over > 0.001 ? Visibility.Visible : Visibility.Collapsed;

        // Keep children added in XAML (the center label) above the drawing.
        foreach (var child in Children.Skip(3)) Canvas.SetZIndex((UIElement)child, 1);
    }

    private static PathGeometry ArcGeometry(Point c, double r, double fraction)
    {
        var angle = fraction * 2 * Math.PI;
        var start = new Point(c.X, c.Y - r);
        var end = new Point(c.X + r * Math.Sin(angle), c.Y - r * Math.Cos(angle));
        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new Size(r, r),
            IsLargeArc = fraction > 0.5,
            SweepDirection = SweepDirection.Clockwise,
        });
        var g = new PathGeometry();
        g.Figures.Add(figure);
        return g;
    }
}
