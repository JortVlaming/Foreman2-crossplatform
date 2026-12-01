using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using System;
using DPoint = System.Drawing.Point;
using DRectangle = System.Drawing.Rectangle;
using DSize = System.Drawing.Size;
using DColor = System.Drawing.Color;

namespace Foreman.WinForms {
    /// <summary>
    /// An Avalonia control that exposes a WinForms-like surface (integer Width/Height, Invalidate, OnPaint(Graphics),
    /// MouseDown/MouseUp/MouseMove/MouseWheel/KeyDown/KeyUp events) so legacy WinForms drawing code can be hosted.
    /// Painting happens on the UI thread into a Skia surface backed by a WriteableBitmap.
    /// </summary>
    public class GdiControl : Avalonia.Controls.Control {
        private WriteableBitmap? backBuffer;
        private bool paintQueued;

        public GdiControl() {
            Focusable = true;
            ClipToBounds = true;
        }

        public DColor BackColor { get; set; } = DColor.White;
        /// <summary>Graph/text coordinates are in 96-DPI logical units regardless of monitor scaling
        /// (Avalonia handles scaling), so this always reports 96. Saves from high-DPI Windows are rescaled on load.</summary>
        public int DeviceDpi => 96;
        public double RenderScaling => Avalonia.Controls.TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;

        public new int Width => (int)Bounds.Width;
        public new int Height => (int)Bounds.Height;
        public DSize ClientSize => new(Width, Height);
        public new DSize Size => ClientSize;
        public DRectangle ClientRectangle => new(0, 0, Width, Height);

        public new event MouseEventHandler? MouseDown;
        public new event MouseEventHandler? MouseUp;
        public event MouseEventHandler? MouseMove;
        public event MouseEventHandler? MouseWheel;
        public event MouseEventHandler? MouseDoubleClick;
        public new event KeyEventHandler? KeyDown;
        public new event KeyEventHandler? KeyUp;
        public new event EventHandler? LostFocus;
        public event EventHandler? Leave;
        public event EventHandler? Resize;

        /// <summary>Converts a point in this control's coordinates to main window ("screen") coordinates.</summary>
        public DPoint PointToScreen(DPoint p) {
            var root = this.GetVisualRoot() as Visual;
            if (root is null) return p;
            var t = this.TranslatePoint(new Avalonia.Point(p.X, p.Y), root) ?? new Avalonia.Point(p.X, p.Y);
            return new DPoint((int)t.X, (int)t.Y);
        }

        public DPoint PointToClient(DPoint p) {
            var root = this.GetVisualRoot() as Visual;
            if (root is null) return p;
            var t = root.TranslatePoint(new Avalonia.Point(p.X, p.Y), this) ?? new Avalonia.Point(p.X, p.Y);
            return new DPoint((int)t.X, (int)t.Y);
        }

        public void Invalidate() {
            if (!Dispatcher.UIThread.CheckAccess()) {
                Dispatcher.UIThread.Post(Invalidate);
                return;
            }
            if (paintQueued) return;
            paintQueued = true;
            InvalidateVisual();
        }
        public void Refresh() => Invalidate();

        protected virtual void OnPaint(PaintEventArgs e) { }

        /// <summary>Called for key presses before KeyDown (mirrors WinForms ProcessCmdKey). Return true if handled.</summary>
        protected virtual bool ProcessCmdKey(Keys keyData) => false;

        public override void Render(DrawingContext context) {
            paintQueued = false;
            double scale = RenderScaling;
            int pw = Math.Max(1, (int)Math.Ceiling(Bounds.Width * scale));
            int ph = Math.Max(1, (int)Math.Ceiling(Bounds.Height * scale));
            if (backBuffer is null || backBuffer.PixelSize.Width != pw || backBuffer.PixelSize.Height != ph) {
                backBuffer?.Dispose();
                backBuffer = new WriteableBitmap(new PixelSize(pw, ph), new Vector(96 * scale, 96 * scale), PixelFormat.Bgra8888, AlphaFormat.Premul);
            }
            using (var fb = backBuffer.Lock()) {
                var info = new SKImageInfo(pw, ph, SKColorType.Bgra8888, SKAlphaType.Premul);
                using var surface = SKSurface.Create(info, fb.Address, fb.RowBytes);
                if (surface is not null) {
                    var canvas = surface.Canvas;
                    canvas.Clear(BackColor.ToSk());
                    canvas.Scale((float)scale);
                    using var g = new Graphics(canvas);
                    try {
                        OnPaint(new PaintEventArgs(g, ClientRectangle));
                    } catch (Exception ex) {
                        DataCaching.ErrorLogging.LogException(ex, "GdiControl paint failed");
                    }
                    canvas.Flush();
                }
            }
            context.DrawImage(backBuffer, new Rect(0, 0, Bounds.Width, Bounds.Height));
        }

        protected override void OnSizeChanged(Avalonia.Controls.SizeChangedEventArgs e) {
            base.OnSizeChanged(e);
            Resize?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        private static MouseButtons MapButton(PointerUpdateKind kind) => kind switch {
            PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.LeftButtonReleased => MouseButtons.Left,
            PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => MouseButtons.Right,
            PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => MouseButtons.Middle,
            PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton1Released => MouseButtons.XButton1,
            PointerUpdateKind.XButton2Pressed or PointerUpdateKind.XButton2Released => MouseButtons.XButton2,
            _ => MouseButtons.None,
        };

        private static MouseButtons HeldButtons(PointerPointProperties p) {
            MouseButtons b = MouseButtons.None;
            if (p.IsLeftButtonPressed) b |= MouseButtons.Left;
            if (p.IsRightButtonPressed) b |= MouseButtons.Right;
            if (p.IsMiddleButtonPressed) b |= MouseButtons.Middle;
            return b;
        }

        private void TrackPointer(PointerEventArgs e) {
            InputState.Update(e.KeyModifiers);
            if (this.GetVisualRoot() is Visual root) {
                var rp = e.GetPosition(root);
                InputState.MousePosition = new DPoint((int)rp.X, (int)rp.Y);
            }
            InputState.MouseButtons = HeldButtons(e.GetCurrentPoint(this).Properties);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e) {
            base.OnPointerPressed(e);
            TrackPointer(e);
            Focus();
            var pt = e.GetCurrentPoint(this);
            var button = MapButton(pt.Properties.PointerUpdateKind);
            e.Pointer.Capture(this);
            var args = new MouseEventArgs(button, e.ClickCount, (int)pt.Position.X, (int)pt.Position.Y, 0);
            MouseDown?.Invoke(this, args);
            if (e.ClickCount == 2)
                MouseDoubleClick?.Invoke(this, args);
            e.Handled = true;
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e) {
            base.OnPointerReleased(e);
            TrackPointer(e);
            var pt = e.GetCurrentPoint(this);
            var button = MapButton(pt.Properties.PointerUpdateKind);
            if (HeldButtons(pt.Properties) == MouseButtons.None)
                e.Pointer.Capture(null);
            MouseUp?.Invoke(this, new MouseEventArgs(button, 1, (int)pt.Position.X, (int)pt.Position.Y, 0));
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs e) {
            base.OnPointerMoved(e);
            TrackPointer(e);
            var pt = e.GetCurrentPoint(this);
            MouseMove?.Invoke(this, new MouseEventArgs(HeldButtons(pt.Properties), 0, (int)pt.Position.X, (int)pt.Position.Y, 0));
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e) {
            base.OnPointerWheelChanged(e);
            TrackPointer(e);
            var pt = e.GetCurrentPoint(this);
            MouseWheel?.Invoke(this, new MouseEventArgs(MouseButtons.None, 0, (int)pt.Position.X, (int)pt.Position.Y, (int)Math.Round(e.Delta.Y * 120)));
            e.Handled = true;
        }

        protected override void OnPointerExited(PointerEventArgs e) {
            base.OnPointerExited(e);
            Leave?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnKeyDown(Avalonia.Input.KeyEventArgs e) {
            InputState.Update(e.KeyModifiers);
            Keys data = InputState.ToKeyData(e.Key, e.KeyModifiers);
            if (ProcessCmdKey(data)) { e.Handled = true; return; }
            var args = new KeyEventArgs(data);
            KeyDown?.Invoke(this, args);
            e.Handled = args.Handled || args.SuppressKeyPress;
            if (!e.Handled) base.OnKeyDown(e);
        }

        protected override void OnKeyUp(Avalonia.Input.KeyEventArgs e) {
            InputState.Update(e.KeyModifiers);
            var args = new KeyEventArgs(InputState.ToKeyData(e.Key, e.KeyModifiers));
            KeyUp?.Invoke(this, args);
            e.Handled = args.Handled;
            if (!e.Handled) base.OnKeyUp(e);
        }

        protected override void OnLostFocus(Avalonia.Interactivity.RoutedEventArgs e) {
            base.OnLostFocus(e);
            LostFocus?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
            base.OnDetachedFromVisualTree(e);
            backBuffer?.Dispose();
            backBuffer = null;
        }
    }
}

namespace Foreman.WinForms {
    public static class GdiControlExtensions {
        public static System.Threading.Tasks.Task InvokeOnUiThreadAsync(this Avalonia.Controls.Control control, Action action) {
            if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) {
                action();
                return System.Threading.Tasks.Task.CompletedTask;
            }
            return Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(action).GetTask();
        }
    }
}
