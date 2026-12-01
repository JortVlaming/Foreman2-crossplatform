using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System;
using System.Collections.Generic;
using DColor = System.Drawing.Color;
using DPoint = System.Drawing.Point;
using DRectangle = System.Drawing.Rectangle;

namespace Foreman.Controls {
    /// <summary>One cell entry of the chooser grid: the item/recipe and its background (status) colour.</summary>
    public readonly record struct ChooserCell(IDataObjectBase Object, DColor BackColor);

    /// <summary>
    /// 10-column icon grid with a vertical scrollbar (port of the WinForms ChooserIconGrid). Instead of 80 buttons, a single
    /// custom-drawn surface paints the visible rows and hit-tests, which keeps it fast for presets with hundreds of recipes.
    /// </summary>
    public sealed class ChooserIconGrid : Grid {
        public const int ColumnCount = 10;

        private readonly IconSurface surface;
        private readonly ScrollBar scrollBar;
        private IReadOnlyList<ChooserCell?[]> rows = [];
        private bool updatingScroll;

        /// <summary>Raised on mouse-up over a filled cell.</summary>
        public event Action<ChooserCell, MouseButtons>? CellClicked;
        /// <summary>Raised after the mouse rested on a filled cell; rect is in grid-surface coordinates.</summary>
        public event Action<ChooserCell, Rect>? CellHover;
        /// <summary>Raised when the hover ends (mouse moved to another cell, left, scrolled or clicked).</summary>
        public event Action? HoverEnded;

        public ChooserIconGrid() {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto");
            surface = new IconSurface(this) { Focusable = false };
            scrollBar = new ScrollBar {
                Orientation = Orientation.Vertical,
                AllowAutoHide = false,
                Width = ChooserLayout.ScrollbarWidth,
                Minimum = 0,
                SmallChange = 1,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            scrollBar.ValueChanged += (s, e) => {
                if (updatingScroll) return;
                int row = (int)Math.Round(scrollBar.Value);
                if (row != TopRow) {
                    TopRow = row;
                    HoverEnded?.Invoke();
                    surface.Invalidate();
                }
            };
            Grid.SetColumn(surface, 0);
            Grid.SetColumn(scrollBar, 1);
            Children.Add(surface);
            Children.Add(scrollBar);
            ApplyLayout(ChooserLayout.DesignCellPixels, ChooserLayout.DesignMaxVisibleRows);
        }

        public int CellSize { get; private set; }
        public int VisibleRowCount { get; private set; }
        public int TopRow { get; private set; }
        public int RowCount => rows.Count;
        public int OuterWidth => CellSize * ColumnCount + ChooserLayout.ScrollbarWidth;

        public void ApplyLayout(int cellSize, int visibleRows) {
            CellSize = Math.Max(8, cellSize);
            VisibleRowCount = Math.Max(1, visibleRows);
            ((Layoutable)surface).Width = CellSize * ColumnCount;
            ((Layoutable)surface).Height = CellSize * VisibleRowCount;
            UpdateScrollBar();
            surface.Invalidate();
        }

        /// <summary>Replace the displayed rows (each row has <see cref="ColumnCount"/> slots, nulls are empty cells).</summary>
        public void SetRows(IReadOnlyList<ChooserCell?[]> newRows, int startRow = 0) {
            rows = newRows;
            TopRow = Math.Max(0, Math.Min(startRow, MaxTopRow));
            HoverEnded?.Invoke();
            UpdateScrollBar();
            surface.Invalidate();
        }

        /// <summary>First filled cell in display order (used for Enter-to-pick).</summary>
        public ChooserCell? FirstCell {
            get {
                foreach (var row in rows)
                    foreach (var cell in row)
                        if (cell is not null) return cell;
                return null;
            }
        }

        private int MaxTopRow => Math.Max(0, rows.Count - VisibleRowCount);

        private void UpdateScrollBar() {
            updatingScroll = true;
            try {
                TopRow = Math.Max(0, Math.Min(TopRow, MaxTopRow));
                scrollBar.Maximum = MaxTopRow;
                scrollBar.ViewportSize = VisibleRowCount;
                scrollBar.LargeChange = VisibleRowCount;
                scrollBar.Value = TopRow;
                scrollBar.IsEnabled = MaxTopRow > 0;
            } finally {
                updatingScroll = false;
            }
        }

        public void ScrollBy(int delta) {
            int row = Math.Max(0, Math.Min(TopRow + delta, MaxTopRow));
            if (row == TopRow) return;
            TopRow = row;
            UpdateScrollBar();
            HoverEnded?.Invoke();
            surface.Invalidate();
        }

        /// <summary>Visual hosting the cells, for translating tooltip anchors.</summary>
        public Visual Surface => surface;

        /// <summary>Debug/verification helper: raise a hover on the given visible cell.</summary>
        internal void SimulateHover(int visibleRow, int column) {
            int r = TopRow + visibleRow;
            if (r < rows.Count && rows[r][column] is ChooserCell cell)
                CellHover?.Invoke(cell, new Rect(column * CellSize, visibleRow * CellSize, CellSize, CellSize));
        }

        private ChooserCell? CellAt(DPoint p, out Rect cellRect) {
            cellRect = default;
            if (p.X < 0 || p.Y < 0) return null;
            int column = p.X / CellSize;
            int vrow = p.Y / CellSize;
            if (column >= ColumnCount || vrow >= VisibleRowCount) return null;
            int r = TopRow + vrow;
            if (r >= rows.Count) return null;
            cellRect = new Rect(column * CellSize, vrow * CellSize, CellSize, CellSize);
            return rows[r][column];
        }

        private sealed class IconSurface : GdiControl {
            private static readonly DColor GridBack = DColor.DimGray;
            private static readonly Pen EmptyBorderPen = new(DColor.Gray, 1);
            private static readonly SolidBrush HoverBrush = new(DColor.FromArgb(70, 255, 255, 255));
            private static readonly Pen HoverPen = new(DColor.FromArgb(255, 230, 160, 90), 2);

            private readonly ChooserIconGrid owner;
            private readonly Foreman.WinForms.Timer hoverTimer = new() { Interval = 350 };
            private DPoint hoverPoint = new(-1, -1);
            private (int row, int column)? hoverCell;
            private bool hoverRaised;

            public IconSurface(ChooserIconGrid owner) {
                this.owner = owner;
                BackColor = GridBack;
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
                hoverTimer.Tick += (s, e) => {
                    hoverTimer.Stop();
                    if (owner.CellAt(hoverPoint, out Rect rect) is ChooserCell cell) {
                        hoverRaised = true;
                        owner.CellHover?.Invoke(cell, rect);
                    }
                };
                MouseMove += OnMouseMoveInternal;
                MouseUp += OnMouseUpInternal;
                MouseWheel += (s, e) => {
                    if (e.Delta != 0)
                        owner.ScrollBy(e.Delta < 0 ? 1 : -1);
                };
                Leave += (s, e) => {
                    hoverCell = null;
                    EndHover();
                    Invalidate();
                };
            }

            private void EndHover() {
                hoverTimer.Stop();
                if (hoverRaised) {
                    hoverRaised = false;
                    owner.HoverEnded?.Invoke();
                }
            }

            private void OnMouseMoveInternal(object? sender, MouseEventArgs e) {
                hoverPoint = e.Location;
                (int, int)? cellKey = null;
                if (owner.CellAt(e.Location, out _) is not null)
                    cellKey = (owner.TopRow + e.Y / owner.CellSize, e.X / owner.CellSize);
                if (cellKey != hoverCell) {
                    hoverCell = cellKey;
                    EndHover();
                    if (cellKey is not null)
                        hoverTimer.Start();
                    Invalidate();
                }
            }

            private void OnMouseUpInternal(object? sender, MouseEventArgs e) {
                EndHover();
                if (owner.CellAt(e.Location, out _) is ChooserCell cell)
                    owner.CellClicked?.Invoke(cell, e.Button);
            }

            protected override void OnPaint(PaintEventArgs e) {
                Graphics g = e.Graphics;
                int cs = owner.CellSize;
                int inset = Math.Max(1, cs / 20);
                for (int vr = 0; vr < owner.VisibleRowCount; vr++) {
                    int r = owner.TopRow + vr;
                    for (int c = 0; c < ColumnCount; c++) {
                        var rect = new DRectangle(c * cs, vr * cs, cs, cs);
                        ChooserCell? cell = r < owner.rows.Count ? owner.rows[r][c] : null;
                        if (cell is ChooserCell filled) {
                            using (var bg = new SolidBrush(filled.BackColor))
                                g.FillRectangle(bg, rect);
                            g.DrawImage(filled.Object.Icon, rect.X + inset, rect.Y + inset, cs - 2 * inset, cs - 2 * inset);
                            if (hoverCell == (r, c)) {
                                g.FillRectangle(HoverBrush, rect);
                                g.DrawRectangle(HoverPen, rect.X + 1, rect.Y + 1, cs - 2, cs - 2);
                            }
                        } else {
                            g.DrawRectangle(EmptyBorderPen, rect.X + 0.5f, rect.Y + 0.5f, cs - 1, cs - 1);
                        }
                    }
                }
            }

            protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
                base.OnDetachedFromVisualTree(e);
                hoverTimer.Stop();
            }
        }
    }
}
