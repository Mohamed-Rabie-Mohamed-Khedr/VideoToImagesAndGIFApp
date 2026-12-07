using System.Globalization;

namespace VideoToImagesAndGIFApp.Core.Models;

public enum OutputMode { Images, Gif }

public enum ImageFormat { Png, Jpg, Webp }

public enum FrameMode { FixedFps, TotalCount }

public record VideoInfo(double Duration, int Width, int Height, double Fps)
{
    public string Summary => FormattableString.Invariant($"{Duration:0.##} s | {Width}x{Height} | {Fps:0.##} fps");
}
