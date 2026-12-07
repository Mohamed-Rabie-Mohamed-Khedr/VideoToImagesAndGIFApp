using System.IO;
using System.Text.Json;
using VideoToImagesAndGIFApp.Core.Models;

namespace VideoToImagesAndGIFApp.Core.Services;

public record Settings(string? InputPath, OutputMode Mode, ImageFormat Format, FrameMode FrameMode, double FixedFps, int TotalFrames, int Quality, bool GifOriginalSize, int GifWidth, string Language);

public static class SettingsStore
{
    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VideoToImagesAndGIFApp", "settings.json");

    public static Settings? Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) : null;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(Settings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(settings));
    }
}
