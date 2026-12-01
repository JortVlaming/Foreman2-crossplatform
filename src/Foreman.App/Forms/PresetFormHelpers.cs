using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Foreman {
    /// <summary>Small layout helpers shared by the preset import / compare / save file dialogs.</summary>
    internal static class PresetFormHelpers {
        /// <summary>WinForms GroupBox look-alike: titled, bordered box.</summary>
        public static Control Group(string header, Control content) {
            var panel = new StackPanel { Spacing = 6 };
            panel.Children.Add(new TextBlock { Text = header, FontWeight = FontWeight.SemiBold });
            panel.Children.Add(content);
            return new Border {
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0x80, 0x80, 0x80)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 6, 10, 10),
                Child = panel,
            };
        }

        /// <summary>A row with a stretching control and a fixed control on the right.</summary>
        public static Control RowWithButton(Control main, Control right) {
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
            Grid.SetColumn(main, 0);
            Grid.SetColumn(right, 1);
            grid.Children.Add(main);
            grid.Children.Add(right);
            return grid;
        }

        public static async Task<string?> PickFolderAsync(TopLevel owner, string title, string? startPath) {
            IStorageFolder? start = null;
            if (!string.IsNullOrEmpty(startPath) && Directory.Exists(startPath))
                start = await owner.StorageProvider.TryGetFolderFromPathAsync(startPath);
            var result = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
                Title = title,
                AllowMultiple = false,
                SuggestedStartLocation = start,
            });
            return result.FirstOrDefault()?.TryGetLocalPath();
        }
    }
}
