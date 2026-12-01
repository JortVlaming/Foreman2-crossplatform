using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman {
    /// <summary>
    /// Developer aid for headless-ish verification:
    ///   FOREMAN_AUTOSHOT="out.png;delayMs"  renders the main window (and any open dialog as out.dialog.png) then exits.
    ///   FOREMAN_DEBUG_ACTION="name"         runs a registered action (see <see cref="Actions"/>) ~2/3 of the way through the delay.
    /// Feature code registers actions from its own file via [ModuleInitializer].
    /// </summary>
    internal static class DebugAutoShot {
        public static Dictionary<string, Action<MainForm>> Actions { get; } = [];

        public static void Attach(Window window) {
            string? spec = Environment.GetEnvironmentVariable("FOREMAN_AUTOSHOT");
            if (string.IsNullOrEmpty(spec)) return;
            string[] parts = spec.Split(';');
            int delay = parts.Length > 1 && int.TryParse(parts[1], out int d) ? d : 4000;
            string? actionName = Environment.GetEnvironmentVariable("FOREMAN_DEBUG_ACTION");
            if (!string.IsNullOrEmpty(actionName) && window is MainForm mainForm) {
                var actionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delay * 2 / 3) };
                actionTimer.Tick += (s, e) => {
                    actionTimer.Stop();
                    if (Actions.TryGetValue(actionName, out var action)) {
                        try { action(mainForm); } catch (Exception ex) { Console.WriteLine("[autoshot] action failed: " + ex); }
                    } else Console.WriteLine("[autoshot] unknown action " + actionName + "; known: " + string.Join(",", Actions.Keys));
                };
                actionTimer.Start();
            }
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delay) };
            timer.Tick += (s, e) => {
                timer.Stop();
                if (window is MainForm mf)
                    Console.WriteLine($"[autoshot] preset={mf.GraphViewer.DCache?.PresetName} items={mf.GraphViewer.DCache?.Items.Count} nodes={mf.GraphViewer.Graph.Nodes.Count()} overlay={mf.GraphViewer.Overlay?.Children.Count} size={mf.GraphViewer.Width}x{mf.GraphViewer.Height}");
                Capture(window, parts[0]);
                if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime life) {
                    int i = 0;
                    foreach (var w in life.Windows.Where(w => w != window && w.IsVisible).ToList())
                        Capture(w, parts[0].Replace(".png", $".dialog{(i++ == 0 ? "" : i.ToString())}.png"));
                    life.Shutdown();
                }
            };
            timer.Start();
        }

        public static void Capture(Visual visual, string path) {
            var size = new PixelSize(Math.Max(1, (int)visual.Bounds.Width), Math.Max(1, (int)visual.Bounds.Height));
            using var rtb = new RenderTargetBitmap(size);
            rtb.Render(visual);
            rtb.Save(path);
            Console.WriteLine("[autoshot] saved " + path);
        }
    }
}
