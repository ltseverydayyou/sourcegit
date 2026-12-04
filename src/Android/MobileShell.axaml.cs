using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace SourceGit.Views;

public sealed partial class MobileShell : UserControl
{
    private readonly Dictionary<ChromelessWindow, Grid> _windows = new();

    public MobileShell()
    {
        InitializeComponent();
        Classes.Add("mobile");
    }

    private ViewModels.Launcher Launcher => (ViewModels.Launcher)DataContext;

    private void Home(object sender, RoutedEventArgs e)
    {
        var home = Launcher.Pages.FirstOrDefault(page => page.Data is ViewModels.Welcome);
        if (home == null)
            Launcher.AddNewTab();
        else
            Launcher.ActivePage = home;
    }

    private void NewRepository(object sender, RoutedEventArgs e)
    {
        var text = new TextBox { Watermark = "Repository name" };
        var body = new StackPanel { Margin = new Thickness(16), Spacing = 12 };
        var dialog = new ChromelessWindow { Title = "New repository", Content = body, SizeToContent = SizeToContent.Height };
        var create = new Button { Content = "Create" };
        body.Children.Add(text);
        body.Children.Add(create);
        create.Click += (_, _) =>
        {
            var name = text.Text?.Trim();
            if (string.IsNullOrEmpty(name) || name is "." or ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return;
            var path = Path.Combine(Native.AndroidBackend.Repositories, name);
            Directory.CreateDirectory(path);
            Launcher.TryOpenRepositoryFromPath(path);
            dialog.Close();
        };
        dialog.Show();
    }

    private void CloseTab(object sender, RoutedEventArgs e)
    {
        if (Launcher.Pages.Count > 1 || Launcher.ActivePage.Data is not ViewModels.Welcome)
            Launcher.CloseTab(Launcher.ActivePage);
    }

    private void Workspaces(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button)
            return;
        var menu = new MenuFlyout();
        foreach (var workspace in ViewModels.Preferences.Instance.Workspaces)
        {
            var item = new MenuItem { Header = workspace.Name, IsEnabled = !workspace.IsActive };
            item.Click += (_, _) => Launcher.SwitchWorkspace(workspace);
            menu.Items.Add(item);
        }
        var configure = new MenuItem { Header = App.Text("Workspace.Configure") };
        configure.Click += async (_, _) => await this.ShowDialogAsync(new ViewModels.ConfigureWorkspace());
        menu.Items.Add(configure);
        menu.ShowAt(button);
    }

    private void Storage(object sender, RoutedEventArgs e) => Native.AndroidBackend.RequestStorage();

    public bool GoBack()
    {
        if (DialogHost.Children.LastOrDefault() is Grid layer && layer.Tag is ChromelessWindow top)
        {
            top.Close();
            return true;
        }

        if (Launcher.ActivePage.Popup is { InProgress: false } popup)
        {
            Launcher.ActivePage.Popup = null;
            popup.Cleanup();
            return true;
        }

        if (Launcher.ActivePage.Data is ViewModels.Repository)
        {
            Home(this, new RoutedEventArgs());
            return true;
        }
        return false;
    }

    public void ShowWindow(ChromelessWindow view)
    {
        var layer = new Grid { Background = new SolidColorBrush(Color.FromArgb(134, 0, 0, 0)), Tag = view };
        var card = new Border { Margin = new Thickness(8), CornerRadius = new CornerRadius(8), ClipToBounds = true };
        card.Bind(Border.BackgroundProperty, this.GetResourceObservable("Brush.Window"));
        var content = new Grid { RowDefinitions = RowDefinitions.Parse("44,*") };
        var top = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("*,44") };
        top.Bind(Panel.BackgroundProperty, this.GetResourceObservable("Brush.TitleBar"));
        var title = new TextBlock { Margin = new Thickness(12, 0), VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        title.Bind(TextBlock.TextProperty, view.GetObservable(ChromelessWindow.TitleProperty));
        var close = new Button { Content = "×", FontSize = 23, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        close.Classes.Add("icon_button");
        global::Avalonia.Automation.AutomationProperties.SetName(close, "Close");
        close.Click += (_, _) => view.Close();
        Grid.SetColumn(close, 1);
        top.Children.Add(title);
        top.Children.Add(close);
        content.Children.Add(top);

        var autoHeight = view.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight;
        if (autoHeight)
        {
            card.VerticalAlignment = VerticalAlignment.Center;
            card.MaxWidth = 680;
        }
        view.Width = double.NaN;
        view.Height = double.NaN;
        view.MinWidth = 0;
        view.MinHeight = 0;
        var body = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = autoHeight ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            Content = view
        };
        Grid.SetRow(body, 1);
        content.Children.Add(body);
        card.Child = content;
        layer.Children.Add(card);
        if (DialogHost.Children.LastOrDefault() is Control old)
            old.IsEnabled = false;
        PageHost.IsEnabled = false;
        _windows.Add(view, layer);
        DialogHost.Children.Add(layer);
    }

    public void CloseWindow(ChromelessWindow view)
    {
        if (!_windows.Remove(view, out var layer))
            return;

        DialogHost.Children.Remove(layer);
        if (DialogHost.Children.LastOrDefault() is Control top)
            top.IsEnabled = true;
        else
            PageHost.IsEnabled = true;
    }

    public async Task<string> Prompt(string message)
    {
        var secret = message.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("passphrase", StringComparison.OrdinalIgnoreCase);
        var field = new TextBox { PasswordChar = secret ? '●' : '\0', Watermark = secret ? "Password or token" : "Response" };
        var label = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 560 };
        var confirm = new Button { Content = "Continue" };
        var body = new StackPanel { Margin = new Thickness(16), Spacing = 12 };
        body.Children.Add(label);
        body.Children.Add(field);
        body.Children.Add(confirm);
        var dialog = new ChromelessWindow { Title = "Git authentication", Content = body, SizeToContent = SizeToContent.Height };
        confirm.Click += (_, _) => dialog.Close(field.Text ?? string.Empty);
        var task = dialog.ShowDialog<string>();
        field.Loaded += (_, _) => field.Focus();
        try
        {
            return await task;
        }
        finally
        {
            field.Clear();
        }
    }

    public void OpenTerminal(string path)
    {
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
            path = Native.AndroidBackend.Repositories;
        var workdir = path;
        var input = new TextBox { Watermark = "git status", Margin = new Thickness(8) };
        var output = new TextBox
        {
            IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            FontFamily = FontFamily.Parse("fonts:SourceGit#JetBrains Mono NL"), Margin = new Thickness(8, 0, 8, 8),
            Text = workdir
        };
        var run = new Button { Content = "Run", Margin = new Thickness(0, 8, 8, 8) };
        var header = new Grid { ColumnDefinitions = ColumnDefinitions.Parse("*,Auto"), Children = { input, run } };
        Grid.SetColumn(run, 1);
        var body = new Grid { RowDefinitions = RowDefinitions.Parse("Auto,*"), Children = { header, output } };
        Grid.SetRow(output, 1);
        var dialog = new ChromelessWindow { Title = "Git console", Content = body };
        run.Click += async (_, _) => await RunAsync();
        input.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await RunAsync();
            }
        };
        dialog.Show();

        async Task RunAsync()
        {
            var args = input.Text?.Trim();
            if (string.IsNullOrEmpty(args) || !run.IsEnabled)
                return;
            if (args.StartsWith("git ", StringComparison.Ordinal))
                args = args[4..];
            run.IsEnabled = false;
            using var proc = new Process();
            proc.StartInfo = new ProcessStartInfo(Native.OS.GitExecutable, "--no-pager " + args)
            {
                WorkingDirectory = workdir, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            };
            try
            {
                proc.Start();
                var stdout = proc.StandardOutput.ReadToEndAsync();
                var stderr = proc.StandardError.ReadToEndAsync();
                await proc.WaitForExitAsync();
                output.Text = (await stdout) + (await stderr);
                if (string.IsNullOrWhiteSpace(output.Text))
                    output.Text = $"Git exited with code {proc.ExitCode}.";
            }
            catch (Exception ex)
            {
                output.Text = ex.Message;
            }
            finally
            {
                run.IsEnabled = true;
            }
        }
    }

    public void OpenFiles(string path, bool edit)
    {
        var body = new Grid { RowDefinitions = RowDefinitions.Parse("Auto,*") };
        var info = new TextBlock { Margin = new Thickness(8), TextWrapping = TextWrapping.Wrap };
        var list = new StackPanel { Margin = new Thickness(8), Spacing = 4 };
        var scroll = new ScrollViewer { Content = list };
        body.Children.Add(info);
        body.Children.Add(scroll);
        Grid.SetRow(scroll, 1);
        var dialog = new ChromelessWindow { Title = "Files", Content = body };
        if (File.Exists(path) && edit)
            _ = EditAsync(path);
        else
        {
            Fill(File.Exists(path) ? Path.GetDirectoryName(path) : path);
            dialog.Show();
        }

        void Fill(string dir)
        {
            info.Text = dir;
            list.Children.Clear();
            if (Directory.GetParent(dir) is { } parent && parent.Exists)
            {
                var up = new Button { Content = "Parent folder" };
                up.Click += (_, _) => Fill(parent.FullName);
                list.Children.Add(up);
            }
            try
            {
                foreach (var entry in new DirectoryInfo(dir).EnumerateFileSystemInfos().OrderBy(x => x is FileInfo).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    var item = new Button { Content = entry.Name + (entry is DirectoryInfo ? "/" : ""), HorizontalAlignment = HorizontalAlignment.Stretch };
                    item.Click += async (_, _) =>
                    {
                        if (entry is DirectoryInfo)
                            Fill(entry.FullName);
                        else
                            await EditAsync(entry.FullName);
                    };
                    list.Children.Add(item);
                }
            }
            catch (Exception ex)
            {
                info.Text = ex.Message;
            }
        }
    }

    private async Task EditAsync(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 2_000_000)
                throw new IOException("The built-in text editor opens files up to 2 MB.");
            var text = await File.ReadAllTextAsync(path, new UTF8Encoding(false, true));
            if (text.Contains('\0'))
                throw new IOException("This file is binary.");
            var editor = new TextBox { Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap };
            var save = new Button { Content = "Save", Margin = new Thickness(8) };
            var panel = new Grid { Margin = new Thickness(8), RowDefinitions = RowDefinitions.Parse("Auto,*"), Children = { save, editor } };
            Grid.SetRow(editor, 1);
            var view = new ChromelessWindow { Title = Path.GetFileName(path), Content = panel };
            save.Click += async (_, _) =>
            {
                try
                {
                    await File.WriteAllTextAsync(path, editor.Text ?? string.Empty);
                    view.Close();
                }
                catch (Exception ex)
                {
                    await new Alert().ShowAsync(view, ex.Message, true);
                }
            };
            await view.ShowDialog();
        }
        catch (Exception ex)
        {
            await new Alert().ShowAsync(this, ex.Message, true);
        }
    }
}
