using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using CraftNotch.Models;

namespace CraftNotch.Services;

/// <summary>Indexes Start-menu shortcuts so the island can act as a small app launcher.</summary>
public class LauncherService
{
    private static readonly string[] SkipWords =
    {
        "uninstall", "readme", "release notes", "documentation", "help", "website", "license"
    };

    public Task<List<LauncherApp>> LoadAppsAsync()
    {
        return Task.Run(() =>
        {
            var apps = new List<LauncherApp>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var root in GetStartMenuFolders())
            {
                if (!Directory.Exists(root)) continue;

                List<string> shortcuts;
                try
                {
                    shortcuts = Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories).ToList();
                }
                catch
                {
                    continue;
                }

                foreach (var path in shortcuts)
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (SkipWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                    if (!seen.Add(name)) continue;

                    apps.Add(new LauncherApp
                    {
                        Name = name,
                        TargetPath = path,
                        Source = root,
                        Icon = LoadIcon(path)
                    });
                }
            }

            return apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        });
    }

    public void Launch(LauncherApp app)
    {
        try
        {
            Process.Start(new ProcessStartInfo(app.TargetPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[LauncherService] {ex.Message}");
        }
    }

    private static IEnumerable<string> GetStartMenuFolders()
    {
        yield return Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
    }

    private static BitmapSource? LoadIcon(string shortcutPath)
    {
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(shortcutPath);
            if (icon == null) return null;
            var source = Imaging.CreateBitmapSourceFromHIcon(
                icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch
        {
            return null;
        }
    }
}
