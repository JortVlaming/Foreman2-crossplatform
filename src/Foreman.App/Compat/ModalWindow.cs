using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Foreman.WinForms {
    /// <summary>
    /// Avalonia window with WinForms-like modal semantics: setting <see cref="DialogResult"/> closes the window,
    /// and <see cref="ShowModal"/> blocks (nested dispatcher loop) until it closes.
    /// </summary>
    public class ModalWindow : Window {
        private DialogResult dialogResult = DialogResult.None;
        private bool closingFromResult;

        /// <summary>The application's main window; used as the default owner for dialogs.</summary>
        public static Window? MainWindowRef { get; set; }

        public ModalWindow() {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            CanResize = true;
            ShowInTaskbar = false;
            Icon = MainWindowRef?.Icon;
        }

        public DialogResult DialogResult {
            get => dialogResult;
            set {
                dialogResult = value;
                if (value != DialogResult.None && IsVisible && !closingFromResult) {
                    closingFromResult = true;
                    Close(value);
                }
            }
        }

        public Task<DialogResult> ShowModalAsync(Window? owner = null) {
            owner ??= ActiveOwner();
            if (owner is null) {
                var tcs = new TaskCompletionSource<DialogResult>();
                Closed += (s, e) => tcs.TrySetResult(dialogResult == DialogResult.None ? DialogResult.Cancel : dialogResult);
                Show();
                return tcs.Task;
            }
            return ShowDialog<DialogResult>(owner).ContinueWith(t => dialogResult == DialogResult.None ? DialogResult.Cancel : dialogResult,
                TaskScheduler.FromCurrentSynchronizationContext());
        }

        public DialogResult ShowModal(Window? owner = null) => UiSync.Run(() => ShowModalAsync(owner));

        public static Window? ActiveOwner() {
            if (Avalonia.Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime life)
                return life.Windows.LastOrDefault(w => w.IsActive && w.IsVisible) ?? MainWindowRef;
            return MainWindowRef;
        }
    }

    /// <summary>Simple message box used by <see cref="UserMessages"/>.</summary>
    public sealed class MessageBoxWindow : ModalWindow {
        public MessageBoxWindow(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) {
            Title = string.IsNullOrEmpty(caption) ? "Foreman 2" : caption;
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            MinWidth = 320;
            MaxWidth = 720;

            var panel = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 16 };
            var body = new DockPanel();
            string? glyph = icon switch {
                MessageBoxIcon.Error => "⛔", MessageBoxIcon.Warning => "⚠", MessageBoxIcon.Question => "❓", MessageBoxIcon.Information => "ℹ", _ => null,
            };
            if (glyph is not null) {
                var g = new TextBlock { Text = glyph, FontSize = 28, Margin = new Avalonia.Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(g, Dock.Left);
                body.Children.Add(g);
            }
            body.Children.Add(new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(body);

            var buttonRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            void Add(string label, DialogResult r, bool isDefault = false, bool isCancel = false) {
                var b = new Button { Content = label, MinWidth = 80, IsDefault = isDefault, IsCancel = isCancel, HorizontalContentAlignment = HorizontalAlignment.Center };
                b.Click += (s, e) => DialogResult = r;
                buttonRow.Children.Add(b);
            }
            switch (buttons) {
                case MessageBoxButtons.OKCancel: Add("OK", DialogResult.OK, true); Add("Cancel", DialogResult.Cancel, isCancel: true); break;
                case MessageBoxButtons.YesNo: Add("Yes", DialogResult.Yes, true); Add("No", DialogResult.No, isCancel: true); break;
                case MessageBoxButtons.YesNoCancel: Add("Yes", DialogResult.Yes, true); Add("No", DialogResult.No); Add("Cancel", DialogResult.Cancel, isCancel: true); break;
                case MessageBoxButtons.RetryCancel: Add("Retry", DialogResult.Retry, true); Add("Cancel", DialogResult.Cancel, isCancel: true); break;
                case MessageBoxButtons.AbortRetryIgnore: Add("Abort", DialogResult.Abort); Add("Retry", DialogResult.Retry, true); Add("Ignore", DialogResult.Ignore); break;
                default: Add("OK", DialogResult.OK, true, true); break;
            }
            panel.Children.Add(buttonRow);
            Content = panel;
        }

        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) {
            if (!Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) //called from worker threads (e.g. preset import) - windows must be created on the UI thread
                return Avalonia.Threading.Dispatcher.UIThread.Invoke(() => Show(text, caption, buttons, icon));
            var w = new MessageBoxWindow(text, caption, buttons, icon);
            DialogResult r = w.ShowModal();
            if (r == DialogResult.Cancel && buttons is MessageBoxButtons.YesNo) r = DialogResult.No;
            return r;
        }
    }
}
