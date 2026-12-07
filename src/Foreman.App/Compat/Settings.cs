// Generated from the original Properties/Settings.settings. Persisted as JSON under ~/.config/foreman2/settings.json.
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Foreman.Properties {
    public sealed class Settings {
        public static Settings Default { get; } = Load();
        private static string FilePath => Path.Combine(AppPaths.ConfigDir, "settings.json");

        public string CurrentPresetName { get; set; } = "";
        public int DefaultModuleOption { get; set; } = 0;
        public int MinorGridlines { get; set; } = 0;
        public int MajorGridlines { get; set; } = 0;
        public bool AltGridlines { get; set; } = false;
        public bool ShowHidden { get; set; } = false;
        public bool IgnoreAssemblerStatus { get; set; } = false;
        public bool DynamicLineWidth { get; set; } = false;
        public bool RecipeNameOnlyFilter { get; set; } = false;
        public int LevelOfDetail { get; set; } = 0;
        public int DefaultAssemblerOption { get; set; } = 0;
        public int DefaultRateUnit { get; set; } = 0;
        public string LastSaveFileLocation { get; set; } = "";
        public bool ShowRecipeToolTip { get; set; } = true;
        public bool ShowUnavailable { get; set; } = false;
        public bool LockedRecipeEditorPosition { get; set; } = false;
        public int NodeCountForSimpleView { get; set; } = 300;
        public bool UseRecipeBWfilters { get; set; } = true;
        public bool ShowWarningArrows { get; set; } = true;
        public bool ShowErrorArrows { get; set; } = true;
        public bool AbbreviateSciPacks { get; set; } = true;
        public bool RoundAssemblerCount { get; set; } = false;
        public bool EnableExtraProductivityForNonMiners { get; set; } = false;
        public bool ShowDisconnectedArrows { get; set; } = false;
        public int DefaultNodeDirection { get; set; } = 0;
        public bool FlagOUSuppliedNodes { get; set; } = false;
        public bool ShowOUSuppliedArrows { get; set; } = false;
        public bool IconsOnlyView { get; set; } = false;
        public int IconsSize { get; set; } = 24;
        public bool SimplePassthroughNodes { get; set; } = false;
        public bool ArrowsOnLinks { get; set; } = false;
        public bool HideCompletedNodes { get; set; } = false;
        public bool SmartNodeDirection { get; set; } = true;
        public bool FlagDarkMode { get; set; } = false;
        public bool UpgradeRequired { get; set; } = true;
        public string AnnotTextFontFamily { get; set; } = "Segoe UI";
        public string AnnotTextFontSize { get; set; } = "14";
        public int AnnotTextFontStyle { get; set; } = 1;
        public int AnnotTextColorARGB { get; set; } = -16777216;
        public int AnnotTextBackColorARGB { get; set; } = 0;
        public int AnnotTextAlign { get; set; } = 1;
        public int AnnotShapeType { get; set; } = 0;
        public int AnnotShapeFillColorARGB { get; set; } = 5278975;
        public int AnnotShapeBorderColorARGB { get; set; } = -600016676;
        public int AnnotShapeBorderWidth { get; set; } = 2;

        private static Settings Load() {
            var s = new Settings();
            try {
                if (File.Exists(FilePath) && JsonNode.Parse(File.ReadAllText(FilePath)) is JsonObject obj) {
                    foreach (var prop in typeof(Settings).GetProperties()) {
                        if (!prop.CanWrite || !obj.TryGetPropertyValue(prop.Name, out JsonNode? node) || node is null) continue;
                        try { prop.SetValue(s, node.Deserialize(prop.PropertyType)); } catch (Exception) { }
                    }
                }
            } catch (Exception ex) { DataCaching.ErrorLogging.LogException(ex, "Failed to read settings"); }
            return s;
        }

        private static readonly object saveLock = new();

        public void Save() {
            lock (saveLock) {
                SaveCore();
            }
        }

        private void SaveCore() {
            string? tmp = null;
            try {
                var obj = new JsonObject();
                foreach (var prop in typeof(Settings).GetProperties()) {
                    if (!prop.CanWrite) continue;
                    obj[prop.Name] = JsonSerializer.SerializeToNode(prop.GetValue(this), prop.PropertyType);
                }
                tmp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tmp, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                for (int attempt = 1; ; attempt++) {
                    try {
                        File.Move(tmp, FilePath, overwrite: true);
                        tmp = null;
                        break;
                    } catch (IOException) when (attempt < 5) {
                        System.Threading.Thread.Sleep(50 * attempt);
                    } catch (UnauthorizedAccessException) when (attempt < 5) {
                        System.Threading.Thread.Sleep(50 * attempt);
                    }
                }
            } catch (Exception ex) {
                DataCaching.ErrorLogging.LogException(ex, "Failed to save settings");
            } finally {
                if (tmp is not null) {
                    try { File.Delete(tmp); } catch (Exception) { }
                }
            }
        }

        public void Reload() { }
        public void Upgrade() { }
    }
}
