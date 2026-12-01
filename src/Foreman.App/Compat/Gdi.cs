using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Drawing;

// GDI+-compatible drawing API implemented on top of SkiaSharp, so the original Foreman
// drawing code (graph elements, tooltips, grid, etc.) can be ported with minimal changes.
namespace Foreman.WinForms {
    public enum StringAlignment { Near, Center, Far }
    [Flags] public enum StringFormatFlags { None = 0, NoWrap = 0x1000, LineLimit = 0x2000, NoClip = 0x4000 }
    public enum StringTrimming { None, Character, Word, EllipsisCharacter, EllipsisWord, EllipsisPath }
    [Flags] public enum FontStyle { Regular = 0, Bold = 1, Italic = 2, Underline = 4, Strikeout = 8 }
    public enum GraphicsUnit { World, Display, Pixel, Point, Inch, Document, Millimeter }
    public enum DashStyle { Solid, Dash, Dot, DashDot, DashDotDot, Custom }
    public enum LineCap { Flat, Square, Round, Triangle, NoAnchor, SquareAnchor, RoundAnchor, DiamondAnchor, ArrowAnchor, Custom }
    public enum LineJoin { Miter, Bevel, Round, MiterClipped }
    public enum SmoothingMode { Invalid = -1, Default, HighSpeed, HighQuality, None, AntiAlias }
    public enum InterpolationMode { Default, Low, High, Bilinear, Bicubic, NearestNeighbor, HighQualityBilinear, HighQualityBicubic }
    public enum TextRenderingHint { SystemDefault, SingleBitPerPixelGridFit, SingleBitPerPixel, AntiAliasGridFit, AntiAlias, ClearTypeGridFit }
    public enum ContentAlignment { TopLeft = 1, TopCenter = 2, TopRight = 4, MiddleLeft = 16, MiddleCenter = 32, MiddleRight = 64, BottomLeft = 256, BottomCenter = 512, BottomRight = 1024 }

    internal static class SkConv {
        public static SKColor ToSk(this Color c) => new(c.R, c.G, c.B, c.A);
        public static SKRect ToSk(this Rectangle r) => SKRect.Create(r.X, r.Y, r.Width, r.Height);
        public static SKRect ToSk(this RectangleF r) => SKRect.Create(r.X, r.Y, r.Width, r.Height);
        public static SKPoint ToSk(this Point p) => new(p.X, p.Y);
        public static SKPoint ToSk(this PointF p) => new(p.X, p.Y);
    }

    public sealed class FontFamily {
        public string Name { get; }
        public FontFamily(string name) { Name = name; }
        public static FontFamily GenericSansSerif { get; } = new("sans-serif");
        public static FontFamily GenericSerif { get; } = new("serif");
        public static FontFamily GenericMonospace { get; } = new("monospace");
        public override string ToString() => Name;
    }

    public sealed class Font : IDisposable {
        private static readonly Dictionary<(string, FontStyle), SKTypeface> typefaceCache = [];

        public FontFamily FontFamily { get; }
        public float Size { get; }
        public FontStyle Style { get; }
        public GraphicsUnit Unit { get; }
        public string Name => FontFamily.Name;
        public bool Bold => Style.HasFlag(FontStyle.Bold);
        public bool Italic => Style.HasFlag(FontStyle.Italic);

        /// <summary>Em size in pixels (GDI points are converted at 96 DPI).</summary>
        public float PixelSize => Unit switch {
            GraphicsUnit.Pixel or GraphicsUnit.World or GraphicsUnit.Display => Size,
            GraphicsUnit.Inch => Size * 96f,
            GraphicsUnit.Millimeter => Size * 96f / 25.4f,
            _ => Size * 96f / 72f,
        };

        public int Height => (int)Math.Ceiling(CreatePaint(SKColors.Black).FontSpacing);
        public float SizeInPoints => Unit == GraphicsUnit.Point ? Size : PixelSize * 72f / 96f;
        public float GetHeight() => CreatePaint(SKColors.Black).FontSpacing;

        public Font(FontFamily family, float emSize, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point) {
            FontFamily = family; Size = emSize; Style = style; Unit = unit;
        }
        public Font(string familyName, float emSize, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point)
            : this(new FontFamily(familyName), emSize, style, unit) { }
        public Font(Font prototype, FontStyle newStyle) : this(prototype.FontFamily, prototype.Size, newStyle, prototype.Unit) { }

        internal SKTypeface Typeface {
            get {
                lock (typefaceCache) {
                    if (typefaceCache.TryGetValue((FontFamily.Name, Style), out var tf))
                        return tf;
                    var skStyle = new SKFontStyle(
                        Style.HasFlag(FontStyle.Bold) ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
                        SKFontStyleWidth.Normal,
                        Style.HasFlag(FontStyle.Italic) ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
                    string family = MapFamily(FontFamily.Name);
                    tf = SKTypeface.FromFamilyName(family, skStyle) ?? SKTypeface.FromFamilyName("sans-serif", skStyle) ?? SKTypeface.Default;
                    typefaceCache[(FontFamily.Name, Style)] = tf;
                    return tf;
                }
            }
        }

        private static string MapFamily(string name) => name switch {
            "Microsoft Sans Serif" or "Segoe UI" or "Arial" or "Tahoma" or "Verdana" => "sans-serif",
            "Consolas" or "Courier New" => "monospace",
            _ => name,
        };

        internal SKPaint CreatePaint(SKColor color) => new() {
            Typeface = Typeface,
            TextSize = PixelSize,
            IsAntialias = true,
            Color = color,
            SubpixelText = true,
            LcdRenderText = false,
        };

        public void Dispose() { }
    }

    public sealed class StringFormat : IDisposable {
        public StringAlignment Alignment { get; set; } = StringAlignment.Near;
        public StringAlignment LineAlignment { get; set; } = StringAlignment.Near;
        public StringFormatFlags FormatFlags { get; set; }
        public StringTrimming Trimming { get; set; } = StringTrimming.Character;
        public StringFormat() { }
        public StringFormat(StringFormatFlags flags) { FormatFlags = flags; }
        public static StringFormat GenericDefault => new();
        public static StringFormat GenericTypographic => new() { Trimming = StringTrimming.None };
        public void Dispose() { }
    }

    public abstract class Brush : IDisposable {
        internal abstract void Apply(SKPaint paint);
        public virtual void Dispose() { }
    }

    public sealed class SolidBrush : Brush {
        public Color Color { get; set; }
        public SolidBrush(Color color) { Color = color; }
        internal override void Apply(SKPaint paint) => paint.Color = Color.ToSk();
    }

    public static class Brushes {
        public static Brush Black { get; } = new SolidBrush(Color.Black);
        public static Brush White { get; } = new SolidBrush(Color.White);
        public static Brush Gray { get; } = new SolidBrush(Color.Gray);
        public static Brush DarkGray { get; } = new SolidBrush(Color.DarkGray);
        public static Brush LightGray { get; } = new SolidBrush(Color.LightGray);
        public static Brush DimGray { get; } = new SolidBrush(Color.DimGray);
        public static Brush Red { get; } = new SolidBrush(Color.Red);
        public static Brush DarkRed { get; } = new SolidBrush(Color.DarkRed);
        public static Brush Green { get; } = new SolidBrush(Color.Green);
        public static Brush DarkGreen { get; } = new SolidBrush(Color.DarkGreen);
        public static Brush Blue { get; } = new SolidBrush(Color.Blue);
        public static Brush DarkBlue { get; } = new SolidBrush(Color.DarkBlue);
        public static Brush Gold { get; } = new SolidBrush(Color.Gold);
        public static Brush Goldenrod { get; } = new SolidBrush(Color.Goldenrod);
        public static Brush DarkGoldenrod { get; } = new SolidBrush(Color.DarkGoldenrod);
        public static Brush Orange { get; } = new SolidBrush(Color.Orange);
        public static Brush DarkOrange { get; } = new SolidBrush(Color.DarkOrange);
        public static Brush Crimson { get; } = new SolidBrush(Color.Crimson);
        public static Brush Coral { get; } = new SolidBrush(Color.Coral);
        public static Brush Yellow { get; } = new SolidBrush(Color.Yellow);
        public static Brush Transparent { get; } = new SolidBrush(Color.Transparent);
    }

    public sealed class Pen : IDisposable {
        public Color Color { get; set; }
        public float Width { get; set; }
        public DashStyle DashStyle { get; set; } = DashStyle.Solid;
        public float[]? DashPattern { get; set; }
        public LineCap StartCap { get; set; } = LineCap.Flat;
        public LineCap EndCap { get; set; } = LineCap.Flat;
        public LineJoin LineJoin { get; set; } = LineJoin.Miter;
        public Brush Brush => new SolidBrush(Color);
        public CustomLineCap? CustomEndCap { get; set; }
        public CustomLineCap? CustomStartCap { get; set; }

        public Pen(Color color, float width = 1) { Color = color; Width = width; }
        public Pen(Brush brush, float width = 1) { Color = brush is SolidBrush sb ? sb.Color : Color.Black; Width = width; }

        public void SetLineCap(LineCap startCap, LineCap endCap, DashCap dashCap) { StartCap = startCap; EndCap = endCap; }

        internal SKPaint CreatePaint() {
            var paint = new SKPaint {
                Color = Color.ToSk(),
                StrokeWidth = Width,
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeCap = (StartCap == LineCap.Round || EndCap == LineCap.Round) ? SKStrokeCap.Round
                    : (StartCap == LineCap.Square || EndCap == LineCap.Square) ? SKStrokeCap.Square : SKStrokeCap.Butt,
                StrokeJoin = LineJoin switch { LineJoin.Round => SKStrokeJoin.Round, LineJoin.Bevel => SKStrokeJoin.Bevel, _ => SKStrokeJoin.Miter },
            };
            float w = Math.Max(Width, 1);
            float[]? intervals = DashStyle switch {
                DashStyle.Dash => [3 * w, w],
                DashStyle.Dot => [w, w],
                DashStyle.DashDot => [3 * w, w, w, w],
                DashStyle.DashDotDot => [3 * w, w, w, w, w, w],
                DashStyle.Custom when DashPattern is { Length: >= 2 } => Array.ConvertAll(DashPattern, d => d * w),
                _ => null,
            };
            if (intervals is not null)
                paint.PathEffect = SKPathEffect.CreateDash(intervals, 0);
            return paint;
        }

        public Pen Clone() => (Pen)MemberwiseClone();
        public void Dispose() { }
    }

    public enum DashCap { Flat, Round, Triangle }

    public class CustomLineCap { }
    /// <summary>Arrow cap; width/height are multiples of the pen width (as in GDI+).</summary>
    public sealed class AdjustableArrowCap(float width, float height, bool isFilled = true) : CustomLineCap {
        public float Width { get; set; } = width;
        public float Height { get; set; } = height;
        public bool Filled { get; set; } = isFilled;
    }

    public static class Pens {
        public static Pen Black { get; } = new(Color.Black);
        public static Pen White { get; } = new(Color.White);
        public static Pen Gray { get; } = new(Color.Gray);
        public static Pen DarkGray { get; } = new(Color.DarkGray);
        public static Pen LightGray { get; } = new(Color.LightGray);
        public static Pen Red { get; } = new(Color.Red);
        public static Pen DarkRed { get; } = new(Color.DarkRed);
        public static Pen Blue { get; } = new(Color.Blue);
        public static Pen Green { get; } = new(Color.Green);
    }

    public sealed class GraphicsPath : IDisposable {
        internal SKPath Path { get; } = new();
        private bool figureOpen;

        private void LineOrMove(float x, float y) {
            if (!figureOpen) { Path.MoveTo(x, y); figureOpen = true; } else Path.LineTo(x, y);
        }
        public void AddLine(float x1, float y1, float x2, float y2) { LineOrMove(x1, y1); Path.LineTo(x2, y2); }
        public void AddLine(int x1, int y1, int x2, int y2) => AddLine((float)x1, y1, x2, y2);
        public void AddLine(Point a, Point b) => AddLine(a.X, a.Y, b.X, b.Y);
        public void AddLine(PointF a, PointF b) => AddLine(a.X, a.Y, b.X, b.Y);
        public void AddLines(Point[] pts) { foreach (var p in pts) LineOrMove(p.X, p.Y); }
        public void AddLines(PointF[] pts) { foreach (var p in pts) LineOrMove(p.X, p.Y); }
        public void AddPolygon(Point[] pts) { StartFigure(); AddLines(pts); CloseFigure(); }
        public void AddPolygon(PointF[] pts) { StartFigure(); AddLines(pts); CloseFigure(); }
        public void AddRectangle(Rectangle r) { Path.AddRect(r.ToSk()); figureOpen = false; }
        public void AddRectangle(RectangleF r) { Path.AddRect(r.ToSk()); figureOpen = false; }
        public void AddEllipse(Rectangle r) { Path.AddOval(r.ToSk()); figureOpen = false; }
        public void AddEllipse(RectangleF r) { Path.AddOval(r.ToSk()); figureOpen = false; }
        public void AddEllipse(float x, float y, float w, float h) { Path.AddOval(SKRect.Create(x, y, w, h)); figureOpen = false; }
        public void AddArc(float x, float y, float w, float h, float start, float sweep) {
            Path.ArcTo(SKRect.Create(x, y, w, h), start, sweep, !figureOpen);
            figureOpen = true;
        }
        public void AddArc(Rectangle r, float start, float sweep) => AddArc(r.X, r.Y, r.Width, r.Height, start, sweep);
        public void AddArc(RectangleF r, float start, float sweep) => AddArc(r.X, r.Y, r.Width, r.Height, start, sweep);
        public void AddBezier(PointF p1, PointF p2, PointF p3, PointF p4) { LineOrMove(p1.X, p1.Y); Path.CubicTo(p2.ToSk(), p3.ToSk(), p4.ToSk()); }
        public void AddBezier(Point p1, Point p2, Point p3, Point p4) { LineOrMove(p1.X, p1.Y); Path.CubicTo(p2.ToSk(), p3.ToSk(), p4.ToSk()); }
        public void StartFigure() => figureOpen = false;
        public void CloseFigure() { Path.Close(); figureOpen = false; }
        public void CloseAllFigures() => CloseFigure();
        public RectangleF GetBounds() { var b = Path.Bounds; return new RectangleF(b.Left, b.Top, b.Width, b.Height); }
        public bool IsVisible(Point p) => Path.Contains(p.X, p.Y);
        public bool IsVisible(PointF p) => Path.Contains(p.X, p.Y);
        public void Dispose() => Path.Dispose();
    }

    /// <summary>GDI+ Graphics replacement wrapping an <see cref="SKCanvas"/>.</summary>
    public sealed class Graphics : IDisposable {
        private readonly SKCanvas canvas;
        private readonly SKSurface? ownedSurface;
        private readonly int baseSave;

        public SKCanvas Canvas => canvas;
        public SmoothingMode SmoothingMode { get; set; } = SmoothingMode.HighQuality;
        public InterpolationMode InterpolationMode { get; set; } = InterpolationMode.HighQualityBicubic;
        public TextRenderingHint TextRenderingHint { get; set; }
        public float DpiX => 96f;
        public float DpiY => 96f;

        /// <summary>Optional color transform applied to images (e.g. black &amp; white filter).</summary>
        public SKColorFilter? ImageColorFilter { get; set; }

        public Graphics(SKCanvas canvas) {
            this.canvas = canvas;
            baseSave = canvas.Save();
        }

        private Graphics(SKSurface surface) : this(surface.Canvas) { ownedSurface = surface; }

        /// <summary>Creates a graphics object drawing into the given bitmap.</summary>
        public static Graphics FromImage(IconBitmap bitmap) => new(new SKCanvas(bitmap.Sk));

        public static Graphics FromSurface(SKSurface surface) => new(surface);

        public void Clear(Color color) => canvas.Clear(color.ToSk());

        // ---- transforms
        public void ResetTransform() { canvas.RestoreToCount(baseSave); canvas.Save(); }
        public void TranslateTransform(float dx, float dy) => canvas.Translate(dx, dy);
        public void ScaleTransform(float sx, float sy) => canvas.Scale(sx, sy);
        public void RotateTransform(float degrees) => canvas.RotateDegrees(degrees);
        public int Save() => canvas.Save();
        public void Restore(int state) => canvas.RestoreToCount(state);
        public void SetClip(Rectangle r) => canvas.ClipRect(r.ToSk());
        public void SetClip(RectangleF r) => canvas.ClipRect(r.ToSk());
        public void SetClip(GraphicsPath p) => canvas.ClipPath(p.Path, antialias: true);
        public void ResetClip() { }

        // ---- lines
        public void DrawLine(Pen pen, float x1, float y1, float x2, float y2) {
            using var paint = pen.CreatePaint();
            canvas.DrawLine(x1, y1, x2, y2, paint);
            DrawCaps(pen, new SKPoint(x1, y1), new SKPoint(x2, y2), new SKPoint(x2, y2), new SKPoint(x1, y1));
        }
        public void DrawLine(Pen pen, int x1, int y1, int x2, int y2) => DrawLine(pen, (float)x1, y1, x2, y2);
        public void DrawLine(Pen pen, Point a, Point b) => DrawLine(pen, a.X, a.Y, b.X, b.Y);
        public void DrawLine(Pen pen, PointF a, PointF b) => DrawLine(pen, a.X, a.Y, b.X, b.Y);

        public void DrawLines(Pen pen, Point[] pts) => DrawLines(pen, Array.ConvertAll(pts, p => (PointF)p));
        public void DrawLines(Pen pen, PointF[] pts) {
            if (pts.Length < 2) return;
            using var path = new SKPath();
            path.MoveTo(pts[0].ToSk());
            for (int i = 1; i < pts.Length; i++) path.LineTo(pts[i].ToSk());
            using var paint = pen.CreatePaint();
            canvas.DrawPath(path, paint);
            DrawCaps(pen, pts[0].ToSk(), pts[1].ToSk(), pts[^1].ToSk(), pts[^2].ToSk());
        }

        public void DrawBezier(Pen pen, PointF p1, PointF p2, PointF p3, PointF p4) => DrawBeziers(pen, [p1, p2, p3, p4]);
        public void DrawBezier(Pen pen, Point p1, Point p2, Point p3, Point p4) => DrawBeziers(pen, [p1, p2, p3, p4]);
        public void DrawBeziers(Pen pen, Point[] pts) => DrawBeziers(pen, Array.ConvertAll(pts, p => (PointF)p));
        public void DrawBeziers(Pen pen, PointF[] pts) {
            if (pts.Length < 4) return;
            using var path = new SKPath();
            path.MoveTo(pts[0].ToSk());
            for (int i = 1; i + 2 < pts.Length; i += 3)
                path.CubicTo(pts[i].ToSk(), pts[i + 1].ToSk(), pts[i + 2].ToSk());
            using var paint = pen.CreatePaint();
            canvas.DrawPath(path, paint);
            // tangent direction at the ends: use nearest distinct control point
            SKPoint start = pts[0].ToSk(), end = pts[^1].ToSk();
            SKPoint startDir = FirstDistinct(pts, 0, 1, start), endDir = FirstDistinct(pts, pts.Length - 1, -1, end);
            DrawCaps(pen, start, startDir, end, endDir);
        }

        private static SKPoint FirstDistinct(PointF[] pts, int from, int step, SKPoint reference) {
            for (int i = from + step; i >= 0 && i < pts.Length; i += step)
                if (Math.Abs(pts[i].X - reference.X) > 0.01 || Math.Abs(pts[i].Y - reference.Y) > 0.01)
                    return pts[i].ToSk();
            return reference;
        }

        /// <summary>Emulates GDI+ anchor caps (arrow / round / square anchors).</summary>
        private void DrawCaps(Pen pen, SKPoint start, SKPoint startNext, SKPoint end, SKPoint endPrev) {
            if (pen.CustomStartCap is AdjustableArrowCap sc) DrawArrowCap(pen, sc, start, startNext); else DrawAnchor(pen, pen.StartCap, start, startNext);
            if (pen.CustomEndCap is AdjustableArrowCap ec) DrawArrowCap(pen, ec, end, endPrev); else DrawAnchor(pen, pen.EndCap, end, endPrev);
        }

        private void DrawArrowCap(Pen pen, AdjustableArrowCap cap, SKPoint tip, SKPoint from) {
            float w = Math.Max(pen.Width, 1);
            float dx = tip.X - from.X, dy = tip.Y - from.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;
            dx /= len; dy /= len;
            float px = -dy, py = dx;
            float half = cap.Width * w / 2, depth = cap.Height * w;
            using var path = new SKPath();
            path.MoveTo(tip);
            path.LineTo(tip.X - dx * depth + px * half, tip.Y - dy * depth + py * half);
            path.LineTo(tip.X - dx * depth - px * half, tip.Y - dy * depth - py * half);
            path.Close();
            using var fill = new SKPaint { Color = pen.Color.ToSk(), IsAntialias = true, Style = SKPaintStyle.Fill };
            canvas.DrawPath(path, fill);
        }

        private void DrawAnchor(Pen pen, LineCap cap, SKPoint tip, SKPoint from) {
            if (cap is not (LineCap.ArrowAnchor or LineCap.RoundAnchor or LineCap.SquareAnchor or LineCap.DiamondAnchor))
                return;
            float w = Math.Max(pen.Width, 1);
            using var fill = new SKPaint { Color = pen.Color.ToSk(), IsAntialias = true, Style = SKPaintStyle.Fill };
            if (cap == LineCap.RoundAnchor) { canvas.DrawCircle(tip, w, fill); return; }
            if (cap == LineCap.SquareAnchor) { canvas.DrawRect(tip.X - w, tip.Y - w, 2 * w, 2 * w, fill); return; }
            float dx = tip.X - from.X, dy = tip.Y - from.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;
            dx /= len; dy /= len;
            float px = -dy, py = dx;
            float arrowLen = 2 * w, arrowHalf = w;
            using var path = new SKPath();
            if (cap == LineCap.ArrowAnchor) {
                path.MoveTo(tip.X + dx * w * 0.5f, tip.Y + dy * w * 0.5f);
                path.LineTo(tip.X - dx * arrowLen + px * arrowHalf * 1.2f, tip.Y - dy * arrowLen + py * arrowHalf * 1.2f);
                path.LineTo(tip.X - dx * arrowLen - px * arrowHalf * 1.2f, tip.Y - dy * arrowLen - py * arrowHalf * 1.2f);
            } else {
                path.MoveTo(tip.X + dx * w, tip.Y + dy * w);
                path.LineTo(tip.X + px * w, tip.Y + py * w);
                path.LineTo(tip.X - dx * w, tip.Y - dy * w);
                path.LineTo(tip.X - px * w, tip.Y - py * w);
            }
            path.Close();
            canvas.DrawPath(path, fill);
        }

        // ---- shapes
        public void DrawRectangle(Pen pen, float x, float y, float w, float h) {
            using var paint = pen.CreatePaint();
            paint.StrokeCap = SKStrokeCap.Square;
            canvas.DrawRect(SKRect.Create(x, y, w, h), paint);
        }
        public void DrawRectangle(Pen pen, int x, int y, int w, int h) => DrawRectangle(pen, (float)x, y, w, h);
        public void DrawRectangle(Pen pen, Rectangle r) => DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
        public void DrawRectangle(Pen pen, RectangleF r) => DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);

        public void FillRectangle(Brush brush, float x, float y, float w, float h) {
            using var paint = new SKPaint { IsAntialias = false, Style = SKPaintStyle.Fill };
            brush.Apply(paint);
            canvas.DrawRect(SKRect.Create(x, y, w, h), paint);
        }
        public void FillRectangle(Brush brush, int x, int y, int w, int h) => FillRectangle(brush, (float)x, y, w, h);
        public void FillRectangle(Brush brush, Rectangle r) => FillRectangle(brush, r.X, r.Y, r.Width, r.Height);
        public void FillRectangle(Brush brush, RectangleF r) => FillRectangle(brush, r.X, r.Y, r.Width, r.Height);

        public void DrawEllipse(Pen pen, float x, float y, float w, float h) {
            using var paint = pen.CreatePaint();
            canvas.DrawOval(SKRect.Create(x, y, w, h), paint);
        }
        public void DrawEllipse(Pen pen, int x, int y, int w, int h) => DrawEllipse(pen, (float)x, y, w, h);
        public void DrawEllipse(Pen pen, Rectangle r) => DrawEllipse(pen, r.X, r.Y, r.Width, r.Height);
        public void DrawEllipse(Pen pen, RectangleF r) => DrawEllipse(pen, r.X, r.Y, r.Width, r.Height);

        public void FillEllipse(Brush brush, float x, float y, float w, float h) {
            using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
            brush.Apply(paint);
            canvas.DrawOval(SKRect.Create(x, y, w, h), paint);
        }
        public void FillEllipse(Brush brush, int x, int y, int w, int h) => FillEllipse(brush, (float)x, y, w, h);
        public void FillEllipse(Brush brush, Rectangle r) => FillEllipse(brush, r.X, r.Y, r.Width, r.Height);
        public void FillEllipse(Brush brush, RectangleF r) => FillEllipse(brush, r.X, r.Y, r.Width, r.Height);

        public void FillPolygon(Brush brush, Point[] pts) => FillPolygon(brush, Array.ConvertAll(pts, p => (PointF)p));
        public void FillPolygon(Brush brush, PointF[] pts) {
            if (pts.Length < 3) return;
            using var path = new SKPath();
            path.AddPoly(Array.ConvertAll(pts, p => p.ToSk()), close: true);
            using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
            brush.Apply(paint);
            canvas.DrawPath(path, paint);
        }
        public void DrawPolygon(Pen pen, Point[] pts) => DrawPolygon(pen, Array.ConvertAll(pts, p => (PointF)p));
        public void DrawPolygon(Pen pen, PointF[] pts) {
            if (pts.Length < 2) return;
            using var path = new SKPath();
            path.AddPoly(Array.ConvertAll(pts, p => p.ToSk()), close: true);
            using var paint = pen.CreatePaint();
            canvas.DrawPath(path, paint);
        }

        public void DrawPath(Pen pen, GraphicsPath path) {
            using var paint = pen.CreatePaint();
            canvas.DrawPath(path.Path, paint);
        }
        public void FillPath(Brush brush, GraphicsPath path) {
            using var paint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
            brush.Apply(paint);
            canvas.DrawPath(path.Path, paint);
        }

        // ---- images
        public void DrawImage(IconBitmap? image, float x, float y, float w, float h) {
            if (image is null || w <= 0 || h <= 0) return;
            using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true, ColorFilter = ImageColorFilter };
            canvas.DrawBitmap(image.Sk, SKRect.Create(x, y, w, h), paint);
        }
        public void DrawImage(IconBitmap? image, int x, int y, int w, int h) => DrawImage(image, (float)x, y, w, h);
        public void DrawImage(IconBitmap? image, Rectangle r) => DrawImage(image, r.X, r.Y, r.Width, r.Height);
        public void DrawImage(IconBitmap? image, RectangleF r) => DrawImage(image, r.X, r.Y, r.Width, r.Height);
        public void DrawImage(IconBitmap? image, Point p) { if (image is not null) DrawImage(image, p.X, p.Y, image.Width, image.Height); }
        public void DrawImage(IconBitmap? image, float x, float y) { if (image is not null) DrawImage(image, x, y, image.Width, image.Height); }
        public void DrawImageUnscaled(IconBitmap? image, int x, int y) => DrawImage(image, (float)x, y);

        // ---- text
        private static string[] SplitLines(string s) => s.Replace("\r\n", "\n").Split('\n');

        private static List<string> WrapLines(string text, SKPaint paint, float maxWidth, bool wrap) {
            var result = new List<string>();
            foreach (string line in SplitLines(text)) {
                if (!wrap || maxWidth <= 0 || paint.MeasureText(line) <= maxWidth) { result.Add(line); continue; }
                string[] words = line.Split(' ');
                string current = "";
                foreach (string word in words) {
                    string candidate = current.Length == 0 ? word : current + " " + word;
                    if (paint.MeasureText(candidate) <= maxWidth || current.Length == 0) {
                        current = candidate;
                    } else {
                        result.Add(current);
                        current = word;
                    }
                }
                result.Add(current);
            }
            return result;
        }

        internal static SizeF Measure(string? text, Font font, float maxWidth = 0, bool wrap = true) {
            if (string.IsNullOrEmpty(text)) return new SizeF(0, font.GetHeight());
            using var paint = font.CreatePaint(SKColors.Black);
            var lines = WrapLines(text, paint, maxWidth, wrap);
            float w = 0;
            foreach (var l in lines) w = Math.Max(w, paint.MeasureText(l));
            float pad = font.PixelSize / 6f; // GDI+ adds roughly 1/6 em padding on each side
            return new SizeF(w + 2 * pad, lines.Count * paint.FontSpacing);
        }

        public SizeF MeasureString(string? text, Font font) => Measure(text, font);
        public SizeF MeasureString(string? text, Font font, int width) => Measure(text, font, width);
        public SizeF MeasureString(string? text, Font font, SizeF layout) => Measure(text, font, layout.Width);
        public SizeF MeasureString(string? text, Font font, int width, StringFormat? format) =>
            Measure(text, font, width, format is null || !format.FormatFlags.HasFlag(StringFormatFlags.NoWrap));
        public SizeF MeasureString(string? text, Font font, PointF origin, StringFormat? format) => Measure(text, font);
        public SizeF MeasureString(string? text, Font font, SizeF layout, StringFormat? format) =>
            Measure(text, font, layout.Width, format is null || !format.FormatFlags.HasFlag(StringFormatFlags.NoWrap));

        public void DrawString(string? s, Font font, Brush brush, float x, float y) => DrawString(s, font, brush, new PointF(x, y), null);
        public void DrawString(string? s, Font font, Brush brush, PointF p) => DrawString(s, font, brush, p, null);
        public void DrawString(string? s, Font font, Brush brush, float x, float y, StringFormat? f) => DrawString(s, font, brush, new PointF(x, y), f);

        public void DrawString(string? s, Font font, Brush brush, PointF p, StringFormat? format) {
            if (string.IsNullOrEmpty(s)) return;
            using var paint = font.CreatePaint(SKColors.Black);
            brush.Apply(paint);
            var lines = SplitLines(s);
            float spacing = paint.FontSpacing;
            float total = lines.Length * spacing;
            float pad = font.PixelSize / 6f;
            float top = format?.LineAlignment switch {
                StringAlignment.Center => p.Y - total / 2,
                StringAlignment.Far => p.Y - total,
                _ => p.Y,
            };
            for (int i = 0; i < lines.Length; i++) {
                float w = paint.MeasureText(lines[i]);
                float x = format?.Alignment switch {
                    StringAlignment.Center => p.X - w / 2,
                    StringAlignment.Far => p.X - w - pad,
                    _ => p.X + pad,
                };
                canvas.DrawText(lines[i], x, top + i * spacing - paint.FontMetrics.Ascent, paint);
            }
        }

        public void DrawString(string? s, Font font, Brush brush, RectangleF r) => DrawString(s, font, brush, r, null);
        public void DrawString(string? s, Font font, Brush brush, Rectangle r) => DrawString(s, font, brush, (RectangleF)r, null);
        public void DrawString(string? s, Font font, Brush brush, Rectangle r, StringFormat? f) => DrawString(s, font, brush, (RectangleF)r, f);

        public void DrawString(string? s, Font font, Brush brush, RectangleF r, StringFormat? format) {
            if (string.IsNullOrEmpty(s)) return;
            using var paint = font.CreatePaint(SKColors.Black);
            brush.Apply(paint);
            float pad = font.PixelSize / 6f;
            bool wrap = format is null || !format.FormatFlags.HasFlag(StringFormatFlags.NoWrap);
            var lines = WrapLines(s, paint, r.Width - 2 * pad, wrap);
            float spacing = paint.FontSpacing;
            float total = lines.Count * spacing;
            float top = format?.LineAlignment switch {
                StringAlignment.Center => r.Y + (r.Height - total) / 2,
                StringAlignment.Far => r.Bottom - total,
                _ => r.Y,
            };
            int state = canvas.Save();
            if (format is null || !format.FormatFlags.HasFlag(StringFormatFlags.NoClip))
                canvas.ClipRect(r.ToSk());
            for (int i = 0; i < lines.Count; i++) {
                float w = paint.MeasureText(lines[i]);
                float x = format?.Alignment switch {
                    StringAlignment.Center => r.X + (r.Width - w) / 2,
                    StringAlignment.Far => r.Right - w - pad,
                    _ => r.X + pad,
                };
                canvas.DrawText(lines[i], x, top + i * spacing - paint.FontMetrics.Ascent, paint);
            }
            canvas.RestoreToCount(state);
        }

        public void Dispose() {
            if (ownedSurface is not null) {
                ownedSurface.Dispose();
            } else {
                try { canvas.RestoreToCount(baseSave); } catch (ObjectDisposedException) { }
            }
        }
    }

    public sealed class PaintEventArgs(Graphics graphics, Rectangle clip) : EventArgs {
        public Graphics Graphics { get; } = graphics;
        public Rectangle ClipRectangle { get; } = clip;
    }

    public static class TextRenderer {
        public static Size MeasureText(string? text, Font font) {
            SizeF s = Graphics.Measure(text, font, 0, false);
            return new Size((int)Math.Ceiling(s.Width), (int)Math.Ceiling(s.Height));
        }
        public static Size MeasureText(string? text, Font font, Size proposed) {
            SizeF s = Graphics.Measure(text, font, proposed.Width, proposed.Width > 0);
            return new Size((int)Math.Ceiling(s.Width), (int)Math.Ceiling(s.Height));
        }
    }
}
