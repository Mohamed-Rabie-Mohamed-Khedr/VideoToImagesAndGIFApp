using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using VideoToImagesAndGIFApp.Core.Models;
using VideoToImagesAndGIFApp.Core.Services;

namespace VideoToImagesAndGIFApp.Core.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly FfmpegService _ffmpeg = new();
    private CancellationTokenSource? _cts;
    private string _statusKey = "StatusReady";
    private string _detail = "";
    private string? _lastPath;

    [ObservableProperty] private string? _inputPath;
    [ObservableProperty] private VideoInfo? _video;
    [ObservableProperty] private OutputMode _mode = OutputMode.Images;
    [ObservableProperty] private ImageFormat _format = ImageFormat.Png;
    [ObservableProperty] private FrameMode _frameMode = FrameMode.FixedFps;
    [ObservableProperty] private double _fixedFps = 10;
    [ObservableProperty] private int _totalFrames = 100;
    [ObservableProperty] private int _quality = 80;
    [ObservableProperty] private bool _gifOriginalSize = true;
    [ObservableProperty] private int _gifWidth = 640;
    [ObservableProperty] private string _trimStart = "00:00:00";
    [ObservableProperty] private string _trimEnd = "00:00:00";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string? _outputPath;
    [ObservableProperty] private string _language = "en";

    public MainViewModel()
    {
        Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar" ? "ar" : "en";
        var s = SettingsStore.Load();
        if (s is not null)
        {
            _lastPath = s.InputPath;
            Mode = s.Mode;
            Format = s.Format;
            FrameMode = s.FrameMode;
            FixedFps = s.FixedFps;
            TotalFrames = s.TotalFrames;
            Quality = s.Quality;
            GifOriginalSize = s.GifOriginalSize;
            GifWidth = s.GifWidth;
            Language = s.Language;
        }
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(InputPath) or nameof(Mode) or nameof(Format) or nameof(FrameMode)
                or nameof(FixedFps) or nameof(TotalFrames) or nameof(Quality) or nameof(GifOriginalSize)
                or nameof(GifWidth) or nameof(Language))
                SettingsStore.Save(new(InputPath ?? _lastPath, Mode, Format, FrameMode, FixedFps, TotalFrames, Quality, GifOriginalSize, GifWidth, Language));
        };
        _ = EnsureFfmpegAsync();
    }

    private async Task EnsureFfmpegAsync()
    {
        if (FfmpegService.IsReady) return;
        _cts = new CancellationTokenSource();
        IsRunning = true;
        Progress = 0;
        SetStatus("StatusDownloading");
        try
        {
            await FfmpegService.EnsureAsync(new Progress<double>(p => Progress = p), _cts.Token);
            SetStatus("StatusReady");
        }
        catch (OperationCanceledException)
        {
            SetStatus("StatusCancelled");
        }
        catch (Exception ex)
        {
            SetStatus("StatusFailed", ex.Message);
        }
        finally
        {
            IsRunning = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    public bool IsImages { get => Mode == OutputMode.Images; set { if (value) Mode = OutputMode.Images; } }

    public bool IsGif { get => Mode == OutputMode.Gif; set { if (value) Mode = OutputMode.Gif; } }

    public bool IsFixedFps { get => FrameMode == FrameMode.FixedFps; set { if (value) FrameMode = FrameMode.FixedFps; } }

    public bool IsTotalCount { get => FrameMode == FrameMode.TotalCount; set { if (value) FrameMode = FrameMode.TotalCount; } }

    public bool GifCustomSize { get => !GifOriginalSize; set => GifOriginalSize = !value; }

    public bool IsIdle => !IsRunning;

    public bool IsDone => !IsRunning && OutputPath is not null;

    public string VideoSummary => Video?.Summary ?? "—";

    public string StatusText => _detail.Length == 0
        ? Localized(_statusKey)
        : $"{Localized(_statusKey)} — {_detail}";

    public FlowDirection FlowDirection => Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    private static string Localized(string key) => Application.Current.TryFindResource(key) as string ?? key;

    private void SetStatus(string key, string detail = "")
    {
        _statusKey = key;
        _detail = detail;
        OnPropertyChanged(nameof(StatusText));
    }

    private void ApplyLanguage()
    {
        var app = Application.Current;
        var dictionaries = app.Resources.MergedDictionaries;
        var old = dictionaries.First(d => d.Source?.OriginalString.Contains("Strings.") == true);
        dictionaries[dictionaries.IndexOf(old)] = new ResourceDictionary { Source = new Uri($"Resources/Strings.{Language}.xaml", UriKind.Relative) };
        OnPropertyChanged(nameof(FlowDirection));
        OnPropertyChanged(nameof(StatusText));
    }

    partial void OnInputPathChanged(string? value)
    {
        OutputPath = null;
        Progress = 0;
        StartCommand.NotifyCanExecuteChanged();
        _ = ProbeAsync(value!);
    }

    partial void OnVideoChanged(VideoInfo? value)
    {
        if (value is not null) TrimEnd = ArgsBuilder.FormatTime(value.Duration);
        StartCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(VideoSummary));
    }

    partial void OnModeChanged(OutputMode value)
    {
        OnPropertyChanged(nameof(IsImages));
        OnPropertyChanged(nameof(IsGif));
    }

    partial void OnFrameModeChanged(FrameMode value)
    {
        OnPropertyChanged(nameof(IsFixedFps));
        OnPropertyChanged(nameof(IsTotalCount));
    }

    partial void OnGifOriginalSizeChanged(bool value) => OnPropertyChanged(nameof(GifCustomSize));

    partial void OnIsRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(IsDone));
    }

    partial void OnOutputPathChanged(string? value) => OnPropertyChanged(nameof(IsDone));

    partial void OnLanguageChanged(string value) => ApplyLanguage();

    private async Task ProbeAsync(string path)
    {
        SetStatus("StatusProbing");
        try
        {
            Video = await _ffmpeg.ProbeAsync(path, CancellationToken.None);
            SetStatus("StatusReady");
        }
        catch (Exception ex)
        {
            Video = null;
            SetStatus("StatusFailed", ex.Message);
        }
    }

    private bool CanStart() => InputPath is not null && Video is not null;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        var input = InputPath!;
        var start = ArgsBuilder.ParseTime(TrimStart);
        var end = ArgsBuilder.ParseTime(TrimEnd);
        var duration = (end > 0 ? end : Video!.Duration) - start;
        var fps = ArgsBuilder.Fps(duration, FrameMode, FixedFps, TotalFrames);
        var count = FrameMode == FrameMode.TotalCount ? TotalFrames : (int?)null;
        _cts = new CancellationTokenSource();
        IsRunning = true;
        Progress = 0;
        SetStatus("StatusRunning");
        try
        {
            var output = OutputTarget(input);
            var args = Mode == OutputMode.Images
                ? ArgsBuilder.Images(input, output, Format, fps, count, Quality, start, end)
                : ArgsBuilder.Gif(input, output, fps, count, Quality, GifOriginalSize ? 0 : GifWidth, start, end);
            await _ffmpeg.ConvertAsync(args, duration, new Progress<double>(p => Progress = p), _cts.Token);
            OutputPath = output;
            Progress = 100;
            SetStatus("StatusDone");
            OpenOutput();
        }
        catch (OperationCanceledException)
        {
            SetStatus("StatusCancelled");
        }
        catch (Exception ex)
        {
            SetStatus("StatusFailed", ex.Message);
        }
        finally
        {
            IsRunning = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    private string OutputTarget(string input)
    {
        var dir = Path.GetDirectoryName(input)!;
        var name = Path.GetFileNameWithoutExtension(input);
        return Mode == OutputMode.Images
            ? Directory.CreateDirectory(NextPath(Path.Combine(dir, name + "_frames"))).FullName
            : NextPath(Path.Combine(dir, name + ".gif"));
    }

    private static string NextPath(string path)
    {
        var stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
        var ext = Path.GetExtension(path);
        for (var i = 2; Path.Exists(path); i++) path = $"{stem}_{i}{ext}";
        return path;
    }

    [RelayCommand]
    private void Browse()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Video files|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.ts;*.m4v;*.wmv;*.flv;*.mpg;*.mpeg|All files|*.*",
            InitialDirectory = Path.GetDirectoryName(InputPath ?? _lastPath) ?? ""
        };
        if (dialog.ShowDialog() == true) InputPath = dialog.FileName;
    }

    [RelayCommand]
    private void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private void OpenOutput()
    {
        var path = OutputPath!;
        if (Mode == OutputMode.Images)
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        else
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"/select,\"{path}\"" });
    }

    [RelayCommand]
    private void ToggleLanguage() => Language = Language == "ar" ? "en" : "ar";

    [RelayCommand]
    private void IncreaseFps() => FixedFps += 1;

    [RelayCommand]
    private void DecreaseFps() => FixedFps = Math.Max(1, FixedFps - 1);

    [RelayCommand]
    private void IncreaseFrames() => TotalFrames += 10;

    [RelayCommand]
    private void DecreaseFrames() => TotalFrames = Math.Max(1, TotalFrames - 10);

    [RelayCommand]
    private void IncreaseTrimStart() => TrimStart = ArgsBuilder.FormatTime(ArgsBuilder.ParseTime(TrimStart) + 1);

    [RelayCommand]
    private void DecreaseTrimStart() => TrimStart = ArgsBuilder.FormatTime(Math.Max(0, ArgsBuilder.ParseTime(TrimStart) - 1));

    [RelayCommand]
    private void IncreaseTrimEnd() => TrimEnd = ArgsBuilder.FormatTime(ArgsBuilder.ParseTime(TrimEnd) + 1);

    [RelayCommand]
    private void DecreaseTrimEnd() => TrimEnd = ArgsBuilder.FormatTime(Math.Max(0, ArgsBuilder.ParseTime(TrimEnd) - 1));
}
