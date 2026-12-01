// TEMPORARY STUBS - replaced by the real Avalonia ports.
using Foreman.DataCaching;
using Foreman.ProductionGraphView.Elements;
using Foreman.WinForms;
using System.Collections.Generic;

namespace Foreman {
    public class TextPropertiesForm : ModalWindow { public TextPropertiesForm(TextAnnotationElement element) { } }
    public class ShapePropertiesForm : ModalWindow { public ShapePropertiesForm(ShapeAnnotationElement element) { } }
    public class PresetSelectionForm : ModalWindow {
        public Preset? ChosenPreset { get; set; }
        public PresetSelectionForm(List<PresetErrorPackage> presetErrors) { }
    }
    public class ImageExportForm : ModalWindow { public ImageExportForm(ProductionGraphViewer viewer) { } }
    public class GraphSummaryForm : ModalWindow { public GraphSummaryForm(Foreman.Graph.ProductionGraphSession session, string rateName) { } }
}
