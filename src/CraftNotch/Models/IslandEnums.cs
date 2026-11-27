namespace CraftNotch.Models;

public enum IslandMode
{
    Idle,
    Compact,
    Expanded,
    Slim,
    Hud,
    Overlay,
    Hidden
}

public enum IslandShape
{
    Island,
    Notch
}

public enum IslandEdge
{
    Top,
    Bottom
}

public enum IslandPosition
{
    Center,
    Left,
    Right,
    // Legacy aliases kept for deserializing older settings files.
    Top,
    Bottom
}

/// <summary>
/// Same members and tab order as NotchPixel's CardPanel.
/// </summary>
public enum CardPanel
{
    Media,
    Shelf,
    Clipboard,
    Widgets,
    Call,
    Tiles,
    Phone,
    Controls,
    Launcher,
    Notifications,
    Web,
    Chat,
    Agents,
    Deck
}

public enum HudKind
{
    Volume,
    Brightness,
    Charging,
    LowBattery,
    MicMuted,
    MicLive,
    Copied,
    LockKey,
    TimerDone,
    Notification,
    Welcome
}

public enum IdleFaceKind
{
    Time,
    Date,
    Weather,
    TimeWeather,
    Battery,
    SystemStats,
    Countdown,
    Pet,
    Clean
}

public enum PetKind
{
    Cat,
    Dog,
    Bunny
}

public enum PetAction
{
    Sit,
    Walk,
    Look,
    Sleep
}

public enum IslandLook
{
    Black,
    PureBlack,
    Graphite,
    Glass,
    Acrylic,
    Rose,
    Lavender,
    Peach,
    Sakura,
    CandyGlass
}

public enum MotionSpeed
{
    Smooth,
    Quick
}

public enum ClipFilter
{
    All,
    Text,
    Links,
    Pinned
}

public enum ClipKind
{
    Text,
    Link,
    Color,
    Path,
    Code
}

public enum ReminderRepeat
{
    Once,
    Daily,
    Weekdays,
    Weekly
}
