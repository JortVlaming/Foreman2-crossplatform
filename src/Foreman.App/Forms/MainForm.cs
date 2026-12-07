using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Nodes;
using Foreman.ProductionGraphView;
using Foreman.Serialization;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DPoint = System.Drawing.Point;
using DColor = System.Drawing.Color;

namespace Foreman {
    /// <summary>Main application window (Avalonia port of the WinForms MainForm).</summary>
    public sealed class MainForm : Window {
        internal const string DefaultPreset = PresetCatalog.DefaultPreset;
        internal string DefaultAppName { get; } = "Foreman 2";

        private readonly GraphViewHost viewHost;
        public ProductionGraphViewer GraphViewer => viewHost.Viewer;

        private string? savefilePath;
        /// <summary>JSON snapshot after last successful load/save; used for dirty detection.</summary>
        private string? savefileBaselineJson;
        private bool closeConfirmed;

        private readonly ComboBox RateOptionsDropDown = new() { MinWidth = 90 };
        private readonly ComboBox MinorGridlinesDropDown = new() { MinWidth = 80 };
        private readonly ComboBox MajorGridlinesDropDown = new() { MinWidth = 80 };
        private readonly CheckBox GridlinesCheckbox = new() { Content = "Show Gridlines" };
        private readonly CheckBox IconViewCheckBox = new() { Content = "Icon View" };
        private readonly CheckBox PauseUpdatesCheckbox = new() { Content = "Pause all calculations" };
        private readonly TextBlock VersionLabel = new() { VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.6, Margin = new Thickness(8) };

        public MainForm() {
            Title = DefaultAppName;
            Width = 1280;
            Height = 860;
            MinWidth = 950;
            MinHeight = 400;
            WindowState = WindowState.Maximized;
            try {
                Icon = new WindowIcon(Path.Combine(AppPaths.StartupPath, "Graphics", "Foreman2.png"));
            } catch (Exception) {
                try { Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Foreman/Assets/Foreman2.ico"))); } catch (Exception) { }
            }

            viewHost = new GraphViewHost();
            Content = BuildLayout();

            Opened += MainForm_Load;
            Closing += MainForm_Closing;
            KeyDown += MainForm_KeyDown;
            GraphViewer.KeyDown += GraphViewer_KeyDown;

            if (Properties.Settings.Default.FlagDarkMode)
                SetDarkMode();
        }

        private Control BuildLayout() {
            Button Btn(string text, EventHandler<Avalonia.Interactivity.RoutedEventArgs> click) {
                var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(8, 3), Margin = new Thickness(2) };
                b.Click += click;
                return b;
            }

            var buttons = new Grid {
                ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto"),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
                VerticalAlignment = VerticalAlignment.Top,
            };
            void Place(Control c, int col, int row) { Grid.SetColumn(c, col); Grid.SetRow(c, row); buttons.Children.Add(c); }
            Place(Btn("New Graph", (s, e) => NewGraph()), 0, 0);
            Place(Btn("Save", (s, e) => SaveButton_Click()), 0, 1);
            Place(Btn("Save As", async (s, e) => await SaveGraphAs()), 0, 2);
            Place(Btn("Load", async (s, e) => await LoadGraph()), 0, 3);
            Place(Btn("Import Graph", async (s, e) => await ImportGraph()), 1, 0);
            Place(Btn("Add Item", (s, e) => AddItemButton_Click()), 1, 1);
            Place(Btn("Add Recipe", (s, e) => AddRecipeButton_Click()), 1, 2);
            Place(Btn("Autoconnect", (s, e) => GraphViewer.AutoconnectDisconnectedInputs()), 1, 3);
            Place(Btn("Settings", async (s, e) => await SettingsButton_Click()), 2, 0);
            Place(Btn("Export Image", (s, e) => ExportImageButton_Click()), 2, 1);
            Place(Btn("Help / Git repo", (s, e) => HelpButton_Click()), 2, 2);

            string[] gridOptions = ["None", "1", "2", "4", "8", "16", "32", "64", "128", "256", "512", "1024"];
            MinorGridlinesDropDown.ItemsSource = gridOptions;
            MajorGridlinesDropDown.ItemsSource = gridOptions;
            MinorGridlinesDropDown.SelectionChanged += (s, e) => MinorGridlinesDropDown_SelectedIndexChanged();
            MajorGridlinesDropDown.SelectionChanged += (s, e) => MajorGridlinesDropDown_SelectedIndexChanged();
            GridlinesCheckbox.IsCheckedChanged += (s, e) => GridlinesCheckbox_CheckedChanged();

            var gridTable = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto") };
            void GPlace(Control c, int col, int row) { Grid.SetColumn(c, col); Grid.SetRow(c, row); c.Margin = new Thickness(2); gridTable.Children.Add(c); }
            GPlace(new TextBlock { Text = "Minor Grid:", VerticalAlignment = VerticalAlignment.Center }, 0, 0);
            GPlace(MinorGridlinesDropDown, 1, 0);
            GPlace(new TextBlock { Text = "Major Grid:", VerticalAlignment = VerticalAlignment.Center }, 0, 1);
            GPlace(MajorGridlinesDropDown, 1, 1);
            GPlace(GridlinesCheckbox, 0, 2);
            GPlace(Btn("Align Selected", (s, e) => GraphViewer.AlignSelected()), 1, 2);

            RateOptionsDropDown.ItemsSource = ProductionGraph.RateUnitNames;
            RateOptionsDropDown.SelectionChanged += (s, e) => RateOptionsDropDown_SelectedIndexChanged();
            IconViewCheckBox.IsCheckedChanged += (s, e) => IconViewCheckBox_CheckedChanged();
            PauseUpdatesCheckbox.IsCheckedChanged += (s, e) => PauseUpdatesCheckbox_CheckedChanged();

            var optionsTable = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto") };
            void OPlace(Control c, int col, int row, int span = 1) { Grid.SetColumn(c, col); Grid.SetRow(c, row); Grid.SetColumnSpan(c, span); c.Margin = new Thickness(2); optionsTable.Children.Add(c); }
            OPlace(new TextBlock { Text = "Rate:", VerticalAlignment = VerticalAlignment.Center }, 0, 0);
            OPlace(RateOptionsDropDown, 1, 0);
            OPlace(Btn("Show Graph Summary", (s, e) => GraphSummaryButton_Click()), 0, 1, 2);
            OPlace(IconViewCheckBox, 0, 2, 2);
            OPlace(PauseUpdatesCheckbox, 0, 3, 2);

            static Control Group(string header, Control content) => new Border {
                BorderBrush = Avalonia.Media.Brushes.Gray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6), Margin = new Thickness(8, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = new StackPanel { Children = {
                    new TextBlock { Text = header, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) },
                    content,
                } },
            };

            var menu = new DockPanel { Margin = new Thickness(4), LastChildFill = false };
            menu.Children.Add(buttons);
            menu.Children.Add(Group("Gridlines (2n scaling)", gridTable));
            menu.Children.Add(Group("Graph Options", optionsTable));
            DockPanel.SetDock(VersionLabel, Dock.Right);
            menu.Children.Add(VersionLabel);

            var root = new DockPanel();
            DockPanel.SetDock(menu, Dock.Top);
            root.Children.Add(menu);
            root.Children.Add(new Border { BorderBrush = Avalonia.Media.Brushes.Gray, BorderThickness = new Thickness(1), Child = viewHost });
            return root;
        }

        public void SetDarkMode() {
            if (Application.Current is { } app) app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
            GridManager.SetGridColors(DColor.FromArgb(23, 23, 23), DColor.FromArgb(124, 124, 124));
            GraphViewer.BackColor = DColor.FromArgb(23, 23, 23);
            GraphViewer.Invalidate();
        }

        public void SetLightMode() {
            if (Application.Current is { } app) app.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
            GridManager.SetGridColors(DColor.White, DColor.Black);
            GraphViewer.BackColor = DColor.White;
            GraphViewer.Invalidate();
        }

        private void UpdateTitle() =>
            Title = string.Format(DisplayCulture.Format, DefaultAppName + " ({0}) - {1}", Properties.Settings.Default.CurrentPresetName, savefilePath ?? "Untitled");

        private void MainForm_Load(object? sender, EventArgs e) {
            WinForms.Clipboard.Instance = GetTopLevel(this)?.Clipboard;
            VersionLabel.Text = AppVersion.Display;

            if (!Enum.IsDefined(typeof(ProductionGraph.RateUnit), Properties.Settings.Default.DefaultRateUnit))
                Properties.Settings.Default.DefaultRateUnit = (int)ProductionGraph.RateUnit.Per1Sec;
            GraphViewer.Graph.SelectedRateUnit = (ProductionGraph.RateUnit)Properties.Settings.Default.DefaultRateUnit;
            if (!Enum.IsDefined(typeof(ModuleSelector.Style), Properties.Settings.Default.DefaultModuleOption))
                Properties.Settings.Default.DefaultModuleOption = (int)ModuleSelector.Style.None;
            GraphViewer.Graph.ModuleSelector.DefaultSelectionStyle = (ModuleSelector.Style)Properties.Settings.Default.DefaultModuleOption;
            if (!Enum.IsDefined(typeof(AssemblerSelector.Style), Properties.Settings.Default.DefaultAssemblerOption))
                Properties.Settings.Default.DefaultAssemblerOption = (int)AssemblerSelector.Style.WorstNonBurner;
            GraphViewer.Graph.AssemblerSelector.DefaultSelectionStyle = (AssemblerSelector.Style)Properties.Settings.Default.DefaultAssemblerOption;

            GraphViewer.ArrowsOnLinks = Properties.Settings.Default.ArrowsOnLinks;
            GraphViewer.DynamicLinkWidth = Properties.Settings.Default.DynamicLineWidth;
            GraphViewer.ShowRecipeToolTip = Properties.Settings.Default.ShowRecipeToolTip;
            GraphViewer.LockedRecipeEditPanelPosition = Properties.Settings.Default.LockedRecipeEditorPosition;
            if (!Enum.IsDefined(typeof(ProductionGraphViewer.LOD), Properties.Settings.Default.LevelOfDetail))
                Properties.Settings.Default.LevelOfDetail = (int)ProductionGraphViewer.LOD.Medium;
            GraphViewer.LevelOfDetail = (ProductionGraphViewer.LOD)Properties.Settings.Default.LevelOfDetail;
            if (!Enum.IsDefined(typeof(NodeDirection), Properties.Settings.Default.DefaultNodeDirection))
                Properties.Settings.Default.DefaultNodeDirection = (int)NodeDirection.Up;
            GraphViewer.Graph.DefaultNodeDirection = (NodeDirection)Properties.Settings.Default.DefaultNodeDirection;
            GraphViewer.SmartNodeDirection = Properties.Settings.Default.SmartNodeDirection;
            GraphViewer.Graph.EnableExtraProductivityForNonMiners = Properties.Settings.Default.EnableExtraProductivityForNonMiners;
            GraphViewer.NodeCountForSimpleView = Properties.Settings.Default.NodeCountForSimpleView;
            GraphViewer.FlagOUSuppliedNodes = Properties.Settings.Default.FlagOUSuppliedNodes;
            GraphViewer.HideCompletedNodes = Properties.Settings.Default.HideCompletedNodes;
            GraphViewer.ArrowRenderer.ShowErrorArrows = Properties.Settings.Default.ShowErrorArrows;
            GraphViewer.ArrowRenderer.ShowWarningArrows = Properties.Settings.Default.ShowWarningArrows;
            GraphViewer.ArrowRenderer.ShowDisconnectedArrows = Properties.Settings.Default.ShowDisconnectedArrows;
            GraphViewer.ArrowRenderer.ShowOUNodeArrows = Properties.Settings.Default.ShowOUSuppliedArrows;

            RateOptionsDropDown.SelectedIndex = (int)GraphViewer.Graph.SelectedRateUnit;
            MinorGridlinesDropDown.SelectedIndex = Math.Clamp(Properties.Settings.Default.MinorGridlines, 0, 11);
            MajorGridlinesDropDown.SelectedIndex = Math.Clamp(Properties.Settings.Default.MajorGridlines, 0, 11);
            GridlinesCheckbox.IsChecked = Properties.Settings.Default.AltGridlines;

            GraphViewer.Graph.DefaultToSimplePassthroughNodes = Properties.Settings.Default.SimplePassthroughNodes;
            GraphViewer.IconsOnly = Properties.Settings.Default.IconsOnlyView;
            IconViewCheckBox.IsChecked = GraphViewer.IconsOnly;
            Properties.Settings.Default.IconsSize = Math.Clamp(Properties.Settings.Default.IconsSize, 8, 256);
            GraphViewer.IconsSize = Properties.Settings.Default.IconsSize;

            Properties.Settings.Default.Save();

            // Let the window paint first, then load the preset (shows a progress dialog).
            Dispatcher.UIThread.Post(async () => {
                NewGraph();
                GraphViewer.Invalidate();
                GraphViewer.Focus();
                if (Program.StartupArgs.FirstOrDefault(a => File.Exists(a)) is string startupFile)
                    await LoadGraph(startupFile);
            }, DispatcherPriority.Background);
        }

        //---------------------------------------------------------Save/Load/New/Exit

        private static string SavedGraphsDir {
            get {
                string dir = Path.Combine(AppPaths.StartupPath, "Saved Graphs");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static readonly FilePickerFileType FjsonType = new("Foreman files (*.fjson)") { Patterns = ["*.fjson"] };
        private static readonly FilePickerFileType OldJsonType = new("Old Foreman files (*.json)") { Patterns = ["*.json"] };
        private static readonly FilePickerFileType AllType = new("All files") { Patterns = ["*"] };

        private async Task<IStorageFolder?> StartFolder() {
            string start = savefilePath is not null ? Path.GetDirectoryName(savefilePath) ?? SavedGraphsDir : SavedGraphsDir;
            return await StorageProvider.TryGetFolderFromPathAsync(start);
        }

        private void SaveButton_Click() {
            if (savefilePath == null || !SaveGraph(savefilePath))
                _ = SaveGraphAs();
        }

        private async void MainForm_Closing(object? sender, WindowClosingEventArgs e) {
            if (closeConfirmed)
                return;
            e.Cancel = true;
            await Task.Yield();
            if (TestGraphSavedStatus()) {
                closeConfirmed = true;
                Close();
            }
        }

        private async Task SaveGraphAs() {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
                Title = "Save graph",
                DefaultExtension = "fjson",
                FileTypeChoices = [FjsonType, AllType],
                SuggestedFileName = savefilePath is null ? "Flowchart.fjson" : Path.GetFileName(savefilePath),
                SuggestedStartLocation = await StartFolder(),
                ShowOverwritePrompt = true,
            });
            if (file?.TryGetLocalPath() is string path)
                SaveGraph(path);
        }

        private bool SaveGraph(string path) {
            try {
                GraphViewer.Graph.SerializeNodeIdSet = null; //we want to save everything.
                string json = GraphSaveCodec.WriteViewerToString(GraphViewer, writeIndented: true);
                Utf8File.WriteAllText(path, json);
                savefilePath = path;
                savefileBaselineJson = json;
                UpdateTitle();
                return true;
            } catch (Exception exception) {
                UserMessages.Show("Could not save this file. See log for more details");
                ErrorLogging.LogException(exception, string.Format(System.Globalization.CultureInfo.InvariantCulture, "Error saving file '{0}'", path));
                return false;
            }
        }

        private async Task<string?> PickGraphFile(string title) {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter = [FjsonType, OldJsonType, AllType],
                SuggestedStartLocation = await StartFolder(),
            });
            return files.Count > 0 ? files[0].TryGetLocalPath() : null;
        }

        private async Task LoadGraph() {
            if (!TestGraphSavedStatus())
                return;
            if (await PickGraphFile("Load graph") is string path)
                await LoadGraph(path);
        }

        private async Task LoadGraph(string path) {
            try {
                await GraphViewer.LoadFromJson(Utf8File.ReadAllText(path), false, true);
                await this.InvokeOnUiThreadAsync(() => ApplyLoadedGraphUiState(path));
            } catch (Exception exception) {
                await this.InvokeOnUiThreadAsync(() => {
                    UserMessages.Show("This save file is too old or corrupt. Try opening it in the previous Foreman release and saving it again, then open the new file here.");
                    ErrorLogging.LogException(exception, string.Format(System.Globalization.CultureInfo.InvariantCulture, "Error loading file '{0}'", path));
                });
            }
        }

        private void ApplyLoadedGraphUiState(string path) {
            savefilePath = path;
            CaptureSaveBaseline();
            RateOptionsDropDown.SelectedIndex = (int)GraphViewer.Graph.SelectedRateUnit;
            Properties.Settings.Default.EnableExtraProductivityForNonMiners = GraphViewer.Graph.EnableExtraProductivityForNonMiners;
            Properties.Settings.Default.DefaultRateUnit = (int)GraphViewer.Graph.SelectedRateUnit;
            Properties.Settings.Default.DefaultAssemblerOption = (int)GraphViewer.Graph.AssemblerSelector.DefaultSelectionStyle;
            Properties.Settings.Default.DefaultModuleOption = (int)GraphViewer.Graph.ModuleSelector.DefaultSelectionStyle;
            Properties.Settings.Default.DefaultNodeDirection = (int)GraphViewer.Graph.DefaultNodeDirection;
            Properties.Settings.Default.Save();
            GraphViewer.Invalidate();
            UpdateTitle();
        }

        private void NewGraph() {
            if (!TestGraphSavedStatus())
                return;

            GraphViewer.ClearGraph();
            GraphViewer.Graph.LowPriorityPower = 2f;
            GraphViewer.Graph.PullOutputNodes = false;
            GraphViewer.Graph.PullOutputNodesPower = 1f;

            var validPresets = PresetCatalog.GetValidPresetsList();
            if (validPresets != null && validPresets.Count > 0) {
                Properties.Settings.Default.CurrentPresetName = validPresets[0].Name;
                GraphViewer.LoadPreset(validPresets[0]);
                savefilePath = null;
                savefileBaselineJson = null;
            } else {
                Properties.Settings.Default.CurrentPresetName = "No Preset!";
            }
            Properties.Settings.Default.Save();
            UpdateTitle();
        }

        private void CaptureSaveBaseline() {
            GraphViewer.Graph.SerializeNodeIdSet = null;
            savefileBaselineJson = GraphSaveCodec.WriteViewerToString(GraphViewer, writeIndented: true);
        }

        private async Task ImportGraph() {
            if (await PickGraphFile("Import graph") is not string path)
                return;
            try {
                ProductionGraphSaveDocument? graphDocument = GraphSaveCodec.ReadGraphPayload(Utf8File.ReadAllText(path)) ?? throw new InvalidOperationException(
                    "This save file is too old or corrupt.");
                GraphViewer.ImportNodesFromDocument(
                    graphDocument,
                    GraphViewer.ScreenToGraph(new DPoint(GraphViewer.Width / 2, GraphViewer.Height / 2)),
                    applySolverSettings: true);
            } catch (Exception exception) {
                UserMessages.Show("Could not import this file. See log for more details.");
                ErrorLogging.LogException(exception, string.Format(System.Globalization.CultureInfo.InvariantCulture, "Error importing from file '{0}'", path));
            }
        }

        private bool TestGraphSavedStatus() {
            const string exitMsg = "The current graph hasn't been saved!\nIf you continue, you will lose it forever!";
            const string exitTitle = "Are you sure?";
            if (savefilePath == null)
                return !GraphViewer.Graph.Nodes.Any() || UserMessages.Show(exitMsg, exitTitle, MessageBoxButtons.OKCancel) == DialogResult.OK;

            if (!File.Exists(savefilePath))
                return UserMessages.Show(exitMsg, exitTitle, MessageBoxButtons.OKCancel) == DialogResult.OK;

            GraphViewer.Graph.SerializeNodeIdSet = null;
            string currentSaveJson = GraphSaveCodec.WriteViewerToString(GraphViewer, writeIndented: true);
            string? savedJson = savefileBaselineJson ?? Utf8File.ReadAllText(savefilePath);
            if (savedJson != currentSaveJson) {
                DialogResult result = UserMessages.Show("The current graph has been modified!\nDo you wish to save before continuing?", exitTitle, MessageBoxButtons.YesNoCancel);
                if (result == DialogResult.Cancel)
                    return false;
                if (result == DialogResult.Yes)
                    return SaveGraph(savefilePath);
            }
            return true;
        }

        //---------------------------------------------------------Settings/export/additem/addrecipe

        internal async Task SettingsButton_Click() {
            if (GraphViewer.DCache is not DataCache cache) {
                UserMessages.Show("No preset data is loaded. Load a preset before opening settings.");
                return;
            }

            var options = new SettingsForm.SettingsFormOptions(cache) {
                Presets = PresetCatalog.GetValidPresetsList()
            };
            options.SelectedPreset = options.Presets?[0] ?? options.SelectedPreset;

            options.QualitySteps = GraphViewer.Graph.MaxQualitySteps;
            options.LevelOfDetail = GraphViewer.LevelOfDetail;
            options.NodeCountForSimpleView = GraphViewer.NodeCountForSimpleView;
            options.IconsOnlyIconSize = GraphViewer.IconsSize;
            options.ArrowsOnLinks = GraphViewer.ArrowsOnLinks;
            options.SimplePassthroughNodes = GraphViewer.Graph.DefaultToSimplePassthroughNodes;
            options.DynamicLinkWidth = GraphViewer.DynamicLinkWidth;
            options.ShowRecipeToolTip = GraphViewer.ShowRecipeToolTip;
            options.LockedRecipeEditPanelPosition = GraphViewer.LockedRecipeEditPanelPosition;
            options.FlagOUSuppliedNodes = GraphViewer.FlagOUSuppliedNodes;
            options.HideCompletedNodes = GraphViewer.HideCompletedNodes;
            options.FlagDarkMode = Properties.Settings.Default.FlagDarkMode;
            options.DefaultAssemblerStyle = GraphViewer.Graph.AssemblerSelector.DefaultSelectionStyle;
            options.DefaultModuleStyle = GraphViewer.Graph.ModuleSelector.DefaultSelectionStyle;
            options.DefaultNodeDirection = GraphViewer.Graph.DefaultNodeDirection;
            options.SmartNodeDirection = GraphViewer.SmartNodeDirection;
            options.ShowErrorArrows = GraphViewer.ArrowRenderer.ShowErrorArrows;
            options.ShowWarningArrows = GraphViewer.ArrowRenderer.ShowWarningArrows;
            options.ShowDisconnectedArrows = GraphViewer.ArrowRenderer.ShowDisconnectedArrows;
            options.ShowOUSuppliedArrows = GraphViewer.ArrowRenderer.ShowOUNodeArrows;
            options.RoundAssemblerCount = Properties.Settings.Default.RoundAssemblerCount;
            options.AbbreviateSciPacks = Properties.Settings.Default.AbbreviateSciPacks;
            options.EnableExtraProductivityForNonMiners = GraphViewer.Graph.EnableExtraProductivityForNonMiners;
            options.DevShowUnavailableItems = Properties.Settings.Default.ShowUnavailable;
            options.DevUseRecipeBWFilters = Properties.Settings.Default.UseRecipeBWfilters;
            options.SolverLowPriorityPower = GraphViewer.Graph.LowPriorityPower;
            options.SolverPullConsumerNodes = GraphViewer.Graph.PullOutputNodes;
            options.SolverPullConsumerNodesPower = GraphViewer.Graph.PullOutputNodesPower;

            options.EnabledObjects.UnionWith(cache.Recipes.Values.Where(r => r.Enabled));
            options.EnabledObjects.UnionWith(cache.Assemblers.Values.Where(r => r.Enabled));
            options.EnabledObjects.UnionWith(cache.Beacons.Values.Where(r => r.Enabled));
            options.EnabledObjects.UnionWith(cache.Modules.Values.Where(r => r.Enabled));
            options.EnabledObjects.UnionWith(cache.Qualities.Values.Where(r => r.Enabled));

            var form = new SettingsForm(options, this);
            if (await form.ShowModalAsync(this) == DialogResult.OK) {
                bool presetReloaded = options.SelectedPreset != options.Presets?[0] ||
                    options.DevUseRecipeBWFilters != Properties.Settings.Default.UseRecipeBWfilters ||
                    options.RequireReload;
                if (presetReloaded) {
                    Properties.Settings.Default.CurrentPresetName = form.Options.SelectedPreset?.Name ?? Properties.Settings.Default.CurrentPresetName;
                    Properties.Settings.Default.UseRecipeBWfilters = options.DevUseRecipeBWFilters;
                    await GraphViewer.ReloadGraphForCurrentPreset();
                } else {
                    foreach (IRecipe recipe in cache.Recipes.Values)
                        recipe.Enabled = options.EnabledObjects.Contains(recipe);
                    foreach (IAssembler assembler in cache.Assemblers.Values)
                        assembler.Enabled = options.EnabledObjects.Contains(assembler);
                    foreach (IBeacon beacon in cache.Beacons.Values)
                        beacon.Enabled = options.EnabledObjects.Contains(beacon);
                    foreach (IModule module in cache.Modules.Values)
                        module.Enabled = options.EnabledObjects.Contains(module);
                    foreach (IQuality quality in cache.Qualities.Values)
                        quality.Enabled = options.EnabledObjects.Contains(quality);
                    cache.DefaultQuality?.Enabled = true;
                    cache.RocketAssembler?.Enabled = cache.Assemblers.TryGetValue("rocket-silo", out IAssembler? silo) && (silo?.Enabled ?? false);
                }
                await this.InvokeOnUiThreadAsync(() => ApplySettingsDialogChanges(options, presetReloaded));
            }
        }

        private void ApplySettingsDialogChanges(SettingsForm.SettingsFormOptions options, bool presetReloaded) {
            if (presetReloaded)
                UpdateTitle();

            GraphViewer.Graph.MaxQualitySteps = options.QualitySteps;

            GraphViewer.LevelOfDetail = options.LevelOfDetail;
            Properties.Settings.Default.LevelOfDetail = (int)options.LevelOfDetail;
            GraphViewer.NodeCountForSimpleView = options.NodeCountForSimpleView;
            Properties.Settings.Default.NodeCountForSimpleView = options.NodeCountForSimpleView;
            GraphViewer.IconsSize = options.IconsOnlyIconSize;
            Properties.Settings.Default.IconsSize = options.IconsOnlyIconSize;

            GraphViewer.ArrowsOnLinks = options.ArrowsOnLinks;
            Properties.Settings.Default.ArrowsOnLinks = options.ArrowsOnLinks;
            GraphViewer.Graph.DefaultToSimplePassthroughNodes = options.SimplePassthroughNodes;
            Properties.Settings.Default.SimplePassthroughNodes = options.SimplePassthroughNodes;
            GraphViewer.DynamicLinkWidth = options.DynamicLinkWidth;
            Properties.Settings.Default.DynamicLineWidth = options.DynamicLinkWidth;
            GraphViewer.ShowRecipeToolTip = options.ShowRecipeToolTip;
            Properties.Settings.Default.ShowRecipeToolTip = options.ShowRecipeToolTip;
            GraphViewer.LockedRecipeEditPanelPosition = options.LockedRecipeEditPanelPosition;
            Properties.Settings.Default.LockedRecipeEditorPosition = options.LockedRecipeEditPanelPosition;
            GraphViewer.FlagOUSuppliedNodes = options.FlagOUSuppliedNodes;
            Properties.Settings.Default.FlagOUSuppliedNodes = options.FlagOUSuppliedNodes;
            GraphViewer.HideCompletedNodes = options.HideCompletedNodes;
            Properties.Settings.Default.HideCompletedNodes = options.HideCompletedNodes;

            if (Properties.Settings.Default.FlagDarkMode != options.FlagDarkMode) {
                if (options.FlagDarkMode) SetDarkMode(); else SetLightMode();
            }
            Properties.Settings.Default.FlagDarkMode = options.FlagDarkMode;

            GraphViewer.Graph.AssemblerSelector.DefaultSelectionStyle = options.DefaultAssemblerStyle;
            Properties.Settings.Default.DefaultAssemblerOption = (int)options.DefaultAssemblerStyle;
            GraphViewer.Graph.ModuleSelector.DefaultSelectionStyle = options.DefaultModuleStyle;
            Properties.Settings.Default.DefaultModuleOption = (int)options.DefaultModuleStyle;

            GraphViewer.Graph.DefaultNodeDirection = options.DefaultNodeDirection;
            Properties.Settings.Default.DefaultNodeDirection = (int)options.DefaultNodeDirection;
            GraphViewer.SmartNodeDirection = options.SmartNodeDirection;
            Properties.Settings.Default.SmartNodeDirection = options.SmartNodeDirection;

            GraphViewer.ArrowRenderer.ShowErrorArrows = options.ShowErrorArrows;
            Properties.Settings.Default.ShowErrorArrows = options.ShowErrorArrows;
            GraphViewer.ArrowRenderer.ShowWarningArrows = options.ShowWarningArrows;
            Properties.Settings.Default.ShowWarningArrows = options.ShowWarningArrows;
            GraphViewer.ArrowRenderer.ShowDisconnectedArrows = options.ShowDisconnectedArrows;
            Properties.Settings.Default.ShowDisconnectedArrows = options.ShowDisconnectedArrows;
            GraphViewer.ArrowRenderer.ShowOUNodeArrows = options.ShowOUSuppliedArrows;
            Properties.Settings.Default.ShowOUSuppliedArrows = options.ShowOUSuppliedArrows;

            Properties.Settings.Default.RoundAssemblerCount = options.RoundAssemblerCount;
            Properties.Settings.Default.AbbreviateSciPacks = options.AbbreviateSciPacks;

            GraphViewer.Graph.EnableExtraProductivityForNonMiners = options.EnableExtraProductivityForNonMiners;
            Properties.Settings.Default.EnableExtraProductivityForNonMiners = options.EnableExtraProductivityForNonMiners;

            GraphViewer.Graph.LowPriorityPower = options.SolverLowPriorityPower;
            GraphViewer.Graph.PullOutputNodesPower = options.SolverPullConsumerNodesPower;
            GraphViewer.Graph.PullOutputNodes = options.SolverPullConsumerNodes;

            Properties.Settings.Default.ShowUnavailable = options.DevShowUnavailableItems;
            Properties.Settings.Default.Save();

            GraphViewer.Graph.UpdateNodeMaxQualities();
            GraphViewer.Graph.UpdateNodeStates(true);
            GraphViewer.Graph.UpdateNodeValues();

            if (options.RequireReload)
                _ = SettingsButton_Click();
        }

        private void ExportImageButton_Click() {
            var form = new ImageExportForm(GraphViewer);
            _ = form.ShowModalAsync(this);
        }

        private void AddRecipeButton_Click() {
            DPoint location = GraphViewer.ScreenToGraph(new DPoint(GraphViewer.Width / 2, GraphViewer.Height / 2));
            GraphViewer.AddNewNode(new DPoint(15, 15), new ItemQualityPair(), location, NewNodeType.Disconnected);
        }

        private void AddItemButton_Click() {
            DPoint location = GraphViewer.ScreenToGraph(new DPoint(GraphViewer.Width / 2, GraphViewer.Height / 2));
            GraphViewer.AddItem(new DPoint(15, 15), location);
        }

        private static void HelpButton_Click() {
            try {
                Process.Start(new ProcessStartInfo("xdg-open", "https://github.com/DanielKote/Foreman2") { UseShellExecute = false });
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Could not open browser");
            }
        }

        //---------------------------------------------------------Key events

        private void MainForm_KeyDown(object? sender, Avalonia.Input.KeyEventArgs e) {
            if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control)) {
                SaveButton_Click();
                e.Handled = true;
            }
        }

        private void GraphViewer_KeyDown(object? sender, WinForms.KeyEventArgs e) {
            if (e.KeyCode == Keys.Space) {
                GraphViewer.Grid.ShowGrid = !GraphViewer.Grid.ShowGrid;
                GridlinesCheckbox.IsChecked = GraphViewer.Grid.ShowGrid;
            } else if (e.KeyCode == Keys.S && e.Control) {
                SaveButton_Click();
                e.Handled = true;
            }
        }

        //---------------------------------------------------------Production Graph properties

        private void RateOptionsDropDown_SelectedIndexChanged() {
            if (RateOptionsDropDown.SelectedIndex < 0) return;
            Properties.Settings.Default.DefaultRateUnit = RateOptionsDropDown.SelectedIndex;
            GraphViewer.Graph.SelectedRateUnit = (ProductionGraph.RateUnit)RateOptionsDropDown.SelectedIndex;
            Properties.Settings.Default.Save();
            GraphViewer.Graph.UpdateNodeValues();
        }

        private void PauseUpdatesCheckbox_CheckedChanged() {
            GraphViewer.Graph.PauseUpdates = PauseUpdatesCheckbox.IsChecked == true;
            if (!GraphViewer.Graph.PauseUpdates)
                GraphViewer.Graph.UpdateNodeValues();
            else
                GraphViewer.Invalidate();
        }

        private void IconViewCheckBox_CheckedChanged() {
            GraphViewer.IconsOnly = IconViewCheckBox.IsChecked == true;
            Properties.Settings.Default.IconsOnlyView = GraphViewer.IconsOnly;
            Properties.Settings.Default.Save();
            GraphViewer.Invalidate();
        }

        private void GraphSummaryButton_Click() {
            var form = new GraphSummaryForm(GraphViewer.Session, GraphViewer.Graph.GetRateName());
            _ = form.ShowModalAsync(this);
        }

        //---------------------------------------------------------Gridlines

        private void MinorGridlinesDropDown_SelectedIndexChanged() {
            int idx = MinorGridlinesDropDown.SelectedIndex;
            if (idx < 0) return;
            int updatedGridUnit = idx > 0 ? 6 * (int)Math.Pow(2, idx - 1) : 0;
            if (GraphViewer.Grid.CurrentGridUnit != updatedGridUnit) {
                GraphViewer.Grid.CurrentGridUnit = updatedGridUnit;
                GraphViewer.Invalidate();
            }
            Properties.Settings.Default.MinorGridlines = idx;
            Properties.Settings.Default.Save();
        }

        private void MajorGridlinesDropDown_SelectedIndexChanged() {
            int idx = MajorGridlinesDropDown.SelectedIndex;
            if (idx < 0) return;
            int updatedGridUnit = idx > 0 ? 6 * (int)Math.Pow(2, idx - 1) : 0;
            if (GraphViewer.Grid.CurrentMajorGridUnit != updatedGridUnit) {
                GraphViewer.Grid.CurrentMajorGridUnit = updatedGridUnit;
                GraphViewer.Invalidate();
            }
            Properties.Settings.Default.MajorGridlines = idx;
            Properties.Settings.Default.Save();
        }

        private void GridlinesCheckbox_CheckedChanged() {
            bool show = GridlinesCheckbox.IsChecked == true;
            if (GraphViewer.Grid.ShowGrid != show) {
                GraphViewer.Grid.ShowGrid = show;
                GraphViewer.Invalidate();
            }
            Properties.Settings.Default.AltGridlines = show;
            Properties.Settings.Default.Save();
        }
    }
}
