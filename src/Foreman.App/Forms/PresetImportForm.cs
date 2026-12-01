using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Foreman.Controls;
using Foreman.DataCaching;
using Foreman.WinForms;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman {
    /// <summary>
    /// Imports a new preset by running the user's Factorio install headlessly with Foreman's export mod and
    /// processing the exported data + icons into Presets/&lt;name&gt;.pjson/.json/.dat.
    /// On Linux/macOS the run happens in a temporary sandbox (<see cref="FactorioRunSandbox"/>): the user's mods folder,
    /// mod-list.json and user data folder are never modified. On Windows the original behaviour (export mod copied into the
    /// mods folder for the duration of the run) is kept.
    /// </summary>
    public class PresetImportForm : ModalWindow {
        private static readonly char[] ExtraChars = ['(', ')', '-', '_', '.', ' '];
        private readonly CancellationTokenSource cts;

        public string NewPresetName { get; private set; }
        public bool ImportStarted { get; private set; }

        private readonly ComboBox FactorioLocationComboBox;
        private readonly ComboBox ModsLocationComboBox;
        private readonly Button FactorioBrowseButton;
        private readonly Button ModsBrowseButton;
        private readonly TextBox PresetNameTextBox;
        private readonly Control FactorioLocationGroup;
        private readonly Control FactorioModLocationGroup;
        private readonly Control FactorioSettingsGroup;
        private readonly Control PresetNameGroup;
        private readonly CustomProgressBar ImportProgressBar;
        private readonly Button OKButton;
        private readonly Button CancelImportButton;
        private readonly Button CancelImportButtonB;
        private bool filteringName;
        private bool importRunning;
        private Version? importFactorioVersion;

        private static bool UseSandbox => !OperatingSystem.IsWindows();
        private static string StartupPath => AppPaths.StartupPath;

        public PresetImportForm() {
            NewPresetName = "";
            ImportStarted = false;
            cts = new CancellationTokenSource();

            Title = "Import Preset";
            Width = 560;
            SizeToContent = SizeToContent.Height;
            CanResize = false;

            //factorio location
            FactorioLocationComboBox = new ComboBox { IsEditable = true, HorizontalAlignment = HorizontalAlignment.Stretch };
            FactorioBrowseButton = new Button { Content = "Browse..." };
            FactorioBrowseButton.Click += FactorioBrowseButton_Click;
            ToolTip.SetTip(FactorioLocationComboBox, "Factorio install folder (contains bin/ and data/). Steam: ~/.local/share/Steam/steamapps/common/Factorio");
            FactorioLocationGroup = PresetFormHelpers.Group("Factorio Location:", PresetFormHelpers.RowWithButton(FactorioLocationComboBox, FactorioBrowseButton));

            //mods location
            ModsLocationComboBox = new ComboBox { IsEditable = true, HorizontalAlignment = HorizontalAlignment.Stretch };
            ModsBrowseButton = new Button { Content = "Browse..." };
            ModsBrowseButton.Click += ModsBrowseButton_Click;
            ToolTip.SetTip(ModsLocationComboBox, "Folder holding mod-list.json and the mod zips (e.g. ~/.factorio/mods). Leave blank to use the mods folder of the selected install's user data folder.");
            FactorioModLocationGroup = PresetFormHelpers.Group("Mod Folder Location (leave blank for auto-detect):", PresetFormHelpers.RowWithButton(ModsLocationComboBox, ModsBrowseButton));

            //settings note
            var notePanel = new StackPanel { Spacing = 4 };
            notePanel.Children.Add(new TextBlock {
                Inlines = [
                    new Avalonia.Controls.Documents.Run("NOTE: ") { FontWeight = FontWeight.Bold },
                    new Avalonia.Controls.Documents.Run("Language, Active Mods, and Mod options are to be set within Factorio!"),
                ],
                TextWrapping = TextWrapping.Wrap,
            });
            if (UseSandbox)
                notePanel.Children.Add(new TextBlock {
                    Text = "Factorio is run headless in a temporary folder - your mods folder, mod list and saves are not modified, and a running game does not need to be closed.",
                    TextWrapping = TextWrapping.Wrap,
                    Opacity = 0.75,
                });
            FactorioSettingsGroup = PresetFormHelpers.Group("Factorio Settings:", notePanel);

            //preset name
            PresetNameTextBox = new TextBox { Text = "Factorio 2.0 Space Age", MaxLength = 40, Foreground = Avalonia.Media.Brushes.Black };
            PresetNameTextBox.TextChanged += PresetNameTextBox_TextChanged;
            var nameHint = new TextBlock { Text = "5-40 characters: letters, numbers,\nbrackets, dash or underscore.", Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center };
            var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
            Grid.SetColumn(nameHint, 1);
            nameRow.Children.Add(PresetNameTextBox);
            nameRow.Children.Add(nameHint);
            PresetNameGroup = PresetFormHelpers.Group("Preset Name:", nameRow);

            //progress + buttons
            ImportProgressBar = new CustomProgressBar { IsVisible = false };
            OKButton = new Button { Content = "Import", MinWidth = 90, IsDefault = true, HorizontalContentAlignment = HorizontalAlignment.Center };
            OKButton.Click += OKButton_Click;
            CancelImportButton = new Button { Content = "Cancel", MinWidth = 90, IsCancel = true, HorizontalContentAlignment = HorizontalAlignment.Center };
            CancelImportButton.Click += CancelButton_Click;
            CancelImportButtonB = new Button { Content = "Cancel", MinWidth = 90, IsVisible = false, HorizontalContentAlignment = HorizontalAlignment.Center };
            CancelImportButtonB.Click += CancelButton_Click;

            var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), ColumnSpacing = 8 };
            Grid.SetColumn(ImportProgressBar, 0);
            Grid.SetColumn(CancelImportButtonB, 1);
            Grid.SetColumn(OKButton, 2);
            Grid.SetColumn(CancelImportButton, 3);
            bottom.Children.Add(ImportProgressBar);
            bottom.Children.Add(CancelImportButtonB);
            bottom.Children.Add(OKButton);
            bottom.Children.Add(CancelImportButton);

            Content = new StackPanel {
                Margin = new Avalonia.Thickness(12),
                Spacing = 10,
                Children = { FactorioLocationGroup, FactorioModLocationGroup, FactorioSettingsGroup, PresetNameGroup, bottom },
            };

            var installs = FactorioPathsProcessor.GetFactorioInstallLocations();
            FactorioLocationComboBox.ItemsSource = installs;
            if (installs.Count > 0)
                FactorioLocationComboBox.SelectedIndex = 0;

            //offer the detected mods folders (left blank = auto-detect, as in the original)
            var modFolders = installs.Select(i => FactorioPathsProcessor.GetFactorioUserPath(i, false))
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => Path.Combine(p, "mods"))
                .Where(Directory.Exists)
                .Distinct()
                .ToList();
            ModsLocationComboBox.ItemsSource = modFolders;

            UpdatePresetNameColor(PresetNameTextBox.Text ?? "");
            Opened += (s, e) => PresetNameTextBox.Focus();
            Closing += (s, e) => {
                if (importRunning)
                    cts.Cancel(); //window closed mid-import: stop factorio and clean up
            };
        }

        /// <summary>Debug/verification aid: fills the fields and starts the import (as if Import was clicked).</summary>
        internal void DebugStartImport(string? installPath, string? modsPath, string presetName) {
            if (!string.IsNullOrEmpty(installPath))
                FactorioLocationComboBox.Text = installPath;
            if (!string.IsNullOrEmpty(modsPath))
                ModsLocationComboBox.Text = modsPath;
            PresetNameTextBox.Text = presetName;
            OKButton_Click(null, new Avalonia.Interactivity.RoutedEventArgs());
        }

        private void EnableProgressBar(bool enabled) {
            ImportProgressBar.IsVisible = enabled;
            CancelImportButtonB.IsVisible = enabled;
            if (enabled)
                CancelImportButtonB.Focus();

            FactorioLocationGroup.IsEnabled = !enabled;
            FactorioModLocationGroup.IsEnabled = !enabled;
            FactorioSettingsGroup.IsEnabled = !enabled;
            PresetNameGroup.IsEnabled = !enabled;

            OKButton.IsVisible = !enabled;
            OKButton.IsEnabled = !enabled;
            CancelImportButton.IsVisible = !enabled;
        }

        private async void FactorioBrowseButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            string? selected = await PresetFormHelpers.PickFolderAsync(this, "Select the Factorio install folder", FactorioLocationComboBox.Text);
            if (selected is null)
                return;
            if (FactorioPathsProcessor.TryNormalizeInstallPath(selected, out string installRoot))
                FactorioLocationComboBox.Text = installRoot;
            else
                UserMessages.Show("Selected directory doesnt seem to be a factorio install folder (it should at the very least have \"bin\" and \"data\" folders, with the executable at bin/x64/" + FactorioPathsProcessor.ExecutableFileName + ")");
        }

        private async void ModsBrowseButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            string? selected = await PresetFormHelpers.PickFolderAsync(this, "Select the Factorio mods folder", ModsLocationComboBox.Text);
            if (selected is null)
                return;
            if (File.Exists(Path.Combine(selected, "mod-list.json")))
                ModsLocationComboBox.Text = selected;
            else if (File.Exists(Path.Combine(selected, "mods", "mod-list.json"))) //user data folder selected (~/.factorio)
                ModsLocationComboBox.Text = Path.Combine(selected, "mods");
            else
                UserMessages.Show("Selected directory doesnt seem to be a factorio mods folder (it should at the very least have \"mod-list.json\" file)");
        }

        private void CancelButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            cts.Cancel();
            NewPresetName = "";
            DialogResult = DialogResult.Cancel;
        }

        private async void OKButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            NewPresetName = PresetNameTextBox.Text ?? "";
            string installPath = (FactorioLocationComboBox.Text ?? "").Trim();
            if (!Directory.Exists(installPath)) {
                UserMessages.Show("That directory doesn't seem to exist");
                CleanupFailedImport();
                return;
            }
            if (NewPresetName.Length < 5) {
                UserMessages.Show("Preset name has to be longer than 5!");
                CleanupFailedImport();
                return;
            }

            var existingPresets = PresetCatalog.GetValidPresetsList();
            if (string.Equals(NewPresetName, PresetCatalog.DefaultPreset, StringComparison.OrdinalIgnoreCase)) {
                UserMessages.Show("Cant overwrite default preset!", "", MessageBoxButtons.OK);
                CleanupFailedImport();
                return;
            } else if (existingPresets?.Any(p => string.Equals(p.Name, NewPresetName, StringComparison.OrdinalIgnoreCase)) is true) {
                if (UserMessages.Show("This preset name is already in use. Do you wish to overwrite?", "Confirm Overwrite", MessageBoxButtons.YesNo) != DialogResult.Yes) {
                    CleanupFailedImport();
                    return;
                }
            }

            EnableProgressBar(true);

            //quick check to ensure the install path is correct (and accept bin/, bin/x64/ or the executable itself just in case)
            if (FactorioPathsProcessor.TryNormalizeInstallPath(installPath, out string normalized))
                installPath = normalized;

            string factorioExePath = FactorioPathsProcessor.GetExecutablePath(installPath);
            if (!File.Exists(factorioExePath)) {
                EnableProgressBar(false);
                UserMessages.Show("Couldnt find " + FactorioPathsProcessor.ExecutableFileName + " (bin/x64/" + FactorioPathsProcessor.ExecutableFileName + ") - please select a valid Factorio install location");
                CleanupFailedImport();
                return;
            }

            if (!FactorioInstallValidator.TryValidateExecutable(factorioExePath, out string? factorioVersionError, out Version? factorioVersion) || factorioVersion is null) {
                EnableProgressBar(false);
                UserMessages.Show(factorioVersionError ?? "Could not determine the Factorio version.");
                CleanupFailedImport();
                return;
            }

            string modsPath = (ModsLocationComboBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(modsPath) || !File.Exists(Path.Combine(modsPath, "mod-list.json"))) {
                string userDataPath = FactorioPathsProcessor.GetFactorioUserPath(installPath, true);
                if (string.IsNullOrEmpty(userDataPath)) {
                    EnableProgressBar(false);
                    UserMessages.Show("Couldnt auto-locate the mods folder - please manually locate the folder");
                    CleanupFailedImport();
                    return;
                }
                modsPath = Path.Combine(userDataPath, "mods");
            }

            //we now have the two paths to use - installPath and modsPath. can begin processing Factorio
            IProgress<KeyValuePair<int, string>> progress = new Progress<KeyValuePair<int, string>>(value => {
                if (value.Key > ImportProgressBar.Value)
                    ImportProgressBar.Value = value.Key;
                if (!string.IsNullOrEmpty(value.Value) && value.Value != ImportProgressBar.CustomText)
                    ImportProgressBar.CustomText = value.Value;
            });
            var token = cts.Token;

            var stopwatch = Stopwatch.StartNew();
            ImportStarted = true;
            importRunning = true;
            string foremanModName = "foremanexport_" + factorioVersion.Major.ToString(CultureInfo.InvariantCulture) + ".0.0";
            string result;
            try {
            importFactorioVersion = factorioVersion;
                result = await ProcessPreset(installPath, foremanModName, modsPath, progress, token);
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Preset import failed");
                UserMessages.Show("Foreman export could not be completed - unexpected error:\n" + ex.Message);
                result = "";
            } finally {
                importRunning = false;
            }
            NewPresetName = result;
            ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "Preset import time: {0} seconds.", (stopwatch.ElapsedMilliseconds / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)));

            await Dispatcher.UIThread.InvokeAsync(() => {
                if (!string.IsNullOrEmpty(NewPresetName))
                    DialogResult = DialogResult.OK;
                else if (IsVisible)
                    EnableProgressBar(false);
            });
        }

        /// <summary>Where factorio runs: the sandbox (non-windows) or the user's own mods folder (windows, original behaviour).</summary>
        private sealed class RunEnvironment(string modsPath, List<string> baseArgs, string tempSavePath, FactorioRunSandbox? sandbox) {
            public string ModsPath { get; } = modsPath;
            public List<string> BaseArgs { get; } = baseArgs;
            public string TempSavePath { get; } = tempSavePath;
            public FactorioRunSandbox? Sandbox { get; } = sandbox;
            public string LogHint => Sandbox is null
                ? "Check factorio-current.log in your Factorio user data folder"
                : "Check " + Path.Combine(StartupPath, "factorio-export.log") + " (the Factorio log of the export run)";
        }

        private Task<string> ProcessPreset(string installPath, string foremanModName, string modsPath, IProgress<KeyValuePair<int, string>> progress, CancellationToken token) {
            return Task.Run(async () => {
                //prepare for running factorio
                string exePath = FactorioPathsProcessor.GetExecutablePath(installPath);
                string presetPath = PresetProcessor.GetPresetPath(NewPresetName, "");
                string readDataPath = FactorioPathsProcessor.GetFactorioReadDataPath(installPath);
                if (!File.Exists(exePath)) {
                    UserMessages.Show(FactorioPathsProcessor.ExecutableFileName + " not found..."); //considering that we got here with executable checks, this is a bit redundant. but whatevs.
                    CleanupFailedImport();
                    return "";
                }

                RunEnvironment env;
                if (UseSandbox) {
                    try {
                        var sandbox = FactorioRunSandbox.Create(readDataPath, modsPath, FactorioPathsProcessor.GetConfigIniPath(installPath), "foremanexport", "foremansavereader");
                        env = new RunEnvironment(sandbox.ModsPath, [.. sandbox.BaseArguments], Path.Combine(sandbox.Root, "temp-save.zip"), sandbox);
                    } catch (Exception e) {
                        UserMessages.Show("Could not prepare a temporary folder for running Factorio:\n" + e.Message);
                        ErrorLogging.LogException(e, "error while creating the factorio sandbox");
                        CleanupFailedImport();
                        return "";
                    }
                } else {
                    //ensure mod path exists and doesnt have the foreman export mod in it
                    try {
                        if (!Directory.Exists(modsPath))
                            Directory.CreateDirectory(modsPath);
                        if (Directory.Exists(Path.Combine(modsPath, foremanModName)))
                            Directory.Delete(Path.Combine(modsPath, foremanModName), true);
                    } catch (Exception e) {
                        if (e is UnauthorizedAccessException) {
                            UserMessages.Show("Insufficient access to the factorio mods folder. Please ensure factorio mods are in an accessible folder, or launch Foreman with Administrator privileges.");
                            ErrorLogging.LogException(e, "insufficient access to factorio mods folder");
                        } else {
                            UserMessages.Show("Unknown error trying to access factorio mods folder. Sorry");
                            ErrorLogging.LogException(e, "error while accessing factorio mods folder");
                        }
                        CleanupFailedImport(modsPath);
                        return "";
                    }
                    env = new RunEnvironment(modsPath, ["--mod-directory", modsPath], Path.Combine(StartupPath, "temp-save.zip"), null);
                }

                try {
                    return await RunExport(env, exePath, installPath, readDataPath, foremanModName, presetPath, progress, token);
                } finally {
                    env.Sandbox?.Dispose();
                    if (File.Exists(env.TempSavePath))
                        File.Delete(env.TempSavePath);
                }
            }, CancellationToken.None);
        }

        private async Task<string> RunExport(RunEnvironment env, string exePath, string installPath, string readDataPath, string foremanModName, string presetPath, IProgress<KeyValuePair<int, string>> progress, CancellationToken token) {
            string runModsPath = env.ModsPath;

            progress.Report(new KeyValuePair<int, string>(10, "Running Factorio - creating test save."));
            FactorioRunResult createRun = FactorioBenchmarkRunner.Run(
                exePath,
                [.. env.BaseArgs, "--create", env.TempSavePath],
                token,
                () => CleanupFailedImport(runModsPath),
                installPath);

            if (string.IsNullOrEmpty(createRun.Output) && token.IsCancellationRequested)
                return "";

            if (FactorioBenchmarkRunner.IsAnotherInstanceRunning(createRun.Output)) {
                UserMessages.Show("Foreman export could not be completed because this instance of Factorio is currently running. Please stop expanding the factory for just a brief moment and let the export commence in peace!");
                CleanupFailedImport(runModsPath);
                return "";
            }

            if (ReportFactorioCrashIfNeeded(createRun, "creating the test save for preset export", env))
                return "";

            if (!File.Exists(env.TempSavePath)) {
                UserMessages.Show(
                    "Factorio did not create the test save (temp-save.zip) needed for preset export.\n\n" +
                    "Factorio may have crashed or exited early. " + env.LogHint + " " +
                    "and try disabling mods until you can create a new game with the same mod list.");
                ErrorLogging.LogLine($"Foreman preset export: temp-save.zip missing after --create (exit code {createRun.ExitCode}).");
                WriteExportFailureLog(createRun.Output, env);
                CleanupFailedImport(runModsPath);
                return "";
            }

            FactorioModListHelper.SetModState(runModsPath, "foremanexport", enabled: true, removeFromListWhenDisabled: false);

            try {
                FactorioBundledModHelper.CopyToModsFolder(foremanModName, runModsPath, importFactorioVersion, "info.json", "instrument-after-data.lua", "instrument-control.lua");
            } catch (Exception e) {
                if (e is UnauthorizedAccessException) {
                    UserMessages.Show("Insufficient access to copy foreman export mod files (Mods/" + foremanModName + "/) to the factorio mods folder. Please ensure factorio mods are in an accessible folder, or launch Foreman with Administrator privileges.");
                    ErrorLogging.LogException(e, "copying of foreman export mod files failed - insufficient access");
                } else {
                    UserMessages.Show("could not copy foreman export mod files (Mods/" + foremanModName + "/) to the factorio mods folder. Reinstall foreman?");
                    ErrorLogging.LogException(e, "copying of foreman export mod files failed");
                }
                CleanupFailedImport(runModsPath, foremanModName: foremanModName);
                return "";
            }

            progress.Report(new KeyValuePair<int, string>(20, "Running Factorio - foreman export scripts."));
            FactorioRunResult exportRun = FactorioBenchmarkRunner.Run(
                exePath,
                [.. env.BaseArgs, "--instrument-mod", "foremanexport", "--benchmark", env.TempSavePath, "--benchmark-ticks", "1", "--benchmark-runs", "1"],
                token,
                () => CleanupFailedImport(runModsPath, foremanModName: foremanModName),
                installPath);

            string resultString = exportRun.Output;

            if (string.IsNullOrEmpty(resultString) && token.IsCancellationRequested)
                return "";

            if (ReportFactorioCrashIfNeeded(exportRun, "running the preset export scripts", env))
                return "";

            if (File.Exists(env.TempSavePath))
                File.Delete(env.TempSavePath);
            if (Directory.Exists(Path.Combine(runModsPath, foremanModName)))
                Directory.Delete(Path.Combine(runModsPath, foremanModName), true);

            progress.Report(new KeyValuePair<int, string>(25, "Processing mod files."));

            if (FactorioBenchmarkRunner.IsAnotherInstanceRunning(resultString)) {
                UserMessages.Show("Foreman export could not be completed because this instance of Factorio is currently running. Please stop expanding the factory for just a brief moment and let the export commence in peace!");
                CleanupFailedImport(runModsPath);
                return "";
            }

            if (!FactorioBenchmarkRunner.TryExtractSection(resultString, "<<<START-EXPORT-P1>>>", "<<<END-EXPORT-P1>>>", out string iconString) ||
                !FactorioBenchmarkRunner.TryExtractSection(resultString, "<<<START-EXPORT-P2>>>", "<<<END-EXPORT-P2>>>", out string dataString) ||
                !FactorioBenchmarkRunner.TryExtractSection(resultString, "<<<START-EXPORT-LN>>>", "<<<END-EXPORT-LN>>>", out string lnamesString)) {
                bool exportScriptApiError = resultString.Contains("__foremanexport__/", StringComparison.Ordinal) && resultString.Contains("doesn't contain key", StringComparison.Ordinal);
                string failureMessage = resultString.Contains("temp-save.zip does not exist", StringComparison.Ordinal)
                    ? "Foreman export could not finish because Factorio could not load the test save (temp-save.zip). " +
                      "The save may not have been created in the previous step; " + env.LogHint + " for crashes or errors."
                    : exportScriptApiError && importFactorioVersion is { } v && (v.Major > 2 || v.Minor > 1)
                    ? "Foreman export could not be completed - Foreman's export script is not compatible with the modding API of Factorio " + v + " yet (Factorio 2.0.x and 2.1.x are supported). " + env.LogHint + " for details."
                    : "Foreman export could not be completed - possible mod conflict detected. Please run Factorio and ensure it can successfully load to menu before retrying.";
                UserMessages.Show(failureMessage);
                ErrorLogging.LogLine("Foreman export failed partway. Consult errorExporting.json for full output (and search for <<<END-EXPORT-P1>>> or <<<END-EXPORT-P2>>>, at least one of which is missing)");
                WriteExportFailureLog(resultString, env);
                CleanupFailedImport(runModsPath);
                return "";
            }
#if DEBUG
            Utf8File.WriteAllText(Path.Combine(StartupPath, "debugExporting.json"), resultString);
#endif

            lnamesString = lnamesString.Replace("\n", "").Replace("\r", "").Replace("<#~#>", "\n");

            string[] lnames = lnamesString.Split('\n'); //keep empties - we know where they are!
            var localisedNames = new Dictionary<string, string>(); //this is the link between the 'lid' property and the localised names in dataString
            for (int i = 0; i < lnames.Length / 2; i++)
                localisedNames.Add('$' + i.ToString(CultureInfo.InvariantCulture), lnames[(i * 2) + 1].Replace("Unknown key: \"", "").Replace("\"", ""));

            JsonObject? iconJObject;
            JsonObject? dataJObject;
            try {
                iconJObject = PresetJson.ParseObject(iconString);
                dataJObject = PresetJson.ParseObject(dataString);
            } catch (Exception ex) {
                UserMessages.Show("Foreman export could not be completed - unknown json parsing error.\nSorry");
                ErrorLogging.LogException(ex, "json parsing of export mod output failed (" + foremanModName + "); consult _iconJObjectOut.json and _dataJObjectOut.json");
                Utf8File.WriteAllText(Path.Combine(StartupPath, "_iconJObjectOut.json"), iconString);
                Utf8File.WriteAllText(Path.Combine(StartupPath, "_dataJObjectOut.json"), dataString);
                CleanupFailedImport(runModsPath);
                return "";
            }

            //now to trawl over the dataJObject entities and replace any 'lid' with 'localised_name'
            foreach (string groupName in PresetJson.GetObjectPropertyNames(dataJObject)) {
                if (dataJObject[groupName] is not JsonArray set)
                    continue;
                foreach (JsonNode? obj in set) {
                    if (obj is JsonObject jobject && PresetJson.GetString(jobject, "lid") is string lid) {
                        jobject["localised_name"] = localisedNames.TryGetValue(lid, out string? lname) ? lname : "";
                        jobject.Remove("lid");
                    }
                }
            }

            //save new preset (data)
            Directory.CreateDirectory(Path.GetDirectoryName(presetPath)!);
            Utf8File.WriteAllText(presetPath + ".pjson", PresetJson.WriteIndented(dataJObject));
            File.Copy(Path.Combine(StartupPath, "baseCustom.json"), presetPath + ".json", true);

            if (token.IsCancellationRequested) {
                CleanupFailedImport(runModsPath, presetPath, foremanModName);
                return "";
            }

            //now we need to process icons. This is done by the IconProcessor.
            var modSet = new Dictionary<string, string>();
            foreach (JsonNode objJToken in PresetJson.EnumerateArray(dataJObject, "mods"))
                if (PresetJson.GetString(objJToken, "name") is string name && PresetJson.GetString(objJToken, "version") is string version)
                    modSet.TryAdd(name.ToLowerInvariant(), version);

            using (var icProcessor = new IconCacheProcessor()) {
                if (!icProcessor.PrepareModPaths(modSet, runModsPath, readDataPath, token)) {
                    if (!token.IsCancellationRequested) {
                        UserMessages.Show("Mod inconsistency detected. Try to see if launching Factorio gives an error?");
                        ErrorLogging.LogLine("Mod parsing failed - the list of mods provided could not be mapped to the existing mod folders & zip files.");
                    }
                    CleanupFailedImport(runModsPath, presetPath, foremanModName);
                    return "";
                }

                if (!await icProcessor.CreateIconCache(iconJObject, presetPath + ".dat", progress, 30, 100, token).ConfigureAwait(false)) {
                    if (!token.IsCancellationRequested) {
                        ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "{0}/{1} images were not found while processing icons.", icProcessor.FailedPathCount, icProcessor.TotalPathCount));
                        if (UserMessages.Show(string.Format(DisplayCulture.Format, "{0}/{1} images that were processed for icons were not found and thus some icons are likely wrong/empty. Do you still wish to continue with the preset import?", icProcessor.FailedPathCount, icProcessor.TotalPathCount), "Confirm Preset Import", MessageBoxButtons.YesNo) != DialogResult.Yes) {
                            CleanupFailedImport(runModsPath, presetPath, foremanModName);
                            return "";
                        }
                    } else {
                        CleanupFailedImport(runModsPath, presetPath, foremanModName);
                        return "";
                    }
                }
            }

            FactorioModListHelper.SetModState(runModsPath, "foremanexport", enabled: false, removeFromListWhenDisabled: true);
            return NewPresetName;
        }

        private static void WriteExportFailureLog(string output, RunEnvironment env) {
            try {
                Utf8File.WriteAllText(Path.Combine(StartupPath, "errorExporting.json"), output);
                env.Sandbox?.TryCopyLog(Path.Combine(StartupPath, "factorio-export.log"));
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Failed to write export failure log");
            }
        }

        private bool ReportFactorioCrashIfNeeded(FactorioRunResult run, string phaseDescription, RunEnvironment env) {
            if (!run.Crashed)
                return false;

            UserMessages.Show(
                "Factorio crashed while " + phaseDescription + ".\n\n" +
                "This is usually caused by a bug in one of your enabled mods, not by Foreman. " +
                env.LogHint + " for details, " +
                "then try disabling mods until Factorio can start a new game with the same mod list.");
            ErrorLogging.LogLine("Foreman preset export: Factorio crash during " + phaseDescription + " (exit code " + run.ExitCode + ").");
            WriteExportFailureLog(run.Output, env);
            CleanupFailedImport(env.ModsPath);
            return true;
        }

        private void CleanupFailedImport(string modsPath = "", string presetPath = "", string foremanModName = "") {
            try {
                if (!string.IsNullOrEmpty(modsPath))
                    FactorioModListHelper.SetModState(modsPath, "foremanexport", enabled: false, removeFromListWhenDisabled: true);

                NewPresetName = "";

                string tempSavePath = Path.Combine(StartupPath, "temp-save.zip");
                if (File.Exists(tempSavePath))
                    File.Delete(tempSavePath);

                if (!string.IsNullOrEmpty(modsPath) && !string.IsNullOrEmpty(foremanModName) && Directory.Exists(Path.Combine(modsPath, foremanModName)))
                    Directory.Delete(Path.Combine(modsPath, foremanModName), true);

                if (!string.IsNullOrEmpty(presetPath)) {
                    foreach (string ext in new[] { ".pjson", ".json", ".dat" })
                        if (File.Exists(presetPath + ext))
                            File.Delete(presetPath + ext);
                }
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Cleanup of failed preset import failed");
            }
        }

        private void PresetNameTextBox_TextChanged(object? sender, TextChangedEventArgs e) {
            if (filteringName)
                return;
            string text = PresetNameTextBox.Text ?? "";
            int i = PresetNameTextBox.CaretIndex;
            string filteredText = string.Concat(text.Where(c => char.IsLetterOrDigit(c) || ExtraChars.Contains(c)));
            if (filteredText != text) {
                filteringName = true;
                i = Math.Max(i + filteredText.Length - text.Length, 0);
                PresetNameTextBox.Text = filteredText;
                PresetNameTextBox.CaretIndex = Math.Min(i, filteredText.Length);
                filteringName = false;
            }
            UpdatePresetNameColor(filteredText);
        }

        private void UpdatePresetNameColor(string name) {
            var existingPresets = PresetCatalog.GetValidPresetsList();
            Color c = name.Length < 5
                ? Colors.Moccasin
                : existingPresets?.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) is true
                ? Colors.Pink
                : Colors.LightGreen;
            var brush = new SolidColorBrush(c);
            PresetNameTextBox.Background = brush;
            //Fluent theme swaps the background on hover / focus - keep the validation colour visible
            PresetNameTextBox.Resources["TextControlBackgroundFocused"] = brush;
            PresetNameTextBox.Resources["TextControlBackgroundPointerOver"] = brush;
            PresetNameTextBox.Resources["TextControlForegroundFocused"] = Avalonia.Media.Brushes.Black;
            PresetNameTextBox.Resources["TextControlForegroundPointerOver"] = Avalonia.Media.Brushes.Black;
        }
    }
}
