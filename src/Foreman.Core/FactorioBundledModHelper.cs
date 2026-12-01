using Foreman.DataCaching;
using System;
using System.IO;

namespace Foreman {
    internal static class FactorioBundledModHelper {
        /// <summary>Folder holding the bundled export/save-reader mods (app dir/Mods; not the process working directory).</summary>
        public static string BundledModsRoot => Path.Combine(AppPaths.StartupPath, "Mods");

        /// <summary>
        /// Copies a bundled helper mod into the given mods folder. When <paramref name="factorioVersion"/> is given, the copied
        /// info.json's factorio_version is set to its major.minor: Factorio refuses to load a mod made for another minor version
        /// (e.g. the bundled "2.0" mods on Factorio 2.1), even though the export scripts work unchanged.
        /// </summary>
        public static void CopyToModsFolder(string bundledModFolderName, string modsPath, Version? factorioVersion, params string[] relativeFiles) {
            string destDir = Path.Combine(modsPath, bundledModFolderName);
            Directory.CreateDirectory(destDir);
            foreach (string file in relativeFiles)
                File.Copy(Path.Combine(BundledModsRoot, bundledModFolderName, file), Path.Combine(destDir, file), overwrite: true);

            string infoPath = Path.Combine(destDir, "info.json");
            if (factorioVersion is not null && File.Exists(infoPath)) {
                var info = PresetJson.ParseObject(Utf8File.ReadAllText(infoPath));
                info["factorio_version"] = factorioVersion.Major.ToString(CultureInfo.InvariantCulture) + "." + Math.Max(0, factorioVersion.Minor).ToString(CultureInfo.InvariantCulture);
                Utf8File.WriteAllText(infoPath, PresetJson.WriteIndented(info));
            }
        }

        public static void CopyToModsFolder(string bundledModFolderName, string modsPath, params string[] relativeFiles) =>
            CopyToModsFolder(bundledModFolderName, modsPath, null, relativeFiles);
    }
}
