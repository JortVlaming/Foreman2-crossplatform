using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Nodes;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.Linq;
using static Foreman.Controls.EditPanelUi;
using DColor = System.Drawing.Color;

namespace Foreman.Controls {
    /// <summary>Edit panel for recipe nodes: assembler (+quality), fuel, modules, beacons, rates, priority (port of EditRecipePanel).</summary>
    internal class EditRecipePanel : FloatingPanel {
        private static readonly DColor ErrorColor = DColor.DarkRed;
        private static readonly DColor SelectedColor = DColor.DarkOrange;
        private static readonly DColor NormalColor = DColor.Transparent;
        private const double CellSize = 34;

        private readonly List<IconButton> AssemblerOptions = [];
        private readonly List<IconButton> FuelOptions = [];
        private readonly List<IconButton> AssemblerModules = [];
        private readonly List<IconButton> AModuleOptions = [];
        private readonly List<IconButton> BeaconOptions = [];
        private readonly List<IconButton> BeaconModules = [];
        private readonly List<IconButton> BModuleOptions = [];

        private readonly ProductionGraphViewer myGraphViewer;
        private readonly DataCache panelCache;
        private readonly RecipeNodeController nodeController;
        private readonly IRecipeNodeViewModel nodeData;

        private double RateMultiplier { get { return myGraphViewer.Graph.GetRateMultipler(); } }
        private string RateName { get { return myGraphViewer.Graph.GetRateName(); } }

        private readonly List<IQuality> qualitySelectorIndexSet;

        // ---- controls (Designer port)
        private readonly ScrollViewer viewportHost;
        private bool viewerResizeAttached;

        private readonly TextBlock AssemblerRateLabel = Label("# of Assemblers:", true, TitleFontSize);
        private readonly RadioButton AutoAssemblersOption = Radio("Auto");
        private readonly RadioButton FixedAssemblersOption = Radio("Fixed");
        private readonly NumericUpDown FixedAssemblerInput = Numeric(100, 0, 1, width: 150);
        private readonly CheckBox KeyNodeCheckBox = Check("Key Node");
        private readonly TextBlock KeyNodeTitleLabel = Label("Title:");
        private readonly TextBox KeyNodeTitleInput = new() { FontSize = UiFontSize, MinHeight = 26, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
        private readonly CheckBox LowPriorityCheckBox = Check("Low Priority Recipe");
        private readonly TextBlock QualitySelectorLabel = Label("Quality:");
        private readonly ComboBox QualitySelector = new() { FontSize = UiFontSize, MinHeight = 26, Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Stretch };

        private readonly TextBlock AssemblerTitle = Label("Assembler:", true, TitleFontSize, DarkBack);
        private readonly Image SelectedAssemblerIcon = IconBox();
        private readonly IconGrid AssemblerChoicePanel = new(4, 2.5, CellSize);
        private readonly TextBlock AssemblerEnergyTitleLabel = Label("Energy:");
        private readonly TextBlock AssemblerEnergyPercentLabel = Label("0%");
        private readonly TextBlock AssemblerEnergyLabel = Label("0W");
        private readonly TextBlock AssemblerSpeedTitleLabel = Label("Speed:");
        private readonly TextBlock AssemblerSpeedPercentLabel = Label("0%");
        private readonly TextBlock AssemblerSpeedLabel = Label("0");
        private readonly TextBlock AssemblerProductivityTitleLabel = Label("Productivity:  ");
        private readonly TextBlock AssemblerProductivityPercentLabel = Label("0%");
        private readonly TextBlock AssemblerPollutionTitleLabel = Label("Pollution:");
        private readonly TextBlock AssemblerPollutionPercentLabel = Label("0%");
        private readonly TextBlock AssemblerPollutionLabel = Label("0/min");
        private readonly TextBlock AssemblerQualityTitleLabel = Label("Quality:");
        private readonly TextBlock AssemblerQualityPercentLabel = Label("0%");
        private readonly TextBlock GeneratorTemperatureLabel = Label("Temperature range:");
        private readonly TextBlock GeneratorTemperatureRangeLabel = Label("");
        private readonly TextBlock NeighboursLabel = Label("Average # of neighbours:", false, TitleFontSize);
        private readonly NumericUpDown NeighbourInput = Numeric(100, 2, 0.05m, width: 95);
        private readonly TextBlock ExtraProductivityLabel = Label("Extra Productivity Bonus (%):", false, TitleFontSize);
        private readonly NumericUpDown ExtraProductivityInput = Numeric(100000, 0, 10, width: 95);

        private readonly TextBlock FuelTitle = Label("Fuel:", true, TitleFontSize, DarkBack);
        private readonly Image SelectedFuelIcon = IconBox();
        private readonly IconGrid FuelOptionsPanel = new(13, 2.2, CellSize);

        private readonly TextBlock AModulesLabel = Label("Modules:", false, TitleFontSize, DarkBack);
        private readonly TextBlock AModuleOptionsLabel = Label("Module Options:", false, TitleFontSize, DarkBack);
        private readonly IconGrid SelectedAModulesPanel = new(4, 2.5, CellSize);
        private readonly IconGrid AModulesChoicePanel = new(9, 2.5, CellSize);

        private readonly Grid BeaconTable;
        private readonly TextBlock BeaconTitle = Label("Beacon:", true, TitleFontSize, DarkBack);
        private readonly Image SelectedBeaconIcon = IconBox();
        private readonly IconGrid BeaconChoicePanel = new(4, 2.5, CellSize);
        private readonly Grid BeaconInfoTable;
        private readonly TextBlock BeaconEnergyLabel = Label("0J");
        private readonly TextBlock BeaconModuleCountLabel = Label("0");
        private readonly TextBlock BeaconEfficiencyLabel = Label("0%");
        private readonly TextBlock TotalBeaconsLabel = Label("0");
        private readonly TextBlock TotalBeaconEnergyLabel = Label("0J");
        private readonly Grid BeaconValuesTable;
        private readonly NumericUpDown BeaconCountInput = Numeric(1000, 2, 1, width: 95);
        private readonly NumericUpDown BeaconsPerAssemblerInput = Numeric(1000, 0, 1, width: 95);
        private readonly NumericUpDown ConstantBeaconInput = Numeric(1000, 0, 1, width: 95);
        private readonly TextBlock BModulesLabel = Label("Modules:", false, TitleFontSize, DarkBack);
        private readonly TextBlock BModuleOptionsLabel = Label("Module Options:", false, TitleFontSize, DarkBack);
        private readonly IconGrid SelectedBModulesPanel = new(4, 2.5, CellSize);
        private readonly IconGrid BModulesChoicePanel = new(9, 2.5, CellSize);

        public EditRecipePanel(RecipeNodeViewModel node, ProductionGraphViewer graphViewer) {
            nodeData = node;
            if (graphViewer.Session.Editor.RequestNodeController(node.Id) is not RecipeNodeController controller)
                throw new InvalidOperationException("Recipe node has no controller.");
            nodeController = controller;
            myGraphViewer = graphViewer;
            panelCache = graphViewer.DCache ?? throw new InvalidOperationException("Data cache is not loaded.");
            qualitySelectorIndexSet = [];

            (BeaconTable, BeaconInfoTable, BeaconValuesTable) = (new Grid(), new Grid(), new Grid());
            viewportHost = InitializeComponent();

            KeyNodeCheckBox.IsChecked = nodeData.KeyNode;
            KeyNodeTitleLabel.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.Text = nodeData.KeyNodeTitle;

            LowPriorityCheckBox.IsChecked = nodeData.LowPriority;

            FixedAssemblerInput.Maximum = (decimal)(node.MaxDesiredSetValue);

            foreach (IQuality quality in panelCache.AvailableQualities.Where(q => q.Enabled)) {
                QualitySelector.Items.Add(quality.FriendlyName);
                qualitySelectorIndexSet.Add(quality);
            }
            if (qualitySelectorIndexSet.Count == 0) { //safety: should never happen (default quality is always enabled)
                QualitySelector.Items.Add(panelCache.DefaultQuality.FriendlyName);
                qualitySelectorIndexSet.Add(panelCache.DefaultQuality);
            }

            if (QualitySelector.Items.Count == 1)
                QualitySelector.IsEnabled = false;
            var defQuality = graphViewer.Graph.DefaultAssemblerQuality;
            QualitySelector.SelectedIndex = (defQuality is null || !qualitySelectorIndexSet.Contains(defQuality)) ? 0 : qualitySelectorIndexSet.IndexOf(defQuality);

            SetNud(BeaconCountInput, nodeData.BeaconCount, 2);
            SetNud(BeaconsPerAssemblerInput, nodeData.BeaconsPerAssembler, 2);
            SetNud(ConstantBeaconInput, nodeData.BeaconsConst, 2);
            SetNud(NeighbourInput, nodeData.NeighbourCount, 2);
            ExtraProductivityInput.Value = Math.Min(ExtraProductivityInput.Maximum, (decimal)(nodeData.ExtraProductivity * 100));

            InitializeRates();
            SetupAssemblerOptions();

            //set these event handlers last - after we have set up all the values / settings
            LowPriorityCheckBox.IsCheckedChanged += LowPriorityCheckBox_CheckedChanged;
            KeyNodeCheckBox.IsCheckedChanged += KeyNodeCheckBox_CheckedChanged;
            KeyNodeTitleInput.TextChanged += KeyNodeTitleInput_TextChanged;

            FixedAssemblersOption.IsCheckedChanged += FixedAssemblerOption_CheckedChanged;
            FixedAssemblerInput.ValueChanged += FixedAssemblerInput_ValueChanged;
            NeighbourInput.ValueChanged += NeighbourInput_ValueChanged;
            ExtraProductivityInput.ValueChanged += ExtraProductivityInput_ValueChanged;
            BeaconCountInput.ValueChanged += BeaconInput_ValueChanged;
            BeaconsPerAssemblerInput.ValueChanged += BeaconInput_ValueChanged;
            ConstantBeaconInput.ValueChanged += BeaconInput_ValueChanged;

            QualitySelector.SelectionChanged += QualitySelector_SelectedIndexChanged;

            ApplyViewportBounds();
        }

        private static void SetNud(NumericUpDown nud, double value, int maxDecimals) {
            nud.Value = Math.Min(nud.Maximum, (decimal)value);
            UpdateDecimals(nud, maxDecimals);
        }

        private IQuality SelectedQuality => qualitySelectorIndexSet[Math.Max(0, QualitySelector.SelectedIndex)];

        //------------------------------------------------------------------------------------------------------layout (Designer port)

        private ScrollViewer InitializeComponent() {
            Background = Avalonia.Media.Brushes.Black;

            // rate options
            Grid rateOptions = MakeGrid("Auto,Auto,Auto,Auto,*", 3);
            rateOptions.Background = DarkBack;
            rateOptions.Children.Add(AssemblerRateLabel.At(0, 0, 2));
            rateOptions.Children.Add(AutoAssemblersOption.At(0, 2));
            rateOptions.Children.Add(FixedAssemblersOption.At(0, 3));
            rateOptions.Children.Add(FixedAssemblerInput.At(0, 4));
            rateOptions.Children.Add(KeyNodeCheckBox.At(1, 0));
            rateOptions.Children.Add(KeyNodeTitleLabel.At(1, 1));
            rateOptions.Children.Add(KeyNodeTitleInput.At(1, 2, 3));
            rateOptions.Children.Add(LowPriorityCheckBox.At(2, 0));
            rateOptions.Children.Add(QualitySelectorLabel.At(2, 1));
            rateOptions.Children.Add(QualitySelector.At(2, 2, 3));

            // assembler info
            Grid assemblerInfo = MakeGrid("Auto,Auto,*,Auto", 8);
            assemblerInfo.Margin = new Thickness(4, 0, 0, 0);
            assemblerInfo.Children.Add(AssemblerEnergyTitleLabel.At(0, 0));
            assemblerInfo.Children.Add(AssemblerEnergyPercentLabel.At(0, 1));
            assemblerInfo.Children.Add(AssemblerEnergyLabel.At(0, 2, 2));
            assemblerInfo.Children.Add(AssemblerSpeedTitleLabel.At(1, 0));
            assemblerInfo.Children.Add(AssemblerSpeedPercentLabel.At(1, 1));
            assemblerInfo.Children.Add(AssemblerSpeedLabel.At(1, 2, 2));
            assemblerInfo.Children.Add(AssemblerProductivityTitleLabel.At(2, 0));
            assemblerInfo.Children.Add(AssemblerProductivityPercentLabel.At(2, 1));
            assemblerInfo.Children.Add(AssemblerPollutionTitleLabel.At(3, 0));
            assemblerInfo.Children.Add(AssemblerPollutionPercentLabel.At(3, 1));
            assemblerInfo.Children.Add(AssemblerPollutionLabel.At(3, 2, 2));
            assemblerInfo.Children.Add(AssemblerQualityTitleLabel.At(4, 0));
            assemblerInfo.Children.Add(AssemblerQualityPercentLabel.At(4, 1));
            assemblerInfo.Children.Add(GeneratorTemperatureLabel.At(5, 0));
            assemblerInfo.Children.Add(GeneratorTemperatureRangeLabel.At(5, 1, 3));
            assemblerInfo.Children.Add(NeighboursLabel.At(6, 0, 3));
            assemblerInfo.Children.Add(NeighbourInput.At(6, 3));
            assemblerInfo.Children.Add(ExtraProductivityLabel.At(7, 0, 3));
            assemblerInfo.Children.Add(ExtraProductivityInput.At(7, 3));
            AssemblerPollutionLabel.IsVisible = false; //as in the original designer
            GeneratorTemperatureLabel.IsVisible = false;
            GeneratorTemperatureRangeLabel.IsVisible = false;

            AssemblerTitle.HorizontalAlignment = HorizontalAlignment.Stretch;
            AssemblerTitle.VerticalAlignment = VerticalAlignment.Stretch;
            FuelTitle.VerticalAlignment = VerticalAlignment.Stretch;
            Border assemblerIconBox = new() { Background = DarkBack, Child = SelectedAssemblerIcon };
            Border fuelIconBox = new() { Background = DarkBack, Child = SelectedFuelIcon };
            FuelOptionsPanel.Width = double.NaN;
            FuelOptionsPanel.HorizontalAlignment = HorizontalAlignment.Stretch;

            Grid assemblerTable = MakeGrid("Auto,*,Auto", 6);
            assemblerTable.Background = MidBack;
            assemblerTable.Children.Add(AssemblerTitle.At(0, 0, 2));
            assemblerTable.Children.Add(assemblerIconBox.At(0, 2));
            assemblerTable.Children.Add(AssemblerChoicePanel.At(1, 0));
            AssemblerChoicePanel.VerticalAlignment = VerticalAlignment.Top;
            assemblerTable.Children.Add(assemblerInfo.At(1, 1, 2));
            assemblerTable.Children.Add(FuelTitle.At(2, 0, 2));
            assemblerTable.Children.Add(fuelIconBox.At(2, 2));
            assemblerTable.Children.Add(FuelOptionsPanel.At(3, 0, 3));
            assemblerTable.Children.Add(AModulesLabel.At(4, 0));
            assemblerTable.Children.Add(AModuleOptionsLabel.At(4, 1, 2));
            assemblerTable.Children.Add(SelectedAModulesPanel.At(5, 0));
            assemblerTable.Children.Add(AModulesChoicePanel.At(5, 1, 2));
            fuelIconBox.Bind(IsVisibleProperty, SelectedFuelIcon.GetObservable(IsVisibleProperty));

            // beacon info
            BeaconInfoTable.ColumnDefinitions = new ColumnDefinitions("Auto,Auto");
            for (int i = 0; i < 5; i++) BeaconInfoTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            BeaconInfoTable.Margin = new Thickness(4, 0, 0, 0);
            BeaconInfoTable.Children.Add(Label("Energy:").At(0, 0));
            BeaconInfoTable.Children.Add(BeaconEnergyLabel.At(0, 1));
            BeaconInfoTable.Children.Add(Label("Modules:").At(1, 0));
            BeaconInfoTable.Children.Add(BeaconModuleCountLabel.At(1, 1));
            BeaconInfoTable.Children.Add(Label("Efficiency:").At(2, 0));
            BeaconInfoTable.Children.Add(BeaconEfficiencyLabel.At(2, 1));
            BeaconInfoTable.Children.Add(Label("#Beacons:").At(3, 0));
            BeaconInfoTable.Children.Add(TotalBeaconsLabel.At(3, 1));
            BeaconInfoTable.Children.Add(Label("Total Energy:").At(4, 0));
            BeaconInfoTable.Children.Add(TotalBeaconEnergyLabel.At(4, 1));

            BeaconValuesTable.ColumnDefinitions = new ColumnDefinitions("Auto,Auto");
            for (int i = 0; i < 3; i++) BeaconValuesTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            BeaconValuesTable.Children.Add(Label("# Beacons:").At(0, 0));
            BeaconValuesTable.Children.Add(BeaconCountInput.At(0, 1));
            BeaconValuesTable.Children.Add(Label("/Assembler:").At(1, 0));
            BeaconValuesTable.Children.Add(BeaconsPerAssemblerInput.At(1, 1));
            BeaconValuesTable.Children.Add(Label("Additional:").At(2, 0));
            BeaconValuesTable.Children.Add(ConstantBeaconInput.At(2, 1));
            ToolTip.SetTip(BeaconCountInput, "Beacons affecting each assembler (beacon effect)");
            ToolTip.SetTip(BeaconsPerAssemblerInput, "Beacons built per assembler (for the beacon count / energy)");
            ToolTip.SetTip(ConstantBeaconInput, "Additional beacons (constant)");

            BeaconTitle.VerticalAlignment = VerticalAlignment.Stretch;
            BeaconTable.ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto");
            for (int i = 0; i < 4; i++) BeaconTable.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            BeaconTable.Background = MidBack;
            BeaconTable.Margin = new Thickness(0, 3, 0, 0);
            BeaconTable.Children.Add(BeaconTitle.At(0, 0, 3));
            BeaconTable.Children.Add(new Border { Background = DarkBack, Child = SelectedBeaconIcon }.At(0, 3));
            BeaconTable.Children.Add(BeaconChoicePanel.At(1, 0));
            BeaconChoicePanel.VerticalAlignment = VerticalAlignment.Top;
            BeaconTable.Children.Add(BeaconInfoTable.At(1, 1));
            BeaconTable.Children.Add(BeaconValuesTable.At(1, 2, 2));
            BeaconTable.Children.Add(BModulesLabel.At(2, 0));
            BeaconTable.Children.Add(BModuleOptionsLabel.At(2, 1, 3));
            BeaconTable.Children.Add(SelectedBModulesPanel.At(3, 0));
            BeaconTable.Children.Add(BModulesChoicePanel.At(3, 1, 3));

            var main = new StackPanel { Orientation = Orientation.Vertical, Spacing = 3, Margin = new Thickness(3), Width = 520 };
            main.Children.Add(rateOptions);
            main.Children.Add(assemblerTable);
            main.Children.Add(BeaconTable);
            return Host(this, main);
        }

        public void ApplyViewportBounds() {
            ApplyViewport(this, viewportHost, myGraphViewer);
            if (!viewerResizeAttached) {
                viewerResizeAttached = true;
                AttachViewerResize(this, viewportHost, myGraphViewer);
            }
        }

        private void RefreshViewportLayout() => ApplyViewportBounds();

        //------------------------------------------------------------------------------------------------------logic

        private void InitializeRates() {
            if (nodeData.RateType == RateType.Auto) {
                AutoAssemblersOption.IsChecked = true;
                FixedAssemblerInput.IsEnabled = false;
                FixedAssemblerInput.Value = Math.Min(FixedAssemblerInput.Maximum, (decimal)nodeData.ActualSetValue);
            } else {
                FixedAssemblersOption.IsChecked = true;
                FixedAssemblerInput.IsEnabled = true;
                FixedAssemblerInput.Value = Math.Min(FixedAssemblerInput.Maximum, (decimal)nodeData.DesiredSetValue);
            }
            UpdateDecimals(FixedAssemblerInput);
        }

        private void SetupAssemblerOptions() {
            if (nodeData.BaseRecipe is not { Recipe: IRecipe baseRecipe })
                return;

            AssemblerChoicePanel.Clear();
            AssemblerOptions.Clear();
            foreach (IAssembler assembler in baseRecipe.Assemblers.Where(a => a.Enabled)) {
                IconButton button = InitializeBaseButton(assembler, SelectedQuality);
                button.Clicked += AssemblerButton_Click;
                AssemblerChoicePanel.Add(button);
                AssemblerOptions.Add(button);
            }

            UpdateAssembler();
        }

        private void UpdateAssembler() {
            //assembler button colors
            foreach (IconButton abutton in AssemblerOptions)
                if (abutton.Tag is IAssembler asm)
                    abutton.Fill = (asm == nodeData.SelectedAssembler.Assembler && SelectedQuality == nodeData.SelectedAssembler.Quality) ? SelectedColor : (asm.IsMissing || !asm.Available) ? ErrorColor : NormalColor;

            //neighbour count panel
            bool isReactor = nodeData.SelectedAssembler.Assembler.EntityType == EntityType.Reactor;
            NeighbourInput.IsVisible = isReactor;
            NeighboursLabel.IsVisible = isReactor;

            //extra productivity bonus panel
            bool hideExtraProductivity = nodeData.BaseRecipe is { Recipe: IRecipe productivityRecipe } && !productivityRecipe.HasProductivityResearch && (nodeData.SelectedAssembler.Assembler.EntityType != EntityType.Miner && !myGraphViewer.Graph.EnableExtraProductivityForNonMiners);
            ExtraProductivityInput.IsVisible = !hideExtraProductivity;
            ExtraProductivityLabel.IsVisible = !hideExtraProductivity;

            //fuel panel
            FuelTitle.IsVisible = nodeData.SelectedAssembler.Assembler.IsBurner;
            SelectedFuelIcon.IsVisible = nodeData.SelectedAssembler.Assembler.IsBurner;
            FuelOptionsPanel.IsVisible = nodeData.SelectedAssembler.Assembler.IsBurner;
            SetupFuelOptions();

            //modules panel
            List<IModule> moduleOptions = GetAssemblerModuleOptions();
            bool showModules = nodeData.SelectedAssembler.Assembler.ModuleSlots > 0 && moduleOptions.Count > 0;
            AModulesLabel.IsVisible = showModules;
            AModuleOptionsLabel.IsVisible = showModules;
            SelectedAModulesPanel.IsVisible = showModules;
            AModulesChoicePanel.IsVisible = showModules;
            SetupAssemblerModuleOptions();

            //beacon panel
            SetupBeaconOptions();
            BeaconTable.IsVisible = (BeaconOptions.Count != 0);
            RefreshViewportLayout();
        }

        private void SetupFuelOptions() {
            var fuels = nodeData.SelectedAssembler.Assembler.Fuels.Where(f => f.ProductionRecipes.Any(r => r.Enabled && r.Assemblers.Any(a => a.Enabled))).ToList();

            FuelOptionsPanel.Clear();
            FuelOptions.Clear();
            foreach (IItem fuel in fuels) {
                IconButton button = InitializeBaseButton(fuel, panelCache.DefaultQuality);
                button.Clicked += FuelButton_Click;
                FuelOptionsPanel.Add(button);
                FuelOptions.Add(button);
            }

            UpdateFuel();
        }

        private void UpdateFuel() {
            foreach (IconButton fbutton in FuelOptions)
                if (fbutton.Tag is IItem item)
                    fbutton.Fill = (item == nodeData.Fuel) ? SelectedColor : (item.IsMissing || !item.Available || !item.ProductionRecipes.Any(r => r.Available && r.Assemblers.Any(a => a.Available))) ? ErrorColor : NormalColor;

            FuelTitle.Text = string.Format(DisplayCulture.Format, "Fuel: {0}", nodeData.Fuel == null ? "-none-" : nodeData.Fuel.FriendlyName);
            SelectedFuelIcon.Source = IconImages.ToAvalonia(nodeData.Fuel?.Icon);

            UpdateAssemblerInfo();
        }

        private void SetupAssemblerModuleOptions() {
            List<IModule> moduleOptions = GetAssemblerModuleOptions();

            AModulesChoicePanel.Clear();
            AModuleOptions.Clear();
            for (int i = 0; i < moduleOptions.Count; i++) {
                IconButton button = InitializeBaseButton(moduleOptions[i], SelectedQuality);
                if (!moduleOptions[i].Available)
                    button.Fill = ErrorColor;
                button.Clicked += AModuleOptionButton_Click;
                AModulesChoicePanel.Add(button);
                AModuleOptions.Add(button);
            }

            UpdateAssemblerModules();
        }

        private void UpdateAssemblerModules() {
            foreach (IconButton mbutton in AModuleOptions)
                mbutton.Active = nodeData.AssemblerModules.Count < nodeData.SelectedAssembler.Assembler.ModuleSlots;

            List<IModule> moduleOptions = nodeData.BaseRecipe is { Recipe: IRecipe assemblerRecipe }
                ? [.. assemblerRecipe.AssemblerModules.Intersect(nodeData.SelectedAssembler.Assembler.Modules).OrderBy(m => m.LFriendlyName)]
                : [];

            SelectedAModulesPanel.Clear();
            AssemblerModules.Clear();
            for (int i = 0; i < nodeData.AssemblerModules.Count; i++) {
                IconButton button = InitializeBaseButton(nodeData.AssemblerModules[i].Module, nodeData.AssemblerModules[i].Quality);
                if (nodeData.AssemblerModules[i].Module.IsMissing || !nodeData.AssemblerModules[i].Module.Available || !nodeData.AssemblerModules[i].Module.Enabled || !moduleOptions.Contains(nodeData.AssemblerModules[i].Module) || i >= nodeData.SelectedAssembler.Assembler.ModuleSlots)
                    button.Fill = ErrorColor;
                button.Clicked += AModuleButton_Click;
                SelectedAModulesPanel.Add(button);
                AssemblerModules.Add(button);
            }

            AModulesLabel.Text = string.Format(DisplayCulture.Format, "Modules ({0}/{1}):", nodeData.AssemblerModules.Count, nodeData.SelectedAssembler.Assembler.ModuleSlots);
            UpdateAssemblerInfo();
        }

        private void SetupBeaconOptions() {
            if (nodeData.BaseRecipe is not { Recipe: IRecipe beaconHostRecipe })
                return;

            var moduleOptions = beaconHostRecipe.BeaconModules.ToList();

            BeaconChoicePanel.Clear();
            BeaconOptions.Clear();
            if (nodeData.SelectedAssembler.Assembler.AllowBeacons) {
                foreach (IBeacon beacon in panelCache.Beacons.Values.Where(b => b.Enabled)) {
                    if (!moduleOptions.Any(m => beacon.Modules.Contains(m)))
                        continue;

                    IconButton button = InitializeBaseButton(beacon, SelectedQuality);
                    button.Clicked += BeaconButton_Click;
                    BeaconChoicePanel.Add(button);
                    BeaconOptions.Add(button);
                }
            }

            UpdateBeacon();
        }

        private void UpdateBeacon() {
            foreach (IconButton bbutton in BeaconOptions)
                if (bbutton.Tag is IBeacon bcn && nodeData.SelectedBeacon is { Beacon: IBeacon selectedBeacon, Quality: IQuality selectedBeaconQuality })
                    bbutton.Fill = (bcn == selectedBeacon && SelectedQuality == selectedBeaconQuality) ? SelectedColor : (bcn.IsMissing || !bcn.Available) ? ErrorColor : NormalColor;
                else if (bbutton.Tag is IBeacon unselectedBcn)
                    bbutton.Fill = (unselectedBcn.IsMissing || !unselectedBcn.Available) ? ErrorColor : NormalColor;

            //modules panel
            List<IModule> moduleOptions = GetBeaconModuleOptions();
            bool showModules = nodeData.SelectedBeacon is { Beacon: IBeacon beaconForModules } && beaconForModules.ModuleSlots > 0 && moduleOptions.Count > 0;

            BeaconValuesTable.IsVisible = nodeData.SelectedBeacon;
            BeaconInfoTable.IsVisible = nodeData.SelectedBeacon;

            BModulesLabel.IsVisible = showModules;
            BModuleOptionsLabel.IsVisible = showModules;
            SelectedBModulesPanel.IsVisible = showModules;
            BModulesChoicePanel.IsVisible = showModules;
            SetupBeaconModuleOptions();

            //beacon values
            if (nodeData.SelectedBeacon)
                SetBeaconValues(true);
        }

        private void SetupBeaconModuleOptions() {
            List<IModule> moduleOptions = GetBeaconModuleOptions();

            BModulesChoicePanel.Clear();
            BModuleOptions.Clear();
            for (int i = 0; i < moduleOptions.Count; i++) {
                IconButton button = InitializeBaseButton(moduleOptions[i], SelectedQuality);
                if (!moduleOptions[i].Available)
                    button.Fill = ErrorColor;
                button.Clicked += BModuleOptionButton_Click;
                BModulesChoicePanel.Add(button);
                BModuleOptions.Add(button);
            }

            UpdateBeaconModules();
        }

        private void UpdateBeaconModules() {
            int moduleSlots = nodeData.SelectedBeacon is { Beacon: IBeacon beaconForSlots } ? beaconForSlots.ModuleSlots : 0;
            foreach (IconButton mbutton in BModuleOptions)
                mbutton.Active = nodeData.BeaconModules.Count < moduleSlots;

            List<IModule> moduleOptions = GetBeaconModuleOptions();

            SelectedBModulesPanel.Clear();
            BeaconModules.Clear();
            for (int i = 0; i < nodeData.BeaconModules.Count; i++) {
                IconButton button = InitializeBaseButton(nodeData.BeaconModules[i].Module, nodeData.BeaconModules[i].Quality);
                if (nodeData.BeaconModules[i].Module.IsMissing || !nodeData.BeaconModules[i].Module.Available || !nodeData.BeaconModules[i].Module.Enabled || !moduleOptions.Contains(nodeData.BeaconModules[i].Module) || i >= moduleSlots)
                    button.Fill = ErrorColor;
                button.Clicked += BModuleButton_Click;
                SelectedBModulesPanel.Add(button);
                BeaconModules.Add(button);
            }

            BModulesLabel.Text = string.Format(DisplayCulture.Format, "Modules ({0}/{1}):", nodeData.BeaconModules.Count, moduleSlots);

            UpdateBeaconInfo();
            UpdateAssemblerInfo(); //for the impact of the beacon
        }

        private void UpdateAssemblerInfo() {
            AssemblerRateLabel.Text = string.Format(DisplayCulture.Format, "# of {0}:", nodeData.SelectedAssembler.Assembler.GetEntityTypeName(true));
            AssemblerTitle.Text = string.Format(DisplayCulture.Format, "{0}: {1}", nodeData.SelectedAssembler.Assembler.GetEntityTypeName(false), nodeData.SelectedAssembler.Assembler.FriendlyName);
            SelectedAssemblerIcon.Source = IconImages.ToAvalonia(nodeData.SelectedAssembler.Icon);

            AssemblerEnergyPercentLabel.Text = nodeData.GetConsumptionMultiplier().ToString("P0", DisplayCulture.Format);
            AssemblerSpeedPercentLabel.Text = nodeData.GetSpeedMultiplier().ToString("P0", DisplayCulture.Format);
            AssemblerProductivityPercentLabel.Text = nodeData.GetProductivityMultiplier().ToString("P0", DisplayCulture.Format);
            AssemblerPollutionPercentLabel.Text = nodeData.GetPollutionMultiplier().ToString("P0", DisplayCulture.Format);
            AssemblerQualityPercentLabel.Text = nodeData.GetQualityMultiplier().ToString("P0", DisplayCulture.Format);

            bool isAssembler = (nodeData.SelectedAssembler.Assembler.EntityType == EntityType.Assembler || nodeData.SelectedAssembler.Assembler.EntityType == EntityType.Miner || nodeData.SelectedAssembler.Assembler.EntityType == EntityType.OffshorePump);
            AssemblerSpeedTitleLabel.IsVisible = isAssembler;
            AssemblerSpeedLabel.IsVisible = isAssembler;
            AssemblerSpeedPercentLabel.IsVisible = isAssembler;
            AssemblerProductivityTitleLabel.IsVisible = isAssembler;
            AssemblerProductivityPercentLabel.IsVisible = isAssembler;
            AssemblerPollutionTitleLabel.IsVisible = isAssembler;
            AssemblerPollutionPercentLabel.IsVisible = isAssembler;
            AssemblerQualityTitleLabel.IsVisible = isAssembler;
            AssemblerQualityPercentLabel.IsVisible = isAssembler;

            bool isGenerator = nodeData.SelectedAssembler.Assembler.EntityType == EntityType.Generator;
            GeneratorTemperatureLabel.IsVisible = isGenerator;
            GeneratorTemperatureRangeLabel.IsVisible = isGenerator;

            AssemblerSpeedLabel.Text = string.Format(DisplayCulture.Format, "{0} ({1} crafts / {2})", nodeData.GetAssemblerSpeed().ToString("0.##", DisplayCulture.Format), nodeData.GetTotalCrafts() < 1 ? nodeData.GetTotalCrafts().ToString("0.####", DisplayCulture.Format) : nodeData.GetTotalCrafts().ToString("0.#", DisplayCulture.Format), RateName);

            AssemblerEnergyLabel.Text = nodeData.SelectedAssembler.Assembler.IsBurner && nodeData.Fuel != null
                ? string.Format(DisplayCulture.Format, "{0} ({1} fuel / {2})", GraphicsStuff.DoubleToEnergy(nodeData.GetAssemblerEnergyConsumption(), "W"), GraphicsStuff.DoubleToString(nodeData.GetTotalAssemblerFuelConsumption()), RateName)
                : GraphicsStuff.DoubleToEnergy(nodeData.GetAssemblerEnergyConsumption(), "W");

            AssemblerPollutionLabel.Text = string.Format(DisplayCulture.Format, "{0} / min", (nodeData.GetAssemblerPollutionProduction() * 60).ToString("0.##", DisplayCulture.Format));

            if (isGenerator) {
                double minTemp = nodeData.GetGeneratorMinimumTemperature();
                double maxTemp = nodeData.GetGeneratorMaximumTemperature();
                double operationalTemp = nodeData.SelectedAssembler.Assembler.OperationTemperature;
                double effectivity = nodeData.GetGeneratorEffectivity();

                GeneratorTemperatureRangeLabel.Text = double.IsInfinity(maxTemp)
                    ? string.Format(DisplayCulture.Format, "min {0}°c  (optimal: {1}°c)", Math.Round(minTemp, 1).ToString("0.#", DisplayCulture.Format), Math.Round(operationalTemp, 1).ToString("0.#", DisplayCulture.Format))
                    : string.Format(DisplayCulture.Format, "{0}-{1}°c  (optimal: {2}°c)", Math.Round(minTemp, 1).ToString("0.#", DisplayCulture.Format), Math.Round(maxTemp, 1).ToString("0.#", DisplayCulture.Format), Math.Round(operationalTemp, 1).ToString("0.#", DisplayCulture.Format));

                AssemblerEnergyLabel.Text = GraphicsStuff.DoubleToEnergy(nodeData.GetGeneratorElectricalProduction(), "W");
                AssemblerEnergyPercentLabel.Text = effectivity.ToString("P0", DisplayCulture.Format);
            }
        }

        private void UpdateBeaconInfo() {
            if (nodeData.SelectedBeacon is { Beacon: IBeacon beacon, Quality: IQuality beaconQuality }) {
                BeaconTitle.Text = string.Format(DisplayCulture.Format, "Beacon: {0}", beacon.FriendlyName);
                SelectedBeaconIcon.Source = IconImages.ToAvalonia(nodeData.SelectedBeacon.Icon);
                BeaconEnergyLabel.Text = GraphicsStuff.DoubleToEnergy(nodeData.GetBeaconEnergyConsumption(), "W");
                BeaconModuleCountLabel.Text = beacon.ModuleSlots.ToString(DisplayCulture.Format);
                BeaconEfficiencyLabel.Text = beacon.GetBeaconEffectivity(beaconQuality, nodeData.BeaconCount).ToString("P0", DisplayCulture.Format);
                TotalBeaconEnergyLabel.Text = GraphicsStuff.DoubleToEnergy(nodeData.GetTotalBeaconElectricalConsumption(), "W");
            } else {
                BeaconTitle.Text = string.Format(DisplayCulture.Format, "Beacon: {0}", "-none-");
                SelectedBeaconIcon.Source = null;
                BeaconEnergyLabel.Text = "0J";
                BeaconModuleCountLabel.Text = "0";
                BeaconEfficiencyLabel.Text = "0%";
                TotalBeaconEnergyLabel.Text = "0J";
            }
            TotalBeaconsLabel.Text = nodeData.GetTotalBeacons().ToString(DisplayCulture.Format);
        }

        //------------------------------------------------------------------------------------------------------Helper functions

        private List<IModule> GetAssemblerModuleOptions() {
            return nodeData.SelectedAssembler.Assembler.AllowModules && nodeData.BaseRecipe is { Recipe: IRecipe recipe }
                ? [.. recipe.AssemblerModules.Intersect(nodeData.SelectedAssembler.Assembler.Modules).Where(m => m.Enabled).OrderBy(m => m.LFriendlyName)]
                : [];
        }

        private List<IModule> GetBeaconModuleOptions() {
            return nodeData.SelectedAssembler.Assembler.AllowBeacons && nodeData.SelectedBeacon is { Beacon: IBeacon beacon } && nodeData.BaseRecipe is { Recipe: IRecipe recipe }
                ? [.. recipe.BeaconModules.Intersect(beacon.Modules).Where(m => m.Enabled).OrderBy(m => m.LFriendlyName)]
                : [];
        }

        private IconButton InitializeBaseButton(IDataObjectBase obj, IQuality? quality) {
            IconBitmap? icon = quality == panelCache.DefaultQuality || quality is null ? obj.Icon : IconCacheProcessor.CombinedQualityIcon(obj.Icon, quality.Icon);
            string tip = obj is IItem fuel && obj is not IModule
                ? fuel.FriendlyName + "\nFuel value: " + GraphicsStuff.DoubleToEnergy(fuel.FuelValue, "J") //the only plain items in this panel are fuels
                : obj.FriendlyName;
            if (quality is not null && quality != panelCache.DefaultQuality)
                tip += "\n(" + quality.FriendlyName + ")";
            return new IconButton(icon, tip, CellSize) { Tag = obj };
        }

        //------------------------------------------------------------------------------------------------------Button clicks

        private void AssemblerButton_Click(IconButton b, MouseButtons button) {
            if (b.Tag is not IAssembler newAssembler || button != MouseButtons.Left)
                return;
            nodeController.SetAssembler(new AssemblerQualityPair(newAssembler, SelectedQuality));
            myGraphViewer.Graph.UpdateNodeValues();
            UpdateAssembler();
        }

        private void FuelButton_Click(IconButton b, MouseButtons button) {
            if (b.Tag is not IItem newFuel || button != MouseButtons.Left)
                return;
            nodeController.SetFuel(newFuel);
            myGraphViewer.Graph.UpdateNodeValues();
            UpdateFuel();
        }

        private void AModuleButton_Click(IconButton btn, MouseButtons button) {
            int index = AssemblerModules.IndexOf(btn);
            if (index < 0)
                return;

            if (button == MouseButtons.Left)
                nodeController.RemoveAssemblerModule(index);
            else if (button == MouseButtons.Right)
                nodeController.RemoveAssemblerModules(nodeData.AssemblerModules[index]);
            else
                return;

            myGraphViewer.Graph.UpdateNodeValues();
            UpdateAssemblerModules();
        }

        private void AModuleOptionButton_Click(IconButton btn, MouseButtons button) {
            if (btn.Tag is not IModule newModule)
                return;

            if (button == MouseButtons.Left)
                nodeController.AddAssemblerModule(new ModuleQualityPair(newModule, SelectedQuality));
            else if (button == MouseButtons.Right)
                nodeController.AddAssemblerModules(new ModuleQualityPair(newModule, SelectedQuality));
            else
                return;

            myGraphViewer.Graph.UpdateNodeValues();
            UpdateAssemblerModules();
        }

        private void BeaconButton_Click(IconButton b, MouseButtons button) {
            if (b.Tag is not IBeacon newBeacon || button != MouseButtons.Left)
                return;
            var newBeaconQP = new BeaconQualityPair(newBeacon, SelectedQuality);

            if (nodeData.SelectedBeacon == newBeaconQP)
                nodeController.ClearBeacon();
            else
                nodeController.SetBeacon(newBeaconQP);
            myGraphViewer.Graph.UpdateNodeValues();
            UpdateBeacon();
        }

        private void BModuleButton_Click(IconButton btn, MouseButtons button) {
            int index = BeaconModules.IndexOf(btn);
            if (index < 0)
                return;

            if (button == MouseButtons.Left)
                nodeController.RemoveBeaconModule(index);
            else if (button == MouseButtons.Right)
                nodeController.RemoveBeaconModules(nodeData.BeaconModules[index]);
            else
                return;

            myGraphViewer.Graph.UpdateNodeValues();
            UpdateBeaconModules();
        }

        private void BModuleOptionButton_Click(IconButton btn, MouseButtons button) {
            if (btn.Tag is not IModule newModule)
                return;

            if (button == MouseButtons.Left)
                nodeController.AddBeaconModule(new ModuleQualityPair(newModule, SelectedQuality));
            else if (button == MouseButtons.Right)
                nodeController.AddBeaconModules(new ModuleQualityPair(newModule, SelectedQuality));
            else
                return;

            myGraphViewer.Graph.UpdateNodeValues();
            UpdateBeaconModules();
        }

        //------------------------------------------------------------------------------------------------------Priority Checkbox
        private void LowPriorityCheckBox_CheckedChanged(object? sender, EventArgs e) {
            nodeController.SetPriority(LowPriorityCheckBox.IsChecked == true);
            myGraphViewer.Graph.UpdateNodeValues();
        }

        //------------------------------------------------------------------------------------------------------Rate input & keynode events

        private void SetFixedRate() {
            double value = (double)ValueOf(FixedAssemblerInput);
            if (nodeData.DesiredSetValue != value) {
                nodeController.SetDesiredSetValue(value);
                myGraphViewer.Graph.UpdateNodeValues();

                UpdateAssemblerInfo();
                UpdateBeaconInfo();
            }
        }

        private void FixedAssemblerOption_CheckedChanged(object? sender, EventArgs e) {
            bool isFixed = FixedAssemblersOption.IsChecked == true;
            FixedAssemblerInput.IsEnabled = isFixed;
            RateType updatedRateType = isFixed ? RateType.Manual : RateType.Auto;

            if (nodeData.RateType != updatedRateType) {
                nodeController.SetRateType(updatedRateType);
                nodeController.SetDesiredSetValue((double)ValueOf(FixedAssemblerInput));
                myGraphViewer.Graph.UpdateNodeValues();

                UpdateAssemblerInfo();
                UpdateBeaconInfo();
            }
        }

        private void FixedAssemblerInput_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e) {
            SetFixedRate();
            UpdateDecimals(FixedAssemblerInput, 2);
        }

        private void KeyNodeCheckBox_CheckedChanged(object? sender, EventArgs e) {
            nodeController.SetKeyNode(KeyNodeCheckBox.IsChecked == true);
            KeyNodeTitleLabel.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.Text = nodeData.KeyNodeTitle;
            myGraphViewer.Invalidate();
            RefreshViewportLayout();
        }

        private void KeyNodeTitleInput_TextChanged(object? sender, TextChangedEventArgs e) {
            nodeController.SetKeyNodeTitle(KeyNodeTitleInput.Text ?? "");
            myGraphViewer.Invalidate();
        }

        //------------------------------------------------------------------------------------------------------assembler neighbour bonus input events

        private void SetNeighbourBonus() {
            double value = (double)ValueOf(NeighbourInput);
            if (nodeData.NeighbourCount != value) {
                nodeController.SetNeighbourCount(value);
                myGraphViewer.Graph.UpdateNodeValues();

                UpdateAssemblerInfo();
            }
        }

        private void NeighbourInput_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e) {
            SetNeighbourBonus();
            UpdateDecimals(NeighbourInput, 2);
        }

        //------------------------------------------------------------------------------------------------------assembler extra productivity input events

        private void SetExtraProductivityBonus() {
            double value = (double)ValueOf(ExtraProductivityInput) / 100;
            if (nodeData.ExtraProductivity != value) {
                nodeController.SetExtraProductivityBonus(value);
                myGraphViewer.Graph.UpdateNodeValues();

                UpdateAssemblerInfo();
            }
        }

        private void ExtraProductivityInput_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e) => SetExtraProductivityBonus();

        //------------------------------------------------------------------------------------------------------beacon input events

        private void SetBeaconValues(bool graphUpdateRequired) {
            double count = (double)ValueOf(BeaconCountInput), perAssembler = (double)ValueOf(BeaconsPerAssemblerInput), constant = (double)ValueOf(ConstantBeaconInput);
            if (nodeData.BeaconCount != count || nodeData.BeaconsPerAssembler != perAssembler || nodeData.BeaconsConst != constant) {
                nodeController.SetBeaconCount(count);
                nodeController.SetBeaconsPerAssembler(perAssembler);
                nodeController.SetBeaconsCont(constant);

                if (graphUpdateRequired)
                    myGraphViewer.Graph.UpdateNodeValues(); //only graph update worthy change is the # of beacons. the others arent as important

                UpdateAssemblerInfo();
                UpdateBeaconInfo();
            }
        }

        private void BeaconInput_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e) {
            if (sender is not NumericUpDown nud)
                return;
            SetBeaconValues(sender == BeaconCountInput);
            UpdateDecimals(nud, 2);
        }

        private void QualitySelector_SelectedIndexChanged(object? sender, SelectionChangedEventArgs e) {
            if (QualitySelector.SelectedIndex < 0)
                return;
            SetupAssemblerOptions();
            SetupAssemblerModuleOptions();
            SetupBeaconOptions();
            SetupBeaconModuleOptions();

            myGraphViewer.Graph.DefaultAssemblerQuality = SelectedQuality;
            RefreshViewportLayout();
        }

        // ---- debug / verification helpers (used by EditPanelDebugActions)
        internal IReadOnlyList<IconButton> DebugAssemblerOptions => AssemblerOptions;
        internal IReadOnlyList<IconButton> DebugAssemblerModuleOptions => AModuleOptions;
        internal IReadOnlyList<IconButton> DebugBeaconOptions => BeaconOptions;
        internal IReadOnlyList<IconButton> DebugBeaconModuleOptions => BModuleOptions;
        internal IReadOnlyList<IconButton> DebugFuelOptions => FuelOptions;
        internal NumericUpDown DebugBeaconCountInput => BeaconCountInput;
        internal RadioButton DebugFixedOption => FixedAssemblersOption;
        internal NumericUpDown DebugFixedInput => FixedAssemblerInput;
        internal ComboBox DebugQualitySelector => QualitySelector;
        internal IRecipeNodeViewModel DebugNode => nodeData;
    }
}
