using System;
using System.Windows.Media;

namespace CraftNotch.Models;

public sealed class TaskbarAppItem
{
    public IntPtr Hwnd { get; init; }
    public string Title { get; init; } = "";
    public string ExecutablePath { get; init; } = "";
    public ImageSource? Icon { get; init; }
    public bool HasIcon => Icon != null;
    public string FallbackInitial => string.IsNullOrWhiteSpace(Title) ? "A" : Title[..1].ToUpperInvariant();
    public bool IsRunning => Hwnd != IntPtr.Zero;
    public bool IsActive { get; init; }
    public bool IsPinned { get; init; }
}
