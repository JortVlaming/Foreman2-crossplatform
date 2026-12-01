using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.Linq;
using Brushes = Avalonia.Media.Brushes;

namespace Foreman {
    /// <summary>Lets the user pick the researched science packs and sets the enabled objects accordingly.</summary>
    public class SciencePacksLoadForm : ModalWindow {
        private readonly Dictionary<Border, bool> SciencePackButtons;
        private static readonly IBrush EnabledPackBGColor = Brushes.DeepSkyBlue;
        private static readonly IBrush DisabledPackBGColor = Brushes.DarkRed;
        private const int IconSize = 48; //actually a bit smaller due to button padding, but whatever.
        private const int MaxColumns = 14;

        private readonly DataCache DCache;
        private readonly HashSet<IDataObjectBase> EnabledObjects;
        private readonly UniformGrid SciencePackTable = new();

        public SciencePacksLoadForm(DataCache cache, HashSet<IDataObjectBase> enabledObjects) {
            DCache = cache;
            EnabledObjects = enabledObjects;
            SciencePackButtons = [];

            InitializeComponent();
            PopulateSciencePackOptions();
        }

        private void InitializeComponent() {
            Title = "Select researched science packs";
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            MinWidth = 304;

            var confirm = new Button { Content = "Confirm", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, IsDefault = true };
            confirm.Click += (s, e) => ConfirmationButton_Click();
            var cancel = new Button { Content = "Cancel", Width = 100, HorizontalContentAlignment = HorizontalAlignment.Center, IsCancel = true, Margin = new Thickness(6, 0, 0, 0) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            var buttons = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(cancel, Dock.Right);
            buttons.Children.Add(cancel);
            buttons.Children.Add(confirm);

            var root = new DockPanel { Margin = new Thickness(6) };
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            SciencePackTable.HorizontalAlignment = HorizontalAlignment.Center;
            root.Children.Add(SciencePackTable);
            Content = root;
        }

        private void PopulateSciencePackOptions() {
            int count = DCache.SciencePacks.Count;
            if (count == 0)
                return;
            int rowCount = (count / MaxColumns) + (count % MaxColumns > 0 ? 1 : 0);
            int columnCount = (count / rowCount) + (count % rowCount > 0 ? 1 : 0);
            SciencePackTable.Columns = columnCount;
            SciencePackTable.Rows = rowCount;

            foreach (IItem sciencePack in DCache.SciencePacks) {
                var button = new Border {
                    Background = DisabledPackBGColor,
                    Width = IconSize,
                    Height = IconSize,
                    Padding = new Thickness(4),
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Child = new Image { Source = IconImages.ToAvalonia(sciencePack.Icon), Stretch = Stretch.Uniform },
                    Tag = sciencePack,
                };
                ToolTip.SetTip(button, sciencePack.FriendlyName);
                ToolTip.SetShowDelay(button, 200);
                button.PointerReleased += (s, e) => {
                    if (e.InitialPressMouseButton == MouseButton.Left)
                        Button_Click(button);
                };

                SciencePackTable.Children.Add(button);
                SciencePackButtons.Add(button, false);
            }
        }

        private void Button_Click(Border sciPackButton) {
            var sciPack = sciPackButton.Tag as IItem;
            bool enabled = !SciencePackButtons[sciPackButton];
            SciencePackButtons[sciPackButton] = enabled;
            sciPackButton.Background = enabled ? EnabledPackBGColor : DisabledPackBGColor;

            //NOTE: this is a bit wrong and can fail if there are multiple ways of getting to a given science pack (that are on different tech tree groups); ex: T3 science that can be researched either with T1A science or with T1B science (as this will consider it requiring both T1A AND T1B instead of T1A OR T1B)
            //but this situation should ideally never happen -> I dont know any mod that allows this sort of tech tree (wouldnt it be extremely confusing to have 2+ widely different techs that can grant you a science pack???)

            foreach (Border sciButton in SciencePackButtons.Keys.ToArray()) {
                if (enabled) //enable all science packs prerequisites of the clicked science pack
                {
                    if (sciPack is not null && sciButton.Tag is IItem item && DCache.SciencePackPrerequisites[sciPack].Contains(item)) {
                        sciButton.Background = EnabledPackBGColor;
                        SciencePackButtons[sciButton] = true;
                    }
                } else //disable all science packs that have the clicked science pack as their prerequisite
                  {
                    if (sciPack is not null && sciButton.Tag is IItem item && DCache.SciencePackPrerequisites[item].Contains(sciPack)) {
                        sciButton.Background = DisabledPackBGColor;
                        SciencePackButtons[sciButton] = false;
                    }
                }
            }
        }

        private void ConfirmationButton_Click() {
            var acceptedSciencePacks = SciencePackButtons.Where(kvp => kvp.Value).Select(kvp => kvp.Key.Tag as IItem).OfType<IItem>().ToHashSet();
            EnabledObjects.Clear();
            if (DCache.PlayerAssembler is not null)
                EnabledObjects.Add(DCache.PlayerAssembler);

            //go through all technologies, check for fit compared to accepted science packs, and add its recipes to the set of enabled recipes
            foreach (ITechnology tech in DCache.Technologies.Values)
                if (tech.Available && !tech.SciPackList.Except(acceptedSciencePacks).Any())
                    EnabledObjects.UnionWith(tech.UnlockedRecipes);

            //go through all the assemblers, beacons, and modules and add them to the enabled set if at least one of their associated items has at least one production recipe that is in the enabled set.
            foreach (IAssembler assembler in DCache.Assemblers.Values) {
                bool enabled = false;
                foreach (IReadOnlyCollection<IRecipe> recipes in assembler.AssociatedItems.Select(item => item.ProductionRecipes))
                    foreach (IRecipe recipe in recipes)
                        enabled |= EnabledObjects.Contains(recipe);
                if (enabled)
                    EnabledObjects.Add(assembler);
            }

            foreach (IBeacon beacon in DCache.Beacons.Values) {
                bool enabled = false;
                foreach (IReadOnlyCollection<IRecipe> recipes in beacon.AssociatedItems.Select(item => item.ProductionRecipes))
                    foreach (IRecipe recipe in recipes)
                        enabled |= EnabledObjects.Contains(recipe);
                if (enabled)
                    EnabledObjects.Add(beacon);
            }

            foreach (IModule module in DCache.Modules.Values) {
                bool enabled = false;
                foreach (IRecipe recipe in module.AssociatedItem.ProductionRecipes)
                    enabled |= EnabledObjects.Contains(recipe);
                if (enabled)
                    EnabledObjects.Add(module);
            }

            DialogResult = DialogResult.OK;
        }
    }
}
