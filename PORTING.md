# Porting notes (WinForms → Avalonia, Linux native)

Original source: `/home/user/Documents/Foreman2/Foreman` (C# WinForms, .NET 10, Windows-only). READ-ONLY reference.
This repo: native Linux build. .NET 10 + Avalonia 11.3.9 (Fluent theme) + SkiaSharp 2.88.9 + OrTools (linux-x64).

## Layout
- `src/Foreman.Core` – UI-agnostic core copied nearly verbatim (data cache, solver, models, serialization). Builds/tests on Linux.
  - `Platform/IconBitmap.cs` replaces `System.Drawing.Bitmap` (Skia-backed, BGRA premul). All icons are `IconBitmap`.
  - `Platform/WinFormsCompat.cs`: `MessageBoxButtons`, `MessageBoxIcon`, `DialogResult` enums; `AppPaths.StartupPath` (app dir with Presets/, Graphics/, Mods/), `AppPaths.ConfigDir` (~/.config/foreman2).
- `src/Foreman.App` – Avalonia UI.
  - `Compat/Gdi.cs` – GDI+ API on SkiaSharp in namespace `Foreman.WinForms`: `Graphics`, `Pen`, `SolidBrush`, `Brushes`, `Font`, `FontFamily`, `StringFormat`, `GraphicsPath`, `TextRenderer`, enums. Use when porting custom-drawn code (`OnPaint`).
  - `Compat/Input.cs` – WinForms `Keys`, `MouseButtons`, `MouseEventArgs`, `KeyEventArgs`; `InputState.ModifierKeys/MousePosition` (replaces `Control.ModifierKeys` etc.); `Cursors`; sync `Clipboard`; `Timer`; `UiSync.Run(...)` (run async work synchronously by pumping a nested dispatcher loop).
  - `Compat/GdiControl.cs` – Avalonia control with WinForms-like surface (int Width/Height, `Invalidate()`, `OnPaint(PaintEventArgs)`, Mouse*/Key* events, `PointToClient/PointToScreen`). Use for custom-drawn controls.
  - `Compat/Menus.cs` – `ContextMenuStrip`/`ToolStripMenuItem`/`ToolStripSeparator` facade over Avalonia `ContextMenu`.
  - `Compat/IconImages.cs` – `IconImages.ToAvalonia(IconBitmap)` → cached `Avalonia.Media.Imaging.Bitmap` for `Image` controls.
  - `Compat/ModalWindow.cs` – base class for dialogs: Avalonia `Window` with WinForms semantics. Setting `DialogResult` closes it. `ShowModal()` is synchronous (nested loop), `ShowModalAsync(owner)` is async. `MessageBoxWindow` = message box (`UserMessages.Show` routes there).
  - `Compat/Settings.cs` – `Foreman.Properties.Settings.Default` with the original setting names (JSON-persisted). Call `.Save()`.
  - `Compat/DebugAutoShot.cs` – verification aid (see below).
  - `Controls/FloatingPanel.cs` – base class for panels floating over the graph (choosers, edit panels). Has `Location` (System.Drawing.Point, viewer-client coords), `PanelSize`, `PanelBounds`, `Dispose()` (removes itself from the overlay + raises `Disposed`). Added via `viewer.AddFloatingPanel(panel)` (or `FloatingTooltipControl`).
  - `ProductionGraphView/` – viewer + elements ported verbatim on top of the compat layer. `ProductionGraphViewer : GdiControl`. `viewer.FloatingPanels` enumerates open panels; `viewer.Overlay` is the Avalonia Canvas hosting them.
  - `Forms/MainForm.cs` – main window (Avalonia `Window`, code-only).
  - `Controls/Stubs.*.cs`, `Forms/Stubs.*.cs` – TEMPORARY stubs with the exact public API the rest of the app uses. Replace by real ports and delete the stub file.

## Conventions
- Write UI in C# code (no XAML) – keeps it simple and avoids XAML compile issues. Fluent theme is loaded; DataGrid styles are loaded (package `Avalonia.Controls.DataGrid`).
- Namespaces: keep the original namespaces/class names (`Foreman`, `Foreman.Controls`, ...) so call sites stay unchanged.
- Name clashes: in files that import both `Avalonia.Media` and `Foreman.WinForms`, qualify (`Avalonia.Media.Brushes`, `Foreman.WinForms.Brushes`), or alias `using DPoint = System.Drawing.Point;` etc. `System.Drawing.Point/Size/Rectangle/Color` (System.Drawing.Primitives) are fine to use.
- Prefer behaviour parity with the WinForms original (same options, same labels, same logic), but use idiomatic Avalonia layout (Grid/StackPanel/DockPanel/ScrollViewer/ListBox/TabControl/WrapPanel) rather than absolute pixel layouts. Port the *logic* files nearly verbatim; rewrite the *Designer* files as Avalonia layout.
- Large icon lists: use `ListBox` with `WrapPanel`/virtualizing panel and `ItemTemplate = new FuncDataTemplate<T>(...)` building `Image` + `TextBlock`; tooltips via `ToolTip.SetTip`.
- Linux: no Win32/P-Invoke, no registry. Paths via `Path.Combine`; case-sensitive FS.
- Dependencies: no new NuGet packages unless unavoidable.
- `TreatWarningsAsErrors` is off; keep the build warning-light.

## Build / verify
```
cd src/Foreman.App && dotnet build
cd bin/Debug/net10.0
FOREMAN_AUTOSHOT="/abs/out.png;20000" FOREMAN_DEBUG_ACTION=myaction ./Foreman /abs/path/Flowchart.fjson
```
A real X11/XWayland window opens briefly; after the delay the main window is saved to out.png and every other open window to out.dialog.png, out.dialog2.png… then the app exits. A sample graph: `tests/Foreman.Core.Tests/assets/Flowchart.fjson` (Space Age preset; ~65 nodes; preset load + graph takes ~10 s, so use delay ≥ 20000).
Register debug actions from your own file, e.g.:
```csharp
internal static class MyDebugActions {
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Register() => DebugAutoShot.Actions["open-settings"] = main => { /* open your UI, non-blocking */ };
}
```
(Actions must not block: use `ShowModalAsync`/`Show`, not `ShowModal`.) Look at the PNGs with the Read tool to check your UI.
Core tests: `cd tests/Foreman.Core.Tests && dotnet test`.
