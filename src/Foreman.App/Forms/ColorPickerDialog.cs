using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.WinForms;
using Brushes = Avalonia.Media.Brushes;
using System;
using System.Globalization;
using DColor = System.Drawing.Color;

namespace Foreman {
    /// <summary>
    /// Compact replacement for the WinForms <c>ColorDialog</c> (Avalonia's base package has none):
    /// preset swatches, A/R/G/B spinners and a hex (#RRGGBB / #AARRGGBB) input with a live preview.
    /// </summary>
    public sealed class ColorPickerDialog : ModalWindow {
        private static readonly uint[] Swatches = [
            0xFF000000, 0xFF404040, 0xFF808080, 0xFFA0A0A0, 0xFFC0C0C0, 0xFFE0E0E0, 0xFFF0F0F0, 0xFFFFFFFF,
            0xFF800000, 0xFFFF0000, 0xFFFF8080, 0xFF804000, 0xFFFF8000, 0xFFFFC080, 0xFF808000, 0xFFFFFF00,
            0xFFFFFF80, 0xFF008000, 0xFF00C000, 0xFF80FF80, 0xFF004040, 0xFF008080, 0xFF00FFFF, 0xFF80FFFF,
            0xFF000080, 0xFF0000FF, 0xFF8080FF, 0xFF0080FF, 0xFF400080, 0xFF8000FF, 0xFFC080FF, 0xFFFF00FF,
        ];

        private readonly bool allowAlpha;
        private readonly NumericUpDown aInput, rInput, gInput, bInput;
        private readonly TextBox hexInput;
        private readonly Border preview;
        private bool updating;

        public DColor Color { get; private set; }

        public ColorPickerDialog(DColor initial, bool allowAlpha = false, string title = "Colour") {
            this.allowAlpha = allowAlpha;
            Color = allowAlpha ? initial : DColor.FromArgb(255, initial.R, initial.G, initial.B);
            Title = title;
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;

            var root = new StackPanel { Margin = new Thickness(12), Spacing = 10 };

            var swatchGrid = new UniformGrid { Columns = 8 };
            foreach (uint argb in Swatches) {
                DColor c = DColor.FromArgb(unchecked((int)argb));
                var b = new Button {
                    Width = 26, Height = 22, Margin = new Thickness(2), Padding = new Thickness(0),
                    Background = new SolidColorBrush(ToAvalonia(c)),
                    BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
                };
                ToolTip.SetTip(b, ToHex(c, false));
                b.Click += (_, _) => SetColor(this.allowAlpha ? DColor.FromArgb(Color.A, c.R, c.G, c.B) : c);
                swatchGrid.Children.Add(b);
            }
            root.Children.Add(swatchGrid);

            aInput = Spinner(); rInput = Spinner(); gInput = Spinner(); bInput = Spinner();
            var channels = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), RowSpacing = 4, ColumnSpacing = 6 };
            void Add(string label, Control c, int row, int col) {
                var tb = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(tb, row); Grid.SetColumn(tb, col);
                Grid.SetRow(c, row); Grid.SetColumn(c, col + 1);
                channels.Children.Add(tb); channels.Children.Add(c);
            }
            Add("R:", rInput, 0, 0); Add("G:", gInput, 0, 2);
            Add("B:", bInput, 1, 0); Add("A:", aInput, 1, 2);
            aInput.IsEnabled = allowAlpha;
            root.Children.Add(channels);

            hexInput = new TextBox { Width = 110, VerticalAlignment = VerticalAlignment.Center };
            preview = new Border { Width = 60, Height = 28, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
            var hexRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            hexRow.Children.Add(new TextBlock { Text = "Hex:", VerticalAlignment = VerticalAlignment.Center });
            hexRow.Children.Add(hexInput);
            hexRow.Children.Add(preview);
            root.Children.Add(hexRow);

            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            ok.Click += (_, _) => DialogResult = DialogResult.OK;
            cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(ok); buttons.Children.Add(cancel);
            root.Children.Add(buttons);

            Content = root;

            foreach (var n in new[] { aInput, rInput, gInput, bInput })
                n.ValueChanged += (_, _) => {
                    if (updating) return;
                    SetColor(DColor.FromArgb(this.allowAlpha ? (int)(aInput.Value ?? 255) : 255, (int)(rInput.Value ?? 0), (int)(gInput.Value ?? 0), (int)(bInput.Value ?? 0)));
                };
            hexInput.TextChanged += (_, _) => {
                if (updating) return;
                if (TryParseHex(hexInput.Text, out DColor c))
                    SetColor(this.allowAlpha ? c : DColor.FromArgb(255, c.R, c.G, c.B), updateHex: false);
            };

            SetColor(Color);
        }

        private static NumericUpDown Spinner() => new() { Minimum = 0, Maximum = 255, Increment = 1, FormatString = "0", Width = 120 };

        private void SetColor(DColor c, bool updateHex = true) {
            Color = c;
            updating = true;
            try {
                aInput.Value = c.A; rInput.Value = c.R; gInput.Value = c.G; bInput.Value = c.B;
                if (updateHex) hexInput.Text = ToHex(c, allowAlpha);
                preview.Background = new SolidColorBrush(ToAvalonia(c));
            } finally {
                updating = false;
            }
        }

        public static Avalonia.Media.Color ToAvalonia(DColor c) => Avalonia.Media.Color.FromArgb(c.A, c.R, c.G, c.B);

        public static string ToHex(DColor c, bool withAlpha) =>
            withAlpha ? $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        public static bool TryParseHex(string? text, out DColor color) {
            color = DColor.Empty;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim().TrimStart('#');
            if ((s.Length != 6 && s.Length != 8) || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint v))
                return false;
            if (s.Length == 6) v |= 0xFF000000;
            color = DColor.FromArgb(unchecked((int)v));
            return true;
        }

        /// <summary>Paints a colour button like the WinForms originals (back colour = colour, readable fore colour).</summary>
        public static void StyleColorButton(Button button, DColor c) {
            var display = DColor.FromArgb(255, c.R, c.G, c.B);
            button.Background = new SolidColorBrush(ToAvalonia(display));
            button.Foreground = display.R + display.G + display.B > 382 ? Brushes.Black : Brushes.White;
        }
    }
}
