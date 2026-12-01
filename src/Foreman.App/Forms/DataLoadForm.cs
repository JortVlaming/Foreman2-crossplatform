using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Foreman.DataCaching;
using Foreman.WinForms;
using System;
using System.Collections.Generic;

namespace Foreman {
    /// <summary>Progress window shown while a preset (items, recipes, icons) is loaded.</summary>
    public sealed class DataLoadForm : ModalWindow {
        private readonly Preset selectedPreset;
        private readonly ProgressBar progressBar;
        private readonly TextBlock status;
        private DataCache? createdDataCache;
        private bool loadInProgress;
        private bool loadCompleted;
        private int currentPercent;

        public DataLoadForm(Preset preset) {
            selectedPreset = preset;
            Title = "Preparing Foreman";
            Width = 460;
            SizeToContent = SizeToContent.Height;
            CanResize = false;
            progressBar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 22 };
            status = new TextBlock { Text = "Loading preset " + preset.Name + "…" };
            Content = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 10, Children = { status, progressBar } };
            Opened += async (s, e) => await LoadAsync();
            Closing += (s, e) => {
                if (loadInProgress && !loadCompleted)
                    e.Cancel = true; // the load cannot be interrupted safely
            };
        }

        private async System.Threading.Tasks.Task LoadAsync() {
            var progress = new Progress<KeyValuePair<int, string>>(value => {
                if (value.Key > currentPercent) {
                    currentPercent = value.Key;
                    progressBar.Value = value.Key;
                }
                if (!string.IsNullOrEmpty(value.Value))
                    status.Text = value.Value;
            });

            createdDataCache = new DataCache(Properties.Settings.Default.UseRecipeBWfilters);
            loadInProgress = true;
            DialogResult loadResult;
            try {
                await createdDataCache.LoadAllData(selectedPreset, progress).ConfigureAwait(false);
                loadCompleted = true;
                loadResult = DialogResult.OK;
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, string.Format(System.Globalization.CultureInfo.InvariantCulture, "Failed to load preset '{0}'", selectedPreset.Name));
                createdDataCache = new DataCache(true);
                loadResult = DialogResult.Abort;
            } finally {
                loadInProgress = false;
            }
            await Dispatcher.UIThread.InvokeAsync(() => DialogResult = loadResult);
        }

        public DataCache? GetDataCache() => createdDataCache;
    }
}
