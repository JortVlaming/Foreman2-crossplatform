using Foreman.WinForms;

namespace Foreman.ProductionGraphView.Annotations {
    internal static class AnnotationSelectionModifiers {
        public static bool IsRemoveFromSelection =>
            (InputState.ModifierKeys & Keys.Alt) != 0;

        public static bool IsAddToSelection =>
            (InputState.ModifierKeys & Keys.Control) != 0;

        public static bool IsReplaceSelection =>
            !IsRemoveFromSelection && !IsAddToSelection;
    }
}
