using Avalonia.Threading;
using Foreman.Graph;
using Foreman.ProductionGraphView.Elements;
using Foreman.WinForms;
using System;
using System.Linq;

namespace Foreman.Controls {
    /// <summary>Verification aids for the node edit panels (FOREMAN_DEBUG_ACTION=...).</summary>
    internal static class EditPanelDebugActions {
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["edit-first-recipe"] = main => EditFirst<RecipeNodeElement>(main);
            DebugAutoShot.Actions["edit-first-supplier"] = main => EditFirst<BaseNodeElement>(main, NodeType.Supplier);
            DebugAutoShot.Actions["edit-first-consumer"] = main => EditFirst<BaseNodeElement>(main, NodeType.Consumer);
            DebugAutoShot.Actions["edit-first-passthrough"] = main => EditFirst<BaseNodeElement>(main, NodeType.Passthrough);
            DebugAutoShot.Actions["edit-beacon-recipe"] = main => EditFirstMatching(main, vm => vm.SelectedBeacon);
            DebugAutoShot.Actions["edit-burner-recipe"] = main => EditFirstMatching(main, vm => vm.SelectedAssembler.Assembler.IsBurner);
            DebugAutoShot.Actions["exercise-recipe-panel"] = Exercise;
            DebugAutoShot.Actions["exercise-fuel"] = ExerciseFuel;
        }

        private static void EditFirst<T>(MainForm main, NodeType? type = null) where T : BaseNodeElement {
            var element = main.GraphViewer.NodeElementDictionary.Values.OfType<T>()
                .FirstOrDefault(e => type is null || e.ViewModel.NodeType == type);
            Console.WriteLine("[editpanel] editing " + (element?.ViewModel.NodeType.ToString() ?? "<none>") + " " + element?.ViewModel.Id);
            if (element != null) main.GraphViewer.EditNode(element);
        }

        private static void EditFirstMatching(MainForm main, Func<IRecipeNodeViewModel, bool> predicate) {
            var element = main.GraphViewer.NodeElementDictionary.Values.OfType<RecipeNodeElement>()
                .FirstOrDefault(e => e.ViewModel is IRecipeNodeViewModel vm && predicate(vm));
            Console.WriteLine("[editpanel] editing matching recipe node " + element?.ViewModel.Id);
            if (element != null) main.GraphViewer.EditNode(element);
        }

        private static void Log(string step, IRecipeNodeViewModel n) {
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[editpanel] {0}: assembler={1} ({2}) modules=[{3}] beacon={4} bmodules=[{5}] beacons={6} rateType={7} desired={8} actual={9:0.###} speed={10:0.###} prod={11:0.###}",
                step, n.SelectedAssembler.Assembler.Name, n.SelectedAssembler.Quality.Name,
                string.Join(",", n.AssemblerModules.Select(m => m.Module.Name + "/" + m.Quality.Name)),
                n.SelectedBeacon ? n.SelectedBeacon.Beacon.Name : "-",
                string.Join(",", n.BeaconModules.Select(m => m.Module.Name)), n.BeaconCount,
                n.RateType, n.DesiredSetValue, n.ActualSetValue, n.GetSpeedMultiplier(), n.GetProductivityMultiplier()));
        }

        private static void ExerciseFuel(MainForm main) {
            EditFirstMatching(main, vm => vm.BaseRecipe.Recipe.Assemblers.Any(a => a.Enabled && a.IsBurner));
            Dispatcher.UIThread.Post(() => {
                var panel = main.GraphViewer.FloatingPanels.OfType<EditRecipePanel>().FirstOrDefault();
                if (panel is null) { Console.WriteLine("[editpanel] no recipe panel open"); return; }
                var burner = panel.DebugAssemblerOptions.FirstOrDefault(b => b.Tag is DataCaching.DataTypes.IAssembler { IsBurner: true });
                burner?.PerformClick(MouseButtons.Left);
                Log("burner selected", panel.DebugNode);
                Console.WriteLine("[editpanel] fuel options: " + panel.DebugFuelOptions.Count + ", fuel=" + panel.DebugNode.Fuel?.Name);
                if (panel.DebugFuelOptions.Count > 1) {
                    panel.DebugFuelOptions[^1].PerformClick(MouseButtons.Left);
                    Console.WriteLine("[editpanel] fuel after click: " + panel.DebugNode.Fuel?.Name);
                }
            }, DispatcherPriority.Background);
        }

        private static void Exercise(MainForm main) {
            EditFirstMatching(main, vm => vm.SelectedAssembler.Assembler.ModuleSlots > 0);
            Dispatcher.UIThread.Post(() => {
                var panel = main.GraphViewer.FloatingPanels.OfType<EditRecipePanel>().FirstOrDefault();
                if (panel is null) { Console.WriteLine("[editpanel] no recipe panel open"); return; }
                var n = panel.DebugNode;
                try {
                    Log("initial", n);
                    if (panel.DebugAssemblerOptions.Count > 1) {
                        panel.DebugAssemblerOptions[^1].PerformClick(MouseButtons.Left);
                        Log("select last assembler", n);
                    }
                    if (panel.DebugAssemblerModuleOptions.Count > 0) {
                        panel.DebugAssemblerModuleOptions[0].PerformClick(MouseButtons.Right);
                        Log("fill modules (right click)", n);
                    }
                    if (panel.DebugBeaconOptions.Count > 0 && !n.SelectedBeacon) {
                        panel.DebugBeaconOptions[0].PerformClick(MouseButtons.Left);
                        Log("select beacon", n);
                    }
                    if (panel.DebugBeaconModuleOptions.Count > 0) {
                        panel.DebugBeaconModuleOptions[0].PerformClick(MouseButtons.Left);
                        Log("add beacon module", n);
                    }
                    panel.DebugBeaconCountInput.Value = 4;
                    Log("beacon count = 4", n);
                    panel.DebugFixedOption.IsChecked = true;
                    panel.DebugFixedInput.Value = 2.5m;
                    Log("fixed 2.5", n);
                    if (panel.DebugQualitySelector.ItemCount > 1) {
                        panel.DebugQualitySelector.SelectedIndex = 1;
                        Console.WriteLine("[editpanel] quality selector -> " + panel.DebugQualitySelector.SelectedItem + ", assembler options " + panel.DebugAssemblerOptions.Count);
                    }
                } catch (Exception ex) {
                    Console.WriteLine("[editpanel] exercise failed: " + ex);
                }
            }, DispatcherPriority.Background);
        }
    }
}
