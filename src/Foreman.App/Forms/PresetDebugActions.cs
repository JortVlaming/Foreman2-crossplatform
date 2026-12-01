using Foreman.DataCaching.DataTypes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman {
    /// <summary>
    /// FOREMAN_DEBUG_ACTION hooks for the preset import / compare / save file dialogs (see PORTING.md).
    ///   open-preset-import          shows the import dialog
    ///   run-preset-import           shows it and starts an import; env: FOREMAN_IMPORT_FACTORIO (install dir, optional),
    ///                               FOREMAN_IMPORT_MODS (mods dir, optional), FOREMAN_IMPORT_NAME (preset name)
    ///   open-preset-compare         shows the comparer (presets not loaded)
    ///   run-preset-compare          shows it and compares the first two presets; env FOREMAN_COMPARE_TAB (0-7, default 2 = recipes)
    ///   open-savefile-load          shows the save file reader (opens the file picker)
    ///   run-savefile-load           reads FOREMAN_SAVEFILE without a picker and prints the result to stdout
    /// </summary>
    internal static class PresetDebugActions {
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["open-preset-import"] = main => _ = new PresetImportForm().ShowModalAsync(main);
            DebugAutoShot.Actions["run-preset-import"] = main => {
                var form = new PresetImportForm();
                form.Opened += (s, e) => form.DebugStartImport(
                    Environment.GetEnvironmentVariable("FOREMAN_IMPORT_FACTORIO"),
                    Environment.GetEnvironmentVariable("FOREMAN_IMPORT_MODS"),
                    Environment.GetEnvironmentVariable("FOREMAN_IMPORT_NAME") ?? "Debug Import");
                form.Closed += (s, e) => Console.WriteLine($"[preset-import] result={form.DialogResult} started={form.ImportStarted} name='{form.NewPresetName}'");
                _ = form.ShowModalAsync(main);
            };
            DebugAutoShot.Actions["open-preset-compare"] = main => _ = new PresetComparatorForm().ShowModalAsync(main);
            DebugAutoShot.Actions["run-preset-compare"] = main => {
                var form = new PresetComparatorForm();
                int tab = int.TryParse(Environment.GetEnvironmentVariable("FOREMAN_COMPARE_TAB"), out int t) ? t : 2;
                form.Opened += (s, e) => form.DebugStartCompare(tab);
                _ = form.ShowModalAsync(main);
            };
            DebugAutoShot.Actions["open-savefile-load"] = main => {
                if (main.GraphViewer.DCache is not { } cache)
                    return;
                _ = new SaveFileLoadForm(cache, []).ShowModalAsync(main);
            };
            DebugAutoShot.Actions["run-savefile-load"] = main => {
                if (main.GraphViewer.DCache is not { } cache)
                    return;
                var enabled = new HashSet<IDataObjectBase>();
                var form = new SaveFileLoadForm(cache, enabled) { PreselectedSaveFile = Environment.GetEnvironmentVariable("FOREMAN_SAVEFILE") };
                form.Closed += (s, e) => Console.WriteLine($"[savefile-load] result={form.DialogResult} mods={form.SaveFileInfo?.Mods.Count} recipes={form.SaveFileInfo?.Recipes.Count} enabledRecipes={form.SaveFileInfo?.Recipes.Count(r => r.Value)} enabledObjects={enabled.Count}");
                _ = form.ShowModalAsync(main);
            };
        }
    }
}
