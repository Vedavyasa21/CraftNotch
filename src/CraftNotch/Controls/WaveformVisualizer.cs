using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace CraftNotch.Controls;

public class WaveformVisualizer : FrameworkElement
{
    private const int BarCount = 4;

    private readonly DispatcherTimer _timer;
    private readonly Random _rand = new();
    private readonly double[] _currentHeights = new double[BarCount];
    private readonly double[] _targetHeights = new double[BarCount];
    private double _phase;
    private double _decayingPeak;

    public static readonly DependencyProperty IsPlayingProperty =
        DependencyProperty.Register(nameof(IsPlaying), typeof(bool), typeof(WaveformVisualizer),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnIsPlayingChanged));

    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        set => SetValue(IsPlayingProperty, value);
    }

    /// <summary>Live output peak (0..1) from the CoreAudio meter.</summary>
    public static readonly DependencyProperty PeakProperty =
        DependencyProperty.Register(nameof(Peak), typeof(double), typeof(WaveformVisualizer),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Peak
    {
        get => (double)GetValue(PeakProperty);
        set => SetValue(PeakProperty, value);
    }

    public static readonly DependencyProperty BarBrushProperty =
        DependencyProperty.Register(nameof(BarBrush), typeof(Brush), typeof(WaveformVisualizer),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(59, 227, 166)), FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush BarBrush
    {
        get => (Brush)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public WaveformVisualizer()
    {
        Width = 24;
        Height = 16;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += OnTick;
    }

    private static void OnIsPlayingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not WaveformVisualizer viz) return;
        if ((bool)e.NewValue) viz._timer.Start();
        else viz._timer.Stop();
        viz.InvalidateVisual();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _phase += 0.22;
        _decayingPeak = Math.Max(Peak, _decayingPeak * 0.72);

        for (int i = 0; i < BarCount; i++)
        {
            if (IsPlaying)
            {
                double wave = Math.Abs(Math.Sin(_phase + i * 1.15));
                double live = _decayingPeak * 15.0;
                _targetHeights[i] = 3 + Math.Max(live * (0.55 + wave * 0.65), wave * 4.5) + _rand.NextDouble() * 1.5;
            }
            else
            {
                _targetHeights[i] = 3;
            }

            _currentHeights[i] += (_targetHeights[i] - _currentHeights[i]) * 0.4;
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        const double barWidth = 2.6;
        const double gap = 2.6;
        double totalWidth = BarCount * barWidth + (BarCount - 1) * gap;
        double startX = (ActualWidth - totalWidth) / 2;

        for (int i = 0; i < BarCount; i++)
        {
            double h = Math.Clamp(_currentHeights[i], 2.2, ActualHeight);
            double x = startX + i * (barWidth + gap);
            double y = (ActualHeight - h) / 2;
            dc.DrawRoundedRectangle(BarBrush, null, new Rect(x, y, barWidth, h), barWidth / 2, barWidth / 2);
        }
    }
}
