// TEMPORARY STUBS - replaced by the real Avalonia ports (preset import / compare / savefile load).
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.WinForms;
using System.Collections.Generic;

namespace Foreman {
    public class PresetImportForm : ModalWindow {
        public bool ImportStarted { get; private set; }
        public string? NewPresetName { get; private set; }
    }
    public class PresetComparatorForm : ModalWindow { }
    public class SaveFileLoadForm : ModalWindow {
        public SaveFileLoadForm(DataCache cache, HashSet<IDataObjectBase> enabledObjects) { }
    }
}
