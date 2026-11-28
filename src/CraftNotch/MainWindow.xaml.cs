using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using CraftNotch.Animation;
using CraftNotch.Models;
using CraftNotch.Controls;
using CraftNotch.Services;
using CraftNotch.ViewModels;

namespace CraftNotch;

public partial class MainWindow : Window
{
    private const int HotkeyToggle = 9001;
    private const int HotkeySnip = 9002;

    private readonly DispatcherTimer _cursorTracker;
    private readonly DispatcherTimer _hoverTimer;
    private readonly DispatcherTimer _glassTimer;
    private readonly GlassSurfaceService _glassSurface = new();

    // The island's size and corner are driven by the same damped springs the
    // reference app uses: card opens with a slight overshoot, everything else settles.
    private readonly SpringValue _springWidth = new(236, SpringPreset.Settle);
    private readonly SpringValue _springHeight = new(34, SpringPreset.Settle);
    private readonly SpringValue _springCorner = new(17, SpringPreset.Settle);
    private bool _animating;
    private long _lastFrameTimestamp;

    // Album art entry: the reference flips the artwork a quarter turn, past
    // edge-on, and settles it with a back-out so it lands with a tiny wobble.
    private ScaleTransform? _artScale;
    private bool _artAnimating;
    private long _artStartTimestamp;

    private IntPtr _hwnd;
    private HwndSource? _hwndSource;
    private TrayService? _trayService;
    private TaskbarWindow? _taskbarWindow;
    private bool _pointerInside;
    private bool _isClickThrough = true;
    private bool _hotkeysRegistered;

    public MainViewModel ViewModel { get; }
    internal FrameworkElement IslandChromeVisual => IslandContainer;

    public MainWindow()
    {
        InitializeComponent();
        ViewModel = new MainViewModel();
        DataContext = ViewModel;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        // Every chip, tab and button in the card answers a press with the
        // reference's damped pulse.
        AddHandler(PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler((_, e) => TapFeedback.PulseFromSource(e.OriginalSource)), true);

        _cursorTracker = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _cursorTracker.Tick += CursorTracker_Tick;

        _glassTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        _glassTimer.Tick += (_, _) => CaptureGlass();

        _hoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
        _hoverTimer.Tick += (_, _) =>
        {
            _hoverTimer.Stop();
            if (_pointerInside) ViewModel.OnPointerEnter();
        };

        Loaded += (_, _) =>
        {
            SyncMotionSettings();
            ApplyShapeLayout(ViewModel.Shape);
            ApplyModeLayout(ViewModel.Mode, animate: false);
            ApplyLook();
        };
    }

    protected override async void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        try
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(HwndMessageHook);

            var exStyle = Win32Helper.GetWindowLongPtr(_hwnd, Win32Helper.GWL_EXSTYLE).ToInt64();
            exStyle |= Win32Helper.WS_EX_TOOLWINDOW | Win32Helper.WS_EX_TOPMOST |
                       Win32Helper.WS_EX_LAYERED | Win32Helper.WS_EX_NOACTIVATE;
            Win32Helper.SetWindowLongPtr(_hwnd, Win32Helper.GWL_EXSTYLE, new IntPtr(exStyle));
            Win32Helper.EnableClickThrough(_hwnd);
            Win32Helper.MakeTopMost(_hwnd);

            RegisterHotkeys();

            Win32Helper.AddClipboardFormatListener(_hwnd);

            _trayService = new TrayService(_hwnd);
            _trayService.CommandSelected += OnTrayCommandSelected;
            _trayService.Initialize();

            int excludeFromPeek = 1;
            Win32Helper.DwmSetWindowAttribute(_hwnd, 12, ref excludeFromPeek, sizeof(int));

            _cursorTracker.Start();

            UpdateWindowPosition();
            ApplyShapeLayout(ViewModel.Shape);
            ApplyModeLayout(ViewModel.Mode, animate: false);

            await ViewModel.InitializeAsync();

            if (Left > -1000)
            {
                _taskbarWindow = new TaskbarWindow(ViewModel, ViewModel.Taskbar);
                ViewModel.OcclusionService.MaximizedChanged += (_, max) =>
                    Dispatcher.Invoke(() => _taskbarWindow?.SetOccluded(max));
                _taskbarWindow.Show();
                ViewModel.DesktopWidgets.Sync();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[MainWindow] Init error: {ex}");
        }
    }

    private void RegisterHotkeys()
    {
        if (_hwnd == IntPtr.Zero || _hotkeysRegistered || !ViewModel.SettingsService.Settings.GlobalHotkeyEnabled) return;

        _hotkeysRegistered =
            Win32Helper.RegisterHotKey(_hwnd, HotkeyToggle, Win32Helper.MOD_WIN | Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, 0x4E) &&
            Win32Helper.RegisterHotKey(_hwnd, HotkeySnip, Win32Helper.MOD_WIN | Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT, 0x53);
    }

    // ==========================================
    // WINDOW PLACEMENT
    // ==========================================
    private void UpdateWindowPosition()
    {
        double screenWidth = SystemParameters.PrimaryScreenWidth;
        double screenHeight = SystemParameters.PrimaryScreenHeight;

        Left = ViewModel.Position switch
        {
            IslandPosition.Left => 0,
            IslandPosition.Right => Math.Max(0, screenWidth - Width),
            _ => Math.Max(0, (screenWidth - Width) / 2)
        };

        Top = ViewModel.Edge == IslandEdge.Bottom ? Math.Max(0, screenHeight - Height) : 0;
    }

    private void ApplyShapeLayout(IslandShape shape)
    {
        bool isBottom = ViewModel.Edge == IslandEdge.Bottom;
        bool isNotch = shape == IslandShape.Notch;

        IslandContainer.VerticalAlignment = isBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        IslandContainer.HorizontalAlignment = ViewModel.Position switch
        {
            IslandPosition.Left => HorizontalAlignment.Left,
            IslandPosition.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };

        double sidePad = ViewModel.Position is IslandPosition.Left or IslandPosition.Right ? 12 : 0;
        IslandContainer.Margin = isNotch
            ? new Thickness(sidePad, 0, sidePad, 0)
            : new Thickness(sidePad, isBottom ? 0 : 6, sidePad, isBottom ? 6 : 0);

        ExpandedRoot.Margin = isNotch
            ? (isBottom ? new Thickness(22, 6, 22, 12) : new Thickness(22, 10, 22, 10))
            : new Thickness(14, 4, 14, 10);

        // Keep fixed transparent host large enough for any expanded card so layered HWND resizing never clips mid-spring.
        Width = 480;
        Height = 296;
        UpdateWindowPosition();

        // The notch hangs from the edge and flares into it; the island floats free.
        IslandContainer.Notch = isNotch;
        IslandContainer.Edge = isBottom ? ChromeEdge.Bottom : ChromeEdge.Top;
    }

    private void ApplyModeLayout(IslandMode mode, bool animate, bool isTabResize = false)
    {
        (double targetWidth, double targetHeight, double radius) = LayoutFor(mode);

        if (targetWidth <= 0)
        {
            _glassTimer.Stop();
            StopAnimation();
            _springWidth.JumpTo(0);
            _springHeight.JumpTo(0);
            _springCorner.JumpTo(0);
            ApplySpringFrame();
            IslandContainer.Opacity = 0;
            return;
        }

        // Bouncy preset only when opening the card; tab resizes and collapses settle cleanly.
        var preset = mode == IslandMode.Expanded && !isTabResize ? SpringPreset.Open : SpringPreset.Settle;
        _springWidth.Preset = preset;
        _springHeight.Preset = preset;
        _springCorner.Preset = preset;

        IslandContainer.Opacity = 1;
        UpdateAmbientGlowVisibility();
        UpdateStrokeForMode(mode);

        if (_hwnd != IntPtr.Zero && mode == IslandMode.Expanded)
            Win32Helper.MakeTopMost(_hwnd);

        if (GlassLayer.Visibility == Visibility.Visible)
        {
            CaptureGlass();
            if (!_glassTimer.IsEnabled) _glassTimer.Start();
        }

        if (!animate || Motion.ReduceMotion)
        {
            _springWidth.JumpTo(targetWidth);
            _springHeight.JumpTo(targetHeight);
            _springCorner.JumpTo(radius);
            ApplySpringFrame();
            return;
        }

        _springWidth.MoveTo(targetWidth);
        _springHeight.MoveTo(targetHeight);
        _springCorner.MoveTo(radius);
        StartAnimation();
    }

    private (double Width, double Height, double Radius) LayoutFor(IslandMode mode)
    {
        double scale = Math.Clamp(ViewModel.SettingsService.Settings.CornerRoundness / 100.0, 0.0, 1.0);
        bool isNotch = ViewModel.Shape == IslandShape.Notch;
        double nw = isNotch ? 16 : 0;
        double nh = isNotch ? 6 : 0;
        return mode switch
        {
            IslandMode.Expanded => (400 + nw, ExpandedHeightFor(ViewModel.SelectedPanel) + nh, Math.Round(22 * scale, 1)),
            IslandMode.Compact => ((string.IsNullOrWhiteSpace(ViewModel.Media.Title) ? 220 : 300) + nw, 38 + nh, Math.Round(19 * scale, 1)),
            IslandMode.Hud => ViewModel.HudIsWide ? (380 + nw, 72 + nh, Math.Round(20 * scale, 1)) : (236 + nw, 36 + nh, Math.Round(18 * scale, 1)),
            IslandMode.Overlay => (322, 24, Math.Round(12 * scale, 1)),
            IslandMode.Slim => (96, 5, 2.5),
            IslandMode.Hidden => (0, 0, 0),
            _ => (IdleWidthFor(ViewModel.IdleFace) + nw, 32 + nh, Math.Round(16 * scale, 1))
        };
    }

    private static double IdleWidthFor(IdleFaceKind face) => face switch
    {
        IdleFaceKind.Clean => 128,
        IdleFaceKind.Time => 128,
        IdleFaceKind.Weather => 136,
        IdleFaceKind.Battery => 136,
        IdleFaceKind.Date => 148,
        IdleFaceKind.Pet => 164,
        IdleFaceKind.Countdown => 176,
        IdleFaceKind.TimeWeather => 184,
        IdleFaceKind.SystemStats => 212,
        _ => 184
    };

    private double ExpandedHeightFor(CardPanel panel) => panel switch
    {
        CardPanel.Chat => 172,
        CardPanel.Shelf => 172 + Math.Clamp(ViewModel.ShelfFiles.Count, 0, 3) * 26,
        CardPanel.Launcher => 180,
        CardPanel.Media => 196,
        CardPanel.Call => 186,
        CardPanel.Widgets => 200,
        CardPanel.Clipboard => 206,
        CardPanel.Tiles => 206,
        CardPanel.Controls => 214,
        CardPanel.Deck => 222,
        CardPanel.Agents => 226,
        CardPanel.Notifications => 238,
        CardPanel.Web => 238,
        _ => 196
    };

    private void UpdateAmbientGlowVisibility()
    {
        if (AmbientGlowLayer == null) return;
        bool show = ViewModel.Mode == IslandMode.Expanded
                    && ViewModel.SelectedPanel == CardPanel.Media
                    && ViewModel.AlbumAmbientGlow
                    && ViewModel.Media.Thumbnail != null;
        AmbientGlowLayer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateStrokeForMode(IslandMode mode)
    {
        var settings = ViewModel.SettingsService.Settings;
        if (IsGlassyLook(settings.Look)) return;

        byte alpha = mode == IslandMode.Expanded ? (byte)0x2E : (byte)0x18;
        IslandContainer.Stroke = new SolidColorBrush(Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF));
    }

    private static bool IsGlassyLook(IslandLook look) => look is
        IslandLook.Acrylic or IslandLook.Glass or IslandLook.CandyGlass or
        IslandLook.Rose or IslandLook.Lavender or IslandLook.Peach or IslandLook.Sakura;

    private void StartAnimation()
    {
        if (_animating) return;
        _animating = true;
        _lastFrameTimestamp = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += OnAnimationFrame;
    }

    private void StopAnimation()
    {
        if (!_animating) return;
        _animating = false;
        CompositionTarget.Rendering -= OnAnimationFrame;
    }

    private void OnAnimationFrame(object? sender, EventArgs e)
    {
        long now = Stopwatch.GetTimestamp();
        double dt = (now - _lastFrameTimestamp) / (double)Stopwatch.Frequency;
        if (dt <= 0) return;
        _lastFrameTimestamp = now;
        dt = Math.Min(dt, 0.05);

        // "Animation speed" scales delta time, exactly like the reference: Quick
        // finishes in about a third less time, it does not change the curve.
        double scaled = dt * Motion.Speed;
        _springWidth.Step(scaled);
        _springHeight.Step(scaled);
        _springCorner.Step(scaled);

        ApplySpringFrame();

        if (_springWidth.IsSettled && _springHeight.IsSettled && _springCorner.IsSettled)
            StopAnimation();
    }

    private void ApplySpringFrame()
    {
        double width = Math.Max(0, _springWidth.Value);
        double height = Math.Max(0, _springHeight.Value);

        IslandContainer.Width = width;
        IslandContainer.Height = height;
        IslandContainer.Corner = Math.Max(0, _springCorner.Value);
    }

    private void PlayAlbumArtIntro()
    {
        if (Motion.ReduceMotion || AlbumArt == null) return;

        if (_artScale == null)
        {
            _artScale = new ScaleTransform(1, 1);
            AlbumArt.RenderTransformOrigin = new Point(0.5, 0.5);
            AlbumArt.RenderTransform = _artScale;
        }

        if (!_artAnimating)
        {
            _artAnimating = true;
            CompositionTarget.Rendering += OnAlbumArtFrame;
        }

        _artStartTimestamp = Stopwatch.GetTimestamp();
    }

    private void OnAlbumArtFrame(object? sender, EventArgs e)
    {
        double age = (Stopwatch.GetTimestamp() - _artStartTimestamp) / (double)Stopwatch.Frequency;
        age *= Motion.Speed;

        const double flipIn = 0.18;
        const double flipOut = 0.26;
        double angle;
        double open;

        if (age < flipIn)
        {
            double t = age / flipIn;
            angle = 90 * t * t;
            open = t;
        }
        else if (age < flipIn + flipOut)
        {
            double u = (age - flipIn) / flipOut;
            double v = u - 1;
            double backOut = 1 + 2.1 * v * v * v + 1.1 * v * v;
            angle = -90 * (1 - backOut);
            open = backOut > 1 ? 1 : backOut;
        }
        else
        {
            _artScale!.ScaleX = 1;
            _artScale.ScaleY = 1;
            _artAnimating = false;
            CompositionTarget.Rendering -= OnAlbumArtFrame;
            return;
        }

        // The angle is squeezed onto the X axis: cos(90°) is edge-on, which is
        // the same flip the reference draws with a perspective matrix. The
        // overall 0.86 -> 1.0 pop rides along with it.
        double radians = angle * Math.PI / 180;
        double rise = 1 - 0.14 * (1 - Math.Clamp(open, 0, 1));
        _artScale!.ScaleX = rise * Math.Max(0.02, Math.Abs(Math.Cos(radians)));
        _artScale.ScaleY = rise;
    }

    private void ApplyLook()
    {
        var settings = ViewModel.SettingsService.Settings;
        bool glassy = IsGlassyLook(settings.Look);

        GlassLayer.Visibility = glassy ? Visibility.Visible : Visibility.Collapsed;
        _glassSurface.SetCaptureExclusion(_hwnd, glassy);

        if (glassy)
        {
            if (GlassImage.Effect is BlurEffect blur)
            {
                blur.Radius = settings.Look switch
                {
                    IslandLook.Acrylic => Math.Max(1, settings.GlassBlur),
                    IslandLook.CandyGlass => Math.Max(1, settings.GlassBlur * 1.9),
                    _ => Math.Max(1, settings.GlassBlur * 1.45)
                };
            }

            GlassTint.Background = new SolidColorBrush(settings.Look switch
            {
                IslandLook.Acrylic => Color.FromArgb(0x90, 0x0B, 0x0D, 0x14),
                IslandLook.Rose => Color.FromArgb(0x74, 0x2C, 0x10, 0x19),
                IslandLook.Lavender => Color.FromArgb(0x74, 0x1D, 0x15, 0x30),
                IslandLook.Peach => Color.FromArgb(0x74, 0x2D, 0x1A, 0x11),
                IslandLook.Sakura => Color.FromArgb(0x74, 0x2E, 0x14, 0x22),
                IslandLook.CandyGlass => Color.FromArgb(0x5E, 0xFF, 0xFF, 0xFF),
                _ => Color.FromArgb(0x5A, 0x06, 0x08, 0x0D)
            });

            IslandContainer.Fill = Brushes.Transparent;
            IslandContainer.Stroke = new SolidColorBrush(settings.Look switch
            {
                IslandLook.Rose => Color.FromArgb(0x72, 0xFF, 0x9E, 0xBE),
                IslandLook.Lavender => Color.FromArgb(0x72, 0xC3, 0xA6, 0xFF),
                IslandLook.Peach => Color.FromArgb(0x72, 0xFF, 0xB3, 0x8A),
                IslandLook.Sakura => Color.FromArgb(0x72, 0xFF, 0xC4, 0xD2),
                IslandLook.CandyGlass => Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF),
                IslandLook.Acrylic => Color.FromArgb(0x36, 0xFF, 0xFF, 0xFF),
                _ => Color.FromArgb(0x62, 0xFF, 0xFF, 0xFF)
            });

            if (!_glassTimer.IsEnabled)
            {
                CaptureGlass();
                _glassTimer.Start();
            }
        }
        else
        {
            _glassTimer.Stop();
            GlassImage.Source = null;
            IslandContainer.Fill = settings.Look switch
            {
                IslandLook.PureBlack => Brushes.Black,
                IslandLook.Graphite => new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1E)),
                _ => new SolidColorBrush(Color.FromArgb(0xEB, 0x09, 0x0B, 0x11))
            };
            UpdateStrokeForMode(ViewModel.Mode);
        }
    }

    private void CaptureGlass()
    {
        if (_hwnd == IntPtr.Zero || GlassLayer.Visibility != Visibility.Visible) return;

        double width = IslandContainer.ActualWidth;
        double height = IslandContainer.ActualHeight;
        if (width < 2 || height < 2) return;

        const double padDip = 22.0;
        Point origin = IslandContainer.PointToScreen(new Point(-padDip, -padDip));
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var deviceRect = new Rect(
            Math.Max(0, origin.X),
            Math.Max(0, origin.Y),
            (width + padDip * 2) * scale,
            (height + padDip * 2) * scale);

        var backdrop = _glassSurface.Capture(deviceRect, 2.5);
        if (backdrop != null) GlassImage.Source = backdrop;
    }

    private void SyncMotionSettings()
    {
        Motion.ReduceMotion = ViewModel.ReduceMotion || Motion.WindowsAnimationsOff();
        Motion.Speed = ViewModel.AnimationSpeed == MotionSpeed.Quick ? 1.5 : 1.0;
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.Mode):
                ApplyModeLayout(ViewModel.Mode, animate: true);
                if (ViewModel.Mode == IslandMode.Expanded && ViewModel.SelectedPanel == CardPanel.Media)
                    PlayAlbumArtIntro();
                break;
            case nameof(MainViewModel.SelectedPanel):
                if (ViewModel.Mode == IslandMode.Expanded)
                {
                    ApplyModeLayout(IslandMode.Expanded, animate: true, isTabResize: true);
                    if (ViewModel.SelectedPanel == CardPanel.Media)
                        PlayAlbumArtIntro();
                }
                break;
            case nameof(MainViewModel.IdleFace):
                if (ViewModel.Mode == IslandMode.Idle)
                    ApplyModeLayout(IslandMode.Idle, animate: true);
                break;
            case nameof(MainViewModel.ShelfSummary):
                if (ViewModel.Mode == IslandMode.Expanded && ViewModel.SelectedPanel == CardPanel.Shelf)
                    ApplyModeLayout(IslandMode.Expanded, animate: true, isTabResize: true);
                break;
            case nameof(MainViewModel.AlbumAmbientGlow):
            case nameof(MainViewModel.Media):
                UpdateAmbientGlowVisibility();
                break;
            case nameof(MainViewModel.HudIsWide):
                if (ViewModel.Mode == IslandMode.Hud)
                    ApplyModeLayout(IslandMode.Hud, animate: true);
                break;
            case nameof(MainViewModel.Shape):
                ApplyShapeLayout(ViewModel.Shape);
                ApplyModeLayout(ViewModel.Mode, animate: false);
                break;
            case nameof(MainViewModel.Edge):
            case nameof(MainViewModel.Position):
                ApplyShapeLayout(ViewModel.Shape);
                UpdateWindowPosition();
                ApplyModeLayout(ViewModel.Mode, animate: false);
                break;
            case nameof(MainViewModel.AnimationSpeed):
            case nameof(MainViewModel.ReduceMotion):
                SyncMotionSettings();
                break;
        }
    }

    // ==========================================
    // POINTER HIT TESTING
    // ==========================================
    private void CursorTracker_Tick(object? sender, EventArgs e)
    {
        try
        {
            if (_hwnd == IntPtr.Zero || !IsLoaded) return;

            if (!Win32Helper.GetCursorPos(out var screenPoint)) return;
            if (IslandContainer.ActualWidth <= 1 || IslandContainer.ActualHeight <= 1)
            {
                Win32Helper.EnableClickThrough(_hwnd);
                return;
            }

            var windowPoint = PointFromScreen(new Point(screenPoint.X, screenPoint.Y));
            var origin = IslandContainer.TransformToAncestor(this).Transform(new Point(0, 0));
            var bounds = new Rect(origin, new Size(IslandContainer.ActualWidth, IslandContainer.ActualHeight));

            // Eliminate any dead gap between the screen edge and floating island
            if (ViewModel.Edge == IslandEdge.Top)
            {
                bounds = Rect.Union(bounds, new Rect(origin.X, 0, IslandContainer.ActualWidth, origin.Y + 4));
            }
            else
            {
                double bottomExtent = Math.Max(0, ActualHeight - origin.Y);
                bounds = Rect.Union(bounds, new Rect(origin.X, origin.Y, IslandContainer.ActualWidth, bottomExtent));
            }

            // While expanded, keep a generous hover halo and never collapse mid-opening spring
            if (ViewModel.Mode == IslandMode.Expanded)
            {
                bounds.Inflate(10, 10);
            }

            bool isOverIsland = bounds.Contains(windowPoint);

            if (isOverIsland && !_pointerInside)
            {
                _pointerInside = true;
                if (_isClickThrough)
                {
                    Win32Helper.DisableClickThrough(_hwnd);
                    _isClickThrough = false;
                }
                if (ViewModel.Mode is IslandMode.Idle or IslandMode.Compact)
                {
                    _hoverTimer.Stop();
                    _hoverTimer.Start();
                }
                else
                {
                    ViewModel.OnPointerEnter();
                }
            }
            else if (!isOverIsland && _pointerInside)
            {
                // Ignore transient pointer misses while opening OR dragging a slider/scrubber
                if ((_animating && ViewModel.Mode == IslandMode.Expanded) ||
                    Mouse.LeftButton == MouseButtonState.Pressed)
                {
                    return;
                }

                _pointerInside = false;
                _hoverTimer.Stop();
                ViewModel.OnPointerLeave();
            }

            if (!isOverIsland && !_isClickThrough)
            {
                Win32Helper.EnableClickThrough(_hwnd);
                _isClickThrough = true;
            }
        }
        catch { }
    }

    private void IslandContainer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel.Mode is IslandMode.Idle or IslandMode.Compact)
        {
            _hoverTimer.Stop();
            ViewModel.OnPointerEnter();
            e.Handled = true;
        }
    }

    // ==========================================
    // MESSAGES / TRAY
    // ==========================================
    private IntPtr HwndMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32Helper.WM_CLIPBOARDUPDATE)
        {
            ViewModel.ClipboardService.OnClipboardUpdated();
        }
        else if (msg == Win32Helper.WM_HOTKEY)
        {
            int id = wParam.ToInt32();
            if (id == HotkeyToggle)
            {
                ViewModel.ToggleExpanded();
                handled = true;
            }
            else if (id == HotkeySnip)
            {
                ScreenshotService.TriggerSnip();
                handled = true;
            }
        }
        else if (msg == TrayService.WM_TRAYICON)
        {
            _trayService?.HandleWindowMessage(msg, wParam, lParam, ViewModel.Shape, ViewModel.Position);
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void OnTrayCommandSelected(uint cmd)
    {
        switch (cmd)
        {
            case TrayService.CMD_SHAPE_ISLAND:
                ViewModel.Shape = IslandShape.Island;
                ViewModel.SettingsService.Settings.Shape = IslandShape.Island;
                ViewModel.SettingsService.Save();
                break;
            case TrayService.CMD_SHAPE_NOTCH:
                ViewModel.Shape = IslandShape.Notch;
                ViewModel.SettingsService.Settings.Shape = IslandShape.Notch;
                ViewModel.SettingsService.Save();
                break;
            case TrayService.CMD_POS_CENTER:
            case TrayService.CMD_POS_LEFT:
            case TrayService.CMD_POS_RIGHT:
                ViewModel.Position = cmd switch
                {
                    TrayService.CMD_POS_LEFT => IslandPosition.Left,
                    TrayService.CMD_POS_RIGHT => IslandPosition.Right,
                    _ => IslandPosition.Center
                };
                ViewModel.SettingsService.Settings.Position = ViewModel.Position;
                ViewModel.SettingsService.Save();
                break;
            case TrayService.CMD_TOGGLE_EXPAND:
                ViewModel.ToggleExpanded();
                break;
            case TrayService.CMD_SHELF:
                ViewModel.SelectedPanel = CardPanel.Shelf;
                ViewModel.Mode = IslandMode.Expanded;
                break;
            case TrayService.CMD_CLIPS:
                ViewModel.SelectedPanel = CardPanel.Clipboard;
                ViewModel.Mode = IslandMode.Expanded;
                break;
            case TrayService.CMD_NOTICES:
                ViewModel.SelectedPanel = CardPanel.Notifications;
                ViewModel.Mode = IslandMode.Expanded;
                break;
            case TrayService.CMD_SCREENSHOT:
                CaptureScreenshot();
                break;
            case TrayService.CMD_DECK:
                OpenMobileDeck();
                break;
            case TrayService.CMD_TOGGLE_PET:
                ViewModel.IsPetEnabled = !ViewModel.IsPetEnabled;
                ViewModel.SettingsService.Settings.VirtualPetEnabled = ViewModel.IsPetEnabled;
                ViewModel.SettingsService.Save();
                break;
            case TrayService.CMD_SETTINGS:
                OpenSettings();
                break;
            case TrayService.CMD_EXIT:
                Close();
                break;
        }
    }

    // ==========================================
    // MEDIA
    // ==========================================
    private async void BtnPlayPause_Click(object sender, RoutedEventArgs e) => await ViewModel.PlayPauseAsync();
    private async void BtnNext_Click(object sender, RoutedEventArgs e) => await ViewModel.NextAsync();
    private async void BtnPrev_Click(object sender, RoutedEventArgs e) => await ViewModel.PreviousAsync();
    private async void BtnShuffle_Click(object sender, RoutedEventArgs e) => await ViewModel.ToggleShuffleAsync();
    private async void BtnRepeat_Click(object sender, RoutedEventArgs e) => await ViewModel.CycleRepeatAsync();

    private async void SeekSlider_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Slider slider) await ViewModel.SeekAsync(slider.Value);
    }

    private async void WavySlider_SeekCompleted(object? sender, double value)
    {
        await ViewModel.SeekAsync(value);
    }

    private void BtnToggleMute_Click(object sender, RoutedEventArgs e) => ViewModel.AudioService.ToggleMute();

    // ==========================================
    // FOCUS
    // ==========================================
    private void BtnPomodoro_Click(object sender, RoutedEventArgs e) => ViewModel.TogglePomodoro();
    private void BtnResetPomodoro_Click(object sender, RoutedEventArgs e) => ViewModel.ResetPomodoro();

    private void PinWidget_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string kind })
        {
            ViewModel.DesktopWidgets.ToggleWidget(kind);
            e.Handled = true;
        }
    }

    // ==========================================
    // TO-DO
    // ==========================================
    private void BtnAddTodo_Click(object sender, RoutedEventArgs e) => ViewModel.AddTodo();

    private void NewTodo_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ViewModel.AddTodo();
        e.Handled = true;
    }

    private void TodoToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TodoItem item }) ViewModel.ToggleTodo(item);
    }

    private void TodoRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TodoItem item }) ViewModel.RemoveTodo(item);
    }

    // ==========================================
    // SHELF
    // ==========================================
    private void ShelfItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (GetShelfPath(sender) is not { } path) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch { }
    }

    private static string? GetShelfPath(object sender)
    {
        if (sender is FrameworkElement { DataContext: ShelfItem item } && File.Exists(item.FilePath))
            return item.FilePath;
        return null;
    }

    private void ShelfReveal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: ShelfItem item }) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.FilePath}\"") { UseShellExecute = true });
        }
        catch { }
    }

    private void ShelfRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ShelfItem item }) ViewModel.RemoveShelfItem(item);
    }

    private void BtnOpenShelfSelected_Click(object sender, RoutedEventArgs e)
    {
        if (ShelfList.SelectedItem is ShelfItem item && File.Exists(item.FilePath))
        {
            try { Process.Start(new ProcessStartInfo(item.FilePath) { UseShellExecute = true }); }
            catch { }
        }
    }

    private void BtnCopyShelfPath_Click(object sender, RoutedEventArgs e)
    {
        if (ShelfList.SelectedItem is ShelfItem item)
        {
            try
            {
                System.Windows.Clipboard.SetText(item.FilePath);
                ViewModel.TriggerHud("📋", "Path copied", item.FileName, 100, notify: true, kind: "Files");
            }
            catch { }
        }
    }

    private void BtnOpenShelfFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ShelfList.SelectedItem is ShelfItem item)
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.FilePath}\"") { UseShellExecute = true });
                return;
            }
            catch { }
        }

        try { Process.Start(new ProcessStartInfo(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) { UseShellExecute = true }); }
        catch { }
    }

    private void BtnClearShelf_Click(object sender, RoutedEventArgs e) => ViewModel.ClearShelf();

    // ==========================================
    // CLIPBOARD
    // ==========================================
    private void ClipItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ClipboardItem item }) ViewModel.CopyClip(item);
    }

    private void ClipPin_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ClipboardItem item }) ViewModel.TogglePinClip(item);
    }

    private void ClipRemove_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ClipboardItem item }) ViewModel.RemoveClip(item);
    }

    private void BtnCopySelectedClip_Click(object sender, RoutedEventArgs e)
    {
        if (ClipList.SelectedItem is ClipboardItem item) ViewModel.CopyClip(item);
    }

    private void BtnClearClip_Click(object sender, RoutedEventArgs e) => ViewModel.ClearClips();

    // ==========================================
    // LAUNCHER
    // ==========================================
    private async void BtnRefreshApps_Click(object sender, RoutedEventArgs e) => await ViewModel.RefreshLauncherAsync();

    private void AppItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LauncherApp app }) ViewModel.LaunchApp(app);
    }

    // ==========================================
    // NOTICES
    // ==========================================
    private void Notice_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: NoticeItem item }) return;
        try
        {
            System.Windows.Clipboard.SetText(string.IsNullOrWhiteSpace(item.Detail) ? item.Title : item.Detail);
            ViewModel.TriggerHud("📋", "Notice copied", item.Title, 100);
        }
        catch { }
    }

    private void BtnClearNotices_Click(object sender, RoutedEventArgs e) => ViewModel.NoticeCenter.Clear();

    private void BtnNoticesShortcut_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.Mode = IslandMode.Expanded;
        ViewModel.SelectedPanel = CardPanel.Notifications;
    }

    // ==========================================
    // REMINDERS
    // ==========================================
    private void BtnQuickReminder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && int.TryParse(tag, out int minutes))
            ViewModel.AddReminder(minutes);
    }

    private void NewReminder_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ViewModel.AddReminder(30);
        e.Handled = true;
    }

    private void ReminderSnooze_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ReminderItem item }) ViewModel.SnoozeReminder(item, 10);
    }

    private void ReminderDone_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ReminderItem item }) ViewModel.DismissReminder(item);
    }

    // ==========================================
    // CONTROLS / CAPTURES
    // ==========================================
    private void BtnToggleMic_Click(object sender, RoutedEventArgs e) => ViewModel.AudioService.ToggleMicMute();

    private void BtnLock_Click(object sender, RoutedEventArgs e) => Win32Helper.LockWorkStation();

    private void BtnToggleNightLight_Click(object sender, RoutedEventArgs e) => ViewModel.NightLightEnabled = !ViewModel.NightLightEnabled;

    private void BtnSnip_Click(object sender, RoutedEventArgs e) => ScreenshotService.TriggerSnip();

    private void BtnScreenshot_Click(object sender, RoutedEventArgs e) => CaptureScreenshot();

    private void CaptureScreenshot()
    {
        string path = ScreenshotService.CaptureFullScreen();
        if (string.IsNullOrEmpty(path)) return;

        ViewModel.RefreshCaptures();
        ViewModel.TriggerHud("📸", "Screenshot saved", Path.GetFileName(path), 100, notify: true, kind: "Screenshot");
    }

    private void BtnCaptures_Click(object sender, RoutedEventArgs e)
    {
        var latest = ViewModel.Captures.FirstOrDefault();
        if (latest != null)
        {
            try { Process.Start(new ProcessStartInfo(latest.FilePath) { UseShellExecute = true }); return; }
            catch { }
        }

        ViewModel.CaptureGallery.OpenFolder();
    }

    private void BtnOpenCaptureFolder_Click(object sender, RoutedEventArgs e) => ViewModel.CaptureGallery.OpenFolder();

    // ==========================================
    // LINKS / SETTINGS
    // ==========================================
    private void BtnSettings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        var existing = Application.Current.Windows.OfType<SettingsWindow>().FirstOrDefault();
        if (existing != null)
        {
            existing.Activate();
            return;
        }

        var window = new SettingsWindow(ViewModel.SettingsService, ViewModel.DeckServer, ViewModel.LiveWallpaper);
        window.SettingsApplied += (_, settings) =>
        {
            ViewModel.ApplySettings(settings);
            ApplyLook();
            ApplyModeLayout(ViewModel.Mode, animate: false);
            _taskbarWindow?.ApplyAppearance();
            RegisterHotkeysIfNeeded(settings);
        };
        window.Show();
        window.Activate();
    }

    private void RegisterHotkeysIfNeeded(AppSettings settings)
    {
        if (_hwnd == IntPtr.Zero) return;

        if (settings.GlobalHotkeyEnabled && !_hotkeysRegistered) RegisterHotkeys();
        else if (!settings.GlobalHotkeyEnabled && _hotkeysRegistered)
        {
            Win32Helper.UnregisterHotKey(_hwnd, HotkeyToggle);
            Win32Helper.UnregisterHotKey(_hwnd, HotkeySnip);
            _hotkeysRegistered = false;
        }
    }

    private void BtnOpenDeck_Click(object sender, RoutedEventArgs e) => OpenMobileDeck();

    private void OpenMobileDeck()
    {
        try
        {
            Process.Start(new ProcessStartInfo(ViewModel.DeckServerUrl) { UseShellExecute = true });
        }
        catch { }
    }

    private void BtnCopyWebhook_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Windows.Clipboard.SetText(ViewModel.WebhookUrl);
            ViewModel.TriggerHud("🤖", "Endpoint copied", "Paste it into your agent hooks", 100, notify: true, kind: "Agent");
        }
        catch { }
    }

    // ==========================================
    // MEDIA / FOCUS / TABS / WEB / CHAT / CALL / DECK
    // ==========================================
    private void BtnToggleAmbient_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleAlbumAmbientGlow();
    private void BtnFocusMinus_Click(object sender, RoutedEventArgs e) => ViewModel.StepFocusMinutes(-5);
    private void BtnFocusPlus_Click(object sender, RoutedEventArgs e) => ViewModel.StepFocusMinutes(5);

    private void TabBar_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (ViewModel.Mode != IslandMode.Expanded) return;
        ViewModel.CycleTab(e.Delta < 0 ? 1 : -1);
        e.Handled = true;
    }

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (ViewModel.Mode != IslandMode.Expanded) return;

        // Keep native scrolling inside scrollable lists and vertical sliders.
        if (e.OriginalSource is DependencyObject source)
        {
            DependencyObject? node = source;
            while (node != null)
            {
                if (node is ListBox or TextBox or VerticalSliderTile or Slider)
                    return;
                node = node is Visual or System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(node)
                    : (node is FrameworkContentElement fce ? fce.Parent : null);
            }
        }

        if (ViewModel.SelectedPanel == CardPanel.Media)
        {
            ViewModel.Volume = Math.Clamp(ViewModel.Volume + (e.Delta > 0 ? 4 : -4), 0, 100);
        }
        else
        {
            ViewModel.CycleTab(e.Delta < 0 ? 1 : -1);
        }
        e.Handled = true;
    }

    private void WebUrl_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        OpenWebUrl(ViewModel.WebUrl);
        e.Handled = true;
    }

    private void BtnOpenWeb_Click(object sender, RoutedEventArgs e) => OpenWebUrl(ViewModel.WebUrl);

    private void SiteChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string url })
        {
            ViewModel.WebUrl = url;
            OpenWebUrl(url);
        }
    }

    private static void OpenWebUrl(string? raw)
    {
        var url = (raw ?? string.Empty).Trim();
        if (url.Length == 0) return;
        if (!url.Contains("://", StringComparison.Ordinal))
            url = "https://" + url;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return;

        try { Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true }); }
        catch { }
    }

    private void ChatChannel_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ViewModel.ToggleChat();
        e.Handled = true;
    }

    private void BtnToggleChat_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleChat();
    private void BtnToggleCall_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleCall();
    private void BtnResetCall_Click(object sender, RoutedEventArgs e) => ViewModel.ResetCall();
    private void BtnToggleDeck_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleDeck();

    // ==========================================
    // DRAG & DROP
    // ==========================================
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            ViewModel.AddShelfFiles(files);
        }
    }

    internal void PrepareVerificationFrame(IslandMode mode, CardPanel panel)
    {
        ViewModel.SelectedPanel = panel;
        ViewModel.Mode = mode;
        ApplyLook();
        ApplyModeLayout(mode, animate: false);
        IslandContainer.UpdateLayout();
        UpdateLayout();
    }

    protected override void OnClosed(EventArgs e)
    {
        _cursorTracker.Stop();
        _hoverTimer.Stop();
        _glassTimer.Stop();
        _glassSurface.SetCaptureExclusion(_hwnd, false);
        _glassSurface.Dispose();
        _trayService?.Dispose();
        _taskbarWindow?.Close();
        _taskbarWindow = null;

        if (_hwnd != IntPtr.Zero)
        {
            if (_hotkeysRegistered)
            {
                Win32Helper.UnregisterHotKey(_hwnd, HotkeyToggle);
                Win32Helper.UnregisterHotKey(_hwnd, HotkeySnip);
            }
            Win32Helper.RemoveClipboardFormatListener(_hwnd);
        }

        ViewModel.Shutdown();
        base.OnClosed(e);
    }
}
