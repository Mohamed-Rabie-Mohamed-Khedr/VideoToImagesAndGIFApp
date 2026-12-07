using System.Globalization;
using System.IO;
using VideoToImagesAndGIFApp.Core.Models;

namespace VideoToImagesAndGIFApp.Core.Services;

public static class ArgsBuilder
{
    public static string[] Probe(string input) =>
    [
        "-v", "error", "-select_streams", "v:0",
        "-show_entries", "stream=width,height,r_frame_rate:format=duration",
        "-of", "json", input
    ];

    public static double Fps(double duration, FrameMode mode, double fixedFps, int totalFrames) =>
        mode == FrameMode.TotalCount ? totalFrames / duration : fixedFps;

    public static string[] Images(string input, string outputDir, ImageFormat format, double fps, int? count, int quality)
    {
        var ext = format switch { ImageFormat.Png => "png", ImageFormat.Jpg => "jpg", _ => "webp" };
        var args = new List<string> { "-y", "-progress", "pipe:1", "-nostats", "-i", input, "-vf", FpsFilter(fps) };
        if (count is { } c) args.AddRange(["-frames:v", c.ToString(CultureInfo.InvariantCulture)]);
        if (format == ImageFormat.Jpg) args.AddRange(["-q:v", JpegQuality(quality)]);
        if (format == ImageFormat.Webp) args.AddRange(["-c:v", "libwebp", "-quality", quality.ToString(CultureInfo.InvariantCulture)]);
        args.AddRange(["-start_number", "1", Path.Combine(outputDir, $"frame_%05d.{ext}")]);
        return [.. args];
    }

    public static string[] Gif(string input, string output, double fps, int? count, int quality, int width)
    {
        var colors = 4 + (quality - 1) * 252 / 99;
        var scale = width > 0 ? $"scale={width}:-1," : "";
        var filter = $"{FpsFilter(fps)},{scale}split[s0][s1];[s0]palettegen=max_colors={colors}:stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=5";
        var args = new List<string> { "-y", "-progress", "pipe:1", "-nostats", "-i", input, "-vf", filter };
        if (count is { } c) args.AddRange(["-frames:v", c.ToString(CultureInfo.InvariantCulture)]);
        args.Add(output);
        return [.. args];
    }

    private static string FpsFilter(double fps) => $"fps={fps.ToString("0.###", CultureInfo.InvariantCulture)}";

    private static string JpegQuality(int quality) => Math.Round(31 - quality * 0.3).ToString(CultureInfo.InvariantCulture);
}
