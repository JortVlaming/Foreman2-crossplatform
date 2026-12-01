using Foreman.DataCaching;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Foreman {
    /// <summary>
    /// Isolated environment for headless Factorio runs (preset export / save reading) on Unix-like systems.
    /// Instead of copying Foreman's helper mods into the user's mods folder and editing their mod-list.json
    /// (what the Windows version does), a temporary folder is created with:
    /// <list type="bullet">
    /// <item>mods/: symlinks to every mod zip/folder of the user's mods folder + copies of mod-list.json and mod-settings.dat</item>
    /// <item>config/config.ini: a copy of the user's config.ini (locale etc.) with read-data pointing at the install's data folder
    /// and write-data pointing at write/ (so logs, locks and caches never touch the user's data folder and a running game does not block the run)</item>
    /// </list>
    /// Factorio is then launched with --config and --mod-directory pointing into the sandbox. Disposing removes the folder
    /// (symlinks are unlinked, their targets are never touched).
    /// </summary>
    internal sealed class FactorioRunSandbox : IDisposable {
        public string Root { get; }
        public string ModsPath => Path.Combine(Root, "mods");
        public string ConfigIniPath => Path.Combine(Root, "config", "config.ini");
        public string WriteDataPath => Path.Combine(Root, "write");
        public string LogPath => Path.Combine(WriteDataPath, "factorio-current.log");

        private bool disposed;

        private FactorioRunSandbox(string root) {
            Root = root;
        }

        /// <summary>Arguments that make factorio use this sandbox (to be placed before the command arguments).</summary>
        public IEnumerable<string> BaseArguments => ["--config", ConfigIniPath, "--mod-directory", ModsPath];

        /// <param name="readDataPath">factorio's read-data folder (the install's data folder)</param>
        /// <param name="userModsPath">the user's mods folder to mirror (may not exist)</param>
        /// <param name="userConfigIniPath">the user's config.ini to copy settings (locale etc.) from; optional</param>
        /// <param name="excludedModPrefixes">mod folder/zip names to skip (old copies of Foreman's helper mods)</param>
        public static FactorioRunSandbox Create(string readDataPath, string userModsPath, string? userConfigIniPath, params string[] excludedModPrefixes) {
            string root = Path.Combine(Path.GetTempPath(), "foreman-factorio-" + Guid.NewGuid().ToString("N"));
            var sandbox = new FactorioRunSandbox(root);
            try {
                Directory.CreateDirectory(sandbox.ModsPath);
                Directory.CreateDirectory(sandbox.WriteDataPath);
                Directory.CreateDirectory(Path.GetDirectoryName(sandbox.ConfigIniPath)!);
                sandbox.MirrorMods(userModsPath, excludedModPrefixes);
                string userConfig = (!string.IsNullOrEmpty(userConfigIniPath) && File.Exists(userConfigIniPath)) ? Utf8File.ReadAllText(userConfigIniPath) : "";
                Utf8File.WriteAllText(sandbox.ConfigIniPath, BuildConfigIni(userConfig, readDataPath, sandbox.WriteDataPath));
            } catch {
                sandbox.Dispose();
                throw;
            }
            return sandbox;
        }

        private void MirrorMods(string userModsPath, string[] excludedModPrefixes) {
            if (string.IsNullOrEmpty(userModsPath) || !Directory.Exists(userModsPath))
                return;
            foreach (string entry in Directory.EnumerateFileSystemEntries(userModsPath)) {
                string name = Path.GetFileName(entry);
                if (Array.Exists(excludedModPrefixes, p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    continue;
                string dest = Path.Combine(ModsPath, name);
                if (name is "mod-list.json" or "mod-settings.dat") {
                    File.Copy(entry, dest, overwrite: true); //factorio may rewrite these - never let it touch the originals
                } else if (Directory.Exists(entry)) {
                    Directory.CreateSymbolicLink(dest, Path.GetFullPath(entry));
                } else if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) {
                    File.CreateSymbolicLink(dest, Path.GetFullPath(entry));
                }
            }
        }

        /// <summary>Copy of the user's config.ini with the [path] section replaced by the sandbox paths.</summary>
        internal static string BuildConfigIni(string userConfig, string readDataPath, string writeDataPath) {
            var sb = new StringBuilder();
            bool inPath = false;
            bool wrotePath = false;
            void WritePathValues() {
                sb.Append("read-data=").Append(readDataPath).Append('\n');
                sb.Append("write-data=").Append(writeDataPath).Append('\n');
                wrotePath = true;
            }
            foreach (string rawLine in userConfig.Replace("\r\n", "\n").Split('\n')) {
                string line = rawLine.Trim();
                if (line.StartsWith('[') && line.EndsWith(']')) {
                    inPath = line == "[path]";
                    sb.Append(rawLine).Append('\n');
                    if (inPath && !wrotePath)
                        WritePathValues();
                    continue;
                }
                if (inPath) {
                    string key = line.Contains('=') ? line[..line.IndexOf('=')].Trim() : "";
                    if (key is "read-data" or "write-data")
                        continue;
                }
                sb.Append(rawLine).Append('\n');
            }
            if (!wrotePath) {
                string rest = sb.ToString();
                sb.Clear();
                sb.Append("[path]\n");
                WritePathValues();
                sb.Append(rest);
            }
            return sb.ToString().TrimEnd('\n') + "\n";
        }

        /// <summary>Copies factorio's log of the sandbox run (for error reports) to the given file. Returns false if there is none.</summary>
        public bool TryCopyLog(string destination) {
            try {
                if (!File.Exists(LogPath))
                    return false;
                File.Copy(LogPath, destination, overwrite: true);
                return true;
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Failed to copy factorio log from sandbox");
                return false;
            }
        }

        public void Dispose() {
            if (disposed)
                return;
            disposed = true;
            try {
                if (!Directory.Exists(Root))
                    return;
                //unlink symlinks first so a recursive delete can never descend into the user's mod folders
                if (Directory.Exists(ModsPath)) {
                    foreach (string entry in Directory.EnumerateFileSystemEntries(ModsPath)) {
                        var info = new FileInfo(entry);
                        if (info.LinkTarget is not null)
                            File.Delete(entry); //unlink (works for links to files and directories)
                    }
                }
                Directory.Delete(Root, recursive: true);
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Failed to remove factorio sandbox folder " + Root);
            }
        }
    }
}
