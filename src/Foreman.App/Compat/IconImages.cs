using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;

namespace Foreman.WinForms {
    /// <summary>Converts core <see cref="IconBitmap"/> instances to Avalonia bitmaps (cached on the icon).</summary>
    public static class IconImages {
        public static Bitmap? ToAvalonia(IconBitmap? icon) {
            if (icon is null) return null;
            if (icon.UiCache is Bitmap cached) return cached;
            var bmp = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, icon.Sk.GetPixels(),
                new PixelSize(icon.Width, icon.Height), new Vector(96, 96), icon.RowBytes);
            icon.UiCache = bmp;
            return bmp;
        }
    }
}
