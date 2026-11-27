using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace CraftNotch.Services;

/// <summary>
/// Reads the desktop behind the island for the glass looks. The reference app
/// excludes its own window from capture (Windows' WDA_EXCLUDEFROMCAPTURE) so the
/// glass never reads itself; we do the same around each read.
/// </summary>
public sealed class GlassSurfaceService : IDisposable
{
    private const uint WdaNone = 0x00000000;
    private const uint WdaExcludeFromCapture = 0x00000011;

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);

    private bool _excluded;

    /// <summary>
    /// Keeps the island out of every screen capture while a glass look is on,
    /// exactly like the reference: glass reads the screen behind it, so Windows
    /// must never feed the island back into itself (and it therefore does not
    /// appear in the user's screenshots either, which the reference documents).
    /// </summary>
    public void SetCaptureExclusion(IntPtr hwnd, bool exclude)
    {
        if (hwnd == IntPtr.Zero || _excluded == exclude) return;

        _excluded = SetWindowDisplayAffinity(hwnd, exclude ? WdaExcludeFromCapture : WdaNone) && exclude;
    }

    /// <summary>
    /// Captures a screen rectangle at a fraction of its size. Downsampling is
    /// what gives the frost its softness; the blur pass finishes it.
    /// </summary>
    public BitmapSource? Capture(Rect deviceRect, double downscale)
    {
        int sourceWidth = (int)Math.Round(deviceRect.Width);
        int sourceHeight = (int)Math.Round(deviceRect.Height);
        int width = Math.Max(4, (int)Math.Round(deviceRect.Width / downscale));
        int height = Math.Max(4, (int)Math.Round(deviceRect.Height / downscale));

        if (sourceWidth < 4 || sourceHeight < 4) return null;

        try
        {
            using var full = new Bitmap(sourceWidth, sourceHeight, PixelFormat.Format32bppPArgb);
            using (var graphics = Graphics.FromImage(full))
            {
                graphics.CopyFromScreen((int)deviceRect.X, (int)deviceRect.Y, 0, 0, full.Size,
                    CopyPixelOperation.SourceCopy);
            }

            using var small = new Bitmap(full, width, height);
            IntPtr handle = small.GetHbitmap();
            try
            {
                var source = Imaging.CreateBitmapSourceFromHBitmap(
                    handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                source.Freeze();
                return source;
            }
            finally
            {
                DeleteObject(handle);
            }
        }
        catch
        {
            return null;
        }
    }

    public void Dispose() => _excluded = false;
}
