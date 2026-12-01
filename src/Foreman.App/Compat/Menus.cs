using Avalonia.Controls;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DPoint = System.Drawing.Point;

namespace Foreman.WinForms {
    public abstract class ToolStripItem : IDisposable {
        public void Dispose() { }
        public string Text { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public bool Visible { get; set; } = true;
        public string? ToolTipText { get; set; }
        public object? Tag { get; set; }
        internal abstract Control Build(ContextMenuStrip owner);
    }

    public sealed class ToolStripSeparator : ToolStripItem {
        internal override Control Build(ContextMenuStrip owner) => new Separator();
    }

    public class ToolStripMenuItem : ToolStripItem {
        public event EventHandler? Click;
        public event EventHandler? CheckedChanged;
        public bool Checked { get; set; }
        public bool CheckOnClick { get; set; }
        public IconBitmap? Image { get; set; }
        public ToolStripItemCollection DropDownItems { get; } = [];

        public ToolStripMenuItem() { }
        public ToolStripMenuItem(string text) { Text = text; }
        public ToolStripMenuItem(string text, IconBitmap? image) { Text = text; Image = image; }
        public ToolStripMenuItem(string text, IconBitmap? image, EventHandler? onClick) { Text = text; Image = image; if (onClick != null) Click += onClick; }
        public ToolStripMenuItem(string text, IconBitmap? image, params ToolStripItem[] dropDownItems) { Text = text; Image = image; DropDownItems.AddRange(dropDownItems); }

        public void PerformClick() {
            if (CheckOnClick) { Checked = !Checked; CheckedChanged?.Invoke(this, EventArgs.Empty); }
            Click?.Invoke(this, EventArgs.Empty);
        }

        internal override Control Build(ContextMenuStrip owner) {
            var mi = new MenuItem {
                Header = Text.Replace("&&", "\u0001").Replace("&", "_").Replace("\u0001", "&"),
                IsEnabled = Enabled,
                IsVisible = Visible,
            };
            if (ToolTipText is not null) ToolTip.SetTip(mi, ToolTipText);
            if (CheckOnClick || Checked) {
                mi.ToggleType = MenuItemToggleType.CheckBox;
                mi.IsChecked = Checked;
                // keep the menu open for checkbox items, like WinForms does when CheckOnClick items live in a menu with other actions
                if (CheckOnClick) mi.StaysOpenOnClick = true;
            }
            if (Image is not null) mi.Icon = new Image { Source = IconImages.ToAvalonia(Image), Width = 16, Height = 16 };
            if (DropDownItems.Count > 0) {
                foreach (var child in DropDownItems) mi.Items.Add(child.Build(owner));
            } else {
                mi.Click += (s, e) => {
                    PerformClick();
                    if (CheckOnClick) mi.IsChecked = Checked;
                };
            }
            return mi;
        }
    }

    public sealed class ToolStripItemCollection : Collection<ToolStripItem> {
        public void AddRange(IEnumerable<ToolStripItem> items) { foreach (var i in items) Add(i); }
        public ToolStripMenuItem Add(string text) { var mi = new ToolStripMenuItem(text); Add(mi); return mi; }
    }

    public sealed class ToolStripDropDownClosingEventArgs : System.ComponentModel.CancelEventArgs { }

    /// <summary>WinForms ContextMenuStrip facade built on an Avalonia ContextMenu.</summary>
    public sealed class ContextMenuStrip : IDisposable {
        private ContextMenu? menu;
        public ToolStripItemCollection Items { get; } = [];
        public bool ShowCheckMargin { get; set; }
        public bool ShowImageMargin { get; set; } = true;
        public bool Visible => menu?.IsOpen == true;
        public event EventHandler<ToolStripDropDownClosingEventArgs>? Closing;
        public event EventHandler? Closed;

        public void Show(Control target, DPoint location) {
            if (menu is not null) {
                var old = menu;
                menu = null;
                old.Closed -= OnMenuClosed;
                if (old.IsOpen) old.Close();
            }
            menu = new ContextMenu {
                Placement = PlacementMode.Pointer,
                PlacementTarget = target,
            };
            foreach (var item in Items) {
                if (!item.Visible) continue;
                menu.Items.Add(item.Build(this));
            }
            menu.Closed += OnMenuClosed;
            if (menu.Items.Count == 0) return;
            menu.Open(target);
        }

        private void OnMenuClosed(object? sender, Avalonia.Interactivity.RoutedEventArgs e) {
            if (sender is ContextMenu m) m.Closed -= OnMenuClosed;
            if (ReferenceEquals(sender, menu)) menu = null;
            Closing?.Invoke(this, new ToolStripDropDownClosingEventArgs());
            Closed?.Invoke(this, EventArgs.Empty);
        }

        public void Close() {
            if (menu?.IsOpen == true) menu.Close();
            menu = null;
        }

        public void Dispose() => Close();
    }
}
