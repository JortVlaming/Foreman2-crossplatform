using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Foreman {
    /// <summary>
    /// Compares two presets: mods, items, recipes, assemblers, miners, power, beacons and modules.
    /// The WinForms version used two scroll/selection-synchronised list views for the shared objects; here the shared
    /// objects are shown as one list of (left | right) rows, which keeps both sides aligned by construction.
    /// </summary>
    public class PresetComparatorForm : ModalWindow {
        /// <summary>One displayed row. Exclusive lists only use the Left side.</summary>
        private sealed class CompareRow {
            public object? Left { get; init; }
            public object? Right { get; init; }
            public string LeftText { get; init; } = "";
            public string RightText { get; init; } = "";
            public string Name { get; init; } = ""; //internal name (lower case) used for filtering
            public IconBitmap? LeftIcon { get; init; }
            public IconBitmap? RightIcon { get; init; }
            public bool LeftAvailable { get; init; } = true;
            public bool RightAvailable { get; init; } = true;
            public Color BackColor { get; set; } = EqualBGColor;
        }

        private bool Comparing; //true means we loaded the presets and are displaying the comparison (preset switching disabled), false means we are selecting presets
        private DataCache? LeftCache;
        private DataCache? RightCache;

        //all of these are of array size 4 (representing the 4 lists) : Left Only (from LeftCache), Left (from LeftCache), Right(from RightCache), Right Only (from RightCache)
        //Left and Right ([1] and [2]) have the exact same length.
        private List<object>[] unfilteredSelectedTabObjects;
        private readonly List<CompareRow>[] unfilteredSelectedTabRows; //[0] left only, [1] both, [2] right only

        private readonly List<object>[] unfilteredModTabObjects; //strings
        private readonly List<object>[] unfilteredItemTabObjects; //Items
        private readonly List<object>[] unfilteredRecipeTabObjects; //Recipes
        private readonly List<object>[] unfilteredAssemblerTabObjects; //Assemblers
        private readonly List<object>[] unfilteredMinerTabObjects; //Assemblers (miners)
        private readonly List<object>[] unfilteredPowerTabObjects; //Assemblers (power generation)
        private readonly List<object>[] unfilteredBeaconTabObjects; //Beacons
        private readonly List<object>[] unfilteredModuleTabObjects; //Modules
        private readonly List<object>[][] tabSet; //just a helper array to set unfilteredSelectedTabObjects to the correct value without having to if/switch

        private static readonly Color EqualBGColor = Colors.White;
        private static readonly Color CloseEnoughBGColor = Colors.Khaki;
        private static readonly Color DifferentGBColor = Colors.Pink;
        private static readonly Color AvailableTextColor = Colors.Black;
        private static readonly Color UnavailableTextColor = Colors.DarkRed;

        private readonly List<Preset> presets = [];

        private readonly ComboBox LeftPresetSelectionBox;
        private readonly ComboBox RightPresetSelectionBox;
        private readonly Button ProcessPresetsButton;
        private readonly Control PresetSelectionGroup;
        private readonly Avalonia.Controls.Primitives.TabStrip ComparisonTabControl;
        private readonly ListBox LeftOnlyListView;
        private readonly ListBox BothListView;
        private readonly ListBox RightOnlyListView;
        private readonly TextBox FilterTextBox;
        private readonly CheckBox HideEqualObjectsCheckBox;
        private readonly CheckBox HideSimilarObjectsCheckBox;
        private readonly CheckBox ShowUnavailableCheckBox;
        private readonly TextBlock LeftHeader;
        private readonly TextBlock RightHeader;

        public PresetComparatorForm() {
            Comparing = false;
            Title = "Preset Comparer";
            Width = 1000;
            Height = 700;
            MinWidth = 760;
            MinHeight = 480;

            //preset selection
            LeftPresetSelectionBox = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            RightPresetSelectionBox = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
            LeftPresetSelectionBox.SelectionChanged += (s, e) => PresetSelectionBox_SelectedValueChanged();
            RightPresetSelectionBox.SelectionChanged += (s, e) => PresetSelectionBox_SelectedValueChanged();
            var vs = new TextBlock { Text = "<-- vs -->", VerticalAlignment = VerticalAlignment.Center };
            var selGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 10 };
            Grid.SetColumn(vs, 1);
            Grid.SetColumn(RightPresetSelectionBox, 2);
            selGrid.Children.Add(LeftPresetSelectionBox);
            selGrid.Children.Add(vs);
            selGrid.Children.Add(RightPresetSelectionBox);
            PresetSelectionGroup = PresetFormHelpers.Group("Preset Selection", selGrid);

            ProcessPresetsButton = new Button { Content = "Read Presets And Compare", MinWidth = 220, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
            ProcessPresetsButton.Click += ProcessPresetsButton_Click;
            var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
            Grid.SetColumn(ProcessPresetsButton, 1);
            top.Children.Add(PresetSelectionGroup);
            top.Children.Add(ProcessPresetsButton);

            //tabs
            ComparisonTabControl = new Avalonia.Controls.Primitives.TabStrip {
                ItemsSource = new[] { "Mods", "Items", "Recipes", "Assemblers", "Miners", "Power", "Beacons", "Modules" },
                SelectedIndex = 0,
            };
            ComparisonTabControl.Resources["TabItemHeaderFontSize"] = 16.0; //Fluent default (24) is huge for 8 tabs
            ComparisonTabControl.Resources["TabItemMinHeight"] = 34.0;
            ComparisonTabControl.SelectionChanged += (s, e) => { if (unfilteredSelectedTabRows is not null) { UpdateUnfilteredLVIs(); UpdateFilteredLists(); } };

            //lists
            LeftOnlyListView = CreateList(pair: false);
            BothListView = CreateList(pair: true);
            RightOnlyListView = CreateList(pair: false);

            HideEqualObjectsCheckBox = new CheckBox { Content = "Hide Equal", IsChecked = true };
            HideSimilarObjectsCheckBox = new CheckBox { Content = "Hide Similar" };
            HideEqualObjectsCheckBox.IsCheckedChanged += (s, e) => UpdateFilteredLists();
            HideSimilarObjectsCheckBox.IsCheckedChanged += (s, e) => UpdateFilteredLists();

            LeftHeader = new TextBlock { Text = "Left", FontStyle = Avalonia.Media.FontStyle.Italic, Opacity = 0.8, TextTrimming = TextTrimming.CharacterEllipsis };
            RightHeader = new TextBlock { Text = "Right", FontStyle = Avalonia.Media.FontStyle.Italic, Opacity = 0.8, TextTrimming = TextTrimming.CharacterEllipsis };
            var bothHeaderRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            Grid.SetColumn(RightHeader, 1);
            bothHeaderRow.Children.Add(LeftHeader);
            bothHeaderRow.Children.Add(RightHeader);
            var bothTitle = new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 14,
                Children = { new TextBlock { Text = "Both Presets:", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, HideEqualObjectsCheckBox, HideSimilarObjectsCheckBox },
            };

            var lists = new Grid { ColumnDefinitions = new ColumnDefinitions("*,2*,*"), RowDefinitions = new RowDefinitions("Auto,Auto,*"), ColumnSpacing = 8 };
            AddCell(lists, new TextBlock { Text = "Left Preset Exclusive:", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Bottom }, 0, 0);
            AddCell(lists, bothTitle, 0, 1);
            AddCell(lists, new TextBlock { Text = "Right Preset Exclusive:", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Bottom }, 0, 2);
            AddCell(lists, bothHeaderRow, 1, 1);
            AddCell(lists, Framed(LeftOnlyListView), 2, 0);
            AddCell(lists, Framed(BothListView), 2, 1);
            AddCell(lists, Framed(RightOnlyListView), 2, 2);

            //filter + close
            FilterTextBox = new TextBox { Width = 260, Watermark = "name filter" };
            FilterTextBox.TextChanged += (s, e) => UpdateFilteredLists();
            ShowUnavailableCheckBox = new CheckBox { Content = "Show Unavailables" };
            ShowUnavailableCheckBox.IsCheckedChanged += (s, e) => UpdateFilteredLists();
            var closeButton = new Button { Content = "Close", MinWidth = 90, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
            closeButton.Click += (s, e) => DialogResult = DialogResult.Cancel;
            var bottom = new DockPanel { LastChildFill = false };
            DockPanel.SetDock(closeButton, Dock.Right);
            bottom.Children.Add(new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 10,
                Children = { new TextBlock { Text = "Filter:", VerticalAlignment = VerticalAlignment.Center }, FilterTextBox, ShowUnavailableCheckBox },
            });
            bottom.Children.Add(closeButton);

            var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), RowSpacing = 8, Margin = new Thickness(12) };
            AddCell(root, top, 0, 0);
            AddCell(root, ComparisonTabControl, 1, 0);
            AddCell(root, lists, 2, 0);
            AddCell(root, bottom, 3, 0);
            Content = root;

            unfilteredModTabObjects = [[], [], [], []];
            unfilteredItemTabObjects = [[], [], [], []];
            unfilteredRecipeTabObjects = [[], [], [], []];
            unfilteredAssemblerTabObjects = [[], [], [], []];
            unfilteredMinerTabObjects = [[], [], [], []];
            unfilteredPowerTabObjects = [[], [], [], []];
            unfilteredBeaconTabObjects = [[], [], [], []];
            unfilteredModuleTabObjects = [[], [], [], []];

            tabSet = [
                unfilteredModTabObjects,
                unfilteredItemTabObjects,
                unfilteredRecipeTabObjects,
                unfilteredAssemblerTabObjects,
                unfilteredMinerTabObjects,
                unfilteredPowerTabObjects,
                unfilteredBeaconTabObjects,
                unfilteredModuleTabObjects
            ];

            unfilteredSelectedTabObjects = tabSet[0];
            unfilteredSelectedTabRows = [[], [], []];

            LoadPresetOptions();
            Closed += PresetComparatorForm_FormClosed;
        }

        private static void AddCell(Grid grid, Control c, int row, int col) {
            Grid.SetRow(c, row);
            Grid.SetColumn(c, col);
            grid.Children.Add(c);
        }

        private static Border Framed(Control c) => new() {
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 0x80, 0x80, 0x80)),
            BorderThickness = new Thickness(1),
            Background = Avalonia.Media.Brushes.White,
            Child = c,
        };

        private static ListBox CreateList(bool pair) {
            var list = new ListBox {
                SelectionMode = SelectionMode.Single,
                Background = Avalonia.Media.Brushes.White,
                ItemTemplate = new FuncDataTemplate<CompareRow>((row, _) => row is null ? new TextBlock() : BuildRowControl(row, pair)),
            };
            //compact rows with per-row background colours
            list.Styles.Add(new Avalonia.Styling.Style(x => x.OfType<ListBoxItem>()) {
                Setters = {
                    new Avalonia.Styling.Setter(ListBoxItem.PaddingProperty, new Thickness(0)),
                    new Avalonia.Styling.Setter(ListBoxItem.MinHeightProperty, 0.0),
                    new Avalonia.Styling.Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
                },
            });
            return list;
        }

        private static Control BuildCell(string text, IconBitmap? icon, bool available, bool hasIcons) {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(2, 1) };
            if (hasIcons)
                panel.Children.Add(new Image { Source = IconImages.ToAvalonia(icon ?? DataCache.UnknownIcon), Width = 24, Height = 24 });
            panel.Children.Add(new TextBlock {
                Text = text,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(available ? AvailableTextColor : UnavailableTextColor),
                FontStyle = available ? Avalonia.Media.FontStyle.Normal : Avalonia.Media.FontStyle.Italic,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            return panel;
        }

        private static Control BuildRowControl(CompareRow row, bool pair) {
            bool hasIcons = row.Left is IDataObjectBase;
            Control content;
            if (pair) {
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                var l = BuildCell(row.LeftText, row.LeftIcon, row.LeftAvailable, hasIcons);
                var r = BuildCell(row.RightText, row.RightIcon, row.RightAvailable, hasIcons);
                Grid.SetColumn(r, 1);
                grid.Children.Add(l);
                grid.Children.Add(r);
                content = grid;
            } else {
                content = BuildCell(row.LeftText, row.LeftIcon, row.LeftAvailable, hasIcons);
            }
            var border = new Border { Background = new SolidColorBrush(row.BackColor), Child = content };
            string? tip = BuildToolTip(row, pair);
            if (tip is not null) {
                ToolTip.SetTip(border, new TextBlock { Text = tip, FontFamily = new Avalonia.Media.FontFamily("monospace"), FontSize = 12 });
                ToolTip.SetShowDelay(border, 200);
            }
            return border;
        }

        private void LoadPresetOptions() {
            var existingPresetFiles = new List<string>();
            string presetDir = Path.Combine(AppPaths.StartupPath, "Presets");
            if (Directory.Exists(presetDir))
                foreach (string presetFile in Directory.GetFiles(presetDir, "*.pjson"))
                    if (File.Exists(Path.ChangeExtension(presetFile, "dat")))
                        existingPresetFiles.Add(Path.GetFileNameWithoutExtension(presetFile));
            existingPresetFiles.Sort(StringComparer.Ordinal);
            foreach (string presetFile in existingPresetFiles)
                presets.Add(new Preset(presetFile, false, false)); //we dont care about default or selected states here.

            if (existingPresetFiles.Count < 2) {
                Opened += (s, e) => {
                    UserMessages.Show("At least two presets are required to compare presets.");
                    Close();
                };
                return;
            }

            LeftPresetSelectionBox.ItemsSource = existingPresetFiles.ToList();
            RightPresetSelectionBox.ItemsSource = existingPresetFiles.ToList();
            LeftPresetSelectionBox.SelectedIndex = 0;
            RightPresetSelectionBox.SelectedIndex = 1;
        }

        private void ClearAllLists() {
            LeftOnlyListView.ItemsSource = null;
            BothListView.ItemsSource = null;
            RightOnlyListView.ItemsSource = null;

            for (int i = 0; i < 4; i++) {
                unfilteredModTabObjects[i].Clear();
                unfilteredItemTabObjects[i].Clear();
                unfilteredRecipeTabObjects[i].Clear();
                unfilteredAssemblerTabObjects[i].Clear();
                unfilteredMinerTabObjects[i].Clear();
                unfilteredPowerTabObjects[i].Clear();
                unfilteredBeaconTabObjects[i].Clear();
                unfilteredModuleTabObjects[i].Clear();
            }
            for (int i = 0; i < 3; i++)
                unfilteredSelectedTabRows[i].Clear();
        }

        private async System.Threading.Tasks.Task ComparePresets() {
            //helpful inner function to process items, recipes, assemblers, miners, and modules (so... everything but mods)
            static void ProcessObject<T>(IReadOnlyDictionary<string, T>? leftCacheDictionary, IReadOnlyDictionary<string, T>? rightCacheDictionary, List<object>[]? outputLists) where T : IDataObjectBase {
                if (leftCacheDictionary is null || rightCacheDictionary is null || outputLists is null)
                    return;
                var tempCenterSet = new List<Tuple<T, T>>();
                foreach (var kvp in leftCacheDictionary.OrderByDescending(k => ((IDataObjectBase)k.Value).Available).ThenBy(k => k.Key, StringComparer.Ordinal)) {
                    if (!rightCacheDictionary.ContainsKey(kvp.Key))
                        outputLists[0].Add(kvp.Value);
                    else
                        tempCenterSet.Add(new Tuple<T, T>(kvp.Value, rightCacheDictionary[kvp.Key]));
                }
                foreach (var kvp in rightCacheDictionary.OrderByDescending(k => ((IDataObjectBase)k.Value).Available).ThenBy(k => k.Key, StringComparer.Ordinal)) {
                    if (!leftCacheDictionary.ContainsKey(kvp.Key))
                        outputLists[3].Add(kvp.Value);
                }

                //sort the combined center lists together (since they must align)
                tempCenterSet.Sort(delegate (Tuple<T, T> a, Tuple<T, T> b) {
                    int availableDiff = (a.Item1.Available || a.Item2.Available).CompareTo((b.Item1.Available || b.Item2.Available));
                    return availableDiff != 0 ? -availableDiff : string.Compare(a.Item1.Name, b.Item1.Name, StringComparison.Ordinal);
                });
                foreach (Tuple<T, T> pair in tempCenterSet) {
                    outputLists[1].Add(pair.Item1);
                    outputLists[2].Add(pair.Item2);
                }
            }

            if (LeftPresetSelectionBox.SelectedIndex < 0 || RightPresetSelectionBox.SelectedIndex < 0)
                return;
            Preset leftPreset = presets[LeftPresetSelectionBox.SelectedIndex];
            Preset rightPreset = presets[RightPresetSelectionBox.SelectedIndex];

            //step 1: load in left and right caches
            var leftForm = new DataLoadForm(leftPreset);
            await leftForm.ShowModalAsync(this); //LOAD FACTORIO DATA for left preset
            LeftCache = leftForm.GetDataCache();
            var rightForm = new DataLoadForm(rightPreset);
            await rightForm.ShowModalAsync(this); //LOAD FACTORIO DATA for right preset
            RightCache = rightForm.GetDataCache();

            LeftHeader.Text = leftPreset.Name;
            RightHeader.Text = rightPreset.Name;

            //step 2: fill in the unfiltered tab lists

            //2.1: mods
            foreach (var kvp in LeftCache?.IncludedMods.AsEnumerable() ?? []) {
                if (RightCache?.IncludedMods.ContainsKey(kvp.Key) is true)
                    unfilteredModTabObjects[1].Add(kvp.Key + "_" + kvp.Value);
                else
                    unfilteredModTabObjects[0].Add(kvp.Key + "_" + kvp.Value);
            }
            foreach (var kvp in RightCache?.IncludedMods.AsEnumerable() ?? []) {
                if (LeftCache?.IncludedMods.ContainsKey(kvp.Key) is true)
                    unfilteredModTabObjects[2].Add(kvp.Key + "_" + kvp.Value);
                else
                    unfilteredModTabObjects[3].Add(kvp.Key + "_" + kvp.Value);
            }
            for (int i = 0; i < 4; i++)
                unfilteredModTabObjects[i].Sort(delegate (object a, object b) { return string.Compare((string)a, (string)b, StringComparison.Ordinal); });

            //2.2: items, recipes, assemblers, miners, and modules
            ProcessObject(LeftCache?.Items, RightCache?.Items, unfilteredItemTabObjects);
            ProcessObject(LeftCache?.Recipes, RightCache?.Recipes, unfilteredRecipeTabObjects);
            ProcessObject(LeftCache?.Assemblers.Values.Where(a => a.EntityType == EntityType.Assembler).ToDictionary(a => a.Name), RightCache?.Assemblers.Values.Where(a => a.EntityType == EntityType.Assembler).ToDictionary(a => a.Name), unfilteredAssemblerTabObjects);
            ProcessObject(LeftCache?.Assemblers.Values.Where(a => a.EntityType == EntityType.Miner || a.EntityType == EntityType.OffshorePump).ToDictionary(a => a.Name), RightCache?.Assemblers.Values.Where(a => a.EntityType == EntityType.Miner || a.EntityType == EntityType.OffshorePump).ToDictionary(a => a.Name), unfilteredMinerTabObjects);
            ProcessObject(LeftCache?.Assemblers.Values.Where(a => a.EntityType == EntityType.Boiler || a.EntityType == EntityType.BurnerGenerator || a.EntityType == EntityType.Generator || a.EntityType == EntityType.Reactor).ToDictionary(a => a.Name), RightCache?.Assemblers.Values.Where(a => a.EntityType == EntityType.Boiler || a.EntityType == EntityType.BurnerGenerator || a.EntityType == EntityType.Generator || a.EntityType == EntityType.Reactor).ToDictionary(a => a.Name), unfilteredPowerTabObjects);
            ProcessObject(LeftCache?.Beacons.Values.ToDictionary(a => a.Name), RightCache?.Beacons.Values.ToDictionary(a => a.Name), unfilteredBeaconTabObjects);
            ProcessObject(LeftCache?.Modules, RightCache?.Modules, unfilteredModuleTabObjects);

            //process the tab (for the first time) - it will also populate the actual lists.
            UpdateUnfilteredLVIs();
            UpdateFilteredLists();
        }

        private static CompareRow SingleRow(object obj) {
            if (obj is IDataObjectBase doBase)
                return new CompareRow { Left = doBase, LeftText = doBase.FriendlyName, LeftIcon = doBase.Icon, LeftAvailable = doBase.Available, Name = doBase.Name.ToLowerInvariant() };
            string s = (string)obj;
            return new CompareRow { Left = s, LeftText = s, Name = s.ToLowerInvariant() };
        }

        private void UpdateUnfilteredLVIs() {
            int tab = Math.Max(0, ComparisonTabControl.SelectedIndex);
            unfilteredSelectedTabObjects = tabSet[tab];

            unfilteredSelectedTabRows[0].Clear();
            unfilteredSelectedTabRows[1].Clear();
            unfilteredSelectedTabRows[2].Clear();
            unfilteredSelectedTabRows[0].AddRange(unfilteredSelectedTabObjects[0].Select(SingleRow));
            unfilteredSelectedTabRows[2].AddRange(unfilteredSelectedTabObjects[3].Select(SingleRow));

            //now to process the [1] and [2] (left & right) lists to set the background to white/yellow/red (equal, close enough, different)
            for (int i = 0; i < unfilteredSelectedTabObjects[1].Count; i++) {
                CompareRow l = SingleRow(unfilteredSelectedTabObjects[1][i]);
                CompareRow r = SingleRow(unfilteredSelectedTabObjects[2][i]);
                bool similarNames = l.LeftText.Equals(r.LeftText, StringComparison.OrdinalIgnoreCase);
                bool similarInternals = true;
                switch (tab) {
                    case 0: //mods
                        similarInternals = similarNames; //if the are different, mark as red.
                        break;
                    case 1: //items
                        similarInternals &= (l.Left as IItem)?.Available == (r.Left as IItem)?.Available;
                        break;

                    case 2: //recipes
                        var lRecipe = l.Left as IRecipe;
                        var rRecipe = r.Left as IRecipe;

                        similarInternals = (lRecipe?.IngredientList.Count == rRecipe?.IngredientList.Count) && (lRecipe?.ProductList.Count == rRecipe?.ProductList.Count);
                        similarInternals &= (lRecipe?.Available == rRecipe?.Available);
                        bool exactInternals = similarInternals;
                        double scale = (rRecipe?.Time / lRecipe?.Time) ?? 0;
                        if (similarInternals) {
                            foreach (IItem lingredient in lRecipe?.IngredientList ?? []) {
                                var ringredient = rRecipe?.IngredientList.FirstOrDefault(item => item.Name == lingredient.Name);
                                similarInternals = similarInternals && ringredient is not null && lRecipe is not null && rRecipe is not null &&
                                    (Math.Abs((scale * lRecipe.IngredientSet[lingredient] / rRecipe.IngredientSet[ringredient]) - 1) < 0.001);
                                exactInternals = exactInternals && similarInternals && ringredient is not null && (lRecipe?.IngredientSet[lingredient] == rRecipe?.IngredientSet[ringredient]);
                            }
                            foreach (IItem lproduct in lRecipe?.ProductList ?? []) {
                                if (similarInternals) {
                                    var rproduct = rRecipe?.ProductList.FirstOrDefault(item => item.Name == lproduct.Name);
                                    similarInternals = similarInternals && (rproduct != null) && lRecipe is not null && rRecipe is not null &&
                                        (Math.Abs((scale * lRecipe.ProductSet[lproduct] / rRecipe.ProductSet[rproduct]) - 1) < 0.001);
                                    exactInternals = exactInternals && similarInternals && rproduct is not null && (lRecipe?.ProductSet[lproduct] == rRecipe?.ProductSet[rproduct]);
                                }
                            }
                        }
                        similarNames = similarNames && exactInternals; //for recipes, we want a 'close enough' in situation where the recipe name is different, and/or when the recipe ratio is the same.
                                                                       //AKA: 1A+2B->3C is considered as similar enough to 2A+4B->6C
                        break;

                    case 3: //assemblers
                    case 4: //miners
                    case 5: //power (aka: assemblers)
                        similarInternals = true; //QUALITY UPDATE REQUIRED (as in the original)
                        break;
                    case 6: //beacons
                        similarInternals = ((l.Left as IBeacon)?.ModuleSlots == (r.Left as IBeacon)?.ModuleSlots);
                        break;
                    case 7: //modules
                        var lModule = l.Left as IModule;
                        var rModule = r.Left as IModule;

                        similarInternals = lModule is not null && rModule is not null &&
                            lModule.GetProductivityBonus() == rModule.GetProductivityBonus() &&
                            lModule.GetSpeedBonus() == rModule.GetSpeedBonus() &&
                            lModule.GetConsumptionBonus() == rModule.GetConsumptionBonus() &&
                            lModule.GetQualityBonus() == rModule.GetQualityBonus();
                        break;
                }

                unfilteredSelectedTabRows[1].Add(new CompareRow {
                    Left = l.Left, Right = r.Left,
                    LeftText = l.LeftText, RightText = r.LeftText,
                    LeftIcon = l.LeftIcon, RightIcon = r.LeftIcon,
                    LeftAvailable = l.LeftAvailable, RightAvailable = r.LeftAvailable,
                    Name = l.Name,
                    BackColor = similarInternals ? (similarNames ? EqualBGColor : CloseEnoughBGColor) : DifferentGBColor,
                });
            }
        }

        private void UpdateFilteredLists() {
            if (unfilteredSelectedTabRows is null)
                return;
            string filter = (FilterTextBox.Text ?? "").ToLowerInvariant();
            bool hideEqual = HideEqualObjectsCheckBox.IsChecked is true;
            bool hideSimilar = HideSimilarObjectsCheckBox.IsChecked is true;
            bool showUnavailable = ShowUnavailableCheckBox.IsChecked is true;

            bool Matches(CompareRow r) => r.Name.Contains(filter, StringComparison.Ordinal) || r.LeftText.Contains(filter, StringComparison.OrdinalIgnoreCase) || r.RightText.Contains(filter, StringComparison.OrdinalIgnoreCase);

            //complete filter for LeftOnly and RightOnly sets
            LeftOnlyListView.ItemsSource = unfilteredSelectedTabRows[0].Where(r => (showUnavailable || r.LeftAvailable) && Matches(r)).ToList();
            RightOnlyListView.ItemsSource = unfilteredSelectedTabRows[2].Where(r => (showUnavailable || r.LeftAvailable) && Matches(r)).ToList();

            //Left&Right sets: a row is shown if either side fits the filter (both sides stay aligned since they are one row)
            BothListView.ItemsSource = unfilteredSelectedTabRows[1].Where(r =>
                (showUnavailable || r.Left is not IDataObjectBase || r.LeftAvailable || r.RightAvailable) &&
                !(hideEqual && r.BackColor == EqualBGColor) &&
                !(hideSimilar && r.BackColor == CloseEnoughBGColor) &&
                Matches(r)).ToList();
        }

        private async void ProcessPresetsButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            Comparing = !Comparing;
            ProcessPresetsButton.IsEnabled = false;
            if (Comparing) {
                await ComparePresets();
            } else {
                ClearAllLists();
                LeftCache?.Clear();
                LeftCache = null;
                RightCache?.Clear();
                RightCache = null;

                GC.Collect(); //we just closed 2 DataCaches... this is pretty large.
            }
            ProcessPresetsButton.IsEnabled = true;
            PresetSelectionGroup.IsEnabled = !Comparing;
            ProcessPresetsButton.Content = Comparing ? "Select Other Presets" : "Read Presets And Compare";
        }

        /// <summary>Debug/verification aid: starts the comparison of the selected presets (as if the button was clicked) on the given tab.</summary>
        internal void DebugStartCompare(int tab) {
            ComparisonTabControl.SelectedIndex = tab;
            ProcessPresetsButton_Click(null, new Avalonia.Interactivity.RoutedEventArgs());
        }

        private void PresetSelectionBox_SelectedValueChanged() {
            if (ProcessPresetsButton is null)
                return;
            ProcessPresetsButton.IsEnabled = (LeftPresetSelectionBox.SelectedIndex != RightPresetSelectionBox.SelectedIndex);
            ProcessPresetsButton.Content = ProcessPresetsButton.IsEnabled ? "Read Presets And Compare" : "Cant Compare Preset To Itself";
        }

        private void PresetComparatorForm_FormClosed(object? sender, EventArgs e) {
            if (Comparing) {
                Comparing = false;
                ClearAllLists();

                LeftCache?.Clear();
                LeftCache = null;
                RightCache?.Clear();
                RightCache = null;

                GC.Collect();
            }
        }

        // ---- tool tips (the WinForms version used RecipeToolTip / CustomToolTip; here: monospace text, left vs right) ----

        private static string? BuildToolTip(CompareRow row, bool pair) {
            string? left = Describe(row.Left);
            if (left is null)
                return null;
            if (!pair)
                return left;
            string? right = Describe(row.Right);
            return right is null ? left : left + "\n\n-- vs --\n\n" + right;
        }

        private static string? Describe(object? obj) {
            switch (obj) {
                case IRecipe recipe: {
                    var sb = new StringBuilder();
                    sb.Append(recipe.FriendlyName).Append('\n');
                    sb.Append(string.Format(DisplayCulture.Format, "   Time:          {0}s\n", recipe.Time));
                    sb.Append("   Ingredients:\n");
                    foreach (IItem item in recipe.IngredientList)
                        sb.Append(string.Format(DisplayCulture.Format, "      {0,8:0.###} x {1}\n", recipe.IngredientSet[item], recipe.GetIngredientFriendlyName(item)));
                    sb.Append("   Products:\n");
                    foreach (IItem item in recipe.ProductList)
                        sb.Append(string.Format(DisplayCulture.Format, "      {0,8:0.###} x {1}\n", recipe.ProductSet[item], recipe.GetProductFriendlyName(item)));
                    return sb.ToString().TrimEnd('\n');
                }
                case IAssembler assembler:
                    return assembler.FriendlyName + "\n" +
                        string.Format(DisplayCulture.Format, "   Speed:         {0}x\n", assembler.Owner.DefaultQuality is IQuality q ? assembler.GetSpeed(q) : -12345) + //QUALITY UPDATE REQUIRED
                        string.Format(DisplayCulture.Format, "   Module Slots:  {0}", assembler.ModuleSlots);
                case IBeacon beacon:
                    return beacon.FriendlyName + "\n" +
                        string.Format(DisplayCulture.Format, "   Module Slots:  {0}", beacon.ModuleSlots);
                case IModule module:
                    return module.FriendlyName + "\n" +
                        string.Format(DisplayCulture.Format, "   Productivity bonus: {0}\n", module.GetProductivityBonus().ToString("%0", DisplayCulture.Format)) +
                        string.Format(DisplayCulture.Format, "   Speed bonus:        {0}\n", module.GetSpeedBonus().ToString("%0", DisplayCulture.Format)) +
                        string.Format(DisplayCulture.Format, "   Efficiency bonus:   {0}\n", (-module.GetConsumptionBonus()).ToString("%0", DisplayCulture.Format)) +
                        string.Format(DisplayCulture.Format, "   Pollution bonus:    {0}\n", module.GetPolutionBonus().ToString("%0", DisplayCulture.Format)) +
                        string.Format(DisplayCulture.Format, "   Quality bonus:      {0}", module.GetQualityBonus().ToString("%0", DisplayCulture.Format));
                default:
                    return null;
            }
        }
    }
}
