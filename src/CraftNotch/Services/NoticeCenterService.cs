using System;
using System.Collections.ObjectModel;
using System.Linq;
using CraftNotch.Models;

namespace CraftNotch.Services;

/// <summary>Session log of everything the island announced, newest first.</summary>
public class NoticeCenterService
{
    private const int MaxNotices = 60;

    public ObservableCollection<NoticeItem> Notices { get; } = new();
    public int UnreadCount { get; private set; }

    public event Action? Changed;

    public void Push(string icon, string title, string detail, string kind = "Notice")
    {
        Notices.Insert(0, new NoticeItem
        {
            Icon = icon,
            Title = title,
            Detail = detail,
            Kind = kind,
            Timestamp = DateTime.Now
        });

        while (Notices.Count > MaxNotices) Notices.RemoveAt(Notices.Count - 1);
        UnreadCount = Math.Min(UnreadCount + 1, 99);
        Changed?.Invoke();
    }

    public void MarkAllRead()
    {
        UnreadCount = 0;
        Changed?.Invoke();
    }

    public void Clear()
    {
        Notices.Clear();
        UnreadCount = 0;
        Changed?.Invoke();
    }

    public NoticeItem? Latest => Notices.FirstOrDefault();
}
