using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using CraftNotch.Models;

namespace CraftNotch.Services;

/// <summary>Lists recent screenshots captured by CraftNotch so the island can show them.</summary>
public class CaptureGalleryService
{
    public string FolderPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

    public List<CaptureItem> LoadRecent(int max = 12)
    {
        var results = new List<CaptureItem>();
        try
        {
            if (!Directory.Exists(FolderPath)) return results;

            var files = new DirectoryInfo(FolderPath)
                .EnumerateFiles("*.png")
                .OrderByDescending(f => f.LastWriteTime)
                .Take(max);

            foreach (var file in files)
            {
                results.Add(new CaptureItem
                {
                    FilePath = file.FullName,
                    Name = Path.GetFileNameWithoutExtension(file.Name),
                    CreatedAt = file.LastWriteTime,
                    SizeLabel = FormatSize(file.Length),
                    Thumbnail = LoadThumbnail(file.FullName)
                });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[CaptureGalleryService] {ex.Message}");
        }

        return results;
    }

    public void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(FolderPath);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(FolderPath) { UseShellExecute = true });
        }
        catch { }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F0} KB";
        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }

    private static BitmapSource? LoadThumbnail(string path)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 132;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
