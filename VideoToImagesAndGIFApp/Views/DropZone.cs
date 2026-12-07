using System.Windows;
using System.Windows.Data;

namespace VideoToImagesAndGIFApp.Views;

public static class DropZone
{
    public static readonly DependencyProperty EnableProperty = DependencyProperty.RegisterAttached(
        "Enable", typeof(bool), typeof(DropZone), new PropertyMetadata(false, OnEnableChanged));

    public static readonly DependencyProperty FileProperty = DependencyProperty.RegisterAttached(
        "File", typeof(string), typeof(DropZone), new PropertyMetadata(null));

    public static bool GetEnable(DependencyObject d) => (bool)d.GetValue(EnableProperty);

    public static void SetEnable(DependencyObject d, bool value) => d.SetValue(EnableProperty, value);

    public static string GetFile(DependencyObject d) => (string)d.GetValue(FileProperty);

    public static void SetFile(DependencyObject d, string value) => d.SetValue(FileProperty, value);

    private static void OnEnableChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var element = (UIElement)d;
        element.AllowDrop = true;
        element.DragOver += (_, args) =>
        {
            args.Effects = DragDropEffects.Copy;
            args.Handled = true;
        };
        element.Drop += (_, args) =>
        {
            if (args.Data.GetDataPresent(DataFormats.FileDrop) &&
                args.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
            {
                element.SetCurrentValue(FileProperty, files[0]);
                BindingOperations.GetBindingExpression(element, FileProperty)?.UpdateSource();
            }
            args.Handled = true;
        };
    }
}
