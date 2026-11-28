using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CraftNotch.Models;

public class MediaInfo : INotifyPropertyChanged
{
    private string _title = "Nothing playing";
    private string _artist = "Start something and it shows here";
    private bool _isPlaying;
    private TimeSpan _position = TimeSpan.Zero;
    private TimeSpan _duration = TimeSpan.FromSeconds(1);
    private BitmapSource? _thumbnail;
    private string _sourceApp = "";
    private bool _isShuffleEnabled;
    private string _repeatMode = "Off";
    private Color _accentColor = Color.FromRgb(59, 227, 166);

    public string Title { get => _title; set => Set(ref _title, value); }
    public string Artist { get => _artist; set => Set(ref _artist, value); }

    public bool IsPlaying
    {
        get => _isPlaying;
        set { if (Set(ref _isPlaying, value)) OnPropertyChanged(nameof(TransportGlyph)); }
    }

    public TimeSpan Position
    {
        get => _position;
        set
        {
            if (Set(ref _position, value))
            {
                OnPropertyChanged(nameof(ProgressPercentage));
                OnPropertyChanged(nameof(FormattedPosition));
                OnPropertyChanged(nameof(FormattedRemaining));
            }
        }
    }

    public TimeSpan Duration
    {
        get => _duration;
        set
        {
            var safe = value <= TimeSpan.Zero ? TimeSpan.FromSeconds(1) : value;
            if (Set(ref _duration, safe))
            {
                OnPropertyChanged(nameof(ProgressPercentage));
                OnPropertyChanged(nameof(FormattedDuration));
                OnPropertyChanged(nameof(FormattedRemaining));
            }
        }
    }

    public BitmapSource? Thumbnail
    {
        get => _thumbnail;
        set
        {
            if (Set(ref _thumbnail, value))
            {
                AccentColor = ExtractVibrantColor(value);
            }
        }
    }

    public Color AccentColor
    {
        get => _accentColor;
        private set
        {
            if (Set(ref _accentColor, value))
            {
                OnPropertyChanged(nameof(AmbientBrush));
                OnPropertyChanged(nameof(AccentBrush));
                OnPropertyChanged(nameof(ArtistBrush));
            }
        }
    }

    public Brush AmbientBrush
    {
        get
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0x7A, _accentColor.R, _accentColor.G, _accentColor.B), 0.0));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0x3E, (byte)(_accentColor.R * 0.7), (byte)(_accentColor.G * 0.5), (byte)Math.Min(255, _accentColor.B * 0.8 + 40)), 0.55));
            g.GradientStops.Add(new GradientStop(Color.FromArgb(0x18, _accentColor.R, _accentColor.G, _accentColor.B), 1.0));
            return g;
        }
    }

    public Brush AccentBrush => new SolidColorBrush(_accentColor);

    public Brush ArtistBrush => new SolidColorBrush(Color.FromRgb(
        (byte)Math.Min(255, _accentColor.R * 0.65 + 90),
        (byte)Math.Min(255, _accentColor.G * 0.65 + 90),
        (byte)Math.Min(255, _accentColor.B * 0.65 + 90)));

    public string FormattedRemaining
    {
        get
        {
            var rem = Duration > Position ? Duration - Position : TimeSpan.Zero;
            return $"-{(int)rem.TotalMinutes}:{rem.Seconds:D2}";
        }
    }

    public string SourceApp
    {
        get => _sourceApp;
        set { if (Set(ref _sourceApp, value)) OnPropertyChanged(nameof(SourceLabel)); }
    }

    public bool IsShuffleEnabled { get => _isShuffleEnabled; set => Set(ref _isShuffleEnabled, value); }
    public string RepeatMode { get => _repeatMode; set => Set(ref _repeatMode, value); }

    public string TransportGlyph => IsPlaying ? "⏸" : "▶";

    public double ProgressPercentage =>
        Duration.TotalSeconds > 0
            ? Math.Clamp(Position.TotalSeconds / Duration.TotalSeconds * 100.0, 0, 100)
            : 0;

    public string FormattedPosition => $"{(int)Position.TotalMinutes}:{Position.Seconds:D2}";
    public string FormattedDuration => $"{(int)Duration.TotalMinutes}:{Duration.Seconds:D2}";

    /// <summary>Friendly app name for the source badge.</summary>
    public string SourceLabel
    {
        get
        {
            if (string.IsNullOrWhiteSpace(SourceApp)) return "";
            string id = SourceApp.ToLowerInvariant();
            if (id.Contains("spotify")) return "Spotify";
            if (id.Contains("msedge")) return "Edge";
            if (id.Contains("chrome")) return "Chrome";
            if (id.Contains("firefox")) return "Firefox";
            if (id.Contains("zune") || id.Contains("mediaplayer")) return "Media Player";
            if (id.Contains("vlc")) return "VLC";
            if (id.Contains("foobar")) return "foobar2000";
            if (id.Contains("amazonmusic")) return "Amazon Music";
            if (id.Contains("applemusic")) return "Apple Music";
            if (id.Contains("tidal")) return "TIDAL";

            var last = SourceApp.Split('\\', '!', '/');
            var candidate = last[^1];
            if (candidate.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                candidate = candidate[..^4];
            return candidate.Length > 18 ? candidate[..18] + "…" : candidate;
        }
    }

    public string SourceInitial => string.IsNullOrWhiteSpace(SourceLabel) ? "M" : SourceLabel[..1].ToUpperInvariant();

    /// <summary>Advances the local playhead between GSMTC timeline events.</summary>
    public void Advance(TimeSpan delta)
    {
        if (!IsPlaying || Duration <= TimeSpan.Zero) return;
        var next = Position + delta;
        Position = next >= Duration ? Duration : next;
    }

    private static Color ExtractVibrantColor(BitmapSource? source)
    {
        var fallback = Color.FromRgb(59, 227, 166);
        if (source == null) return fallback;

        try
        {
            var scaled = new TransformedBitmap(source, new ScaleTransform(
                12.0 / Math.Max(1, source.PixelWidth),
                12.0 / Math.Max(1, source.PixelHeight)));
            var converted = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[12 * 12 * 4];
            converted.CopyPixels(pixels, 12 * 4, 0);

            double bestScore = -1;
            Color best = fallback;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte b = pixels[i];
                byte g = pixels[i + 1];
                byte r = pixels[i + 2];
                byte a = pixels[i + 3];
                if (a < 160) continue;

                int max = Math.Max(r, Math.Max(g, b));
                int min = Math.Min(r, Math.Min(g, b));
                int chroma = max - min;
                if (max < 45 || chroma < 24) continue;

                double score = chroma * (0.4 + 0.6 * (max / 255.0));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = Color.FromRgb(r, g, b);
                }
            }

            return best;
        }
        catch
        {
            return fallback;
        }
    }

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
