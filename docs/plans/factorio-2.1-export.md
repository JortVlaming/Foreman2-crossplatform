# Plan: Factorio 2.1 support for preset import

## Goal
*Settings → Import New Preset From Factorio* must produce a working preset on **Factorio 2.1.x** (installed here: 2.1.25, Steam, `~/.local/share/Steam/steamapps/common/Factorio`), and keep working on **2.0.x**.
Success means:
- a vanilla + Space Age import on 2.1 finishes;
- it writes `Presets/<name>.pjson/.json/.dat`;
- the preset loads in the app and a graph built on it solves.

## Background (what already exists)
- Read `PORTING.md` first: architecture, build steps, and visual checks with `FOREMAN_AUTOSHOT` / `FOREMAN_DEBUG_ACTION`.
- **Import flow:** `src/Foreman.App/Forms/PresetImportForm.cs` → core helpers:
  - `src/Foreman.Core/FactorioBenchmarkRunner.cs` runs Factorio headless;
  - `FactorioRunSandbox.cs` gives each run a temporary data folder, so the user's `~/.factorio` is never written;
  - `FactorioBundledModHelper.cs` copies the bundled mod and stamps the installed `factorio_version` into its `info.json`;
  - `FactorioInstallValidator.cs`, `DataCaching/FactorioPathsProcessor.cs` handle install detection and paths.
- **Export mod:** `assets/Mods/foremanexport_2.0.0/` (`info.json`, `instrument-after-data.lua`, `instrument-control.lua`, 825 lines).
  - It dumps prototypes as JSON into the Factorio log/stdout.
  - The core parses that output into a preset: `src/Foreman.Core/DataCaching/Loading/PresetDataLoader.cs`, `EntityDataLoader.cs`, `PresetDataLoader`'s callers, and `PresetExportFormat.cs` (`foreman_export_version`, must stay in sync with `FOREMAN_EXPORT_VERSION` in the Lua).
  - Icons are built from the mod's `icon`/`icons` data by `IconCacheProcessor.cs`.
- **Current failure on 2.1:** the export stops with errors like `LuaRecipePrototype doesn't contain key category`. Known API renames and removals:
  - `category` → `categories`
  - `fuel_category` → `fuel_categories`
  - `fluid_usage_per_tick`, `max_power_output` and `pumping_speed` are gone, or moved.
  
  There are probably more. `PresetImportForm.cs` (~line 452) has a "not compatible with Factorio 2.1" message, which should go away once 2.1 works.
- **Exact 2.1 API reference:** `~/.local/share/Steam/steamapps/common/Factorio/doc-html/` (e.g. `classes/LuaRecipePrototype.html`, `LuaEntityPrototype.html`, `LuaItemPrototype.html`), plus `runtime-api.json` / `prototype-api.json` in that folder if present. They are machine-readable and the best way to list every renamed or removed member. Use these, not memory.
- **Factorio 2.0 reference:** the original Windows source at `/home/user/Documents/Foreman2` (read-only) and the existing Lua.

## Steps
1. **Reproduce.** Build (`cd src/Foreman.App && dotnet build`) and copy `bin/Debug/net10.0` to a scratch folder. Run the import headless:
   `FOREMAN_DEBUG_ACTION=run-preset-import FOREMAN_IMPORT_FACTORIO=<install> FOREMAN_IMPORT_NAME="Test 2.1" FOREMAN_AUTOSHOT="<abs>.png;<long delay>" ./Foreman`
   (see `Forms/PresetDebugActions.cs`; leave `FOREMAN_IMPORT_MODS` unset for auto-detect). Collect the Factorio log from the sandbox / runner output. Do not run Factorio with a shell, and never write into the Factorio install or `~/.factorio`.
2. **Audit the Lua against the 2.1 API.** List every prototype member read in `instrument-control.lua` and `instrument-after-data.lua`, and check each one against the 2.1 docs JSON. Write a small script in your scratchpad that diffs member names, so nothing is found only one crash at a time.
3. **Make the Lua version-aware in one mod.** Do not fork it into a second mod.
   - Branch on `script.active_mods["base"]` (or `helpers.compare_versions`, if it exists in both versions).
   - Prefer feature detection (`pcall` or a `has_member` helper) where an API differs.
   - Keep the **output JSON schema unchanged** wherever possible. Where 2.1 adds information, e.g. recipes with several `categories`, map it onto the existing schema the way the game does: a recipe is craftable by a machine if any of its categories matches the machine's crafting categories. Only extend the schema if the core truly needs it.
   - If you change the schema, bump `FOREMAN_EXPORT_VERSION` together with `PresetExportFormat.CurrentVersion` and update the C# loaders so old presets still load.
4. **Removed fields.** For each removed field, such as `fluid_usage_per_tick` (generators), `max_power_output` and `pumping_speed` (offshore pumps), find the 2.1 replacement in the docs (e.g. `get_fluid_usage_per_tick(quality)`, the offshore-pump `pumping_speed` on the entity prototype, or values from `prototypes.entity[...]`). Emit the same JSON keys.
5. **C# side.** Fix any parsing issues in the core loaders exposed by the 2.1 output. Remove or adjust the "not compatible with 2.1" guard in `PresetImportForm.cs`. Keep the `factorio_version` stamping in `FactorioBundledModHelper`.
6. **End-to-end check on 2.1:**
   - The import completes and the preset files appear in the scratch app's `Presets/`.
   - Load the preset in the app (set `CurrentPresetName` in a scratch `XDG_CONFIG_HOME`, or use a debug action).
   - Use the recipe chooser debug actions to add a recipe and confirm the solver gives non-zero rates. Screenshot it.
   - Spot-check counts (items, recipes, assemblers) against the bundled Space Age 2.0 preset; they should be similar.
7. **Check 2.0 still works.** Run the existing core tests (`cd tests/Foreman.Core.Tests && dotnet test`, 170 currently passing). Inspect the Lua's 2.0 code path carefully, since there is no 2.0 install to run it against. Add C# tests for any loader changes, ideally with a small 2.1 export fixture: a trimmed excerpt of the real output, checked in under `tests/Foreman.Core.Tests/assets/`.

## Constraints
- Use a scratch copy of the app for imports, and never modify the Factorio install or `~/.factorio`. The sandbox already handles this, so don't bypass it.
- Add no new NuGet packages. Make minimal, focused changes outside the files named above.
- `dotnet build` must have 0 errors and the core tests must pass.
- Commit on the current branch (`master`) with conventional commit messages, each ending with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- Update `README.md`, replacing the "Known limitation" paragraph about Factorio 2.1 with the actual support status.

## Final report
- Which API differences you handled, and how.
- Any changes to the schema or C# loaders.
- What you verified end-to-end on 2.1, with counts and screenshots.
- What you could not verify, especially the 2.0 path.
- Any remaining gaps, such as mods that use 2.1-only features.
