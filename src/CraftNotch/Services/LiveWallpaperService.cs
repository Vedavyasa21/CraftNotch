using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace CraftNotch.Services;

/// <summary>
/// Plays a muted looping video behind desktop icons using Windows' WorkerW wallpaper host,
/// and pauses automatically while fullscreen apps cover the screen.
/// </summary>
public sealed class LiveWallpaperService : IDisposable
{
    private Window? _hostWindow;
    private MediaElement? _player;
    private bool _isEnabled;
    private bool _isPausedByOcclusion;
    private string _videoPath = "";

    public string CurrentPath => _videoPath;
    public string StatusText { get; private set; } = "Stopped.";
    public event Action? StatusChanged;

    public void Apply(bool enabled, string? path)
    {
        _isEnabled = enabled;
        _videoPath = path ?? "";

        if (!_isEnabled || string.IsNullOrWhiteSpace(_videoPath) || !File.Exists(_videoPath))
        {
            Stop();
            return;
        }

        EnsureWindow();
        if (_player == null || _hostWindow == null) return;

        try
        {
            var uri = new Uri(_videoPath, UriKind.Absolute);
            if (_player.Source != uri)
            {
                _player.Source = uri;
            }

            if (!_hostWindow.IsVisible)
            {
                _hostWindow.Show();
                AttachBehindDesktopIcons(_hostWindow);
            }

            if (_isPausedByOcclusion)
            {
                _player.Pause();
                StatusText = "Paused under fullscreen window.";
            }
            else
            {
                _player.Play();
                StatusText = "Playing.";
            }
            StatusChanged?.Invoke();
        }
        catch (Exception ex)
        {
            StatusText = $"Unable to play: {ex.Message}";
            StatusChanged?.Invoke();
        }
    }

    public void SetOccluded(bool occluded)
    {
        if (_isPausedByOcclusion == occluded) return;
        _isPausedByOcclusion = occluded;

        if (!_isEnabled || _player == null) return;

        if (occluded)
        {
            _player.Pause();
            StatusText = "Paused under fullscreen window.";
        }
        else
        {
            _player.Play();
            StatusText = "Playing.";
        }
        StatusChanged?.Invoke();
    }

    public void Stop()
    {
        try
        {
            _player?.Stop();
            _player?.Close();
            _hostWindow?.Close();
        }
        catch { }
        _player = null;
        _hostWindow = null;
        StatusText = "Stopped.";
        StatusChanged?.Invoke();
    }

    private void EnsureWindow()
    {
        if (_hostWindow != null) return;

        _player = new MediaElement
        {
            LoadedBehavior = MediaState.Manual,
            UnloadedBehavior = MediaState.Manual,
            IsMuted = true,
            Volume = 0,
            Stretch = Stretch.UniformToFill
        };
        _player.MediaEnded += (_, _) =>
        {
            if (_player == null || !_isEnabled || _isPausedByOcclusion) return;
            _player.Position = TimeSpan.Zero;
            _player.Play();
        };

        _hostWindow = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Focusable = false,
            Background = Brushes.Black,
            Left = 0,
            Top = 0,
            Width = SystemParameters.PrimaryScreenWidth,
            Height = SystemParameters.PrimaryScreenHeight,
            Content = _player
        };
    }

    private static void AttachBehindDesktopIcons(Window window)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);
            }

            IntPtr workerw = IntPtr.Zero;
            EnumWindows((tophandle, _) =>
            {
                IntPtr shell = FindWindowEx(tophandle, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (shell != IntPtr.Zero)
                {
                    workerw = FindWindowEx(IntPtr.Zero, tophandle, "WorkerW", null);
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            if (workerw != IntPtr.Zero)
            {
                SetParent(hwnd, workerw);
            }
            else
            {
                // Fallback: place at bottom of Z-order so it stays behind application windows
                SetWindowPos(hwnd, new IntPtr(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            }
        }
        catch { }
    }

    public void Dispose() => Stop();

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string? windowTitle);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
