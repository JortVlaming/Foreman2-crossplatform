using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Foreman.DataCaching {
    /// <summary>
    /// Locates Factorio installs, executables and user data ("write-data") folders.
    /// Windows behaviour follows the original Foreman; Linux follows Factorio's own rules:
    /// executable at &lt;install&gt;/bin/x64/factorio, user data in ~/.factorio (or the install folder itself
    /// for portable tarball installs), resolved through config-path.cfg and config/config.ini.
    /// </summary>
    public static class FactorioPathsProcessor {
        /// <summary>Overridable home directory (tests). Defaults to the user's profile folder.</summary>
        internal static string HomeDirectory { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        public static string ExecutableFileName => OperatingSystem.IsWindows() ? "factorio.exe" : "factorio";

        public static List<string> GetFactorioInstallLocations() {
            //check default folders for a factorio installation (to fill in the path as the 'default')
            var factorioPaths = new List<string>();
            var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            void AddIfInstall(string? dir) {
                if (string.IsNullOrEmpty(dir) || !IsInstallFolder(dir))
                    return;
                string canonical = Canonicalize(dir);
                if (seen.Add(canonical))
                    factorioPaths.Add(dir);
            }

            if (OperatingSystem.IsWindows()) {
                //program files install
                AddIfInstall(Path.Combine("c:\\", "Program Files", "Factorio"));

                //steam
                string? steamPath = (Microsoft.Win32.Registry.GetValue("HKEY_LOCAL_MACHINE\\SOFTWARE\\Valve\\Steam", "SteamPath", null) as string) is { Length: > 0 } s1 ? s1
                    : (Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\\SOFTWARE\\Valve\\Steam", "SteamPath", null) as string) is { Length: > 0 } s2 ? s2 : null;
                if (steamPath is not null)
                    foreach (string lib in GetSteamLibraryFolders(steamPath))
                        AddIfInstall(Path.Combine(lib, "steamapps", "common", "Factorio"));
            } else {
                //steam (native, flatpak, snap, legacy symlinked roots)
                foreach (string steamRoot in GetLinuxSteamRoots(HomeDirectory))
                    foreach (string lib in GetSteamLibraryFolders(steamRoot))
                        AddIfInstall(Path.Combine(lib, "steamapps", "common", "Factorio"));

                //the last run factorio writes its binaries path into the log of the default user data folder
                string defaultUserData = GetSystemWriteDataPath();
                foreach (string log in new[] { "factorio-current.log", "factorio-previous.log" })
                    AddIfInstall(GetInstallPathFromLog(Path.Combine(defaultUserData, log)));

                //common standalone (tarball) locations
                foreach (string candidate in new[] {
                    Path.Combine(HomeDirectory, "factorio"),
                    Path.Combine(HomeDirectory, "Factorio"),
                    Path.Combine(HomeDirectory, "games", "factorio"),
                    Path.Combine(HomeDirectory, "Games", "factorio"),
                    Path.Combine(HomeDirectory, "Games", "Factorio"),
                    Path.Combine(HomeDirectory, ".local", "share", "factorio"),
                    "/opt/factorio",
                    "/usr/share/factorio",
                })
                    AddIfInstall(candidate);
            }

            return factorioPaths;
        }

        internal static IEnumerable<string> GetLinuxSteamRoots(string home) {
            yield return Path.Combine(home, ".local", "share", "Steam");
            yield return Path.Combine(home, ".steam", "steam");
            yield return Path.Combine(home, ".steam", "root");
            yield return Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam");
            yield return Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam");
        }

        /// <summary>The steam root itself plus every library listed in steamapps/libraryfolders.vdf.</summary>
        internal static List<string> GetSteamLibraryFolders(string steamRoot) {
            var libraries = new List<string>();
            if (!Directory.Exists(steamRoot))
                return libraries;
            libraries.Add(steamRoot);
            string libraryFoldersFilePath = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(libraryFoldersFilePath))
                return libraries;
            try {
                foreach (string line in Utf8File.ReadAllLines(libraryFoldersFilePath)) {
                    if (!line.Contains("\"path\"", StringComparison.Ordinal))
                        continue;
                    string libraryPath = line[..line.LastIndexOf('"')];
                    libraryPath = libraryPath[(libraryPath.LastIndexOf('"') + 1)..].Replace("\\\\", "\\");
                    if (!string.IsNullOrEmpty(libraryPath) && !libraries.Contains(libraryPath))
                        libraries.Add(libraryPath);
                }
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Failed to read steam library folders from " + libraryFoldersFilePath);
            }
            return libraries;
        }

        /// <summary>Parses the "Binaries path:" line of a factorio log (written on every start) and returns the install root.</summary>
        internal static string? GetInstallPathFromLog(string logPath) {
            try {
                if (!File.Exists(logPath))
                    return null;
                using var reader = new StreamReader(new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                for (int i = 0; i < 64 && reader.ReadLine() is string line; i++) {
                    int idx = line.IndexOf("Binaries path:", StringComparison.Ordinal);
                    if (idx < 0)
                        continue;
                    string binPath = line[(idx + "Binaries path:".Length)..].Trim();
                    return Path.GetDirectoryName(binPath.TrimEnd('/', '\\'));
                }
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Failed to read factorio log " + logPath);
            }
            return null;
        }

        /// <summary>Parses the "Program arguments:" line of a factorio log and returns the executable that was run.</summary>
        internal static string? GetExecutableFromLog(string logPath) {
            if (!File.Exists(logPath))
                return null;
            using var reader = new StreamReader(new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            for (int i = 0; i < 64 && reader.ReadLine() is string line; i++) {
                if (!line.Contains("Program arguments", StringComparison.OrdinalIgnoreCase) || line.IndexOf('"') < 0)
                    continue;
                string exe = line[(line.IndexOf('"') + 1)..];
                int end = exe.IndexOf('"');
                return end < 0 ? null : exe[..end];
            }
            return null;
        }

        public static bool IsInstallFolder(string dir) => File.Exists(GetExecutablePath(dir));

        /// <summary>Default user data (system-write-data) folder: %APPDATA%\Factorio, ~/.factorio, or ~/Library/Application Support/factorio.</summary>
        public static string GetSystemWriteDataPath() {
            if (OperatingSystem.IsWindows())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Factorio");
            if (OperatingSystem.IsMacOS())
                return Path.Combine(HomeDirectory, "Library", "Application Support", "factorio");
            return Path.Combine(HomeDirectory, ".factorio");
        }

        /// <summary>Reads config-path.cfg. Returns null when the file is missing.</summary>
        internal static (string configPath, bool useSystemDirectories)? ReadConfigPathCfg(string installPath) {
            string cfgPath = Path.Combine(installPath, "config-path.cfg");
            if (!File.Exists(cfgPath))
                return null;
            string configPath = "__PATH__system-write-data__/config";
            bool useSystem = true;
            foreach (string rawLine in Utf8File.ReadAllLines(cfgPath)) {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
                    continue;
                int eq = line.IndexOf('=');
                if (eq < 0)
                    continue;
                string key = line[..eq].Trim();
                string value = line[(eq + 1)..].Trim();
                if (key == "config-path")
                    configPath = value;
                else if (key == "use-system-read-write-data-directories")
                    useSystem = !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
            }
            return (configPath, useSystem);
        }

        /// <summary>Full path of the config.ini factorio will use for this install ("" when config-path.cfg is missing).</summary>
        public static string GetConfigIniPath(string installPath) {
            var cfg = ReadConfigPathCfg(installPath);
            if (cfg is null)
                return "";
            return Path.Combine(ProcessPathString(cfg.Value.configPath, installPath), "config.ini");
        }

        /// <summary>Reads a key of the [path] section of config.ini (comments ignored). Null when not set.</summary>
        internal static string? ReadConfigIniPathValue(string configIniPath, string key) {
            if (!File.Exists(configIniPath))
                return null;
            string? section = null;
            string? result = null;
            foreach (string rawLine in Utf8File.ReadAllLines(configIniPath)) {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
                    continue;
                if (line.StartsWith('[') && line.EndsWith(']')) {
                    section = line[1..^1].Trim();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq < 0)
                    continue;
                if ((section is null || section == "path") && line[..eq].Trim() == key)
                    result = line[(eq + 1)..].Trim();
            }
            return result;
        }

        public static string GetFactorioUserPath(string installPath, bool verboseFail = false) {
            //find config-path.cfg, read it, and use it to find config.ini
            var cfg = ReadConfigPathCfg(installPath);
            if (cfg is null) {
                ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "config-path.cfg was not found at {0}. this was supposed to be the install folder", installPath));
                if (!OperatingSystem.IsWindows() && Directory.Exists(GetSystemWriteDataPath()))
                    return GetSystemWriteDataPath(); //distro packages / unusual installs: factorio falls back to the system dirs
                if (verboseFail)
                    UserMessages.Show("config-path.cfg missing from the install location. Maybe run Factorio once to ensure all files are there?\nAlternatively a reinstall might be required.");
                return "";
            }

            string configIniPath = Path.Combine(ProcessPathString(cfg.Value.configPath, installPath), "config.ini");
            string? writePath = ReadConfigIniPathValue(configIniPath, "write-data");
            if (writePath is null) {
                if (!File.Exists(configIniPath) && OperatingSystem.IsWindows()) {
                    if (verboseFail)
                        UserMessages.Show("config.ini could not be found. Factorio setup is corrupted?");
                    ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "config.ini file was not found at {0}. config-path.cfg was in {1} and linked here.", configIniPath, installPath));
                    return "";
                }
                //factorio generates these defaults when config.ini (or the value) is missing
                writePath = cfg.Value.useSystemDirectories ? "__PATH__system-write-data__" : "__PATH__executable__/../..";
            }

            return ProcessPathString(writePath, installPath);
        }

        /// <summary>The read-data folder (the install's data folder by default).</summary>
        public static string GetFactorioReadDataPath(string installPath) {
            string configIni = GetConfigIniPath(installPath);
            string? readPath = string.IsNullOrEmpty(configIni) ? null : ReadConfigIniPathValue(configIni, "read-data");
            string result = ProcessPathString(readPath ?? "__PATH__system-read-data__", installPath);
            return Directory.Exists(result) ? result : Path.Combine(installPath, "data");
        }

        /// <summary>
        /// Resolves a factorio config path string. Supports the __PATH__executable__, __PATH__system-write-data__,
        /// __PATH__system-read-data__ tokens, the legacy ".factorio" prefix, and plain absolute paths.
        /// </summary>
        internal static string ProcessPathString(string input, string installPath) {
            input = input.Trim();
            (string Token, Func<string> Base)[] tokens = [
                ("__PATH__executable__", () => Path.Combine(installPath, "bin", "x64")),
                ("__PATH__system-write-data__", GetSystemWriteDataPath),
                ("__PATH__system-read-data__", () => Path.Combine(installPath, "data")),
                (".factorio", () => installPath),
            ];
            foreach (var (token, basePath) in tokens) {
                if (!input.StartsWith(token, StringComparison.Ordinal))
                    continue;
                string rest = input[token.Length..].TrimStart('/', '\\');
                return CombineRelative(basePath(), rest);
            }

            if (input.Length > 0 && (Path.IsPathRooted(input) || input.StartsWith('~'))) {
                if (input.StartsWith('~'))
                    input = CombineRelative(HomeDirectory, input[1..].TrimStart('/', '\\'));
                return input;
            }

            ErrorLogging.LogLine("path string (from one of the config files) did not start as expected (.factorio || __PATH__executable__ || __PATH__system-write-data__ || __PATH__system-read-data__). Path string:" + input);
            return installPath; //something weird must have happened to end up here.
        }

        private static string CombineRelative(string basePath, string relative) {
            if (string.IsNullOrEmpty(relative))
                return basePath;
            string normalized = relative.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar);
            return Path.GetFullPath(Path.Combine(basePath, normalized));
        }

        public static string GetExecutablePath(string installPath) =>
            Path.Combine(installPath, "bin", "x64", ExecutableFileName);

        /// <summary>Accepts the install root, its bin folder, the folder containing the executable (bin/x64, bin/x64_ on steam linux) or the executable itself.</summary>
        public static bool TryNormalizeInstallPath(string selectedPath, out string installRoot) {
            installRoot = selectedPath;
            if (string.IsNullOrEmpty(selectedPath))
                return false;
            selectedPath = selectedPath.TrimEnd('/', '\\');
            if (selectedPath.Length == 0)
                return false;
            if (File.Exists(selectedPath) && string.Equals(Path.GetFileName(selectedPath), ExecutableFileName, StringComparison.OrdinalIgnoreCase))
                selectedPath = Path.GetDirectoryName(selectedPath) ?? selectedPath;

            if (IsInstallFolder(selectedPath)) {
                installRoot = selectedPath;
                return true;
            }
            string? parent = Path.GetDirectoryName(selectedPath);
            if (File.Exists(Path.Combine(selectedPath, "x64", ExecutableFileName)) && parent is not null) {
                installRoot = parent;
                return true;
            }
            if (File.Exists(Path.Combine(selectedPath, ExecutableFileName)) && parent is not null && Path.GetDirectoryName(parent) is string root && IsInstallFolder(root)) {
                installRoot = root;
                return true;
            }
            return false;
        }

        /// <summary>Install root for an executable path (&lt;root&gt;/bin/&lt;arch&gt;/factorio).</summary>
        public static string? GetInstallPathFromExecutable(string exePath) =>
            Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(exePath))));

        /// <summary>
        /// Factorio version of the given executable. Windows: file version resource. Elsewhere: data/base/info.json of the install,
        /// falling back to running "factorio --version".
        /// </summary>
        public static Version? GetFactorioVersion(string exePath) {
            if (!File.Exists(exePath))
                return null;
            if (OperatingSystem.IsWindows()) {
                var info = FileVersionInfo.GetVersionInfo(exePath);
                return new Version(Math.Max(0, info.ProductMajorPart), Math.Max(0, info.ProductMinorPart), Math.Max(0, info.ProductBuildPart));
            }

            if (GetInstallPathFromExecutable(exePath) is string root) {
                string baseInfo = Path.Combine(root, "data", "base", "info.json");
                try {
                    if (File.Exists(baseInfo) && PresetJson.ParseObject(Utf8File.ReadAllText(baseInfo))["version"]?.GetValue<string>() is string v && Version.TryParse(v, out Version? parsed))
                        return parsed;
                } catch (Exception ex) {
                    ErrorLogging.LogException(ex, "Failed to read factorio version from " + baseInfo);
                }
            }

            try {
                using var process = new Process();
                process.StartInfo.FileName = exePath;
                process.StartInfo.ArgumentList.Add("--version");
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.CreateNoWindow = true;
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(30000))
                    process.Kill(true);
                return ParseVersionOutput(output);
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Failed to run factorio --version");
                return null;
            }
        }

        /// <summary>Parses "Version: 2.0.28 (build ..." from factorio --version.</summary>
        internal static Version? ParseVersionOutput(string output) {
            foreach (string line in output.Split('\n')) {
                string t = line.Trim();
                if (!t.StartsWith("Version:", StringComparison.Ordinal))
                    continue;
                string v = new([.. t["Version:".Length..].Trim().TakeWhile(c => char.IsDigit(c) || c == '.')]);
                if (Version.TryParse(v, out Version? parsed))
                    return parsed;
            }
            return null;
        }

        /// <summary>Resolves symlinks in every path component (used to de-duplicate install locations).</summary>
        internal static string Canonicalize(string path) {
            try {
                string full = Path.GetFullPath(path);
                if (OperatingSystem.IsWindows())
                    return full.TrimEnd('\\');
                string current = Path.GetPathRoot(full) ?? "/";
                foreach (string part in full.Split('/', StringSplitOptions.RemoveEmptyEntries)) {
                    string next = Path.Combine(current, part);
                    var fsi = new DirectoryInfo(next);
                    if (fsi.Exists && fsi.LinkTarget is not null && fsi.ResolveLinkTarget(true) is FileSystemInfo target)
                        next = target.FullName;
                    current = next;
                }
                return current;
            } catch (Exception) {
                return path;
            }
        }
    }
}
