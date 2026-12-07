using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Foreman.Controls;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Forms;
using Foreman.Models;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AvBitmap = Avalonia.Media.Imaging.Bitmap;
using Brushes = Avalonia.Media.Brushes;

namespace Foreman {
    public partial class SettingsForm : ModalWindow {
        public SettingsFormOptions Options { get; set; }

        /// <summary>Debug aid: index of the main tab (and optionally the enabled-objects sub tab) to show when the form opens.</summary>
        internal static (int main, int sub, bool showUnavailables)? DebugInitialTabs { get; set; }

        private sealed class ObjectList(DataObjectCheckedListBox listBox) {
            public DataObjectCheckedListBox ListBox { get; } = listBox;
            public List<DataObjectListItem> Unfiltered { get; } = [];
            public ObservableCollection<DataObjectListItem> Filtered { get; } = [];
        }

        private readonly ObjectList assemblerList, minerList, powerList, beaconList, moduleList, recipeList, qualityList;
        private readonly ObjectList[] allLists;
        private readonly Dictionary<IRecipe, AvBitmap?> recipeTipCache = [];

        private readonly MainForm mainForm;

        // presets tab
        private readonly TextBlock CurrentPresetLabel = new() { Text = "preset", VerticalAlignment = VerticalAlignment.Center };
        private readonly ListBox PresetListBox = new() { SelectionMode = SelectionMode.Single };
        private readonly ObservableCollection<Preset> presetItems = [];
        private readonly ItemsControl ModSelectionBox = new();
        private readonly TextBlock RecipeDifficultyLabel = new() { Text = "Normal" };
        private readonly TextBlock TechnologyDifficultyLabel = new() { Text = "Normal" };
        private readonly MenuItem SelectPresetMenuItem = new() { Header = "Select Preset" };
        private readonly MenuItem DeletePresetMenuItem = new() { Header = "Delete Preset" };
        private readonly ContextMenu PresetMenuStrip = new();

        // enabled objects tab
        private readonly TextBox FilterTextBox = new();
        private readonly CheckBox ShowUnavailablesFilterCheckBox = new() { Content = "Show Unavailables" };
        private readonly TabControl EnabledObjectsTabControl = new();

        // options tab
        private readonly NumericUpDown QualityStepsInput = IntInput(1, 20, 1);
        private readonly RadioButton LowLodRadioButton = new() { Content = "Low", GroupName = "SettingsLOD" };
        private readonly RadioButton MediumLodRadioButton = new() { Content = "Med", GroupName = "SettingsLOD" };
        private readonly RadioButton HighLodRadioButton = new() { Content = "High", GroupName = "SettingsLOD" };
        private readonly NumericUpDown NodeCountForSimpleViewInput = IntInput(0, 2000, 25);
        private readonly NumericUpDown IconsSizeInput = IntInput(8, 256, 1);
        private readonly CheckBox ArrowsOnLinksCheckBox = new() { Content = "Draw arrows to show direction on link lines (non-dynamic link-width)" };
        private readonly CheckBox HideCompletedNodesCheckBox = new() { Content = "Hide completed nodes (instead of greying them out)" };
        private readonly CheckBox DynamicLWCheckBox = new() { Content = "Dynamic link-width" };
        private readonly CheckBox AbbreviateSciPackCheckBox = new() { Content = "Abbreviate science packs" };
        private readonly CheckBox ShowNodeRecipeCheckBox = new() { Content = "Show recipe tool tip" };
        private readonly CheckBox RoundAssemblerCountCheckBox = new() { Content = "Round building count" };
        private readonly CheckBox RecipeEditPanelPositionLockCheckBox = new() { Content = "Lock recipe editor to top left corner" };
        private readonly CheckBox FlagOUSupplyNodesCheckBox = new() { Content = "Flag over or under supplied nodes" };
        private readonly CheckBox FlagDarkModeCheckBox = new() { Content = "Enable Dark Mode" };
        private readonly CheckBox ErrorArrowsCheckBox = new() { Content = "Display arrows pointing to any node errors" };
        private readonly CheckBox WarningArrowsCheckBox = new() { Content = "Display arrows pointing to any node warnings" };
        private readonly CheckBox DisconnectedArrowsCheckBox = new() { Content = "Display arrows pointing to any node with missing links" };
        private readonly CheckBox OUSuppliedArrowsCheckBox = new() { Content = "Display arrows pointing to any under-supplied or over-producing node" };
        private readonly ComboBox AssemblerSelectorStyleDropDown = new() { MinWidth = 170 };
        private readonly ComboBox ModuleSelectorStyleDropDown = new() { MinWidth = 170 };
        private readonly ComboBox NodeDirectionDropDown = new() { MinWidth = 170, ItemsSource = new[] { "Up (default)", "Down" } };
        private readonly CheckBox SmartNodeDirectionCheckBox = new() { Content = "Smart Direction" };
        private readonly CheckBox SimplePassthroughNodesCheckBox = new() { Content = "Use simple-draw passthrough nodes as default" };
        private readonly CheckBox ShowProductivityBonusOnAllCheckBox = new() { Content = "Enable extra productivity bonus for all entities (instead of only miners)" };
        private readonly CheckBox ShowUnavailablesCheckBox = new() { Content = "Show unavailable items (DEV)" };
        private readonly CheckBox LoadBarrelingCheckBox = new() { Content = "Load barreling & crating recipes (DEV)" };
        private readonly NumericUpDown LowPriorityPowerInput = DecimalInput(1, 6, 0.2m);
        private readonly CheckBox PullConsumerNodesCheckBox = new() { Content = "Maximize output nodes:   Power (10^n):" };
        private readonly NumericUpDown PullConsumerNodesPowerInput = DecimalInput(0, 5, 0.1m);

        private readonly TabControl MainTabControl = new();

        public SettingsForm(SettingsFormOptions options, MainForm mainForm) {
            Options = options;
            this.mainForm = mainForm;

            Title = "Settings";
            Width = 700;
            Height = 900;
            MinWidth = 560;
            MinHeight = 480;
            CanResize = true;

            assemblerList = new ObjectList(new DataObjectCheckedListBox());
            minerList = new ObjectList(new DataObjectCheckedListBox());
            powerList = new ObjectList(new DataObjectCheckedListBox());
            beaconList = new ObjectList(new DataObjectCheckedListBox());
            moduleList = new ObjectList(new DataObjectCheckedListBox());
            recipeList = new ObjectList(new DataObjectCheckedListBox { ToolTipFactory = CreateRecipeToolTip });
            qualityList = new ObjectList(new DataObjectCheckedListBox());
            allLists = [assemblerList, minerList, powerList, beaconList, moduleList, recipeList, qualityList];
            foreach (ObjectList list in allLists) {
                list.ListBox.ItemsSource = list.Filtered;
                list.ListBox.ItemsCheckChanged += ListItems_CheckChanged;
            }

            InitializeComponent();

            CurrentPresetLabel.Text = Options.SelectedPreset?.Name;
            foreach (Preset preset in (Options.Presets ?? []).Skip(1)) //0 is the currently active preset.
                presetItems.Add(preset);
            UpdateCurrentPresetLabelFont();

            //settings

            QualityStepsInput.Value = Clamp(Options.QualitySteps, QualityStepsInput);

            DynamicLWCheckBox.IsChecked = Options.DynamicLinkWidth;
            NodeCountForSimpleViewInput.Value = Clamp(Options.NodeCountForSimpleView, NodeCountForSimpleViewInput);

            IconsSizeInput.Value = Clamp(Options.IconsOnlyIconSize, IconsSizeInput);

            ArrowsOnLinksCheckBox.IsChecked = Options.ArrowsOnLinks;
            SimplePassthroughNodesCheckBox.IsChecked = Options.SimplePassthroughNodes;
            ShowNodeRecipeCheckBox.IsChecked = Options.ShowRecipeToolTip;
            RoundAssemblerCountCheckBox.IsChecked = Options.RoundAssemblerCount;
            AbbreviateSciPackCheckBox.IsChecked = Options.AbbreviateSciPacks;
            RecipeEditPanelPositionLockCheckBox.IsChecked = Options.LockedRecipeEditPanelPosition;
            FlagOUSupplyNodesCheckBox.IsChecked = Options.FlagOUSuppliedNodes;
            FlagDarkModeCheckBox.IsChecked = Options.FlagDarkMode;
            HideCompletedNodesCheckBox.IsChecked = Options.HideCompletedNodes;

            ErrorArrowsCheckBox.IsChecked = Options.ShowErrorArrows;
            WarningArrowsCheckBox.IsChecked = Options.ShowWarningArrows;
            DisconnectedArrowsCheckBox.IsChecked = Options.ShowDisconnectedArrows;
            OUSuppliedArrowsCheckBox.IsChecked = Options.ShowOUSuppliedArrows;

            switch (Options.LevelOfDetail) {
                case ProductionGraphViewer.LOD.Low:
                    LowLodRadioButton.IsChecked = true;
                    break;
                case ProductionGraphViewer.LOD.Medium:
                    MediumLodRadioButton.IsChecked = true;
                    break;
                case ProductionGraphViewer.LOD.High:
                    HighLodRadioButton.IsChecked = true;
                    break;
            }

            NodeDirectionDropDown.SelectedIndex = Options.DefaultNodeDirection switch {
                NodeDirection.Down => 1,
                _ => 0,
            };
            SmartNodeDirectionCheckBox.IsChecked = Options.SmartNodeDirection;

            AssemblerSelectorStyleDropDown.ItemsSource = AssemblerSelector.StyleNames;
            AssemblerSelectorStyleDropDown.SelectedIndex = (int)Options.DefaultAssemblerStyle;
            ModuleSelectorStyleDropDown.ItemsSource = ModuleSelector.StyleNames;
            ModuleSelectorStyleDropDown.SelectedIndex = (int)Options.DefaultModuleStyle;

            ShowProductivityBonusOnAllCheckBox.IsChecked = Options.EnableExtraProductivityForNonMiners;
            ShowUnavailablesCheckBox.IsChecked = Options.DevShowUnavailableItems;
            LoadBarrelingCheckBox.IsChecked = !Options.DevUseRecipeBWFilters;

            LowPriorityPowerInput.Value = Clamp((decimal)Options.SolverLowPriorityPower, LowPriorityPowerInput);
            PullConsumerNodesCheckBox.IsChecked = Options.SolverPullConsumerNodes;
            PullConsumerNodesPowerInput.Value = Clamp((decimal)Options.SolverPullConsumerNodesPower, PullConsumerNodesPowerInput);

            //lists
            LoadUnfilteredLists();
            UpdateModList();

            if (DebugInitialTabs is { } tabs) {
                MainTabControl.SelectedIndex = tabs.main;
                EnabledObjectsTabControl.SelectedIndex = tabs.sub;
                ShowUnavailablesFilterCheckBox.IsChecked = tabs.showUnavailables;
            }
        }

        private static decimal Clamp(decimal value, NumericUpDown input) => Math.Max(input.Minimum, Math.Min(input.Maximum, value));

        private static NumericUpDown IntInput(int min, int max, int increment) => new() {
            Minimum = min, Maximum = max, Increment = increment, FormatString = "0", MinWidth = 150, HorizontalAlignment = HorizontalAlignment.Left,
        };
        private static NumericUpDown DecimalInput(decimal min, decimal max, decimal increment) => new() {
            Minimum = min, Maximum = max, Increment = increment, FormatString = "0.0", MinWidth = 150, HorizontalAlignment = HorizontalAlignment.Left,
        };

        //LAYOUT------------------------------------------------------------------------------------------

        private void InitializeComponent() {
            MainTabControl.Items.Add(new TabItem { Header = "Presets", FontSize = 18, Content = BuildPresetsTab() });
            MainTabControl.Items.Add(new TabItem { Header = "Enabled Objects", FontSize = 18, Content = BuildEnabledObjectsTab() });
            MainTabControl.Items.Add(new TabItem { Header = "Graph Options", FontSize = 18, Content = BuildOptionsTab() });

            var confirmButton = new Button { Content = "Confirm", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = true };
            confirmButton.Click += ConfirmButton_Click;
            var cancelButton = new Button { Content = "Cancel", MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center, IsCancel = true, Margin = new Thickness(6, 0, 0, 0) };
            cancelButton.Click += CancelButton_Click;
            var buttons = new DockPanel { Margin = new Thickness(8, 4, 8, 8) };
            DockPanel.SetDock(cancelButton, Dock.Right);
            buttons.Children.Add(cancelButton);
            buttons.Children.Add(confirmButton);

            var root = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            MainTabControl.Margin = new Thickness(4, 0, 4, 0);
            root.Children.Add(MainTabControl);
            Content = root;
        }

        private static Control GroupBox(string header, Control content, bool fill = false) {
            var headerText = new TextBlock { Text = header, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
            Control body;
            if (fill) {
                var dock = new DockPanel();
                DockPanel.SetDock(headerText, Dock.Top);
                dock.Children.Add(headerText);
                dock.Children.Add(content);
                body = dock;
            } else
                body = new StackPanel { Children = { headerText, content } };
            return new Border {
                BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 6), Margin = new Thickness(0, 0, 0, 6),
                Child = body,
            };
        }

        private static T Cell<T>(T control, int row, int col, int colSpan = 1) where T : Control {
            Grid.SetRow(control, row);
            Grid.SetColumn(control, col);
            Grid.SetColumnSpan(control, colSpan);
            control.Margin = new Thickness(2, 2, 6, 2);
            if (control is TextBlock or CheckBox or RadioButton)
                control.VerticalAlignment = VerticalAlignment.Center;
            return control;
        }

        private static Button WideButton(string text, EventHandler<RoutedEventArgs> click) {
            var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2) };
            b.Click += click;
            return b;
        }

        private Control BuildPresetsTab() {
            // left column: current preset, preset list, import / compare buttons
            var currentLabel = new TextBlock { Text = "Current:", Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            var currentRow = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Margin = new Thickness(0, 0, 0, 4), Children = { currentLabel, CurrentPresetLabel } };
            currentRow.PointerPressed += (s, e) => CurrentPresetLabel_Click();
            ToolTip.SetTip(currentRow, "Click to show the current preset's mods");

            PresetListBox.ItemsSource = presetItems;
            PresetListBox.ItemTemplate = new FuncDataTemplate<Preset>((p, _) => new TextBlock { Text = p?.Name });
            PresetListBox.SelectionChanged += (s, e) => PresetListBox_SelectedValueChanged();
            PresetListBox.DoubleTapped += PresetListBox_DoubleTapped;
            PresetListBox.AddHandler(PointerPressedEvent, PresetListBox_PointerPressed, RoutingStrategies.Tunnel);

            SelectPresetMenuItem.Click += SelectPresetMenuItem_Click;
            DeletePresetMenuItem.Click += DeletePresetMenuItem_Click;
            PresetMenuStrip.Items.Add(SelectPresetMenuItem);
            PresetMenuStrip.Items.Add(DeletePresetMenuItem);
            PresetMenuStrip.Opening += (s, e) => { if (PresetListBox.SelectedItem is null) e.Cancel = true; };
            PresetListBox.ContextMenu = PresetMenuStrip;

            var leftButtons = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            leftButtons.Children.Add(WideButton("Import New Preset From Factorio", async (s, e) => await ImportPresetButton_Click()));
            leftButtons.Children.Add(WideButton("Compare Presets", async (s, e) => await ComparePresetsButton_Click()));

            var left = new DockPanel { Margin = new Thickness(0, 0, 6, 0) };
            DockPanel.SetDock(currentRow, Dock.Top);
            DockPanel.SetDock(leftButtons, Dock.Bottom);
            left.Children.Add(currentRow);
            left.Children.Add(leftButtons);
            left.Children.Add(new Border { BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Child = PresetListBox });

            // right column: mods (read only) and difficulty (read only)
            ModSelectionBox.ItemTemplate = new FuncDataTemplate<string>((m, _) => new TextBlock { Text = m, Margin = new Thickness(2, 1) });
            var modsBox = GroupBox("Mods (read-only):", new ScrollViewer { Content = ModSelectionBox, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }, fill: true);

            var difficultyTable = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            difficultyTable.Children.Add(Cell(new TextBlock { Text = "Recipe:" }, 0, 0));
            difficultyTable.Children.Add(Cell(RecipeDifficultyLabel, 0, 1));
            difficultyTable.Children.Add(Cell(new TextBlock { Text = "Technology:" }, 1, 0));
            difficultyTable.Children.Add(Cell(TechnologyDifficultyLabel, 1, 1));
            var difficultyBox = GroupBox("Difficulty (read-only)", difficultyTable);

            var right = new DockPanel { Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(difficultyBox, Dock.Bottom);
            right.Children.Add(difficultyBox);
            right.Children.Add(modsBox);

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Margin = new Thickness(4, 8, 4, 4) };
            Grid.SetColumn(right, 1);
            grid.Children.Add(left);
            grid.Children.Add(right);
            return grid;
        }

        private Control BuildEnabledObjectsTab() {
            var top = new StackPanel();
            top.Children.Add(WideButton("Load from save", async (s, e) => await LoadEnabledFromSaveButton_Click()));
            top.Children.Add(WideButton("Assign based on science packs", async (s, e) => await SetEnabledFromSciencePacksButton_Click()));
            top.Children.Add(WideButton("Enable All", (s, e) => EnableAllButton_Click()));

            var filterGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), Margin = new Thickness(0, 4, 0, 4) };
            filterGrid.Children.Add(Cell(new TextBlock { Text = "Filter:" }, 0, 0));
            filterGrid.Children.Add(Cell(FilterTextBox, 0, 1));
            filterGrid.Children.Add(Cell(ShowUnavailablesFilterCheckBox, 1, 1));
            FilterTextBox.Watermark = "Search by name";
            FilterTextBox.TextChanged += (s, e) => UpdateFilteredLists();
            ShowUnavailablesFilterCheckBox.IsCheckedChanged += (s, e) => UpdateFilteredLists();
            top.Children.Add(filterGrid);

            void AddPage(string header, ObjectList list) =>
                EnabledObjectsTabControl.Items.Add(new TabItem { Header = header, FontSize = 14, Content = new Border { BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Child = list.ListBox } });
            AddPage("Assemblers", assemblerList);
            AddPage("Miners", minerList);
            AddPage("Power", powerList);
            AddPage("Beacons", beaconList);
            AddPage("Modules", moduleList);
            AddPage("Recipes", recipeList);
            AddPage("Qualities", qualityList);

            var hint = new TextBlock {
                Text = "Ctrl/Shift-click to select several rows; ticking a selected row (or pressing Space) applies to all selected rows.",
                Opacity = 0.7, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
            };

            var dock = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(hint, Dock.Bottom);
            dock.Children.Add(top);
            dock.Children.Add(hint);
            dock.Children.Add(EnabledObjectsTabControl);
            var box = GroupBox("Enabled Objects:", dock, fill: true);
            box.Margin = new Thickness(4, 8, 4, 4);
            return box;
        }

        private Control BuildOptionsTab() {
            var panel = new StackPanel { Margin = new Thickness(4, 8, 12, 4) };

            // Graph Options
            var graphTable = new Grid { ColumnDefinitions = new ColumnDefinitions("260,*"), RowDefinitions = new RowDefinitions("Auto") };
            graphTable.Children.Add(Cell(new TextBlock { Text = "Maximum Quality Steps" }, 0, 0));
            graphTable.Children.Add(Cell(QualityStepsInput, 0, 1));
            panel.Children.Add(GroupBox("Graph Options", graphTable));

            // Node Graphics
            var nodeTable = new Grid { ColumnDefinitions = new ColumnDefinitions("260,Auto,Auto,Auto,*"), RowDefinitions = new RowDefinitions(string.Join(",", Enumerable.Repeat("Auto", 12))) };
            nodeTable.Children.Add(Cell(new TextBlock { Text = "Level of detail:" }, 0, 0));
            nodeTable.Children.Add(Cell(LowLodRadioButton, 0, 1));
            nodeTable.Children.Add(Cell(MediumLodRadioButton, 0, 2));
            nodeTable.Children.Add(Cell(HighLodRadioButton, 0, 3));
            nodeTable.Children.Add(Cell(new TextBlock { Text = "Maximum number of graphical objects:" }, 1, 0));
            nodeTable.Children.Add(Cell(NodeCountForSimpleViewInput, 1, 1, 4));
            nodeTable.Children.Add(Cell(new TextBlock { Text = "Icon Size in icon view:" }, 2, 0));
            nodeTable.Children.Add(Cell(IconsSizeInput, 2, 1, 4));
            nodeTable.Children.Add(Cell(ArrowsOnLinksCheckBox, 3, 0, 5));
            nodeTable.Children.Add(Cell(DynamicLWCheckBox, 4, 0, 5));
            nodeTable.Children.Add(Cell(AbbreviateSciPackCheckBox, 5, 0, 5));
            nodeTable.Children.Add(Cell(ShowNodeRecipeCheckBox, 6, 0, 5));
            nodeTable.Children.Add(Cell(RoundAssemblerCountCheckBox, 7, 0, 5));
            nodeTable.Children.Add(Cell(RecipeEditPanelPositionLockCheckBox, 8, 0, 5));
            nodeTable.Children.Add(Cell(FlagOUSupplyNodesCheckBox, 9, 0, 5));
            nodeTable.Children.Add(Cell(FlagDarkModeCheckBox, 10, 0, 5));
            nodeTable.Children.Add(Cell(HideCompletedNodesCheckBox, 11, 0, 5));
            panel.Children.Add(GroupBox("Node Graphics:", nodeTable));

            // Guide arrows
            panel.Children.Add(GroupBox("Guide-Arrows:", new StackPanel {
                Children = { ErrorArrowsCheckBox, WarningArrowsCheckBox, DisconnectedArrowsCheckBox, OUSuppliedArrowsCheckBox },
            }));

            // Defaults
            var defaultsTable = new Grid { ColumnDefinitions = new ColumnDefinitions("140,Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto") };
            defaultsTable.Children.Add(Cell(new TextBlock { Text = "Assemblers:" }, 0, 0));
            defaultsTable.Children.Add(Cell(AssemblerSelectorStyleDropDown, 0, 1));
            defaultsTable.Children.Add(Cell(new TextBlock { Text = "Modules:" }, 1, 0));
            defaultsTable.Children.Add(Cell(ModuleSelectorStyleDropDown, 1, 1));
            defaultsTable.Children.Add(Cell(new TextBlock { Text = "Node Direction:" }, 2, 0));
            defaultsTable.Children.Add(Cell(NodeDirectionDropDown, 2, 1));
            defaultsTable.Children.Add(Cell(SmartNodeDirectionCheckBox, 2, 2));
            defaultsTable.Children.Add(Cell(SimplePassthroughNodesCheckBox, 3, 0, 3));
            panel.Children.Add(GroupBox("Defaults", defaultsTable));

            // Advanced
            panel.Children.Add(GroupBox("Advanced", new StackPanel {
                Children = { ShowProductivityBonusOnAllCheckBox, ShowUnavailablesCheckBox, LoadBarrelingCheckBox },
            }));

            // Solver
            var solverTable = new Grid { ColumnDefinitions = new ColumnDefinitions("300,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            solverTable.Children.Add(Cell(new TextBlock { Text = "Low priority multiplier   (10^n, 2 default):" }, 0, 0));
            solverTable.Children.Add(Cell(LowPriorityPowerInput, 0, 1));
            solverTable.Children.Add(Cell(PullConsumerNodesCheckBox, 1, 0));
            solverTable.Children.Add(Cell(PullConsumerNodesPowerInput, 1, 1));
            panel.Children.Add(GroupBox("Advanced (Solver options)", solverTable));

            var sv = new ScrollViewer { Content = panel, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
            return sv;
        }

        //MOD LIST------------------------------------------------------------------------------------------

        private void UpdateModList() {
            var selectedPreset = PresetListBox.SelectedItem as Preset ?? Options.SelectedPreset;
            if (selectedPreset is null)
                return;

            PresetInfo presetInfo = PresetProcessor.ReadPresetInfo(selectedPreset);
            List<string> modList = [];
            if (presetInfo.ModList != null) {
                modList = [.. presetInfo.ModList.Select(kvp => kvp.Key + "_" + kvp.Value)];
                modList.Sort();
            }
            ModSelectionBox.ItemsSource = modList;
            RecipeDifficultyLabel.Text = presetInfo.ExpensiveRecipes ? "Expensive" : "Normal";
            TechnologyDifficultyLabel.Text = presetInfo.ExpensiveTechnology ? "Expensive" : "Normal";
        }

        //OBJECT LISTS------------------------------------------------------------------------------------------

        private void LoadUnfilteredLists() {
            var iconIndex = new EnabledObjectsIconIndex();

            LoadUnfilteredList(iconIndex, Options.DCache.Assemblers.Values.Where(a => a.EntityType == EntityType.Assembler), assemblerList);
            LoadUnfilteredList(iconIndex, Options.DCache.Assemblers.Values.Where(a => a.EntityType == EntityType.Miner || a.EntityType == EntityType.OffshorePump), minerList);
            LoadUnfilteredList(iconIndex, Options.DCache.Assemblers.Values.Where(a => a.EntityType == EntityType.Boiler || a.EntityType == EntityType.BurnerGenerator || a.EntityType == EntityType.Generator || a.EntityType == EntityType.Reactor), powerList);
            LoadUnfilteredList(iconIndex, Options.DCache.Beacons.Values, beaconList);
            LoadUnfilteredList(iconIndex, Options.DCache.Modules.Values, moduleList);
            LoadUnfilteredList(iconIndex, Options.DCache.Recipes.Values, recipeList);
            LoadUnfilteredList(iconIndex, Options.DCache.Qualities.Values, qualityList);

            UpdateFilteredLists();
        }

        private void LoadUnfilteredList(EnabledObjectsIconIndex iconIndex, IEnumerable<IDataObjectBase> origin, ObjectList list) {
            var orderedList = origin is IEnumerable<IQuality>
                ? origin.OrderByDescending(a => a.Available).ThenBy(a => a)
                : origin.OrderByDescending(a => a.Available).ThenBy(a => a.FriendlyName);

            foreach (IDataObjectBase dObject in orderedList)
                list.Unfiltered.Add(new DataObjectListItem(dObject, iconIndex.GetImage(dObject.Icon), Options.EnabledObjects.Contains(dObject)));
        }

        private void UpdateFilteredLists() {
            foreach (ObjectList list in allLists)
                UpdateFilteredList(list);
        }

        private void UpdateFilteredList(ObjectList list) {
            string filterString = FilterTextBox.Text ?? string.Empty;
            bool showUnavailables = ShowUnavailablesFilterCheckBox.IsChecked == true;

            var filtered = list.Unfiltered.Where(item =>
                (showUnavailables || item.Available) &&
                (string.IsNullOrEmpty(filterString) || item.Text.Contains(filterString, StringComparison.OrdinalIgnoreCase))).ToList();

            if (filtered.SequenceEqual(list.Filtered))
                return;
            list.ListBox.SelectedItems?.Clear();
            list.Filtered.Clear();
            foreach (DataObjectListItem item in filtered)
                list.Filtered.Add(item);
        }

        private void ListItems_CheckChanged(IReadOnlyList<DataObjectListItem> items) {
            foreach (DataObjectListItem item in items) {
                if (item.IsChecked)
                    Options.EnabledObjects.Add(item.DataObject);
                else
                    Options.EnabledObjects.Remove(item.DataObject);
            }
        }

        private Control? CreateRecipeToolTip(IDataObjectBase dataObject) {
            if (dataObject is not IRecipe recipe)
                return null;
            if (!recipeTipCache.TryGetValue(recipe, out AvBitmap? image)) {
                try {
                    List<IRecipe> recipes = [recipe];
                    System.Drawing.Size size = RecipePainter.GetSize(recipes);
                    var bitmap = new IconBitmap(Math.Max(1, size.Width), Math.Max(1, size.Height));
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                        RecipePainter.Paint(recipes, graphics, new System.Drawing.Point(0, 0));
                    image = IconImages.ToAvalonia(bitmap);
                } catch (Exception ex) {
                    Console.WriteLine("[settings] failed to render recipe tooltip for " + recipe.Name + ": " + ex.Message);
                    image = null;
                }
                recipeTipCache[recipe] = image;
            }
            return image is null
                ? new TextBlock { Text = recipe.FriendlyName }
                : new Image { Source = image, Width = image.PixelSize.Width, Height = image.PixelSize.Height, Stretch = Stretch.None };
        }

        //PRESETS LIST------------------------------------------------------------------------------------------

        private void CurrentPresetLabel_Click() { PresetListBox.SelectedItem = null; }

        private void UpdateCurrentPresetLabelFont() =>
            CurrentPresetLabel.FontWeight = PresetListBox.SelectedItem == null ? FontWeight.Bold : FontWeight.Normal;

        private void PresetListBox_SelectedValueChanged() {
            UpdateModList();
            UpdateCurrentPresetLabelFont();
        }

        private static Preset? PresetFromSource(object? source) =>
            (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext as Preset;

        private void PresetListBox_PointerPressed(object? sender, PointerPressedEventArgs e) {
            if (!e.GetCurrentPoint(PresetListBox).Properties.IsRightButtonPressed)
                return;

            if (PresetFromSource(e.Source) is Preset rclickedPreset) {
                PresetListBox.SelectedItem = rclickedPreset;

                if (rclickedPreset.IsCurrentlySelected) {
                    SelectPresetMenuItem.Header = "Current Preset";
                    SelectPresetMenuItem.IsEnabled = false;
                } else {
                    SelectPresetMenuItem.Header = "Use This Preset";
                    SelectPresetMenuItem.IsEnabled = true;
                }
                if (rclickedPreset.IsDefaultPreset) {
                    DeletePresetMenuItem.Header = "Default Preset";
                    DeletePresetMenuItem.IsEnabled = false;
                } else {
                    DeletePresetMenuItem.Header = "Delete This Preset";
                    DeletePresetMenuItem.IsEnabled = !rclickedPreset.IsCurrentlySelected;
                }
            } else
                PresetListBox.SelectedItem = null; //no item under the cursor -> context menu does not open
        }

        private void PresetListBox_DoubleTapped(object? sender, TappedEventArgs e) {
            if (PresetFromSource(e.Source) is Preset preset) {
                Options.SelectedPreset = preset;
                UpdateSettings();
                DialogResult = DialogResult.OK;
            }
        }

        private void DeletePresetMenuItem_Click(object? sender, RoutedEventArgs e) {
            //NOTE: the WinForms original required IsCurrentlySelected here, which contradicted the menu enabling (delete is only enabled for non-current presets) and made delete a no-op.
            if (PresetListBox.SelectedItem is Preset selectedPreset && !selectedPreset.IsCurrentlySelected && !selectedPreset.IsDefaultPreset) //safety check - should always pass
            {
                if (UserMessages.Show("Are you sure you wish to delete the \"" + selectedPreset.Name + "\" preset? This is irreversible.", "Confirm Delete", MessageBoxButtons.YesNo) == DialogResult.Yes) {
                    string jsonPath = PresetProcessor.GetPresetPath(selectedPreset.Name, ".pjson");
                    string customjsonPath = PresetProcessor.GetPresetPath(selectedPreset.Name, ".json");
                    string iconPath = PresetProcessor.GetPresetPath(selectedPreset.Name, ".dat");

                    try {
                        if (File.Exists(jsonPath))
                            File.Delete(jsonPath);
                        if (File.Exists(customjsonPath))
                            File.Delete(customjsonPath);
                        if (File.Exists(iconPath))
                            File.Delete(iconPath);
                    } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                        UserMessages.Show("Could not delete the preset files: " + ex.Message, "Delete failed");
                        return;
                    }

                    presetItems.Remove(selectedPreset);
                    Options.Presets?.Remove(selectedPreset);
                }
            }
        }

        private void SelectPresetMenuItem_Click(object? sender, RoutedEventArgs e) {
            Options.SelectedPreset = PresetListBox.SelectedItem as Preset;
            UpdateSettings();
            DialogResult = DialogResult.OK;
        }

        //CONFIRM / RELOAD / CANCEL------------------------------------------------------------------------------------------
        private void ConfirmButton_Click(object? sender, RoutedEventArgs e) {
            UpdateSettings();
            DialogResult = DialogResult.OK;
        }

        private void CancelButton_Click(object? sender, RoutedEventArgs e) {
            DialogResult = DialogResult.Cancel;
        }

        private void UpdateSettings() {
            Options.QualitySteps = (uint)(QualityStepsInput.Value ?? QualityStepsInput.Minimum);

            Options.LevelOfDetail = LowLodRadioButton.IsChecked == true ? ProductionGraphViewer.LOD.Low : MediumLodRadioButton.IsChecked == true ? ProductionGraphViewer.LOD.Medium : ProductionGraphViewer.LOD.High;
            Options.NodeCountForSimpleView = (int)(NodeCountForSimpleViewInput.Value ?? NodeCountForSimpleViewInput.Minimum);
            Options.IconsOnlyIconSize = (int)(IconsSizeInput.Value ?? IconsSizeInput.Minimum);

            Options.ArrowsOnLinks = ArrowsOnLinksCheckBox.IsChecked == true;
            Options.SimplePassthroughNodes = SimplePassthroughNodesCheckBox.IsChecked == true;
            Options.DynamicLinkWidth = DynamicLWCheckBox.IsChecked == true;
            Options.AbbreviateSciPacks = AbbreviateSciPackCheckBox.IsChecked == true;
            Options.ShowRecipeToolTip = ShowNodeRecipeCheckBox.IsChecked == true;
            Options.RoundAssemblerCount = RoundAssemblerCountCheckBox.IsChecked == true;
            Options.LockedRecipeEditPanelPosition = RecipeEditPanelPositionLockCheckBox.IsChecked == true;
            Options.FlagOUSuppliedNodes = FlagOUSupplyNodesCheckBox.IsChecked == true;
            Options.HideCompletedNodes = HideCompletedNodesCheckBox.IsChecked == true;

            Options.ShowErrorArrows = ErrorArrowsCheckBox.IsChecked == true;
            Options.ShowWarningArrows = WarningArrowsCheckBox.IsChecked == true;
            Options.ShowDisconnectedArrows = DisconnectedArrowsCheckBox.IsChecked == true;
            Options.ShowOUSuppliedArrows = OUSuppliedArrowsCheckBox.IsChecked == true;

            Options.DefaultAssemblerStyle = (AssemblerSelector.Style)Math.Max(0, AssemblerSelectorStyleDropDown.SelectedIndex);
            Options.DefaultModuleStyle = (ModuleSelector.Style)Math.Max(0, ModuleSelectorStyleDropDown.SelectedIndex);
            Options.DefaultNodeDirection = NodeDirectionDropDown.SelectedIndex == 1 ? NodeDirection.Down : NodeDirection.Up;
            Options.SmartNodeDirection = SmartNodeDirectionCheckBox.IsChecked == true;

            Options.EnableExtraProductivityForNonMiners = ShowProductivityBonusOnAllCheckBox.IsChecked == true;
            Options.DevShowUnavailableItems = ShowUnavailablesCheckBox.IsChecked == true;
            Options.DevUseRecipeBWFilters = LoadBarrelingCheckBox.IsChecked != true;

            Options.SolverLowPriorityPower = (double)(LowPriorityPowerInput.Value ?? LowPriorityPowerInput.Minimum);
            Options.SolverPullConsumerNodes = PullConsumerNodesCheckBox.IsChecked == true;
            Options.SolverPullConsumerNodesPower = (double)(PullConsumerNodesPowerInput.Value ?? PullConsumerNodesPowerInput.Minimum);

            bool darkMode = FlagDarkModeCheckBox.IsChecked == true;
            if (Options.FlagDarkMode != darkMode) {
                Options.FlagDarkMode = darkMode;
                if (Options.FlagDarkMode) {
                    mainForm.SetDarkMode();
                } else {
                    mainForm.SetLightMode();
                }
            }
        }

        //PRESET FORMS (Import / compare)------------------------------------------------------------------------------------------

        private async Task ImportPresetButton_Click() {
            var form = new PresetImportForm();
            DialogResult result = await form.ShowModalAsync(this);

            if (form.ImportStarted)
                GC.Collect(); //we just processed a new preset (either fully or cancelled) - this required the opening of (potentially) alot of zip files and processing of a ton of bitmaps that are now stuck in garbate. In large mod packs like A&B this could clear out 2GB+ of memory.

            if (result == DialogResult.OK && !string.IsNullOrEmpty(form.NewPresetName)) //we have added a new preset
            {
                var newPreset = Options.Presets?.FirstOrDefault(p => string.Equals(p.Name, form.NewPresetName, StringComparison.OrdinalIgnoreCase)); //extra check just in case we were overwriting
                if (newPreset == null) {
                    newPreset = new Preset(form.NewPresetName, false, false);
                    Options.Presets?.Add(newPreset);
                    presetItems.Add(newPreset);
                }

                if (newPreset == Options.Presets?[0]) //we have overwritten the currently active preset. Must force a reload
                {
                    Options.RequireReload = true;
                    UpdateSettings();
                    DialogResult = DialogResult.OK;
                } else if (UserMessages.Show("Preset import complete! Do you wish to switch to the new preset?", "", MessageBoxButtons.YesNo) == DialogResult.Yes) {
                    Options.SelectedPreset = newPreset;
                    UpdateSettings();
                    DialogResult = DialogResult.OK;
                }
            }
        }

        private async Task ComparePresetsButton_Click() {
            if (Options.Presets?.Count < 2) {
                UserMessages.Show("Can not compare presets!\n...you only have 1 preset :/");
                return;
            }

            var form = new PresetComparatorForm();
            await form.ShowModalAsync(this);
        }

        //SET ENABLED STATUS------------------------------------------------------------------------------------------

        private async Task LoadEnabledFromSaveButton_Click() {
            var form = new SaveFileLoadForm(Options.DCache, Options.EnabledObjects);
            DialogResult result = await form.ShowModalAsync(this);

            if (result == DialogResult.OK)
                UpdateEnabledStatus();
            else if (result == DialogResult.Abort)
                UserMessages.Show("Error while reading save file. Try running factorio, opening the save game, saving again, and retrying?");
        }

        private async Task SetEnabledFromSciencePacksButton_Click() {
            var form = new SciencePacksLoadForm(Options.DCache, Options.EnabledObjects);
            DialogResult result = await form.ShowModalAsync(this);

            if (result == DialogResult.OK)
                UpdateEnabledStatus();
        }

        private void EnableAllButton_Click() {
            Options.EnabledObjects.Clear();
            if (Options.DCache.PlayerAssembler is not null)
                Options.EnabledObjects.Add(Options.DCache.PlayerAssembler);

            foreach (IAssembler assembler in Options.DCache.Assemblers.Values.Where(m => m.AssociatedItems.Any(i => i.Available)))
                Options.EnabledObjects.Add(assembler);

            foreach (IBeacon beacon in Options.DCache.Beacons.Values.Where(m => m.AssociatedItems.Any(i => i.Available)))
                Options.EnabledObjects.Add(beacon);

            foreach (IModule module in Options.DCache.Modules.Values.Where(m => m.AssociatedItem.Available))
                Options.EnabledObjects.Add(module);

            foreach (IRecipe recipe in Options.DCache.Recipes.Values.Where(r => r.Available))
                Options.EnabledObjects.Add(recipe);

            foreach (IQuality quality in Options.DCache.Qualities.Values.Where(r => r.Available))
                Options.EnabledObjects.Add(quality);

            UpdateEnabledStatus();
        }

        /// <summary>Refreshes every row's check state from <see cref="SettingsFormOptions.EnabledObjects"/> (bound rows update in place).</summary>
        private void UpdateEnabledStatus() {
            foreach (ObjectList list in allLists)
                foreach (DataObjectListItem item in list.Unfiltered)
                    item.IsChecked = Options.EnabledObjects.Contains(item.DataObject);
            UpdateFilteredLists();
        }

        protected override void OnClosed(EventArgs e) {
            recipeTipCache.Clear(); //bitmaps are cached on the (short-lived) rendered IconBitmaps; dropping the references lets them be collected
            base.OnClosed(e);
        }
    }
}
