using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Foreman.DataCaching.DataTypes;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using AvBitmap = Avalonia.Media.Imaging.Bitmap;

namespace Foreman.Controls {
    /// <summary>One row of a <see cref="DataObjectCheckedListBox"/>: a data object with a check state, icon and availability colouring.</summary>
    public sealed class DataObjectListItem(IDataObjectBase dataObject, AvBitmap? icon, bool isChecked) : INotifyPropertyChanged {
        public IDataObjectBase DataObject { get; } = dataObject;
        public AvBitmap? Icon { get; } = icon;
        public string Text => DataObject.FriendlyName;
        public bool Available => DataObject.Available;

        private bool isChecked = isChecked;
        public bool IsChecked {
            get => isChecked;
            set {
                if (isChecked == value) return;
                isChecked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public override string ToString() => Text;
    }

    /// <summary>
    /// Avalonia replacement for the WinForms owner-drawn checked list box / virtual check list views used by the settings dialog:
    /// a virtualized multi-select <see cref="ListBox"/> whose rows are CheckBox + icon + name, with unavailable objects shown on a pink background.
    /// Toggling the check box of a selected row applies the new state to every selected row (same as the original list views);
    /// Space toggles the selected rows.
    /// </summary>
    public class DataObjectCheckedListBox : ListBox {
        public static readonly IBrush AvailableObjectBrush = Brushes.Transparent;
        public static readonly IBrush UnavailableObjectBrush = Brushes.Pink;

        protected override Type StyleKeyOverride => typeof(ListBox);

        /// <summary>Raised whenever rows change check state through user interaction.</summary>
        public event Action<IReadOnlyList<DataObjectListItem>>? ItemsCheckChanged;

        /// <summary>Optional factory for row tooltips (called lazily when the tooltip opens).</summary>
        public Func<IDataObjectBase, Control?>? ToolTipFactory { get; set; }

        public DataObjectCheckedListBox() {
            SelectionMode = SelectionMode.Multiple;
            //compact rows (Fluent ListBoxItem defaults are touch-sized)
            Styles.Add(new Avalonia.Styling.Style(x => x.OfType<ListBoxItem>()) {
                Setters = { new Avalonia.Styling.Setter(ListBoxItem.PaddingProperty, new Thickness(4, 1)), new Avalonia.Styling.Setter(MinHeightProperty, 0.0) },
            });
            ItemTemplate = new FuncDataTemplate<DataObjectListItem>((item, _) => BuildRow(), supportsRecycling: true);
            AddHandler(KeyDownEvent, OnListKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }

        private Control BuildRow() {
            var check = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 4, 0), MinWidth = 0, MinHeight = 0, Padding = new Thickness(0) };
            check.Bind(CheckBox.IsCheckedProperty, new Binding(nameof(DataObjectListItem.IsChecked), BindingMode.OneWay));
            check.IsCheckedChanged += (s, e) => {
                if (check.DataContext is not DataObjectListItem item || check.IsChecked == item.IsChecked)
                    return; //binding update (not a user click)
                SetChecked(item, check.IsChecked == true);
            };

            var image = new Image { Width = 24, Height = 24, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            image.Bind(Image.SourceProperty, new Binding(nameof(DataObjectListItem.Icon)));
            var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            text.Bind(TextBlock.TextProperty, new Binding(nameof(DataObjectListItem.Text)));

            var row = new DockPanel { Background = AvailableObjectBrush };
            DockPanel.SetDock(check, Dock.Left);
            DockPanel.SetDock(image, Dock.Left);
            row.Children.Add(check);
            row.Children.Add(image);
            row.Children.Add(text);

            row.DataContextChanged += (s, e) => {
                bool unavailable = row.DataContext is DataObjectListItem { Available: false };
                row.Background = unavailable ? UnavailableObjectBrush : AvailableObjectBrush;
                if (unavailable) text.Foreground = Brushes.Black; else text.ClearValue(TextBlock.ForegroundProperty);
                if (ToolTipFactory is not null && row.DataContext is DataObjectListItem dli)
                    ToolTip.SetTip(row, new LazyTip(() => ToolTipFactory(dli.DataObject)));
                else
                    ToolTip.SetTip(row, null);
            };
            return row;
        }

        /// <summary>Applies a user check-state change to the given row (and to all selected rows if that row is part of the selection).</summary>
        private void SetChecked(DataObjectListItem item, bool value) {
            List<DataObjectListItem> targets = SelectedItems is not null && SelectedItems.Contains(item)
                ? [.. SelectedItems.OfType<DataObjectListItem>()]
                : [item];
            foreach (DataObjectListItem target in targets)
                target.IsChecked = value;
            ItemsCheckChanged?.Invoke(targets);
        }

        private void OnListKeyDown(object? sender, KeyEventArgs e) {
            if (e.Key == Key.Space && e.Source is not TextBox) {
                var selected = SelectedItems?.OfType<DataObjectListItem>().ToList() ?? [];
                if (selected.Count > 0) {
                    SetChecked(selected[0], !selected[0].IsChecked);
                    e.Handled = true;
                }
            }
        }

        /// <summary>Tooltip content created only when first shown (avoids rendering hundreds of recipe tooltips up front).</summary>
        private sealed class LazyTip(Func<Control?> factory) : Decorator {
            protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
                Child ??= factory() ?? new TextBlock();
                base.OnAttachedToVisualTree(e);
            }
        }
    }
}
