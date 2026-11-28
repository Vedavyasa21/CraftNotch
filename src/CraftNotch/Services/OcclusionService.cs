using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace CraftNotch.Services;

public class OcclusionService : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly uint _ownPid = (uint)Environment.ProcessId;
    private bool _isCurrentlyFullscreen;
    private bool _isCurrentlyMaximized;

    public bool IsFullscreenActive => _isCurrentlyFullscreen;
    public bool IsMaximizedActive => _isCurrentlyMaximized;
    public bool Enabled { get; set; } = true;

    public event EventHandler<bool>? FullscreenChanged;
    public event EventHandler<bool>? MaximizedChanged;

    public OcclusionService()
    {
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _timer.Tick += Timer_Tick;
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    private void Timer_Tick(object? sender, EventArgs e)
    {
        (bool isFs, bool isMax) = ProbeForegroundWindow();

        if (Enabled && isFs != _isCurrentlyFullscreen)
        {
            _isCurrentlyFullscreen = isFs;
            FullscreenChanged?.Invoke(this, isFs);
        }
        else if (!Enabled && _isCurrentlyFullscreen)
        {
            _isCurrentlyFullscreen = false;
            FullscreenChanged?.Invoke(this, false);
        }

        if (isMax != _isCurrentlyMaximized)
        {
            _isCurrentlyMaximized = isMax;
            MaximizedChanged?.Invoke(this, isMax);
        }
    }

    private (bool IsFullscreen, bool IsMaximized) ProbeForegroundWindow()
    {
        try
        {
            IntPtr hWnd = Win32Helper.GetForegroundWindow();
            if (hWnd == IntPtr.Zero) return (false, false);

            if (hWnd == Win32Helper.GetDesktopWindow() || hWnd == Win32Helper.GetShellWindow())
                return (false, false);

            Win32Helper.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == _ownPid) return (false, false);

            var sb = new StringBuilder(64);
            Win32Helper.GetClassName(hWnd, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                return (false, false);

            IntPtr monitor = Win32Helper.MonitorFromWindow(hWnd, Win32Helper.MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero) return (false, false);

            var mi = new Win32Helper.MONITORINFO { cbSize = Marshal.SizeOf<Win32Helper.MONITORINFO>() };
            if (!Win32Helper.GetMonitorInfo(monitor, ref mi)) return (false, false);

            if (!Win32Helper.GetWindowRect(hWnd, out var rect)) return (false, false);

            bool zoomed = Win32Helper.IsZoomed(hWnd);

            // True fullscreen covers the entire physical monitor (including taskbar area)
            bool coversMonitor = rect.Left <= mi.rcMonitor.Left &&
                                 rect.Top <= mi.rcMonitor.Top &&
                                 rect.Right >= mi.rcMonitor.Right &&
                                 rect.Bottom >= mi.rcMonitor.Bottom;

            bool isFullscreen = coversMonitor && !zoomed;
            bool isMaximized = zoomed || isFullscreen;
            return (isFullscreen, isMaximized);
        }
        catch
        {
            return (false, false);
        }
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}
