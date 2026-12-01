using Avalonia.Threading;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using System;
using System.Linq;
using DPoint = System.Drawing.Point;

namespace Foreman.Controls {
    /// <summary>
    /// Verification actions for the item/recipe choosers (FOREMAN_DEBUG_ACTION=...). Optional env vars:
    /// FOREMAN_CHOOSER_FILTER (filter text), FOREMAN_CHOOSER_ITEM (key item name for open-recipe-chooser-item).
    /// </summary>
    internal static class ChooserDebugActions {
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["open-recipe-chooser"] = main => OpenRecipe(main, new ItemQualityPair());
            DebugAutoShot.Actions["open-recipe-chooser-filter"] = main => {
                OpenRecipe(main, new ItemQualityPair());
                AfterLayout(main, p => p.DebugSetFilter(Environment.GetEnvironmentVariable("FOREMAN_CHOOSER_FILTER") ?? "iron"));
            };
            DebugAutoShot.Actions["open-recipe-chooser-tooltip"] = main => {
                OpenRecipe(main, new ItemQualityPair());
                AfterLayout(main, p => p.DebugHoverCell(1, 2));
            };
            DebugAutoShot.Actions["open-recipe-chooser-item"] = main => {
                var cache = main.GraphViewer.DCache;
                string name = Environment.GetEnvironmentVariable("FOREMAN_CHOOSER_ITEM") ?? "iron-plate";
                if (cache?.DefaultQuality is IQuality q && cache.Items.TryGetValue(name, out IItem? item))
                    OpenRecipe(main, new ItemQualityPair(item, q));
                else
                    Console.WriteLine("[chooser-debug] item not found: " + name);
            };
            DebugAutoShot.Actions["recipe-chooser-pick"] = main => {
                int before = main.GraphViewer.Graph.Nodes.Count();
                OpenRecipe(main, new ItemQualityPair());
                AfterLayout(main, p => {
                    Console.WriteLine($"[chooser-debug] filter focused={p.DebugFilterFocused}");
                    p.DebugSetFilter(Environment.GetEnvironmentVariable("FOREMAN_CHOOSER_FILTER") ?? "iron gear");
                    p.PickFirst();
                    Console.WriteLine($"[chooser-debug] nodes {before} -> {main.GraphViewer.Graph.Nodes.Count()}, panel open={main.GraphViewer.FloatingPanels.OfType<IRChooserPanel>().Any()}");
                });
            };
            DebugAutoShot.Actions["open-recipe-chooser-small"] = main => {
                main.WindowState = Avalonia.Controls.WindowState.Normal;
                main.Height = 560;
                main.Width = 900;
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                t.Tick += (s, e) => { t.Stop(); OpenRecipe(main, new ItemQualityPair()); };
                t.Start();
            };
            DebugAutoShot.Actions["open-item-chooser"] = main => main.GraphViewer.AddItem(new DPoint(15, 15), new DPoint(0, 0));
            DebugAutoShot.Actions["open-item-chooser-filter"] = main => {
                main.GraphViewer.AddItem(new DPoint(15, 15), new DPoint(0, 0));
                AfterLayout(main, p => p.DebugSetFilter(Environment.GetEnvironmentVariable("FOREMAN_CHOOSER_FILTER") ?? "plate"));
            };
        }

        private static void OpenRecipe(MainForm main, ItemQualityPair item) =>
            main.GraphViewer.AddNewNode(new DPoint(15, 15), item, new DPoint(0, 0), NewNodeType.Disconnected);

        private static void AfterLayout(MainForm main, Action<IRChooserPanel> action) {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            timer.Tick += (s, e) => {
                timer.Stop();
                if (main.GraphViewer.FloatingPanels.OfType<IRChooserPanel>().FirstOrDefault() is IRChooserPanel panel)
                    action(panel);
                else
                    Console.WriteLine("[chooser-debug] no chooser panel open");
            };
            timer.Start();
        }
    }
}
