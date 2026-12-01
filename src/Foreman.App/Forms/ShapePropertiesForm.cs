using Foreman.ProductionGraphView.Elements;
using Foreman.WinForms;
using System;
using Color = System.Drawing.Color;

namespace Foreman {
    public partial class ShapePropertiesForm : ModalWindow {
        private readonly ShapeAnnotationElement _element;
        private readonly ProductionGraphViewer _graphViewer;

        private readonly ShapeAnnotationElement.ShapeType _originalShapeType;
        private readonly Color _originalFillColor;
        private readonly Color _originalBorderColor;
        private readonly int _originalBorderWidth;

        private bool _loading = true;
        private bool _finished;

        public ShapePropertiesForm(ShapeAnnotationElement element) {
            InitializeComponent();
            _element = element;
            _graphViewer = element.GraphViewer;

            _originalShapeType = element.CurrentShapeType;
            _originalFillColor = element.FillColor;
            _originalBorderColor = element.BorderColor;
            _originalBorderWidth = element.BorderWidth;

            ShapeTypeCombo.SelectedIndex = element.CurrentShapeType == ShapeAnnotationElement.ShapeType.Ellipse ? 1 : 0;
            BorderWidthInput.Value = Math.Max(BorderWidthInput.Minimum, Math.Min(BorderWidthInput.Maximum, element.BorderWidth));

            NoFillCheckBox.IsChecked = element.FillColor.A == 0;
            bool noFill = NoFillCheckBox.IsChecked == true;
            FillColorButton.IsEnabled = !noFill;
            FillAlphaTrack.IsEnabled = !noFill;
            UpdateFillButton();
            UpdateBorderButton();
            _loading = false;
        }

        private void ShapeTypeCombo_SelectedIndexChanged(object? sender, EventArgs e) {
            if (_loading) return;
            _element.CurrentShapeType = ShapeTypeCombo.SelectedIndex == 1
                ? ShapeAnnotationElement.ShapeType.Ellipse
                : ShapeAnnotationElement.ShapeType.Rectangle;
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        private async void FillColorButton_Click(object? sender, EventArgs e) {
            var dlg = new ColorPickerDialog(Color.FromArgb(255, _element.FillColor.R, _element.FillColor.G, _element.FillColor.B), allowAlpha: false, title: "Fill Colour");
            if (await dlg.ShowModalAsync(this) != DialogResult.OK)
                return;
            _element.FillColor = Color.FromArgb(_element.FillColor.A, dlg.Color.R, dlg.Color.G, dlg.Color.B);
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
            UpdateFillButton();
        }

        private void UpdateFillButton() {
            ColorPickerDialog.StyleColorButton(FillColorButton, _element.FillColor);
            FillAlphaLabel.Text = string.Format(DisplayCulture.Format, "Opacity: {0}", _element.FillColor.A);
            bool wasLoading = _loading;
            _loading = true;
            FillAlphaTrack.Value = _element.FillColor.A;
            _loading = wasLoading;
        }

        private void FillAlphaTrack_Scroll(object? sender, EventArgs e) {
            if (_loading) return;
            int alpha = (int)Math.Round(FillAlphaTrack.Value);
            _element.FillColor = Color.FromArgb(alpha, _element.FillColor.R, _element.FillColor.G, _element.FillColor.B);
            FillAlphaLabel.Text = string.Format(DisplayCulture.Format, "Opacity: {0}", _element.FillColor.A);
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        private void NoFillCheckBox_CheckedChanged(object? sender, EventArgs e) {
            if (_loading) return;
            bool noFill = NoFillCheckBox.IsChecked == true;
            FillColorButton.IsEnabled = !noFill;
            FillAlphaTrack.IsEnabled = !noFill;
            _element.FillColor = Color.FromArgb(noFill ? 0 : 255, _element.FillColor.R, _element.FillColor.G, _element.FillColor.B);
            UpdateFillButton();
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        private async void BorderColorButton_Click(object? sender, EventArgs e) {
            var dlg = new ColorPickerDialog(_element.BorderColor, allowAlpha: true, title: "Border Colour");
            if (await dlg.ShowModalAsync(this) != DialogResult.OK)
                return;
            _element.BorderColor = dlg.Color;
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
            UpdateBorderButton();
        }

        private void UpdateBorderButton() => ColorPickerDialog.StyleColorButton(BorderColorButton, _element.BorderColor);

        private void BorderWidthInput_ValueChanged(object? sender, EventArgs e) {
            if (_loading) return;
            _element.BorderWidth = (int)(BorderWidthInput.Value ?? 0);
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        private void OKButton_Click(object? sender, EventArgs e) {
            _finished = true;
            ShapeAnnotationElement.SaveDefaults(_element);
            DialogResult = DialogResult.OK;
        }

        private void CancelButton_Click(object? sender, EventArgs e) {
            Revert();
            DialogResult = DialogResult.Cancel;
        }

        private void Revert() {
            if (_finished) return;
            _finished = true;
            _element.CurrentShapeType = _originalShapeType;
            _element.FillColor = _originalFillColor;
            _element.BorderColor = _originalBorderColor;
            _element.BorderWidth = _originalBorderWidth;
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        protected override void OnClosed(EventArgs e) {
            // closing via the window's X button counts as Cancel
            Revert();
            base.OnClosed(e);
        }
    }
}
