using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace CraftNotch.Controls;

/// <summary>
/// Thin horizontal telemetry sparkline with a glowing endpoint dot (CPU / GPU / RAM).
/// </summary>
public class SparklineGraph : FrameworkElement
{
    private readonly List<double> _samples = new(24);

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(SparklineGraph),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, OnValueChanged));

    public static readonly DependencyProperty LineBrushProperty =
        DependencyProperty.Register(nameof(LineBrush), typeof(Brush), typeof(SparklineGraph),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    public SparklineGraph()
    {
        Height = 12;
        for (int i = 0; i < 20; i++) _samples.Add(0);
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not SparklineGraph g) return;
        double v = Math.Clamp((double)e.NewValue, 0, 100);
        if (g._samples.Count >= 20) g._samples.RemoveAt(0);
        g._samples.Add(v);
        g.InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 8 || h < 4 || _samples.Count < 2) return;

        double stepX = (w - 4) / (_samples.Count - 1);
        double maxY = h - 3;
        double minY = 2;

        var geo = new StreamGeometry();
        Point lastPt = new(0, maxY);
        using (var ctx = geo.Open())
        {
            for (int i = 0; i < _samples.Count; i++)
            {
                double x = i * stepX;
                double y = maxY - (_samples[i] / 100.0) * (maxY - minY);
                var pt = new Point(x, y);
                if (i == 0) ctx.BeginFigure(pt, false, false);
                else ctx.LineTo(pt, true, false);
                lastPt = pt;
            }
        }
        geo.Freeze();

        var pen = new Pen(LineBrush, 1.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        dc.DrawGeometry(null, pen, geo);
        dc.DrawEllipse(LineBrush, null, lastPt, 2.2, 2.2);
    }
}
