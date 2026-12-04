using System;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace SourceGit.Views
{
    public static class ControlExtensions
    {
        public static Control CreateFromViewModels(object data)
        {
            var dataTypeName = data.GetType().FullName;
            if (string.IsNullOrEmpty(dataTypeName) || !dataTypeName.Contains(".ViewModels.", StringComparison.Ordinal))
                return null;

            var viewTypeName = dataTypeName.Replace(".ViewModels.", ".Views.");
            var viewType = Type.GetType(viewTypeName);
            if (viewType != null)
                return Activator.CreateInstance(viewType) as Control;

            return null;
        }

#if ANDROID
        public static Control GetDialogOwner(this Control control) => App.Mobile;
#else
        public static Window GetDialogOwner(this Control control) => TopLevel.GetTopLevel(control) as Window;
#endif

        public static async Task CopyTextAsync(this Control control, string text)
        {
            var topLevel = TopLevel.GetTopLevel(control);
            if (topLevel == null)
                return;

            try
            {
                if (topLevel.Clipboard is { } clipboard)
                    await clipboard.SetTextAsync(text);
            }
            catch (Exception e)
            {
                await new Alert().ShowAsync(control.GetDialogOwner(), "Failed to copy text to clipboard: " + e.Message, true);
            }
        }

        public static string LocalFolder(Avalonia.Platform.Storage.IStorageItem item)
        {
#if ANDROID
            var path = Native.AndroidBackend.GetLocalPath(item);
            if (string.IsNullOrEmpty(path) || !System.IO.Directory.Exists(path))
                throw new System.IO.IOException("Choose a local folder and enable Shared storage access from the SourceGit menu.");
            return path;
#else
            return item is { Path: { IsAbsoluteUri: true } uri } ? uri.LocalPath : item?.Path.ToString();
#endif
        }

        public static async Task<string> LocalFileAsync(Avalonia.Platform.Storage.IStorageFile file, bool privateCopy = false)
        {
#if ANDROID
            var local = Native.AndroidBackend.GetLocalPath(file);
            if (!privateCopy && System.IO.File.Exists(local))
                return local;

            var id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(file.Path.ToString())));
            var dir = System.IO.Directory.CreateDirectory(System.IO.Path.Combine(Native.AndroidBackend.Home, "imports", id));
            var name = System.IO.Path.GetFileName(file.Name);
            if (string.IsNullOrEmpty(name) || name is "." or "..")
                name = "import";
            var dest = System.IO.Path.Combine(dir.FullName, name);
            var temp = System.IO.Path.Combine(dir.FullName, Guid.NewGuid().ToString("N"));
            try
            {
                using var input = await file.OpenReadAsync();
                using (var output = System.IO.File.Open(temp, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write))
                    await input.CopyToAsync(output);
                System.IO.File.SetUnixFileMode(temp, System.IO.UnixFileMode.UserRead | System.IO.UnixFileMode.UserWrite);
                System.IO.File.Move(temp, dest, true);
            }
            finally
            {
                System.IO.File.Delete(temp);
            }
            return dest;
#else
            return await Task.FromResult(file.Path.LocalPath);
#endif
        }

        public static Path CreateMenuIcon(this Control control, string iconKey)
        {
            if (control?.FindResource(iconKey) is StreamGeometry geo)
            {
                return new Path()
                {
                    Data = geo,
                    Width = 12,
                    Height = 12,
                    Stretch = Stretch.Uniform
                };
            }

            return null;
        }

        public static void ShowWindow(this Control control, object data)
        {
            if (data == null)
                return;

            if (data is not ChromelessWindow window)
            {
                window = CreateFromViewModels(data) as ChromelessWindow;
                if (window == null)
                    return;

                window.DataContext = data;
            }

#if !ANDROID
            do
            {
                var owner = TopLevel.GetTopLevel(control) as Window;
                if (owner != null)
                {
                    // Get the screen where current window locates.
                    var screen = owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary;
                    if (screen == null)
                        break;

                    // Calculate the startup position (Center Screen Mode) of target window
                    var rect = new PixelRect(PixelSize.FromSize(window.ClientSize, owner.DesktopScaling));
                    var centeredRect = screen.WorkingArea.CenterRect(rect);
                    if (owner.Screens.ScreenFromPoint(centeredRect.Position) == null)
                        break;

                    // Use the startup position
                    window.WindowStartupLocation = WindowStartupLocation.Manual;
                    window.Position = centeredRect.Position;
                }
            } while (false);
#endif
            window.Show();
        }

        public static Task ShowDialogAsync(this Control control, object data)
        {
            var owner = control.GetDialogOwner();
            if (owner == null)
                return Task.CompletedTask;

            if (data is ChromelessWindow window)
                return window.ShowDialog(owner);

            window = CreateFromViewModels(data) as ChromelessWindow;
            if (window != null)
            {
                window.DataContext = data;
                return window.ShowDialog(owner);
            }

            return Task.CompletedTask;
        }
    }
}
