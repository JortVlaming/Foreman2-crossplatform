using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Foreman {
    public partial class ShapePropertiesForm {
        private ComboBox ShapeTypeCombo = null!;
        private Button FillColorButton = null!;
        private CheckBox NoFillCheckBox = null!;
        private TextBlock FillAlphaLabel = null!;
        private Slider FillAlphaTrack = null!;
        private Button BorderColorButton = null!;
        private NumericUpDown BorderWidthInput = null!;
        private Button OKButton = null!;
        private Button CancelBtn = null!;

        private void InitializeComponent() {
            Title = "Shape Properties";
            Width = 340;
            SizeToContent = SizeToContent.Height;
            CanResize = false;

            ShapeTypeCombo = new ComboBox { ItemsSource = new[] { "Rectangle", "Ellipse" }, HorizontalAlignment = HorizontalAlignment.Stretch };
            FillColorButton = new Button { Content = "Choose…", MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
            NoFillCheckBox = new CheckBox { Content = "No fill" };
            FillAlphaLabel = new TextBlock { Text = "Opacity: 255", VerticalAlignment = VerticalAlignment.Center };
            FillAlphaTrack = new Slider { Minimum = 0, Maximum = 255, Value = 255, SmallChange = 1, LargeChange = 16, IsSnapToTickEnabled = true, TickFrequency = 1 };
            BorderColorButton = new Button { Content = "Choose…", MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            BorderWidthInput = new NumericUpDown { Minimum = 0, Maximum = 20, Value = 2, Increment = 1, FormatString = "0", Width = 120, HorizontalAlignment = HorizontalAlignment.Left };
            OKButton = new Button { Content = "OK", MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            CancelBtn = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };

            var grid = new Grid {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto"),
                ColumnSpacing = 10, RowSpacing = 8,
            };
            int row = 0;
            void AddRow(string label, Control content) {
                var tb = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(tb, row); Grid.SetRow(content, row); Grid.SetColumn(content, 1);
                grid.Children.Add(tb); grid.Children.Add(content);
                row++;
            }
            AddRow("Shape Type:", ShapeTypeCombo);
            var fillRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            fillRow.Children.Add(FillColorButton); fillRow.Children.Add(NoFillCheckBox);
            AddRow("Fill Colour:", fillRow);
            AddRow("", FillAlphaLabel);
            AddRow("", FillAlphaTrack);
            AddRow("Border Colour:", BorderColorButton);

            AddRow("Border Width:", BorderWidthInput);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(OKButton); buttons.Children.Add(CancelBtn);

            var root = new StackPanel { Margin = new Thickness(12) };
            root.Children.Add(grid);
            root.Children.Add(buttons);
            Content = root;

            ShapeTypeCombo.SelectionChanged += ShapeTypeCombo_SelectedIndexChanged;
            FillColorButton.Click += FillColorButton_Click;
            NoFillCheckBox.IsCheckedChanged += NoFillCheckBox_CheckedChanged;
            FillAlphaTrack.ValueChanged += FillAlphaTrack_Scroll;
            BorderColorButton.Click += BorderColorButton_Click;
            BorderWidthInput.ValueChanged += BorderWidthInput_ValueChanged;
            OKButton.Click += OKButton_Click;
            CancelBtn.Click += CancelButton_Click;
        }
    }
}
