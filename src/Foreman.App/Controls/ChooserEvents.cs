using System.Diagnostics;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Nodes;
using System;

namespace Foreman.Controls {
    public class RecipeRequestEventArgs(NodeType nodeType, RecipeQualityPair recipe, NodeDirection direction) : EventArgs {
        public RecipeQualityPair Recipe { get; set; } = recipe;
        public NodeType NodeType { get; set; } = nodeType;
        public NodeDirection Direction { get; set; } = direction;
        public RecipeRequestEventArgs(RecipeQualityPair recipe) : this(NodeType.Recipe, recipe, NodeDirection.Down) { }
        public RecipeRequestEventArgs(NodeType nodeType) : this(nodeType, new RecipeQualityPair(/*"non-recipe request args"*/), NodeDirection.Down) {
            if (nodeType == NodeType.Recipe)
                Trace.Fail("RecipeRequestEventArgs need a recipe for a recipe node request!");
            if (nodeType == NodeType.Spoil || nodeType == NodeType.Plant)
                Trace.Fail("RecipeRequestEventArgs need a direction for a spoil / plant node request!");
        }
        public RecipeRequestEventArgs(NodeType nodeType, NodeDirection direction) : this(nodeType, new RecipeQualityPair(/*"non-recipe request args"*/), direction) {
            if (nodeType != NodeType.Spoil && nodeType != NodeType.Plant)
                Trace.Fail("RecipeRequestEventArgs with direction only supported for spoil & plant requests!");
        }
    }

    public class ItemRequestEventArgs(ItemQualityPair item) : EventArgs {
        public ItemQualityPair Item { get; set; } = item;
    }

    public class PanelChooserCloseEventArgs(IRChooserPanel.ChooserPanelCloseReason option) : EventArgs {
        public IRChooserPanel.ChooserPanelCloseReason Option { get; set; } = option;
    }
}
