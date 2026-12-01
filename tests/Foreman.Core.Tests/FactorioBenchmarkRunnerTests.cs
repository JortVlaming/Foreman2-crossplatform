using Foreman;
using ForemanTest.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace ForemanTest {
    [TestClass]
    public class FactorioBenchmarkRunnerTests : ForemanTestBase {
        [TestMethod]
        public void IsCrashOutput_DetectsSigSegvAndCrashHandler() {
            Assert.IsTrue(FactorioBenchmarkRunner.IsCrashOutput("Error CrashHandler.cpp:641: Received SIGSEGV"));
            Assert.IsTrue(FactorioBenchmarkRunner.IsCrashOutput("Factorio crashed. Generating symbolized stacktrace"));
            Assert.IsTrue(FactorioBenchmarkRunner.IsCrashOutput("CrashDump success"));
        }

        [TestMethod]
        public void IsCrashOutput_NormalExportOutput_IsFalse() {
            Assert.IsFalse(FactorioBenchmarkRunner.IsCrashOutput("<<<END-EXPORT-P1>>>\n<<<END-EXPORT-P2>>>"));
            Assert.IsFalse(FactorioBenchmarkRunner.IsCrashOutput(""));
        }

        [TestMethod]
        public void TryExtractSection_HandlesUnixAndWindowsLineEndings() {
            foreach (string nl in new[] { "\n", "\r\n" }) {
                string output = "log line" + nl + "<<<START-EXPORT-P2>>>" + nl + "{\"a\":1}" + nl + "<<<END-EXPORT-P2>>>" + nl + "more";
                Assert.IsTrue(FactorioBenchmarkRunner.TryExtractSection(output, "<<<START-EXPORT-P2>>>", "<<<END-EXPORT-P2>>>", out string section));
                Assert.AreEqual("{\"a\":1}", section);
            }
            Assert.IsFalse(FactorioBenchmarkRunner.TryExtractSection("<<<START-EXPORT-P1>>>\n{}", "<<<START-EXPORT-P1>>>", "<<<END-EXPORT-P1>>>", out _));
        }

        [TestMethod]
        public void CreateStartInfo_PassesArgumentsWithoutShell() {
            var psi = FactorioBenchmarkRunner.CreateStartInfo("/opt/factorio/bin/x64/factorio", ["--mod-directory", "/home/u/my mods", "--create", "/tmp/a \"b\".zip"]);
            Assert.IsFalse(psi.UseShellExecute);
            Assert.AreEqual("/opt/factorio/bin/x64/factorio", psi.FileName);
            CollectionAssert.AreEqual(new[] { "--mod-directory", "/home/u/my mods", "--create", "/tmp/a \"b\".zip" }, psi.ArgumentList.ToArray());
        }

        [TestMethod]
        public void Run_CapturesOutputAndExitCode() {
            if (OperatingSystem.IsWindows())
                Assert.Inconclusive("uses /bin/sh as a stand-in for factorio");
            FactorioRunResult r = FactorioBenchmarkRunner.Run("/bin/sh", ["-c", "echo '<<<END-EXPORT-P1>>>'; echo err 1>&2; exit 3"], System.Threading.CancellationToken.None);
            Assert.AreEqual(3, r.ExitCode);
            StringAssert.Contains(r.Output, "<<<END-EXPORT-P1>>>");
            StringAssert.Contains(r.Output, "err");
            Assert.IsFalse(r.Crashed);
        }

        [TestMethod]
        public void Run_CancellationKillsProcess() {
            if (OperatingSystem.IsWindows())
                Assert.Inconclusive("uses /bin/sleep as a stand-in for factorio");
            using var cts = new System.Threading.CancellationTokenSource(300);
            bool cancelledCallback = false;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            FactorioRunResult r = FactorioBenchmarkRunner.Run("/bin/sleep", ["30"], cts.Token, () => cancelledCallback = true);
            Assert.IsTrue(sw.Elapsed < System.TimeSpan.FromSeconds(10));
            Assert.IsTrue(cancelledCallback);
            Assert.AreEqual(-1, r.ExitCode);
        }
    }
}
