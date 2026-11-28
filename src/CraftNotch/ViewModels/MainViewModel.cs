using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Media;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CraftNotch.Models;
using CraftNotch.Services;

namespace CraftNotch.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly DispatcherTimer _hudTimer;
    private readonly DispatcherTimer _collapseTimer;
    private readonly DispatcherTimer _pomodoroTimer;
    private readonly DispatcherTimer _ticker;
    private readonly DispatcherTimer _peakTimer;
    private readonly DispatcherTimer _settingsSaveTimer;
    private readonly DispatcherTimer _callTimer;
    private readonly List<LauncherApp> _allApps = new();

    private TimeSpan _timerTotal = TimeSpan.FromMinutes(25);
    private bool _isBreak;
    private bool _applyingSettings;

    public MediaService MediaService { get; }
    public AudioService AudioService { get; }
    public SystemMonitorService SystemMonitor { get; }
    public ClipboardService ClipboardService { get; }
    public AgentMonitorService AgentMonitor { get; }
    public WeatherService WeatherService { get; }
    public SettingsService SettingsService { get; }
    public DeckServerService DeckServer { get; }
    public ChatService Chat { get; }
    public OcclusionService OcclusionService { get; }
    public BrightnessService Brightness { get; }
    public ReminderService RemindersService { get; }
    public LauncherService LauncherService { get; }
    public NoticeCenterService NoticeCenter { get; }
    public CaptureGalleryService CaptureGallery { get; }
    public WidgetStoreService WidgetStore { get; }
    public LiveWallpaperService LiveWallpaper { get; }
    public TaskbarService Taskbar { get; }
    public DesktopWidgetsManager DesktopWidgets { get; }

    public bool IsClockWidgetPinned => SettingsService.Settings.WidgetClockEnabled;
    public bool IsCalendarWidgetPinned => SettingsService.Settings.WidgetCalendarEnabled;
    public bool IsWeatherWidgetPinned => SettingsService.Settings.WidgetWeatherEnabled;
    public bool IsFocusWidgetPinned => SettingsService.Settings.WidgetFocusEnabled;
    public bool IsStatsWidgetPinned => SettingsService.Settings.WidgetStatsEnabled;

    public void NotifyWidgetPinsChanged()
    {
        OnPropertyChanged(nameof(IsClockWidgetPinned));
        OnPropertyChanged(nameof(IsCalendarWidgetPinned));
        OnPropertyChanged(nameof(IsWeatherWidgetPinned));
        OnPropertyChanged(nameof(IsFocusWidgetPinned));
        OnPropertyChanged(nameof(IsStatsWidgetPinned));
    }

    // ==========================================
    // COLLECTIONS
    // ==========================================
    public ObservableCollection<ShelfItem> ShelfFiles { get; } = new();
    public ObservableCollection<ClipboardItem> FilteredClips { get; } = new();
    public ObservableCollection<LauncherApp> LauncherApps { get; } = new();
    public ObservableCollection<CaptureItem> Captures { get; } = new();
    public ObservableCollection<WeekDayItem> WeekDays { get; } = new();

    public ObservableCollection<NoticeItem> Notices => NoticeCenter.Notices;
    public ObservableCollection<ReminderItem> Reminders => RemindersService.Reminders;
    public ObservableCollection<TodoItem> Todos => WidgetStore.Todos;

    // ==========================================
    // ISLAND STATE
    // ==========================================
    private IslandMode _mode = IslandMode.Idle;
    public IslandMode Mode
    {
        get => _mode;
        set
        {
            if (!SetProperty(ref _mode, value)) return;
            OnPropertyChanged(nameof(IsExpanded));
            OnPropertyChanged(nameof(IsIdle));
            OnPropertyChanged(nameof(IsCompact));
            OnPropertyChanged(nameof(IsHud));
            OnPropertyChanged(nameof(IsOverlay));
        }
    }

    public bool IsExpanded => Mode == IslandMode.Expanded;
    public bool IsIdle => Mode == IslandMode.Idle;
    public bool IsCompact => Mode == IslandMode.Compact;
    public bool IsHud => Mode == IslandMode.Hud;
    public bool IsOverlay => Mode == IslandMode.Overlay;

    private IslandShape _shape = IslandShape.Island;
    public IslandShape Shape
    {
        get => _shape;
        set => SetProperty(ref _shape, value);
    }

    private IslandEdge _edge = IslandEdge.Top;
    public IslandEdge Edge
    {
        get => _edge;
        set => SetProperty(ref _edge, value);
    }

    private IslandPosition _position = IslandPosition.Center;
    public IslandPosition Position
    {
        get => _position;
        set => SetProperty(ref _position, value);
    }

    private CardPanel _selectedPanel = CardPanel.Media;
    public CardPanel SelectedPanel
    {
        get => _selectedPanel;
        set
        {
            if (!SetProperty(ref _selectedPanel, value)) return;
            if (value == CardPanel.Notifications) NoticeCenter.MarkAllRead();
            if (value == CardPanel.Clipboard) RefreshClips();
            if (value == CardPanel.Launcher && LauncherApps.Count == 0 && !IsLauncherLoading) _ = RefreshLauncherAsync();
        }
    }

    private IdleFaceKind _idleFace = IdleFaceKind.TimeWeather;
    public IdleFaceKind IdleFace
    {
        get => _idleFace;
        set
        {
            if (!SetProperty(ref _idleFace, value)) return;
            OnPropertyChanged(nameof(ShowIdleTime));
            OnPropertyChanged(nameof(ShowIdleDate));
            OnPropertyChanged(nameof(ShowIdleWeather));
            OnPropertyChanged(nameof(ShowIdleWeatherOnly));
            OnPropertyChanged(nameof(ShowIdleBattery));
            OnPropertyChanged(nameof(ShowIdleStats));
            OnPropertyChanged(nameof(ShowIdleCountdown));
            OnPropertyChanged(nameof(ShowIdlePet));
            OnPropertyChanged(nameof(ShowIdleClean));
        }
    }

    public bool ShowIdleTime => IdleFace is IdleFaceKind.Time or IdleFaceKind.TimeWeather;
    public bool ShowIdleDate => IdleFace == IdleFaceKind.Date;
    public bool ShowIdleWeather => IdleFace is IdleFaceKind.TimeWeather or IdleFaceKind.Weather;
    public bool ShowIdleWeatherOnly => IdleFace == IdleFaceKind.Weather;
    public bool ShowIdleBattery => IdleFace == IdleFaceKind.Battery;
    public bool ShowIdleStats => IdleFace == IdleFaceKind.SystemStats;
    public bool ShowIdleCountdown => IdleFace == IdleFaceKind.Countdown;
    public bool ShowIdlePet => IdleFace == IdleFaceKind.Pet;
    public bool ShowIdleClean => IdleFace == IdleFaceKind.Clean;

    private bool _albumAmbientGlow = true;
    public bool AlbumAmbientGlow
    {
        get => _albumAmbientGlow;
        set => SetProperty(ref _albumAmbientGlow, value);
    }

    public void ToggleAlbumAmbientGlow()
    {
        AlbumAmbientGlow = !AlbumAmbientGlow;
        SettingsService.Settings.AlbumAmbientGlow = AlbumAmbientGlow;
        QueueSettingsSave();
    }

    private bool _isPetEnabled = true;
    public bool IsPetEnabled
    {
        get => _isPetEnabled;
        set => SetProperty(ref _isPetEnabled, value);
    }

    private PetKind _petKind = PetKind.Cat;
    public PetKind PetKind
    {
        get => _petKind;
        set => SetProperty(ref _petKind, value);
    }

    private bool _isWaveformEnabled = true;
    public bool IsWaveformEnabled
    {
        get => _isWaveformEnabled;
        set => SetProperty(ref _isWaveformEnabled, value);
    }

    private MotionSpeed _animationSpeed = MotionSpeed.Smooth;
    public MotionSpeed AnimationSpeed
    {
        get => _animationSpeed;
        set => SetProperty(ref _animationSpeed, value);
    }

    private bool _reduceMotion;
    public bool ReduceMotion
    {
        get => _reduceMotion;
        set => SetProperty(ref _reduceMotion, value);
    }

    // ==========================================
    // MEDIA
    // ==========================================
    private MediaInfo _media = new();
    public MediaInfo Media
    {
        get => _media;
        set
        {
            if (!SetProperty(ref _media, value)) return;
            OnPropertyChanged(nameof(HasMediaPlaying));
            if (Mode == IslandMode.Idle && value.IsPlaying) Mode = IslandMode.Compact;
            else if (Mode == IslandMode.Compact && !value.IsPlaying) Mode = IslandMode.Idle;
        }
    }

    public bool HasMediaPlaying => Media.IsPlaying;

    // ==========================================
    // AUDIO
    // ==========================================
    private double _volume = 50;
    public double Volume
    {
        get => _volume;
        set
        {
            if (Math.Abs(_volume - value) < 0.01) return;
            _volume = value;
            OnPropertyChanged();
            AudioService.SetVolume((float)value);
        }
    }

    private bool _isMuted;
    public bool IsMuted
    {
        get => _isMuted;
        set => SetProperty(ref _isMuted, value);
    }

    private bool _isMicMuted;
    public bool IsMicMuted
    {
        get => _isMicMuted;
        set => SetProperty(ref _isMicMuted, value);
    }

    private double _audioPeak;
    public double AudioPeak
    {
        get => _audioPeak;
        set => SetProperty(ref _audioPeak, value);
    }

    // ==========================================
    // SYSTEM
    // ==========================================
    private int _cpu;
    public int Cpu
    {
        get => _cpu;
        set => SetProperty(ref _cpu, value);
    }

    private int _gpu;
    public int Gpu
    {
        get => _gpu;
        set => SetProperty(ref _gpu, value);
    }

    private int _ram;
    public int Ram
    {
        get => _ram;
        set => SetProperty(ref _ram, value);
    }

    private string _netDownLabel = "0 B/s";
    public string NetDownLabel
    {
        get => _netDownLabel;
        set => SetProperty(ref _netDownLabel, value);
    }

    private string _netUpLabel = "0 B/s";
    public string NetUpLabel
    {
        get => _netUpLabel;
        set => SetProperty(ref _netUpLabel, value);
    }

    private int _battery = 100;
    public int Battery
    {
        get => _battery;
        set => SetProperty(ref _battery, value);
    }

    private bool _isCharging;
    public bool IsCharging
    {
        get => _isCharging;
        set => SetProperty(ref _isCharging, value);
    }

    private int _pingMs = 24;
    public int PingMs
    {
        get => _pingMs;
        set => SetProperty(ref _pingMs, value);
    }

    private string _pingStatus = "Good";
    public string PingStatus
    {
        get => _pingStatus;
        set => SetProperty(ref _pingStatus, value);
    }

    public string UptimeText
    {
        get
        {
            var span = TimeSpan.FromMilliseconds(Environment.TickCount64);
            return span.TotalDays >= 1
                ? $"{(int)span.TotalDays}d {span.Hours}h up"
                : $"{span.Hours}h {span.Minutes}m up";
        }
    }

    // ==========================================
    // CLOCK & WEATHER
    // ==========================================
    public string CurrentTime => DateTime.Now.ToString(SettingsService.Settings.ShowSeconds ? "HH:mm:ss" : "HH:mm");
    public string CurrentDate => DateTime.Now.ToString("ddd, d MMM");
    public string CurrentDay => DateTime.Now.ToString("dddd");
    public string DayNumber => DateTime.Now.Day.ToString();
    public string DayOfWeekShort => DateTime.Now.ToString("ddd").ToUpperInvariant();
    public string MonthShort => DateTime.Now.ToString("MMM").ToUpperInvariant();
    public string IsoWeekLabel => $"Week {System.Globalization.ISOWeek.GetWeekOfYear(DateTime.Now)}";
    public string FocusSummary => $"{SettingsService.Settings.FocusMinutes} + {SettingsService.Settings.BreakMinutes} min";
    public int CornerRoundness => SettingsService.Settings.CornerRoundness;

    private WeatherInfo _weather = new();
    public WeatherInfo Weather
    {
        get => _weather;
        set => SetProperty(ref _weather, value);
    }

    public string CountdownText
    {
        get
        {
            var settings = SettingsService.Settings;
            if (settings.CountdownDate is not { } date) return "";
            var days = (date.Date - DateTime.Today).Days;
            if (days < 0) return "";
            string name = string.IsNullOrWhiteSpace(settings.CountdownName) ? "Countdown" : settings.CountdownName;
            if (days == 0) return $"{name} · today";
            return $"{name} · {days} day{(days == 1 ? "" : "s")} to go";
        }
    }

    public bool HasCountdown => !string.IsNullOrEmpty(CountdownText);

    // ==========================================
    // BRIGHTNESS
    // ==========================================
    private double _brightness = 100;
    public double BrightnessLevel
    {
        get => _brightness;
        set
        {
            var clamped = Math.Clamp(value, 20, 100);
            if (Math.Abs(_brightness - clamped) < 0.01) return;
            _brightness = clamped;
            OnPropertyChanged();
            Brightness.SetBrightness(clamped);
            QueueSettingsSave();
            TriggerHud("☀", "Brightness", $"{(int)clamped}%", clamped, notify: false, kind: "Brightness", showBar: true);
        }
    }

    private bool _nightLightEnabled;
    public bool NightLightEnabled
    {
        get => _nightLightEnabled;
        set
        {
            if (!SetProperty(ref _nightLightEnabled, value)) return;
            Brightness.SetNightLight(value);
            QueueSettingsSave();
            TriggerHud(value ? "🌙" : "🌞", "Night light", value ? "Warmer colours on" : "Colours restored",
                value ? 100 : 0, notify: true, kind: "Colour");
        }
    }

    // ==========================================
    // FOCUS TIMER
    // ==========================================
    private TimeSpan _timerRemaining = TimeSpan.FromMinutes(25);
    public TimeSpan TimerRemaining
    {
        get => _timerRemaining;
        set
        {
            if (!SetProperty(ref _timerRemaining, value)) return;
            OnPropertyChanged(nameof(FormattedTimer));
            OnPropertyChanged(nameof(TimerProgress));
        }
    }

    public string FormattedTimer => $"{(int)TimerRemaining.TotalMinutes:D2}:{TimerRemaining.Seconds:D2}";
    public double TimerProgress => _timerTotal.TotalSeconds > 0
        ? Math.Clamp((1 - TimerRemaining.TotalSeconds / _timerTotal.TotalSeconds) * 100, 0, 100)
        : 0;
    public string TimerLabel => _isBreak ? "Break" : "Focus";

    private bool _isTimerRunning;
    public bool IsTimerRunning
    {
        get => _isTimerRunning;
        set => SetProperty(ref _isTimerRunning, value);
    }

    // ==========================================
    // HUD
    // ==========================================
    private string _hudIcon = "🔊";
    public string HudIcon
    {
        get => _hudIcon;
        set => SetProperty(ref _hudIcon, value);
    }

    private string _hudTitle = "Volume";
    public string HudTitle
    {
        get => _hudTitle;
        set => SetProperty(ref _hudTitle, value);
    }

    private string _hudValue = "50%";
    public string HudValue
    {
        get => _hudValue;
        set => SetProperty(ref _hudValue, value);
    }

    private double _hudProgress = 50;
    public double HudProgress
    {
        get => _hudProgress;
        set => SetProperty(ref _hudProgress, value);
    }

    private bool _hudShowBar = true;
    public bool HudShowBar
    {
        get => _hudShowBar;
        set => SetProperty(ref _hudShowBar, value);
    }

    private bool _hudIsWide;
    public bool HudIsWide
    {
        get => _hudIsWide;
        set => SetProperty(ref _hudIsWide, value);
    }

    private string _hudKindName = "Volume";
    public string HudKindName
    {
        get => _hudKindName;
        set => SetProperty(ref _hudKindName, value);
    }

    // ==========================================
    // SHELF / CLIPS / TODO / REMINDERS / LAUNCHER
    // ==========================================
    public string ShelfSummary
    {
        get
        {
            if (ShelfFiles.Count == 0) return "Drop files to keep them close";
            long total = ShelfFiles.Sum(f => f.FileSizeBytes);
            return $"{ShelfFiles.Count} file{(ShelfFiles.Count == 1 ? "" : "s")} · {FormatBytes(total)}";
        }
    }

    private ClipFilter _selectedClipFilter = ClipFilter.All;
    public ClipFilter SelectedClipFilter
    {
        get => _selectedClipFilter;
        set
        {
            if (!SetProperty(ref _selectedClipFilter, value)) return;
            RefreshClips();
        }
    }

    public int ClipCount => FilteredClips.Count;
    public string ClipSummary => $"{ClipboardService.History.Count} saved · newest first";

    private string _newTodoText = "";
    public string NewTodoText
    {
        get => _newTodoText;
        set => SetProperty(ref _newTodoText, value);
    }

    private string _newReminderText = "";
    public string NewReminderText
    {
        get => _newReminderText;
        set => SetProperty(ref _newReminderText, value);
    }

    public int TodoCount => Todos.Count(t => !t.IsDone);
    public string TodosSummary => Todos.Count == 0 ? "Nothing here yet" : $"{TodoCount} open · {Todos.Count} total";

    public int ReminderCount => Reminders.Count(r => !r.IsDone);
    public string RemindersSummary => ReminderCount == 0 ? "No reminders set" : $"{ReminderCount} upcoming";

    public string NoteText
    {
        get => WidgetStore.Note;
        set
        {
            if (WidgetStore.Note == value) return;
            WidgetStore.Note = value;
            OnPropertyChanged();
        }
    }

    private string _launcherQuery = "";
    public string LauncherQuery
    {
        get => _launcherQuery;
        set
        {
            if (!SetProperty(ref _launcherQuery, value)) return;
            ApplyLauncherFilter();
        }
    }

    private bool _isLauncherLoading;
    public bool IsLauncherLoading
    {
        get => _isLauncherLoading;
        set => SetProperty(ref _isLauncherLoading, value);
    }

    public int CaptureCount => Captures.Count;
    public string CapturesSummary => Captures.Count == 0 ? "No screenshots yet" : $"{Captures.Count} recent";

    // ==========================================
    // NOTICES
    // ==========================================
    public int NoticeCount => NoticeCenter.Notices.Count;
    public int UnreadNotices => NoticeCenter.UnreadCount;
    public string NoticesSummary => NoticeCount == 0
        ? "What the island says lands here"
        : $"{NoticeCount} notice{(NoticeCount == 1 ? "" : "s")} · {UnreadNotices} new";

    // ==========================================
    // AGENT & DECK
    // ==========================================
    private AgentStatus _agent = new();
    public AgentStatus Agent
    {
        get => _agent;
        set => SetProperty(ref _agent, value);
    }

    // ==========================================
    // CALL
    // ==========================================
    private bool _isCallRunning;
    private DateTime _callStarted;
    private string _callElapsed = "00:00";

    public bool IsCallRunning
    {
        get => _isCallRunning;
        private set
        {
            if (SetProperty(ref _isCallRunning, value))
            {
                OnPropertyChanged(nameof(CallState));
                OnPropertyChanged(nameof(CallAccent));
            }
        }
    }

    public string CallState => IsCallRunning ? "ON CALL" : "READY";
    public string CallAccent => IsCallRunning ? "#FF453A" : "#8E8E93";

    public string CallElapsed
    {
        get => _callElapsed;
        private set => SetProperty(ref _callElapsed, value);
    }

    public void ToggleCall()
    {
        if (IsCallRunning)
        {
            _callTimer.Stop();
            IsCallRunning = false;
        }
        else
        {
            _callStarted = DateTime.Now;
            CallElapsed = "00:00";
            IsCallRunning = true;
            _callTimer.Start();
        }
    }

    public void ResetCall()
    {
        _callTimer.Stop();
        IsCallRunning = false;
        CallElapsed = "00:00";
    }

    // ==========================================
    // WEB
    // ==========================================
    private string _webUrl = "https://";

    public string WebUrl
    {
        get => _webUrl;
        set => SetProperty(ref _webUrl, value);
    }

    // ==========================================
    // CHAT
    // ==========================================
    private string _chatChannel = string.Empty;

    public string ChatChannel
    {
        get => _chatChannel;
        set => SetProperty(ref _chatChannel, value);
    }

    public ObservableCollection<ChatLine> ChatLines => Chat.Lines;
    public bool IsChatOn => Chat.IsOn;
    public string ChatState => Chat.IsOn ? $"LIVE · #{Chat.Channel}" : "OFF";

    public void ToggleChat()
    {
        if (Chat.IsOn) Chat.Stop();
        else Chat.Start(ChatChannel);
    }

    // ==========================================
    // DECK
    // ==========================================
    public bool IsDeckOn => DeckServer.IsRunning;
    public string DeckState => IsDeckOn ? "ON" : "OFF";
    public string DeckStateDetail => IsDeckOn
        ? "PC Deck is on"
        : "Stays off until you turn it on";

    public void ToggleDeck()
    {
        if (IsDeckOn) DeckServer.Stop();
        else DeckServer.Start(SettingsService.Settings.DeckPort);

        OnPropertyChanged(nameof(IsDeckOn));
        OnPropertyChanged(nameof(DeckState));
        OnPropertyChanged(nameof(DeckStateDetail));
        OnPropertyChanged(nameof(DeckServerUrl));
    }

    public string DeckServerUrl => DeckServer.ServerUrl;
    public string WebhookUrl => $"http://127.0.0.1:{SettingsService.Settings.DeckPort}/api/agent";

    // ==========================================
    // CONSTRUCTOR
    // ==========================================
    public MainViewModel()
    {
        SettingsService = new SettingsService();
        SettingsService.Load();

        MediaService = new MediaService();
        AudioService = new AudioService();
        SystemMonitor = new SystemMonitorService();
        ClipboardService = new ClipboardService();
        AgentMonitor = new AgentMonitorService();
        WeatherService = new WeatherService();
        DeckServer = new DeckServerService(SettingsService.Settings.DeckPort);
        Chat = new ChatService();
        OcclusionService = new OcclusionService();
        Brightness = new BrightnessService();
        RemindersService = new ReminderService();
        LauncherService = new LauncherService();
        NoticeCenter = new NoticeCenterService();
        CaptureGallery = new CaptureGalleryService();
        WidgetStore = new WidgetStoreService();
        LiveWallpaper = new LiveWallpaperService();
        Taskbar = new TaskbarService(SettingsService);
        DesktopWidgets = new DesktopWidgetsManager(this);
        RefreshWeekStrip();

        ClipboardService.History.CollectionChanged += OnClipboardHistoryChanged;

        ApplySettings(SettingsService.Settings);

        _hudTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.9) };
        _hudTimer.Tick += (_, _) =>
        {
            _hudTimer.Stop();
            if (Mode == IslandMode.Hud)
                Mode = Media.IsPlaying ? IslandMode.Compact : IslandMode.Idle;
        };

        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(540) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (Mode == IslandMode.Expanded)
                Mode = Media.IsPlaying ? IslandMode.Compact : IslandMode.Idle;
        };

        _pomodoroTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pomodoroTimer.Tick += (_, _) => TickPomodoro();

        _ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _ticker.Tick += (_, _) =>
        {
            Media.Advance(TimeSpan.FromSeconds(1));
            OnPropertyChanged(nameof(CurrentTime));
            OnPropertyChanged(nameof(CurrentDate));
            OnPropertyChanged(nameof(CurrentDay));
            OnPropertyChanged(nameof(DayNumber));
            OnPropertyChanged(nameof(DayOfWeekShort));
            OnPropertyChanged(nameof(MonthShort));
            OnPropertyChanged(nameof(IsoWeekLabel));
            OnPropertyChanged(nameof(UptimeText));
            OnPropertyChanged(nameof(CountdownText));
            OnPropertyChanged(nameof(HasCountdown));
            if (DateTime.Now.Hour == 0 && DateTime.Now.Minute == 0 && DateTime.Now.Second <= 1)
                RefreshWeekStrip();
        };

        _peakTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _peakTimer.Tick += (_, _) => AudioPeak = AudioService.GetPeakLevel();

        _callTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _callTimer.Tick += (_, _) =>
        {
            var span = DateTime.Now - _callStarted;
            CallElapsed = span.TotalHours >= 1
                ? span.ToString(@"h\:mm\:ss")
                : span.ToString(@"mm\:ss");
        };

        Chat.Changed += () => Dispatch(() =>
        {
            OnPropertyChanged(nameof(IsChatOn));
            OnPropertyChanged(nameof(ChatState));
        });

        _settingsSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _settingsSaveTimer.Tick += (_, _) =>
        {
            _settingsSaveTimer.Stop();
            if (!_applyingSettings) SettingsService.Save();
        };

        NoticeCenter.Changed += () =>
        {
            OnPropertyChanged(nameof(NoticeCount));
            OnPropertyChanged(nameof(UnreadNotices));
            OnPropertyChanged(nameof(NoticesSummary));
        };

        WireServiceEvents();
        WireDeckCallbacks();
    }

    private void WireServiceEvents()
    {
        MediaService.MediaChanged += m => Dispatch(() => Media = m);

        AudioService.VolumeChanged += (vol, muted) => Dispatch(() =>
        {
            _volume = vol;
            _isMuted = muted;
            OnPropertyChanged(nameof(Volume));
            OnPropertyChanged(nameof(IsMuted));
            TriggerHud(muted ? "🔇" : (vol > 55 ? "🔊" : "🔉"),
                muted ? "Muted" : "Volume", muted ? "Sound off" : $"{(int)vol}%",
                muted ? 0 : vol, notify: false, kind: "Volume", showBar: true);
        });

        AudioService.MicMuteChanged += micMuted => Dispatch(() =>
        {
            IsMicMuted = micMuted;
            TriggerHud("🎙", micMuted ? "Microphone muted" : "Microphone on", "",
                micMuted ? 0 : 100, notify: true, kind: micMuted ? "MicOff" : "MicOn");
        });

        SystemMonitor.PerformanceUpdated += (c, g, r) => Dispatch(() =>
        {
            Cpu = c;
            Gpu = g;
            Ram = r;
        });

        SystemMonitor.NetworkUpdated += (down, up) => Dispatch(() =>
        {
            NetDownLabel = down;
            NetUpLabel = up;
        });

        SystemMonitor.BatteryUpdated += (b, charging) => Dispatch(() =>
        {
            Battery = b;
            IsCharging = charging;
        });

        SystemMonitor.PingUpdated += (ms, status) => Dispatch(() =>
        {
            PingMs = ms;
            PingStatus = status;
        });

        SystemMonitor.LockKeyToggled += (key, on) => Dispatch(() =>
            TriggerHud("⌨", key, on ? "ON" : "OFF", on ? 100 : 0, notify: true, kind: "Input"));

        ClipboardService.ItemAdded += item => Dispatch(() =>
        {
            OnPropertyChanged(nameof(ClipSummary));
            RefreshClips();
            TriggerHud(item.IsUrl ? "🔗" : "📋", "Copied", Truncate(item.PreviewText, 34), 100, notify: true, kind: "Clipboard");
        });

        AgentMonitor.StatusChanged += status => Dispatch(() =>
        {
            Agent = status;
            if (status.State is AgentState.WaitingForUser or AgentState.Done)
                TriggerHud("🤖", status.Summary, status.Detail, 100, notify: true, kind: "Agent");
        });

        WeatherService.WeatherUpdated += (_, weather) => Dispatch(() => Weather = weather);

        RemindersService.ReminderDue += reminder => Dispatch(() =>
        {
            TriggerHud("⏰", reminder.Text, reminder.DueLabel, 100, notify: true, kind: "Reminder");
            try { SystemSounds.Exclamation.Play(); } catch { }
            OnPropertyChanged(nameof(ReminderCount));
            OnPropertyChanged(nameof(RemindersSummary));
        });

        WidgetStore.Todos.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(TodoCount));
            OnPropertyChanged(nameof(TodosSummary));
        };

        RemindersService.Reminders.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(ReminderCount));
            OnPropertyChanged(nameof(RemindersSummary));
        };

        OcclusionService.FullscreenChanged += (_, isFullscreen) => Dispatch(() =>
        {
            LiveWallpaper.SetOccluded(isFullscreen);
            if (!SettingsService.Settings.AutoHideInFullscreen) return;

            if (isFullscreen && Mode is not (IslandMode.Slim or IslandMode.Overlay or IslandMode.Hidden))
            {
                Mode = SettingsService.Settings.GameOverlayInFullscreen ? IslandMode.Overlay : IslandMode.Slim;
            }
            else if (!isFullscreen && Mode is IslandMode.Slim or IslandMode.Overlay)
            {
                Mode = Media.IsPlaying ? IslandMode.Compact : IslandMode.Idle;
            }
        });
    }

    private void WireDeckCallbacks()
    {
        DeckServer.GetStatusCallback = () => new
        {
            cpu = Cpu,
            ram = Ram,
            battery = Battery,
            isCharging = IsCharging,
            volume = (int)Volume,
            isMuted = IsMuted,
            isMicMuted = IsMicMuted,
            brightness = (int)BrightnessLevel,
            nightLight = NightLightEnabled,
            notices = NoticeCount,
            reminders = ReminderCount,
            media = new
            {
                title = Media.Title,
                artist = Media.Artist,
                isPlaying = Media.IsPlaying,
                progress = (int)Media.ProgressPercentage,
                shuffle = Media.IsShuffleEnabled,
                repeat = Media.RepeatMode
            },
            agent = new
            {
                name = Agent.AgentName,
                status = Agent.State.ToString(),
                action = Agent.Summary
            }
        };

        DeckServer.OnMouseMove = (dx, dy) => Win32Helper.mouse_event(Win32Helper.MOUSEEVENTF_MOVE, dx, dy, 0, UIntPtr.Zero);

        DeckServer.OnMouseClick = button =>
        {
            uint flags = button == "right"
                ? Win32Helper.MOUSEEVENTF_RIGHTDOWN | Win32Helper.MOUSEEVENTF_RIGHTUP
                : Win32Helper.MOUSEEVENTF_LEFTDOWN | Win32Helper.MOUSEEVENTF_LEFTUP;
            Win32Helper.mouse_event(flags, 0, 0, 0, UIntPtr.Zero);
        };

        DeckServer.OnMediaCommand = cmd =>
        {
            if (cmd == "playpause") MediaService.PlayPause();
            else if (cmd == "next") MediaService.Next();
            else if (cmd == "prev") MediaService.Previous();
            else if (cmd == "shuffle") _ = MediaService.ToggleShuffleAsync();
            else if (cmd == "repeat") _ = MediaService.CycleRepeatAsync();
        };

        DeckServer.OnVolumeChange = level => Dispatch(() => Volume = level);

        DeckServer.OnActionCommand = cmd => Dispatch(() =>
        {
            switch (cmd)
            {
                case "mute": AudioService.ToggleMute(); break;
                case "mic": AudioService.ToggleMicMute(); break;
                case "lock": Win32Helper.LockWorkStation(); break;
                case "snip": ScreenshotService.TriggerSnip(); break;
                case "nightlight": NightLightEnabled = !NightLightEnabled; break;
                case "expand":
                    Mode = Mode == IslandMode.Expanded ? IslandMode.Idle : IslandMode.Expanded;
                    break;
            }
        });

        DeckServer.OnAgentWebhook = (name, action, status) => Dispatch(() =>
        {
            Agent = new AgentStatus
            {
                AgentName = name,
                Summary = action,
                Detail = status,
                State = AgentState.Working,
                LastActivity = DateTime.Now
            };
            TriggerHud("🤖", name, action, 100, notify: true, kind: "Agent");
        });
    }

    // ==========================================
    // LIFECYCLE
    // ==========================================
    public async Task InitializeAsync()
    {
        AudioService.Initialize();
        _volume = AudioService.CurrentVolume;
        IsMuted = AudioService.IsMuted;
        IsMicMuted = AudioService.IsMicMuted;
        OnPropertyChanged(nameof(Volume));

        Brightness.Initialize(SettingsService.Settings.Brightness, SettingsService.Settings.NightLight);

        SystemMonitor.Start();
        AgentMonitor.Start();
        WeatherService.Start();
        OcclusionService.Start();
        RemindersService.Start();
        _ticker.Start();
        _peakTimer.Start();

        if (SettingsService.Settings.DeckServerEnabled)
            DeckServer.Start(SettingsService.Settings.DeckPort);

        LiveWallpaper.Apply(SettingsService.Settings.LiveWallpaperEnabled, SettingsService.Settings.LiveWallpaperPath);
        Taskbar.Start();

        await MediaService.InitializeAsync();
        await RefreshLauncherAsync();
        RefreshCaptures();

        OnPropertyChanged(nameof(DeckServerUrl));
        OnPropertyChanged(nameof(WebhookUrl));
    }

    public void Shutdown()
    {
        _hudTimer.Stop();
        _collapseTimer.Stop();
        _pomodoroTimer.Stop();
        _ticker.Stop();
        _peakTimer.Stop();
        _settingsSaveTimer.Stop();
        _callTimer.Stop();
        Chat.Dispose();

        WidgetStore.SaveNow();
        SettingsService.Save();

        AudioService.Dispose();
        SystemMonitor.Stop();
        AgentMonitor.Stop();
        DeckServer.Dispose();
        OcclusionService.Dispose();
        WeatherService.Dispose();
        Brightness.Dispose();
        RemindersService.Stop();
        LiveWallpaper.Dispose();
        Taskbar.Dispose();
        DesktopWidgets.Dispose();
    }

    public void ApplySettings(AppSettings settings)
    {
        _applyingSettings = true;
        try
        {
            Shape = settings.Shape;
            // Migrate legacy Top/Bottom stored in Position into Edge + Center.
            if (settings.Position == IslandPosition.Bottom)
            {
                settings.Edge = IslandEdge.Bottom;
                settings.Position = IslandPosition.Center;
            }
            else if (settings.Position == IslandPosition.Top)
            {
                settings.Edge = IslandEdge.Top;
                settings.Position = IslandPosition.Center;
            }
            Edge = settings.Edge;
            Position = settings.Position;
            IdleFace = settings.IdleFace;
            PetKind = settings.PetKind;
            IsPetEnabled = settings.VirtualPetEnabled;
            IsWaveformEnabled = settings.AudioVisualizerEnabled;
            AlbumAmbientGlow = settings.AlbumAmbientGlow;
            AnimationSpeed = settings.MotionSpeed;
            ReduceMotion = settings.ReduceMotion;
            OcclusionService.Enabled = settings.AutoHideInFullscreen;

            _brightness = Math.Clamp(settings.Brightness, 20, 100);
            OnPropertyChanged(nameof(BrightnessLevel));
            Brightness.SetBrightness(_brightness);

            _nightLightEnabled = settings.NightLight;
            OnPropertyChanged(nameof(NightLightEnabled));
            Brightness.SetNightLight(_nightLightEnabled);

            _timerTotal = TimeSpan.FromMinutes(Math.Clamp(
                _isBreak ? settings.BreakMinutes : settings.FocusMinutes, 1, 180));
            if (!IsTimerRunning)
            {
                _isBreak = false;
                _timerTotal = TimeSpan.FromMinutes(Math.Clamp(settings.FocusMinutes, 1, 180));
                TimerRemaining = _timerTotal;
            }

            OnPropertyChanged(nameof(CurrentTime));
            OnPropertyChanged(nameof(CurrentDate));
            OnPropertyChanged(nameof(TimerProgress));
            OnPropertyChanged(nameof(TimerLabel));
            OnPropertyChanged(nameof(FocusSummary));
            OnPropertyChanged(nameof(CornerRoundness));
            OnPropertyChanged(nameof(CountdownText));
            OnPropertyChanged(nameof(HasCountdown));
            OnPropertyChanged(nameof(DeckServerUrl));
            OnPropertyChanged(nameof(WebhookUrl));

            LiveWallpaper.Apply(settings.LiveWallpaperEnabled, settings.LiveWallpaperPath);
            Taskbar.ApplySettings(settings);
            DesktopWidgets.Sync();
            NotifyWidgetPinsChanged();

            if (settings.DeckServerEnabled && !DeckServer.IsRunning)
                DeckServer.Start(settings.DeckPort);
            else if (!settings.DeckServerEnabled && DeckServer.IsRunning)
                DeckServer.Stop();
        }
        finally
        {
            _applyingSettings = false;
        }
    }

    // ==========================================
    // HUD
    // ==========================================
    private static readonly CardPanel[] TabOrder =
    {
        CardPanel.Media,
        CardPanel.Web,
        CardPanel.Notifications,
        CardPanel.Chat,
        CardPanel.Agents,
        CardPanel.Shelf,
        CardPanel.Clipboard,
        CardPanel.Widgets,
        CardPanel.Controls,
        CardPanel.Launcher,
        CardPanel.Deck,
        CardPanel.Tiles,
        CardPanel.Call
    };

    public void CycleTab(int delta)
    {
        int idx = Array.IndexOf(TabOrder, SelectedPanel);
        if (idx < 0) idx = 0;
        int next = (idx + delta % TabOrder.Length + TabOrder.Length) % TabOrder.Length;
        SelectedPanel = TabOrder[next];
    }

    public void StepFocusMinutes(int deltaMinutes)
    {
        if (IsTimerRunning) return;
        int next = Math.Clamp((int)Math.Round(_timerTotal.TotalMinutes) + deltaMinutes, 5, 120);
        SettingsService.Settings.FocusMinutes = next;
        _isBreak = false;
        _timerTotal = TimeSpan.FromMinutes(next);
        TimerRemaining = _timerTotal;
        OnPropertyChanged(nameof(TimerLabel));
        OnPropertyChanged(nameof(TimerProgress));
        OnPropertyChanged(nameof(FocusSummary));
        QueueSettingsSave();
    }

    public void RefreshWeekStrip()
    {
        WeekDays.Clear();
        var today = DateTime.Today;
        var sunday = today.AddDays(-(int)today.DayOfWeek);
        string[] letters = { "S", "M", "T", "W", "T", "F", "S" };
        for (int i = 0; i < 7; i++)
        {
            var d = sunday.AddDays(i);
            WeekDays.Add(new WeekDayItem(letters[i], d.Day.ToString(), d.Date == today));
        }
    }

    public void TriggerHud(string icon, string title, string value, double progress, bool notify = false, string kind = "Notice", bool showBar = false)
    {
        HudIcon = icon;
        HudTitle = title;
        HudValue = value;
        HudProgress = progress;
        HudKindName = kind;
        HudShowBar = showBar || kind is "Volume" or "Brightness";
        HudIsWide = notify && kind is "Reminder" or "Agent" or "Focus";

        if (notify && SettingsService.Settings.NotificationsEnabled)
            NoticeCenter.Push(icon, title, value, kind);

        if (Mode != IslandMode.Expanded)
        {
            Mode = IslandMode.Hud;
            _hudTimer.Stop();
            _hudTimer.Start();
        }
    }

    // ==========================================
    // POINTER
    // ==========================================
    public void OnPointerEnter()
    {
        _collapseTimer.Stop();
        if (Mode != IslandMode.Expanded) Mode = IslandMode.Expanded;
    }

    public void OnPointerLeave()
    {
        _collapseTimer.Stop();
        if (Mode == IslandMode.Expanded) _collapseTimer.Start();
    }

    public void ToggleExpanded()
    {
        Mode = Mode == IslandMode.Expanded
            ? (Media.IsPlaying ? IslandMode.Compact : IslandMode.Idle)
            : IslandMode.Expanded;
    }

    // ==========================================
    // MEDIA ACTIONS
    // ==========================================
    public Task PlayPauseAsync() => MediaService.TogglePlayPauseAsync();
    public Task NextAsync() => MediaService.NextTrackAsync();
    public Task PreviousAsync() => MediaService.PreviousTrackAsync();
    public Task SeekAsync(double percent) => MediaService.SeekAsync(percent);

    public async Task ToggleShuffleAsync()
    {
        bool on = await MediaService.ToggleShuffleAsync();
        OnPropertyChanged(nameof(Media));
        TriggerHud("🔀", "Shuffle", on ? "On" : "Off", on ? 100 : 0, notify: true, kind: "Media");
    }

    public async Task CycleRepeatAsync()
    {
        await MediaService.CycleRepeatAsync();
        OnPropertyChanged(nameof(Media));
        TriggerHud("🔁", "Repeat", MediaService.RepeatMode, 100, notify: true, kind: "Media");
    }

    // ==========================================
    // CLIPBOARD
    // ==========================================
    private void OnClipboardHistoryChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshClips();

    public void RefreshClips()
    {
        IEnumerable<ClipboardItem> source = ClipboardService.History;

        source = SelectedClipFilter switch
        {
            ClipFilter.Links => source.Where(c => c.IsUrl),
            ClipFilter.Text => source.Where(c => !c.IsUrl),
            ClipFilter.Pinned => source.Where(c => c.IsPinned),
            _ => source
        };

        FilteredClips.Clear();
        foreach (var item in source) FilteredClips.Add(item);

        OnPropertyChanged(nameof(ClipCount));
        OnPropertyChanged(nameof(ClipSummary));
    }

    public void CopyClip(ClipboardItem item)
    {
        ClipboardService.CopyItem(item);
        TriggerHud("📋", "Re-copied", Truncate(item.PreviewText, 34), 100, notify: true, kind: "Clipboard");
    }

    public void TogglePinClip(ClipboardItem item)
    {
        ClipboardService.TogglePin(item);
        OnPropertyChanged(nameof(ClipSummary));
        RefreshClips();
        TriggerHud("📌", item.IsPinned ? "Pinned" : "Unpinned", Truncate(item.PreviewText, 30), 100);
    }

    public void RemoveClip(ClipboardItem item)
    {
        ClipboardService.Remove(item);
        RefreshClips();
    }

    public void ClearClips()
    {
        ClipboardService.Clear();
        RefreshClips();
        TriggerHud("🧹", "Clipboard cleared", "Pinned entries were kept", 100, notify: true, kind: "Clipboard");
    }

    // ==========================================
    // SHELF
    // ==========================================
    public void AddShelfFile(string path)
    {
        try
        {
            if (!System.IO.File.Exists(path)) return;
            if (ShelfFiles.Any(f => string.Equals(f.FilePath, path, StringComparison.OrdinalIgnoreCase))) return;

            var info = new System.IO.FileInfo(path);
            ShelfFiles.Insert(0, new ShelfItem
            {
                FilePath = path,
                FileSizeBytes = info.Length,
                AddedAt = DateTime.Now
            });

            OnPropertyChanged(nameof(ShelfSummary));
            TriggerHud("📁", "On the shelf", info.Name, 100, notify: true, kind: "Files");
        }
        catch { }
    }

    public void AddShelfFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths) AddShelfFile(path);
        if (ShelfFiles.Count > 0) SelectedPanel = CardPanel.Shelf;
    }

    public void RemoveShelfItem(ShelfItem item)
    {
        ShelfFiles.Remove(item);
        OnPropertyChanged(nameof(ShelfSummary));
    }

    public void ClearShelf()
    {
        ShelfFiles.Clear();
        OnPropertyChanged(nameof(ShelfSummary));
        TriggerHud("📁", "Shelf cleared", "Everything is back on disk", 100, notify: true, kind: "Files");
    }

    // ==========================================
    // TODO / NOTE / REMINDERS
    // ==========================================
    public void AddTodo()
    {
        string text = NewTodoText;
        if (string.IsNullOrWhiteSpace(text)) return;
        WidgetStore.AddTodo(text);
        NewTodoText = "";
        OnPropertyChanged(nameof(TodoCount));
        OnPropertyChanged(nameof(TodosSummary));
    }

    public void ToggleTodo(TodoItem item)
    {
        WidgetStore.ToggleTodo(item);
        OnPropertyChanged(nameof(TodoCount));
        OnPropertyChanged(nameof(TodosSummary));
    }

    public void RemoveTodo(TodoItem item)
    {
        WidgetStore.RemoveTodo(item);
        OnPropertyChanged(nameof(TodoCount));
        OnPropertyChanged(nameof(TodosSummary));
    }

    public void ClearDoneTodos()
    {
        WidgetStore.ClearDone();
        OnPropertyChanged(nameof(TodoCount));
        OnPropertyChanged(nameof(TodosSummary));
    }

    public void AddReminder(int minutes, ReminderRepeat repeat = ReminderRepeat.Once)
    {
        string text = string.IsNullOrWhiteSpace(NewReminderText) ? "Reminder" : NewReminderText.Trim();
        RemindersService.Add(text, DateTime.Now.AddMinutes(minutes), repeat);
        NewReminderText = "";
        OnPropertyChanged(nameof(ReminderCount));
        OnPropertyChanged(nameof(RemindersSummary));
        TriggerHud("⏰", "Reminder set", $"{text} · in {minutes} min", 100, notify: true, kind: "Reminder");
    }

    public void SnoozeReminder(ReminderItem item, int minutes)
    {
        RemindersService.Snooze(item, minutes);
        TriggerHud("😴", "Snoozed", $"{item.Text} · {minutes} min", 100, notify: true, kind: "Reminder");
    }

    public void DismissReminder(ReminderItem item)
    {
        RemindersService.Dismiss(item);
        OnPropertyChanged(nameof(ReminderCount));
        OnPropertyChanged(nameof(RemindersSummary));
    }

    // ==========================================
    // LAUNCHER & CAPTURES
    // ==========================================
    public async Task RefreshLauncherAsync()
    {
        if (IsLauncherLoading) return;
        IsLauncherLoading = true;
        try
        {
            var apps = await LauncherService.LoadAppsAsync();
            _allApps.Clear();
            _allApps.AddRange(apps);
            ApplyLauncherFilter();
        }
        finally
        {
            IsLauncherLoading = false;
        }
    }

    private void ApplyLauncherFilter()
    {
        string query = LauncherQuery.Trim();
        IEnumerable<LauncherApp> matches = _allApps;

        if (query.Length > 0)
        {
            matches = matches.Where(a => a.Name.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        LauncherApps.Clear();
        foreach (var app in matches.Take(120)) LauncherApps.Add(app);
    }

    public void LaunchApp(LauncherApp app)
    {
        LauncherService.Launch(app);
        TriggerHud("🚀", "Opening", app.Name, 100, notify: false);
    }

    public void RefreshCaptures()
    {
        Captures.Clear();
        foreach (var capture in CaptureGallery.LoadRecent()) Captures.Add(capture);
        OnPropertyChanged(nameof(CaptureCount));
        OnPropertyChanged(nameof(CapturesSummary));
    }

    // ==========================================
    // POMODORO
    // ==========================================
    public void TogglePomodoro()
    {
        if (IsTimerRunning)
        {
            _pomodoroTimer.Stop();
            IsTimerRunning = false;
            TriggerHud("⏸", _isBreak ? "Break paused" : "Focus paused", FormattedTimer, TimerProgress);
            return;
        }

        if (TimerRemaining <= TimeSpan.Zero) TimerRemaining = _timerTotal;
        _pomodoroTimer.Start();
        IsTimerRunning = true;
        TriggerHud("🎯", _isBreak ? "Break started" : "Focus started", FormattedTimer, TimerProgress);
    }

    public void ResetPomodoro()
    {
        _pomodoroTimer.Stop();
        IsTimerRunning = false;
        _isBreak = false;
        _timerTotal = TimeSpan.FromMinutes(Math.Clamp(SettingsService.Settings.FocusMinutes, 1, 180));
        TimerRemaining = _timerTotal;
        OnPropertyChanged(nameof(TimerLabel));
        OnPropertyChanged(nameof(TimerProgress));
    }

    private void TickPomodoro()
    {
        if (TimerRemaining.TotalSeconds > 1)
        {
            TimerRemaining = TimerRemaining.Subtract(TimeSpan.FromSeconds(1));
            return;
        }

        _pomodoroTimer.Stop();
        IsTimerRunning = false;

        try { SystemSounds.Asterisk.Play(); } catch { }

        if (_isBreak)
        {
            _isBreak = false;
            _timerTotal = TimeSpan.FromMinutes(Math.Clamp(SettingsService.Settings.FocusMinutes, 1, 180));
            TimerRemaining = _timerTotal;
            TriggerHud("🎯", "Break over", "Back to focus", 100, notify: true, kind: "Focus");
        }
        else
        {
            _isBreak = true;
            _timerTotal = TimeSpan.FromMinutes(Math.Clamp(SettingsService.Settings.BreakMinutes, 1, 60));
            TimerRemaining = _timerTotal;
            TriggerHud("☕", "Focus done", $"Take {SettingsService.Settings.BreakMinutes} min", 100, notify: true, kind: "Focus");
        }

        OnPropertyChanged(nameof(TimerLabel));
        OnPropertyChanged(nameof(TimerProgress));
    }

    // ==========================================
    // HELPERS
    // ==========================================
    private void QueueSettingsSave()
    {
        if (_applyingSettings) return;
        SettingsService.Settings.Brightness = BrightnessLevel;
        SettingsService.Settings.NightLight = NightLightEnabled;
        _settingsSaveTimer.Stop();
        _settingsSaveTimer.Start();
    }

    private static void Dispatch(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess()) action();
        else dispatcher.Invoke(action);
    }

    private static string Truncate(string value, int max)
        => string.IsNullOrEmpty(value) ? "" : value.Length <= max ? value : value[..max] + "…";

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}
