using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CraftNotch.Controls;

public enum ChromeEdge
{
    Top,
    Bottom
}

/// <summary>
/// The island's surface. In Island mode it is a rounded rectangle floating off the edge.
/// In Notch mode it hangs from the screen edge and its outer corners curve back into that
/// edge with concave fillets, the way a hardware notch merges with its bezel.
/// </summary>
public class IslandChrome : Decorator
{
    private const double Kappa = 0.5522847498307936; // cubic approximation of a quarter circle

    public static readonly DependencyProperty FillProperty =
        DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(IslandChrome),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty =
        DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(IslandChrome),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(IslandChrome),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CornerProperty =
        DependencyProperty.Register(nameof(Corner), typeof(double), typeof(IslandChrome),
            new FrameworkPropertyMetadata(18.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty NotchProperty =
        DependencyProperty.Register(nameof(Notch), typeof(bool), typeof(IslandChrome),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EdgeProperty =
        DependencyProperty.Register(nameof(Edge), typeof(ChromeEdge), typeof(IslandChrome),
            new FrameworkPropertyMetadata(ChromeEdge.Top, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FlareProperty =
        DependencyProperty.Register(nameof(Flare), typeof(double), typeof(IslandChrome),
            new FrameworkPropertyMetadata(8.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public double Corner
    {
        get => (double)GetValue(CornerProperty);
        set => SetValue(CornerProperty, value);
    }

    public bool Notch
    {
        get => (bool)GetValue(NotchProperty);
        set => SetValue(NotchProperty, value);
    }

    public ChromeEdge Edge
    {
        get => (ChromeEdge)GetValue(EdgeProperty);
        set => SetValue(EdgeProperty, value);
    }

    public double Flare
    {
        get => (double)GetValue(FlareProperty);
        set => SetValue(FlareProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        var geometry = BuildGeometry(new Size(ActualWidth, ActualHeight));
        if (geometry == null) return;

        Pen? pen = Stroke != null && StrokeThickness > 0 ? new Pen(Stroke, StrokeThickness) : null;
        dc.DrawGeometry(Fill, pen, geometry);
    }

    /// <summary>
    /// Content is clipped to the surface itself, so while the island is mid-flight
    /// nothing spills past the rounded edge or the notch flare. The clip sits on
    /// the child, not on this element, so the drop shadow is never trimmed.
    /// </summary>
    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = base.ArrangeOverride(finalSize);

        if (Child != null)
        {
            Child.Clip = BuildGeometry(finalSize);
        }

        return size;
    }

    private Geometry? BuildGeometry(Size size)
    {
        double w = size.Width;
        double h = size.Height;
        if (w < 1 || h < 1) return null;

        double r = Math.Clamp(Corner, 0, Math.Min(w, h) / 2);

        var geometry = new StreamGeometry();

        if (!Notch)
        {
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(r, 0), true, true);
                ctx.LineTo(new Point(w - r, 0), true, false);
                ctx.ArcTo(new Point(w, r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(w, h - r), true, false);
                ctx.ArcTo(new Point(w - r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(r, h), true, false);
                ctx.ArcTo(new Point(0, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(0, r), true, false);
                ctx.ArcTo(new Point(r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            }
        }
        else
        {
            double f = Math.Clamp(Flare, 0, Math.Min(w / 4, h / 2));

            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(0, 0), true, true);

                // Concave fillet: from the screen edge down into the pod's left flank.
                ctx.BezierTo(
                    new Point(0, f * Kappa),
                    new Point(f - f * Kappa, f),
                    new Point(f, f), true, false);

                ctx.LineTo(new Point(f, h - r), true, false);
                ctx.ArcTo(new Point(f + r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(w - f - r, h), true, false);
                ctx.ArcTo(new Point(w - f, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(w - f, f), true, false);

                // Mirrored fillet back out to the edge.
                ctx.BezierTo(
                    new Point(w - f + f * Kappa, f),
                    new Point(w, f * Kappa),
                    new Point(w, 0), true, false);
            }
        }

        if (Notch && Edge == ChromeEdge.Bottom)
        {
            geometry.Transform = new MatrixTransform(new Matrix(1, 0, 0, -1, 0, h));
        }

        geometry.Freeze();
        return geometry;
    }
}
