using System.Threading;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Avalonia;
using Avalonia.Android;
using SkiaSharp.Internals;

namespace SourceGit;

[Activity(Label = "SourceGit", Theme = "@style/SourceGitTheme", MainLauncher = true,
    Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.KeyboardHidden | ConfigChanges.UiMode, WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize)]
public sealed class MainActivity : AvaloniaMainActivity<App>
{
    protected override void OnCreate(Bundle state)
    {
        PlatformLock.Factory = static () => new SkiaPlatformLock();
        BackRequested += (_, e) => e.Handled = App.Mobile?.GoBack() == true;
        Native.AndroidBackend.Attach(this);
        Native.OS.SetupBasicDirectories();
        base.OnCreate(state);
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        App.ConfigureAppBuilder(base.CustomizeAppBuilder(builder));

    private sealed class SkiaPlatformLock : IPlatformLock
    {
        private readonly object _gate = new();

        public void EnterReadLock() => Monitor.Enter(_gate);
        public void ExitReadLock() => Monitor.Exit(_gate);
        public void EnterWriteLock() => Monitor.Enter(_gate);
        public void ExitWriteLock() => Monitor.Exit(_gate);
        public void EnterUpgradeableReadLock() => Monitor.Enter(_gate);
        public void ExitUpgradeableReadLock() => Monitor.Exit(_gate);
    }
}
