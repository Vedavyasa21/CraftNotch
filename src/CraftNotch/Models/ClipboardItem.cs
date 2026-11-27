using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace CraftNotch.Models;

public class ClipboardItem
{
    private static readonly Regex HexColorRegex = new(@"^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8}|[0-9A-Fa-f]{3})$", RegexOptions.Compiled);

    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Content { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public bool IsPinned { get; set; }
    public bool IsUrl => Uri.TryCreate(Content, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    public ClipKind Kind
    {
        get
        {
            string trimmed = Content.Trim();
            if (IsUrl) return ClipKind.Link;
            if (HexColorRegex.IsMatch(trimmed)) return ClipKind.Color;
            if (trimmed.Length is >= 3 and <= 260 &&
                ((trimmed.Length >= 3 && char.IsLetter(trimmed[0]) && trimmed[1] == ':' && (trimmed[2] == '\\' || trimmed[2] == '/')) ||
                 trimmed.StartsWith("\\\\", StringComparison.Ordinal) ||
                 (trimmed.StartsWith('/') && !trimmed.StartsWith("//"))))
            {
                return ClipKind.Path;
            }
            if (trimmed.Contains('{') && trimmed.Contains('}') ||
                trimmed.Contains("=>") ||
                trimmed.Contains("function ") ||
                trimmed.Contains("public ") ||
                trimmed.Contains("const ") ||
                trimmed.Contains("import "))
            {
                return ClipKind.Code;
            }
            return ClipKind.Text;
        }
    }

    public string KindLabel => Kind switch
    {
        ClipKind.Link => "Link",
        ClipKind.Color => "Colour",
        ClipKind.Path => "Path",
        ClipKind.Code => "Code",
        _ => "Text"
    };

    public Brush KindBrush => new SolidColorBrush(Kind switch
    {
        ClipKind.Link => Color.FromRgb(90, 200, 250),
        ClipKind.Color => Color.FromRgb(255, 55, 95),
        ClipKind.Path => Color.FromRgb(255, 196, 61),
        ClipKind.Code => Color.FromRgb(218, 143, 255),
        _ => Color.FromRgb(201, 198, 190)
    });

    public string PreviewText => Content.Length > 72
        ? Content[..72].Replace("\r", " ").Replace("\n", " ") + "…"
        : Content.Replace("\r", " ").Replace("\n", " ");

    public string TimeAgo => Timestamp.ToString("HH:mm");
}
