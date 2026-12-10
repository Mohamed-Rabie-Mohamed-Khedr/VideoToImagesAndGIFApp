using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;

namespace VideoToImagesAndGIFApp.Views;

public class DropZone : Border
{
    public static readonly StyledProperty<string?> FileProperty =
        AvaloniaProperty.Register<DropZone, string?>(nameof(File), defaultBindingMode: BindingMode.TwoWay);

    public string? File
    {
        get => GetValue(FileProperty);
        set => SetValue(FileProperty, value);
    }

    public DropZone()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var over = e.DataTransfer.Contains(DataFormat.File);
            SetOver(over);
            e.DragEffects = over ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        AddHandler(DragDrop.DragLeaveEvent, (_, e) =>
        {
            SetOver(false);
            e.Handled = true;
        });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            SetOver(false);
            if (e.DataTransfer.TryGetFiles() is { } files && files.FirstOrDefault() is { } file)
                File = file.Path.LocalPath;
            e.Handled = true;
        });
    }

    private void SetOver(bool over)
    {
        Classes.Remove("over");
        if (over) Classes.Add("over");
    }
}
