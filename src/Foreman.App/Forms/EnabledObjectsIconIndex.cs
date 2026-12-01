using Foreman.DataCaching;
using Foreman.WinForms;
using System.Collections.Generic;
using AvBitmap = Avalonia.Media.Imaging.Bitmap;

namespace Foreman.Forms {
    /// <summary>
    /// Deduplicates icon conversions when populating the settings enabled-objects lists
    /// (Avalonia port of the WinForms ImageList index helper: maps core icons to shared Avalonia bitmaps, with the unknown icon as fallback).
    /// </summary>
    internal sealed class EnabledObjectsIconIndex {
        private readonly Dictionary<IconBitmap, AvBitmap?> imageByIcon = new(ReferenceEqualityComparer.Instance);
        private readonly AvBitmap? unknownImage;

        public EnabledObjectsIconIndex() {
            unknownImage = IconImages.ToAvalonia(DataCache.UnknownIcon);
            imageByIcon[DataCache.UnknownIcon] = unknownImage;
        }

        public AvBitmap? GetImage(IconBitmap? icon) {
            if (icon is null)
                return unknownImage;
            if (imageByIcon.TryGetValue(icon, out AvBitmap? image))
                return image;
            image = IconImages.ToAvalonia(icon) ?? unknownImage;
            imageByIcon[icon] = image;
            return image;
        }

        public int ImageCount => imageByIcon.Count;
    }
}
