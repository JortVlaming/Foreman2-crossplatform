using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.DataCaching.Loading;
using Foreman.Models;
using ForemanTest.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace ForemanTest {
    /// <summary>
    /// Factorio 2.1 export (foremanexport v2) loading. The fixture is a trimmed excerpt of a real vanilla + Space Age
    /// export from Factorio 2.1.25 (assets/Factorio 2.1 Export Excerpt.pjson).
    /// </summary>
    [TestClass]
    public class Factorio21ExportTests : ForemanTestBase {
        private const string PresetName = "Factorio 2.1 Export Excerpt";

        private static async Task<DataCache> LoadFixtureAsync() {
            string presetsDir = Path.Combine(AppContext.BaseDirectory, "Presets");
            Directory.CreateDirectory(presetsDir);
            File.Copy(TestAssets.ResolvePath(PresetName + ".pjson"), Path.Combine(presetsDir, PresetName + ".pjson"), overwrite: true);
            var cache = new DataCache(filterRecipes: false);
            await cache.LoadAllData(new Preset(PresetName, false, false), NullProgress.Instance, loadIcons: false);
            return cache;
        }

        [TestMethod]
        public async Task Fixture_LoadsAsCurrentExportVersion() {
            DataCache cache = await LoadFixtureAsync();
            Assert.AreEqual(PresetExportFormat.CurrentVersion, cache.Version);
            Assert.IsFalse(PresetExportFormat.IsOutdated(cache));
            Assert.IsTrue(cache.Recipes.ContainsKey("electronic-circuit"));
            Assert.IsTrue(cache.Assemblers.ContainsKey("electromagnetic-plant"));
        }

        [TestMethod]
        public async Task MultiCategoryRecipe_IsCraftableInEveryMatchingMachine() {
            //2.1 electronic-circuit: categories = { "crafting", "electromagnetics" } (2.0: category "electronics")
            DataCache cache = await LoadFixtureAsync();
            var machines = cache.Recipes["electronic-circuit"].Assemblers.Select(a => a.Name).ToHashSet();
            Assert.Contains("assembling-machine-1", machines);
            Assert.Contains("assembling-machine-2", machines);
            Assert.Contains("electromagnetic-plant", machines);
            Assert.DoesNotContain("centrifuge", machines);
        }

        [TestMethod]
        public async Task SharedProbabilityProducts_UseExpectedAmounts() {
            //uranium-processing uses shared_probability {0, 0.007} / {0.007, 1} in 2.1
            DataCache cache = await LoadFixtureAsync();
            IRecipe recipe = cache.Recipes["uranium-processing"];
            Assert.AreEqual(0.007, recipe.ProductSet[cache.Items["uranium-235"]], 1e-9);
            Assert.AreEqual(0.993, recipe.ProductSet[cache.Items["uranium-238"]], 1e-9);
        }

        [TestMethod]
        public async Task Qualities_KeepNextAndChainProbability() {
            DataCache cache = await LoadFixtureAsync();
            IQuality normal = cache.Qualities["normal"];
            Assert.AreEqual(1, normal.NextProbability, 1e-9);
            Assert.AreEqual(0.1, normal.ChainProbability, 1e-6);
            Assert.AreEqual("uncommon", normal.NextQuality?.Name);
        }

        [TestMethod]
        public async Task Modules_UseGameReportedQualityEffects() {
            //2.1: quality effects are 10x smaller than in 2.0 and have 0.01% resolution, so the old 1%-truncated formula is wrong
            DataCache cache = await LoadFixtureAsync();
            IModule quality3 = cache.Modules["quality-module-3"];
            Assert.AreEqual(0.025, quality3.GetQualityBonus(cache.Qualities["normal"]), 1e-9);
            Assert.AreEqual(0.0325, quality3.GetQualityBonus(cache.Qualities["uncommon"]), 1e-9);
            Assert.AreEqual(0.0625, quality3.GetQualityBonus(cache.Qualities["legendary"]), 1e-9);
            Assert.AreEqual(-0.05, quality3.GetSpeedBonus(cache.Qualities["legendary"]), 1e-9);

            IModule productivity = cache.Modules["productivity-module"];
            Assert.AreEqual(0.052, productivity.GetProductivityBonus(cache.Qualities["uncommon"]), 1e-9);
        }

        [TestMethod]
        public async Task Generators_AndOffshorePump_KeepTheir20Values() {
            //2.1 removed fluid_usage_per_tick / max_power_output / pumping_speed reads and the fluid box temperature limits
            JsonObject json = PresetJson.ParseObject(File.ReadAllText(TestAssets.ResolvePath(PresetName + ".pjson")));
            JsonNode steamEngine = PresetJson.EnumerateArray(json, "entities").First(e => PresetJson.GetString(e, "name") == "steam-engine");
            Assert.AreEqual(30, PresetJson.GetDouble(steamEngine, "fluid_usage_per_sec"));
            Assert.AreEqual(900000, PresetJson.GetDouble(steamEngine, "max_power_output"));
            Assert.AreEqual(100, PresetJson.GetDouble(steamEngine, "minimum_temperature"));
            JsonNode pump = PresetJson.EnumerateArray(json, "entities").First(e => PresetJson.GetString(e, "name") == "offshore-pump");
            Assert.AreEqual(20, PresetJson.GetDouble(pump, "speed"));

            DataCache cache = await LoadFixtureAsync();
            Assert.IsTrue(cache.Items["coal"].FuelsEntities.Any(e => e.Name == "stone-furnace"));
        }

        [TestMethod]
        public async Task QualityModules_FollowChainProbabilityForLaterSteps() {
            DataCache cache = await LoadFixtureAsync();
            IQuality normal = cache.Qualities["normal"];
            IQuality legendary = cache.Qualities["legendary"];
            foreach (QualityPrototype q in cache.Qualities.Values.Cast<QualityPrototype>()) {
                q.Enabled = true;
                q.Available = true; //the excerpt has no technologies that unlock the qualities
            }
            var graph = new ProductionGraph { DefaultAssemblerQuality = normal, MaxQualitySteps = 10 };
            var node = graph.CreateRecipeNode(new RecipeQualityPair(cache.Recipes["copper-cable"], normal), new Point(0, 0));
            node.AssemblerModulesClear();
            var module = new ModuleQualityPair(cache.Modules["quality-module-3"], legendary);
            node.AssemblerModulesAdd(module);
            node.AssemblerModulesAdd(module);
            node.UpdateInputsAndOutputs(true);

            Assert.AreEqual(0.125, node.GetQualityMultiplier(), 1e-9);
            IItem cable = cache.Items["copper-cable"];
            double total = node.Outputs.Sum(o => node.outputRateFor(o));
            double At(string quality) => node.outputRateFor(new ItemQualityPair(cable, cache.Qualities[quality])) / total;
            //first step uses next_probability (1), every later step chain_probability (0.1)
            Assert.AreEqual(1 - 0.125, At("normal"), 1e-9);
            Assert.AreEqual(0.125 - 0.0125, At("uncommon"), 1e-9);
            Assert.AreEqual(0.0125 - 0.00125, At("rare"), 1e-9);
            Assert.AreEqual(0.00125 - 0.000125, At("epic"), 1e-9);
            Assert.AreEqual(0.000125, At("legendary"), 1e-9);
        }

        [TestMethod]
        public void Quality_WithoutChainProbability_UsesNextProbability() {
            //2.0 exports (v1) have no chain_probability: next_probability is used for every step, as before
            var cache = new DataCache(filterRecipes: false);
            DataCacheStore store = TestDataCacheHelper.RequireStore(cache);
            var loader = new PresetDataLoader(cache, store, new PresetLoadSession());
            loader.ProcessQuality(new JsonObject {
                ["name"] = "test-quality", ["localised_name"] = "Test", ["order"] = "a", ["icon_name"] = "icon.q.test-quality",
                ["hidden"] = false, ["level"] = 1, ["beacon_power_multiplier"] = 1, ["mining_drill_resource_drain_multiplier"] = 1,
                ["next_probability"] = 0.1, ["next"] = "rare"
            }, []);
            IQuality quality = cache.Qualities["test-quality"];
            Assert.AreEqual(0.1, quality.NextProbability, 1e-9);
            Assert.AreEqual(0.1, quality.ChainProbability, 1e-9);
        }

        [TestMethod]
        public void Module_WithoutQualityEffects_UsesLegacyFormula() {
            var module = new ModulePrototype(new DataCache(filterRecipes: false), "legacy-module", "Legacy") { QualityBonus = 0.1, SpeedBonus = -0.05 };
            Assert.AreEqual(0.13, module.GetQualityBonus(1), 1e-9);
            Assert.AreEqual(-0.05, module.GetSpeedBonus(5), 1e-9);
        }

        [TestMethod]
        public void ItemFuelCategories_AcceptListAndLegacySingleValue() {
            CollectionAssert.AreEqual(new[] { "chemical", "nuclear" },
                PresetDataLoader.CollectItemFuelCategories(new JsonObject { ["fuel_category"] = "chemical", ["fuel_categories"] = new JsonArray("chemical", "nuclear") }));
            CollectionAssert.AreEqual(new[] { "chemical" },
                PresetDataLoader.CollectItemFuelCategories(new JsonObject { ["fuel_category"] = "chemical" }));
            Assert.IsEmpty(PresetDataLoader.CollectItemFuelCategories(new JsonObject { ["name"] = "iron-plate" }));
        }

        [TestMethod]
        public void IconCacheProcessor_TreatsModsInTheDataFolderAsBuiltIn() {
            string dataPath = Path.Combine(Path.GetTempPath(), "foreman-test-data-" + Guid.NewGuid().ToString("N"));
            try {
                Directory.CreateDirectory(Path.Combine(dataPath, "recycler"));
                File.WriteAllText(Path.Combine(dataPath, "recycler", "info.json"), "{}");
                Assert.IsTrue(IconCacheProcessor.IsBuiltInMod("recycler", dataPath));
                Assert.IsTrue(IconCacheProcessor.IsBuiltInMod("space-age", dataPath));
                Assert.IsFalse(IconCacheProcessor.IsBuiltInMod("some-user-mod", dataPath));
            } finally {
                Directory.Delete(dataPath, recursive: true);
            }
        }
    }
}
