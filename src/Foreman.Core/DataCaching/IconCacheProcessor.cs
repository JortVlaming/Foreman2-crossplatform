using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman.DataCaching {

    public record struct IconInfo(string IconPath, int IconSize) {
        public double IconScale { get; set; } = 1;
        public Point IconOffset { get; set; } = new Point(0, 0);
        public Color IconTint { get; set; } = IconCacheProcessor.NoTint;

        public void SetIconTint(double a, double r, double g, double b) {
            a = (a <= 1 ? a * 255 : a);
            r = (r <= 1 ? r * 255 : r);
            g = (g <= 1 ? g * 255 : g);
            b = (b <= 1 ? b * 255 : b);
            IconTint = Color.FromArgb((int)a, (int)r, (int)g, (int)b);
        }
    }

    public class IconCacheProcessor : IDisposable {
        internal static readonly Color NoTint = Color.White;

        public int TotalPathCount { get; private set; }
        public int FailedPathCount { get; private set; }

        private readonly Dictionary<string, IconColorPair> myIconCache;

        private readonly Dictionary<string, string> folderLinks;
        private Dictionary<string, ZipArchiveEntry>? archiveFileLinks;
        private readonly List<ZipArchive> openedArchives = [];
        private readonly Dictionary<string, IconBitmap?> bitmapCache = []; //just so we dont have to load the same file multiple times

        public IconCacheProcessor() {
            TotalPathCount = 0;
            FailedPathCount = 0;

            myIconCache = [];

            folderLinks = [];
            archiveFileLinks = [];
        }

        public bool PrepareModPaths(Dictionary<string, string> modSet, string modsPath, string dataPath, CancellationToken token) {
            ObjectDisposedException.ThrowIf(disposedValue, this);
            folderLinks.Clear();
            archiveFileLinks?.Clear();
            bitmapCache.Clear();

            //factorio checks for foldeer <name>_<version>, then folder <name> then zip <name>_<version>
            //if zip, then the actual files can either be in the root of zip, or in <name> foler, or in <name>_<version> folder
            //NOTE: versions are of type v1.v2.v3 where each number can have any amount of leading zeros
            foreach (KeyValuePair<string, string> mod in modSet) {
                if (token.IsCancellationRequested)
                    return false;

                string versionMatch = string.Join(".", mod.Value.Split('.').Select(s => "0*" + int.Parse(s, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)));

                string[] folders = Directory.GetDirectories(modsPath);
                string[] files = Directory.GetFiles(modsPath);

                var foundFolder = folders.FirstOrDefault(f => Regex.IsMatch(Path.GetFileName(f).ToLowerInvariant(), string.Format(CultureInfo.InvariantCulture, "{0}_{1}", mod.Key, versionMatch)));
                foundFolder ??= folders.FirstOrDefault(f => string.Equals(Path.GetFileName(f), mod.Key, StringComparison.OrdinalIgnoreCase));

                if (foundFolder != null)
                    folderLinks.Add("__" + mod.Key.ToLowerInvariant() + "__", foundFolder);
                else {
                    var foundFile = files.FirstOrDefault(f => Regex.IsMatch(Path.GetFileName(f).ToLowerInvariant(), string.Format(CultureInfo.InvariantCulture, "{0}_{1}.zip", mod.Key, versionMatch)));
                    if (foundFile == null) {
                        if (!IsBuiltInMod(mod.Key, dataPath))
                            return false;
                        continue;
                    }

                    //for zip files, since we have to iterate through them for each file we might as well make a full link of every possible filepath to given entry
                    ZipArchive zip = ZipFile.Open(foundFile, ZipArchiveMode.Read);
                    openedArchives.Add(zip);
                    foreach (ZipArchiveEntry zentity in zip.Entries) {
                        if (string.IsNullOrEmpty(zentity.Name))
                            continue; //folder

                        var brokenPath = new LinkedList<string>();
                        string filePath = zentity.FullName.Replace('\\', '/'); //some zips are packed with '\' separators
                        while (!string.IsNullOrEmpty(filePath) && Path.GetFileName(filePath) is string fileName && Path.GetDirectoryName(filePath) is string dirName) {
                            brokenPath.AddFirst(fileName);
                            filePath = dirName;
                        }
                        brokenPath.First?.Value = "__" + mod.Key.ToLowerInvariant() + "__";
                        //keys use '\' like the lookups in LoadImageFromMod (Path.Combine would use '/' on Linux)
                        archiveFileLinks?.TryAdd(string.Join('\\', brokenPath).ToLowerInvariant(), zentity);
                    }
                }
            }
            foreach (string builtInMod in KnownBuiltInMods)
                folderLinks.TryAdd("__" + builtInMod + "__", Path.Combine(dataPath, builtInMod));
            //any other mod shipped in the install's data folder (e.g. "recycler", added in Factorio 2.1)
            if (Directory.Exists(dataPath))
                foreach (string dir in Directory.GetDirectories(dataPath))
                    if (File.Exists(Path.Combine(dir, "info.json")))
                        folderLinks.TryAdd("__" + Path.GetFileName(dir).ToLowerInvariant() + "__", dir);

            return true;
        }

        private static readonly string[] KnownBuiltInMods = ["core", "base", "elevated-rails", "quality", "space-age"];

        /// <summary>Mods that ship with Factorio (in its data folder) rather than in the mods folder.</summary>
        internal static bool IsBuiltInMod(string modName, string dataPath) {
            if (KnownBuiltInMods.Contains(modName, StringComparer.OrdinalIgnoreCase))
                return true;
            return !string.IsNullOrEmpty(dataPath) && File.Exists(Path.Combine(dataPath, modName, "info.json"));
        }

        public async Task<bool> CreateIconCache(JsonObject iconJObject, string cachePath, IProgress<KeyValuePair<int, string>> progress, int startingPercent, int endingPercent, CancellationToken token) {
            ObjectDisposedException.ThrowIf(disposedValue, this);
            TotalPathCount = 0;
            FailedPathCount = 0;

            myIconCache.Clear();
            bitmapCache.Clear();

            int totalCount =
                PresetJson.CountArray(iconJObject, "technologies") +
                PresetJson.CountArray(iconJObject, "recipes") +
                PresetJson.CountArray(iconJObject, "items") +
                PresetJson.CountArray(iconJObject, "fluids") +
                PresetJson.CountArray(iconJObject, "entities") +
                PresetJson.CountArray(iconJObject, "groups") +
                PresetJson.CountArray(iconJObject, "qualities");

            progress.Report(new(startingPercent, "Creating icons."));
            int counter = 0;
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "technologies")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 256);
            }
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "recipes")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 32);
            }
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "items")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 32);
            }
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "fluids")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 32);
            }
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "entities")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 64);
            }
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "groups")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 64);
            }
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconJObject, "qualities")) {
                if (token.IsCancellationRequested)
                    return false;
                progress.Report(new(startingPercent + (endingPercent - startingPercent) * counter++ / totalCount, ""));
                ProcessIcon(iconJToken, 32);
            }

            await IconCache.SaveIconCacheAsync(cachePath, myIconCache, token).ConfigureAwait(false);

            return (FailedPathCount == 0);
        }

        private void ProcessIcon(JsonNode objJToken, int defaultIconSize) {
            if (PresetJson.GetNode(objJToken, "icon_data") is not JsonNode iconDataJToken)
                return;

            string? iconName = PresetJson.GetString(objJToken, "icon_name");
            if (iconName is null || myIconCache.ContainsKey(iconName))
                return;

            string? mainIconPath = PresetJson.GetString(iconDataJToken, "icon");
            int baseIconSize = PresetJson.GetInt32(iconDataJToken, "icon_size") ?? 32;

            IconInfo iicon = mainIconPath is not null
                ? new IconInfo(mainIconPath, baseIconSize)
                : new IconInfo("", baseIconSize);
            if (mainIconPath is not null)
                iicon.IconScale = defaultIconSize / iicon.IconSize;

            var layerIcons = new List<IconInfo>();
            foreach (JsonNode iconJToken in PresetJson.EnumerateArray(iconDataJToken, "icons")) {
                if (PresetJson.GetString(iconJToken, "icon") is not string icon ||
                    PresetJson.GetNode(iconJToken, "shift") is not JsonArray shift ||
                    shift.Count < 2 ||
                    PresetJson.GetNode(iconJToken, "tint") is not JsonArray tint ||
                    tint.Count < 4)
                    continue;

                var layerIcon = new IconInfo(icon, PresetJson.GetInt32(iconJToken, "icon_size") ?? baseIconSize);
                layerIcon.IconScale = PresetJson.GetDouble(iconJToken, "scale") ?? defaultIconSize / layerIcon.IconSize;
                layerIcon.IconOffset = new Point(PresetJson.GetInt32Value(shift[0]) ?? default, PresetJson.GetInt32Value(shift[1]) ?? default);
                layerIcon.SetIconTint(
                    PresetJson.GetDoubleValue(tint[3]) ?? default,
                    PresetJson.GetDoubleValue(tint[0]) ?? default,
                    PresetJson.GetDoubleValue(tint[1]) ?? default,
                    PresetJson.GetDoubleValue(tint[2]) ?? default);
                layerIcons.Add(layerIcon);
            }

            if (mainIconPath is null && layerIcons.Count == 0)
                return;

            myIconCache.Add(iconName, GetIconAndColor(iicon, layerIcons, defaultIconSize));
        }


        public IconColorPair GetIconAndColor(IconInfo iinfo, List<IconInfo> iinfos, int defaultCanvasSize) {
            iinfos ??= [];
            double IconCanvasScale = defaultCanvasSize == 32 ? 2 : 1; //just some upscailing for icons (item icons are set at 32x32, but they look better at 64x64)
            int IconCanvasSize = (int)(defaultCanvasSize * IconCanvasScale);

            if (iinfos.Count == 0) //if there are no icons, use the single icon
                iinfos.Add(iinfo);

            //quick check to ensure it isnt a null icon
            bool empty = true;
            foreach (IconInfo ii in iinfos) {
                if (!string.IsNullOrEmpty(ii.IconPath))
                    empty = false;
            }
            if (empty)
                return new IconColorPair(null, Color.Black);

            //prepare the canvas - we will add each successive icon/layer on top of it (BGRA premultiplied)
            using var canvas = new IconBitmap(IconCanvasSize, IconCanvasSize);
            int stride = canvas.RowBytes;
            byte[] canvasPixels = canvas.Pixels.ToArray();
            const int cBPP = 4;
            int heightInPixels = canvas.Height;
            int widthInBytes = canvas.Width * cBPP;

            foreach (IconInfo ii in iinfos) {
                int iconSize = ii.IconSize > 0 ? ii.IconSize : iinfo.IconSize;
                int iconDrawSize = (int)(iconSize * (ii.IconScale > 0 ? ii.IconScale : (double)defaultCanvasSize / iconSize));
                iconDrawSize = (int)(iconDrawSize * IconCanvasScale);

                using var iconImage = LoadImageFromMod(ii.IconPath, iconDrawSize);
                if (iconImage is null)
                    continue;
                using var layerSlice = new IconBitmap(canvas.Width, canvas.Height);
                layerSlice.DrawUnscaled(iconImage, (IconCanvasSize / 2) - (iconDrawSize / 2) + ii.IconOffset.X, (IconCanvasSize / 2) - (iconDrawSize / 2) + ii.IconOffset.Y);
                ReadOnlySpan<byte> layerPixels = layerSlice.Pixels;

                //blend: newCanvas = Layer * tint + oldCanvas * (1 - tint(A) * Layer(A))  (https://www.factorio.com/blog/post/fff-172)
                for (int y = 0; y < heightInPixels; y++) {
                    int currentLine = y * stride;
                    for (int x = 0; x < widthInBytes; x += cBPP) {
                        int canvasMulti = 255 - (ii.IconTint.A * layerPixels[currentLine + x + 3] / 255);
                        canvasPixels[currentLine + x + 0] = (byte)Math.Min(255, (layerPixels[currentLine + x + 0] * ii.IconTint.B / 255) + (canvasPixels[currentLine + x + 0] * canvasMulti / 255));
                        canvasPixels[currentLine + x + 1] = (byte)Math.Min(255, (layerPixels[currentLine + x + 1] * ii.IconTint.G / 255) + (canvasPixels[currentLine + x + 1] * canvasMulti / 255));
                        canvasPixels[currentLine + x + 2] = (byte)Math.Min(255, (layerPixels[currentLine + x + 2] * ii.IconTint.R / 255) + (canvasPixels[currentLine + x + 2] * canvasMulti / 255));
                        canvasPixels[currentLine + x + 3] = (byte)Math.Min(255, (layerPixels[currentLine + x + 3] * ii.IconTint.A / 255) + (canvasPixels[currentLine + x + 3] * canvasMulti / 255));
                    }
                }
            }

            // premultiplied colour channels can never exceed alpha
            for (int i = 0; i < canvasPixels.Length; i += 4) {
                byte a = canvasPixels[i + 3];
                if (canvasPixels[i] > a) canvasPixels[i] = a;
                if (canvasPixels[i + 1] > a) canvasPixels[i + 1] = a;
                if (canvasPixels[i + 2] > a) canvasPixels[i + 2] = a;
            }
            canvasPixels.CopyTo(canvas.Pixels);

            IconBitmap? result = canvas.Clone();
            try {
                Color averageColor = GetAverageColor(result);
                if (averageColor.GetBrightness() > 0.9) {
                    using var tmp = result;
                    result = AddBorder(result);
                }
                if (averageColor.GetBrightness() > 0.7)
                    averageColor = Color.FromArgb(255, (int)(averageColor.R * 0.7), (int)(averageColor.G * 0.7), (int)(averageColor.B * 0.7));

                var ret = new IconColorPair(result, averageColor);
                result = null;
                return ret;
            } finally {
                result?.Dispose();
            }
        }

        private IconBitmap? LoadImageFromMod(string fileName, int resultSize = 32) {
            ObjectDisposedException.ThrowIf(disposedValue, this);
            if (string.IsNullOrEmpty(fileName))
                return null;
            fileName = fileName.ToLowerInvariant().Replace("/", "\\");
            while (fileName.Contains("\\\\", StringComparison.Ordinal))
                fileName = fileName.Replace("\\\\", "\\");

            if (!bitmapCache.ContainsKey(fileName)) {
                TotalPathCount++;
                string origin = fileName[..(fileName.IndexOf("__", 2, StringComparison.Ordinal) + 2)];
                string file = fileName[(fileName.IndexOf("__", 2, StringComparison.Ordinal) + 3)..];

                if (folderLinks.TryGetValue(origin, out string? folderPath)) {
                    file = ResolveCaseInsensitive(folderPath, file.Replace('\\', Path.DirectorySeparatorChar));
                    try { bitmapCache.Add(fileName, IconBitmap.FromFile(file)); } catch (Exception ex) {
                        bitmapCache.Add(fileName, null);
                        FailedPathCount++;
                        ErrorLogging.LogException(ex, "IconCacheProcessor: failed to load icon from file " + fileName);
                    }
                } else if (archiveFileLinks?.TryGetValue(fileName, out var entry) is true) {
                    try {
                        using var es = entry.Open();
                        bitmapCache.Add(fileName, IconBitmap.FromStream(es));
                    } catch (Exception ex) {
                        bitmapCache.Add(fileName, null);
                        FailedPathCount++;
                        ErrorLogging.LogException(ex, "IconCacheProcessor: failed to load icon from archive " + fileName);
                    }
                } else {
                    FailedPathCount++;
                    bitmapCache.Add(fileName, null);
                    ErrorLogging.LogLine("IconCacheProcessor: given fileName not found in mod folders: " + fileName);
                }
            }

            if (bitmapCache[fileName] is not IconBitmap image)
                return null;

            var bmp = new IconBitmap(resultSize, resultSize);
            bmp.Draw(image, 0, 0, resultSize * image.Width / (float)image.Height, resultSize);
            return bmp;
        }

        /// <summary>Linux file systems are case sensitive; Factorio paths are lowercased above, so find the real file.</summary>
        private static string ResolveCaseInsensitive(string root, string relative) {
            string direct = Path.Combine(root, relative);
            if (File.Exists(direct))
                return direct;
            string current = root;
            foreach (string part in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)) {
                string candidate = Path.Combine(current, part);
                if (Directory.Exists(candidate) || File.Exists(candidate)) { current = candidate; continue; }
                if (!Directory.Exists(current))
                    return direct;
                string? match = null;
                foreach (string entry in Directory.EnumerateFileSystemEntries(current)) {
                    if (string.Equals(Path.GetFileName(entry), part, StringComparison.OrdinalIgnoreCase)) { match = entry; break; }
                }
                if (match is null)
                    return direct;
                current = match;
            }
            return current;
        }

        private static Color GetAverageColor(IconBitmap icon) {
            if (icon == null)
                return Color.Black;
            ReadOnlySpan<byte> px = icon.Pixels;
            long r = 0, g = 0, b = 0;
            int totalCounter = 1;
            for (int i = 0; i < px.Length; i += 4) {
                byte a = px[i + 3];
                if (a > 10) {
                    // un-premultiply to match the original (straight alpha) averaging
                    b += px[i] * 255 / a;
                    g += px[i + 1] * 255 / a;
                    r += px[i + 2] * 255 / a;
                    totalCounter++;
                }
            }
            return Color.FromArgb(255, (int)Math.Min(255, r / totalCounter), (int)Math.Min(255, g / totalCounter), (int)Math.Min(255, b / totalCounter));
        }

        private const int iconBorder = 1;
        private static IconBitmap AddBorder(IconBitmap icon) {
            var canvas = new IconBitmap(icon.Width, icon.Height);
            ReadOnlySpan<byte> iconPixels = icon.Pixels;
            byte[] canvasPixels = new byte[iconPixels.Length];
            int stride = icon.RowBytes;
            for (int y = iconBorder; y < icon.Height - iconBorder; y++) {
                int currentLine = y * stride;
                for (int x = iconBorder * 4; x < icon.Width * 4 - iconBorder * 4; x += 4) {
                    if (iconPixels[currentLine + x + 3] > 11) {
                        for (int iy = -iconBorder; iy <= iconBorder; iy++)
                            for (int ix = -iconBorder * 4; ix <= iconBorder * 4; ix += 4) {
                                int idx = currentLine + iy * stride + x + ix;
                                canvasPixels[idx] = canvasPixels[idx + 1] = canvasPixels[idx + 2] = canvasPixels[idx + 3] = 64;
                            }
                    }
                }
            }
            canvasPixels.CopyTo(canvas.Pixels);
            canvas.DrawUnscaled(icon, 0, 0);
            return canvas;
        }

        private bool disposedValue;
        protected virtual void Dispose(bool disposing) {
            if (!disposedValue) {
                if (disposing) {
                    archiveFileLinks?.Clear();
                    archiveFileLinks = null;

                    foreach (IconBitmap? bitmap in bitmapCache.Values)
                        bitmap?.Dispose();
                    bitmapCache.Clear();

                    foreach (ZipArchive zip in openedArchives)
                        zip.Dispose();
                    openedArchives.Clear();
                }
                disposedValue = true;
            }
        }
        public void Dispose() {
            // Do not change this code. Put cleanup code in 'Dispose(bool disposing)' method
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }

        private static readonly Dictionary<KeyValuePair<IconBitmap, IconBitmap>, IconBitmap> combinedBitmapDictionary = [];
        private const double qualitySizeMultiplier = 0.5;
        public static IconBitmap? CombinedQualityIcon(IconBitmap? baseIcon, IconBitmap? qualityIcon) {
            if (baseIcon is null || qualityIcon is null)
                return null;
            lock (combinedBitmapDictionary) {
                var key = new KeyValuePair<IconBitmap, IconBitmap>(baseIcon, qualityIcon);
                if (combinedBitmapDictionary.TryGetValue(key, out IconBitmap? combinedBitmap))
                    return combinedBitmap;
                var canvas = new IconBitmap(baseIcon.Width, baseIcon.Height);
                canvas.Draw(baseIcon, 0, 0, baseIcon.Width, baseIcon.Height);
                canvas.Draw(qualityIcon, (int)(baseIcon.Width * (1 - qualitySizeMultiplier)), (int)(baseIcon.Height * (1 - qualitySizeMultiplier)), (int)(baseIcon.Width * qualitySizeMultiplier), (int)(baseIcon.Height * qualitySizeMultiplier));
                combinedBitmapDictionary.Add(key, canvas);
                return canvas;
            }
        }
    }
}
