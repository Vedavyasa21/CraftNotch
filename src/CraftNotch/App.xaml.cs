using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CraftNotch.Models;

namespace CraftNotch;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            LogCrash("AppDomain", args.ExceptionObject as Exception);
        };

        DispatcherUnhandledException += (s, args) =>
        {
            LogCrash("Dispatcher", args.Exception);
            args.Handled = true;
        };

        if (e.Args.Length >= 2 && string.Equals(e.Args[0], "--verify-shots", StringComparison.OrdinalIgnoreCase))
        {
            RunVerificationShots(e.Args[1]);
            return;
        }

        var win = new MainWindow();
        win.Show();
    }

    private void RunVerificationShots(string outputDir)
    {
        Directory.CreateDirectory(outputDir);

        var main = new MainWindow
        {
            ShowActivated = false,
            ShowInTaskbar = false,
            Left = -3200,
            Top = -3200
        };
        main.Show();

        // Populate realistic preview data without touching persisted user settings
        main.ViewModel.SettingsService.Settings.Look = IslandLook.Glass;
        main.ViewModel.SettingsService.Settings.CornerRoundness = 100;
        main.ViewModel.Weather = new WeatherInfo
        {
            Condition = "Partly Cloudy",
            Temperature = "23°",
            HighLow = "H 27° L 19°"
        };
        main.ViewModel.Media = new MediaInfo
        {
            Title = "Neon Harbor",
            Artist = "Kavi Rao",
            SourceApp = "Spotify.exe",
            IsPlaying = true,
            Duration = TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(33),
            Position = TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(6),
            Thumbnail = CreateSampleAlbumArt()
        };

        main.ViewModel.ClipboardService.History.Insert(0, new ClipboardItem
        {
            Content = "dotnet build CraftNotch.slnx -c Release",
            Timestamp = DateTime.Now.AddMinutes(-20)
        });
        main.ViewModel.ClipboardService.History.Insert(0, new ClipboardItem
        {
            Content = "#3BE3A6",
            Timestamp = DateTime.Now.AddMinutes(-12)
        });
        main.ViewModel.ClipboardService.History.Insert(0, new ClipboardItem
        {
            Content = "Remember to pick up espresso beans on the way back.",
            Timestamp = DateTime.Now.AddMinutes(-5)
        });
        main.ViewModel.ClipboardService.History.Insert(0, new ClipboardItem
        {
            Content = "https://github.com/Vedavyasa21/CraftNotch",
            Timestamp = DateTime.Now.AddMinutes(-2),
            IsPinned = true
        });
        main.ViewModel.SelectedClipFilter = ClipFilter.Text;
        main.ViewModel.SelectedClipFilter = ClipFilter.All;

        FlushUi();
        main.PrepareVerificationFrame(IslandMode.Expanded, CardPanel.Widgets);
        FlushUi();
        SaveVisualPng(main.IslandChromeVisual, Path.Combine(outputDir, "island-widgets.png"), pad: 24);

        main.ViewModel.Media = new MediaInfo
        {
            Title = "Neon Harbor",
            Artist = "Kavi Rao",
            SourceApp = "Spotify.exe",
            IsPlaying = true,
            Duration = TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(33),
            Position = TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(6),
            Thumbnail = CreateSampleAlbumArt()
        };
        main.PrepareVerificationFrame(IslandMode.Expanded, CardPanel.Media);
        FlushUi();
        SaveVisualPng(main.IslandChromeVisual, Path.Combine(outputDir, "island-media.png"), pad: 24);

        main.ViewModel.Media = new MediaInfo();
        main.PrepareVerificationFrame(IslandMode.Expanded, CardPanel.Media);
        FlushUi();
        SaveVisualPng(main.IslandChromeVisual, Path.Combine(outputDir, "island-media-empty.png"), pad: 24);

        main.PrepareVerificationFrame(IslandMode.Expanded, CardPanel.Clipboard);
        FlushUi();
        SaveVisualPng(main.IslandChromeVisual, Path.Combine(outputDir, "island-clipboard.png"), pad: 24);

        main.ViewModel.TriggerHud("🔇", "Microphone muted", "", 0, notify: false, kind: "MicOff");
        FlushUi();
        main.PrepareVerificationFrame(IslandMode.Hud, CardPanel.Media);
        FlushUi();
        SaveVisualPng(main.IslandChromeVisual, Path.Combine(outputDir, "island-hud-mic.png"), pad: 20);

        main.ViewModel.TriggerHud("🔊", "Volume", "72%", 72, notify: false, kind: "Volume");
        FlushUi();
        main.PrepareVerificationFrame(IslandMode.Hud, CardPanel.Media);
        FlushUi();
        SaveVisualPng(main.IslandChromeVisual, Path.Combine(outputDir, "island-hud-vol.png"), pad: 20);

        main.ViewModel.Taskbar.RefreshApps();
        var taskbarWin = new TaskbarWindow(main.ViewModel, main.ViewModel.Taskbar)
        {
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -3200,
            Top = -3200
        };
        taskbarWin.Show();
        FlushUi();
        SaveVisualPng(taskbarWin, Path.Combine(outputDir, "taskbar-dock.png"));
        taskbarWin.Close();

        var settingsWin = new SettingsWindow(main.ViewModel.SettingsService, main.ViewModel.DeckServer, main.ViewModel.LiveWallpaper)
        {
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -3200,
            Top = -3200
        };
        settingsWin.Show();

        settingsWin.SelectSection("Appearance");
        FlushUi();
        SaveVisualPng(settingsWin, Path.Combine(outputDir, "settings-appearance.png"));

        settingsWin.SelectSection("Taskbar");
        FlushUi();
        SaveVisualPng(settingsWin, Path.Combine(outputDir, "settings-taskbar.png"));

        settingsWin.SelectSection("Wallpaper");
        FlushUi();
        SaveVisualPng(settingsWin, Path.Combine(outputDir, "settings-wallpaper.png"));

        settingsWin.SelectSection("Widgets");
        FlushUi();
        SaveVisualPng(settingsWin, Path.Combine(outputDir, "settings-widgets.png"));

        settingsWin.Close();

        var clockWidget = new DesktopWidgetWindow(main.ViewModel, "Clock", -3200, -3200)
        {
            ShowActivated = false,
            ShowInTaskbar = false
        };
        clockWidget.Show();
        FlushUi();
        SaveVisualPng(clockWidget, Path.Combine(outputDir, "desktop-widget-clock.png"));
        clockWidget.Close();

        main.Close();
        Shutdown(0);
    }

    private static void FlushUi()
    {
        var frame = new DispatcherFrame();
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new DispatcherOperationCallback(_ =>
        {
            frame.Continue = false;
            return null;
        }), null);
        Dispatcher.PushFrame(frame);
    }

    private static void SaveVisualPng(FrameworkElement element, string filePath, double pad = 0)
    {
        element.UpdateLayout();
        int w = Math.Max(1, (int)Math.Ceiling(element.ActualWidth + pad * 2));
        int h = Math.Max(1, (int)Math.Ceiling(element.ActualHeight + pad * 2));
        var rtb = new RenderTargetBitmap(w * 2, h * 2, 192, 192, PixelFormats.Pbgra32);

        // Backdrop rectangle so semi-transparent glass contrasts clearly in inspection screenshots
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var bg = new LinearGradientBrush(Color.FromRgb(12, 22, 42), Color.FromRgb(28, 16, 36), 35);
            dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null,
                new Rect(pad, pad, element.ActualWidth, element.ActualHeight));
        }

        rtb.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(filePath);
        enc.Save(fs);
    }

    private static BitmapSource CreateSampleAlbumArt()
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var bg = new LinearGradientBrush(Color.FromRgb(255, 118, 62), Color.FromRgb(176, 32, 118), 45);
            dc.DrawRectangle(bg, null, new Rect(0, 0, 128, 128));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 210, 92)), null, new Point(64, 58), 26, 26);
        }
        var rtb = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    private static void LogCrash(string source, Exception? ex)
    {
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
        File.AppendAllText(logPath, $"[{DateTime.Now}] [{source}] {ex?.ToString()}\n\n");
    }
}
