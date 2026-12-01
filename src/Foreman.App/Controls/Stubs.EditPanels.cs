// TEMPORARY STUBS - replaced by the real Avalonia ports of the WinForms panels.
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace Foreman.Controls {
    public class EditFlowPanel : FloatingPanel {
        public EditFlowPanel(INodeViewModel node, ProductionGraphViewer viewer) { }
        public void ApplyViewportBounds() { }
    }
    internal class EditRecipePanel : FloatingPanel {
        public EditRecipePanel(RecipeNodeViewModel node, ProductionGraphViewer viewer) { }
        public void ApplyViewportBounds() { }
    }
    public class RecipePanel : FloatingPanel {
        public RecipePanel(IEnumerable<IRecipe> recipes) { }
    }
}
