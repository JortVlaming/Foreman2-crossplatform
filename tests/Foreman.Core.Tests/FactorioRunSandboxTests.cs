using Foreman;
using ForemanTest.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;

namespace ForemanTest {
    [TestClass]
    public class FactorioRunSandboxTests : ForemanTestBase {
        [TestMethod]
        public void BuildConfigIni_ReplacesPathSectionAndKeepsOtherSettings() {
            string user = "; version=13\r\n[path]\r\nread-data=__PATH__system-read-data__\r\nwrite-data=__PATH__system-write-data__\r\n\r\n[general]\r\nlocale=de\r\n";
            string result = FactorioRunSandbox.BuildConfigIni(user, "/inst/data", "/tmp/sb/write");
            string[] lines = result.Split('\n');
            CollectionAssert.Contains(lines, "read-data=/inst/data");
            CollectionAssert.Contains(lines, "write-data=/tmp/sb/write");
            CollectionAssert.Contains(lines, "locale=de");
            Assert.AreEqual(1, lines.Count(l => l.StartsWith("write-data", StringComparison.Ordinal)));
            Assert.AreEqual(1, lines.Count(l => l.StartsWith("read-data", StringComparison.Ordinal)));
        }

        [TestMethod]
        public void BundledModCopy_PatchesFactorioVersionToInstalledMinor() {
            string root = Path.Combine(Path.GetTempPath(), "foreman-bundled-test-" + Guid.NewGuid().ToString("N"));
            string originalStartup = AppPaths.StartupPath;
            try {
                Directory.CreateDirectory(Path.Combine(root, "app", "Mods", "foremanexport_2.0.0"));
                File.WriteAllText(Path.Combine(root, "app", "Mods", "foremanexport_2.0.0", "info.json"), "{\"name\":\"foremanexport\",\"version\":\"2.0.0\",\"factorio_version\":\"2.0\"}");
                AppPaths.StartupPath = Path.Combine(root, "app");
                FactorioBundledModHelper.CopyToModsFolder("foremanexport_2.0.0", Path.Combine(root, "mods"), new Version(2, 1, 25), "info.json");
                string copied = File.ReadAllText(Path.Combine(root, "mods", "foremanexport_2.0.0", "info.json"));
                StringAssert.Contains(copied, "\"2.1\"");
                StringAssert.Contains(File.ReadAllText(Path.Combine(root, "app", "Mods", "foremanexport_2.0.0", "info.json")), "\"2.0\"", "bundled original untouched");
            } finally {
                AppPaths.StartupPath = originalStartup;
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void BuildConfigIni_WithoutUserConfig_CreatesPathSection() {
            string result = FactorioRunSandbox.BuildConfigIni("", "/inst/data", "/w");
            StringAssert.StartsWith(result, "[path]\nread-data=/inst/data\nwrite-data=/w\n");
        }

        [TestMethod]
        public void Sandbox_MirrorsModsWithoutTouchingOriginals_AndCleansUp() {
            if (OperatingSystem.IsWindows())
                Assert.Inconclusive("symlink based sandbox is used on Unix only");
            string root = Path.Combine(Path.GetTempPath(), "foreman-sandbox-test-" + Guid.NewGuid().ToString("N"));
            string userMods = Path.Combine(root, "mods");
            try {
                Directory.CreateDirectory(Path.Combine(userMods, "folder-mod_1.0.0"));
                File.WriteAllText(Path.Combine(userMods, "folder-mod_1.0.0", "info.json"), "{}");
                File.WriteAllText(Path.Combine(userMods, "zip-mod_1.0.0.zip"), "zip");
                File.WriteAllText(Path.Combine(userMods, "mod-list.json"), "{\"mods\":[{\"name\":\"base\",\"enabled\":true}]}");
                File.WriteAllText(Path.Combine(userMods, "mod-settings.dat"), "settings");
                Directory.CreateDirectory(Path.Combine(userMods, "foremanexport_2.0.0")); //stale copy - must be skipped
                string userConfig = Path.Combine(root, "config.ini");
                File.WriteAllText(userConfig, "[path]\nwrite-data=__PATH__system-write-data__\n[general]\nlocale=fr\n");

                string sandboxRoot;
                using (var sandbox = FactorioRunSandbox.Create("/inst/data", userMods, userConfig, "foremanexport")) {
                    sandboxRoot = sandbox.Root;
                    Assert.IsTrue(new DirectoryInfo(Path.Combine(sandbox.ModsPath, "folder-mod_1.0.0")).LinkTarget is not null);
                    Assert.IsTrue(new FileInfo(Path.Combine(sandbox.ModsPath, "zip-mod_1.0.0.zip")).LinkTarget is not null);
                    Assert.IsFalse(Directory.Exists(Path.Combine(sandbox.ModsPath, "foremanexport_2.0.0")));
                    Assert.IsNull(new FileInfo(Path.Combine(sandbox.ModsPath, "mod-list.json")).LinkTarget, "mod-list.json must be a copy");

                    //editing the sandbox mod list must not change the user's one
                    FactorioModListHelper.SetModState(sandbox.ModsPath, "foremanexport", enabled: true);
                    StringAssert.Contains(File.ReadAllText(Path.Combine(sandbox.ModsPath, "mod-list.json")), "foremanexport");
                    Assert.IsFalse(File.ReadAllText(Path.Combine(userMods, "mod-list.json")).Contains("foremanexport", StringComparison.Ordinal));

                    string ini = File.ReadAllText(sandbox.ConfigIniPath);
                    StringAssert.Contains(ini, "write-data=" + sandbox.WriteDataPath);
                    StringAssert.Contains(ini, "read-data=/inst/data");
                    StringAssert.Contains(ini, "locale=fr");
                    CollectionAssert.AreEqual(new[] { "--config", sandbox.ConfigIniPath, "--mod-directory", sandbox.ModsPath }, sandbox.BaseArguments.ToArray());
                }

                Assert.IsFalse(Directory.Exists(sandboxRoot), "sandbox folder must be removed");
                Assert.IsTrue(File.Exists(Path.Combine(userMods, "folder-mod_1.0.0", "info.json")), "symlink targets must survive cleanup");
                Assert.IsTrue(File.Exists(Path.Combine(userMods, "zip-mod_1.0.0.zip")));
                Assert.IsTrue(File.Exists(Path.Combine(userMods, "mod-settings.dat")));
            } finally {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }
    }
}
