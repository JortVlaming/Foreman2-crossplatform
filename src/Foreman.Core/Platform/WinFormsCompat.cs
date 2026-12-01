using System;
using System.IO;

namespace Foreman {
    // Minimal stand-ins for the WinForms message box enums used by the original core code.
    public enum MessageBoxButtons { OK, OKCancel, AbortRetryIgnore, YesNoCancel, YesNo, RetryCancel }
    public enum MessageBoxIcon { None, Error, Question, Warning, Information }
    public enum DialogResult { None, OK, Cancel, Abort, Retry, Ignore, Yes, No }

    public static class AppPaths {
        /// <summary>Directory holding Presets/, Graphics/, Mods/ (the application directory).</summary>
        public static string StartupPath { get; set; } = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);

        /// <summary>Per-user config directory (XDG).</summary>
        public static string ConfigDir {
            get {
                string? xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                string root = string.IsNullOrEmpty(xdg)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config")
                    : xdg;
                string dir = Path.Combine(root, "foreman2");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }
}
