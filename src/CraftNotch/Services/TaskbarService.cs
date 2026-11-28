using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CraftNotch.Models;

namespace CraftNotch.Services;

/// <summary>
/// Tracks pinned and running top-level Windows apps for CraftNotch's floating dock taskbar
/// and optionally toggles visibility of the native Windows taskbar (always restored on exit).
/// </summary>
public sealed class TaskbarService : IDisposable
{
    private const int DWMWA_CLOAKED = 14;
    private const int GWL_STYLE = -16;
    private const long WS_VISIBLE = 0x10000000L;
    private const int WM_GETICON = 0x007F;
    private const int ICON_BIG = 1;
    private const int ICON_SMALL2 = 2;

    private readonly DispatcherTimer _refreshTimer;
    private readonly Dictionary<string, ImageSource> _iconCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly uint _ownPid = (uint)Environment.ProcessId;
    private readonly SettingsService _settingsService;
    private bool _windowsTaskbarHiddenByUs;

    public ObservableCollection<TaskbarAppItem> Apps { get; } = new();
    public string TimeText => DateTime.Now.ToString("h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
    public string DateText => DateTime.Now.ToString("M/d/yyyy", System.Globalization.CultureInfo.InvariantCulture);

    public event Action? ClockTicked;

    public TaskbarService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        EnsureDefaultPins();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _refreshTimer.Tick += (_, _) =>
        {
            RefreshApps();
            ClockTicked?.Invoke();
        };
    }

    public void Start()
    {
        RefreshApps();
        _refreshTimer.Start();
        SetWindowsTaskbarVisible(!_settingsService.Settings.HideWindowsTaskbar);
    }

    public void ApplySettings(AppSettings settings)
    {
        SetWindowsTaskbarVisible(!settings.HideWindowsTaskbar);
        RefreshApps();
    }

    public void RefreshApps()
    {
        var runningByExe = new Dictionary<string, (IntPtr Hwnd, string Title, bool Active, ImageSource? Icon)>(StringComparer.OrdinalIgnoreCase);
        var extraRunning = new List<(IntPtr Hwnd, string Title, string Path, bool Active, ImageSource? Icon)>();
        IntPtr fg = Win32Helper.GetForegroundWindow();

        EnumWindows((hwnd, _) =>
        {
            if (hwnd == IntPtr.Zero || !IsTaskbarWindow(hwnd)) return true;

            Win32Helper.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == _ownPid) return true;

            string title = GetWindowTextSafe(hwnd);
            if (string.IsNullOrWhiteSpace(title)) return true;

            string exe = TryGetProcessPath(pid);
            ImageSource? icon = GetIconForWindowOrExe(hwnd, exe);
            bool isActive = hwnd == fg;

            if (!string.IsNullOrWhiteSpace(exe))
            {
                if (!runningByExe.ContainsKey(exe))
                {
                    runningByExe[exe] = (hwnd, title, isActive, icon);
                }
                else if (isActive)
                {
                    runningByExe[exe] = (hwnd, title, true, icon ?? runningByExe[exe].Icon);
                }
            }
            else
            {
                extraRunning.Add((hwnd, title, "", isActive, icon));
            }
            return true;
        }, IntPtr.Zero);

        var next = new List<TaskbarAppItem>();
        var usedExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string pin in _settingsService.Settings.PinnedTaskbarApps)
        {
            if (string.IsNullOrWhiteSpace(pin) || !File.Exists(pin)) continue;
            usedExes.Add(pin);

            if (runningByExe.TryGetValue(pin, out var run))
            {
                next.Add(new TaskbarAppItem
                {
                    Hwnd = run.Hwnd,
                    Title = run.Title,
                    ExecutablePath = pin,
                    Icon = run.Icon ?? GetIconForExe(pin),
                    IsActive = run.Active,
                    IsPinned = true
                });
            }
            else
            {
                next.Add(new TaskbarAppItem
                {
                    Hwnd = IntPtr.Zero,
                    Title = Path.GetFileNameWithoutExtension(pin),
                    ExecutablePath = pin,
                    Icon = GetIconForExe(pin),
                    IsActive = false,
                    IsPinned = true
                });
            }
        }

        foreach (var kv in runningByExe)
        {
            if (usedExes.Contains(kv.Key)) continue;
            next.Add(new TaskbarAppItem
            {
                Hwnd = kv.Value.Hwnd,
                Title = kv.Value.Title,
                ExecutablePath = kv.Key,
                Icon = kv.Value.Icon,
                IsActive = kv.Value.Active,
                IsPinned = false
            });
            if (next.Count >= 12) break;
        }

        foreach (var extra in extraRunning)
        {
            if (next.Count >= 12) break;
            next.Add(new TaskbarAppItem
            {
                Hwnd = extra.Hwnd,
                Title = extra.Title,
                ExecutablePath = extra.Path,
                Icon = extra.Icon,
                IsActive = extra.Active,
                IsPinned = false
            });
        }

        Apps.Clear();
        foreach (var item in next) Apps.Add(item);
    }

    public void ActivateOrLaunch(TaskbarAppItem item)
    {
        if (item.Hwnd != IntPtr.Zero && IsWindow(item.Hwnd))
        {
            if (item.IsActive && !Win32Helper.IsIconic(item.Hwnd))
            {
                Win32Helper.ShowWindow(item.Hwnd, Win32Helper.SW_MINIMIZE);
            }
            else
            {
                if (Win32Helper.IsIconic(item.Hwnd))
                    Win32Helper.ShowWindow(item.Hwnd, Win32Helper.SW_RESTORE);
                Win32Helper.SetForegroundWindow(item.Hwnd);
            }
            RefreshApps();
            return;
        }

        if (!string.IsNullOrWhiteSpace(item.ExecutablePath) && File.Exists(item.ExecutablePath))
        {
            try
            {
                Process.Start(new ProcessStartInfo(item.ExecutablePath) { UseShellExecute = true });
            }
            catch { }
        }
    }

    public void TogglePin(TaskbarAppItem item)
    {
        if (string.IsNullOrWhiteSpace(item.ExecutablePath)) return;
        var pins = _settingsService.Settings.PinnedTaskbarApps;
        int idx = pins.FindIndex(p => string.Equals(p, item.ExecutablePath, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0) pins.RemoveAt(idx);
        else pins.Add(item.ExecutablePath);
        _settingsService.Save();
        RefreshApps();
    }

    public static void OpenStartMenu()
    {
        try
        {
            // VK_LWIN press+release opens the Windows Start menu reliably
            const byte VK_LWIN = 0x5B;
            const uint KEYEVENTF_KEYUP = 0x0002;
            Win32Helper.keybd_event(VK_LWIN, 0, 0, UIntPtr.Zero);
            Win32Helper.keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }
        catch { }
    }

    public void SetWindowsTaskbarVisible(bool visible)
    {
        try
        {
            IntPtr tray = Win32Helper.FindWindow("Shell_TrayWnd", null);
            if (tray != IntPtr.Zero)
            {
                Win32Helper.ShowWindow(tray, visible ? Win32Helper.SW_SHOW : Win32Helper.SW_HIDE);
            }
            IntPtr sec = Win32Helper.FindWindow("Shell_SecondaryTrayWnd", null);
            if (sec != IntPtr.Zero)
            {
                Win32Helper.ShowWindow(sec, visible ? Win32Helper.SW_SHOW : Win32Helper.SW_HIDE);
            }
            _windowsTaskbarHiddenByUs = !visible;
        }
        catch { }
    }

    private void EnsureDefaultPins()
    {
        if (_settingsService.Settings.PinnedTaskbarApps.Count > 0) return;

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string[] candidates =
        {
            Path.Combine(winDir, "explorer.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe")
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path) && _settingsService.Settings.PinnedTaskbarApps.Count < 4)
                _settingsService.Settings.PinnedTaskbarApps.Add(path);
        }
    }

    private ImageSource? GetIconForWindowOrExe(IntPtr hwnd, string exePath)
    {
        if (!string.IsNullOrWhiteSpace(exePath) && _iconCache.TryGetValue(exePath, out var cached))
            return cached;

        // Prefer crisp executable shell icon first (avoids tiny tab badges on browsers like Edge)
        ImageSource? exeIcon = GetIconForExe(exePath);
        if (exeIcon != null) return exeIcon;

        try
        {
            IntPtr hIcon = SendMessage(hwnd, WM_GETICON, new IntPtr(ICON_BIG), IntPtr.Zero);
            if (hIcon == IntPtr.Zero) hIcon = SendMessage(hwnd, WM_GETICON, new IntPtr(ICON_SMALL2), IntPtr.Zero);
            if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(hwnd, -14); // GCLP_HICON

            if (hIcon != IntPtr.Zero)
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                src.Freeze();
                if (!string.IsNullOrWhiteSpace(exePath)) _iconCache[exePath] = src;
                return src;
            }
        }
        catch { }

        return null;
    }

    private ImageSource? GetIconForExe(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath)) return null;
        if (_iconCache.TryGetValue(exePath, out var cached)) return cached;

        try
        {
            using Icon? ico = Icon.ExtractAssociatedIcon(exePath);
            if (ico != null)
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                src.Freeze();
                _iconCache[exePath] = src;
                return src;
            }
        }
        catch { }

        return null;
    }

    private static bool IsTaskbarWindow(IntPtr hwnd)
    {
        if (!Win32Helper.IsWindowVisible(hwnd)) return false;
        if (GetWindow(hwnd, 4 /* GW_OWNER */) != IntPtr.Zero) return false;

        long ex = Win32Helper.GetWindowLongPtr(hwnd, Win32Helper.GWL_EXSTYLE).ToInt64();
        if ((ex & Win32Helper.WS_EX_TOOLWINDOW) != 0) return false;

        long style = Win32Helper.GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        if ((style & WS_VISIBLE) == 0) return false;

        if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;

        var cls = new StringBuilder(64);
        Win32Helper.GetClassName(hwnd, cls, cls.Capacity);
        string name = cls.ToString();
        if (name is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow")
            return false;

        return true;
    }

    private static string GetWindowTextSafe(IntPtr hwnd)
    {
        int len = GetWindowTextLength(hwnd);
        if (len <= 0) return "";
        var sb = new StringBuilder(len + 1);
        GetWindowText(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string TryGetProcessPath(uint pid)
    {
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            return proc.MainModule?.FileName ?? "";
        }
        catch
        {
            return "";
        }
    }

    public void Dispose()
    {
        _refreshTimer.Stop();
        if (_windowsTaskbarHiddenByUs)
        {
            SetWindowsTaskbarVisible(true);
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
    private static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
}
