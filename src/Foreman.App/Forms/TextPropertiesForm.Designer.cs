using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Foreman {
    public partial class TextPropertiesForm {
        private TextBox TextInput = null!;
        private ComboBox FontFamilyCombo = null!;
        private NumericUpDown FontSizeInput = null!;
        private CheckBox BoldCheckBox = null!;
        private CheckBox ItalicCheckBox = null!;
        private TextBlock FontPreviewLabel = null!;
        private RadioButton AlignLeftRadio = null!;
        private RadioButton AlignCenterRadio = null!;
        private RadioButton AlignRightRadio = null!;
        private Button TextColorButton = null!;
        private Button BackColorButton = null!;
        private CheckBox TransparentCheckBox = null!;
        private Button OKButton = null!;
        private Button CancelBtn = null!;

        private void InitializeComponent() {
            Title = "Text Properties";
            Width = 460;
            SizeToContent = SizeToContent.Height;
            CanResize = false;

            TextInput = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 70, MaxHeight = 160 };
            ScrollViewer.SetVerticalScrollBarVisibility(TextInput, Avalonia.Controls.Primitives.ScrollBarVisibility.Auto);

            FontFamilyCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 400 };
            FontSizeInput = new NumericUpDown { Width = 110, Increment = 1, FormatString = "0.#" };
            BoldCheckBox = new CheckBox { Content = "Bold" };
            ItalicCheckBox = new CheckBox { Content = "Italic" };
            FontPreviewLabel = new TextBlock { Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

            AlignLeftRadio = new RadioButton { Content = "Left", GroupName = "TextAlign" };
            AlignCenterRadio = new RadioButton { Content = "Center", GroupName = "TextAlign" };
            AlignRightRadio = new RadioButton { Content = "Right", GroupName = "TextAlign" };

            TextColorButton = new Button { Content = "Choose…", MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
            BackColorButton = new Button { Content = "Choose…", MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
            TransparentCheckBox = new CheckBox { Content = "Transparent background" };

            OKButton = new Button { Content = "OK", IsDefault = false, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            CancelBtn = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };

            var grid = new Grid {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto"),
                ColumnSpacing = 10, RowSpacing = 8,
            };
            int row = 0;
            void AddRow(string label, Control content) {
                var tb = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
                if (content == TextInput) tb.VerticalAlignment = VerticalAlignment.Top;
                Grid.SetRow(tb, row); Grid.SetRow(content, row); Grid.SetColumn(content, 1);
                grid.Children.Add(tb); grid.Children.Add(content);
                row++;
            }

            AddRow("Label Text:", TextInput);
            AddRow("Font:", FontFamilyCombo);
            var styleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            styleRow.Children.Add(FontSizeInput); styleRow.Children.Add(BoldCheckBox); styleRow.Children.Add(ItalicCheckBox);
            AddRow("Size / Style:", styleRow);
            AddRow("", FontPreviewLabel);
            var alignRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            alignRow.Children.Add(AlignLeftRadio); alignRow.Children.Add(AlignCenterRadio); alignRow.Children.Add(AlignRightRadio);
            AddRow("Alignment:", alignRow);
            AddRow("Text Colour:", TextColorButton);
            TextColorButton.HorizontalAlignment = HorizontalAlignment.Left;
            var backRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            backRow.Children.Add(BackColorButton); backRow.Children.Add(TransparentCheckBox);
            AddRow("Background:", backRow);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(OKButton); buttons.Children.Add(CancelBtn);

            var root = new StackPanel { Margin = new Thickness(12) };
            root.Children.Add(grid);
            root.Children.Add(buttons);
            Content = root;

            TextInput.TextChanged += TextInput_TextChanged;
            FontFamilyCombo.SelectionChanged += (_, _) => FontControls_Changed();
            FontSizeInput.ValueChanged += (_, _) => FontControls_Changed();
            BoldCheckBox.IsCheckedChanged += (_, _) => FontControls_Changed();
            ItalicCheckBox.IsCheckedChanged += (_, _) => FontControls_Changed();
            AlignLeftRadio.IsCheckedChanged += AlignRadio_CheckedChanged;
            AlignCenterRadio.IsCheckedChanged += AlignRadio_CheckedChanged;
            AlignRightRadio.IsCheckedChanged += AlignRadio_CheckedChanged;
            TextColorButton.Click += TextColorButton_Click;
            BackColorButton.Click += BackColorButton_Click;
            TransparentCheckBox.IsCheckedChanged += TransparentCheckBox_CheckedChanged;
            OKButton.Click += OKButton_Click;
            CancelBtn.Click += CancelButton_Click;
        }
    }
}
