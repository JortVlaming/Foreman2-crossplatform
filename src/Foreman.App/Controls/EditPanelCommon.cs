using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Foreman.ProductionGraphView;
using Foreman.WinForms;
using System;
using System.Globalization;

namespace Foreman.Controls {
    /// <summary>Small square icon button used by the node edit panels (left / right click aware, colored background).</summary>
    internal sealed class IconButton : Border {
        private bool pressed;
        private bool active = true;

        public event Action<IconButton, MouseButtons>? Clicked;

        public IconButton(IconBitmap? icon, string tooltip, double size) {
            Width = size;
            Height = size;
            Padding = new Thickness(2);
            Margin = new Thickness(1);
            Background = Avalonia.Media.Brushes.Transparent;
            Cursor = new Cursor(StandardCursorType.Hand);
            Child = new Image { Source = IconImages.ToAvalonia(icon), Stretch = Stretch.Uniform };
            ToolTip.SetTip(this, tooltip);
            ToolTip.SetShowDelay(this, 200);
        }

        /// <summary>Mirrors WinForms Button.Enabled: inactive buttons are dimmed and ignore clicks.</summary>
        public bool Active {
            get => active;
            set { active = value; Opacity = value ? 1.0 : 0.4; }
        }

        public System.Drawing.Color Fill {
            set => Background = value.IsEmpty || value.A == 0
                ? Avalonia.Media.Brushes.Transparent
                : new SolidColorBrush(Color.FromArgb(value.A, value.R, value.G, value.B));
        }

        public void PerformClick(MouseButtons button) {
            if (active) Clicked?.Invoke(this, button);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e) {
            base.OnPointerPressed(e);
            pressed = true;
            e.Handled = true;
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e) {
            base.OnPointerReleased(e);
            if (!pressed) return;
            pressed = false;
            e.Handled = true;
            Point p = e.GetPosition(this);
            if (p.X < 0 || p.Y < 0 || p.X > Bounds.Width || p.Y > Bounds.Height)
                return;
            MouseButtons button = e.InitialPressMouseButton switch {
                MouseButton.Left => MouseButtons.Left,
                MouseButton.Right => MouseButtons.Right,
                MouseButton.Middle => MouseButtons.Middle,
                _ => MouseButtons.None
            };
            if (button != MouseButtons.None) {
                ToolTip.SetIsOpen(this, false);
                PerformClick(button);
            }
        }
    }

    /// <summary>A scrollable wrap grid of <see cref="IconButton"/>s (replaces the WinForms Panel + TableLayoutPanel combos).</summary>
    internal sealed class IconGrid : Border {
        private readonly WrapPanel wrap;
        public double CellSize { get; }

        public IconGrid(int columns, double rows, double cellSize = 34) {
            CellSize = cellSize;
            wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
            Margin = new Thickness(2);
            Width = columns * (cellSize + 2) + 14; //room for the (overlay) scroll bar
            MaxHeight = rows * (cellSize + 2) + 4;
            MinHeight = cellSize + 4;
            HorizontalAlignment = HorizontalAlignment.Left;
            Child = new ScrollViewer {
                Content = wrap,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
        }

        public void Clear() => wrap.Children.Clear();
        public void Add(IconButton button) => wrap.Children.Add(button);
        public System.Collections.Generic.IEnumerable<IconButton> Buttons {
            get { foreach (var c in wrap.Children) if (c is IconButton b) yield return b; }
        }
    }

    internal static class EditPanelUi {
        public static readonly IBrush DarkBack = new SolidColorBrush(Color.FromRgb(40, 40, 40));
        public static readonly IBrush MidBack = new SolidColorBrush(Color.FromRgb(65, 65, 65));
        public const double UiFontSize = 12;
        public const double TitleFontSize = 13;

        public static TextBlock Label(string text, bool bold = false, double? fontSize = null, IBrush? background = null) => new() {
            Text = text,
            FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
            FontSize = fontSize ?? UiFontSize,
            Background = background,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(3, 2),
            TextWrapping = TextWrapping.NoWrap,
        };

        /// <summary>
        /// Numeric input. Display and parsing both use the current (display) culture with the same number style, so text
        /// round-trips exactly like the WinForms NumericUpDown (no '.' vs ',' mixups).
        /// </summary>
        public static NumericUpDown Numeric(decimal max, int decimals, decimal increment = 1, bool thousands = false, double width = 110) {
            var nud = new NumericUpDown {
                Minimum = 0,
                Maximum = max,
                Increment = increment,
                Value = 0,
                ClipValueToMinMax = true,
                AllowSpin = true,
                NumberFormat = CultureInfo.CurrentCulture.NumberFormat,
                ParsingNumberStyle = NumberStyles.Number,
                FontSize = UiFontSize,
                Width = width,
                MinHeight = 28,
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center,
                Tag = thousands,
            };
            SetDecimals(nud, decimals);
            return nud;
        }

        public static void SetDecimals(NumericUpDown nud, int decimals) {
            bool thousands = nud.Tag is true;
            nud.FormatString = (thousands ? "N" : "F") + decimals.ToString(CultureInfo.InvariantCulture);
        }

        public static decimal ValueOf(NumericUpDown nud) => nud.Value ?? 0;

        /// <summary>Same as the original UpdateFixedFlowInputDecimals: show as many decimals as needed (capped).</summary>
        public static void UpdateDecimals(NumericUpDown nud, int max = 4) =>
            SetDecimals(nud, Math.Min(MathDecimals.GetDecimals(ValueOf(nud)), max));

        public static CheckBox Check(string text) => new() {
            Content = text, FontSize = UiFontSize, Margin = new Thickness(3, 0), MinHeight = 26, VerticalAlignment = VerticalAlignment.Center
        };

        public static RadioButton Radio(string text) => new() {
            Content = text, FontSize = UiFontSize, Margin = new Thickness(3, 0), MinHeight = 26, VerticalAlignment = VerticalAlignment.Center
        };

        public static T At<T>(this T control, int row, int col, int colSpan = 1, int rowSpan = 1) where T : Control {
            Grid.SetRow(control, row);
            Grid.SetColumn(control, col);
            if (colSpan > 1) Grid.SetColumnSpan(control, colSpan);
            if (rowSpan > 1) Grid.SetRowSpan(control, rowSpan);
            return control;
        }

        public static Grid MakeGrid(string columns, int rows) {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(columns) };
            for (int i = 0; i < rows; i++) g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            return g;
        }

        public static Image IconBox(double size = 32) => new() { Width = size, Height = size, Stretch = Stretch.Uniform, Margin = new Thickness(2) };

        /// <summary>Wraps the panel content in a dark theme scope and a ScrollViewer (the viewport host).</summary>
        public static ScrollViewer Host(FloatingPanel panel, Control content) {
            var scroll = new ScrollViewer {
                Content = content,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            panel.Content = new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Dark, Child = scroll };
            return scroll;
        }

        /// <summary>Port of EditPanelViewportLayout.Apply: cap the panel to the viewer client area (minus margins); content scrolls.</summary>
        public static void ApplyViewport(FloatingPanel panel, ScrollViewer host, ProductionGraphViewer viewer) {
            //templated controls only measure once they are attached (styles + templates applied); the viewer queries PanelSize
            //right after ApplyViewportBounds to place the panel, so attach to the overlay now (FloatingTooltipControl won't re-add it).
            if (panel.Parent is null && !panel.IsDisposed)
                viewer.AddFloatingPanel(panel);
            int margin = EditPanelScreenLayout.DefaultMargin;
            host.MaxHeight = viewer.ClientSize.Height > 0 ? Math.Max(1, viewer.ClientSize.Height - margin * 2) : double.PositiveInfinity;
            host.MaxWidth = viewer.ClientSize.Width > 0 ? Math.Max(1, viewer.ClientSize.Width - margin * 2) : double.PositiveInfinity;
        }

        /// <summary>Re-applies the viewport bounds whenever the viewer resizes; detaches when the panel is disposed.</summary>
        public static void AttachViewerResize(FloatingPanel panel, ScrollViewer host, ProductionGraphViewer viewer) {
            void handler(object? s, EventArgs e) {
                if (!panel.IsDisposed && panel.IsVisible)
                    ApplyViewport(panel, host, viewer);
            }
            viewer.Resize += handler;
            panel.Disposed += (_, _) => viewer.Resize -= handler;
            //content can grow after placement (beacon section appears, key node title, ...) -> keep the panel inside the viewer
            panel.SizeChanged += (_, _) => KeepInsideViewer(panel, viewer);
        }

        public static void KeepInsideViewer(FloatingPanel panel, ProductionGraphViewer viewer) {
            if (panel.IsDisposed || panel.Parent is null || viewer.ClientSize.Width <= 0 || viewer.ClientSize.Height <= 0)
                return;
            var bounds = panel.PanelBounds;
            if (!EditPanelScreenLayout.FitsViewer(bounds, viewer.ClientSize.Width, viewer.ClientSize.Height))
                panel.Location = EditPanelScreenLayout.ClampRectToViewer(bounds, viewer.ClientSize.Width, viewer.ClientSize.Height).Location;
        }
    }
}
