using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Nodes;
using Foreman.ProductionGraphView;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.Linq;
using AColor = Avalonia.Media.Color;
using DColor = System.Drawing.Color;
using Brushes = Avalonia.Media.Brushes;
using DPoint = System.Drawing.Point;
using DRectangle = System.Drawing.Rectangle;
using DSize = System.Drawing.Size;

namespace Foreman.Controls {
    /// <summary>
    /// Item / recipe chooser floating over the graph viewer (port of the WinForms IRChooserPanel): Factorio-style group tabs,
    /// a scrollable icon grid (one row per subgroup), filter text, filter options and (for recipes) alternative node buttons.
    /// </summary>
    public abstract class IRChooserPanel : FloatingPanel {
        public enum ChooserPanelCloseReason {
            RecipeSelected,
            ItemSelected,
            AltNodeSelected,
            RequiresItemSelection,
            Cancelled,
        }
        public event EventHandler<PanelChooserCloseEventArgs>? PanelClosed;
        internal ChooserPanelCloseReason PanelCloseReason { get; set; }
        private bool isClosing;
        private bool isShown;
        private EventHandler? viewerResizeHandler;
        private readonly DPoint desiredScreenOrigin;

        private static readonly IBrush SelectedGroupButtonBGColor = new SolidColorBrush(Colors.SandyBrown);
        private static readonly IBrush GroupButtonBGColor = new SolidColorBrush(Colors.DimGray);
        protected static readonly DColor IRButtonDefaultColor = DColor.FromArgb(255, 70, 70, 70);
        protected static readonly DColor IRButtonHiddenColor = DColor.FromArgb(255, 120, 0, 0);
        protected static readonly DColor IRButtonNoAssemblerColor = DColor.FromArgb(255, 100, 100, 0);
        protected static readonly DColor IRButtonUnavailableColor = DColor.FromArgb(255, 170, 10, 160);

        private readonly List<Button> GroupButtons = [];
        private readonly Dictionary<IGroup, Button> GroupButtonLinks = [];

        protected List<IGroup>? SortedGroups { get; set; }
        protected IGroup? SelectedGroup { get; set; } //provides some continuity between selections - if you last selected from the intermediates group for example, adding another recipe will select that group as the starting group
        private static IGroup? StartingGroup;
        protected ProductionGraphViewer PGViewer { get; set; }
        protected abstract OverlayToolTip IRButtonToolTip { get; }

        protected abstract List<List<KeyValuePair<IDataObjectBase, DColor>>> GetSubgroupList();
        protected abstract void IRButtonMouseUp(IDataObjectBase obj, MouseButtons button);
        protected abstract List<IGroup> GetSortedGroups();

        protected bool ShowUnavailable { get; private set; }

        //------------------------------------------------------------------------------------------------UI elements (Designer)
        protected readonly TextBlock FilterLabel;
        protected readonly TextBox FilterTextBox;
        protected readonly CheckBox RecipeNameOnlyFilterCheckBox;
        protected readonly CheckBox IgnoreAssemblerCheckBox;
        protected readonly CheckBox ShowHiddenCheckBox;
        protected readonly StackPanel QualityRow;
        protected readonly ComboBox QualitySelector;
        protected readonly StackPanel recipeRoleRow;
        protected readonly CheckBox AsIngredientCheckBox;
        protected readonly CheckBox AsProductCheckBox;
        protected readonly CheckBox AsFuelCheckBox;
        protected readonly Border ItemIconPanel;
        protected readonly Image ItemIconImage;
        protected readonly Grid headerStack;
        protected readonly WrapPanel groupsPanel;
        protected readonly ChooserIconGrid iconGrid;
        protected readonly Border nodeOptionsRowA;
        protected readonly Border nodeOptionsRowB;
        protected readonly Button AddSupplyButton;
        protected readonly Button AddPassthroughButton;
        protected readonly Button AddConsumerButton;
        protected readonly Button AddUnspoilButton;
        protected readonly Button AddUnplantButton;
        protected readonly Button AddSpoilButton;
        protected readonly Button AddPlantButton;
        private readonly StackPanel contentStack;
        private readonly CustomToolTip GroupButtonToolTip = new();

        protected IRChooserPanel(ProductionGraphViewer parent, DPoint originPoint) {
            PGViewer = parent;
            ShowUnavailable = Properties.Settings.Default.ShowUnavailable;
            PanelCloseReason = ChooserPanelCloseReason.Cancelled;
            desiredScreenOrigin = originPoint;

            //---------------------------------------------------------------- layout (replaces IRChooserPanel.Designer.cs)
            FilterLabel = new TextBlock { Text = "Filter:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0) };
            FilterTextBox = new TextBox { Width = ChooserLayout.DesignFilterTextWidth, VerticalAlignment = VerticalAlignment.Center, MinHeight = 26, Padding = new Thickness(4, 2) };
            RecipeNameOnlyFilterCheckBox = MakeCheckBox("Recipe Only", false);
            RecipeNameOnlyFilterCheckBox.IsVisible = false;
            ToolTip.SetTip(RecipeNameOnlyFilterCheckBox, "Only match the filter against the recipe name (not its ingredients / products)");
            var filterRow = Row(FilterLabel, FilterTextBox, RecipeNameOnlyFilterCheckBox);

            IgnoreAssemblerCheckBox = MakeCheckBox("Ignore Assembler", false);
            ShowHiddenCheckBox = MakeCheckBox("Show Hidden", false);
            var optionRow = Row(IgnoreAssemblerCheckBox, ShowHiddenCheckBox);

            QualitySelector = new ComboBox { Width = ChooserLayout.DesignQualityComboWidth, VerticalAlignment = VerticalAlignment.Center, Focusable = false };
            QualityRow = Row(new TextBlock { Text = "Quality:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0) }, QualitySelector);
            QualityRow.IsVisible = false;

            AsIngredientCheckBox = MakeCheckBox("Ingredient", true);
            AsProductCheckBox = MakeCheckBox("Product", true);
            AsFuelCheckBox = MakeCheckBox("Fuel", true);
            recipeRoleRow = Row(AsIngredientCheckBox, AsProductCheckBox, AsFuelCheckBox);
            recipeRoleRow.IsVisible = false;

            ItemIconImage = new Image { Stretch = Stretch.Uniform };
            ItemIconPanel = new Border {
                Width = ChooserLayout.DesignItemIconPixels,
                Height = ChooserLayout.DesignItemIconPixels,
                Margin = new Thickness(4),
                VerticalAlignment = VerticalAlignment.Top,
                Child = ItemIconImage,
                IsVisible = false,
            };
            RenderOptions.SetBitmapInterpolationMode(ItemIconImage, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);

            var headerRows = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0, Children = { filterRow, optionRow, QualityRow, recipeRoleRow } };
            headerStack = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(2, 2, 2, 2) };
            Grid.SetColumn(headerRows, 0);
            Grid.SetColumn(ItemIconPanel, 1);
            headerStack.Children.Add(headerRows);
            headerStack.Children.Add(ItemIconPanel);

            groupsPanel = new WrapPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };

            iconGrid = new ChooserIconGrid { HorizontalAlignment = HorizontalAlignment.Left };
            iconGrid.CellClicked += (cell, button) => {
                IRButtonToolTip.Hide();
                IRButtonMouseUp(cell.Object, button);
            };
            iconGrid.CellHover += (cell, rect) => IRButton_MouseHover(cell.Object, rect);
            iconGrid.HoverEnded += () => IRButtonToolTip.Hide();

            AddSupplyButton = MakeFooterButton("Source", "Add a supply node (infinite source) for this item");
            AddPassthroughButton = MakeFooterButton("Pass-Through", "Add a pass-through node for this item");
            AddConsumerButton = MakeFooterButton("Output", "Add a consumer node (infinite sink) for this item");
            nodeOptionsRowA = FooterRow(AddSupplyButton, AddPassthroughButton, AddConsumerButton);
            AddUnspoilButton = MakeFooterButton("UnSpoil", "Add a spoil node producing this item");
            AddUnplantButton = MakeFooterButton("UnPlant", "Add a plant node producing this item");
            AddSpoilButton = MakeFooterButton("Spoil", "Add a spoil node consuming this item");
            AddPlantButton = MakeFooterButton("Plant", "Add a plant node consuming this item");
            nodeOptionsRowB = FooterRow(AddUnspoilButton, AddUnplantButton, AddSpoilButton, AddPlantButton);

            contentStack = new StackPanel {
                Orientation = Orientation.Vertical,
                Background = new SolidColorBrush(Colors.DimGray),
                Children = { headerStack, groupsPanel, iconGrid, nodeOptionsRowA, nodeOptionsRowB },
            };
            Background = Brushes.Black;
            Content = new ThemeVariantScope {
                RequestedThemeVariant = ThemeVariant.Dark,
                Child = new Border { BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Child = contentStack },
            };

            //---------------------------------------------------------------- behaviour
            FilterTextBox.TextChanged += (s, e) => UpdateIRButtons();
            QualitySelector.DropDownClosed += (s, e) => { if (!isClosing && FilterTextBox.IsVisible) FilterTextBox.Focus(); };
            AddHandler(KeyDownEvent, Panel_KeyDown, RoutingStrategies.Tunnel);
            // keep the modifier state (shift = multi-add) current for clicks on Avalonia buttons too
            AddHandler(PointerPressedEvent, (s, e) => InputState.Update(e.KeyModifiers), RoutingStrategies.Tunnel, true);
            AddHandler(PointerReleasedEvent, (s, e) => InputState.Update(e.KeyModifiers), RoutingStrategies.Tunnel, true);
            groupsPanel.PointerWheelChanged += (s, e) => e.Handled = true;

            ShowHiddenCheckBox.IsChecked = Properties.Settings.Default.ShowHidden;
            IgnoreAssemblerCheckBox.IsChecked = Properties.Settings.Default.IgnoreAssemblerStatus;
            RecipeNameOnlyFilterCheckBox.IsChecked = Properties.Settings.Default.RecipeNameOnlyFilter;
        }

        private static CheckBox MakeCheckBox(string text, bool isChecked) => new() {
            Content = text,
            IsChecked = isChecked,
            Focusable = false,
            Foreground = Brushes.White,
            Margin = new Thickness(2, 0, 6, 0),
            MinHeight = 28,
            VerticalAlignment = VerticalAlignment.Center,
        };

        private static StackPanel Row(params Control[] children) {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1) };
            row.Children.AddRange(children);
            return row;
        }

        private static Button MakeFooterButton(string text, string tip) {
            var b = new Button {
                Content = text,
                Focusable = false,
                Margin = new Thickness(2),
                MinHeight = ChooserLayout.DesignFooterButtonHeightPixels,
                Padding = new Thickness(10, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            ToolTip.SetTip(b, tip);
            return b;
        }

        private static Border FooterRow(params Button[] buttons) {
            var stack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.AddRange(buttons);
            return new Border { Background = Brushes.Black, Padding = new Thickness(0, 1), Child = stack, IsVisible = false };
        }

        //-----------------------------------------------------------------------------------------------------Show / layout

        public void Show() {
            InitializeButtons();
            StartingGroup ??= SortedGroups?.FirstOrDefault(g => g.Name == "logistics") ?? SortedGroups?.FirstOrDefault();
            SetSelectedGroup(null);
            if (SelectedGroup is null) //no starting group selected (ex: no groups) -> still update the display
                UpdateIRButtons();

            //set up the event handlers last so as not to cause unexpected calls when setting checked status of checkboxes
            ShowHiddenCheckBox.IsCheckedChanged += FilterCheckBoxCheckedChanged;
            IgnoreAssemblerCheckBox.IsCheckedChanged += FilterCheckBoxCheckedChanged;

            PGViewer.AddFloatingPanel(this);
            isShown = true;
            ApplyViewerBounds();

            viewerResizeHandler ??= (s, e) => { if (!isClosing && !IsDisposed) ApplyViewerBounds(); };
            PGViewer.Resize += viewerResizeHandler;

            Dispatcher.UIThread.Post(() => {
                if (!isClosing && !IsDisposed)
                    FilterTextBox.Focus();
            }, DispatcherPriority.Loaded);
        }

        private void ApplyGroupButtonSize(int size) {
            foreach (Button b in GroupButtons) {
                b.Width = size;
                b.Height = size;
            }
        }

        /// <summary>Fit the panel inside the viewer: shrink rows / group icons / cells as required, then position it near the origin.</summary>
        private void ApplyViewerBounds() {
            if (PGViewer is null) return;
            const int margin = EditPanelScreenLayout.DefaultMargin;
            int viewerWidth = PGViewer.Width, viewerHeight = PGViewer.Height;
            int maxWidth = Math.Max(1, viewerWidth - margin * 2);
            int maxHeight = Math.Max(1, viewerHeight - margin * 2);

            int cell = Math.Max(ChooserLayout.DesignMinCellPixels,
                Math.Min(ChooserLayout.DesignCellPixels, (maxWidth - ChooserLayout.ScrollbarWidth - 2) / ChooserIconGrid.ColumnCount));
            int designGroup = ChooserLayout.GroupIconSizeForCell(cell);
            int[] groupSizes = new[] { designGroup, 48, 40, ChooserLayout.DesignMinGroupIconPixels }.Where(s => s <= designGroup).Distinct().ToArray();

            Size MeasureWith(int rows, int groupSize) {
                iconGrid.ApplyLayout(cell, rows);
                groupsPanel.Width = iconGrid.OuterWidth;
                ApplyGroupButtonSize(groupSize);
                //child invalidations only reach the parents during a layout pass -> invalidate the whole subtree for this trial measure
                foreach (Layoutable l in this.GetVisualDescendants().OfType<Layoutable>())
                    l.InvalidateMeasure();
                InvalidateMeasure();
                base.Measure(Size.Infinity);
                return DesiredSize;
            }

            Size size = default;
            bool fits = false;
            if (iconGrid.IsVisible) {
                for (int rows = ChooserLayout.DesignMaxVisibleRows; rows >= ChooserLayout.DesignMinVisibleRows && !fits; rows--) {
                    foreach (int gs in groupSizes) {
                        size = MeasureWith(rows, gs);
                        if (size.Height <= maxHeight) { fits = true; break; }
                    }
                }
                if (!fits) //try even smaller cells
                {
                    for (int c = cell - 4; c >= 16 && !fits; c -= 4) {
                        cell = c;
                        size = MeasureWith(ChooserLayout.DesignMinVisibleRows, ChooserLayout.DesignMinGroupIconPixels);
                        fits = size.Height <= maxHeight;
                    }
                }
            } else {
                size = MeasureWith(ChooserLayout.DesignMinVisibleRows, groupSizes[0]);
            }

            var panelSize = new DSize((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height));
            DPoint topLeft = EditPanelScreenLayout.GetChooserTopLeft(desiredScreenOrigin, panelSize, viewerWidth, viewerHeight, margin);
            Location = EditPanelScreenLayout.ClampRectToViewer(new DRectangle(topLeft, panelSize), viewerWidth, viewerHeight, margin).Location;
        }

        //-----------------------------------------------------------------------------------------------------Button initialization & update

        private void InitializeButtons() {
            SortedGroups = GetSortedGroups();
            groupsPanel.Children.Clear();
            GroupButtons.Clear();
            GroupButtonLinks.Clear();

            foreach (IGroup group in SortedGroups) {
                var image = new Image { Source = IconImages.ToAvalonia(group.Icon), Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
                var button = new Button {
                    Background = GroupButtonBGColor,
                    Focusable = false,
                    Margin = new Thickness(1),
                    Padding = new Thickness(2),
                    CornerRadius = new CornerRadius(0),
                    BorderThickness = new Thickness(0),
                    Width = ChooserLayout.DesignGroupIconPixels,
                    Height = ChooserLayout.DesignGroupIconPixels,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    VerticalContentAlignment = VerticalAlignment.Stretch,
                    Content = image,
                    Tag = group,
                };
                IGroup g = group;
                button.Click += (s, e) => SetSelectedGroup(g);
                button.PointerEntered += (s, e) => {
                    GroupButtonToolTip.SetText(string.IsNullOrEmpty(g.FriendlyName) ? "-" : g.FriendlyName);
                    if (PGViewer.Overlay is Canvas overlay)
                        GroupButtonToolTip.Show(overlay, button, new Rect(0, 0, button.Bounds.Width, button.Bounds.Height), 10);
                };
                button.PointerExited += (s, e) => GroupButtonToolTip.Hide();
                button.PropertyChanged += (s, e) => {
                    if (e.Property == IsEffectivelyEnabledProperty)
                        image.Opacity = button.IsEffectivelyEnabled ? 1.0 : 0.3;
                };

                GroupButtons.Add(button);
                GroupButtonLinks.Add(group, button);
                groupsPanel.Children.Add(button);
            }
        }

        /// <summary>Rebuild the filtered rows and refresh the icon grid. Filtering is done synchronously (fast enough even for
        /// Space Age); if <paramref name="keepScroll"/> is set the current top row is kept.</summary>
        protected void UpdateIRButtons(int startRow = 0, bool keepScroll = false) {
            if (IsDisposed) return;
            var rows = new List<ChooserCell?[]>();
            foreach (List<KeyValuePair<IDataObjectBase, DColor>> sgList in GetSubgroupList().Where(n => n.Count > 0)) {
                var row = new ChooserCell?[ChooserIconGrid.ColumnCount];
                rows.Add(row);
                int column = 0;
                foreach (KeyValuePair<IDataObjectBase, DColor> kvp in sgList) {
                    if (column == ChooserIconGrid.ColumnCount) {
                        row = new ChooserCell?[ChooserIconGrid.ColumnCount];
                        rows.Add(row);
                        column = 0;
                    }
                    row[column++] = new ChooserCell(kvp.Key, kvp.Value);
                }
            }
            IRButtonToolTip.Hide();
            iconGrid.SetRows(rows, keepScroll ? iconGrid.TopRow : startRow);
        }

        protected void SetSelectedGroup(IGroup? sGroup, bool causeUpdate = true) {
            if (SortedGroups is not null && SortedGroups.Count > 0 && StartingGroup is not null && (sGroup is null || !SortedGroups.Contains(sGroup))) //want to select the starting group, then update all buttons (including a possibility of group change)
            {
                sGroup = SortedGroups.Contains(StartingGroup) ? StartingGroup : SortedGroups[0];
                StartingGroup = sGroup;
                SelectedGroup = sGroup;
                UpdateIRButtons();
            } else {
                foreach (Button groupButton in GroupButtons)
                    if (groupButton.Tag is IGroup grp)
                        groupButton.Background = grp == sGroup ? SelectedGroupButtonBGColor : GroupButtonBGColor;
                if (SelectedGroup != sGroup) {
                    StartingGroup = sGroup;
                    SelectedGroup = sGroup;
                    if (causeUpdate)
                        UpdateIRButtons();
                }
            }
        }

        protected void UpdateGroupButton(IGroup group, bool enabled) {
            if (GroupButtonLinks.TryGetValue(group, out Button? b))
                b.IsEnabled = enabled;
        }

        //-----------------------------------------------------------------------------------------------------IR button events

        internal virtual void IRButton_MouseHover(IDataObjectBase obj, Rect cellRect) {
            if (IRButtonToolTip is CustomToolTip ctt && PGViewer.Overlay is Canvas overlay) {
                ctt.SetText(string.IsNullOrEmpty(obj.FriendlyName) ? "-" : obj.FriendlyName);
                ctt.Show(overlay, iconGrid.Surface, cellRect, 10);
            }
        }

        /// <summary>Debug / verification helper: show the tooltip of a visible grid cell.</summary>
        internal void DebugHoverCell(int visibleRow, int column) => iconGrid.SimulateHover(visibleRow, column);

        /// <summary>Enter key: pick the first visible entry (same as a left click on it).</summary>
        internal void PickFirst() {
            if (iconGrid.IsVisible && iconGrid.FirstCell is ChooserCell first) {
                IRButtonToolTip.Hide();
                IRButtonMouseUp(first.Object, MouseButtons.Left);
            }
        }

        internal bool DebugFilterFocused => FilterTextBox.IsFocused;

        /// <summary>Debug / verification helper: set the filter text.</summary>
        internal void DebugSetFilter(string text) => FilterTextBox.Text = text;

        //-----------------------------------------------------------------------------------------------------Filter / keyboard

        protected void FilterCheckBoxCheckedChanged(object? sender, RoutedEventArgs e) {
            UpdateIRButtons();
        }

        private void Panel_KeyDown(object? sender, Avalonia.Input.KeyEventArgs e) {
            InputState.Update(e.KeyModifiers);
            switch (e.Key) {
                case Key.Escape:
                    ClosePanel(ChooserPanelCloseReason.Cancelled);
                    e.Handled = true;
                    return;
                case Key.Enter:
                    PickFirst();
                    e.Handled = true;
                    return;
                case Key.Down:
                    iconGrid.ScrollBy(1);
                    e.Handled = true;
                    return;
                case Key.Up:
                    iconGrid.ScrollBy(-1);
                    e.Handled = true;
                    return;
                case Key.PageDown:
                    iconGrid.ScrollBy(iconGrid.VisibleRowCount);
                    e.Handled = true;
                    return;
                case Key.PageUp:
                    iconGrid.ScrollBy(-iconGrid.VisibleRowCount);
                    e.Handled = true;
                    return;
            }
            //typing anywhere in the panel goes to the filter box
            if (FilterTextBox.IsVisible && !FilterTextBox.IsFocused && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0)
                FilterTextBox.Focus();
        }

        //-----------------------------------------------------------------------------------------------------Closing functions

        public void CloseIfClickOutside(DPoint viewerClientPoint) {
            if (isClosing || IsDisposed)
                return;
            if (!PanelBounds.Contains(viewerClientPoint))
                ClosePanel(ChooserPanelCloseReason.Cancelled);
        }

        protected void ClosePanel(ChooserPanelCloseReason reason) {
            if (isClosing || IsDisposed)
                return;
            isClosing = true;
            PanelCloseReason = reason;
            if (viewerResizeHandler is not null)
                PGViewer.Resize -= viewerResizeHandler;
            PersistChooserSettings();
            bool hadFocus = IsKeyboardFocusWithin;
            PanelClosed?.Invoke(this, new PanelChooserCloseEventArgs(PanelCloseReason));
            Dispose();
            if (hadFocus && !PGViewer.FloatingPanels.Any(p => p.IsKeyboardFocusWithin))
                PGViewer.Focus();
        }

        private void PersistChooserSettings() {
            Properties.Settings.Default.ShowHidden = ShowHiddenCheckBox.IsChecked == true;
            Properties.Settings.Default.IgnoreAssemblerStatus = IgnoreAssemblerCheckBox.IsChecked == true;
            Properties.Settings.Default.RecipeNameOnlyFilter = RecipeNameOnlyFilterCheckBox.IsChecked == true;
            Properties.Settings.Default.Save();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
            base.OnPropertyChanged(change);
            //WinForms 'Leave': close once keyboard focus moved to some other control of the main window
            if (change.Property == IsKeyboardFocusWithinProperty && isShown && !IsKeyboardFocusWithin && !isClosing)
                Dispatcher.UIThread.Post(CheckFocusLeft, DispatcherPriority.Background);
        }

        private void CheckFocusLeft() {
            if (isClosing || IsDisposed || IsKeyboardFocusWithin)
                return;
            if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Visual focused)
                return; //window deactivated etc.
            if (focused is TopLevel)
                return; //focus fell back to the window itself (ex: after a non-focusable control was clicked)
            if (focused.GetVisualRoot() != this.GetVisualRoot())
                return; //focus is in a popup (ex: quality combo box drop down)
            if (this.IsVisualAncestorOf(focused))
                return;
            ClosePanel(ChooserPanelCloseReason.Cancelled);
        }

        protected override void OnDisposing() {
            base.OnDisposing();
            isClosing = true;
            if (viewerResizeHandler is not null)
                PGViewer.Resize -= viewerResizeHandler;
            IRButtonToolTip.Hide();
            GroupButtonToolTip.Hide();
        }
    }

    public class ItemChooserPanel : IRChooserPanel {
        public event EventHandler<ItemRequestEventArgs>? ItemRequested;

        private readonly CustomToolTip iToolTip = new();
        protected override OverlayToolTip IRButtonToolTip => iToolTip;
        private ItemQualityPair selectedItem;
        private readonly DataCache DCache;

        private readonly HashSet<IItem>? requestedItemList;
        private readonly bool showAllItems;

        private readonly List<IQuality> qualitySelectorIndexSet;

        public ItemChooserPanel(ProductionGraphViewer parent, DPoint originPoint, IReadOnlyCollection<IItem>? itemList = null, IQuality? itemQuality = null) : base(parent, originPoint) {
            showAllItems = (itemList == null);
            DCache = parent.DCache ?? throw new InvalidOperationException("Data cache is not loaded.");
            qualitySelectorIndexSet = [];
            var qualityNames = new List<string>();

            if (itemQuality == null) {
                QualityRow.IsVisible = true;
                foreach (IQuality quality in DCache.AvailableQualities.Where(q => q.Enabled)) {
                    qualityNames.Add(quality.FriendlyName);
                    qualitySelectorIndexSet.Add(quality);
                }
                if (qualityNames.Count == 1)
                    QualitySelector.IsEnabled = false;
            } else {
                qualityNames.Add(itemQuality.FriendlyName);
                qualitySelectorIndexSet.Add(itemQuality);
                QualitySelector.IsEnabled = false;
            }
            QualitySelector.ItemsSource = qualityNames;
            QualitySelector.SelectedIndex = 0;

            if (!showAllItems && itemList is not null)
                requestedItemList = [.. itemList];
        }

        protected override List<IGroup> GetSortedGroups() {
            var groups = new List<IGroup>();

            if (showAllItems) {
                foreach (IGroup group in ShowUnavailable ? DCache.Groups.Values : DCache.AvailableGroups) {
                    int itemCount = 0;
                    foreach (ISubgroup sgroup in group.Subgroups)
                        itemCount += ShowUnavailable ? sgroup.Items.Count : sgroup.Items.Count(i => i.Available);
                    if (itemCount > 0)
                        groups.Add(group);
                }
            } else {
                foreach (IItem item in requestedItemList ?? []) {
                    if ((ShowUnavailable || item.Available) && item.MySubgroup.MyGroup is IGroup g && !groups.Contains(g))
                        groups.Add(g);
                }
            }
            groups.Sort();
            return groups;
        }

        protected override List<List<KeyValuePair<IDataObjectBase, DColor>>> GetSubgroupList() {
            //step 1: calculate the visible items within each group (used to disable any group button with 0 items, plus shift the selected group if it contains 0 items)
            string filterString = (FilterTextBox.Text ?? "").ToLowerInvariant();
            bool ignoreAssemblerStatus = IgnoreAssemblerCheckBox.IsChecked == true;
            bool showHidden = ShowHiddenCheckBox.IsChecked == true;

            var filteredItems = new Dictionary<IGroup, List<List<KeyValuePair<IDataObjectBase, DColor>>>>();
            var filteredItemCount = new Dictionary<IGroup, int>();
            foreach (IGroup group in SortedGroups ?? []) {
                int itemCounter = 0;
                var sgList = new List<List<KeyValuePair<IDataObjectBase, DColor>>>();
                foreach (ISubgroup sgroup in group.Subgroups) {
                    var itemList = new List<KeyValuePair<IDataObjectBase, DColor>>();
                    foreach (IItem item in sgroup.Items.Where(i => ((ShowUnavailable || i.Available) && (i.LFriendlyName.Contains(filterString) || i.Name.Contains(filterString, StringComparison.OrdinalIgnoreCase))))) {
                        if (!showAllItems && (!requestedItemList?.Contains(item)) is true)
                            continue;

                        bool visible = (ShowUnavailable || item.Available) &&
                            ((item.ConsumptionRecipes.Any(r => r.Enabled && (ShowUnavailable || r.Available))) ||
                            (item.ProductionRecipes.Any(r => r.Enabled && (ShowUnavailable || r.Available))));

                        bool validAssembler =
                            (item.ConsumptionRecipes.Any(r => r.Enabled && (ShowUnavailable || r.Available) && r.Assemblers.Any(a => a.Enabled && (ShowUnavailable || a.Available)))) ||
                            (item.ProductionRecipes.Any(r => r.Enabled && (ShowUnavailable || r.Available) && r.Assemblers.Any(a => a.Enabled && (ShowUnavailable || a.Available))));

                        DColor bgColor = (visible && item.Available) ? validAssembler ? IRButtonDefaultColor : IRButtonNoAssemblerColor : IRButtonHiddenColor;

                        if ((visible || showHidden) && (validAssembler || ignoreAssemblerStatus)) {
                            itemCounter++;
                            itemList.Add(new KeyValuePair<IDataObjectBase, DColor>(item, bgColor));
                        }
                    }
                    sgList.Add(itemList);
                }
                filteredItems.Add(group, sgList);
                filteredItemCount.Add(group, itemCounter);
                UpdateGroupButton(group, (itemCounter != 0));
            }

            //step 2: select working group (currently selected group, or if it has 0 items then the first group with >0 items to the left, then the first group with >0 items to the right, then itself)
            SetSelectedGroup(ChooseWorkingGroup(filteredItemCount) ?? SelectedGroup, false);

            //now the base class will take care of setting up the buttons based on the filtered items
            return SelectedGroup is not null && filteredItems.TryGetValue(SelectedGroup, out var result) ? result : [];
        }

        protected override void IRButtonMouseUp(IDataObjectBase obj, MouseButtons button) {
            if (obj is IItem i && button == MouseButtons.Left) {
                selectedItem = new ItemQualityPair(i, qualitySelectorIndexSet[Math.Max(0, QualitySelector.SelectedIndex)]);
                ItemRequested?.Invoke(this, new ItemRequestEventArgs(selectedItem));
                ClosePanel(ChooserPanelCloseReason.ItemSelected);
            }
        }

        /// <summary>Shared 'step 2' of the original: if the selected group is empty, pick the nearest non-empty group (left first).</summary>
        internal IGroup? ChooseWorkingGroup(Dictionary<IGroup, int> counts) => ChooseWorkingGroup(SortedGroups, SelectedGroup, counts);

        internal static IGroup? ChooseWorkingGroup(List<IGroup>? sortedGroups, IGroup? selectedGroup, Dictionary<IGroup, int> counts) {
            IGroup? alternateGroup = null;
            if (selectedGroup is not null && sortedGroups is not null && counts.TryGetValue(selectedGroup, out int c) && c == 0) {
                int selectedGroupIndex = sortedGroups.IndexOf(selectedGroup);
                for (int i = selectedGroupIndex; i >= 0; i--)
                    if (counts[sortedGroups[i]] > 0)
                        alternateGroup = sortedGroups[i];
                if (alternateGroup == null)
                    for (int i = selectedGroupIndex; i < sortedGroups.Count; i++)
                        if (counts[sortedGroups[i]] > 0)
                            alternateGroup = sortedGroups[i];
                alternateGroup ??= selectedGroup;
            }
            return alternateGroup;
        }
    }

    public class RecipeChooserPanel : IRChooserPanel {
        public event EventHandler<RecipeRequestEventArgs>? RecipeRequested;

        protected ItemQualityPair KeyItem { get; set; }
        protected bool IsDefaultQuality { get; set; }
        protected FRange KeyItemTempRange { get; set; }
        protected DataCache DCache { get; set; }
        private readonly RecipeToolTip rToolTip = new();
        protected override OverlayToolTip IRButtonToolTip => rToolTip;

        private readonly List<IQuality> qualitySelectorIndexSet;

        public RecipeChooserPanel(ProductionGraphViewer parent, DPoint originPoint, ItemQualityPair item, FRange tempRange, NewNodeType nodeType) : base(parent, originPoint) {
            DCache = parent.DCache ?? throw new InvalidOperationException("Data cache is not loaded.");
            qualitySelectorIndexSet = [];
            var qualityNames = new List<string>();

            if (!item) {
                QualityRow.IsVisible = true;
                foreach (IQuality quality in DCache.AvailableQualities.Where(q => q.Enabled)) {
                    qualityNames.Add(quality.FriendlyName);
                    qualitySelectorIndexSet.Add(quality);
                }
                if (qualityNames.Count == 1)
                    QualitySelector.IsEnabled = false;
            } else if (item is { Quality: IQuality fixedItemQuality }) {
                qualityNames.Add(fixedItemQuality.FriendlyName);
                qualitySelectorIndexSet.Add(fixedItemQuality);
                QualitySelector.IsEnabled = false;
            }
            QualitySelector.ItemsSource = qualityNames;
            QualitySelector.SelectedIndex = 0;

            bool asIngredient = (nodeType == NewNodeType.Consumer || nodeType == NewNodeType.Disconnected);
            bool asProduct = (nodeType == NewNodeType.Supplier || nodeType == NewNodeType.Disconnected);

            AsIngredientCheckBox.IsChecked = asIngredient;
            AsProductCheckBox.IsChecked = asProduct;
            ShowHiddenCheckBox.Content = "Show Disabled";

            AddConsumerButton.Click += (s, e) => RequestAltNode(new RecipeRequestEventArgs(NodeType.Consumer));
            AddPassthroughButton.Click += (s, e) => RequestAltNode(new RecipeRequestEventArgs(NodeType.Passthrough));
            AddSupplyButton.Click += (s, e) => RequestAltNode(new RecipeRequestEventArgs(NodeType.Supplier));
            AddSpoilButton.Click += (s, e) => RequestAltNode(new RecipeRequestEventArgs(NodeType.Spoil, NodeDirection.Up));
            AddUnspoilButton.Click += AddUnSpoilButton_Click;
            AddPlantButton.Click += (s, e) => RequestAltNode(new RecipeRequestEventArgs(NodeType.Plant, NodeDirection.Up));
            AddUnplantButton.Click += AddUnPlantButton_Click;

            AsIngredientCheckBox.IsCheckedChanged += FilterCheckBoxCheckedChanged;
            AsProductCheckBox.IsCheckedChanged += FilterCheckBoxCheckedChanged;
            AsFuelCheckBox.IsCheckedChanged += FilterCheckBoxCheckedChanged;
            RecipeNameOnlyFilterCheckBox.IsCheckedChanged += FilterCheckBoxCheckedChanged;

            KeyItem = item;
            KeyItemTempRange = (nodeType == NewNodeType.Disconnected) ? new FRange(0, 0, true) : tempRange; //cant use temp range if its a disconnected node
            IsDefaultQuality = !KeyItem || (KeyItem is { Quality: IQuality keyItemQuality } && keyItemQuality == DCache.DefaultQuality);

            RecipeNameOnlyFilterCheckBox.IsVisible = true;
            if (KeyItem is { Item: IItem keyItem, Quality: IQuality }) {
                ItemIconPanel.IsVisible = true;
                ItemIconImage.Source = IconImages.ToAvalonia(KeyItem.Icon);
                ToolTip.SetTip(ItemIconPanel, KeyItem.FriendlyName);
                nodeOptionsRowA.IsVisible = true;
                AddConsumerButton.IsVisible = asIngredient;
                AddSupplyButton.IsVisible = asProduct;

                AddSpoilButton.IsVisible = asIngredient && keyItem.SpoilResult != null;
                AddUnspoilButton.IsVisible = asProduct && keyItem.SpoilOrigins.Count > 0;
                AddPlantButton.IsVisible = asIngredient && keyItem.PlantResult != null;
                AddUnplantButton.IsVisible = asProduct && IsDefaultQuality && keyItem.PlantOrigins.Count > 0;
                nodeOptionsRowB.IsVisible = AddSpoilButton.IsVisible || AddUnspoilButton.IsVisible || AddPlantButton.IsVisible || AddUnplantButton.IsVisible;

                bool hasConsumptionRecipes = Properties.Settings.Default.ShowUnavailable ? keyItem.ConsumptionRecipes.Count > 0 : keyItem.ConsumptionRecipes.Any(r => r.Available);
                bool hasFuelConsumptionRecipes = IsDefaultQuality && keyItem.FuelsEntities.Any(a => (a is IAssembler assembler) && assembler.Enabled && assembler.Recipes.Any(r => r.Enabled));
                bool hasProductionRecipes = Properties.Settings.Default.ShowUnavailable ? keyItem.ProductionRecipes.Count > 0 : keyItem.ProductionRecipes.Any(r => r.Available);
                bool hasFuelProductionRecipes = IsDefaultQuality && keyItem.FuelOrigin != null && keyItem.FuelOrigin.FuelsEntities.Any(a => (a is IAssembler assembler) && assembler.Enabled && assembler.Recipes.Any(r => r.Enabled));

                AsFuelCheckBox.IsVisible = false;
                if (!(asIngredient && (hasConsumptionRecipes || hasFuelConsumptionRecipes)) && !(asProduct && (hasProductionRecipes || hasFuelProductionRecipes))) //no valid recipes
                {
                    groupsPanel.IsVisible = false;
                    iconGrid.IsVisible = false;
                    FilterTextBox.IsVisible = false;
                    FilterLabel.IsVisible = false;
                    RecipeNameOnlyFilterCheckBox.IsVisible = false;
                    ShowHiddenCheckBox.IsVisible = false;
                    IgnoreAssemblerCheckBox.IsVisible = false;
                    recipeRoleRow.IsVisible = false;
                    ItemIconPanel.HorizontalAlignment = HorizontalAlignment.Center;
                } else if (asIngredient && asProduct) {
                    recipeRoleRow.IsVisible = true;
                    AsFuelCheckBox.IsVisible = (asIngredient && hasFuelConsumptionRecipes) || (asProduct && hasFuelProductionRecipes);
                    AsIngredientCheckBox.IsVisible = true;
                    AsProductCheckBox.IsVisible = true;
                } else if (asIngredient) {
                    recipeRoleRow.IsVisible = true;
                    AsFuelCheckBox.IsVisible = (asIngredient && keyItem.FuelsEntities.Count > 0);
                } else if (asProduct) {
                    recipeRoleRow.IsVisible = true;
                }
            } else {
                nodeOptionsRowA.IsVisible = false;
                nodeOptionsRowB.IsVisible = false;
                recipeRoleRow.IsVisible = true;
            }
        }

        private static bool RecipeMatchesKeyItem(IRecipe recipe, IItem keyItem, bool includeConsumers, bool includeSuppliers, bool includeFuel, bool ignoreAssemblerStatus, FRange keyItemTempRange) {
            return (includeConsumers && recipe.IngredientSet.ContainsKey(keyItem) && (keyItemTempRange.Ignore || recipe.IngredientTemperatureMap[keyItem].Contains(keyItemTempRange))) ||
                (includeSuppliers && recipe.ProductSet.ContainsKey(keyItem) && (keyItemTempRange.Ignore || keyItemTempRange.Contains(recipe.ProductTemperatureMap[keyItem]))) ||
                (includeConsumers && includeFuel && keyItem.FuelsEntities.Count > 0 && recipe.Assemblers.Any(a => a.Fuels.Contains(keyItem) && (a.Enabled || ignoreAssemblerStatus))) ||
                (includeSuppliers && includeFuel && keyItem.FuelOrigin is IItem fuelOrigin && recipe.Assemblers.Any(a => a.Fuels.Contains(fuelOrigin) && (a.Enabled || ignoreAssemblerStatus)));
        }

        protected override List<IGroup> GetSortedGroups() {
            var groups = new List<IGroup>();
            foreach (IGroup group in ShowUnavailable ? DCache.Groups.Values : DCache.AvailableGroups) {
                int recipeCount = 0;
                foreach (ISubgroup sgroup in group.Subgroups)
                    recipeCount += ShowUnavailable ? sgroup.Recipes.Count : sgroup.Recipes.Count(r => r.Available);
                if (recipeCount > 0)
                    groups.Add(group);
            }
            groups.Sort();
            return groups;
        }

        protected override List<List<KeyValuePair<IDataObjectBase, DColor>>> GetSubgroupList() {
            //step 1: calculate the visible recipes for each group (those that pass filter & hidden status)
            string filterString = (FilterTextBox.Text ?? "").ToLowerInvariant();
            bool ignoreAssemblerStatus = IgnoreAssemblerCheckBox.IsChecked == true;
            bool checkRecipeIPs = RecipeNameOnlyFilterCheckBox.IsChecked != true;
            bool showHidden = ShowHiddenCheckBox.IsChecked == true;
            bool includeSuppliers = AsProductCheckBox.IsChecked == true;
            bool includeConsumers = AsIngredientCheckBox.IsChecked == true;
            bool includeFuel = AsFuelCheckBox.IsChecked == true && IsDefaultQuality;
            bool ignoreItem = !KeyItem;
            IItem? filterKeyItem = KeyItem is { Item: IItem filterItem } ? filterItem : null;

            var filteredRecipes = new Dictionary<IGroup, List<List<KeyValuePair<IDataObjectBase, DColor>>>>();
            var filteredRecipeCount = new Dictionary<IGroup, int>();
            foreach (IGroup group in SortedGroups ?? []) {
                int recipeCounter = 0;
                var sgList = new List<List<KeyValuePair<IDataObjectBase, DColor>>>();
                foreach (ISubgroup sgroup in group.Subgroups) {
                    var recipeList = new List<KeyValuePair<IDataObjectBase, DColor>>();
                    foreach (IRecipe recipe in sgroup.Recipes.Where(r => ignoreItem || (filterKeyItem is IItem keyItemForFilter && RecipeMatchesKeyItem(r, keyItemForFilter, includeConsumers, includeSuppliers, includeFuel, ignoreAssemblerStatus, KeyItemTempRange)))) {
                        //quick hidden / enabled / available assembler check (done prior to name check for speed)
                        if ((recipe.Enabled || showHidden) && (recipe.Assemblers.Any(a => a.Enabled) || ignoreAssemblerStatus) && (recipe.Available || ShowUnavailable)) {
                            //name check - recipe name along with all ingredients and products (both friendly name and base name) - if selected
                            if (recipe.LFriendlyName.Contains(filterString) ||
                                recipe.Name.Contains(filterString, StringComparison.OrdinalIgnoreCase) || (checkRecipeIPs && (
                                recipe.IngredientList.Any(i => i.LFriendlyName.Contains(filterString) || i.Name.Contains(filterString, StringComparison.OrdinalIgnoreCase)) ||
                                recipe.ProductList.Any(i => i.LFriendlyName.Contains(filterString) || i.Name.Contains(filterString, StringComparison.OrdinalIgnoreCase))))) {
                                DColor bgColor = !recipe.Enabled ? IRButtonHiddenColor :
                                    (!recipe.Available || !recipe.Assemblers.Any(a => a.Available)) ? IRButtonUnavailableColor :
                                    !recipe.Assemblers.Any(a => a.Enabled) ? IRButtonNoAssemblerColor : IRButtonDefaultColor;
                                recipeCounter++;
                                recipeList.Add(new KeyValuePair<IDataObjectBase, DColor>(recipe, bgColor));
                            }
                        }
                    }
                    sgList.Add(recipeList);
                }
                filteredRecipes.Add(group, sgList);
                filteredRecipeCount.Add(group, recipeCounter);
                UpdateGroupButton(group, (recipeCounter != 0));
            }

            //step 2: select working group (currently selected group, or if it has 0 recipes then the nearest group with >0 recipes)
            SetSelectedGroup(ItemChooserPanel.ChooseWorkingGroup(SortedGroups, SelectedGroup, filteredRecipeCount) ?? SelectedGroup, false);

            return SelectedGroup is not null && filteredRecipes.TryGetValue(SelectedGroup, out var result) ? result : [];
        }

        private RecipeQualityPair SelectedRecipe(IRecipe recipe) =>
            new(recipe, qualitySelectorIndexSet[Math.Max(0, QualitySelector.SelectedIndex)]);

        private static bool ShiftHeld => (InputState.ModifierKeys & Keys.Shift) == Keys.Shift;

        protected override void IRButtonMouseUp(IDataObjectBase obj, MouseButtons button) {
            if (obj is not IRecipe sRecipe)
                return;
            if (button == MouseButtons.Left) //select recipe
            {
                RecipeRequested?.Invoke(this, new RecipeRequestEventArgs(SelectedRecipe(sRecipe)));
                if (!ShiftHeld)
                    ClosePanel(ChooserPanelCloseReason.RecipeSelected);
            } else if (button == MouseButtons.Right) //flip hidden status of recipe
              {
                sRecipe.Enabled = !sRecipe.Enabled;
                UpdateIRButtons(keepScroll: true);
            }
        }

        private void RequestAltNode(RecipeRequestEventArgs args) {
            RecipeRequested?.Invoke(this, args);
            if (!ShiftHeld)
                ClosePanel(ChooserPanelCloseReason.AltNodeSelected);
        }

        private void AddUnSpoilButton_Click(object? sender, RoutedEventArgs e) {
            if (KeyItem is not { Item: IItem spoilKeyItem })
                return;
            if (spoilKeyItem.SpoilOrigins.Count < 2) {
                RecipeRequested?.Invoke(this, new RecipeRequestEventArgs(NodeType.Spoil, NodeDirection.Down));
                ClosePanel(ChooserPanelCloseReason.AltNodeSelected);
            } else {
                //the viewer opens an item chooser for the spoil origin; this panel closes without finalizing the request
                PanelCloseReason = ChooserPanelCloseReason.RequiresItemSelection;
                RecipeRequested?.Invoke(this, new RecipeRequestEventArgs(NodeType.Spoil, NodeDirection.Down));
                ClosePanel(ChooserPanelCloseReason.RequiresItemSelection);
            }
        }

        private void AddUnPlantButton_Click(object? sender, RoutedEventArgs e) {
            if (KeyItem is not { Item: IItem plantKeyItem })
                return;
            if (plantKeyItem.PlantOrigins.Count < 2) {
                RecipeRequested?.Invoke(this, new RecipeRequestEventArgs(NodeType.Plant, NodeDirection.Down));
                ClosePanel(ChooserPanelCloseReason.AltNodeSelected);
            } else {
                PanelCloseReason = ChooserPanelCloseReason.RequiresItemSelection;
                RecipeRequested?.Invoke(this, new RecipeRequestEventArgs(NodeType.Plant, NodeDirection.Down));
                ClosePanel(ChooserPanelCloseReason.RequiresItemSelection);
            }
        }

        internal override void IRButton_MouseHover(IDataObjectBase obj, Rect cellRect) {
            if (obj is not IRecipe recipe || PGViewer.Overlay is not Canvas overlay)
                return;
            rToolTip.SetRecipe(recipe);
            //same vertical offset logic as the original: align near the hovered row, but shift up for tall recipes
            double yoffset = Math.Max(-100, Math.Min(0, 348 - RecipeToolTip.GetRecipeToolTipHeight(recipe)));
            rToolTip.Show(overlay, iconGrid.Surface, cellRect, yoffset);
        }
    }
}
