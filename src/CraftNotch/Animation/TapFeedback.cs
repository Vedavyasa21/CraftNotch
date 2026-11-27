using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace CraftNotch.Animation;

/// <summary>
/// The reference app answers a press with a tiny damped bounce: a 60 ms attack
/// and then a decaying oscillation. This applies that curve to any element it is
/// given, using one shared frame pump.
/// </summary>
public static class TapFeedback
{
    private const double Amount = 0.035;

    private sealed class State
    {
        public readonly ScaleTransform Scale = new(1, 1);
        public double StartedAt;
    }

    private static readonly Dictionary<UIElement, State> Active = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static bool _pumping;

    /// <summary>Pulses the element once. No-op when motion is reduced.</summary>
    public static void Pulse(UIElement element)
    {
        if (Motion.ReduceMotion) return;

        if (!Active.TryGetValue(element, out var state))
        {
            state = new State();
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = state.Scale;
            Active[element] = state;
        }

        state.StartedAt = Clock.Elapsed.TotalSeconds;
        StartPump();
    }

    /// <summary>Finds the closest button under the pointer and pulses it.</summary>
    public static void PulseFromSource(object? originalSource)
    {
        if (Motion.ReduceMotion || originalSource is not DependencyObject source) return;

        DependencyObject? node = source;
        for (int depth = 0; depth < 6 && node != null; depth++)
        {
            if (node is ButtonBase button)
            {
                Pulse(button);
                return;
            }

            node = node is Visual or Visual3D
                ? VisualTreeHelper.GetParent(node)
                : (node is FrameworkContentElement content ? content.Parent : null);
        }
    }

    private static void StartPump()
    {
        if (_pumping) return;
        _pumping = true;
        CompositionTarget.Rendering += OnFrame;
    }

    private static void OnFrame(object? sender, EventArgs e)
    {
        double now = Clock.Elapsed.TotalSeconds;
        List<UIElement>? finished = null;

        foreach (var pair in Active)
        {
            double age = now - pair.Value.StartedAt;
            double pulse = Motion.Pulse(age);

            if (age > 0.45)
            {
                (finished ??= new List<UIElement>()).Add(pair.Key);
                pair.Value.Scale.ScaleX = 1;
                pair.Value.Scale.ScaleY = 1;
                continue;
            }

            pair.Value.Scale.ScaleX = 1 + Amount * pulse;
            pair.Value.Scale.ScaleY = 1 + Amount * pulse;
        }

        if (finished == null) return;

        foreach (var element in finished) Active.Remove(element);
        if (Active.Count == 0)
        {
            _pumping = false;
            CompositionTarget.Rendering -= OnFrame;
        }
    }
}
