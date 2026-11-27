using System;
using System.Runtime.InteropServices;

namespace CraftNotch.Services;

/// <summary>
/// Software dimming and warm-tint ("night light") through the display gamma ramp.
/// No extra packages, no admin rights, and it works on every monitor Windows exposes.
/// </summary>
public class BrightnessService : IDisposable
{
    private double _brightness = 100;
    private bool _nightLight;
    private bool _disposed;

    public double Brightness => _brightness;
    public bool NightLight => _nightLight;

    public void Initialize(double brightness, bool nightLight)
    {
        _brightness = Math.Clamp(brightness, 20, 100);
        _nightLight = nightLight;
        Apply();
    }

    public void SetBrightness(double percent)
    {
        _brightness = Math.Clamp(percent, 20, 100);
        Apply();
    }

    public void SetNightLight(bool on)
    {
        _nightLight = on;
        Apply();
    }

    private void Apply()
    {
        try
        {
            IntPtr dc = GetDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return;

            var ramp = new ushort[768];
            double scale = Math.Clamp(_brightness / 100.0, 0.05, 1.0);

            // Slightly soften the low end while dimming so text stays legible.
            double gamma = scale < 0.5 ? 1.15 : 1.0;

            double[] tint = _nightLight ? new[] { 1.0, 0.88, 0.70 } : new[] { 1.0, 1.0, 1.0 };
            double tintScale = _nightLight ? 0.96 : 1.0;

            for (int channel = 0; channel < 3; channel++)
            {
                for (int i = 0; i < 256; i++)
                {
                    double normalized = Math.Pow(i / 255.0, gamma);
                    double value = normalized * 65535.0 * scale * tintScale * tint[channel];
                    ramp[channel * 256 + i] = (ushort)Math.Clamp(value, 0, 65535);
                }
            }

            SetDeviceGammaRamp(dc, ramp);
            ReleaseDC(IntPtr.Zero, dc);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BrightnessService] {ex.Message}");
        }
    }

    public void Restore()
    {
        _brightness = 100;
        _nightLight = false;
        Apply();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Restore();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);
}
