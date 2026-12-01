using Foreman.WinForms;
using System.Linq;

namespace Foreman {
    /// <summary>Debug actions (FOREMAN_DEBUG_ACTION) for visually verifying the settings dialog.</summary>
    internal static class SettingsDebugActions {
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["open-settings"] = main => Open(main, null);
            DebugAutoShot.Actions["open-settings-objects"] = main => Open(main, (1, 0, false));
            DebugAutoShot.Actions["open-settings-recipes"] = main => Open(main, (1, 5, false));
            DebugAutoShot.Actions["open-settings-qualities"] = main => Open(main, (1, 6, true));
            DebugAutoShot.Actions["open-settings-unavailable-recipes"] = main => Open(main, (1, 5, true));
            DebugAutoShot.Actions["open-settings-options"] = main => Open(main, (2, 0, false));
            DebugAutoShot.Actions["open-sciencepacks"] = main => {
                if (main.GraphViewer.DCache is { } cache)
                    _ = new SciencePacksLoadForm(cache, [.. cache.Recipes.Values.Where(r => r.Enabled)]).ShowModalAsync(main);
            };
        }

        private static void Open(MainForm main, (int, int, bool)? tabs) {
            SettingsForm.DebugInitialTabs = tabs;
            _ = main.SettingsButton_Click(); // non-blocking: the dialog is shown with ShowModalAsync
        }
    }
}
