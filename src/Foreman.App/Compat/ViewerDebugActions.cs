using Foreman.ProductionGraphView.Elements;
using Foreman.WinForms;
using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using DPoint = System.Drawing.Point;

namespace Foreman {
    /// <summary>Debug actions exercising the graph viewer itself (see DebugAutoShot).</summary>
    internal static class ViewerDebugActions {
        private static void Invoke(ProductionGraphViewer v, string handler, object args) =>
            typeof(ProductionGraphViewer).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(v, [v, args]);

        [ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["hover-recipe"] = main => {
                var v = main.GraphViewer;
                var node = v.NodeElementDictionary.Values.OfType<RecipeNodeElement>().First();
                DPoint screen = v.PointToScreen(v.GraphToScreen(node.Location));
                InputState.MousePosition = screen;
                v.Invalidate();
            };
            DebugAutoShot.Actions["zoom-in"] = main => {
                var v = main.GraphViewer;
                var node = v.NodeElementDictionary.Values.OfType<RecipeNodeElement>().First();
                DPoint p = v.GraphToScreen(node.Location);
                for (int i = 0; i < 6; i++)
                    Invoke(v, "ProductionGraphViewer_MouseWheel", new MouseEventArgs(MouseButtons.None, 0, p.X, p.Y, 120));
                InputState.MousePosition = v.PointToScreen(v.GraphToScreen(node.Location));
                v.Invalidate();
            };
            DebugAutoShot.Actions["drag-select"] = main => {
                var v = main.GraphViewer;
                void At(int x, int y) { InputState.MousePosition = v.PointToScreen(new DPoint(x, y)); }
                InputState.MouseButtons = MouseButtons.Left;
                At(200, 150);
                Invoke(v, "ProductionGraphViewer_MouseDown", new MouseEventArgs(MouseButtons.Left, 1, 200, 150, 0));
                At(500, 400);
                Invoke(v, "ProductionGraphViewer_MouseMove", new MouseEventArgs(MouseButtons.Left, 0, 500, 400, 0));
                At(1100, 650);
                Invoke(v, "ProductionGraphViewer_MouseMove", new MouseEventArgs(MouseButtons.Left, 0, 1100, 650, 0));
                Console.WriteLine("[debug] selecting…");
            };
        }
    }
}
