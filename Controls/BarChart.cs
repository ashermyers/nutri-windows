using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace nutri.Controls;

public sealed record BarPoint(string Label, double? Value, string Tooltip, bool Incomplete = false, bool Highlight = false);

/// <summary>
/// A lightweight column chart with rounded bars, an optional dashed goal line and
/// sparse x-axis labels. Bars over the goal use <see cref="OverBrush"/>; days with
/// missing data are drawn hatched-light so "unknown" never reads as "zero".
/// </summary>
public sealed partial class BarChart : Grid
{
    private readonly Canvas _canvas = new();
    private IReadOnlyList<BarPoint> _points = [];
    private double? _goal;

    public Brush? BarBrush { get; set; }
    public Brush? OverBrush { get; set; }
    public string Unit { get; set; } = "";

    /// <summary>Raised when a bar is clicked, with its index.</summary>
    public event EventHandler<int>? BarClicked;

    public BarChart()
    {
        Children.Add(_canvas);
        SizeChanged += (_, _) => Redraw();
        ActualThemeChanged += (_, _) => Redraw();
    }

    public void SetData(IReadOnlyList<BarPoint> points, double? goal)
    {
        _points = points;
        _goal = goal;
        Redraw();
    }

    private Brush Res(string key) => nutri.Services.ThemeRes.Brush(this, key);

    private void Redraw()
    {
        _canvas.Children.Clear();
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0 || _points.Count == 0) return;

        const double axisH = 22, topPad = 18, leftPad = 44;
        var plotH = h - axisH - topPad;
        var plotW = w - leftPad;
        var max = Math.Max(_points.Max(p => p.Value ?? 0), _goal ?? 0);
        if (max <= 0) max = 1;
        max = NiceCeiling(max * 1.08);

        // Gridlines + y labels
        for (var i = 0; i <= 4; i++)
        {
            var v = max * i / 4;
            var y = topPad + plotH - plotH * i / 4;
            _canvas.Children.Add(new Line
            {
                X1 = leftPad, X2 = w, Y1 = y, Y2 = y,
                Stroke = Res("DividerStrokeColorDefaultBrush"),
                StrokeThickness = 1,
            });
            var label = new TextBlock
            {
                Text = Services.Format.Number(v),
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                Foreground = Res("TextFillColorTertiaryBrush"),
                Width = leftPad - 8,
                TextAlignment = TextAlignment.Right,
            };
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, y - 9);
            _canvas.Children.Add(label);
        }

        var slot = plotW / _points.Count;
        var barW = Math.Clamp(slot * 0.62, 3, 44);
        var labelEvery = Math.Max(1, (int)Math.Ceiling(_points.Count / (plotW / 52)));

        for (var i = 0; i < _points.Count; i++)
        {
            var p = _points[i];
            var x = leftPad + slot * i + (slot - barW) / 2;
            var value = p.Value ?? 0;
            var barH = Math.Max(value > 0 ? 3 : 0, plotH * value / max);
            var over = _goal is > 0 && value > _goal * 1.1;

            var hit = new Border
            {
                Width = slot,
                Height = plotH + topPad,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Tag = i,
            };
            ToolTipService.SetToolTip(hit, p.Tooltip);
            hit.Tapped += (s, _) => BarClicked?.Invoke(this, (int)((FrameworkElement)s).Tag);
            Canvas.SetLeft(hit, leftPad + slot * i);
            Canvas.SetTop(hit, 0);

            var bar = new Border
            {
                Width = barW,
                Height = barH,
                CornerRadius = new CornerRadius(Math.Min(6, barW / 2), Math.Min(6, barW / 2), 2, 2),
                Background = over ? OverBrush ?? Res("SystemFillColorCautionBrush") : BarBrush ?? Res("AccentFillColorDefaultBrush"),
                Opacity = p.Incomplete ? 0.55 : p.Highlight ? 1 : 0.9,
                IsHitTestVisible = false,
            };
            if (p.Highlight)
            {
                bar.BorderBrush = Res("TextFillColorPrimaryBrush");
                bar.BorderThickness = new Thickness(0, 0, 0, 0);
            }
            Canvas.SetLeft(bar, x);
            Canvas.SetTop(bar, topPad + plotH - barH);
            _canvas.Children.Add(bar);
            _canvas.Children.Add(hit);

            if (i % labelEvery == 0 || i == _points.Count - 1)
            {
                var tl = new TextBlock
                {
                    Text = p.Label,
                    Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    Foreground = p.Highlight ? Res("TextFillColorPrimaryBrush") : Res("TextFillColorSecondaryBrush"),
                    FontWeight = p.Highlight ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                    Width = Math.Max(slot, 48),
                    TextAlignment = TextAlignment.Center,
                };
                Canvas.SetLeft(tl, leftPad + slot * i + slot / 2 - tl.Width / 2);
                Canvas.SetTop(tl, topPad + plotH + 4);
                _canvas.Children.Add(tl);
            }
        }

        if (_goal is > 0)
        {
            var gy = topPad + plotH - plotH * _goal.Value / max;
            _canvas.Children.Add(new Line
            {
                X1 = leftPad, X2 = w, Y1 = gy, Y2 = gy,
                Stroke = Res("TextFillColorSecondaryBrush"),
                StrokeThickness = 1.5,
                StrokeDashArray = [4, 3],
                IsHitTestVisible = false,
            });
            var gl = new Border
            {
                Background = Res("SolidBackgroundFillColorTertiaryBrush"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 2),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = $"Goal {Services.Format.Number(_goal)} {Unit}".Trim(),
                    Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    Foreground = Res("TextFillColorSecondaryBrush"),
                },
            };
            gl.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(gl, w - gl.DesiredSize.Width);
            Canvas.SetTop(gl, Math.Max(0, gy - gl.DesiredSize.Height - 2));
            _canvas.Children.Add(gl);
        }
    }

    private static double NiceCeiling(double v)
    {
        var mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var m in new[] { 1, 1.5, 2, 2.5, 3, 4, 5, 6, 8, 10 })
            if (m * mag >= v) return m * mag;
        return 10 * mag;
    }
}
