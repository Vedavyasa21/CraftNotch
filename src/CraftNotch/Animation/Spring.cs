using System;
using System.Windows;

namespace CraftNotch.Animation;

/// <summary>
/// A spring described the way the reference app describes it: how long one full
/// oscillation takes, and how damped it is. 1.0 is critically damped (no overshoot),
/// anything below bounces once and settles.
/// </summary>
public readonly record struct SpringPreset(double Period, double Damping)
{
    /// <summary>Opening the card: a short, slight overshoot.</summary>
    public static readonly SpringPreset Open = new(0.42, 0.8);

    /// <summary>Every other shape change: no bounce at all.</summary>
    public static readonly SpringPreset Settle = new(0.45, 1.0);

    /// <summary>Small pops (HUD, chips, artwork).</summary>
    public static readonly SpringPreset Pop = new(0.38, 0.8);

    public static readonly SpringPreset Soft = new(0.4, 0.85);
    public static readonly SpringPreset Snap = new(0.3, 1.0);
}

/// <summary>
/// Closed-form damped harmonic oscillator, damped-follow style. Frame-rate
/// independent: the exact position is evaluated from the elapsed time, so the
/// motion is identical at 30, 60 or 144 Hz.
/// </summary>
public sealed class SpringValue
{
    private const double MaxStepSeconds = 0.25; // beyond this a frame is a hitch: just catch up
    private const double RestDistance = 0.05;   // DIPs
    private const double RestVelocity = 1.0;    // DIPs per second

    private double _target;
    private double _value;
    private double _velocity;

    public SpringValue(double initial, SpringPreset preset)
    {
        _value = initial;
        _target = initial;
        Preset = preset;
        IsSettled = true;
    }

    public SpringPreset Preset { get; set; }
    public double Value => _value;
    public double Target => _target;
    public bool IsSettled { get; private set; }

    /// <summary>Moves toward a new target with the current preset.</summary>
    public void MoveTo(double target)
    {
        if (_target.Equals(target)) return;
        _target = target;
        IsSettled = false;
    }

    /// <summary>Jumps straight to a value, killing any motion.</summary>
    public void JumpTo(double value)
    {
        _value = value;
        _target = value;
        _velocity = 0;
        IsSettled = true;
    }

    /// <summary>Advances by a frame's delta time and returns the new position.</summary>
    public double Step(double dt)
    {
        if (IsSettled || dt <= 0) return _value;

        if (dt > MaxStepSeconds)
        {
            JumpTo(_target);
            return _value;
        }

        double omega = 2 * Math.PI / Preset.Period;
        double zeta = Preset.Damping;
        double x0 = _value - _target;
        double v0 = _velocity;
        double offset;
        double velocity;

        if (zeta < 0.999)
        {
            double damped = omega * Math.Sqrt(1 - zeta * zeta);
            double decay = Math.Exp(-zeta * omega * dt);
            double cos = Math.Cos(damped * dt);
            double sin = Math.Sin(damped * dt);
            double coefficient = (v0 + zeta * omega * x0) / damped;

            offset = decay * (x0 * cos + coefficient * sin);
            velocity = decay * ((-zeta * omega * x0 + damped * coefficient) * cos +
                                (-zeta * omega * coefficient - damped * x0) * sin);
        }
        else if (zeta <= 1.001)
        {
            double decay = Math.Exp(-omega * dt);
            double coefficient = v0 + omega * x0;

            offset = decay * (x0 + coefficient * dt);
            velocity = decay * (coefficient - omega * (x0 + coefficient * dt));
        }
        else
        {
            double root = omega * Math.Sqrt(zeta * zeta - 1);
            double slow = -zeta * omega + root;
            double fast = -zeta * omega - root;
            double a = (v0 - fast * x0) / (slow - fast);
            double b = x0 - a;
            double decaySlow = Math.Exp(slow * dt);
            double decayFast = Math.Exp(fast * dt);

            offset = a * decaySlow + b * decayFast;
            velocity = a * slow * decaySlow + b * fast * decayFast;
        }

        _value = _target + offset;
        _velocity = velocity;

        if (Math.Abs(offset) < RestDistance && Math.Abs(velocity) < RestVelocity)
        {
            _value = _target;
            _velocity = 0;
            IsSettled = true;
        }

        return _value;
    }
}

/// <summary>Motion rules shared by the island and its controls.</summary>
public static class Motion
{
    /// <summary>
    /// True when motion should be reduced: the reference app follows Windows'
    /// "Animation effects" switch, and offers its own toggle on top of that.
    /// </summary>
    public static bool ReduceMotion { get; set; }

    /// <summary>1.0 is Smooth; Quick takes about a third less time.</summary>
    public static double Speed { get; set; } = 1.0;

    /// <summary>Exponential follow, frame-rate independent (rate in 1/s).</summary>
    public static double Follow(double current, double target, double rate, double dt)
    {
        if (ReduceMotion) return target;
        return current + (target - current) * (1 - Math.Exp(-dt * rate));
    }

    /// <summary>
    /// The reference app's tap pulse: a 60 ms attack, then a damped oscillation
    /// at 18 rad/s for 450 ms. Returns 0 when there is no pulse.
    /// </summary>
    public static double Pulse(double ageSeconds)
    {
        if (ageSeconds < 0 || ageSeconds > 0.45) return 0;
        if (ageSeconds < 0.06) return ageSeconds / 0.06;
        double t = ageSeconds - 0.06;
        return Math.Exp(-t / 0.09) * Math.Cos(t * 18);
    }

    /// <summary>Reads Windows' own animation-effects switch.</summary>
    public static bool WindowsAnimationsOff()
    {
        try
        {
            return !SystemParameters.ClientAreaAnimation;
        }
        catch
        {
            return false;
        }
    }
}
