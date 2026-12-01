using Avalonia.Input;
using Avalonia.Threading;
using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman.WinForms {
    /// <summary>WinForms-compatible key codes (same numeric values as System.Windows.Forms.Keys).</summary>
    [Flags]
    public enum Keys {
        None = 0, KeyCode = 0xFFFF, Modifiers = unchecked((int)0xFFFF0000),
        Back = 8, Tab = 9, Enter = 13, Return = 13, ShiftKey = 16, ControlKey = 17, Menu = 18, Escape = 27, Space = 32,
        PageUp = 33, PageDown = 34, End = 35, Home = 36, Left = 37, Up = 38, Right = 39, Down = 40, Insert = 45, Delete = 46,
        D0 = 48, D1, D2, D3, D4, D5, D6, D7, D8, D9,
        A = 65, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        NumPad0 = 96, NumPad1, NumPad2, NumPad3, NumPad4, NumPad5, NumPad6, NumPad7, NumPad8, NumPad9,
        Multiply = 106, Add = 107, Subtract = 109, Decimal = 110, Divide = 111,
        F1 = 112, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
        LShiftKey = 160, RShiftKey = 161, LControlKey = 162, RControlKey = 163,
        Oemplus = 187, Oemcomma = 188, OemMinus = 189, OemPeriod = 190,
        Shift = 0x10000, Control = 0x20000, Alt = 0x40000,
    }

    [Flags]
    public enum MouseButtons { None = 0, Left = 0x100000, Right = 0x200000, Middle = 0x400000, XButton1 = 0x800000, XButton2 = 0x1000000 }

    public class MouseEventArgs(MouseButtons button, int clicks, int x, int y, int delta) : EventArgs {
        public MouseButtons Button { get; } = button;
        public int Clicks { get; } = clicks;
        public int X { get; } = x;
        public int Y { get; } = y;
        public int Delta { get; } = delta;
        public Point Location => new(X, Y);
    }
    public delegate void MouseEventHandler(object? sender, MouseEventArgs e);

    public class KeyEventArgs(Keys keyData) : EventArgs {
        public Keys KeyData { get; } = keyData;
        public Keys KeyCode => KeyData & Keys.KeyCode;
        public Keys Modifiers => KeyData & Keys.Modifiers;
        public int KeyValue => (int)KeyCode;
        public bool Control => (KeyData & Keys.Control) != 0;
        public bool Shift => (KeyData & Keys.Shift) != 0;
        public bool Alt => (KeyData & Keys.Alt) != 0;
        public bool Handled { get; set; }
        public bool SuppressKeyPress { get; set; }
    }
    public delegate void KeyEventHandler(object? sender, KeyEventArgs e);

    /// <summary>Replacement for the static Control.ModifierKeys / MousePosition / MouseButtons.</summary>
    public static class InputState {
        public static Keys ModifierKeys { get; internal set; }
        /// <summary>Last pointer position in main-window client coordinates ("screen" for this app).</summary>
        public static Point MousePosition { get; internal set; }
        public static MouseButtons MouseButtons { get; internal set; }

        internal static void Update(KeyModifiers mods) {
            Keys k = Keys.None;
            if (mods.HasFlag(KeyModifiers.Shift)) k |= Keys.Shift;
            if (mods.HasFlag(KeyModifiers.Control)) k |= Keys.Control;
            if (mods.HasFlag(KeyModifiers.Alt)) k |= Keys.Alt;
            ModifierKeys = k;
        }

        public static Keys MapKey(Key key) {
            if (key >= Key.A && key <= Key.Z) return Keys.A + (key - Key.A);
            if (key >= Key.D0 && key <= Key.D9) return Keys.D0 + (key - Key.D0);
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return Keys.NumPad0 + (key - Key.NumPad0);
            if (key >= Key.F1 && key <= Key.F12) return Keys.F1 + (key - Key.F1);
            return key switch {
                Key.Back => Keys.Back, Key.Tab => Keys.Tab, Key.Enter => Keys.Enter, Key.Escape => Keys.Escape,
                Key.Space => Keys.Space, Key.PageUp => Keys.PageUp, Key.PageDown => Keys.PageDown,
                Key.End => Keys.End, Key.Home => Keys.Home, Key.Left => Keys.Left, Key.Up => Keys.Up,
                Key.Right => Keys.Right, Key.Down => Keys.Down, Key.Insert => Keys.Insert, Key.Delete => Keys.Delete,
                Key.LeftShift or Key.RightShift => Keys.ShiftKey,
                Key.LeftCtrl or Key.RightCtrl => Keys.ControlKey,
                Key.LeftAlt or Key.RightAlt => Keys.Menu,
                Key.Add => Keys.Add, Key.Subtract => Keys.Subtract, Key.Multiply => Keys.Multiply, Key.Divide => Keys.Divide,
                Key.OemPlus => Keys.Oemplus, Key.OemMinus => Keys.OemMinus, Key.OemComma => Keys.Oemcomma, Key.OemPeriod => Keys.OemPeriod,
                _ => Keys.None,
            };
        }

        public static Keys ToKeyData(Key key, KeyModifiers mods) {
            Keys k = MapKey(key);
            if (mods.HasFlag(KeyModifiers.Shift)) k |= Keys.Shift;
            if (mods.HasFlag(KeyModifiers.Control)) k |= Keys.Control;
            if (mods.HasFlag(KeyModifiers.Alt)) k |= Keys.Alt;
            return k;
        }
    }

    public static class Cursors {
        public static Cursor Default { get; } = Cursor.Default;
        public static Cursor Arrow { get; } = Cursor.Default;
        public static Cursor Hand { get; } = new(StandardCursorType.Hand);
        public static Cursor SizeAll { get; } = new(StandardCursorType.SizeAll);
        public static Cursor Cross { get; } = new(StandardCursorType.Cross);
        public static Cursor SizeWE { get; } = new(StandardCursorType.SizeWestEast);
        public static Cursor SizeNS { get; } = new(StandardCursorType.SizeNorthSouth);
        public static Cursor SizeNWSE { get; } = new(StandardCursorType.TopLeftCorner);
        public static Cursor SizeNESW { get; } = new(StandardCursorType.TopRightCorner);
        public static Cursor IBeam { get; } = new(StandardCursorType.Ibeam);
        public static Cursor WaitCursor { get; } = new(StandardCursorType.Wait);
        public static Cursor No { get; } = new(StandardCursorType.No);
    }

    /// <summary>Runs async UI work synchronously by pumping a nested dispatcher frame (WinForms-style modal semantics).</summary>
    public static class UiSync {
        public static T Run<T>(Func<Task<T>> work) {
            if (!Dispatcher.UIThread.CheckAccess())
                return Dispatcher.UIThread.Invoke(() => Run(work));
            Task<T> task = work();
            if (!task.IsCompleted) {
                using var cts = new CancellationTokenSource();
                task.ContinueWith(_ => cts.Cancel(), TaskScheduler.Default);
                Dispatcher.UIThread.MainLoop(cts.Token);
            }
            return task.GetAwaiter().GetResult();
        }

        public static void Run(Func<Task> work) => Run(async () => { await work(); return true; });
    }

    /// <summary>Synchronous clipboard facade over the Avalonia clipboard.</summary>
    public static class Clipboard {
        public static Avalonia.Input.Platform.IClipboard? Instance { get; set; }

        public static void SetText(string text) {
            if (Instance is not { } cb) return;
            try { UiSync.Run(() => cb.SetTextAsync(text)); } catch (Exception ex) { DataCaching.ErrorLogging.LogException(ex, "Clipboard.SetText failed"); }
        }

        public static string GetText() {
            if (Instance is not { } cb) return string.Empty;
            try { return UiSync.Run(() => cb.GetTextAsync()) ?? string.Empty; } catch (Exception ex) {
                DataCaching.ErrorLogging.LogException(ex, "Clipboard.GetText failed");
                return string.Empty;
            }
        }

        public static bool ContainsText() => !string.IsNullOrEmpty(GetText());
    }

    /// <summary>WinForms-style timer on the UI dispatcher.</summary>
    public sealed class Timer : IDisposable {
        private readonly DispatcherTimer timer = new();
        public event EventHandler? Tick;
        public Timer() { timer.Tick += (s, e) => Tick?.Invoke(this, EventArgs.Empty); Interval = 100; }
        public int Interval { get => (int)timer.Interval.TotalMilliseconds; set => timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, value)); }
        public bool Enabled { get => timer.IsEnabled; set => timer.IsEnabled = value; }
        public void Start() => timer.Start();
        public void Stop() => timer.Stop();
        public void Dispose() => timer.Stop();
    }
}
