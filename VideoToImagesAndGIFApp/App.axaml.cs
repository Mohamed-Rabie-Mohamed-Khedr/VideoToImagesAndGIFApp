using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using VideoToImagesAndGIFApp.Core.ViewModels;
using VideoToImagesAndGIFApp.Views;

namespace VideoToImagesAndGIFApp;

public partial class App : Application
{
    private Window? _window;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Styles.Add((Styles)AvaloniaRuntimeXamlLoader.Load(Resource("Theme.axaml"))!);
        Resources.MergedDictionaries.Add((ResourceDictionary)AvaloniaRuntimeXamlLoader.Load(Resource("Strings.en.axaml"))!);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        MainViewModel.Translate = key => Resources.TryGetResource(key, null, out var value) ? value as string ?? key : key;
        MainViewModel.LanguageChanged = ApplyLanguage;
        MainViewModel.PickFile = PickFileAsync;
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            _window = window;
            desktop.MainWindow = window;
            window.Icon = new WindowIcon(Path.Combine(AppContext.BaseDirectory, "AppIcon.ico"));
            ApplyLanguage(((MainViewModel)window.DataContext!).Language);
        }
        base.OnFrameworkInitializationCompleted();
    }

    private void ApplyLanguage(string language)
    {
        Resources.MergedDictionaries[0] = (ResourceDictionary)AvaloniaRuntimeXamlLoader.Load(Resource($"Strings.{language}.axaml"))!;
        if (_window is not null)
            _window.FlowDirection = language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    private static Stream Resource(string name) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!;

    private static async Task<string?> PickFileAsync(string? directory)
    {
        if ((Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is not { } window) return null;
        var options = new FilePickerOpenOptions
        {
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Video files") { Patterns = new[] { "*.mp4", "*.mkv", "*.mov", "*.avi", "*.webm", "*.ts", "*.m4v", "*.wmv", "*.flv", "*.mpg", "*.mpeg" } },
                FilePickerFileTypes.All
            }
        };
        if (directory is not null && await window.StorageProvider.TryGetFolderFromPathAsync(directory) is { } folder)
            options.SuggestedStartLocation = folder;
        var files = await window.StorageProvider.OpenFilePickerAsync(options);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }
}
