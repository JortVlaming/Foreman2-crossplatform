using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.DataCaching.DataTypes {
    public interface IModule : IDataObjectBase {
        IReadOnlyCollection<IRecipe> Recipes { get; }
        IReadOnlyCollection<IAssembler> Assemblers { get; }
        IReadOnlyCollection<IBeacon> Beacons { get; }
        IReadOnlyCollection<IRecipe>? AvailableRecipes { get; }

        IItem AssociatedItem { get; }

        double GetSpeedBonus(IQuality quality);
        double GetProductivityBonus(IQuality quality);
        double GetConsumptionBonus(IQuality quality);
        double GetPolutionBonus(IQuality quality);
        double GetQualityBonus(IQuality quality);

        double GetSpeedBonus(int qualityLevel = 0);
        double GetProductivityBonus(int qualityLevel = 0);
        double GetConsumptionBonus(int qualityLevel = 0);
        double GetPolutionBonus(int qualityLevel = 0);
        double GetQualityBonus(int qualityLevel = 0);

        string Category { get; }

        int Tier { get; }

        bool IsMissing { get; }
    }

    /// <summary>Module effects at one quality level, as reported by the game.</summary>
    public readonly record struct ModuleEffects(double Speed, double Productivity, double Consumption, double Pollution, double Quality);

    public class ModulePrototype : DataObjectBasePrototype, IModule {
        public IReadOnlyCollection<IRecipe> Recipes => _recipes;
        public IReadOnlyCollection<IAssembler> Assemblers => _assemblers;
        public IReadOnlyCollection<IBeacon> Beacons => _beacons;
        public IReadOnlyCollection<IRecipe>? AvailableRecipes { get; private set; }
        public IItem AssociatedItem => Owner.Items[Name];

        public double GetSpeedBonus(IQuality quality) { return GetSpeedBonus(quality.Level); }
        public double GetProductivityBonus(IQuality quality) { return GetProductivityBonus(quality.Level); }
        public double GetConsumptionBonus(IQuality quality) { return GetConsumptionBonus(quality.Level); }
        public double GetPolutionBonus(IQuality quality) { return GetPolutionBonus(quality.Level); }
        public double GetQualityBonus(IQuality quality) { return GetQualityBonus(quality.Level); }

        //exported per-quality values (Factorio 2.1+) win; otherwise the Factorio 2.0 rule: beneficial effects scale by +30% per level, truncated to 1%
        public double GetSpeedBonus(int qualityLevel = 0) { return _qualityEffects.TryGetValue(qualityLevel, out var e) ? e.Speed : SpeedBonus <= 0 || qualityLevel == 0 ? SpeedBonus : Math.Truncate(SpeedBonus * (1 + (qualityLevel * 0.3)) * 100) / 100; }
        public double GetProductivityBonus(int qualityLevel = 0) { return _qualityEffects.TryGetValue(qualityLevel, out var e) ? e.Productivity : ProductivityBonus <= 0 || qualityLevel == 0 ? ProductivityBonus : Math.Truncate(ProductivityBonus * (1 + (qualityLevel * 0.3)) * 100) / 100; }
        public double GetConsumptionBonus(int qualityLevel = 0) { return _qualityEffects.TryGetValue(qualityLevel, out var e) ? e.Consumption : ConsumptionBonus >= 0 || qualityLevel == 0 ? ConsumptionBonus : Math.Truncate(ConsumptionBonus * (1 + (qualityLevel * 0.3)) * 100) / 100; }
        public double GetPolutionBonus(int qualityLevel = 0) { return _qualityEffects.TryGetValue(qualityLevel, out var e) ? e.Pollution : PollutionBonus >= 0 || qualityLevel == 0 ? PollutionBonus : Math.Truncate(PollutionBonus * (1 + (qualityLevel * 0.3)) * 100) / 100; }
        public double GetQualityBonus(int qualityLevel = 0) { return _qualityEffects.TryGetValue(qualityLevel, out var e) ? e.Quality : QualityBonus <= 0 || qualityLevel == 0 ? QualityBonus : Math.Truncate(QualityBonus * (1 + (qualityLevel * 0.3)) * 100) / 100; }

        private readonly Dictionary<int, ModuleEffects> _qualityEffects = [];
        /// <summary>Sets the game-reported effects for one quality level (first value per level wins).</summary>
        internal void SetQualityEffects(int qualityLevel, ModuleEffects effects) => _qualityEffects.TryAdd(qualityLevel, effects);

        public double SpeedBonus { get; internal set; }
        public double ProductivityBonus { get; internal set; }
        public double ConsumptionBonus { get; internal set; }
        public double PollutionBonus { get; internal set; }
        public double QualityBonus { get; internal set; }

        public string Category { get; internal set; }

        public int Tier { get; set; }

        public bool IsMissing { get; private set; }
        public override bool Available { get { return AssociatedItem.Available; } set { } }

        private readonly HashSet<RecipePrototype> _recipes;
        internal HashSet<RecipePrototype> RecipesInternal => _recipes;

        private readonly HashSet<AssemblerPrototype> _assemblers;
        internal HashSet<AssemblerPrototype> AssemblersInternal => _assemblers;

        private readonly HashSet<BeaconPrototype> _beacons;
        internal HashSet<BeaconPrototype> BeaconsInternal => _beacons;

        public ModulePrototype(DataCache dCache, string name, string friendlyName, bool isMissing = false) : base(dCache, name, friendlyName, "-") {
            Enabled = true;
            IsMissing = isMissing;

            SpeedBonus = 0;
            ProductivityBonus = 0;
            ConsumptionBonus = 0;
            PollutionBonus = 0;
            QualityBonus = 0;

            Category = "";

            _recipes = [];
            _assemblers = [];
            _beacons = [];
        }

        internal void UpdateAvailabilities() {
            AvailableRecipes = new HashSet<IRecipe>(_recipes.Where(r => r.Enabled));
        }

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Module: {0}", Name); }
    }
}
