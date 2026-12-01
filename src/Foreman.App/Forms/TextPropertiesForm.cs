using Avalonia.Controls;
using Foreman.DataCaching;
using Foreman.ProductionGraphView.Annotations;
using Foreman.ProductionGraphView.Elements;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using System.Linq;
using Color = System.Drawing.Color;
using GdiFontStyle = Foreman.WinForms.FontStyle;

namespace Foreman {
    public partial class TextPropertiesForm : ModalWindow {
        private readonly TextAnnotationElement _element;
        private readonly ProductionGraphViewer _graphViewer;

        private readonly string _originalText;
        private readonly Font _originalFont;
        private readonly Color _originalTextColor;
        private readonly Color _originalBackColor;
        private readonly StringAlignment _originalTextAlign;
        private readonly int _originalWidth, _originalHeight;

        private bool _loading = true;
        private bool _finished;

        public TextPropertiesForm(TextAnnotationElement element) {
            InitializeComponent();
            _element = element;
            _graphViewer = element.GraphViewer;

            _originalText = element.Text;
            _originalFont = new Font(element.TextFont, element.TextFont.Style);
            _originalTextColor = element.TextColor;
            _originalBackColor = element.BackColor;
            _originalTextAlign = element.TextAlign;
            _originalWidth = element.Width;
            _originalHeight = element.Height;

            TextInput.Text = element.Text;

            // Font controls (replace the WinForms FontDialog): family list from the system fonts,
            // plus the element's current family if it isn't installed (e.g. "Segoe UI" -> mapped to sans-serif by the compat Font).
            var families = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                foreach (var f in Avalonia.Media.FontManager.Current.SystemFonts)
                    families.Add(f.Name);
            } catch (Exception e) {
                ErrorLogging.LogLine("Could not enumerate system fonts: " + e.Message);
            }
            List<string> familyList = [.. families];
            string current = element.TextFont.FontFamily.Name;
            if (!familyList.Contains(current, StringComparer.OrdinalIgnoreCase))
                familyList.Insert(0, current);
            FontFamilyCombo.ItemsSource = familyList;
            FontFamilyCombo.SelectedItem = familyList.First(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase));

            FontSizeInput.Minimum = (decimal)TextAnnotationLayout.MinFontSizePt;
            FontSizeInput.Maximum = (decimal)TextAnnotationLayout.MaxFontSizePt;
            FontSizeInput.Value = (decimal)Math.Clamp(element.TextFont.SizeInPoints, TextAnnotationLayout.MinFontSizePt, TextAnnotationLayout.MaxFontSizePt);
            BoldCheckBox.IsChecked = element.TextFont.Bold;
            ItalicCheckBox.IsChecked = element.TextFont.Italic;

            UpdateFontLabel();
            UpdateAlignRadios();
            UpdateTextColorButton();
            UpdateBackColorButton();

            TransparentCheckBox.IsChecked = element.BackColor.A == 0;
            BackColorButton.IsEnabled = TransparentCheckBox.IsChecked != true;
            _loading = false;

            Opened += (_, _) => { TextInput.Focus(); TextInput.SelectAll(); };
        }

        private void TextInput_TextChanged(object? sender, EventArgs e) {
            if (_loading) return;
            _element.Text = TextInput.Text ?? string.Empty;
            _element.FitBoxToTextAtCenter();
            _graphViewer.Invalidate();
        }

        private void FontControls_Changed() {
            if (_loading) return;
            string family = FontFamilyCombo.SelectedItem as string ?? _element.TextFont.FontFamily.Name;
            float size = (float)(FontSizeInput.Value ?? (decimal)_element.TextFont.SizeInPoints);
            GdiFontStyle style = _element.TextFont.Style & ~(GdiFontStyle.Bold | GdiFontStyle.Italic);
            if (BoldCheckBox.IsChecked == true) style |= GdiFontStyle.Bold;
            if (ItalicCheckBox.IsChecked == true) style |= GdiFontStyle.Italic;

            _element.TextFont?.Dispose();
            _element.TextFont = new Font(family, size, style, GraphicsUnit.Point);
            _element.RebuildGdiObjects();
            _element.FitBoxToTextAtCenter();
            _graphViewer.Invalidate();
            UpdateFontLabel();
        }

        private void UpdateAlignRadios() {
            bool wasLoading = _loading;
            _loading = true;
            AlignLeftRadio.IsChecked = _element.TextAlign == StringAlignment.Near;
            AlignCenterRadio.IsChecked = _element.TextAlign == StringAlignment.Center;
            AlignRightRadio.IsChecked = _element.TextAlign == StringAlignment.Far;
            _loading = wasLoading;
        }

        private void AlignRadio_CheckedChanged(object? sender, EventArgs e) {
            if (_loading) return;
            if (AlignLeftRadio.IsChecked == true)
                _element.TextAlign = StringAlignment.Near;
            else if (AlignCenterRadio.IsChecked == true)
                _element.TextAlign = StringAlignment.Center;
            else if (AlignRightRadio.IsChecked == true)
                _element.TextAlign = StringAlignment.Far;
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        private void UpdateFontLabel() {
            Font font = _element.TextFont;
            FontPreviewLabel.Text = string.Format(DisplayCulture.Format, "{0}, {1}pt{2}{3}",
                font.FontFamily.Name,
                (int)font.SizeInPoints,
                font.Bold ? " Bold" : "",
                font.Italic ? " Italic" : "");
        }

        private async void TextColorButton_Click(object? sender, EventArgs e) {
            var dlg = new ColorPickerDialog(_element.TextColor, allowAlpha: true, title: "Text Colour");
            if (await dlg.ShowModalAsync(this) != DialogResult.OK)
                return;
            _element.TextColor = dlg.Color;
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
            UpdateTextColorButton();
        }

        private void UpdateTextColorButton() => ColorPickerDialog.StyleColorButton(TextColorButton, _element.TextColor);

        private async void BackColorButton_Click(object? sender, EventArgs e) {
            var dlg = new ColorPickerDialog(Color.FromArgb(255, _element.BackColor.R, _element.BackColor.G, _element.BackColor.B), allowAlpha: false, title: "Background Colour");
            if (await dlg.ShowModalAsync(this) != DialogResult.OK)
                return;
            _element.BackColor = dlg.Color;
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
            UpdateBackColorButton();
        }

        private void UpdateBackColorButton() => ColorPickerDialog.StyleColorButton(BackColorButton, _element.BackColor);

        private void TransparentCheckBox_CheckedChanged(object? sender, EventArgs e) {
            if (_loading) return;
            bool transparent = TransparentCheckBox.IsChecked == true;
            BackColorButton.IsEnabled = !transparent;
            _element.BackColor = transparent
                ? Color.Transparent
                : Color.FromArgb(255, _element.BackColor.R, _element.BackColor.G, _element.BackColor.B);
            _element.RebuildGdiObjects();
            _graphViewer.Invalidate();
        }

        private void OKButton_Click(object? sender, EventArgs e) {
            _finished = true;
            TextAnnotationElement.SaveDefaults(_element);
            _originalFont.Dispose();
            DialogResult = DialogResult.OK;
        }

        private void CancelButton_Click(object? sender, EventArgs e) {
            Revert();
            DialogResult = DialogResult.Cancel;
        }

        private void Revert() {
            if (_finished) return;
            _finished = true;
            _element.Text = _originalText;
            _element.TextFont?.Dispose();
            _element.TextFont = _originalFont;
            _element.TextColor = _originalTextColor;
            _element.BackColor = _originalBackColor;
            _element.TextAlign = _originalTextAlign;
            _element.RebuildGdiObjects();
            _element.Width = _originalWidth;
            _element.Height = _originalHeight;
            _graphViewer.Invalidate();
        }

        protected override void OnClosed(EventArgs e) {
            // closing via the window's X button counts as Cancel (restore the original look)
            Revert();
            base.OnClosed(e);
        }
    }
}
