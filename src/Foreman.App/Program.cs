using Avalonia;
using Foreman.DataCaching;
using System;
using System.IO;

namespace Foreman {
    internal static class Program {
        [STAThread]
        private static int Main(string[] args) {
            // Presets/, Graphics/, Mods/ live next to the executable; relative paths in the core assume this.
            Directory.SetCurrentDirectory(AppPaths.StartupPath);
            ErrorLogging.ClearLog();
            AppDomain.CurrentDomain.UnhandledException += (s, e) => {
                if (e.ExceptionObject is Exception ex) ErrorLogging.LogException(ex, "Unhandled exception");
            };
            StartupArgs = args;
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        public static string[] StartupArgs { get; private set; } = [];

        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
    }
}
