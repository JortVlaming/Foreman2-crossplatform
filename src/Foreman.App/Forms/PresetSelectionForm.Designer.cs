using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;

namespace Foreman {
    public partial class PresetSelectionForm {
        private DataGrid PresetSelectionListView = null!;
        private Button CancellingButton = null!;
        private Button ConfirmationButton = null!;

        private void InitializeComponent() {
            Title = "Please select Preset";
            Width = 580;
            Height = 330;
            MinWidth = 420;
            MinHeight = 240;

            var label1 = new TextBlock { Text = "No preset was found to match the saved graph exactly.", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
            var label2 = new TextBlock { Text = "Please select which preset you wish to use based on the given compatibility ratings.", TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 8) };

            PresetSelectionListView = new DataGrid {
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                CanUserSortColumns = false,
                CanUserReorderColumns = false,
                CanUserResizeColumns = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                BorderThickness = new Thickness(1),
                BorderBrush = Avalonia.Media.Brushes.Gray,
            };
            PresetSelectionListView.Columns.Add(new DataGridTextColumn { Header = "Preset", Binding = new Binding(nameof(PresetRow.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            PresetSelectionListView.Columns.Add(new DataGridTextColumn { Header = "Mods (%)", Binding = new Binding(nameof(PresetRow.Mods)), Width = new DataGridLength(105) });
            PresetSelectionListView.Columns.Add(new DataGridTextColumn { Header = "Items (%)", Binding = new Binding(nameof(PresetRow.Items)), Width = new DataGridLength(105) });
            PresetSelectionListView.Columns.Add(new DataGridTextColumn { Header = "Recipes (%)", Binding = new Binding(nameof(PresetRow.Recipes)), Width = new DataGridLength(120) });

            CancellingButton = new Button { Content = "Dont Load", IsCancel = true, MinWidth = 100, HorizontalContentAlignment = HorizontalAlignment.Center };
            ConfirmationButton = new Button { Content = "Load with seleted preset", IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };

            var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 10, 0, 0) };
            Grid.SetColumn(ConfirmationButton, 2);
            buttons.Children.Add(CancellingButton);
            buttons.Children.Add(ConfirmationButton);

            var root = new DockPanel { Margin = new Thickness(10) };
            DockPanel.SetDock(label1, Dock.Top);
            DockPanel.SetDock(label2, Dock.Top);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(label1);
            root.Children.Add(label2);
            root.Children.Add(buttons);
            root.Children.Add(PresetSelectionListView);
            Content = root;

            ConfirmationButton.Click += ConfirmationButton_Click;
            CancellingButton.Click += CancellingButton_Click;
            PresetSelectionListView.DoubleTapped += PresetSelectionListView_MouseDoubleClick;
            PresetSelectionListView.LoadingRow += (_, e) => {
                if (e.Row.DataContext is PresetRow r)
                    ToolTip.SetTip(e.Row, r.ToolTipText);
            };
        }
    }
}
