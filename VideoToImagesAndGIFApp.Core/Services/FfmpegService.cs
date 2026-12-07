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
    private const string DownloadUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

    public static string FfmpegPath { get; } = Path.Combine(Path.GetTempPath(), "ffmpeg.exe");

    public static string FfprobePath { get; } = Path.Combine(Path.GetTempPath(), "ffprobe.exe");

    public static bool IsReady => File.Exists(FfmpegPath) && File.Exists(FfprobePath);

    public static async Task EnsureAsync(IProgress<double> progress, CancellationToken ct)
    {
        var zip = Path.Combine(Path.GetTempPath(), "ffmpeg.zip");
        using (var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
        using (var resp = await http.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? 0;
            await using var input = await resp.Content.ReadAsStreamAsync(ct);
            await using (var output = File.Create(zip))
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
        using (var archive = ZipFile.OpenRead(zip))
            foreach (var entry in archive.Entries)
                if (Path.GetFileName(entry.FullName) is "ffmpeg.exe" or "ffprobe.exe")
                    entry.ExtractToFile(Path.Combine(Path.GetTempPath(), Path.GetFileName(entry.FullName)), true);
        File.Delete(zip);
    }

    public async Task<VideoInfo> ProbeAsync(string input, CancellationToken ct)
    {
        var (code, output, error) = await RunAsync("ffprobe.exe", ArgsBuilder.Probe(input), null, ct);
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
        var (code, _, error) = await RunAsync("ffmpeg.exe", args, line =>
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
                FileName = Path.Combine(Path.GetTempPath(), tool),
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
