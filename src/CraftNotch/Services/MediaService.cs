using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CraftNotch.Models;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace CraftNotch.Services;

public class MediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
    private GlobalSystemMediaTransportControlsSession? _currentSession;

    public event Action<MediaInfo>? MediaChanged;
    public MediaInfo CurrentMedia { get; private set; } = new();

    public bool HasSession => _currentSession != null;
    public bool IsShuffleEnabled => CurrentMedia.IsShuffleEnabled;
    public string RepeatMode => CurrentMedia.RepeatMode;

    public async Task InitializeAsync()
    {
        try
        {
            _sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (_sessionManager != null)
            {
                _sessionManager.CurrentSessionChanged += OnCurrentSessionChanged;
                UpdateCurrentSession(_sessionManager.GetCurrentSession());
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MediaService] Init failed: {ex.Message}");
        }
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        => UpdateCurrentSession(sender.GetCurrentSession());

    private void UpdateCurrentSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_currentSession != null)
        {
            _currentSession.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            _currentSession.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            _currentSession.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        }

        _currentSession = session;

        if (_currentSession != null)
        {
            _currentSession.MediaPropertiesChanged += OnMediaPropertiesChanged;
            _currentSession.PlaybackInfoChanged += OnPlaybackInfoChanged;
            _currentSession.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
            _ = RefreshMediaInfoAsync();
        }
        else
        {
            CurrentMedia = new MediaInfo();
            MediaChanged?.Invoke(CurrentMedia);
        }
    }

    private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
        => _ = RefreshMediaInfoAsync();

    private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
        => _ = RefreshMediaInfoAsync();

    private void OnTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
        => _ = RefreshMediaInfoAsync();

    public async Task RefreshMediaInfoAsync()
    {
        if (_currentSession == null) return;

        try
        {
            var props = await _currentSession.TryGetMediaPropertiesAsync();
            var playback = _currentSession.GetPlaybackInfo();
            var timeline = _currentSession.GetTimelineProperties();

            var info = new MediaInfo
            {
                Title = string.IsNullOrWhiteSpace(props?.Title) ? "Unknown Track" : props.Title,
                Artist = string.IsNullOrWhiteSpace(props?.Artist) ? "Unknown Artist" : props.Artist,
                IsPlaying = playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                Position = timeline?.Position ?? TimeSpan.Zero,
                Duration = ResolveDuration(timeline),
                SourceApp = _currentSession.SourceAppUserModelId ?? ""
            };

            ReadPlaybackOptions(playback, info);

            if (props?.Thumbnail != null)
            {
                try
                {
                    using var stream = await props.Thumbnail.OpenReadAsync();
                    var netStream = stream.AsStreamForRead();
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = netStream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    info.Thumbnail = bitmap;
                }
                catch { }
            }

            CurrentMedia = info;
            MediaChanged?.Invoke(info);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MediaService] Refresh error: {ex.Message}");
        }
    }

    private static TimeSpan ResolveDuration(GlobalSystemMediaTransportControlsSessionTimelineProperties? timeline)
    {
        if (timeline == null) return TimeSpan.FromSeconds(1);

        var end = timeline.EndTime;
        var start = timeline.StartTime;

        if (end <= TimeSpan.Zero) return TimeSpan.FromSeconds(1);
        if (start > TimeSpan.Zero && end > start) return end - start;
        return end;
    }

    /// <summary>Shuffle/repeat live on newer Windows builds only, so they are read and written reflectively.</summary>
    private static void ReadPlaybackOptions(GlobalSystemMediaTransportControlsSessionPlaybackInfo? playback, MediaInfo info)
    {
        if (playback == null) return;
        try
        {
            var shuffleProperty = playback.GetType().GetProperty("IsShuffleActive");
            if (shuffleProperty?.GetValue(playback) is bool shuffle) info.IsShuffleEnabled = shuffle;

            var repeatProperty = playback.GetType().GetProperty("AutoRepeatMode");
            var value = repeatProperty?.GetValue(playback);
            if (value != null)
            {
                info.RepeatMode = value.ToString() switch
                {
                    "Track" => "Track",
                    "List" => "List",
                    _ => "Off"
                };
            }
        }
        catch { }
    }

    public async Task<bool> ToggleShuffleAsync()
    {
        if (_currentSession == null) return false;
        try
        {
            var next = !CurrentMedia.IsShuffleEnabled;
            var method = _currentSession.GetType().GetMethod("TryChangeShuffleActiveAsync");
            if (method != null)
            {
                var result = method.Invoke(_currentSession, new object[] { next });
                if (result is Windows.Foundation.IAsyncOperation<bool> op)
                {
                    bool applied = await op;
                    if (applied) CurrentMedia.IsShuffleEnabled = next;
                    return applied;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MediaService] Shuffle: {ex.Message}");
        }

        // Player does not expose shuffle: keep a local visual toggle.
        CurrentMedia.IsShuffleEnabled = !CurrentMedia.IsShuffleEnabled;
        return true;
    }

    public async Task<bool> CycleRepeatAsync()
    {
        if (_currentSession == null) return false;

        string next = CurrentMedia.RepeatMode switch
        {
            "Off" => "Track",
            "Track" => "List",
            _ => "Off"
        };

        try
        {
            var method = _currentSession.GetType().GetMethod("TryChangeAutoRepeatModeAsync");
            if (method != null)
            {
                var parameter = method.GetParameters()[0];
                object value = Enum.Parse(parameter.ParameterType, next, true);
                var result = method.Invoke(_currentSession, new[] { value });
                if (result is Windows.Foundation.IAsyncOperation<bool> op)
                {
                    bool applied = await op;
                    if (applied) CurrentMedia.RepeatMode = next;
                    return applied;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MediaService] Repeat: {ex.Message}");
        }

        CurrentMedia.RepeatMode = next;
        return true;
    }

    public async Task TogglePlayPauseAsync()
    {
        if (_currentSession != null) await _currentSession.TryTogglePlayPauseAsync();
    }

    public async Task NextTrackAsync()
    {
        if (_currentSession != null) await _currentSession.TrySkipNextAsync();
    }

    public async Task PreviousTrackAsync()
    {
        if (_currentSession != null) await _currentSession.TrySkipPreviousAsync();
    }

    public void PlayPause() => _ = TogglePlayPauseAsync();
    public void Next() => _ = NextTrackAsync();
    public void Previous() => _ = PreviousTrackAsync();

    public async Task SeekAsync(double percentage)
    {
        if (_currentSession == null || CurrentMedia.Duration.TotalSeconds <= 0) return;

        var target = TimeSpan.FromTicks((long)(CurrentMedia.Duration.Ticks * (percentage / 100.0)));
        try
        {
            await _currentSession.TryChangePlaybackPositionAsync(target.Ticks);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MediaService] Seek: {ex.Message}");
        }
        finally
        {
            CurrentMedia.Position = target;
        }
    }
}
