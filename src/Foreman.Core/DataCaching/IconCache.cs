using System;
using System.Collections.Generic;
using System.Drawing;
using SkiaSharp;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman.DataCaching {
    [Serializable]
    public record struct IconColorPair(IconBitmap? Icon, Color Color);

    public static class IconCache {
        public static IconBitmap UnknownIcon {
            get {
                field ??= GetIcon(Path.Combine("Graphics", "UnknownIcon.png"), 32);
                return field;
            }
        }
        public static IconBitmap SpoilageIcon {
            get {
                field ??= GetIcon(Path.Combine("Graphics", "SpoilAssembler.png"), 96);
                return field;

            }
        }
        public static IconBitmap PlantingIcon {
            get {
                field ??= GetIcon(Path.Combine("Graphics", "PlantAssembler.png"), 96);
                return field;

            }
        }

        public static IconBitmap GetIcon(string path, int size) {
            try {
                if (!Path.IsPathRooted(path))
                    path = Path.Combine(AppPaths.StartupPath, path);
                using var image = IconBitmap.FromFile(path);
                var bmp = new IconBitmap(size, size);
                bmp.Draw(image, 0, 0, size * image.Width / (float)image.Height, size);
                return bmp;
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, string.Format(CultureInfo.InvariantCulture, "IconCache.GetIcon failed for '{0}' (size {1})", path, size));
                return new IconBitmap(size, size);
            }
        }

        public static IconBitmap CombineIcons(IconBitmap aIcon, IconBitmap bIcon, int size, bool diagonalSlice = true) {
            var result = new IconBitmap(size, size);
            using var tlPath = new SKPath();
            tlPath.MoveTo(0, 0); tlPath.LineTo(0, size); tlPath.LineTo(size, 0); tlPath.Close();
            using var brPath = new SKPath();
            brPath.MoveTo(size, size); brPath.LineTo(0, size); brPath.LineTo(size, 0); brPath.Close();
            using var full = new SKPath();
            full.AddRect(SKRect.Create(0, 0, size, size));
            if (aIcon != null)
                result.DrawClipped(aIcon, diagonalSlice ? tlPath : full, size, size);
            if (bIcon != null)
                result.DrawClipped(bIcon, diagonalSlice ? brPath : full, size, size);
            return result;
        }

        public static Task SaveIconCacheAsync(string path, Dictionary<string, IconColorPair> iconCache, CancellationToken cancellationToken = default) =>
            ForemanIconCacheFile.WriteAsync(path, iconCache, cancellationToken);

        public static async Task<Dictionary<string, IconColorPair>> LoadIconCache(string path, IProgress<KeyValuePair<int, string>> progress, int startingPercent, int endingPercent) {
            try {
                if (!File.Exists(path))
                    return [];
                if (!ForemanIconCacheFile.IsFoicFile(path))
                    throw new InvalidDataException("Unrecognized icon cache format.");

                int lastReportedPercent = startingPercent - 1;
                var iconProgress = new Progress<(int Decoded, int Total)>(state => {
                    int percent = startingPercent + (int)((endingPercent - startingPercent) * (double)state.Decoded / Math.Max(state.Total, 1));
                    if (percent <= lastReportedPercent)
                        return;
                    lastReportedPercent = percent;
                    progress.Report(new(percent, "Loading Icons..."));
                });
                return await ForemanIconCacheFile.ReadAsync(path, iconProgress).ConfigureAwait(false);
            } catch (Exception ex) {
                ErrorLogging.LogException(ex, $"Failed to load icon cache from {path}");
                UserMessages.Show(
                    $"The icon cache \"{Path.GetFileName(path)}\" could not be read.\n\n" +
                    "Re-import the preset to rebuild the cache.",
                    "Icon cache unreadable",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return [];
            }
        }
    }
}
