using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace CraftNotch.Models;

public class NoticeItem
{
    public string Icon { get; set; } = "🔔";
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
    public string Kind { get; set; } = "Notice";
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public class ReminderItem : INotifyPropertyChanged
{
    private string _text = "";
    private DateTime _dueAt = DateTime.Now;
    private bool _isDone;

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Text { get => _text; set => Set(ref _text, value); }

    public DateTime DueAt
    {
        get => _dueAt;
        set { if (Set(ref _dueAt, value)) { OnPropertyChanged(nameof(DueLabel)); OnPropertyChanged(nameof(IsOverdue)); } }
    }

    public ReminderRepeat Repeat { get; set; } = ReminderRepeat.Once;
    public bool IsDone { get => _isDone; set { if (Set(ref _isDone, value)) OnPropertyChanged(nameof(IsOverdue)); } }

    public bool IsOverdue => !IsDone && DueAt <= DateTime.Now;

    public string DueLabel
    {
        get
        {
            var span = DueAt.Date - DateTime.Today;
            var time = DueAt.ToString("HH:mm");
            if (span.Days == 0) return $"Today {time}";
            if (span.Days == 1) return $"Tomorrow {time}";
            if (span.Days == -1) return $"Yesterday {time}";
            return $"{DueAt:MMM d} {time}";
        }
    }

    public string RepeatLabel => Repeat switch
    {
        ReminderRepeat.Daily => "Daily",
        ReminderRepeat.Weekdays => "Weekdays",
        ReminderRepeat.Weekly => "Weekly",
        _ => "Once"
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class TodoItem : INotifyPropertyChanged
{
    private string _text = "";
    private bool _isDone;

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Text { get => _text; set => Set(ref _text, value); }
    public bool IsDone { get => _isDone; set => Set(ref _isDone, value); }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

public class LauncherApp
{
    public string Name { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public string Source { get; set; } = "";
    public BitmapSource? Icon { get; set; }
    public string Initial => string.IsNullOrWhiteSpace(Name) ? "?" : Name.Trim()[..1].ToUpperInvariant();
}

public class CaptureItem
{
    public string FilePath { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public BitmapSource? Thumbnail { get; set; }
    public string SizeLabel { get; set; } = "";
}

public sealed record WeekDayItem(string DayLetter, string DayNumber, bool IsToday);
