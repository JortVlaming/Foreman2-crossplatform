// TEMPORARY STUBS - replaced by the real Avalonia ports of the WinForms panels.
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace Foreman.Controls {
    public abstract class IRChooserPanel : FloatingPanel {
        public enum ChooserPanelCloseReason { RecipeSelected, ItemSelected, AltNodeSelected, RequiresItemSelection, Cancelled }
        public event EventHandler<PanelChooserCloseEventArgs>? PanelClosed;
        protected IRChooserPanel(ProductionGraphViewer parent, Point originPoint) { }
        public void Show() { PanelClosed?.Invoke(this, new PanelChooserCloseEventArgs(ChooserPanelCloseReason.Cancelled)); }
        public void CloseIfClickOutside(Point location) { }
    }
    public class ItemChooserPanel : IRChooserPanel {
        public event EventHandler<ItemRequestEventArgs>? ItemRequested;
        public ItemChooserPanel(ProductionGraphViewer parent, Point originPoint, IReadOnlyCollection<IItem>? itemList = null, IQuality? itemQuality = null) : base(parent, originPoint) { _ = ItemRequested; }
    }
    public class RecipeChooserPanel : IRChooserPanel {
        public event EventHandler<RecipeRequestEventArgs>? RecipeRequested;
        public RecipeChooserPanel(ProductionGraphViewer parent, Point originPoint, ItemQualityPair item, FRange tempRange, NewNodeType nodeType) : base(parent, originPoint) { _ = RecipeRequested; }
    }
}
