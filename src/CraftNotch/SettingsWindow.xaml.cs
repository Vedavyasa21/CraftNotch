using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CraftNotch.Models;
using CraftNotch.Services;
using Microsoft.Win32;

namespace CraftNotch;

public partial class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly DeckServerService? _deckService;
    private readonly LiveWallpaperService? _wallpaperService;
    private readonly DispatcherTimer _saveDebounce;
    private string _selectedWallpaperPath = "";
    private bool _isLoaded;

    private readonly Dictionary<string, (string Title, FrameworkElement Page, RadioButton Nav)> _pages;

    public event EventHandler<AppSettings>? SettingsApplied;

    public SettingsWindow(
        SettingsService settingsService,
        DeckServerService? deckService,
        LiveWallpaperService? wallpaperService = null)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _deckService = deckService;
        _wallpaperService = wallpaperService;

        _saveDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _saveDebounce.Tick += (_, _) =>
        {
            _saveDebounce.Stop();
            CommitAndApply();
        };

        _pages = new Dictionary<string, (string, FrameworkElement, RadioButton)>(StringComparer.OrdinalIgnoreCase)
        {
            ["General"] = ("General", PageGeneral, NavGeneral),
            ["Accessibility"] = ("Accessibility", PageAccessibility, NavAccessibility),
            ["Appearance"] = ("Appearance", PageAppearance, NavAppearance),
            ["Island"] = ("Island", PageIsland, NavIsland),
            ["Taskbar"] = ("Taskbar", PageTaskbar, NavTaskbar),
            ["Panels"] = ("Panels", PagePanels, NavPanels),
            ["Widgets"] = ("Widgets", PageWidgets, NavWidgets),
            ["Wallpaper"] = ("Wallpaper", PageWallpaper, NavWallpaper),
            ["Calls"] = ("Calls", PageCalls, NavCalls),
            ["Streaming"] = ("Streaming", PageStreaming, NavStreaming),
            ["Gaming"] = ("Gaming", PageGaming, NavGaming),
            ["Agents"] = ("AI agents", PageAgents, NavAgents),
            ["Tools"] = ("Tools", PageTools, NavTools),
            ["Keys"] = ("Keys", PageKeys, NavKeys),
            ["About"] = ("About", PageAbout, NavAbout),
        };

        // Any radio or checkbox toggle applies live immediately, matching NotchPixel
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(OnAnyToggleChanged));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(OnAnyToggleChanged));

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        LoadValues();
        _isLoaded = true;
        UpdatePreview();
        UpdateWallpaperUi();
    }

    public void SelectSection(string key)
    {
        if (!_pages.TryGetValue(key, out var entry)) return;

        foreach (var item in _pages.Values)
            item.Page.Visibility = Visibility.Collapsed;

        entry.Page.Visibility = Visibility.Visible;
        entry.Nav.IsChecked = true;
        TxtPageTitle.Text = entry.Title;
        MainScroll.ScrollToTop();
    }

    private void LoadValues()
    {
        var settings = _settingsService.Settings;

        if (settings.Shape == IslandShape.Notch) RbNotch.IsChecked = true;
        else RbIsland.IsChecked = true;

        if (settings.Edge == IslandEdge.Bottom || settings.Position == IslandPosition.Bottom)
            RbBottom.IsChecked = true;
        else
            RbTop.IsChecked = true;

        switch (settings.Position)
        {
            case IslandPosition.Left: RbLeft.IsChecked = true; break;
            case IslandPosition.Right: RbRight.IsChecked = true; break;
            default: RbCenter.IsChecked = true; break;
        }

        switch (settings.IdleFace)
        {
            case IdleFaceKind.Time: RbFaceTime.IsChecked = true; break;
            case IdleFaceKind.Date: RbFaceDate.IsChecked = true; break;
            case IdleFaceKind.Weather: RbFaceWeather.IsChecked = true; break;
            case IdleFaceKind.Battery: RbFaceBattery.IsChecked = true; break;
            case IdleFaceKind.SystemStats: RbFaceStats.IsChecked = true; break;
            case IdleFaceKind.Countdown: RbFaceCountdown.IsChecked = true; break;
            case IdleFaceKind.Pet: RbFacePet.IsChecked = true; break;
            case IdleFaceKind.Clean: RbFaceClean.IsChecked = true; break;
            default: RbFaceTimeWeather.IsChecked = true; break;
        }

        switch (settings.PetKind)
        {
            case PetKind.Dog: RbPetDog.IsChecked = true; break;
            case PetKind.Bunny: RbPetBunny.IsChecked = true; break;
            default: RbPetCat.IsChecked = true; break;
        }

        switch (settings.Look)
        {
            case IslandLook.PureBlack: RbLookPureBlack.IsChecked = true; break;
            case IslandLook.Graphite: RbLookGraphite.IsChecked = true; break;
            case IslandLook.Glass: RbLookGlass.IsChecked = true; break;
            case IslandLook.Acrylic: RbLookAcrylic.IsChecked = true; break;
            case IslandLook.Rose: RbLookRose.IsChecked = true; break;
            case IslandLook.Lavender: RbLookLavender.IsChecked = true; break;
            case IslandLook.Peach: RbLookPeach.IsChecked = true; break;
            case IslandLook.Sakura: RbLookSakura.IsChecked = true; break;
            case IslandLook.CandyGlass: RbLookCandy.IsChecked = true; break;
            default: RbLookBlack.IsChecked = true; break;
        }

        SldCorners.Value = Math.Clamp(settings.CornerRoundness, 0, 100);
        TxtCornersVal.Text = $"{(int)SldCorners.Value}%";

        SldGlassBlur.Value = Math.Clamp(settings.GlassBlur, 0, 40);
        TxtGlassBlurVal.Text = $"{(int)SldGlassBlur.Value}";

        if (settings.MotionSpeed == MotionSpeed.Quick) RbMotionQuick.IsChecked = true;
        else RbMotionSmooth.IsChecked = true;
        ChkReduceMotion.IsChecked = settings.ReduceMotion;
        ChkAccessibilityReduceMotion.IsChecked = settings.ReduceMotion;

        ChkTaskbarEnabled.IsChecked = settings.TaskbarEnabled;
        ChkTaskbarHideMax.IsChecked = settings.TaskbarHideOverMaximized;
        ChkTaskbarShowAllTray.IsChecked = settings.TaskbarShowAllTrayIcons;
        ChkHideWindowsTaskbar.IsChecked = settings.HideWindowsTaskbar;

        ChkPet.IsChecked = settings.VirtualPetEnabled;
        ChkWaveform.IsChecked = settings.AudioVisualizerEnabled;
        ChkAmbientGlow.IsChecked = settings.AlbumAmbientGlow;
        ChkSeconds.IsChecked = settings.ShowSeconds;

        ChkWidgetClock.IsChecked = settings.WidgetClockEnabled;
        ChkWidgetCalendar.IsChecked = settings.WidgetCalendarEnabled;
        ChkWidgetWeather.IsChecked = settings.WidgetWeatherEnabled;
        ChkWidgetFocus.IsChecked = settings.WidgetFocusEnabled;
        ChkWidgetStats.IsChecked = settings.WidgetStatsEnabled;

        TxtFocusMinutes.Text = settings.FocusMinutes.ToString();
        TxtBreakMinutes.Text = settings.BreakMinutes.ToString();
        TxtCountdownName.Text = settings.CountdownName;
        TxtCountdownDate.Text = settings.CountdownDate?.ToString("yyyy-MM-dd") ?? "";
        ChkNotifications.IsChecked = settings.NotificationsEnabled;

        ChkWallpaperEnabled.IsChecked = settings.LiveWallpaperEnabled;
        _selectedWallpaperPath = settings.LiveWallpaperPath ?? "";

        ChkStartup.IsChecked = settings.StartWithWindows;
        ChkHotkey.IsChecked = settings.GlobalHotkeyEnabled;
        ChkAutoHide.IsChecked = settings.AutoHideInFullscreen;
        ChkOverlay.IsChecked = settings.GameOverlayInFullscreen;

        ChkDeck.IsChecked = settings.DeckServerEnabled;
        ChkAgents.IsChecked = settings.AgentMonitorEnabled;

        TxtDeckUrl.Text = _deckService?.ServerUrl ?? $"http://127.0.0.1:{settings.DeckPort}/";
        TxtWebhook.Text = $"http://127.0.0.1:{settings.DeckPort}/api/agent";
    }

    private IslandLook GetSelectedLook()
    {
        if (RbLookPureBlack.IsChecked == true) return IslandLook.PureBlack;
        if (RbLookGraphite.IsChecked == true) return IslandLook.Graphite;
        if (RbLookGlass.IsChecked == true) return IslandLook.Glass;
        if (RbLookAcrylic.IsChecked == true) return IslandLook.Acrylic;
        if (RbLookRose.IsChecked == true) return IslandLook.Rose;
        if (RbLookLavender.IsChecked == true) return IslandLook.Lavender;
        if (RbLookPeach.IsChecked == true) return IslandLook.Peach;
        if (RbLookSakura.IsChecked == true) return IslandLook.Sakura;
        if (RbLookCandy.IsChecked == true) return IslandLook.CandyGlass;
        return IslandLook.Black;
    }

    private void OnAnyToggleChanged(object sender, RoutedEventArgs e)
    {
        if (!_isLoaded) return;
        if (e.OriginalSource is not DependencyObject src) return;

        // Ignore sidebar navigation switches and Resting/Open preview toggle
        if (src is RadioButton rb && (rb.GroupName is "SettingsNav" or "PrevState"))
            return;

        if (ReferenceEquals(src, ChkWallpaperEnabled))
            UpdateWallpaperUi();

        CommitAndApply();
        if (ReferenceEquals(src, ChkWallpaperEnabled))
            UpdateWallpaperUi();
    }

    private void SettingInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isLoaded) return;
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private void CommitAndApply()
    {
        if (!_isLoaded) return;

        var settings = _settingsService.Settings;

        settings.Shape = RbNotch.IsChecked == true ? IslandShape.Notch : IslandShape.Island;
        settings.Edge = RbBottom.IsChecked == true ? IslandEdge.Bottom : IslandEdge.Top;

        if (RbLeft.IsChecked == true) settings.Position = IslandPosition.Left;
        else if (RbRight.IsChecked == true) settings.Position = IslandPosition.Right;
        else settings.Position = IslandPosition.Center;

        settings.IdleFace =
            RbFaceTime.IsChecked == true ? IdleFaceKind.Time :
            RbFaceDate.IsChecked == true ? IdleFaceKind.Date :
            RbFaceWeather.IsChecked == true ? IdleFaceKind.Weather :
            RbFaceBattery.IsChecked == true ? IdleFaceKind.Battery :
            RbFaceStats.IsChecked == true ? IdleFaceKind.SystemStats :
            RbFaceCountdown.IsChecked == true ? IdleFaceKind.Countdown :
            RbFacePet.IsChecked == true ? IdleFaceKind.Pet :
            RbFaceClean.IsChecked == true ? IdleFaceKind.Clean :
            IdleFaceKind.TimeWeather;

        settings.PetKind = RbPetDog.IsChecked == true ? PetKind.Dog
            : RbPetBunny.IsChecked == true ? PetKind.Bunny
            : PetKind.Cat;

        settings.Look = GetSelectedLook();
        settings.CornerRoundness = (int)Math.Round(SldCorners.Value);
        settings.GlassBlur = (int)Math.Round(SldGlassBlur.Value);

        settings.MotionSpeed = RbMotionQuick.IsChecked == true ? MotionSpeed.Quick : MotionSpeed.Smooth;
        settings.ReduceMotion = ChkReduceMotion.IsChecked == true;

        settings.VirtualPetEnabled = ChkPet.IsChecked == true;
        settings.AudioVisualizerEnabled = ChkWaveform.IsChecked == true;
        settings.AlbumAmbientGlow = ChkAmbientGlow.IsChecked == true;
        settings.ShowSeconds = ChkSeconds.IsChecked == true;

        settings.WidgetClockEnabled = ChkWidgetClock.IsChecked == true;
        settings.WidgetCalendarEnabled = ChkWidgetCalendar.IsChecked == true;
        settings.WidgetWeatherEnabled = ChkWidgetWeather.IsChecked == true;
        settings.WidgetFocusEnabled = ChkWidgetFocus.IsChecked == true;
        settings.WidgetStatsEnabled = ChkWidgetStats.IsChecked == true;

        settings.FocusMinutes = Clamp(ParseInt(TxtFocusMinutes.Text, 25), 1, 180);
        settings.BreakMinutes = Clamp(ParseInt(TxtBreakMinutes.Text, 5), 1, 60);
        settings.CountdownName = TxtCountdownName.Text.Trim();
        settings.CountdownDate = DateTime.TryParse(TxtCountdownDate.Text, out var date) ? date.Date : null;
        settings.NotificationsEnabled = ChkNotifications.IsChecked == true;

        settings.LiveWallpaperEnabled = ChkWallpaperEnabled.IsChecked == true;
        settings.LiveWallpaperPath = _selectedWallpaperPath;

        settings.TaskbarEnabled = ChkTaskbarEnabled.IsChecked == true;
        settings.TaskbarHideOverMaximized = ChkTaskbarHideMax.IsChecked == true;
        settings.TaskbarShowAllTrayIcons = ChkTaskbarShowAllTray.IsChecked == true;
        settings.HideWindowsTaskbar = ChkHideWindowsTaskbar.IsChecked == true;

        settings.StartWithWindows = ChkStartup.IsChecked == true;
        settings.GlobalHotkeyEnabled = ChkHotkey.IsChecked == true;
        settings.AutoHideInFullscreen = ChkAutoHide.IsChecked == true;
        settings.GameOverlayInFullscreen = ChkOverlay.IsChecked == true;

        settings.DeckServerEnabled = ChkDeck.IsChecked == true;
        settings.AgentMonitorEnabled = ChkAgents.IsChecked == true;

        _settingsService.Save();
        SettingsApplied?.Invoke(this, settings);
    }

    private void UpdatePreview()
    {
        if (!_isLoaded) return;

        bool showOpen = RbPreviewOpen.IsChecked == true;
        PreviewOpen.Visibility = showOpen ? Visibility.Visible : Visibility.Collapsed;
        PreviewResting.Visibility = showOpen ? Visibility.Collapsed : Visibility.Visible;

        double roundness = SldCorners.Value / 100.0;
        PreviewOpen.CornerRadius = new CornerRadius(Math.Round(24 * roundness));
        PreviewResting.CornerRadius = new CornerRadius(Math.Round(16 * roundness));

        var look = GetSelectedLook();
        (string bg, string border) = look switch
        {
            IslandLook.PureBlack => ("#FF000000", "#22FFFFFF"),
            IslandLook.Graphite => ("#F01A1F2B", "#2CFFFFFF"),
            IslandLook.Glass => ("#B8121B2E", "#4DFFFFFF"),
            IslandLook.Acrylic => ("#CC1B2232", "#3AFFFFFF"),
            IslandLook.Rose => ("#D42B1622", "#55FF8FB3"),
            IslandLook.Lavender => ("#D4201A36", "#55B79CFF"),
            IslandLook.Peach => ("#D42E1D15", "#55FFB48A"),
            IslandLook.Sakura => ("#D4301826", "#55FFA8CA"),
            IslandLook.CandyGlass => ("#C82B193A", "#60FF9BD2"),
            _ => ("#F507090E", "#28FFFFFF"),
        };

        var bgBrush = (Brush)new BrushConverter().ConvertFromString(bg)!;
        var strokeBrush = (Brush)new BrushConverter().ConvertFromString(border)!;
        PreviewOpen.Background = bgBrush;
        PreviewOpen.BorderBrush = strokeBrush;
        PreviewResting.Background = bgBrush;
        PreviewResting.BorderBrush = strokeBrush;
    }

    private void UpdateWallpaperUi()
    {
        if (string.IsNullOrWhiteSpace(_selectedWallpaperPath))
        {
            TxtWallpaperFile.Text = "None";
            BtnClearWallpaper.Visibility = Visibility.Collapsed;
            TxtWallpaperStatus.Text = ChkWallpaperEnabled.IsChecked == true ? "Choose a video to play." : "Off.";
        }
        else
        {
            TxtWallpaperFile.Text = Path.GetFileName(_selectedWallpaperPath);
            BtnClearWallpaper.Visibility = Visibility.Visible;
            TxtWallpaperStatus.Text = _wallpaperService != null &&
                                      string.Equals(_wallpaperService.CurrentPath, _selectedWallpaperPath, StringComparison.OrdinalIgnoreCase)
                ? _wallpaperService.StatusText
                : (ChkWallpaperEnabled.IsChecked == true ? "Playing." : "Paused.");
        }
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton rb) return;

        string key = rb == NavGeneral ? "General"
            : rb == NavAccessibility ? "Accessibility"
            : rb == NavAppearance ? "Appearance"
            : rb == NavIsland ? "Island"
            : rb == NavTaskbar ? "Taskbar"
            : rb == NavPanels ? "Panels"
            : rb == NavWidgets ? "Widgets"
            : rb == NavWallpaper ? "Wallpaper"
            : rb == NavCalls ? "Calls"
            : rb == NavStreaming ? "Streaming"
            : rb == NavGaming ? "Gaming"
            : rb == NavAgents ? "Agents"
            : rb == NavTools ? "Tools"
            : rb == NavKeys ? "Keys"
            : "About";

        SelectSection(key);
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
    {
        string q = TxtSearch.Text.Trim();
        TxtSearchPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

        foreach (var entry in _pages)
        {
            bool match = string.IsNullOrEmpty(q) ||
                         entry.Key.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                         entry.Value.Title.Contains(q, StringComparison.OrdinalIgnoreCase);
            entry.Value.Nav.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void PreviewOption_Changed(object sender, RoutedEventArgs e) => UpdatePreview();

    private void SldCorners_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isLoaded) return;
        TxtCornersVal.Text = $"{(int)Math.Round(e.NewValue)}%";
        UpdatePreview();
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private void SldGlassBlur_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isLoaded) return;
        TxtGlassBlurVal.Text = $"{(int)Math.Round(e.NewValue)}";
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private void BtnChooseWallpaper_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose live wallpaper video",
            Filter = "Video files|*.mp4;*.mov;*.mkv;*.webm;*.wmv;*.avi|All files|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true)
        {
            _selectedWallpaperPath = dialog.FileName;
            ChkWallpaperEnabled.IsChecked = true;
            CommitAndApply();
            UpdateWallpaperUi();
        }
    }

    private void BtnClearWallpaper_Click(object sender, RoutedEventArgs e)
    {
        _selectedWallpaperPath = "";
        ChkWallpaperEnabled.IsChecked = false;
        CommitAndApply();
        UpdateWallpaperUi();
    }

    private void BtnResetWidgetPositions_Click(object sender, RoutedEventArgs e)
    {
        _settingsService.Settings.WidgetPositions.Clear();
        CommitAndApply();
    }

    private static int ParseInt(string text, int fallback)
        => int.TryParse(text.Trim(), out int value) ? value : fallback;

    private static int Clamp(int value, int min, int max) => Math.Min(Math.Max(value, min), max);

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        _saveDebounce.Stop();
        CommitAndApply();
        Close();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void BtnOpenDeck_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string url = _deckService?.ServerUrl ?? $"http://127.0.0.1:{_settingsService.Settings.DeckPort}/";
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    private void BtnCopyWebhook_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(TxtWebhook.Text); }
        catch { }
    }

    private void AccessibilityReduceMotion_Sync(object sender, RoutedEventArgs e)
    {
        if (!_isLoaded) return;
        ChkReduceMotion.IsChecked = ChkAccessibilityReduceMotion.IsChecked == true;
    }

    private void BtnWindowsTaskbarSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true });
        }
        catch { }
    }

    private void BtnGitHub_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://github.com/Vedavyasa21/CraftNotch") { UseShellExecute = true });
        }
        catch { }
    }
}
