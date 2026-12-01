using Avalonia.Platform.Storage;
using Foreman.DataCaching;
using Foreman.ProductionGraphView.Annotations;
using Foreman.WinForms;
using SkiaSharp;
using System;
using System.Drawing;
using System.IO;
using Graphics = Foreman.WinForms.Graphics;

namespace Foreman {
    public partial class ImageExportForm : ModalWindow {
        private static readonly float[] Multipliers = [0.05f, 0.1f, 0.2f, 0.5f, 1f, 2f, 3f];
        private static readonly string[] MultiplierNames = ["1/20", "1/10", "1/5", "1/2", "1", "2", "3"];
        private const int DefaultScaleIndex = 4;

        private static readonly FilePickerFileType PngType = new("PNG files (*.png)") { Patterns = ["*.png"], MimeTypes = ["image/png"] };

        private readonly ProductionGraphViewer graphViewer;

        public ImageExportForm(ProductionGraphViewer graphViewer) {
            InitializeComponent();
            this.graphViewer = graphViewer;

            ScaleSelectionBox.ItemsSource = MultiplierNames;
            ScaleSelectionBox.SelectedIndex = DefaultScaleIndex;
            fileTextBox.Text = Path.Combine(ExportDirectory(), "Foreman Production Flowchart.png");
            UpdateSizeLabel();
        }

        /// <summary>"Exported Graphs" next to the app (as in the original), falling back to the user's home if that isn't writable.</summary>
        private static string ExportDirectory() {
            foreach (string candidate in new[] {
                Path.Combine(AppPaths.StartupPath, "Exported Graphs"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Foreman Exported Graphs") }) {
                try {
                    Directory.CreateDirectory(candidate);
                    string probe = Path.Combine(candidate, ".write-test");
                    File.WriteAllText(probe, "");
                    File.Delete(probe);
                    return candidate;
                } catch {
                    // try the next location
                }
            }
            return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        private int SelectedScaleIndex => ScaleSelectionBox.SelectedIndex is int i && i >= 0 && i < Multipliers.Length ? i : DefaultScaleIndex;

        private async void button1_Click(object? sender, EventArgs e) {
            string currentDir = Path.GetDirectoryName(fileTextBox.Text ?? "") is string d && Directory.Exists(d) ? d : ExportDirectory();
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions {
                Title = "Export an Image",
                DefaultExtension = "png",
                FileTypeChoices = [PngType],
                SuggestedFileName = string.IsNullOrEmpty(fileTextBox.Text) ? "Foreman Production Flowchart.png" : Path.GetFileName(fileTextBox.Text),
                SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(currentDir),
                ShowOverwritePrompt = true,
            });
            if (file?.TryGetLocalPath() is string path) {
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    path += ".png";
                fileTextBox.Text = path;
            }
        }

        private void ExportButton_Click(object? sender, EventArgs e) {
            string path = fileTextBox.Text ?? "";
            string? directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(path)
                || string.IsNullOrEmpty(directory)
                || !Directory.Exists(directory)) {
                UserMessages.Show("Directory doesn't exist!");
                return;
            }

            if (Export(graphViewer, path, Multipliers[SelectedScaleIndex], TransparencyCheckBox.IsChecked == true, ViewLimitCheckBox.IsChecked == true))
                Close();
        }

        /// <summary>
        /// Renders the graph (full graph, or just the current view) into a PNG file. Shows a message and returns false on failure.
        /// </summary>
        internal static bool Export(ProductionGraphViewer graphViewer, string path, float scale, bool transparent, bool viewLimited) {
            graphViewer.ClearSelection();

            Rectangle bounds;
            Action<Graphics> configureTransform;
            if (viewLimited) {
                bounds = ViewLimitedBounds(graphViewer);
                configureTransform = graphics => {
                    // same mapping as the on-screen view (origin = top-left of the visible area), scaled by the export multiplier
                    graphics.ScaleTransform(scale, scale);
                    graphics.TranslateTransform(
                        graphViewer.Width / (graphViewer.ViewScale * 2),
                        graphViewer.Height / (graphViewer.ViewScale * 2));
                    graphics.TranslateTransform(graphViewer.ViewOffset.X, graphViewer.ViewOffset.Y);
                };
            } else {
                bounds = graphViewer.GetExportBounds();
                if (!GraphExportBounds.IsExportable(bounds)) {
                    UserMessages.Show("There is nothing to export. Add nodes or annotations to the graph first.");
                    return false;
                }
                configureTransform = graphics => {
                    graphics.ScaleTransform(scale, scale);
                    graphics.TranslateTransform(-bounds.X, -bounds.Y);
                };
            }

            int width = GraphExportBounds.ScaledWidth(bounds, scale);
            int height = GraphExportBounds.ScaledHeight(bounds, scale);
            try {
                using SKSurface? surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
                if (surface is null) {
                    UserMessages.Show(string.Format(DisplayCulture.Format, "The image is too large to export ({0:N0} x {1:N0}). Try a smaller scale.", width, height));
                    return false;
                }
                surface.Canvas.Clear(SKColors.Transparent);
                using (var graphics = new Graphics(surface.Canvas)) {
                    graphics.ResetTransform();
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    if (!transparent)
                        graphics.Clear(graphViewer.BackColor);
                    configureTransform(graphics);
                    graphViewer.Paint(graphics, FullGraph: true);
                }
                surface.Canvas.Flush();

                using SKImage image = surface.Snapshot();
                using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
                using (FileStream stream = File.Create(path))
                    data.SaveTo(stream);
                return true;
            } catch (Exception exception) {
                UserMessages.Show("Error saving image. See log for more details.");
                ErrorLogging.LogException(exception, "Error saving image");
                return false;
            } finally {
                graphViewer.Invalidate(); // element visibility was changed for the full-graph paint
            }
        }

        private static Rectangle ViewLimitedBounds(ProductionGraphViewer graphViewer) =>
            new(0, 0, (int)(graphViewer.Width / graphViewer.ViewScale), (int)(graphViewer.Height / graphViewer.ViewScale));

        private void UpdateSizeLabel() {
            if (graphViewer is null)
                return;
            float scale = Multipliers[SelectedScaleIndex];
            Rectangle bounds = ViewLimitCheckBox.IsChecked == true
                ? ViewLimitedBounds(graphViewer)
                : graphViewer.GetExportBounds();

            if (!GraphExportBounds.IsExportable(bounds)) {
                ImageSizeLabel.Text = "Image Size: — (nothing to export)";
                return;
            }

            int x = GraphExportBounds.ScaledWidth(bounds, scale);
            int y = GraphExportBounds.ScaledHeight(bounds, scale);
            ImageSizeLabel.Text = string.Format(DisplayCulture.Format, "Image Size: {0:N0} x {1:N0}", x, y);
        }

        private void ViewLimitCheckBox_CheckedChanged(object? sender, EventArgs e) => UpdateSizeLabel();

        private void ScaleSelectionBox_SelectedIndexChanged(object? sender, EventArgs e) => UpdateSizeLabel();
    }
}
