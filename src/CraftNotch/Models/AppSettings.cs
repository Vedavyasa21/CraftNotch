using System;
using System.Collections.Generic;

namespace CraftNotch.Models;

public class AppSettings
{
    public IslandShape Shape { get; set; } = IslandShape.Island;
    public IslandEdge Edge { get; set; } = IslandEdge.Top;
    public IslandPosition Position { get; set; } = IslandPosition.Center;
    public IdleFaceKind IdleFace { get; set; } = IdleFaceKind.TimeWeather;
    public bool StartWithWindows { get; set; }
    public bool DeckServerEnabled { get; set; } = true;
    public int DeckPort { get; set; } = 48823;
    public bool VirtualPetEnabled { get; set; } = true;
    public PetKind PetKind { get; set; } = PetKind.Cat;
    public bool AutoHideInFullscreen { get; set; } = true;
    public bool GameOverlayInFullscreen { get; set; } = true;
    public bool AudioVisualizerEnabled { get; set; } = true;
    public bool AlbumAmbientGlow { get; set; } = true;
    public bool GlobalHotkeyEnabled { get; set; } = true;
    public bool AgentMonitorEnabled { get; set; } = true;
    public bool NotificationsEnabled { get; set; } = true;
    public bool ShowSeconds { get; set; }
    public IslandLook Look { get; set; } = IslandLook.Glass;
    public int GlassBlur { get; set; } = 16;
    public int CornerRoundness { get; set; } = 100;
    public MotionSpeed MotionSpeed { get; set; } = MotionSpeed.Smooth;
    public bool ReduceMotion { get; set; }
    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    public string CountdownName { get; set; } = "";
    public DateTime? CountdownDate { get; set; }
    public double Brightness { get; set; } = 100;
    public bool NightLight { get; set; }
    public bool LiveWallpaperEnabled { get; set; }
    public string LiveWallpaperPath { get; set; } = "";
    public bool TaskbarEnabled { get; set; } = true;
    public bool TaskbarHideOverMaximized { get; set; } = true;
    public bool TaskbarShowAllTrayIcons { get; set; }
    public bool HideWindowsTaskbar { get; set; }
    public List<string> PinnedTaskbarApps { get; set; } = new();
    public bool WidgetClockEnabled { get; set; } = true;
    public bool WidgetCalendarEnabled { get; set; }
    public bool WidgetWeatherEnabled { get; set; }
    public bool WidgetFocusEnabled { get; set; }
    public bool WidgetStatsEnabled { get; set; }
    public Dictionary<string, DesktopWidgetPos> WidgetPositions { get; set; } = new();
}

public sealed class DesktopWidgetPos
{
    public double Left { get; set; }
    public double Top { get; set; }
}
