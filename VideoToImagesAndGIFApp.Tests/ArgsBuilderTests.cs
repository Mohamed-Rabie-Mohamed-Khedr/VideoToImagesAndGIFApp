using VideoToImagesAndGIFApp.Core.Models;
using VideoToImagesAndGIFApp.Core.Services;
using Xunit;

namespace VideoToImagesAndGIFApp.Tests;

public class ArgsBuilderTests
{
    [Fact]
    public void Fps_FixedMode_ReturnsFixedFps() =>
        Assert.Equal(10, ArgsBuilder.Fps(5, FrameMode.FixedFps, 10, 100));

    [Fact]
    public void Fps_TotalCountMode_ReturnsCountDividedByDuration() =>
        Assert.Equal(20, ArgsBuilder.Fps(5, FrameMode.TotalCount, 10, 100));

    [Fact]
    public void Probe_EndsWithInput_AndSelectsSingleVideoStream()
    {
        var args = ArgsBuilder.Probe("in.mp4");
        Assert.Equal("in.mp4", args[^1]);
        Assert.Contains("-select_streams", args);
        Assert.Contains("-of", args);
    }

    [Fact]
    public void Images_TotalCount_AddsFramesVAndFpsFilter()
    {
        var args = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Png, 20, 100, 80);
        Assert.Contains("-progress", args);
        Assert.Equal("100", args[Array.IndexOf(args, "-frames:v") + 1]);
        Assert.Equal("fps=20", args[Array.IndexOf(args, "-vf") + 1]);
    }

    [Fact]
    public void Images_FixedFps_OmitsFramesV() =>
        Assert.DoesNotContain("-frames:v", ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Png, 10, null, 80));

    [Fact]
    public void Images_Jpg_UsesQScaleMappedFromQuality()
    {
        var high = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Jpg, 10, null, 100);
        var mid = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Jpg, 10, null, 80);
        Assert.Equal("1", high[Array.IndexOf(high, "-q:v") + 1]);
        Assert.Equal("7", mid[Array.IndexOf(mid, "-q:v") + 1]);
        Assert.EndsWith("frame_%05d.jpg", high[^1]);
    }

    [Fact]
    public void Images_Webp_UsesQualityOption()
    {
        var args = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Webp, 10, null, 60);
        Assert.Equal("libwebp", args[Array.IndexOf(args, "-c:v") + 1]);
        Assert.Equal("60", args[Array.IndexOf(args, "-quality") + 1]);
        Assert.EndsWith("frame_%05d.webp", args[^1]);
    }

    [Fact]
    public void Images_Png_HasNoQualityOptions()
    {
        var args = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Png, 10, null, 50);
        Assert.DoesNotContain("-q:v", args);
        Assert.DoesNotContain("-quality", args);
        Assert.EndsWith("frame_%05d.png", args[^1]);
    }

    [Fact]
    public void Gif_QualityMapsToPaletteColors()
    {
        var args = ArgsBuilder.Gif("in.mp4", @"C:\out.gif", 10, null, 100, 0);
        var filter = args[Array.IndexOf(args, "-vf") + 1];
        Assert.Contains("palettegen=max_colors=256", filter);
        Assert.Contains("paletteuse", filter);
    }

    [Fact]
    public void Gif_OriginalWidth_OmitsScale()
    {
        var args = ArgsBuilder.Gif("in.mp4", @"C:\out.gif", 10, null, 80, 0);
        Assert.DoesNotContain(",scale=", args[Array.IndexOf(args, "-vf") + 1]);
        Assert.Equal(@"C:\out.gif", args[^1]);
    }

    [Fact]
    public void Gif_CustomWidth_ScalesToWidth()
    {
        var args = ArgsBuilder.Gif("in.mp4", @"C:\out.gif", 10, null, 80, 640);
        Assert.Contains(",scale=640:-1,", args[Array.IndexOf(args, "-vf") + 1]);
    }

    [Fact]
    public void Gif_TotalCount_AddsFramesV()
    {
        var args = ArgsBuilder.Gif("in.mp4", @"C:\out.gif", 20, 50, 80, 0);
        Assert.Equal("50", args[Array.IndexOf(args, "-frames:v") + 1]);
    }

    [Fact]
    public void Images_Trim_AddsSsAndTBeforeInput()
    {
        var args = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Png, 10, null, 80, 5, 15);
        Assert.Equal("5", args[Array.IndexOf(args, "-ss") + 1]);
        Assert.Equal("10", args[Array.IndexOf(args, "-t") + 1]);
        Assert.True(Array.IndexOf(args, "-ss") < Array.IndexOf(args, "-i"));
        Assert.True(Array.IndexOf(args, "-t") < Array.IndexOf(args, "-i"));
    }

    [Fact]
    public void Images_NoTrim_OmitsSsAndT()
    {
        var args = ArgsBuilder.Images("in.mp4", @"C:\out", ImageFormat.Png, 10, null, 80);
        Assert.DoesNotContain("-ss", args);
        Assert.DoesNotContain("-t", args);
    }

    [Fact]
    public void Gif_Trim_AddsSsAndT()
    {
        var args = ArgsBuilder.Gif("in.mp4", @"C:\out.gif", 10, null, 80, 0, 2, 8);
        Assert.Equal("2", args[Array.IndexOf(args, "-ss") + 1]);
        Assert.Equal("6", args[Array.IndexOf(args, "-t") + 1]);
    }

    [Fact]
    public void ParseTime_PartsAccumulateAsSexagesimal()
    {
        Assert.Equal(90, ArgsBuilder.ParseTime("00:01:30"));
        Assert.Equal(50.5, ArgsBuilder.ParseTime("00:50.5"));
        Assert.Equal(30, ArgsBuilder.ParseTime("30"));
    }

    [Fact]
    public void FormatTime_RendersHhMmSs() =>
        Assert.Equal("00:01:30", ArgsBuilder.FormatTime(90));
}
