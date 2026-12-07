using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using System.Collections.Generic;

namespace Foreman {
    public partial class SettingsForm {
        public class SettingsFormOptions(DataCache cache) {
            public DataCache DCache { get; private set; } = cache;

            public List<Preset>? Presets { get; set; } = [];
            public Preset? SelectedPreset { get; set; }
            public bool RequireReload { get; set; }
            public uint QualitySteps { get; set; }
            public ProductionGraphViewer.LOD LevelOfDetail { get; set; }
            public int NodeCountForSimpleView { get; set; }
            public int IconsOnlyIconSize { get; set; }
            public bool ArrowsOnLinks { get; set; }
            public bool SimplePassthroughNodes { get; set; }
            public bool DynamicLinkWidth { get; set; }
            public bool AbbreviateSciPacks { get; set; }
            public bool ShowRecipeToolTip { get; set; }
            public bool RoundAssemblerCount { get; set; }
            public bool LockedRecipeEditPanelPosition { get; set; }
            public bool FlagOUSuppliedNodes { get; set; }
            public bool FlagDarkMode { get; set; }
            public bool HideCompletedNodes { get; set; }
            public bool ShowErrorArrows { get; set; }
            public bool ShowWarningArrows { get; set; }
            public bool ShowDisconnectedArrows { get; set; }
            public bool ShowOUSuppliedArrows { get; set; }
            public AssemblerSelector.Style DefaultAssemblerStyle { get; set; }
            public ModuleSelector.Style DefaultModuleStyle { get; set; }
            public NodeDirection DefaultNodeDirection { get; set; }
            public bool SmartNodeDirection { get; set; }
            public bool EnableExtraProductivityForNonMiners { get; set; }
            public bool DevShowUnavailableItems { get; set; }
            public bool DevUseRecipeBWFilters { get; set; }

            public double SolverLowPriorityPower { get; set; }
            public double SolverPullConsumerNodesPower { get; set; }
            public bool SolverPullConsumerNodes { get; set; }

            public HashSet<IDataObjectBase> EnabledObjects { get; set; } = [];
        }
    }
}
