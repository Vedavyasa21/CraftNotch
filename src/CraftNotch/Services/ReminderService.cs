using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;
using CraftNotch.Models;

namespace CraftNotch.Services;

/// <summary>Schedules one-off and repeating reminders and persists them between runs.</summary>
public class ReminderService
{
    private readonly DispatcherTimer _timer;
    private readonly string _filePath;
    private bool _loaded;

    public ObservableCollection<ReminderItem> Reminders { get; } = new();
    public event Action<ReminderItem>? ReminderDue;

    public ReminderService()
    {
        _filePath = Path.Combine(SettingsService.DataFolder, "reminders.json");
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _timer.Tick += (_, _) => CheckDue();
        Load();
    }

    public int UpcomingCount => Reminders.Count(r => !r.IsDone);

    public void Start()
    {
        if (!_loaded) Load();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    public ReminderItem Add(string text, DateTime dueAt, ReminderRepeat repeat = ReminderRepeat.Once)
    {
        var item = new ReminderItem { Text = text.Trim(), DueAt = dueAt, Repeat = repeat };
        Reminders.Insert(0, item);
        Save();
        return item;
    }

    public void Snooze(ReminderItem item, int minutes)
    {
        item.DueAt = DateTime.Now.AddMinutes(minutes);
        item.IsDone = false;
        Save();
    }

    public void Dismiss(ReminderItem item)
    {
        Reminders.Remove(item);
        Save();
    }

    public void MarkDone(ReminderItem item)
    {
        item.IsDone = true;
        Save();
    }

    private void CheckDue()
    {
        var due = Reminders.Where(r => !r.IsDone && r.DueAt <= DateTime.Now).ToList();
        foreach (var item in due)
        {
            ReminderDue?.Invoke(item);

            if (item.Repeat == ReminderRepeat.Once)
            {
                item.IsDone = true;
            }
            else
            {
                item.DueAt = NextOccurrence(item);
            }
        }

        if (due.Count > 0) Save();
    }

    private static DateTime NextOccurrence(ReminderItem item)
    {
        var next = item.DueAt;
        do
        {
            next = item.Repeat switch
            {
                ReminderRepeat.Daily => next.AddDays(1),
                ReminderRepeat.Weekdays => NextWeekday(next),
                ReminderRepeat.Weekly => next.AddDays(7),
                _ => next.AddDays(1)
            };
        } while (next <= DateTime.Now);
        return next;
    }

    private static DateTime NextWeekday(DateTime from)
    {
        var next = from.AddDays(1);
        while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) next = next.AddDays(1);
        return next;
    }

    private void Load()
    {
        _loaded = true;
        try
        {
            if (!File.Exists(_filePath)) return;
            var items = JsonSerializer.Deserialize<ObservableCollection<ReminderItem>>(File.ReadAllText(_filePath));
            if (items == null) return;
            Reminders.Clear();
            foreach (var item in items.OrderBy(r => r.DueAt)) Reminders.Add(item);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ReminderService] load: {ex.Message}");
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsService.DataFolder);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(Reminders, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ReminderService] save: {ex.Message}");
        }
    }
}
