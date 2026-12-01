using Foreman.WinForms;
using System.Collections.Generic;
using System.IO;

namespace Foreman {
    /// <summary>Preset discovery helpers (originally static members of MainForm).</summary>
    public static class PresetCatalog {
        internal const string DefaultPreset = "Factorio 2.0 Vanilla";

        public static List<Preset>? GetValidPresetsList() {
            var presets = new List<Preset>();
            var existingPresetFiles = new List<string>();
            string presetDir = Path.Combine(AppPaths.StartupPath, "Presets");
            if (Directory.Exists(presetDir))
                foreach (string presetFile in Directory.GetFiles(presetDir, "*.pjson"))
                    if (File.Exists(Path.ChangeExtension(presetFile, "dat")))
                        existingPresetFiles.Add(Path.GetFileNameWithoutExtension(presetFile));
            existingPresetFiles.Sort();

            if (!existingPresetFiles.Contains(Properties.Settings.Default.CurrentPresetName)) {
                if (!string.IsNullOrEmpty(Properties.Settings.Default.CurrentPresetName))
                    UserMessages.Show("The current preset (" + Properties.Settings.Default.CurrentPresetName + ") has been removed. Switching to the default preset (Factorio 2.0 Vanilla)");
                Properties.Settings.Default.CurrentPresetName = DefaultPreset;
            }
            if (!existingPresetFiles.Contains(DefaultPreset)) {
                UserMessages.Show("The default preset (Factorio 2.0 Vanilla) has been removed. Please re-install Foreman.");
                return null;
            }
            existingPresetFiles.Remove(Properties.Settings.Default.CurrentPresetName);
            existingPresetFiles.Remove(DefaultPreset);

            presets.Add(new Preset(Properties.Settings.Default.CurrentPresetName, true, Properties.Settings.Default.CurrentPresetName == DefaultPreset));
            if (Properties.Settings.Default.CurrentPresetName != DefaultPreset)
                presets.Add(new Preset(DefaultPreset, false, true));
            foreach (string presetName in existingPresetFiles)
                presets.Add(new Preset(presetName, false, false));

            Properties.Settings.Default.Save();
            return presets;
        }
    }
}
