using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman {
    /// <summary>
    /// Reads a Factorio save (mods + enabled recipes) by running Factorio headlessly with the foremansavereader mod,
    /// then updates the given enabled-objects set. DialogResult: OK = data loaded and applied, Abort = error while loading
    /// (caller shows an error), Cancel = cancelled / local error (message already shown).
    /// On Linux/macOS the run happens in a temporary sandbox (<see cref="FactorioRunSandbox"/>) so the user's mods folder is untouched.
    /// </summary>
    public class SaveFileLoadForm : ModalWindow {
        private readonly DataCache DCache;
        private readonly HashSet<IDataObjectBase> EnabledObjects;
        public SaveFileInfo? SaveFileInfo { get; set; }
        private readonly CancellationTokenSource cts;

        private readonly string DefaultSaveFileLocation;
        private string saveFilePath;
        private string factorioPath;

        private static bool UseSandbox => !OperatingSystem.IsWindows();
        private const string SaveReaderModName = "foremansavereader_2.0.0";

        public SaveFileLoadForm(DataCache cache, HashSet<IDataObjectBase> enabledObjects) {
            DCache = cache;
            EnabledObjects = enabledObjects;
            SaveFileInfo = null;

            cts = new CancellationTokenSource();

            factorioPath = "";
            saveFilePath = "";

            Title = "Loading Factorio Save";
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 70, HorizontalContentAlignment = HorizontalAlignment.Center };
            cancel.Click += CancellationButton_Click;
            Content = new StackPanel {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                Margin = new Avalonia.Thickness(14),
                Children = {
                    new TextBlock { Text = "Please wait... Running Factorio", FontSize = 16, VerticalAlignment = VerticalAlignment.Center },
                    cancel,
                },
            };

            //check for previous save file location and its validity (or set to "")
            DefaultSaveFileLocation = Properties.Settings.Default.LastSaveFileLocation ?? "";
            string? tempUDirectory = DefaultSaveFileLocation;
            while (!string.IsNullOrEmpty(tempUDirectory) && !string.Equals(Path.GetFileName(tempUDirectory), "saves", StringComparison.OrdinalIgnoreCase))
                tempUDirectory = Path.GetDirectoryName(tempUDirectory);
            if (!string.IsNullOrEmpty(tempUDirectory))
                tempUDirectory = Path.GetDirectoryName(tempUDirectory); //done one more time to get the actual user directory, not the saves folder
            if (!File.Exists(Path.Combine(tempUDirectory ?? "", "factorio-current.log")))
                DefaultSaveFileLocation = "";

            //check default folders for a factorio installation (to fill in the path as the 'default')
            if (string.IsNullOrEmpty(DefaultSaveFileLocation)) {
                List<string> factorioInstallLocations = FactorioPathsProcessor.GetFactorioInstallLocations();
                if (factorioInstallLocations.Count > 0) {
                    string userPath = FactorioPathsProcessor.GetFactorioUserPath(factorioInstallLocations[0], false);
                    if (!string.IsNullOrEmpty(userPath))
                        DefaultSaveFileLocation = Path.Combine(userPath, "saves");
                } else if (Directory.Exists(Path.Combine(FactorioPathsProcessor.GetSystemWriteDataPath(), "saves"))) {
                    DefaultSaveFileLocation = Path.Combine(FactorioPathsProcessor.GetSystemWriteDataPath(), "saves");
                }
            }

            Opened += ProgressForm_Load;
            Closing += (s, e) => cts.Cancel(); //closing (by any means) stops a running factorio
        }

        /// <summary>Debug/verification aid: when set, the file picker is skipped and this save is read.</summary>
        internal string? PreselectedSaveFile { get; set; }

        private async void ProgressForm_Load(object? sender, EventArgs e) {
            DateTime startTime = DateTime.Now;
            string? selected = PreselectedSaveFile;
            if (selected is null) try {
                IStorageFolder? start = Directory.Exists(DefaultSaveFileLocation) ? await StorageProvider.TryGetFolderFromPathAsync(DefaultSaveFileLocation) : null;
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
                    Title = "Select a Factorio save",
                    AllowMultiple = false,
                    SuggestedStartLocation = start,
                    FileTypeFilter = [new FilePickerFileType("factorio saves (*.zip)") { Patterns = ["*.zip"] }],
                });
                selected = files.FirstOrDefault()?.TryGetLocalPath();
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, "Save file dialog failed");
            }

            if (string.IsNullOrEmpty(selected)) {
                SaveFileInfo = null;
                DialogResult = DialogResult.Cancel;
                return;
            }
            saveFilePath = selected;

            var token = cts.Token;
            DialogResult loadResult = await LoadSaveFile(token); //OK: all good, data loaded, ABORT: error during loading, display error message, CANCEL: local error prior to load (message already displayed)
            await Dispatcher.UIThread.InvokeAsync(() => {
                if (!IsVisible)
                    return; //cancelled meanwhile
                if (loadResult == DialogResult.OK)
                    ProcessSaveData();
                DialogResult = loadResult;
            });

            TimeSpan diff = DateTime.Now.Subtract(startTime);
            ErrorLogging.LogLine("Save file load time: " + Math.Round(diff.TotalSeconds, 2) + " seconds.");
        }

        /// <summary>Finds the factorio executable that last used the given user data folder (via its log), falling back to detected installs.</summary>
        private static (string exePath, string installPath) LocateFactorio(string? userDataPath) {
            string currentLog = Path.Combine(userDataPath ?? "", "factorio-current.log");
            if (!OperatingSystem.IsWindows() && FactorioPathsProcessor.GetInstallPathFromLog(currentLog) is string install && FactorioPathsProcessor.IsInstallFolder(install))
                return (FactorioPathsProcessor.GetExecutablePath(install), install);
            if (File.Exists(currentLog) && FactorioPathsProcessor.GetExecutableFromLog(currentLog) is string exe && File.Exists(exe))
                return (exe, FactorioPathsProcessor.GetInstallPathFromExecutable(exe) ?? "");
            var installs = FactorioPathsProcessor.GetFactorioInstallLocations();
            if (installs.Count > 0)
                return (FactorioPathsProcessor.GetExecutablePath(installs[0]), installs[0]);
            return ("", "");
        }

        private Task<DialogResult> LoadSaveFile(CancellationToken token) {
            return Task.Run(() => {
                string modsPath = "";
                FactorioRunSandbox? sandbox = null;
                try {
                    //get factorio path
                    string? userDataPath = saveFilePath;
                    while (!string.IsNullOrEmpty(userDataPath) && !string.Equals(Path.GetFileName(userDataPath), "saves", StringComparison.OrdinalIgnoreCase))
                        userDataPath = Path.GetDirectoryName(userDataPath);
                    userDataPath = string.IsNullOrEmpty(userDataPath) ? null : Path.GetDirectoryName(userDataPath); //done one more time to get the actual user directory, not the saves folder

                    string installPath;
                    (factorioPath, installPath) = LocateFactorio(userDataPath);
                    if (userDataPath is null && !string.IsNullOrEmpty(installPath))
                        userDataPath = FactorioPathsProcessor.GetFactorioUserPath(installPath, false); //save outside of a saves folder: use the install's user data

                    if (!FactorioInstallValidator.TryValidateExecutable(factorioPath, out string? factorioVersionError, out Version? factorioVersion)) {
                        UserMessages.Show(factorioVersionError);
                        return DialogResult.Cancel;
                    }

                    string userModsPath = Path.Combine(userDataPath ?? "", "mods");
                    List<string> baseArgs;
                    if (UseSandbox) {
                        sandbox = FactorioRunSandbox.Create(FactorioPathsProcessor.GetFactorioReadDataPath(installPath), userModsPath, FactorioPathsProcessor.GetConfigIniPath(installPath), "foremanexport", "foremansavereader");
                        modsPath = sandbox.ModsPath;
                        baseArgs = [.. sandbox.BaseArguments];
                    } else {
                        modsPath = userModsPath;
                        baseArgs = [];
                    }

                    //copy the save reader mod to the mods folder
                    if (!Directory.Exists(modsPath))
                        Directory.CreateDirectory(modsPath);
                    try {
                        FactorioBundledModHelper.CopyToModsFolder(SaveReaderModName, modsPath, factorioVersion, "info.json", "instrument-control.lua");
                    } catch (Exception ex) {
                        UserMessages.Show("could not copy foreman save reader mod files (Mods/" + SaveReaderModName + "/) to the factorio mods folder. Reinstall foreman?");
                        ErrorLogging.LogException(ex, "copying of foreman save reader mod files failed");
                        return DialogResult.Abort;
                    }

                    FactorioModListHelper.SetModState(modsPath, "foremansavereader", enabled: true);

                    string runModsPath = modsPath;
                    FactorioRunResult readRun = FactorioBenchmarkRunner.Run(
                        factorioPath,
                        [.. baseArgs, "--instrument-mod", "foremansavereader", "--benchmark", saveFilePath, "--benchmark-ticks", "1", "--benchmark-runs", "1"],
                        token,
                        () => {
                            if (Directory.Exists(Path.Combine(runModsPath, SaveReaderModName)))
                                Directory.Delete(Path.Combine(runModsPath, SaveReaderModName), true);
                        },
                        string.IsNullOrEmpty(installPath) ? null : installPath);

                    string resultString = readRun.Output;

                    if (string.IsNullOrEmpty(resultString) && token.IsCancellationRequested)
                        return DialogResult.Cancel;

                    if (Directory.Exists(Path.Combine(modsPath, SaveReaderModName)))
                        Directory.Delete(Path.Combine(modsPath, SaveReaderModName), true);

                    string exportString = "";
                    if (FactorioBenchmarkRunner.IsAnotherInstanceRunning(resultString)) {
                        UserMessages.Show("File read could not be completed because this instance of Factorio is currently running. Please stop expanding the factory for just a brief moment...");
                        return DialogResult.Cancel;
                    } else if (readRun.Crashed) {
                        sandbox?.TryCopyLog(Path.Combine(AppPaths.StartupPath, "factorio-savereader.log"));
                        UserMessages.Show(
                            "Factorio crashed while reading the save file.\n\n" +
                            "This is usually caused by a mod bug. See " + (sandbox is null ? "factorio-current.log in your Factorio user data folder." : Path.Combine(AppPaths.StartupPath, "factorio-savereader.log") + "."));
                        ErrorLogging.LogLine("Foreman save read: Factorio crash (exit code " + readRun.ExitCode + ").");
                        return DialogResult.Abort;
                    } else if (!FactorioBenchmarkRunner.TryExtractSection(resultString, "<<<START-EXPORT-P0>>>", "<<<END-EXPORT-P0>>>", out exportString)) {
                        sandbox?.TryCopyLog(Path.Combine(AppPaths.StartupPath, "factorio-savereader.log"));
                        ErrorLogging.LogLine("could not process save file due to export not completing. Mod issue? Output:\n" + resultString);
                        return DialogResult.Abort;
                    }
                    //parse output
                    JsonObject export = PresetJson.ParseObject(exportString);

                    var info = new SaveFileInfo();
                    foreach (JsonNode objJToken in PresetJson.EnumerateArray(export, "mods"))
                        if (PresetJson.GetString(objJToken, "name") is string name && PresetJson.GetString(objJToken, "version") is string version)
                            info.Mods[name] = version;
                    foreach (JsonNode objJToken in PresetJson.EnumerateArray(export, "technologies"))
                        if (PresetJson.GetString(objJToken, "name") is string name && PresetJson.GetBool(objJToken, "enabled") is bool enabled)
                            info.Technologies[name] = enabled;
                    foreach (JsonNode objJToken in PresetJson.EnumerateArray(export, "recipes"))
                        if (PresetJson.GetString(objJToken, "name") is string name && PresetJson.GetBool(objJToken, "enabled") is bool enabled)
                            info.Recipes[name] = enabled;
                    SaveFileInfo = info;

                    Properties.Settings.Default.LastSaveFileLocation = Path.GetDirectoryName(saveFilePath) ?? "";
                    Properties.Settings.Default.Save();
                    return DialogResult.OK;
                } catch (Exception ex) {
                    ErrorLogging.LogException(ex, string.Format(CultureInfo.InvariantCulture, "Error reading save file '{0}'", saveFilePath));
                    if (!string.IsNullOrEmpty(modsPath) && Directory.Exists(Path.Combine(modsPath, SaveReaderModName)))
                        Directory.Delete(Path.Combine(modsPath, SaveReaderModName), true);
                    SaveFileInfo = null;
                    return DialogResult.Abort;
                } finally {
                    sandbox?.Dispose();
                }
            }, CancellationToken.None);
        }

        private void ProcessSaveData() {
            int totalMods = DCache.IncludedMods.Count;
            string missingMods = "\nMissing Mods: ";
            string wrongVersionMods = "\nWrong Version Mods: ";
            string newMods = "\nAdded Mods: ";

            foreach (var mod in DCache.IncludedMods) {
                if (mod.Key == "foremanexport" || mod.Key == "foremansavereader" || mod.Key == "core")
                    continue;

                if (SaveFileInfo?.Mods.ContainsKey(mod.Key) is false)
                    missingMods += mod.Key + ", ";
                else if (SaveFileInfo?.Mods[mod.Key] != mod.Value)
                    wrongVersionMods += mod.Key + ", ";
            }
            foreach (var mod in SaveFileInfo?.Mods ?? []) {
                if (mod.Key == "foremanexport" || mod.Key == "foremansavereader" || mod.Key == "core")
                    continue;

                if (!DCache.IncludedMods.ContainsKey(mod.Key))
                    newMods += mod.Key + ", ";
            }
            missingMods = missingMods[..^2];
            if (missingMods == "\nMissing Mods")
                missingMods = "";
            wrongVersionMods = wrongVersionMods[..^2];
            if (wrongVersionMods == "\nWrong Version Mods")
                wrongVersionMods = "";
            newMods = newMods[..^2];
            if (newMods == "\nAdded Mods")
                newMods = "";

            if (!string.IsNullOrEmpty(missingMods) || !string.IsNullOrEmpty(wrongVersionMods) || !string.IsNullOrEmpty(newMods))
                if (UserMessages.Show(string.Format(DisplayCulture.Format, "selected save file mods do not match preset mods; out of {0} mods:", totalMods) + missingMods + wrongVersionMods + newMods + "\nAre you sure you wish to use this save file?", "Save file mod inconsistencies found!", MessageBoxButtons.OKCancel) == DialogResult.Cancel)
                    return;

            //we will not be updating technology based on the read data. we will instead be updating the recipes based on their enabled status. This is due to the possibility that a recipe was 'manually' enabled outside of the default technology unlocks.
            EnabledObjects.Clear();
            if (DCache.PlayerAssembler is not null)
                EnabledObjects.Add(DCache.PlayerAssembler);

            foreach (IRecipe recipe in DCache.Recipes.Values)
                if (recipe.Name.StartsWith("§§", StringComparison.Ordinal) || (SaveFileInfo?.Recipes.ContainsKey(recipe.Name) is true && SaveFileInfo.Recipes[recipe.Name]))
                    EnabledObjects.Add(recipe);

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
        }

        private void CancellationButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            cts.Cancel();
            SaveFileInfo = null;
            DialogResult = DialogResult.Cancel;
        }
    }
}
