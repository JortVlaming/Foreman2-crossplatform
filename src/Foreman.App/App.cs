using Avalonia;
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
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
                var main = new MainForm();
                ModalWindow.MainWindowRef = main;
                desktop.MainWindow = main;
                DebugAutoShot.Attach(main);
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
