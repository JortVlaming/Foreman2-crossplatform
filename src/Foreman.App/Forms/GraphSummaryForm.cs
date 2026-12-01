using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Foreman.Controls;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Foreman {
    public partial class GraphSummaryForm : ModalWindow {
        protected class ItemCounter(double i, double iu, double o, double ou, double oo, double p, double c) {
            public double Input { get; set; } = i; public double InputUnlinked { get; set; } = iu; public double Output { get; set; } = o; public double OutputUnlinked { get; set; } = ou; public double OutputOverflow { get; set; } = oo; public double Production { get; set; } = p; public double Consumption { get; set; } = c;
        }

        /// <summary>One table cell (replaces ListViewItem.ListViewSubItem): display text + optional sort tag.</summary>
        private sealed class SubItem(string text, object? tag = null) {
            public string Text { get; set; } = text;
            public object? Tag { get; set; } = tag;
        }

        /// <summary>One table row (replaces the WinForms ListViewItem). SubItems[0] is the first column (= <see cref="Text"/>).</summary>
        private sealed class SummaryRow {
            public List<SubItem> SubItems { get; } = [new SubItem(string.Empty)];
            public string Text { get => SubItems[0].Text; set => SubItems[0].Text = value; }
            public string Name { get; set; } = string.Empty; //key
            public object? Tag { get; set; }
            public IconBitmap? Icon { get; set; }
            public IBrush? BackColor { get; set; }

            public Avalonia.Media.Imaging.Bitmap? IconImage => IconImages.ToAvalonia(Icon ?? DataCache.UnknownIcon);
            private string Cell(int i) => i < SubItems.Count ? SubItems[i].Text : string.Empty;
            public string C0 => Cell(0);
            public string C1 => Cell(1);
            public string C2 => Cell(2);
            public string C3 => Cell(3);
            public string C4 => Cell(4);
            public string C5 => Cell(5);
            public string C6 => Cell(6);
            public string C7 => Cell(7);
        }

        private readonly List<SummaryRow> unfilteredAssemblerList;
        private readonly List<SummaryRow> unfilteredMinerList;
        private readonly List<SummaryRow> unfilteredPowerList;
        private readonly List<SummaryRow> unfilteredBeaconList;

        private readonly List<SummaryRow> unfilteredItemsList;
        private readonly List<SummaryRow> unfilteredFluidsList;

        private readonly List<SummaryRow> unfilteredKeyNodesList;

        private readonly List<SummaryRow> filteredAssemblerList;
        private readonly List<SummaryRow> filteredMinerList;
        private readonly List<SummaryRow> filteredPowerList;
        private readonly List<SummaryRow> filteredBeaconList;

        private readonly List<SummaryRow> filteredItemsList;
        private readonly List<SummaryRow> filteredFluidsList;

        private readonly List<SummaryRow> filteredKeyNodesList;

        private readonly Dictionary<DataGrid, int> lastSortOrder; //int is +ve if sorted down, -ve if sorted up, |value| is the column # (starts from 1 due to 0 not having a sign) of the sort.

        private readonly string rateString;

        private static readonly IBrush? AvailableObjectColor = null; // default (theme) row background
        private static readonly IBrush UnavailableObjectColor = new SolidColorBrush(Colors.Pink);

        private static readonly FilePickerFileType CsvType = new("CSV (*.csv)") { Patterns = ["*.csv"], MimeTypes = ["text/csv"] };

        public GraphSummaryForm(ProductionGraphSession session, string rateString)
            : this(session.View.Nodes, rateString) {
        }

        public GraphSummaryForm(IEnumerable<INodeViewModel> nodes, string rateString) {
            InitializeComponent();

            unfilteredAssemblerList = [];
            unfilteredMinerList = [];
            unfilteredPowerList = [];
            unfilteredBeaconList = [];
            unfilteredItemsList = [];
            unfilteredFluidsList = [];
            unfilteredKeyNodesList = [];

            filteredAssemblerList = [];
            filteredMinerList = [];
            filteredPowerList = [];
            filteredBeaconList = [];
            filteredItemsList = [];
            filteredFluidsList = [];
            filteredKeyNodesList = [];

            lastSortOrder = new Dictionary<DataGrid, int> {
                { AssemblerListView, 2 },
                { MinerListView, 2 },
                { PowerListView, 2 },
                { BeaconListView, 2 },
                { IItemsListView, 1 },
                { IFluidsListView, 1 },
                { KeyNodesListView, 1 }
            };

            if (IItemsTabPage.Header is TextBlock itemsHeader)
                itemsHeader.Text += " ( per " + rateString + ")";
            this.rateString = rateString;

            List<INodeViewModel> nodeList = nodes.ToList();
            IEnumerable<RecipeNodeViewModel> recipeNodes = nodeList.OfType<RecipeNodeViewModel>();

            //lists
            LoadUnfilteredSelectedAssemblerList(recipeNodes.Where(r => r.SelectedAssembler.Assembler.EntityType == EntityType.Assembler), unfilteredAssemblerList);
            LoadUnfilteredSelectedAssemblerList(recipeNodes.Where(r => r.SelectedAssembler.Assembler.EntityType == EntityType.Miner || r.SelectedAssembler.Assembler.EntityType == EntityType.OffshorePump), unfilteredMinerList);
            LoadUnfilteredSelectedAssemblerList(recipeNodes.Where(r => r.SelectedAssembler.Assembler.EntityType == EntityType.Boiler || r.SelectedAssembler.Assembler.EntityType == EntityType.BurnerGenerator || r.SelectedAssembler.Assembler.EntityType == EntityType.Generator || r.SelectedAssembler.Assembler.EntityType == EntityType.Reactor), unfilteredPowerList);

            LoadUnfilteredBeaconList(recipeNodes.Where(r => r.SelectedBeacon), unfilteredBeaconList);

            LoadUnfilteredItemLists(nodeList, false, unfilteredItemsList);
            LoadUnfilteredItemLists(nodeList, true, unfilteredFluidsList);

            LoadUnfilteredKeyNodesList(nodeList.Where(n => n.KeyNode), unfilteredKeyNodesList);

            //building totals
            double buildingTotal = recipeNodes.Sum(n => Math.Ceiling(n.ActualSetValue));
            double beaconTotal = recipeNodes.Sum(n => n.GetTotalBeacons());
            BuildingCountLabel.Text += GraphicsStuff.DoubleToString(buildingTotal);
            BeaconCountLabel.Text += GraphicsStuff.DoubleToString(beaconTotal);

            //power totals
            double powerConsumption = recipeNodes.Sum(n => n.GetTotalAssemblerElectricalConsumption() + n.GetTotalBeaconElectricalConsumption());
            double powerProduction = recipeNodes.Sum(n => n.GetTotalGeneratorElectricalProduction());
            PowerConsumptionLabel.Text += GraphicsStuff.DoubleToEnergy(powerConsumption, "W");
            PowerProductionLabel.Text += GraphicsStuff.DoubleToEnergy(powerProduction, "W");
            if (powerConsumption > 0 && powerProduction > 0) {
                PowerNetLabel.IsVisible = true;
                PowerNetLabel.Text += GraphicsStuff.DoubleToEnergy(powerProduction - powerConsumption, "W");
            }

            //update filtered
            UpdateFilteredBuildingLists();
            UpdateFilteredItemsLists();
            UpdateFilteredKeyNodesList();
        }

        //-------------------------------------------------------------------------------------------------------Initial list initialization

        private static void LoadUnfilteredSelectedAssemblerList(IEnumerable<RecipeNodeViewModel> origin, List<SummaryRow> lviList) {
            var buildingCounters = new Dictionary<AssemblerQualityPair, int>();
            var buildingElectricalPower = new Dictionary<AssemblerQualityPair, Tuple<double, double>>(); //power for buildings, power for beacons)

            foreach (RecipeNodeViewModel rnode in origin) {
                if (buildingCounters.TryAdd(rnode.SelectedAssembler, 0))
                    buildingElectricalPower.Add(rnode.SelectedAssembler, new Tuple<double, double>(0, 0));
                buildingCounters[rnode.SelectedAssembler] += (int)Math.Ceiling(rnode.ActualSetValue); //should probably check the validity of ceiling in case of near correct (ex: 1.0001 assemblers should really be counted as 1 instead of 2)
                Tuple<double, double> oldValues = buildingElectricalPower[rnode.SelectedAssembler];
                buildingElectricalPower[rnode.SelectedAssembler] = new Tuple<double, double>(oldValues.Item1 + rnode.GetTotalGeneratorElectricalProduction() + rnode.GetTotalAssemblerElectricalConsumption(), oldValues.Item2 + rnode.GetTotalBeaconElectricalConsumption());
            }

            foreach (AssemblerQualityPair assembler in buildingCounters.Keys.OrderByDescending(a => a.Assembler.Available).ThenBy(a => a.Assembler.FriendlyName).ThenBy(a => a.Quality.Level).ThenBy(a => a.Quality.FriendlyName)) {
                var lvItem = new SummaryRow {
                    Icon = assembler.Icon,
                    Text = buildingCounters[assembler] >= 10000000 ? buildingCounters[assembler].ToString("0.##e0", DisplayCulture.Format) : buildingCounters[assembler].ToString("N0", DisplayCulture.Format),
                    Tag = assembler,
                    Name = assembler.Assembler.Name + ":" + assembler.Quality.Name, //key
                    BackColor = assembler.Assembler.Available ? AvailableObjectColor : UnavailableObjectColor,
                };
                lvItem.SubItems[0].Tag = (double)buildingCounters[assembler];
                lvItem.SubItems.Add(new SubItem(assembler.FriendlyName ?? string.Empty));
                lvItem.SubItems.Add(new SubItem(buildingElectricalPower[assembler].Item1 == 0 ? "-" : GraphicsStuff.DoubleToEnergy(buildingElectricalPower[assembler].Item1, "W"), buildingElectricalPower[assembler].Item1));
                lvItem.SubItems.Add(new SubItem(buildingElectricalPower[assembler].Item2 == 0 ? "-" : GraphicsStuff.DoubleToEnergy(buildingElectricalPower[assembler].Item2, "W"), buildingElectricalPower[assembler].Item2));
                lviList.Add(lvItem);
            }
        }

        private static void LoadUnfilteredBeaconList(IEnumerable<RecipeNodeViewModel> origin, List<SummaryRow> lviList) {
            var beaconCounters = new Dictionary<BeaconQualityPair, int>();

            foreach (RecipeNodeViewModel rnode in origin) {
                if (!rnode.SelectedBeacon)
                    continue;

                if (!beaconCounters.ContainsKey(rnode.SelectedBeacon))
                    beaconCounters[rnode.SelectedBeacon] = 0;
                beaconCounters[rnode.SelectedBeacon] += rnode.GetTotalBeacons();
            }

            List<(BeaconQualityPair Pair, IBeacon Beacon, IQuality Quality)> sortedBeacons = [];
            foreach (BeaconQualityPair pair in beaconCounters.Keys) {
                if (pair is { Beacon: IBeacon beaconEntity, Quality: IQuality qualityEntity })
                    sortedBeacons.Add((pair, beaconEntity, qualityEntity));
            }
            sortedBeacons.Sort((a, b) => {
                int result = b.Beacon.Available.CompareTo(a.Beacon.Available);
                if (result != 0)
                    return result;
                result = string.Compare(a.Beacon.FriendlyName, b.Beacon.FriendlyName, StringComparison.Ordinal);
                if (result != 0)
                    return result;
                result = a.Quality.Level.CompareTo(b.Quality.Level);
                return result != 0 ? result : string.Compare(a.Quality.FriendlyName, b.Quality.FriendlyName, StringComparison.Ordinal);
            });

            foreach ((BeaconQualityPair beacon, IBeacon beaconEntity, IQuality qualityEntity) in sortedBeacons) {
                var lvItem = new SummaryRow {
                    Icon = beacon.Icon,
                    Text = beaconCounters[beacon].ToString(DisplayCulture.Format),
                    Tag = beacon,
                    Name = beaconEntity.Name + ":" + qualityEntity.Name, //key
                    BackColor = beaconEntity.Available ? AvailableObjectColor : UnavailableObjectColor,
                };
                lvItem.SubItems[0].Tag = (double)beaconCounters[beacon];
                lvItem.SubItems.Add(new SubItem(beacon.FriendlyName ?? string.Empty));
                double beaconPowerConsumption = beaconCounters[beacon] * (beaconEntity.GetEnergyConsumption(qualityEntity) + beaconEntity.GetEnergyDrain());  //QUALITY UPDATE REQUIRED
                lvItem.SubItems.Add(new SubItem(beaconCounters[beacon] == 0 ? "-" : GraphicsStuff.DoubleToEnergy(beaconPowerConsumption, "W"), beaconPowerConsumption));
                lviList.Add(lvItem);
            }
        }

        private static void LoadUnfilteredItemLists(IEnumerable<INodeViewModel> nodes, bool fluids, List<SummaryRow> lviList) {
            //NOTE: throughput is initially calculatated as all non-overflow linked input & output of each recipe node. At the end we will add
            var itemCounters = new Dictionary<ItemQualityPair, ItemCounter>();

            foreach (INodeViewModel node in nodes) {
                if (node is RecipeNodeViewModel) {
                    foreach (ItemQualityPair input in node.Inputs.Where(i => fluids.Equals(i.Item is IFluid))) {
                        if (!itemCounters.ContainsKey(input))
                            itemCounters.Add(input, new ItemCounter(0, 0, 0, 0, 0, 0, 0));

                        double consumeRate = node.GetConsumeRate(input);
                        if (consumeRate > 0) {
                            if (!node.InputLinks.Any(l => l.Item == input))
                                itemCounters[input].InputUnlinked += consumeRate;
                            else
                                itemCounters[input].Consumption += consumeRate;
                        }
                    }

                    foreach (ItemQualityPair output in node.Outputs.Where(i => fluids.Equals(i.Item is IFluid))) {
                        if (!itemCounters.ContainsKey(output))
                            itemCounters.Add(output, new ItemCounter(0, 0, 0, 0, 0, 0, 0));

                        double supplyRate = node.GetSupplyRate(output);
                        bool isOverProduced = node.IsOverproducing(output);
                        double supplyUsedRate = isOverProduced ? node.GetSupplyUsedRate(output) : supplyRate;

                        if (supplyRate > 0) {
                            if (!node.OutputLinks.Any(l => l.Item == output))
                                itemCounters[output].OutputUnlinked += supplyRate;

                            itemCounters[output].Production += supplyRate;
                            if (isOverProduced)
                                itemCounters[output].OutputOverflow += supplyRate - supplyUsedRate;
                        }
                    }
                } else if (node is ISupplierNodeViewModel sNode && fluids.Equals(sNode.SuppliedItem.Item is IFluid)) {
                    if (!itemCounters.ContainsKey(sNode.SuppliedItem))
                        itemCounters.Add(sNode.SuppliedItem, new ItemCounter(0, 0, 0, 0, 0, 0, 0));
                    itemCounters[sNode.SuppliedItem].Input += sNode.ActualRate;
                } else if (node is IConsumerNodeViewModel cNode && fluids.Equals(cNode.ConsumedItem.Item is IFluid)) {
                    if (!itemCounters.ContainsKey(cNode.ConsumedItem))
                        itemCounters.Add(cNode.ConsumedItem, new ItemCounter(0, 0, 0, 0, 0, 0, 0));
                    itemCounters[cNode.ConsumedItem].Output += cNode.ActualRate;
                }
            }

            List<(ItemQualityPair Pair, IItem Item, IQuality Quality)> sortedItems = [];
            foreach (ItemQualityPair pair in itemCounters.Keys) {
                if (pair is { Item: IItem itemEntity, Quality: IQuality qualityEntity })
                    sortedItems.Add((pair, itemEntity, qualityEntity));
            }
            sortedItems.Sort((a, b) => {
                int result = string.Compare(a.Item.FriendlyName, b.Item.FriendlyName, StringComparison.Ordinal);
                if (result != 0)
                    return result;
                result = a.Quality.Level.CompareTo(b.Quality.Level);
                return result != 0 ? result : string.Compare(a.Quality.FriendlyName, b.Quality.FriendlyName, StringComparison.Ordinal);
            });

            static SubItem Cell(double value) => new(value == 0 ? "-" : GraphicsStuff.DoubleToString(value), value);

            foreach ((ItemQualityPair item, IItem itemEntity, IQuality qualityEntity) in sortedItems) {
                ItemCounter counter = itemCounters[item];
                var lvItem = new SummaryRow {
                    Icon = item.Icon,
                    Text = item.FriendlyName ?? string.Empty,
                    Tag = item,
                    Name = itemEntity.Name + ":" + qualityEntity.Name, //key
                    BackColor = itemEntity.Available ? AvailableObjectColor : UnavailableObjectColor,
                };
                lvItem.SubItems.Add(Cell(counter.Input));
                lvItem.SubItems.Add(Cell(counter.InputUnlinked));
                lvItem.SubItems.Add(Cell(counter.Output));
                lvItem.SubItems.Add(Cell(counter.OutputUnlinked));
                lvItem.SubItems.Add(Cell(counter.OutputOverflow));
                lvItem.SubItems.Add(Cell(counter.Production));
                lvItem.SubItems.Add(Cell(counter.Consumption));
                lviList.Add(lvItem);
            }
        }

        private static void LoadUnfilteredKeyNodesList(IEnumerable<INodeViewModel> origin, List<SummaryRow> lviList) {
            foreach (INodeViewModel node in origin) {
                IconBitmap? icon;
                string? nodeText;
                string nodeType;
                if (node is IConsumerNodeViewModel cNode) {
                    icon = cNode.ConsumedItem.Icon;
                    nodeText = cNode.ConsumedItem.FriendlyName;
                    nodeType = "Consumer";
                } else if (node is ISupplierNodeViewModel sNode) {
                    icon = sNode.SuppliedItem.Icon;
                    nodeText = sNode.SuppliedItem.FriendlyName;
                    nodeType = "Supplier";
                } else if (node is IPassthroughNodeViewModel pNode) {
                    icon = pNode.PassthroughItem.Icon;
                    nodeText = pNode.PassthroughItem.FriendlyName;
                    nodeType = "Passthrough";
                } else if (node is RecipeNodeViewModel rNode) {
                    icon = rNode.BaseRecipe.Icon;
                    nodeText = rNode.BaseRecipe.FriendlyName;
                    nodeType = "Recipe";
                } else if (node is ISpoilNodeViewModel spNode) {
                    icon = spNode.InputItem.Icon;
                    nodeText = spNode.InputItem.FriendlyName + " spoiling";
                    nodeType = "Spoil";
                } else if (node is IPlantNodeViewModel plNode) {
                    icon = plNode.Seed.Icon;
                    nodeText = plNode.Seed.FriendlyName + " planting";
                    nodeType = "Plant";
                } else
                    continue;

                var lvItem = new SummaryRow {
                    Icon = icon,
                    Text = nodeType,
                    Tag = node,
                    Name = nodeText ?? string.Empty, //key
                    BackColor = AvailableObjectColor,
                };
                lvItem.SubItems.Add(new SubItem(nodeText ?? string.Empty));
                lvItem.SubItems.Add(new SubItem(node.KeyNodeTitle ?? string.Empty));

                if (node is RecipeNodeViewModel rrNode) {
                    lvItem.SubItems.Add(new SubItem("-", (double)0));
                    lvItem.SubItems.Add(new SubItem(GraphicsStuff.DoubleToString(rrNode.ActualSetValue), rrNode.ActualSetValue));
                } else {
                    lvItem.SubItems.Add(new SubItem(GraphicsStuff.DoubleToString(node.ActualRate), node.ActualRate));
                    lvItem.SubItems.Add(new SubItem("-", (double)0));
                }
                lviList.Add(lvItem);
            }
        }

        //-------------------------------------------------------------------------------------------------------Filter functions

        /// <summary>
        /// Summary list rows store value-type tags (e.g. AssemblerQualityPair, ItemQualityPair), not IDataObjectBase.
        /// Match the filter against visible text (primary column + subitems).
        /// </summary>
        private static bool RowContainsFilter(SummaryRow lvItem, string filterLower) {
            if (string.IsNullOrEmpty(filterLower))
                return true;
            for (int i = 0; i < lvItem.SubItems.Count; i++) {
                if (lvItem.SubItems[i].Text.Contains(filterLower, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static void ShowRows(DataGrid owner, List<SummaryRow> filteredList) {
            owner.ItemsSource = filteredList.ToList(); // new instance -> grid refreshes
        }

        private void UpdateFilteredBuildingLists() {
            UpdateFilteredBuildingList(unfilteredAssemblerList, filteredAssemblerList, AssemblerListView);
            UpdateFilteredBuildingList(unfilteredMinerList, filteredMinerList, MinerListView);
            UpdateFilteredBuildingList(unfilteredPowerList, filteredPowerList, PowerListView);
            UpdateFilteredBuildingList(unfilteredBeaconList, filteredBeaconList, BeaconListView);
        }

        private void UpdateFilteredBuildingList(List<SummaryRow> unfilteredList, List<SummaryRow> filteredList, DataGrid owner) {
            string filterString = (BuildingsFilterTextBox.Text ?? string.Empty).ToLowerInvariant();

            filteredList.Clear();

            foreach (SummaryRow lvItem in unfilteredList)
                if (RowContainsFilter(lvItem, filterString))
                    filteredList.Add(lvItem);

            ShowRows(owner, filteredList);
        }

        private void UpdateFilteredItemsLists() {
            UpdateFilteredItemsList(unfilteredItemsList, filteredItemsList, IItemsListView);
            UpdateFilteredItemsList(unfilteredFluidsList, filteredFluidsList, IFluidsListView);
        }

        private void UpdateFilteredItemsList(List<SummaryRow> unfilteredList, List<SummaryRow> filteredList, DataGrid owner) {
            string filterString = (IItemsFilterTextBox.Text ?? string.Empty).ToLowerInvariant();
            bool includeInputs = ItemFilterInputCheckBox.IsChecked == true;
            bool includeInputUnlinked = ItemFilterInputUnlinkedCheckBox.IsChecked == true;
            bool includeOutputs = ItemFilterOutputCheckBox.IsChecked == true;
            bool includeOutputsUnlinked = ItemFilterOutputUnlinkedCheckBox.IsChecked == true;
            bool includeOutputsOverflow = ItemFilterOutputOverproducedCheckBox.IsChecked == true;
            bool includeProduced = ItemFilterProductionCheckBox.IsChecked == true;
            bool includeConsumed = ItemFilterConsumptionCheckBox.IsChecked == true;

            filteredList.Clear();

            foreach (SummaryRow lvItem in unfilteredList) {
                if (!RowContainsFilter(lvItem, filterString))
                    continue;

                if ((includeInputs && lvItem.SubItems[1].Text != "-") ||
                    (includeInputUnlinked && lvItem.SubItems[2].Text != "-") ||
                    (includeOutputs && lvItem.SubItems[3].Text != "-") ||
                    (includeOutputsUnlinked && lvItem.SubItems[4].Text != "-") ||
                    (includeOutputsOverflow && lvItem.SubItems[5].Text != "-") ||
                    (includeProduced && lvItem.SubItems[6].Text != "-") ||
                    (includeConsumed && lvItem.SubItems[7].Text != "-")) {
                    filteredList.Add(lvItem);
                }
            }

            ShowRows(owner, filteredList);
        }

        private void UpdateFilteredKeyNodesList() {
            string filterString = (KeyNodesFilterTextBox.Text ?? string.Empty).ToLowerInvariant();
            bool includeSuppliers = SupplierNodeFilterCheckBox.IsChecked == true;
            bool includeConsumers = ConsumerNodeFilterCheckBox.IsChecked == true;
            bool includePassthrough = PassthroughNodeFilterCheckBox.IsChecked == true;
            bool includeRecipe = RecipeNodeFilterCheckBox.IsChecked == true;

            filteredKeyNodesList.Clear();

            foreach (SummaryRow lvItem in unfilteredKeyNodesList) {
                if (string.IsNullOrEmpty(filterString) || lvItem.Text.Contains(filterString, StringComparison.OrdinalIgnoreCase) || lvItem.SubItems[1].Text.Contains(filterString, StringComparison.OrdinalIgnoreCase) || lvItem.SubItems[2].Text.Contains(filterString, StringComparison.OrdinalIgnoreCase)) {
                    if ((includeSuppliers && (lvItem.Tag is ISupplierNodeViewModel)) ||
                        (includeConsumers && (lvItem.Tag is IConsumerNodeViewModel)) ||
                        (includePassthrough && (lvItem.Tag is IPassthroughNodeViewModel)) ||
                        (includeRecipe && (lvItem.Tag is RecipeNodeViewModel))) {
                        filteredKeyNodesList.Add(lvItem);
                    }
                }
            }

            ShowRows(KeyNodesListView, filteredKeyNodesList);
        }

        //-------------------------------------------------------------------------------------------------------Filter changed events

        private void BuildingsFilterTextBox_TextChanged() { UpdateFilteredBuildingLists(); }

        private void IItemsFilterTextBox_TextChanged() { UpdateFilteredItemsLists(); }
        private void ItemFilterCheckBox_CheckedChanged() { UpdateFilteredItemsLists(); }

        private void KeyNodesFilterTextBox_TextChanged() { UpdateFilteredKeyNodesList(); }
        private void KeyNodesFilterCheckBox_CheckedChanged() { UpdateFilteredKeyNodesList(); }

        //-------------------------------------------------------------------------------------------------------Column clicked events

        private void AssemblerListView_ColumnClick(int column) { BuildingListView_ColumnSort(unfilteredAssemblerList, filteredAssemblerList, AssemblerListView, column); }
        private void MinerListView_ColumnClick(int column) { BuildingListView_ColumnSort(unfilteredMinerList, filteredMinerList, MinerListView, column); }
        private void PowerListView_ColumnClick(int column) { BuildingListView_ColumnSort(unfilteredPowerList, filteredPowerList, PowerListView, column); }
        private void BeaconListView_ColumnClick(int column) { BuildingListView_ColumnSort(unfilteredBeaconList, filteredBeaconList, BeaconListView, column); }

        private void BuildingListView_ColumnSort(List<SummaryRow> unfilteredList, List<SummaryRow> filteredList, DataGrid owner, int column) {
            if (column < 0)
                return;
            int reverseSortLamda = (lastSortOrder[owner] == column + 1) ? -1 : 1; //last sort was this very column -> this is now a reverse sort
            lastSortOrder[owner] = reverseSortLamda * (column + 1);

            unfilteredList.Sort((a, b) => {
                var result = column == 0
                    ? -(a.SubItems[0].Tag as double? ?? 0).CompareTo(b.SubItems[0].Tag as double? ?? 0)
                    : column == 1
                    ? string.Compare(a.SubItems[1].Text, b.SubItems[1].Text, StringComparison.OrdinalIgnoreCase)
                    : a.SubItems[column].Tag is double aValue && b.SubItems[column].Tag is double bValue
                        ? -aValue.CompareTo(bValue)
                        : 0;

                if (result == 0) {
                    string nameA = a.SubItems.Count > 1 ? a.SubItems[1].Text : a.Text;
                    string nameB = b.SubItems.Count > 1 ? b.SubItems[1].Text : b.Text;
                    result = string.Compare(nameA, nameB, StringComparison.OrdinalIgnoreCase);
                }
                if (result == 0)
                    result = string.Compare(a.Name, b.Name, StringComparison.Ordinal);
                return result * reverseSortLamda;
            });

            UpdateFilteredBuildingList(unfilteredList, filteredList, owner);
        }

        private void IItemsListView_ColumnClick(int column) { ItemListView_ColumnSort(unfilteredItemsList, filteredItemsList, IItemsListView, column); }
        private void IFluidsListView_ColumnClick(int column) { ItemListView_ColumnSort(unfilteredFluidsList, filteredFluidsList, IFluidsListView, column); }

        private void ItemListView_ColumnSort(List<SummaryRow> unfilteredList, List<SummaryRow> filteredList, DataGrid owner, int column) {
            if (column < 0)
                return;
            int reverseSortLamda = (lastSortOrder[owner] == column + 1) ? -1 : 1; //last sort was this very column -> this is now a reverse sort
            lastSortOrder[owner] = reverseSortLamda * (column + 1);

            unfilteredList.Sort((a, b) => {
                var result = column == 0
                    ? string.Compare(a.SubItems[0].Text, b.SubItems[0].Text, StringComparison.OrdinalIgnoreCase)
                    : a.SubItems[column].Tag is double aValue && b.SubItems[column].Tag is double bValue
                        ? -aValue.CompareTo(bValue)
                        : 0;

                if (result == 0)
                    result = string.Compare(a.Text, b.Text, StringComparison.OrdinalIgnoreCase);
                if (result == 0)
                    result = string.Compare(a.Name, b.Name, StringComparison.Ordinal);
                return result * reverseSortLamda;
            });

            UpdateFilteredItemsList(unfilteredList, filteredList, owner);
        }

        private void KeyNodesListView_ColumnClick(int column) {
            if (column < 0)
                return;
            const int maxDigits = 20;
            var comparerRegex = ComparerRegex();
            var stringComparerProcessedStrings = new Dictionary<string, string>();
            int NaturalCompareStrings(string a, string b) {
                if (!stringComparerProcessedStrings.ContainsKey(a))
                    stringComparerProcessedStrings.Add(a, comparerRegex.Replace(a.ToLowerInvariant(), matcha => matcha.Value.PadLeft(maxDigits, '0')));
                if (!stringComparerProcessedStrings.ContainsKey(b))
                    stringComparerProcessedStrings.Add(b, comparerRegex.Replace(b.ToLowerInvariant(), matcha => matcha.Value.PadLeft(maxDigits, '0')));

                return string.Compare(stringComparerProcessedStrings[a], stringComparerProcessedStrings[b], StringComparison.Ordinal);
            }

            int reverseSortLamda = (lastSortOrder[KeyNodesListView] == column + 1) ? -1 : 1; //last sort was this very column -> this is now a reverse sort
            lastSortOrder[KeyNodesListView] = reverseSortLamda * (column + 1);

            unfilteredKeyNodesList.Sort((a, b) => {
                var result = column == 2
                    ? NaturalCompareStrings(a.SubItems[2].Text, b.SubItems[2].Text)
                    : column < 3
                    ? string.Compare(a.SubItems[column].Text, b.SubItems[column].Text, StringComparison.OrdinalIgnoreCase)
                    : a.SubItems[column].Tag is double aValue && b.SubItems[column].Tag is double bValue
                        ? -aValue.CompareTo(bValue)
                        : 0;

                if (result == 0 && column != 2)
                    result = NaturalCompareStrings(a.SubItems[2].Text, b.SubItems[2].Text);
                if (result == 0 && column != 0)
                    result = string.Compare(a.SubItems[0].Text, b.SubItems[0].Text, StringComparison.OrdinalIgnoreCase);
                if (result == 0 && column != 1)
                    result = string.Compare(a.SubItems[1].Text, b.SubItems[1].Text, StringComparison.OrdinalIgnoreCase);
                if (result == 0)
                    result = a.Tag is INodeViewModel nodeA && b.Tag is INodeViewModel nodeB
                        ? nodeA.Id.Value.CompareTo(nodeB.Id.Value)
                        : 0;
                return result * reverseSortLamda;
            });

            UpdateFilteredKeyNodesList();
        }

        //-------------------------------------------------------------------------------------------------------Export CSV functions

        private static readonly string[] BuildingsExportAssemblerHeader = ["#", "Assembler", "Electrical power consumed by assemblers (in W)", "Electrical power consumed by beacons (in W)"];
        private static readonly string[] BuildingsExportMinerHeader = ["#", "Miner", "Electrical power consumed by assemblers (in W)", "Electrical power consumed by beacons (in W)"];
        private static readonly string[] BuildingsExportPowerHeader = ["#", "Power Building", "Electrical power generated (in W)", "Electrical power consumed (in W)"];
        private static readonly string[] BuildingsExportBeaconHeader = ["#", "Beacon", "Electrical power consumed by beacons (in W)"];

        private void BuildingsExportButton_Click() {
            _ = ExportCSV(
                [filteredAssemblerList, filteredMinerList, filteredPowerList, filteredBeaconList],
                [
                    BuildingsExportAssemblerHeader,
                    BuildingsExportMinerHeader,
                    BuildingsExportPowerHeader,
                    BuildingsExportBeaconHeader
                ]);
        }

        private void IItemsExportButton_Click() {
            _ = ExportCSV(
                [filteredItemsList, filteredFluidsList],
                [
                    ["Item", "Input (per "+rateString+")", "Input through un-linked recipe ingredients (per "+rateString+")", "Output (per " + rateString + ")", "Output through un-linked recipe products (per " + rateString + ")", "Output through overproduction (per " + rateString + ")", "Produced by recipe nodes (per " + rateString + ")", "Consumed by recipe nodes (per " + rateString + ")"],
                    ["Fluid", "Input (per "+rateString+")", "Input through un-linked recipe ingredients (per "+rateString+")", "Output (per " + rateString + ")", "Output through un-linked recipe products (per " + rateString + ")", "Output through overproduction (per " + rateString + ")", "Produced by recipe nodes (per " + rateString + ")", "Consumed by recipe nodes (per " + rateString + ")"]
                ]);
        }

        private void KeyNodesExportButton_Click() {
            _ = ExportCSV(
                [filteredKeyNodesList],
                [
                    ["Node Type", "Node Details (item / recipe name)", "Node Title", "Throughput (for non-recipe nodes) (per " + rateString + ")", "Building Count (for recipe nodes)"]
                ]);
        }

        private static string ExportDirectory() {
            string dir = Path.Combine(AppPaths.StartupPath, "Exported CSVs");
            try {
                Directory.CreateDirectory(dir);
                return dir;
            } catch {
                return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }
        }

        private async Task ExportCSV(List<SummaryRow>[] inputList, string[][] columnNames) {
            try {
                var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
                    Title = "Export CSV",
                    DefaultExtension = "csv",
                    FileTypeChoices = [CsvType],
                    SuggestedFileName = "foreman data.csv",
                    SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(ExportDirectory()),
                    ShowOverwritePrompt = true,
                });
                if (file?.TryGetLocalPath() is not string path)
                    return;
                Utf8File.WriteAllText(path, BuildCsv(inputList, columnNames));
            } catch (Exception exception) {
                UserMessages.Show("Error exporting CSV. See log for more details.");
                ErrorLogging.LogException(exception, "Error exporting summary CSV");
            }
        }

        private static string BuildCsv(List<SummaryRow>[] inputList, string[][] columnNames) {
            var csvLines = new List<string[]>();

            for (int i = 0; i < inputList.Length; i++) {
                csvLines.Add(columnNames[i]);
                foreach (SummaryRow lvi in inputList[i]) {
                    string[] cLine = new string[columnNames[i].Length];
                    for (int j = 0; j < cLine.Length; j++)
                        cLine[j] = (j < lvi.SubItems.Count ? lvi.SubItems[j].Text : string.Empty).Replace(",", "").Replace("\n", "; ").Replace("\t", "");
                    csvLines.Add(cLine);
                }
                csvLines.Add([""]);
            }
            if (csvLines.Count > 0)
                csvLines.RemoveAt(csvLines.Count - 1);

            var csvBuilder = new StringBuilder();
            csvLines.ForEach(line => { csvBuilder.AppendLine(string.Join(",", line)); });
            return csvBuilder.ToString();
        }

        /// <summary>Debug/verification aid: selects a main tab (0 = buildings, 1 = items/fluids, 2 = key nodes).</summary>
        internal void SelectTabForDebug(int index) => MainTabControl.SelectedIndex = index;

        [GeneratedRegex(@"\d+", RegexOptions.Compiled)]
        private static partial Regex ComparerRegex();
    }
}
