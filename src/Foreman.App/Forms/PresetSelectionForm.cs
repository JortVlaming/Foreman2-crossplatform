using Avalonia.Input;
using Foreman.DataCaching;
using Foreman.WinForms;
using System;
using System.Collections.Generic;

namespace Foreman {
    public partial class PresetSelectionForm : ModalWindow {
        /// <summary>One row of the preset list (replaces the WinForms ListViewItem).</summary>
        private sealed class PresetRow(PresetErrorPackage package, string mods, string items, string recipes, string toolTipText) {
            public PresetErrorPackage Package { get; } = package;
            public string Name => Package.Preset.Name;
            public string Mods { get; } = mods;
            public string Items { get; } = items;
            public string Recipes { get; } = recipes;
            public string ToolTipText { get; } = toolTipText;
        }

        public Preset? ChosenPreset { get; set; }
        private readonly List<PresetErrorPackage> PresetErrors;

        public PresetSelectionForm(List<PresetErrorPackage> presetErrors) {
            PresetErrors = presetErrors;
            PresetErrors.Sort();
            InitializeComponent();

            static float Ratio(int good, int total) => total == 0 ? 1f : (float)good / total;

            var rows = new List<PresetRow>();
            foreach (PresetErrorPackage pePackage in PresetErrors) {
                float[] compatibility =
                [
                    Ratio(pePackage.RequiredMods.Count - pePackage.MissingMods.Count - pePackage.WrongVersionMods.Count - pePackage.AddedMods.Count, pePackage.RequiredMods.Count),
                    Ratio(pePackage.RequiredItems.Count - pePackage.MissingItems.Count, pePackage.RequiredItems.Count),
                    Ratio(pePackage.RequiredRecipes.Count - pePackage.MissingRecipes.Count - pePackage.IncorrectRecipes.Count, pePackage.RequiredRecipes.Count)
                ];

                string toolTip =
                    string.Format(DisplayCulture.Format, "Mods:\n") +
                    string.Format(DisplayCulture.Format, "     ({0}) Correct\n", (pePackage.RequiredMods.Count - pePackage.MissingMods.Count - pePackage.WrongVersionMods.Count)) +
                    string.Format(DisplayCulture.Format, "     ({0}) Missing\n", (pePackage.MissingMods.Count)) +
                    string.Format(DisplayCulture.Format, "     ({0}) Extra\n", (pePackage.AddedMods.Count)) +
                    string.Format(DisplayCulture.Format, "     ({0}) Wrong Version\n", (pePackage.WrongVersionMods.Count)) +
                    string.Format(DisplayCulture.Format, "Items:\n") +
                    string.Format(DisplayCulture.Format, "     ({0}) Correct\n", (pePackage.RequiredItems.Count - pePackage.MissingItems.Count)) +
                    string.Format(DisplayCulture.Format, "     ({0}) Missing\n", (pePackage.MissingItems.Count)) +
                    string.Format(DisplayCulture.Format, "Recipes:\n") +
                    string.Format(DisplayCulture.Format, "     ({0}) Correct\n", (pePackage.RequiredRecipes.Count - pePackage.MissingRecipes.Count - pePackage.IncorrectRecipes.Count)) +
                    string.Format(DisplayCulture.Format, "     ({0}) Missing\n", (pePackage.MissingRecipes.Count)) +
                    string.Format(DisplayCulture.Format, "     ({0}) Incorrect", (pePackage.IncorrectRecipes.Count));

                rows.Add(new PresetRow(pePackage,
                    compatibility[0].ToString("%00", DisplayCulture.Format),
                    compatibility[1].ToString("%00", DisplayCulture.Format),
                    compatibility[2].ToString("%00", DisplayCulture.Format),
                    toolTip));
            }
            PresetSelectionListView.ItemsSource = rows;
        }

        private void ConfirmSelection() {
            if (PresetSelectionListView.SelectedItem is PresetRow row) {
                ChosenPreset = row.Package.Preset;
                DialogResult = DialogResult.OK;
            }
        }

        private void ConfirmationButton_Click(object? sender, EventArgs e) => ConfirmSelection();

        private void CancellingButton_Click(object? sender, EventArgs e) {
            ChosenPreset = null;
            DialogResult = DialogResult.Cancel;
        }

        private void PresetSelectionListView_MouseDoubleClick(object? sender, TappedEventArgs e) => ConfirmSelection();
    }
}
