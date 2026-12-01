using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Foreman.Controls {
    /// <summary>Progress bar showing "(xx%) custom text" centred on top of the bar (port of the WinForms CustomProgressBar).</summary>
    internal class CustomProgressBar : Grid {
        private readonly ProgressBar bar;
        private readonly TextBlock label;
        private string? customText;

        public CustomProgressBar() {
            MinHeight = 26;
            bar = new ProgressBar { Minimum = 0, Maximum = 100, MinHeight = 26, VerticalAlignment = VerticalAlignment.Stretch };
            label = new TextBlock {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = Brushes.Black,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Children.Add(bar);
            Children.Add(label);
            UpdateText();
        }

        public int Value {
            get => (int)bar.Value;
            set { bar.Value = value; UpdateText(); }
        }

        public int Maximum {
            get => (int)bar.Maximum;
            set { bar.Maximum = value; UpdateText(); }
        }

        public string? CustomText {
            get => customText;
            set { customText = value; UpdateText(); }
        }

        private void UpdateText() {
            int percent = bar.Maximum <= 0 ? 0 : (int)(bar.Value / bar.Maximum * 100);
            label.Text = "(" + percent.ToString(DisplayCulture.Format) + "%) " + customText;
        }
    }
}
