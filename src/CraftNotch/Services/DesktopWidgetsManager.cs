using System;
using System.Collections.Generic;
using System.Windows;
using CraftNotch.Models;
using CraftNotch.ViewModels;

namespace CraftNotch.Services;

/// <summary>
/// Manages persistent home-screen / desktop widget cards (Clock, Calendar, Weather, Focus, Stats).
/// </summary>
public sealed class DesktopWidgetsManager : IDisposable
{
    private readonly MainViewModel _viewModel;
    private readonly Dictionary<string, DesktopWidgetWindow> _windows = new(StringComparer.OrdinalIgnoreCase);

    public DesktopWidgetsManager(MainViewModel viewModel)
    {
        _viewModel = viewModel;
    }

    public void Sync()
    {
        var s = _viewModel.SettingsService.Settings;
        SyncKind("Clock", s.WidgetClockEnabled, 28, 28);
        SyncKind("Calendar", s.WidgetCalendarEnabled, 28, 154);
        SyncKind("Weather", s.WidgetWeatherEnabled, 28, 294);
        SyncKind("Focus", s.WidgetFocusEnabled, Math.Max(28, SystemParameters.PrimaryScreenWidth - 252), 28);
        SyncKind("Stats", s.WidgetStatsEnabled, Math.Max(28, SystemParameters.PrimaryScreenWidth - 252), 160);

        foreach (var win in _windows.Values)
            win.ApplyAppearance();
    }

    public void ToggleWidget(string kind)
    {
        var s = _viewModel.SettingsService.Settings;
        switch (kind)
        {
            case "Clock": s.WidgetClockEnabled = !s.WidgetClockEnabled; break;
            case "Calendar": s.WidgetCalendarEnabled = !s.WidgetCalendarEnabled; break;
            case "Weather": s.WidgetWeatherEnabled = !s.WidgetWeatherEnabled; break;
            case "Focus": s.WidgetFocusEnabled = !s.WidgetFocusEnabled; break;
            case "Stats": s.WidgetStatsEnabled = !s.WidgetStatsEnabled; break;
        }
        _viewModel.SettingsService.Save();
        _viewModel.NotifyWidgetPinsChanged();
        Sync();
    }

    private void SyncKind(string kind, bool enabled, double defaultLeft, double defaultTop)
    {
        if (!enabled)
        {
            if (_windows.TryGetValue(kind, out var existing))
            {
                existing.Close();
                _windows.Remove(kind);
            }
            return;
        }

        var s = _viewModel.SettingsService.Settings;
        if (_windows.TryGetValue(kind, out var activeWin))
        {
            if (!s.WidgetPositions.ContainsKey(kind))
            {
                activeWin.Left = defaultLeft;
                activeWin.Top = defaultTop;
            }
            return;
        }
        double left = defaultLeft;
        double top = defaultTop;
        if (s.WidgetPositions.TryGetValue(kind, out var saved))
        {
            left = Math.Clamp(saved.Left, 0, Math.Max(0, SystemParameters.PrimaryScreenWidth - 160));
            top = Math.Clamp(saved.Top, 0, Math.Max(0, SystemParameters.PrimaryScreenHeight - 100));
        }

        var win = new DesktopWidgetWindow(_viewModel, kind, left, top);
        win.WidgetMoved += (_, pos) =>
        {
            _viewModel.SettingsService.Settings.WidgetPositions[pos.Kind] = new DesktopWidgetPos
            {
                Left = pos.Left,
                Top = pos.Top
            };
            _viewModel.SettingsService.Save();
        };
        win.WidgetClosed += (_, closedKind) => ToggleWidget(closedKind);
        _windows[kind] = win;
        win.Show();
    }

    public void Dispose()
    {
        foreach (var win in _windows.Values)
        {
            try { win.Close(); }
            catch { }
        }
        _windows.Clear();
    }
}
