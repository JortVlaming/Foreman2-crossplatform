using Foreman.DataCaching;
using Foreman.ProductionGraphView.Elements;
using System;
using System.Collections.Generic;
using System.IO;
using DPoint = System.Drawing.Point;

namespace Foreman {
    /// <summary>Verification actions for the summary / export / annotation-property / preset-selection dialogs (see PORTING.md).</summary>
    internal static class SummaryDebugActions {
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["open-summary"] = main =>
                _ = new GraphSummaryForm(main.GraphViewer.Session, main.GraphViewer.Graph.GetRateName()).ShowModalAsync(main);

            DebugAutoShot.Actions["open-summary-items"] = main => {
                var form = new GraphSummaryForm(main.GraphViewer.Session, main.GraphViewer.Graph.GetRateName());
                _ = form.ShowModalAsync(main);
                form.SelectTabForDebug(1);
            };

            DebugAutoShot.Actions["open-summary-keynodes"] = main => {
                // the sample graph has no key nodes: mark a few (every 8th node) so the table has content
                int i = 0;
                foreach (var node in main.GraphViewer.Graph.Nodes)
                    if (i++ % 8 == 0)
                        node.Controller.SetKeyNode(true);
                var form = new GraphSummaryForm(main.GraphViewer.Session, main.GraphViewer.Graph.GetRateName());
                _ = form.ShowModalAsync(main);
                form.SelectTabForDebug(2);
            };

            DebugAutoShot.Actions["open-image-export"] = main =>
                _ = new ImageExportForm(main.GraphViewer).ShowModalAsync(main);

            DebugAutoShot.Actions["open-text-props"] = main => {
                var viewer = main.GraphViewer;
                var element = new TextAnnotationElement(viewer, viewer.ScreenToGraph(new DPoint(viewer.Width / 2, viewer.Height / 2)));
                _ = new TextPropertiesForm(element).ShowModalAsync(main);
            };

            DebugAutoShot.Actions["open-shape-props"] = main => {
                var viewer = main.GraphViewer;
                var element = new ShapeAnnotationElement(viewer, viewer.ScreenToGraph(new DPoint(viewer.Width / 2, viewer.Height / 2)));
                _ = new ShapePropertiesForm(element).ShowModalAsync(main);
            };

            DebugAutoShot.Actions["open-color-picker"] = main =>
                _ = new ColorPickerDialog(System.Drawing.Color.FromArgb(200, 30, 120, 220), allowAlpha: true).ShowModalAsync(main);

            DebugAutoShot.Actions["open-preset-selection"] = main => {
                var good = new PresetErrorPackage(new Preset("Factorio 2.0 Space Age", false, true)) {
                    RequiredMods = ["base|2.0.0", "space-age|2.0.0", "quality|2.0.0"],
                    RequiredItems = ["iron-plate", "copper-plate", "steel-plate", "electronic-circuit"],
                    RequiredRecipes = ["iron-plate", "copper-plate", "steel-plate", "electronic-circuit"],
                    MissingItems = ["electronic-circuit"],
                };
                var bad = new PresetErrorPackage(new Preset("Factorio 1.1 Vanilla", false, false)) {
                    RequiredMods = ["base|2.0.0", "space-age|2.0.0", "quality|2.0.0"],
                    MissingMods = ["space-age|2.0.0", "quality|2.0.0"],
                    WrongVersionMods = ["base|2.0.0|1.1.110"],
                    RequiredItems = ["iron-plate", "copper-plate", "steel-plate", "electronic-circuit"],
                    MissingItems = ["steel-plate"],
                    RequiredRecipes = ["iron-plate", "copper-plate", "steel-plate", "electronic-circuit"],
                    MissingRecipes = ["steel-plate"],
                    IncorrectRecipes = ["electronic-circuit"],
                };
                _ = new PresetSelectionForm([bad, good]).ShowModalAsync(main);
            };

            // Exports the full graph to $FOREMAN_EXPORT_PNG (default: <tmp>/foreman-export.png) without any picker.
            DebugAutoShot.Actions["export-image"] = main => {
                string path = Environment.GetEnvironmentVariable("FOREMAN_EXPORT_PNG") is string p && p.Length > 0
                    ? p : Path.Combine(Path.GetTempPath(), "foreman-export.png");
                bool transparent = Environment.GetEnvironmentVariable("FOREMAN_EXPORT_TRANSPARENT") == "1";
                float scale = float.TryParse(Environment.GetEnvironmentVariable("FOREMAN_EXPORT_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 1f;
                bool view = Environment.GetEnvironmentVariable("FOREMAN_EXPORT_VIEW") == "1";
                bool ok = ImageExportForm.Export(main.GraphViewer, path, scale, transparent, view);
                Console.WriteLine($"[autoshot] export-image ok={ok} path={path} bounds={main.GraphViewer.GetExportBounds()}");
            };
        }
    }
}
