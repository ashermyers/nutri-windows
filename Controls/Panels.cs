using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace nutri.Controls;

/// <summary>Lays children out in one row of equal-width cells.</summary>
public sealed partial class UniformRow : Panel
{
    public double Spacing { get; set; } = 6;

    protected override Size MeasureOverride(Size available)
    {
        var n = Children.Count;
        if (n == 0) return new Size(0, 0);
        var width = double.IsInfinity(available.Width) ? n * 80 : available.Width;
        var cell = Math.Max(0, (width - Spacing * (n - 1)) / n);
        double h = 0;
        foreach (var c in Children)
        {
            c.Measure(new Size(cell, available.Height));
            h = Math.Max(h, c.DesiredSize.Height);
        }
        return new Size(width, h);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var n = Children.Count;
        if (n == 0) return final;
        var cell = Math.Max(0, (final.Width - Spacing * (n - 1)) / n);
        for (var i = 0; i < n; i++)
            Children[i].Arrange(new Rect(i * (cell + Spacing), 0, cell, final.Height));
        return final;
    }
}

/// <summary>Flows children left-to-right, wrapping onto new lines.</summary>
public sealed partial class WrapRow : Panel
{
    public double Spacing { get; set; } = 8;

    protected override Size MeasureOverride(Size available)
    {
        double x = 0, y = 0, line = 0, maxW = 0;
        foreach (var c in Children)
        {
            c.Measure(new Size(available.Width, double.PositiveInfinity));
            var d = c.DesiredSize;
            if (x > 0 && x + d.Width > available.Width)
            {
                y += line + Spacing;
                x = 0;
                line = 0;
            }
            x += d.Width + Spacing;
            line = Math.Max(line, d.Height);
            maxW = Math.Max(maxW, x - Spacing);
        }
        return new Size(double.IsInfinity(available.Width) ? maxW : available.Width, y + line);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double x = 0, y = 0, line = 0;
        foreach (var c in Children)
        {
            var d = c.DesiredSize;
            if (x > 0 && x + d.Width > final.Width)
            {
                y += line + Spacing;
                x = 0;
                line = 0;
            }
            c.Arrange(new Rect(x, y, d.Width, d.Height));
            x += d.Width + Spacing;
            line = Math.Max(line, d.Height);
        }
        return final;
    }
}
