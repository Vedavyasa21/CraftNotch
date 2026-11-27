using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CraftNotch.Controls;

/// <summary>
/// NotchPixel-style 56x120 vertical pill slider whose bottom-up white fill
/// tracks Value (0..100). Supports click, drag, and mouse wheel adjustments.
/// </summary>
public class VerticalSliderTile : FrameworkElement
{
    private bool _dragging;

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(VerticalSliderTile),
            new FrameworkPropertyMetadata(50.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(double), typeof(VerticalSliderTile),
            new PropertyMetadata(0.0));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(VerticalSliderTile),
            new PropertyMetadata(100.0));

    public static readonly DependencyProperty IconDataProperty =
        DependencyProperty.Register(nameof(IconData), typeof(Geometry), typeof(VerticalSliderTile),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DimmedProperty =
        DependencyProperty.Register(nameof(Dimmed), typeof(bool), typeof(VerticalSliderTile),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Geometry? IconData { get => (Geometry?)GetValue(IconDataProperty); set => SetValue(IconDataProperty, value); }
    public bool Dimmed { get => (bool)GetValue(DimmedProperty); set => SetValue(DimmedProperty, value); }

    public VerticalSliderTile()
    {
        Width = 56;
        Height = 120;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _dragging = true;
        CaptureMouse();
        UpdateFromPoint(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) UpdateFromPoint(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragging)
        {
            _dragging = false;
            ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        double step = (Maximum - Minimum) * 0.05;
        Value = Math.Clamp(Value + (e.Delta > 0 ? step : -step), Minimum, Maximum);
        e.Handled = true;
    }

    private void UpdateFromPoint(Point pt)
    {
        double h = Math.Max(1, ActualHeight);
        double pct = Math.Clamp(1.0 - pt.Y / h, 0.0, 1.0);
        Value = Math.Round(Minimum + pct * (Maximum - Minimum));
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 4 || h < 4) return;

        var rect = new Rect(0, 0, w, h);
        var trackClip = new RectangleGeometry(rect, 18, 18);
        trackClip.Freeze();

        var trackBrush = new SolidColorBrush(Color.FromArgb(IsMouseOver ? (byte)32 : (byte)22, 255, 255, 255));
        dc.DrawRoundedRectangle(trackBrush, null, rect, 18, 18);

        double range = Math.Max(1, Maximum - Minimum);
        double pct = Math.Clamp((Value - Minimum) / range, 0, 1);

        if (pct > 0.001)
        {
            dc.PushClip(trackClip);
            double fillH = h * pct;
            var fillBrush = Dimmed
                ? new SolidColorBrush(Color.FromArgb(85, 255, 255, 255))
                : new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
            dc.DrawRectangle(fillBrush, null, new Rect(0, h - fillH, w, fillH));
            dc.Pop();
        }

        if (IconData != null)
        {
            bool iconOnWhite = pct > 0.28 && !Dimmed;
            var iconBrush = iconOnWhite
                ? new SolidColorBrush(Color.FromRgb(14, 16, 22))
                : new SolidColorBrush(Color.FromArgb(225, 246, 248, 251));
            var pen = new Pen(iconBrush, 2.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };

            dc.PushTransform(new TranslateTransform((w - 18) / 2.0, h - 30));
            dc.PushTransform(new ScaleTransform(18.0 / 24.0, 18.0 / 24.0));
            dc.DrawGeometry(null, pen, IconData);
            dc.Pop();
            dc.Pop();
        }
    }
}
