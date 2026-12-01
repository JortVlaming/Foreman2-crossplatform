using Foreman.DataCaching.DataTypes;
using Foreman.Models;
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
    ///   build-test-chain            builds and solves a small chain on the loaded preset and prints the rates (see BuildTestChain)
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
            DebugAutoShot.Actions["build-test-chain"] = BuildTestChain;
        }

        /// <summary>
        /// build-test-chain: on the loaded preset, demand 1/s of FOREMAN_TEST_ITEM (default electronic-circuit), add its recipe
        /// and one level of ingredient recipes (suppliers where none exists), solve and print every node's rate and the outputs.
        /// FOREMAN_TEST_MODULE (optional, e.g. quality-module-3) fills the final recipe's module slots with that module at
        /// FOREMAN_TEST_MODULE_QUALITY (default normal), in the recipe's machine with the most module slots, to check the quality output chain.
        /// </summary>
        private static void BuildTestChain(MainForm main) {
            var viewer = main.GraphViewer;
            if (viewer.DCache is not { DefaultQuality: IQuality normal } cache) {
                Console.WriteLine("[test-chain] no preset loaded");
                return;
            }
            string itemName = Environment.GetEnvironmentVariable("FOREMAN_TEST_ITEM") ?? "electronic-circuit";
            if (!cache.Items.TryGetValue(itemName, out IItem? item)) {
                Console.WriteLine("[test-chain] item not found: " + itemName);
                return;
            }
            static IRecipe? RecipeFor(IItem it) =>
                it.ProductionRecipes.Where(r => r.Assemblers.Any()).OrderBy(r => r.Name == it.Name ? 0 : 1).ThenBy(r => r.Name.Contains("recycling", StringComparison.Ordinal) ? 1 : 0).FirstOrDefault();

            var graph = viewer.Graph;
            var consumer = graph.CreateConsumerNode(new ItemQualityPair(item, normal), new System.Drawing.Point(0, 0));
            consumer.RateType = RateType.Manual;
            consumer.DesiredRatePerSec = 1;

            if (RecipeFor(item) is not IRecipe recipe) {
                Console.WriteLine("[test-chain] no recipe for " + itemName);
                return;
            }
            var main1 = graph.CreateRecipeNode(new RecipeQualityPair(recipe, normal), new System.Drawing.Point(0, 250));
            if (Environment.GetEnvironmentVariable("FOREMAN_TEST_MODULE") is string moduleName && cache.Modules.TryGetValue(moduleName, out IModule? module)) {
                string moduleQualityName = Environment.GetEnvironmentVariable("FOREMAN_TEST_MODULE_QUALITY") ?? normal.Name;
                IQuality moduleQuality = cache.Qualities.TryGetValue(moduleQualityName, out IQuality? mq) ? mq : normal;
                if (recipe.Assemblers.OrderByDescending(a => a.ModuleSlots).FirstOrDefault() is IAssembler best && best.ModuleSlots > main1.SelectedAssembler.Assembler.ModuleSlots)
                    ((RecipeNodeController)main1.Controller).SetAssembler(new AssemblerQualityPair(best, normal));
                main1.AssemblerModulesClear();
                for (int i = 0; i < main1.SelectedAssembler.Assembler.ModuleSlots; i++)
                    main1.AssemblerModulesAdd(new ModuleQualityPair(module, moduleQuality));
                main1.UpdateInputsAndOutputs(true);
                Console.WriteLine($"[test-chain] modules: {main1.AssemblerModules.Count} x {module.Name}/{moduleQuality.Name}, quality bonus {main1.GetQualityMultiplier():0.####}");
            }
            graph.CreateLink(main1, consumer, new ItemQualityPair(item, normal));

            int x = -300;
            foreach (ItemQualityPair input in main1.Inputs.ToList()) {
                BaseNode supplier = RecipeFor(input.Item) is IRecipe inputRecipe && inputRecipe != recipe
                    ? graph.CreateRecipeNode(new RecipeQualityPair(inputRecipe, normal), new System.Drawing.Point(x, 550))
                    : graph.CreateSupplierNode(input, new System.Drawing.Point(x, 550));
                if (supplier.Outputs.Contains(input))
                    graph.CreateLink(supplier, main1, input);
                x += 300;
            }
            graph.UpdateNodeValues();

            foreach (var node in graph.Nodes) {
                string what = node is RecipeNode rn
                    ? $"recipe {rn.BaseRecipe.Recipe.Name} in {rn.SelectedAssembler.Assembler.Name} x{rn.ActualSetValue:0.###}"
                    : node.ToString() ?? "";
                Console.WriteLine($"[test-chain] {what}: rate {node.ActualRatePerSec:0.####}/s");
                foreach (ItemQualityPair output in node.Outputs)
                    Console.WriteLine($"[test-chain]    out {output.Item.Name}/{output.Quality.Name}: {node.GetSupplyRate(output):0.######}/s");
            }
        }
    }
}
