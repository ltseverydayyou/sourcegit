global using WindowClosingEventArgs = SourceGit.Views.MobileClosingEventArgs;

using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace SourceGit.Views;

public sealed class MobileClosingEventArgs : EventArgs
{
    public bool Cancel { get; set; }
}

public class ChromelessWindow : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<ChromelessWindow, string>(nameof(Title), string.Empty);

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public WindowIcon Icon { get; set; }
    public WindowStartupLocation WindowStartupLocation { get; set; }
    public SizeToContent SizeToContent { get; set; }
    public bool CanResize { get; set; }
    public bool ShowInTaskbar { get; set; }
    public bool CloseOnESC { get; set; }
    public bool UseSystemWindowFrame => true;
    public Avalonia.Platform.Storage.IStorageProvider StorageProvider => TopLevel.GetTopLevel(this)?.StorageProvider;
    public Avalonia.Input.Platform.IClipboard Clipboard => TopLevel.GetTopLevel(this)?.Clipboard;

    public void BeginMoveWindow(object sender, PointerPressedEventArgs e) { }
    public void MaximizeOrRestoreWindow(object sender, TappedEventArgs e) { }

    public void Show(Control owner = null)
    {
        if (Completion != null)
            return;

        Completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        App.Mobile.ShowWindow(this);
        OnOpened(EventArgs.Empty);
    }

    public Task ShowDialog(Control owner = null)
    {
        Show(owner);
        return Completion?.Task ?? Task.CompletedTask;
    }

    public async Task<T> ShowDialog<T>(Control owner = null)
    {
        Show(owner);
        var result = Completion == null ? null : await Completion.Task;
        return result is T typed ? typed : default;
    }

    public void Close(object result = null)
    {
        if (Completion == null)
            return;

        var e = new MobileClosingEventArgs();
        OnClosing(e);
        if (e.Cancel)
            return;

        var pending = Completion;
        Completion = null;
        App.Mobile.CloseWindow(this);
        OnClosed(EventArgs.Empty);
        pending.TrySetResult(result);
    }

    protected virtual void OnOpened(EventArgs e) { }
    protected virtual void OnClosing(MobileClosingEventArgs e) { }
    protected virtual void OnClosed(EventArgs e) { }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && CloseOnESC && e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private TaskCompletionSource<object> Completion { get; set; }
}
