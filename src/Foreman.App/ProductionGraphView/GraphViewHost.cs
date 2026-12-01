using Avalonia.Controls;

namespace Foreman {
    /// <summary>Hosts the graph viewer with an overlay canvas on top for floating panels (choosers, editors).</summary>
    public sealed class GraphViewHost : Panel {
        public ProductionGraphViewer Viewer { get; }
        public Canvas Overlay { get; }

        public GraphViewHost() {
            Viewer = new ProductionGraphViewer();
            Overlay = new Canvas { ClipToBounds = true };
            Viewer.Overlay = Overlay;
            Children.Add(Viewer);
            Children.Add(Overlay);
        }
    }
}
