using System;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace SourceGit.Views
{
    public partial class CheckoutRemoteBranchAsWorktree : UserControl
    {
        public CheckoutRemoteBranchAsWorktree()
        {
            InitializeComponent();
        }

        private async void SelectLocation(object _, RoutedEventArgs e)
        {
            var toplevel = TopLevel.GetTopLevel(this);
            if (toplevel == null)
                return;

            var options = new FolderPickerOpenOptions() { AllowMultiple = false };
            try
            {
                var selected = await toplevel.StorageProvider.OpenFolderPickerAsync(options);
                if (selected.Count == 1)
                {
                    var folder = selected[0];
                    var folderPath = ControlExtensions.LocalFolder(folder);
                    TxtLocation.Text = folderPath.TrimEnd('\\', '/');
                }
            }
            catch (Exception exception)
            {
                Models.Notification.Send(null, $"Failed to select location: {exception.Message}", true);
            }

            e.Handled = true;
        }
    }
}
