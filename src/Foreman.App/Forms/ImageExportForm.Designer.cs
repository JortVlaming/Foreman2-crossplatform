using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Foreman {
    public partial class ImageExportForm {
        private TextBox fileTextBox = null!;
        private Button button1 = null!;
        private Button ExportButton = null!;
        private ComboBox ScaleSelectionBox = null!;
        private CheckBox TransparencyCheckBox = null!;
        private CheckBox ViewLimitCheckBox = null!;
        private TextBlock ImageSizeLabel = null!;

        private void InitializeComponent() {
            Title = "Export an Image";
            Width = 440;
            SizeToContent = SizeToContent.Height;
            CanResize = false;

            fileTextBox = new TextBox { Watermark = "Output file (.png)" };
            button1 = new Button { Content = "Browse...", MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            ExportButton = new Button { Content = "Export", IsDefault = true, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            ScaleSelectionBox = new ComboBox { MinWidth = 100 };
            TransparencyCheckBox = new CheckBox { Content = "Transparent Background" };
            ViewLimitCheckBox = new CheckBox { Content = "Limit to View" };
            ImageSizeLabel = new TextBlock { Text = "Image Size: x x y", VerticalAlignment = VerticalAlignment.Center };

            var fileRow = new DockPanel();
            DockPanel.SetDock(button1, Dock.Right);
            button1.Margin = new Thickness(8, 0, 0, 0);
            fileRow.Children.Add(button1);
            fileRow.Children.Add(fileTextBox);

            var scaleBorder = new Border {
                BorderBrush = Avalonia.Media.Brushes.Gray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 6),
            };
            var scalePanel = new StackPanel { Spacing = 4 };
            scalePanel.Children.Add(new TextBlock { Text = "Scale", FontWeight = Avalonia.Media.FontWeight.SemiBold });
            scalePanel.Children.Add(ScaleSelectionBox);
            scaleBorder.Child = scalePanel;

            var options = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            options.Children.Add(TransparencyCheckBox);
            options.Children.Add(ViewLimitCheckBox);

            var middle = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
            middle.Children.Add(scaleBorder);
            middle.Children.Add(options);

            var bottom = new DockPanel();
            DockPanel.SetDock(ExportButton, Dock.Right);
            bottom.Children.Add(ExportButton);
            bottom.Children.Add(ImageSizeLabel);

            var root = new StackPanel { Margin = new Thickness(12), Spacing = 12 };
            root.Children.Add(fileRow);
            root.Children.Add(middle);
            root.Children.Add(bottom);
            Content = root;

            button1.Click += button1_Click;
            ExportButton.Click += ExportButton_Click;
            ViewLimitCheckBox.IsCheckedChanged += ViewLimitCheckBox_CheckedChanged;
            ScaleSelectionBox.SelectionChanged += ScaleSelectionBox_SelectedIndexChanged;
        }
    }
}
