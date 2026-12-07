# Foreman 2 — cross-platform fork

> **This is an unofficial fork of [DanielKote/Foreman2](https://github.com/DanielKote/Foreman2), rewritten with AI assistance (Claude) to be cross-platform.**
> The original Foreman 2 is a Windows-only WinForms app. This fork replaces the Windows-only UI so it runs natively without Wine.
> It is not affiliated with or endorsed by the original authors. Please report problems with this fork here, not upstream.

Foreman 2 is a Factorio production-chain planner. What this fork changes:

- **Core** (`src/Foreman.Core`): the original preset loading, OrTools solver, models and save format, nearly unchanged.
  Your existing `.fjson` graphs and presets load as-is, and the solver gives the same results.
  The core keeps the original test suite plus new tests (181 tests).
- **UI** (`src/Foreman.App`): rebuilt on [Avalonia](https://avaloniaui.net/) 11.3, a cross-platform UI toolkit.
  The graph canvas reuses the original drawing code on a small GDI-on-SkiaSharp compatibility layer, so it looks and behaves like the Windows version.
- **Factorio 2.1 support** in the preset export mod (see below).

**Platform status:** developed and tested on **Linux** (X11, and Wayland via XWayland). The code has no Windows-only dependencies left, so Windows and macOS should be possible, but they are untested and have no install script yet. Factorio install detection on macOS is not implemented.

Based on upstream **v2.4.0**. Bundled presets: *Factorio 2.0 Vanilla* and *Factorio 2.0 Space Age*.

## Download

Prebuilt packages are on the [Releases page](https://github.com/JortVlaming/Foreman2-crossplatform/releases):

- **Linux x64** (`…-linux-x64.tar.gz`): extract, then run `./install.sh` (no .NET needed) or start `app/Foreman` directly.
- **Windows x64** (`…-win-x64.zip`): experimental and untested. Extract to a writable folder (not Program Files) and run `Foreman.exe`.

Releases are built by GitHub Actions (`.github/workflows/release.yml`) whenever a `v*` tag is pushed. CI (`ci.yml`) builds on Linux and Windows and runs the tests on every push.

## Install from source (Linux)

Requires the .NET 10 SDK to build. The installed app is self-contained and needs no .NET runtime.

```bash
./install.sh            # builds + installs to ~/.local/share/foreman2, adds "Foreman 2" to the app menu and a `foreman2` command
./install.sh --uninstall  # removes menu entry / command (keeps your presets & graphs)
```

Options: `--prefix DIR` installs elsewhere. `--no-desktop` skips the menu entry, icon and `.fjson` file association.

Run from source instead:

```bash
cd src/Foreman.App && dotnet run
```

## Where things live

| What | Where |
|---|---|
| Program, bundled + imported presets (`Presets/`), saved graphs (`Saved Graphs/`), `errorlog.txt` | install dir (default `~/.local/share/foreman2`) |
| Settings | `~/.config/foreman2/settings.json` |

Re-running `install.sh` updates the program files only. It never deletes imported presets or saved graphs.

## Importing presets for modded games

*Settings → Import Preset* runs your Linux Factorio install headlessly with the bundled export mod, the same way the Windows version does.
Steam (native, Flatpak, Snap) and standalone tarball installs are detected. Each run happens in a temporary sandbox, so your `~/.factorio` mods and settings are never modified.

**Supported Factorio versions:** the export mod works on Factorio **2.0** and **2.1**. It detects the modding API at runtime, so the same mod handles both: in 2.1, recipes with several `categories`, items with several `fuel_categories`, the new product probabilities, generator and offshore-pump getters, and the new quality roll (`chain_probability`, per-quality module effects). Imports have been tested end to end on Factorio 2.1.25 (vanilla + Space Age). The 2.0 code path was reviewed but not re-run against a 2.0 install. Presets exported by older Foreman versions still load. Foreman only suggests regenerating them.

Known gaps on 2.1: Foreman doesn't model the new 2.1 recipe features (per-product `quality_min`/`quality_max`/`quality_change`, ingredient quality, negative quality effects). Mods that are not yet updated for 2.1 will fail to load in Factorio itself, so the import fails too.

## Tests

```bash
cd tests/Foreman.Core.Tests && dotnet test
```

## Notes / differences from the Windows build

- **Completed nodes** (fork-only feature): right-click a node → *Mark as completed* to track what you have already built. The node, its links and every upstream node that only feeds completed nodes are greyed out. To hide them instead, turn on *Settings → Hide completed nodes*. Right-click empty space → *Unmark all completed nodes* resets. The flag is stored in the `.fjson` as an optional `Completed` key, which upstream Foreman ignores.
- Dark mode switches the whole UI to Avalonia's dark theme, not just the colour swap used on Windows.
- Developer aid: `FOREMAN_AUTOSHOT="/abs/out.png;20000"` renders the window to a PNG after the delay and exits. `FOREMAN_DEBUG_ACTION=<name>` runs a registered debug action first. See `PORTING.md`.

## License

The original license applies (`LICENSE.md`). Foreman © Nick Powell (2014) and Daniel Kote (2021).
