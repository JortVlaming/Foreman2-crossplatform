using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System;
using DPoint = System.Drawing.Point;
using DRectangle = System.Drawing.Rectangle;
using DSize = System.Drawing.Size;

namespace Foreman.Controls {
    /// <summary>
    /// Base class for panels that float above the graph viewer (choosers, node edit panels, recipe info).
    /// Positioned in viewer-client coordinates on the viewer's overlay canvas.
    /// </summary>
    public class FloatingPanel : UserControl, IDisposable {
        private bool disposed;

        public FloatingPanel() {
            Background = new SolidColorBrush(Color.FromRgb(65, 65, 65));
            Foreground = Brushes.White;
            Focusable = true;
        }

        public event EventHandler? Disposed;
        public bool IsDisposed => disposed;

        public DPoint Location {
            get {
                double l = Canvas.GetLeft(this), t = Canvas.GetTop(this);
                return new DPoint(double.IsNaN(l) ? 0 : (int)l, double.IsNaN(t) ? 0 : (int)t);
            }
            set { Canvas.SetLeft(this, value.X); Canvas.SetTop(this, value.Y); }
        }

        /// <summary>Panel size in pixels (measures the panel if it has not been laid out yet).</summary>
        public DSize PanelSize {
            get {
                if (Bounds.Width > 0 && Bounds.Height > 0)
                    return new DSize((int)Math.Ceiling(Bounds.Width), (int)Math.Ceiling(Bounds.Height));
                Measure(Size.Infinity);
                return new DSize((int)Math.Ceiling(DesiredSize.Width), (int)Math.Ceiling(DesiredSize.Height));
            }
        }

        public DRectangle PanelBounds => new(Location, PanelSize);

        public void Dispose() {
            if (disposed) return;
            disposed = true;
            OnDisposing();
            if (Parent is Panel p) p.Children.Remove(this);
            Disposed?.Invoke(this, EventArgs.Empty);
            GC.SuppressFinalize(this);
        }

        protected virtual void OnDisposing() { }
    }
}
