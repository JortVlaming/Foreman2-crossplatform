using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System;
using DPoint = System.Drawing.Point;
using Brushes = Avalonia.Media.Brushes;
using DSize = System.Drawing.Size;

namespace Foreman.Controls {
    /// <summary>
    /// Base for the custom tooltips of the chooser panels. Unlike WinForms tooltips (separate windows) these are drawn as a
    /// non-interactive child of the graph viewer's overlay canvas, positioned next to an anchor rectangle.
    /// </summary>
    public abstract class OverlayToolTip {
        private Canvas? host;

        protected abstract Control Visual { get; }
        protected abstract Size ExpectedSize { get; }
        protected abstract bool HasContent { get; }

        /// <summary>Show the tooltip to the right of <paramref name="anchorRect"/> (in <paramref name="anchor"/> coordinates),
        /// shifted vertically by <paramref name="yOffset"/>; flips to the left / clamps to stay inside the overlay.</summary>
        public void Show(Canvas overlay, Visual anchor, Rect anchorRect, double yOffset = 0) {
            if (!HasContent) {
                Hide();
                return;
            }
            if (host != overlay) {
                Hide();
                host = overlay;
            }
            Control v = Visual;
            v.IsHitTestVisible = false;
            v.ZIndex = 10000;
            if (!overlay.Children.Contains(v))
                overlay.Children.Add(v);

            Size size = ExpectedSize;
            Point tl = anchor.TranslatePoint(anchorRect.TopLeft, overlay) ?? anchorRect.TopLeft;
            Point br = anchor.TranslatePoint(anchorRect.BottomRight, overlay) ?? anchorRect.BottomRight;
            double ow = overlay.Bounds.Width, oh = overlay.Bounds.Height;
            double x = br.X + 2;
            if (x + size.Width > ow && tl.X - 2 - size.Width >= 0)
                x = tl.X - 2 - size.Width;
            double y = tl.Y + yOffset;
            y = Math.Max(0, Math.Min(y, oh - size.Height));
            x = Math.Max(0, Math.Min(x, Math.Max(0, ow - size.Width)));
            Canvas.SetLeft(v, Math.Round(x));
            Canvas.SetTop(v, Math.Round(y));
            v.IsVisible = true;
        }

        public void Hide() {
            if (host is not null && host.Children.Contains(Visual))
                host.Children.Remove(Visual);
            host = null;
        }

        public bool IsShown => host is not null;
    }

    /// <summary>Simple dark text tooltip (port of CustomToolTip). Optionally shows a second "compared" text.</summary>
    public class CustomToolTip : OverlayToolTip {
        private readonly Border border;
        private readonly TextBlock text;
        private readonly TextBlock comparedText;
        private readonly Border breaker;

        public CustomToolTip() {
            text = new TextBlock { Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(4, 2) };
            comparedText = new TextBlock { Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(4, 2) };
            breaker = new Border { Background = Brushes.Black, Width = 6 };
            var stack = new StackPanel { Orientation = Orientation.Horizontal, Children = { text, breaker, comparedText } };
            border = new Border {
                Background = new SolidColorBrush(Color.FromRgb(65, 65, 65)),
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(2),
                Child = stack,
            };
        }

        public void SetText(string displayed, string compared = "") {
            text.Text = displayed;
            comparedText.Text = compared;
            bool hasCompared = !string.IsNullOrEmpty(compared);
            comparedText.IsVisible = hasCompared;
            breaker.IsVisible = hasCompared;
        }

        protected override Control Visual => border;
        protected override bool HasContent => !string.IsNullOrEmpty(text.Text);
        protected override Size ExpectedSize {
            get {
                border.Measure(Size.Infinity);
                return border.DesiredSize;
            }
        }
    }

    /// <summary>Tooltip that paints one (or two, compared) recipes with <see cref="RecipePainter"/>.</summary>
    public class RecipeToolTip : OverlayToolTip {
        private readonly RecipeSurface surface = new();

        public void SetRecipe(IRecipe recipe, IRecipe? comparedRecipe = null) {
            surface.Recipes = comparedRecipe is null ? [recipe] : [recipe, comparedRecipe];
            DSize size = RecipePainter.GetSize(surface.Recipes);
            ((Layoutable)surface).Width = size.Width;
            ((Layoutable)surface).Height = size.Height;
            surface.Invalidate();
        }

        public static DSize GetExpectedSize(IRecipe? comparedRecipe, IRecipe displayedRecipe) {
            IRecipe[] recipes = (comparedRecipe is null) ? [displayedRecipe] : [displayedRecipe, comparedRecipe];
            return RecipePainter.GetSize(recipes);
        }

        public static int GetRecipeToolTipHeight(IRecipe? recipe) {
            return recipe == null ? 110 : RecipePainter.GetSize([recipe]).Height;
        }

        protected override Control Visual => surface;
        protected override bool HasContent => surface.Recipes.Length > 0;
        protected override Size ExpectedSize {
            get {
                if (surface.Recipes.Length == 0) return default;
                DSize s = RecipePainter.GetSize(surface.Recipes);
                return new Size(s.Width, s.Height);
            }
        }

        private sealed class RecipeSurface : GdiControl {
            public IRecipe[] Recipes { get; set; } = [];

            public RecipeSurface() {
                Focusable = false;
                BackColor = System.Drawing.Color.DimGray;
            }

            protected override void OnPaint(PaintEventArgs e) {
                if (Recipes.Length == 0) return;
                RecipePainter.Paint(Recipes, e.Graphics, new DPoint(0, 0));
            }
        }
    }
}
