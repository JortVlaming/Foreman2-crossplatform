using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace Foreman {
    public partial class GraphSummaryForm {
        private TabControl MainTabControl = null!;
        private TabItem BuildingsTabPage = null!;
        private TabItem IItemsTabPage = null!;
        private TabItem KeyNodesTabPage = null!;

        private DataGrid AssemblerListView = null!;
        private DataGrid MinerListView = null!;
        private DataGrid PowerListView = null!;
        private DataGrid BeaconListView = null!;
        private DataGrid IItemsListView = null!;
        private DataGrid IFluidsListView = null!;
        private DataGrid KeyNodesListView = null!;

        private TextBox BuildingsFilterTextBox = null!;
        private TextBox IItemsFilterTextBox = null!;
        private TextBox KeyNodesFilterTextBox = null!;
        private Button BuildingsExportButton = null!;
        private Button IItemsExportButton = null!;
        private Button keyNodesExportButton = null!;

        private TextBlock BuildingCountLabel = null!;
        private TextBlock BeaconCountLabel = null!;
        private TextBlock PowerConsumptionLabel = null!;
        private TextBlock PowerProductionLabel = null!;
        private TextBlock PowerNetLabel = null!;

        private CheckBox ItemFilterInputCheckBox = null!;
        private CheckBox ItemFilterInputUnlinkedCheckBox = null!;
        private CheckBox ItemFilterOutputCheckBox = null!;
        private CheckBox ItemFilterOutputUnlinkedCheckBox = null!;
        private CheckBox ItemFilterOutputOverproducedCheckBox = null!;
        private CheckBox ItemFilterProductionCheckBox = null!;
        private CheckBox ItemFilterConsumptionCheckBox = null!;

        private CheckBox SupplierNodeFilterCheckBox = null!;
        private CheckBox ConsumerNodeFilterCheckBox = null!;
        private CheckBox PassthroughNodeFilterCheckBox = null!;
        private CheckBox RecipeNodeFilterCheckBox = null!;

        private void InitializeComponent() {
            Title = "Factory summary:";
            Width = 1040;
            Height = 580;
            MinWidth = 600;
            MinHeight = 360;

            // ---------------------------------------------------------------- Buildings tab
            AssemblerListView = CreateTable(("#", 90), ("Name", 280), ("Power (Assembler)", 160), ("Power (Beacons)", 160));
            MinerListView = CreateTable(("#", 90), ("Name", 280), ("Power (Extractor)", 160), ("Power (Beacons)", 160));
            PowerListView = CreateTable(("#", 90), ("Name", 280), ("Power Generated", 160), ("Power Consumed", 160));
            BeaconListView = CreateTable(("#", 90), ("Name", 280), ("Power (Beacon)", 160));

            var buildingsTabControl = new TabControl {
                ItemsSource = new[] {
                    Tab("Assemblers", AssemblerListView, 15),
                    Tab("Miners", MinerListView, 15),
                    Tab("Power", PowerListView, 15),
                    Tab("Beacons", BeaconListView, 15),
                },
            };

            BuildingCountLabel = new TextBlock { Text = "#Buildings: " };
            BeaconCountLabel = new TextBlock { Text = "#Beacons: " };
            PowerConsumptionLabel = new TextBlock { Text = "Power Consumption: " };
            PowerProductionLabel = new TextBlock { Text = "Power Production: " };
            PowerNetLabel = new TextBlock { Text = "Net Power: ", IsVisible = false };
            var totals = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            foreach (var l in new[] { BuildingCountLabel, BeaconCountLabel, PowerConsumptionLabel, PowerProductionLabel, PowerNetLabel }) {
                l.Margin = new Thickness(0, 0, 24, 0);
                l.FontWeight = FontWeight.SemiBold;
                totals.Children.Add(l);
            }

            BuildingsFilterTextBox = new TextBox();
            BuildingsExportButton = new Button { Content = "Export CSV" };
            var buildingsPanel = new DockPanel { Margin = new Thickness(6) };
            AddDockTop(buildingsPanel, totals);
            AddDockTop(buildingsPanel, FilterRow(BuildingsFilterTextBox, BuildingsExportButton));
            buildingsPanel.Children.Add(buildingsTabControl);
            BuildingsTabPage = Tab("Buildings", buildingsPanel, 18);

            // ---------------------------------------------------------------- Items / fluids tab
            (string, double)[] itemCols = [("In", 85), ("In (x link)", 85), ("Out", 85), ("Out (x link)", 90), ("Overprod.", 85), ("Produced", 85), ("Consumed", 85)];
            IItemsListView = CreateTable([("Item", 220), .. itemCols]);
            IFluidsListView = CreateTable([("Fluid", 220), .. itemCols]);
            var itemsTabControl = new TabControl {
                ItemsSource = new[] {
                    Tab("Items", IItemsListView, 15),
                    Tab("Fluids", IFluidsListView, 15),
                },
            };

            ItemFilterInputCheckBox = new CheckBox { Content = "Input", IsChecked = true };
            ItemFilterInputUnlinkedCheckBox = new CheckBox { Content = "Input (unlinked)", IsChecked = true };
            ItemFilterOutputCheckBox = new CheckBox { Content = "Output", IsChecked = true };
            ItemFilterOutputUnlinkedCheckBox = new CheckBox { Content = "Output (unlinked)", IsChecked = true };
            ItemFilterOutputOverproducedCheckBox = new CheckBox { Content = "Output (overproduced)", IsChecked = true };
            ItemFilterProductionCheckBox = new CheckBox { Content = "Production", IsChecked = true };
            ItemFilterConsumptionCheckBox = new CheckBox { Content = "Consumption", IsChecked = true };
            var itemChecks = CheckRow(ItemFilterInputCheckBox, ItemFilterInputUnlinkedCheckBox, ItemFilterOutputCheckBox, ItemFilterOutputUnlinkedCheckBox,
                ItemFilterOutputOverproducedCheckBox, ItemFilterProductionCheckBox, ItemFilterConsumptionCheckBox);

            IItemsFilterTextBox = new TextBox();
            IItemsExportButton = new Button { Content = "Export CSV" };
            var itemsPanel = new DockPanel { Margin = new Thickness(6) };
            AddDockTop(itemsPanel, FilterRow(IItemsFilterTextBox, IItemsExportButton));
            AddDockTop(itemsPanel, itemChecks);
            itemsPanel.Children.Add(itemsTabControl);
            IItemsTabPage = Tab("Items/Fluids", itemsPanel, 18);

            // ---------------------------------------------------------------- Key nodes tab
            KeyNodesListView = CreateTable(("Node Type", 140), ("Node Details", 240), ("Node Title", 220), ("Throughput", 100), ("Factories", 100));
            SupplierNodeFilterCheckBox = new CheckBox { Content = "Supplier Nodes", IsChecked = true };
            ConsumerNodeFilterCheckBox = new CheckBox { Content = "Consumer Nodes", IsChecked = true };
            PassthroughNodeFilterCheckBox = new CheckBox { Content = "Passthrough Nodes", IsChecked = true };
            RecipeNodeFilterCheckBox = new CheckBox { Content = "Recipe Nodes", IsChecked = true };
            KeyNodesFilterTextBox = new TextBox();
            keyNodesExportButton = new Button { Content = "Export CSV" };
            var keyPanel = new DockPanel { Margin = new Thickness(6) };
            AddDockTop(keyPanel, FilterRow(KeyNodesFilterTextBox, keyNodesExportButton));
            AddDockTop(keyPanel, CheckRow(SupplierNodeFilterCheckBox, ConsumerNodeFilterCheckBox, PassthroughNodeFilterCheckBox, RecipeNodeFilterCheckBox));
            keyPanel.Children.Add(KeyNodesListView);
            KeyNodesTabPage = Tab("Key Nodes", keyPanel, 18);

            MainTabControl = new TabControl {
                Margin = new Thickness(4),
                ItemsSource = new[] { BuildingsTabPage, IItemsTabPage, KeyNodesTabPage },
            };
            Content = MainTabControl;

            // ---------------------------------------------------------------- events
            BuildingsFilterTextBox.TextChanged += (_, _) => BuildingsFilterTextBox_TextChanged();
            IItemsFilterTextBox.TextChanged += (_, _) => IItemsFilterTextBox_TextChanged();
            KeyNodesFilterTextBox.TextChanged += (_, _) => KeyNodesFilterTextBox_TextChanged();
            foreach (var cb in new[] { ItemFilterInputCheckBox, ItemFilterInputUnlinkedCheckBox, ItemFilterOutputCheckBox, ItemFilterOutputUnlinkedCheckBox, ItemFilterOutputOverproducedCheckBox, ItemFilterProductionCheckBox, ItemFilterConsumptionCheckBox })
                cb.IsCheckedChanged += (_, _) => ItemFilterCheckBox_CheckedChanged();
            foreach (var cb in new[] { SupplierNodeFilterCheckBox, ConsumerNodeFilterCheckBox, PassthroughNodeFilterCheckBox, RecipeNodeFilterCheckBox })
                cb.IsCheckedChanged += (_, _) => KeyNodesFilterCheckBox_CheckedChanged();

            BuildingsExportButton.Click += (_, _) => BuildingsExportButton_Click();
            IItemsExportButton.Click += (_, _) => IItemsExportButton_Click();
            keyNodesExportButton.Click += (_, _) => KeyNodesExportButton_Click();

            AssemblerListView.Sorting += (_, e) => { e.Handled = true; AssemblerListView_ColumnClick(ColumnIndex(AssemblerListView, e.Column)); };
            MinerListView.Sorting += (_, e) => { e.Handled = true; MinerListView_ColumnClick(ColumnIndex(MinerListView, e.Column)); };
            PowerListView.Sorting += (_, e) => { e.Handled = true; PowerListView_ColumnClick(ColumnIndex(PowerListView, e.Column)); };
            BeaconListView.Sorting += (_, e) => { e.Handled = true; BeaconListView_ColumnClick(ColumnIndex(BeaconListView, e.Column)); };
            IItemsListView.Sorting += (_, e) => { e.Handled = true; IItemsListView_ColumnClick(ColumnIndex(IItemsListView, e.Column)); };
            IFluidsListView.Sorting += (_, e) => { e.Handled = true; IFluidsListView_ColumnClick(ColumnIndex(IFluidsListView, e.Column)); };
            KeyNodesListView.Sorting += (_, e) => { e.Handled = true; KeyNodesListView_ColumnClick(ColumnIndex(KeyNodesListView, e.Column)); };
        }

        /// <summary>Tab with a compact header (Fluent's default tab header font is very large).</summary>
        private static TabItem Tab(string header, Control content, double fontSize) => new() {
            Header = new TextBlock { Text = header, FontSize = fontSize },
            MinHeight = fontSize * 2.2,
            Padding = new Thickness(10, 0),
            Content = content,
        };

        private static int ColumnIndex(DataGrid grid, DataGridColumn column) => grid.Columns.IndexOf(column);

        private static void AddDockTop(DockPanel panel, Control child) {
            DockPanel.SetDock(child, Dock.Top);
            panel.Children.Add(child);
        }

        private static Control FilterRow(TextBox filter, Button export) {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var label = new TextBlock { Text = "Filter:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            export.Margin = new Thickness(8, 0, 0, 0);
            export.MinWidth = 100;
            export.HorizontalContentAlignment = HorizontalAlignment.Center;
            DockPanel.SetDock(label, Dock.Left);
            DockPanel.SetDock(export, Dock.Right);
            row.Children.Add(label);
            row.Children.Add(export);
            row.Children.Add(filter);
            return row;
        }

        private static Control CheckRow(params CheckBox[] boxes) {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            foreach (var b in boxes) {
                b.Margin = new Thickness(0, 0, 16, 0);
                row.Children.Add(b);
            }
            return row;
        }

        /// <summary>
        /// Read-only table replacing a WinForms details ListView: first column shows the row icon + text,
        /// the rest are plain text. Rows are <see cref="SummaryRow"/>; cells are bound to C0..C7.
        /// Clicking a header raises <see cref="DataGrid.Sorting"/>, which the form handles with the original sort logic.
        /// </summary>
        private DataGrid CreateTable(params (string Header, double Width)[] columns) {
            var grid = new DataGrid {
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Extended,
                CanUserSortColumns = true,
                CanUserReorderColumns = false,
                CanUserResizeColumns = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.All,
                HorizontalGridLinesBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
                VerticalGridLinesBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
                BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Gray,
                RowHeight = 34,
            };
            for (int i = 0; i < columns.Length; i++) {
                string member = "C" + i;
                bool first = i == 0;
                bool numeric = !first && !(columns[i].Header is "Name" or "Node Details" or "Node Title");
                grid.Columns.Add(new DataGridTemplateColumn {
                    Header = columns[i].Header,
                    Width = new DataGridLength(columns[i].Width),
                    SortMemberPath = member,
                    CanUserSort = true,
                    CellTemplate = new FuncDataTemplate<SummaryRow>((_, _) => {
                        var text = new TextBlock {
                            [!TextBlock.TextProperty] = new Binding(member),
                            VerticalAlignment = VerticalAlignment.Center,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                            HorizontalAlignment = numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                            Margin = new Thickness(6, 0),
                        };
                        if (!first)
                            return text;
                        var image = new Image {
                            [!Image.SourceProperty] = new Binding(nameof(SummaryRow.IconImage)),
                            Width = 28, Height = 28, Margin = new Thickness(4, 0, 0, 0),
                            VerticalAlignment = VerticalAlignment.Center,
                        };
                        var panel = new StackPanel { Orientation = Orientation.Horizontal };
                        panel.Children.Add(image);
                        panel.Children.Add(text);
                        return panel;
                    }, supportsRecycling: true),
                });
            }
            grid.LoadingRow += (_, e) => {
                if (e.Row.DataContext is SummaryRow row)
                    e.Row.Background = row.BackColor;
            };
            return grid;
        }
    }
}
