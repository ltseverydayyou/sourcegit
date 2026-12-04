using Android.App;
using Android.Content.PM;
using Android.OS;
using Avalonia;
using Avalonia.Android;

namespace SourceGit;

[Activity(Label = "SourceGit", Theme = "@style/SourceGitTheme", MainLauncher = true,
    Exported = true, ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.KeyboardHidden | ConfigChanges.UiMode, WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize)]
public sealed class MainActivity : AvaloniaMainActivity<App>
{
    protected override void OnCreate(Bundle state)
    {
        BackRequested += (_, e) => e.Handled = App.Mobile?.GoBack() == true;
        Native.AndroidBackend.Attach(this);
        Native.OS.SetupBasicDirectories();
        base.OnCreate(state);
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) =>
        App.ConfigureAppBuilder(base.CustomizeAppBuilder(builder));

}
