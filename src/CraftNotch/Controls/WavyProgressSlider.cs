using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CraftNotch.Controls;

/// <summary>
/// NotchPixel-style wavy music scrubber: played portion is an animated sine wave,
/// unplayed portion is a flat translucent line, separated by a vertical white pill.
/// </summary>
public class WavyProgressSlider : FrameworkElement
{
    private readonly DispatcherTimer _waveTimer;
    private double _phase;
    private double _amplitude;
    private bool _dragging;

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(double), typeof(WavyProgressSlider),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(WavyProgressSlider),
            new PropertyMetadata(100.0));

    public static readonly DependencyProperty IsPlayingProperty =
        DependencyProperty.Register(nameof(IsPlaying), typeof(bool), typeof(WavyProgressSlider),
            new FrameworkPropertyMetadata(false, OnIsPlayingChanged));

    public static readonly DependencyProperty WaveBrushProperty =
        DependencyProperty.Register(nameof(WaveBrush), typeof(Brush), typeof(WavyProgressSlider),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(255, 102, 102)), FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public bool IsPlaying { get => (bool)GetValue(IsPlayingProperty); set => SetValue(IsPlayingProperty, value); }
    public Brush WaveBrush { get => (Brush)GetValue(WaveBrushProperty); set => SetValue(WaveBrushProperty, value); }

    public event EventHandler<double>? SeekCompleted;

    public WavyProgressSlider()
    {
        Height = 18;
        Cursor = Cursors.Hand;
        _waveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _waveTimer.Tick += (_, _) =>
        {
            double targetAmp = IsPlaying ? 2.5 : 0.0;
            _amplitude += (targetAmp - _amplitude) * 0.22;
            if (IsPlaying) _phase += 0.16;
            InvalidateVisual();
            if (!IsPlaying && _amplitude < 0.05)
            {
                _amplitude = 0;
                _waveTimer.Stop();
            }
        };
        Loaded += (_, _) =>
        {
            if (IsPlaying)
            {
                _amplitude = 2.5;
                _waveTimer.Start();
                InvalidateVisual();
            }
        };
    }

    private static void OnIsPlayingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WavyProgressSlider slider)
        {
            if (e.NewValue is true && slider._amplitude < 0.2)
                slider._amplitude = 2.5;
            slider._waveTimer.Start();
            slider.InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _dragging = true;
        CaptureMouse();
        UpdateFromMouse(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) UpdateFromMouse(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_dragging)
        {
            _dragging = false;
            ReleaseMouseCapture();
            UpdateFromMouse(e.GetPosition(this).X);
            SeekCompleted?.Invoke(this, Value);
            e.Handled = true;
        }
    }

    private void UpdateFromMouse(double x)
    {
        double w = Math.Max(1, ActualWidth);
        double pct = Math.Clamp(x / w, 0, 1);
        Value = pct * Maximum;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 8 || h < 4) return;

        double midY = h / 2.0;
        double pct = Maximum > 0 ? Math.Clamp(Value / Maximum, 0, 1) : 0;
        double thumbX = Math.Clamp(w * pct, 2, w - 2);

        // Unplayed flat track on right
        if (thumbX < w - 2)
        {
            var trackPen = new Pen(new SolidColorBrush(Color.FromArgb(64, 255, 255, 255)), 2.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            dc.DrawLine(trackPen, new Point(thumbX + 3, midY), new Point(w, midY));
        }

        // Played wavy line on left
        if (thumbX > 3)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                double amp = IsPlaying ? Math.Max(2.2, _amplitude) : _amplitude;
                ctx.BeginFigure(new Point(0, midY + Math.Sin(_phase) * amp * 0.2), false, false);
                const double step = 2.5;
                for (double x = step; x <= thumbX - 3; x += step)
                {
                    double edgeFade = Math.Min(1.0, Math.Min(x / 8.0, (thumbX - x) / 6.0));
                    double y = midY + Math.Sin(x * 0.34 - _phase) * amp * edgeFade;
                    ctx.LineTo(new Point(x, y), true, false);
                }
                ctx.LineTo(new Point(thumbX - 2, midY), true, false);
            }
            geo.Freeze();

            var wavePen = new Pen(WaveBrush, 2.2)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            dc.DrawGeometry(null, wavePen, geo);
        }

        // Crisp vertical white pill thumb
        dc.DrawRoundedRectangle(Brushes.White, null, new Rect(thumbX - 1.5, midY - 5.5, 3, 11), 1.5, 1.5);
    }
}
