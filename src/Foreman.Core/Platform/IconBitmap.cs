using SkiaSharp;
using System;
using System.IO;

namespace Foreman {
    /// <summary>
    /// Cross-platform replacement for System.Drawing.Bitmap, backed by SkiaSharp.
    /// Pixels are always stored as BGRA8888 premultiplied (same byte layout as GDI+ Format32bppPArgb).
    /// </summary>
    public sealed class IconBitmap : IDisposable {
        

        public SKBitmap Sk { get; }
        public int Width => Sk.Width;
        public int Height => Sk.Height;

        /// <summary>Opaque per-bitmap slot for the UI layer to cache its converted image.</summary>
        public object? UiCache { get; set; }

        private IconBitmap(SKBitmap bitmap) { Sk = bitmap; }

        public IconBitmap(int width, int height) {
            Sk = new SKBitmap(new SKImageInfo(Math.Max(1, width), Math.Max(1, height), SKColorType.Bgra8888, SKAlphaType.Premul));
            Sk.Erase(SKColors.Transparent);
        }

        private static IconBitmap Normalize(SKBitmap? decoded) {
            if (decoded is null)
                throw new InvalidDataException("Image could not be decoded.");
            if (decoded.ColorType == SKColorType.Bgra8888 && decoded.AlphaType == SKAlphaType.Premul)
                return new IconBitmap(decoded);
            var converted = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(converted)) {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(decoded, 0, 0);
            }
            decoded.Dispose();
            return new IconBitmap(converted);
        }

        public static IconBitmap FromFile(string path) {
            using var stream = File.OpenRead(path);
            return FromStream(stream);
        }

        public static IconBitmap FromStream(Stream stream) {
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            ms.Position = 0;
            return Normalize(SKBitmap.Decode(ms));
        }

        public static IconBitmap FromPng(byte[] bytes) => Normalize(SKBitmap.Decode(bytes));

        public byte[] EncodePng() {
            using var image = SKImage.FromBitmap(Sk);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return data.ToArray();
        }

        public void SavePng(string path) => File.WriteAllBytes(path, EncodePng());

        /// <summary>Draws <paramref name="source"/> into this bitmap at the destination rectangle (high quality scaling).</summary>
        public void Draw(IconBitmap source, float x, float y, float width, float height) {
            using var canvas = new SKCanvas(Sk);
            using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
            canvas.DrawBitmap(source.Sk, SKRect.Create(x, y, width, height), paint);
        }

        /// <summary>Draws <paramref name="source"/> unscaled at (x,y).</summary>
        public void DrawUnscaled(IconBitmap source, float x, float y) {
            using var canvas = new SKCanvas(Sk);
            canvas.DrawBitmap(source.Sk, x, y);
        }

        /// <summary>Draws <paramref name="source"/> scaled into the given rect, clipped by a path.</summary>
        public void DrawClipped(IconBitmap source, SKPath clip, float width, float height) {
            using var canvas = new SKCanvas(Sk);
            canvas.ClipPath(clip, antialias: true);
            using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
            canvas.DrawBitmap(source.Sk, SKRect.Create(0, 0, width, height), paint);
        }

        /// <summary>Raw BGRA premultiplied pixel bytes (row stride = <see cref="RowBytes"/>).</summary>
        public unsafe Span<byte> Pixels => new((void*)Sk.GetPixels(), Sk.ByteCount);
        public int RowBytes => Sk.RowBytes;

        public IconBitmap Clone() => new(Sk.Copy());

        public void Dispose() {
            Sk.Dispose();
            (UiCache as IDisposable)?.Dispose();
            UiCache = null;
        }
    }
}
