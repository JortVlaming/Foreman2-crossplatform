using System;

namespace Foreman.Controls {
    /// <summary>
    /// Design metrics for the item/recipe chooser, in Avalonia logical pixels (Avalonia applies DPI scaling itself,
    /// so unlike the WinForms original no manual DPI scaling is needed).
    /// </summary>
    internal static class ChooserLayout {
        public const int DesignCellPixels = 40;
        public const int DesignMinCellPixels = 24;
        public const int DesignGroupIconPixels = 64;
        public const int DesignMinGroupIconPixels = 32;
        public const int DesignItemIconPixels = 40;
        public const int DesignFilterTextWidth = 140;
        public const int DesignQualityComboWidth = 160;
        public const int DesignFooterButtonHeightPixels = 32;
        public const int DesignMaxVisibleRows = 8;
        public const int DesignMinVisibleRows = 3;
        public const int ScrollbarWidth = 14;

        /// <summary>Group icon size that keeps the group tabs proportional to the icon cells (as in the original).</summary>
        public static int GroupIconSizeForCell(int cellSize) {
            int fromCell = (int)Math.Round(cellSize * (DesignGroupIconPixels / (float)DesignCellPixels));
            return Math.Min(DesignGroupIconPixels, Math.Max(DesignMinGroupIconPixels, fromCell));
        }
    }
}
