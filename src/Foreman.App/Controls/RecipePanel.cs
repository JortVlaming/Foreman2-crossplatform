using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Foreman.Controls {
    /// <summary>Helper panel that draws one or more recipes with <see cref="RecipePainter"/> (shown next to the recipe edit panel).</summary>
    public class RecipePanel : FloatingPanel {
        private readonly IRecipe[] Recipes;

        public RecipePanel(IEnumerable<IRecipe> recipes) {
            Recipes = recipes.ToArray();
            Background = Avalonia.Media.Brushes.Black;
            Size size = Recipes.Length > 0 ? RecipePainter.GetSize(Recipes) : new Size(1, 1);
            Content = new RecipeCanvas(Recipes) { [Avalonia.Layout.Layoutable.WidthProperty] = (double)size.Width, [Avalonia.Layout.Layoutable.HeightProperty] = (double)size.Height };
            Width = size.Width; //explicit size so PanelSize is right before the panel is attached
            Height = size.Height;
            Location = new Point(0, 0);
        }

        private sealed class RecipeCanvas : GdiControl {
            private readonly IRecipe[] recipes;
            public RecipeCanvas(IRecipe[] recipes) {
                this.recipes = recipes;
                BackColor = Color.Black;
                Focusable = false;
            }

            protected override void OnPaint(PaintEventArgs e) {
                if (recipes.Length > 0)
                    RecipePainter.Paint(recipes, e.Graphics, new Point(0, 0));
            }
        }
    }
}
