using System;
using System.Diagnostics;

using Avalonia.Interactivity;

namespace SourceGit.Views
{
    public partial class ConfirmRestart : ChromelessWindow
    {
        public ConfirmRestart()
        {
            InitializeComponent();
        }

        private void Restart(object _1, RoutedEventArgs _2)
        {
#if ANDROID
            Close();
            App.Quit(0);
#else
            var selfExecFile = Environment.ProcessPath;
            Process.Start(selfExecFile);
            App.Quit(-1);
#endif
        }
    }
}
