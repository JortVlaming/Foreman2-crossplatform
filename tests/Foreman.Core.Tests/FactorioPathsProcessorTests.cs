using Foreman;
using Foreman.DataCaching;
using ForemanTest.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace ForemanTest {
    /// <summary>Factorio install / user data discovery on Linux (fake installs in a temp folder).</summary>
    [TestClass]
    public class FactorioPathsProcessorTests : ForemanTestBase {
        private string root = "";
        private string originalHome = "";

        [TestInitialize]
        public void Setup() {
            root = Path.Combine(Path.GetTempPath(), "foreman-paths-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            originalHome = FactorioPathsProcessor.HomeDirectory;
            FactorioPathsProcessor.HomeDirectory = Path.Combine(root, "home");
            Directory.CreateDirectory(FactorioPathsProcessor.HomeDirectory);
        }

        [TestCleanup]
        public void Cleanup() {
            FactorioPathsProcessor.HomeDirectory = originalHome;
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }

        private static void SkipOnWindows() {
            if (OperatingSystem.IsWindows())
                Assert.Inconclusive("Linux path layout test");
        }

        private static string Home => FactorioPathsProcessor.HomeDirectory;

        private static string CreateFakeInstall(string dir, string version = "2.0.72", bool useSystemDirs = true) {
            Directory.CreateDirectory(Path.Combine(dir, "bin", "x64"));
            File.WriteAllText(Path.Combine(dir, "bin", "x64", FactorioPathsProcessor.ExecutableFileName), "#!/bin/sh\n");
            Directory.CreateDirectory(Path.Combine(dir, "data", "base"));
            File.WriteAllText(Path.Combine(dir, "data", "base", "info.json"), "{\"name\":\"base\",\"version\":\"" + version + "\"}");
            File.WriteAllText(Path.Combine(dir, "config-path.cfg"),
                "config-path=__PATH__system-write-data__/config\n#comment\nuse-system-read-write-data-directories=" + (useSystemDirs ? "true" : "false") + "\n");
            return dir;
        }

        [TestMethod]
        public void ExecutablePath_UsesPlatformName() {
            string exe = FactorioPathsProcessor.GetExecutablePath(Path.Combine("x", "Factorio"));
            Assert.AreEqual(OperatingSystem.IsWindows() ? "factorio.exe" : "factorio", Path.GetFileName(exe));
            Assert.AreEqual("x64", Path.GetFileName(Path.GetDirectoryName(exe)));
        }

        [TestMethod]
        public void FindsNativeAndFlatpakSteamInstalls() {
            SkipOnWindows();
            string native = CreateFakeInstall(Path.Combine(Home, ".local", "share", "Steam", "steamapps", "common", "Factorio"));
            string flatpak = CreateFakeInstall(Path.Combine(Home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam", "steamapps", "common", "Factorio"));

            var found = FactorioPathsProcessor.GetFactorioInstallLocations();
            CollectionAssert.Contains(found, native);
            CollectionAssert.Contains(found, flatpak);
        }

        [TestMethod]
        public void FindsSteamLibraryFromLibraryFoldersVdf_AndDeduplicatesSymlinkedRoots() {
            SkipOnWindows();
            string steamRoot = Path.Combine(Home, ".local", "share", "Steam");
            string library = Path.Combine(root, "games-disk", "SteamLibrary");
            string install = CreateFakeInstall(Path.Combine(library, "steamapps", "common", "Factorio"));
            Directory.CreateDirectory(Path.Combine(steamRoot, "steamapps"));
            File.WriteAllText(Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + steamRoot + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + library + "\"\n\t}\n}\n");
            //~/.steam/steam is usually a symlink to ~/.local/share/Steam - must not produce duplicates
            Directory.CreateDirectory(Path.Combine(Home, ".steam"));
            Directory.CreateSymbolicLink(Path.Combine(Home, ".steam", "steam"), steamRoot);

            var found = FactorioPathsProcessor.GetFactorioInstallLocations().FindAll(p => p.StartsWith(root, StringComparison.Ordinal));
            Assert.AreEqual(1, found.Count, string.Join(", ", found));
            Assert.AreEqual(install, found[0]);
        }

        [TestMethod]
        public void FindsStandaloneInstallInHome_AndFromFactorioLog() {
            SkipOnWindows();
            string tarball = CreateFakeInstall(Path.Combine(Home, "factorio"), useSystemDirs: false);
            string elsewhere = CreateFakeInstall(Path.Combine(root, "opt-games", "factorio-2"));
            Directory.CreateDirectory(Path.Combine(Home, ".factorio"));
            File.WriteAllText(Path.Combine(Home, ".factorio", "factorio-current.log"),
                "   0.000 2026-01-01; Factorio 2.0.72 (build 1, linux64, full)\n   0.000 Binaries path: " + Path.Combine(elsewhere, "bin") + "\n");

            var found = FactorioPathsProcessor.GetFactorioInstallLocations();
            CollectionAssert.Contains(found, tarball);
            CollectionAssert.Contains(found, elsewhere);
        }

        [TestMethod]
        public void UserPath_SystemDirectories_IsDotFactorio() {
            SkipOnWindows();
            string install = CreateFakeInstall(Path.Combine(root, "steam-factorio"));
            string dotFactorio = Path.Combine(Home, ".factorio");
            Directory.CreateDirectory(Path.Combine(dotFactorio, "config"));
            File.WriteAllText(Path.Combine(dotFactorio, "config", "config.ini"),
                "; version=13\n[path]\nread-data=__PATH__system-read-data__\nwrite-data=__PATH__system-write-data__\n\n[general]\nlocale=auto\n");

            Assert.AreEqual(dotFactorio, FactorioPathsProcessor.GetFactorioUserPath(install));
            Assert.AreEqual(Path.Combine(dotFactorio, "config", "config.ini"), FactorioPathsProcessor.GetConfigIniPath(install));
            Assert.AreEqual(Path.Combine(install, "data"), FactorioPathsProcessor.GetFactorioReadDataPath(install));
        }

        [TestMethod]
        public void UserPath_PortableTarball_IsInstallFolder() {
            SkipOnWindows();
            string install = CreateFakeInstall(Path.Combine(Home, "factorio"), useSystemDirs: false);
            File.WriteAllText(Path.Combine(install, "config-path.cfg"), "config-path=__PATH__executable__/../../config\nuse-system-read-write-data-directories=false\n");
            Directory.CreateDirectory(Path.Combine(install, "config"));
            File.WriteAllText(Path.Combine(install, "config", "config.ini"),
                "[path]\n; write-data=/somewhere/else\nread-data=__PATH__executable__/../../data\nwrite-data=__PATH__executable__/../..\n");

            Assert.AreEqual(install, FactorioPathsProcessor.GetFactorioUserPath(install));
            Assert.AreEqual(Path.Combine(install, "data"), FactorioPathsProcessor.GetFactorioReadDataPath(install));
        }

        [TestMethod]
        public void UserPath_PortableTarballWithoutConfigIni_UsesFactorioDefaults() {
            SkipOnWindows();
            string install = CreateFakeInstall(Path.Combine(Home, "factorio"), useSystemDirs: false);
            File.WriteAllText(Path.Combine(install, "config-path.cfg"), "config-path=__PATH__executable__/../../config\nuse-system-read-write-data-directories=false\n");
            Assert.AreEqual(install, FactorioPathsProcessor.GetFactorioUserPath(install));
        }

        [TestMethod]
        public void UserPath_AbsoluteWriteData() {
            SkipOnWindows();
            string install = CreateFakeInstall(Path.Combine(root, "inst"));
            string custom = Path.Combine(root, "custom data");
            Directory.CreateDirectory(Path.Combine(Home, ".factorio", "config"));
            File.WriteAllText(Path.Combine(Home, ".factorio", "config", "config.ini"), "[path]\nwrite-data=" + custom + "\n");
            Assert.AreEqual(custom, FactorioPathsProcessor.GetFactorioUserPath(install));
        }

        [TestMethod]
        public void NormalizeInstallPath_AcceptsRootBinAndExeFolders() {
            SkipOnWindows();
            string install = CreateFakeInstall(Path.Combine(root, "Factorio"));
            Assert.IsTrue(FactorioPathsProcessor.TryNormalizeInstallPath(install, out string r1));
            Assert.AreEqual(install, r1);
            Assert.IsTrue(FactorioPathsProcessor.TryNormalizeInstallPath(Path.Combine(install, "bin"), out string r2));
            Assert.AreEqual(install, r2);
            Assert.IsTrue(FactorioPathsProcessor.TryNormalizeInstallPath(Path.Combine(install, "bin", "x64") + "/", out string r3));
            Assert.AreEqual(install, r3);
            Assert.IsTrue(FactorioPathsProcessor.TryNormalizeInstallPath(FactorioPathsProcessor.GetExecutablePath(install), out string r4));
            Assert.AreEqual(install, r4);
            Assert.IsFalse(FactorioPathsProcessor.TryNormalizeInstallPath(Path.Combine(root, "nothing-here"), out _));
            //case sensitive: "Bin" is not "bin"
            Assert.IsFalse(FactorioPathsProcessor.TryNormalizeInstallPath(Path.Combine(install, "Bin"), out _));
        }

        [TestMethod]
        public void Version_ReadFromBaseInfoJson_AndValidated() {
            SkipOnWindows();
            string ok = CreateFakeInstall(Path.Combine(root, "ok"), "2.0.72");
            string old = CreateFakeInstall(Path.Combine(root, "old"), "1.1.110");
            string tooEarly = CreateFakeInstall(Path.Combine(root, "early"), "2.0.6");

            Assert.AreEqual(new Version(2, 0, 72), FactorioPathsProcessor.GetFactorioVersion(FactorioPathsProcessor.GetExecutablePath(ok)));
            Assert.IsTrue(FactorioInstallValidator.TryValidateExecutable(FactorioPathsProcessor.GetExecutablePath(ok), out _, out Version? v));
            Assert.AreEqual(2, v!.Major);
            Assert.IsFalse(FactorioInstallValidator.TryValidateExecutable(FactorioPathsProcessor.GetExecutablePath(old), out string? oldMsg));
            StringAssert.Contains(oldMsg, "below 2.0");
            Assert.IsFalse(FactorioInstallValidator.TryValidateExecutable(FactorioPathsProcessor.GetExecutablePath(tooEarly), out _));
            Assert.IsFalse(FactorioInstallValidator.TryValidateExecutable(Path.Combine(root, "missing", "factorio"), out _));
        }

        [TestMethod]
        public void ParseVersionOutput() {
            Assert.AreEqual(new Version(2, 0, 28), FactorioPathsProcessor.ParseVersionOutput("Version: 2.0.28 (build 80127, linux64, full, space-age)\nBinary version: 64\n"));
            Assert.IsNull(FactorioPathsProcessor.ParseVersionOutput("garbage"));
        }

        [TestMethod]
        public void ExecutableAndInstallFromLog() {
            SkipOnWindows();
            string log = Path.Combine(root, "factorio-current.log");
            File.WriteAllText(log,
                "   0.000 Program arguments: \"/games/Factorio/bin/x64/../x64_/factorio\" \n   0.000 Binaries path: /games/Factorio/bin\n");
            Assert.AreEqual("/games/Factorio/bin/x64/../x64_/factorio", FactorioPathsProcessor.GetExecutableFromLog(log));
            Assert.AreEqual("/games/Factorio", FactorioPathsProcessor.GetInstallPathFromLog(log));
        }
    }
}
