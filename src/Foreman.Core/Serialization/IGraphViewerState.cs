using Foreman.DataCaching;
using Foreman.Models;
using System.Drawing;

namespace Foreman.Serialization {
    /// <summary>The parts of the graph view that are persisted in a save file.</summary>
    public interface IGraphViewerState {
        ProductionGraph Graph { get; }
        DataCache? DCache { get; }
        Point ViewOffset { get; }
        float ViewScale { get; }
        int DeviceDpi { get; }
        System.Collections.Generic.IReadOnlyList<AnnotationSaveData> GetAnnotationSaveData();
    }
}
