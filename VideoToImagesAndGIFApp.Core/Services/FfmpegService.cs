using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using VideoToImagesAndGIFApp.Core.Models;

namespace VideoToImagesAndGIFApp.Core.Services;

public sealed class FfmpegService
{
    private const string WindowsUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";
    private const string LinuxUrl = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-linux64-gpl.tar.xz";

    private static readonly string Exe = OperatingSystem.IsWindows() ? ".exe" : "";

    public static string FfmpegPath { get; } = Resolve("ffmpeg");

    public static string FfprobePath { get; } = Resolve("ffprobe");

    public static bool IsReady => File.Exists(FfmpegPath) && File.Exists(FfprobePath);

    private static string Resolve(string name)
    {
        var file = name + Exe;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var full = Path.Combine(dir.Trim().Trim('"'), file);
            if (File.Exists(full)) return full;
        }
        return Path.Combine(Path.GetTempPath(), file);
    }

    public static async Task EnsureAsync(IProgress<double> progress, CancellationToken ct)
    {
        var archive = Path.Combine(Path.GetTempPath(), OperatingSystem.IsWindows() ? "ffmpeg.zip" : "ffmpeg.tar.xz");
        using (var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
        using (var resp = await http.GetAsync(OperatingSystem.IsWindows() ? WindowsUrl : LinuxUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? 0;
            await using var input = await resp.Content.ReadAsStreamAsync(ct);
            await using (var output = File.Create(archive))
            {
                var buffer = new byte[81920];
                long read = 0;
                int count;
                while ((count = await input.ReadAsync(buffer, ct)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, count), ct);
                    read += count;
                    if (total > 0) progress.Report(read * 100.0 / total);
                }
            }
        }
        if (OperatingSystem.IsWindows())
        {
            using var zip = ZipFile.OpenRead(archive);
            foreach (var entry in zip.Entries)
                if (Path.GetFileName(entry.FullName) is "ffmpeg.exe" or "ffprobe.exe")
                    entry.ExtractToFile(Path.Combine(Path.GetTempPath(), Path.GetFileName(entry.FullName)), true);
        }
        else
        {
            var dest = Path.Combine(Path.GetTempPath(), "ffmpeg-linux");
            Directory.CreateDirectory(dest);
            using var tar = Process.Start(new ProcessStartInfo
            {
                FileName = "tar",
                UseShellExecute = false,
                CreateNoWindow = true,
                ArgumentList = { "-xf", archive, "-C", dest }
            })!;
            await tar.WaitForExitAsync(ct);
            foreach (var name in new[] { "ffmpeg", "ffprobe" })
                File.Copy(Directory.EnumerateFiles(dest, name, SearchOption.AllDirectories).First(),
                    Path.Combine(Path.GetTempPath(), name), true);
            Directory.Delete(dest, true);
        }
        File.Delete(archive);
    }

    public async Task<VideoInfo> ProbeAsync(string input, CancellationToken ct)
    {
        var (code, output, error) = await RunAsync(FfprobePath, ArgsBuilder.Probe(input), null, ct);
        if (code != 0) throw new InvalidOperationException(error);
        using var doc = JsonDocument.Parse(output);
        var root = doc.RootElement;
        if (!root.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0)
            throw new InvalidOperationException("No video stream found");
        var stream = streams[0];
        var rate = stream.GetProperty("r_frame_rate").GetString()!.Split('/');
        return new VideoInfo(
            ParseDuration(root, stream),
            stream.GetProperty("width").GetInt32(),
            stream.GetProperty("height").GetInt32(),
            double.Parse(rate[0], CultureInfo.InvariantCulture) / double.Parse(rate[1], CultureInfo.InvariantCulture));
    }

    public async Task ConvertAsync(string[] args, double duration, IProgress<double> progress, CancellationToken ct)
    {
        var (code, _, error) = await RunAsync(FfmpegPath, args, line =>
        {
            if (line.StartsWith("out_time=", StringComparison.Ordinal))
                progress.Report(Math.Clamp(ParseTime(line[9..]) / duration * 100, 0, 100));
        }, ct);
        if (code != 0) throw new InvalidOperationException(LastLines(error));
    }

    private static double ParseDuration(JsonElement root, JsonElement stream) =>
        root.TryGetProperty("format", out var format) && format.TryGetProperty("duration", out var value)
            ? Number(value)
            : stream.TryGetProperty("duration", out var streamValue) ? Number(streamValue) : 0;

    private static double Number(JsonElement element) =>
        element.ValueKind == JsonValueKind.String
            ? double.Parse(element.GetString()!, CultureInfo.InvariantCulture)
            : element.GetDouble();

    private static double ParseTime(string value)
    {
        var parts = value.Split(':');
        return double.Parse(parts[0], CultureInfo.InvariantCulture) * 3600
             + double.Parse(parts[1], CultureInfo.InvariantCulture) * 60
             + double.Parse(parts[2], CultureInfo.InvariantCulture);
    }

    private static string LastLines(string error)
    {
        var lines = error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(Environment.NewLine, lines.TakeLast(3));
    }

    private static async Task<(int Code, string Output, string Error)> RunAsync(string tool, string[] args, Action<string>? onLine, CancellationToken ct)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = tool,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            }
        };
        foreach (var arg in args) process.StartInfo.ArgumentList.Add(arg);
        process.Start();
        var errorTask = process.StandardError.ReadToEndAsync();
        using var registration = ct.Register(() =>
        {
            try { process.Kill(true); }
            catch (InvalidOperationException) { }
        });
        var output = new StringBuilder();
        string? line;
        while ((line = await process.StandardOutput.ReadLineAsync(ct)) is not null)
        {
            if (onLine is null) output.AppendLine(line);
            else onLine(line);
        }
        await process.WaitForExitAsync(ct);
        return (process.ExitCode, output.ToString(), await errorTask);
    }
}
