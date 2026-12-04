using Avalonia;
using System;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Foreman.WinForms;

namespace Foreman {
    public sealed class App : Application {
        public override void Initialize() {
            Styles.Add(new FluentTheme());
            Styles.Add(new StyleInclude(new System.Uri("avares://Avalonia.Controls.DataGrid/"))
                { Source = new System.Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml") });
            RequestedThemeVariant = Properties.Settings.Default.FlagDarkMode ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        public override void OnFrameworkInitializationCompleted() {
            UserMessages.UiHandler = MessageBoxWindow.Show;
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException += OnUiUnhandledException;
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
                var main = new MainForm();
                ModalWindow.MainWindowRef = main;
                desktop.MainWindow = main;
                DebugAutoShot.Attach(main);
            }
            base.OnFrameworkInitializationCompleted();
        }

        private static DateTime lastErrorShown = DateTime.MinValue;

        /// <summary>
        /// Like WinForms' default "Continue" dialog: log the error and keep running instead of closing the app
        /// (and losing an unsaved graph) because of one failed action.
        /// </summary>
        private static void OnUiUnhandledException(object? sender, Avalonia.Threading.DispatcherUnhandledExceptionEventArgs e) {
            DataCaching.ErrorLogging.LogException(e.Exception, "Unhandled UI exception (recovered)");
            e.Handled = true;
            if ((DateTime.Now - lastErrorShown).TotalSeconds < 5)
                return; // avoid a flood of dialogs if something fails repeatedly
            lastErrorShown = DateTime.Now;
            Avalonia.Threading.Dispatcher.UIThread.Post(() => UserMessages.Show(
                "Something went wrong with that action and it was cancelled:\n\n" + e.Exception.Message +
                "\n\nForeman is still running, but save your graph to be safe. Details are in errorlog.txt.",
                "Unexpected error", MessageBoxButtons.OK, MessageBoxIcon.Warning));
        }
    }
}
