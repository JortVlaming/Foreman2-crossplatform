// TEMPORARY STUB - replaced by the real Avalonia port.
using Foreman.WinForms;

namespace Foreman {
    public partial class SettingsForm : ModalWindow {
        public SettingsFormOptions Options { get; set; }
        public SettingsForm(SettingsFormOptions options, MainForm mainForm) { Options = options; }
    }
}
