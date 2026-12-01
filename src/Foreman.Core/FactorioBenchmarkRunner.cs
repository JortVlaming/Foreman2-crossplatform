using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;

namespace Foreman {
    internal readonly struct FactorioRunResult(string output, int exitCode, bool crashed) {
        public string Output { get; } = output;
        public int ExitCode { get; } = exitCode;
        public bool Crashed { get; } = crashed;
    }

    internal static class FactorioBenchmarkRunner {
        public const string AnotherInstanceMessage = "Is another instance already running?";

        public static bool IsAnotherInstanceRunning(string output) =>
            output.Contains(AnotherInstanceMessage, StringComparison.Ordinal);

        /// <summary>True when Factorio's stdout/stderr indicates a native crash (SIGSEGV, crash handler, etc.).</summary>
        public static bool IsCrashOutput(string output) {
            return !string.IsNullOrEmpty(output) && (output.Contains("Received SIGSEGV", StringComparison.Ordinal)
                || output.Contains("Factorio crashed", StringComparison.Ordinal)
                || output.Contains("Generating symbolized stacktrace", StringComparison.Ordinal)
                || output.Contains("Error CrashHandler.cpp", StringComparison.Ordinal)
                || output.Contains("CrashDump success", StringComparison.Ordinal));
        }

        /// <summary>
        /// Returns the text printed between the line holding <paramref name="startMarker"/> and the line holding <paramref name="endMarker"/>,
        /// without the line breaks around it. Works for both \n (Linux) and \r\n (Windows) output.
        /// </summary>
        public static bool TryExtractSection(string output, string startMarker, string endMarker, out string section) {
            section = "";
            int start = output.IndexOf(startMarker, StringComparison.Ordinal);
            if (start < 0)
                return false;
            int newline = output.IndexOf('\n', start + startMarker.Length);
            int contentStart = newline < 0 ? start + startMarker.Length : newline + 1;
            int end = output.IndexOf(endMarker, contentStart, StringComparison.Ordinal);
            if (end < 0)
                return false;
            section = output[contentStart..end].TrimEnd('\r', '\n');
            return true;
        }

        /// <summary>
        /// Builds the process start info. The executable is started directly (no shell) and every argument is passed
        /// as a separate entry, so paths with spaces/quotes need no escaping.
        /// </summary>
        public static ProcessStartInfo CreateStartInfo(string exePath, IEnumerable<string> arguments, string? workingDirectory = null) {
            var psi = new ProcessStartInfo {
                FileName = exePath,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                StandardErrorEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            };
            foreach (string arg in arguments)
                psi.ArgumentList.Add(arg);
            if (!string.IsNullOrEmpty(workingDirectory))
                psi.WorkingDirectory = workingDirectory;
            return psi;
        }

        public static FactorioRunResult Run(string exePath, IEnumerable<string> arguments, CancellationToken token, Action? onCancelled = null, string? workingDirectory = null) {
            using var process = new Process { StartInfo = CreateStartInfo(exePath, arguments, workingDirectory) };
            var output = new StringBuilder();
            var gate = new object();
            void Append(object sender, DataReceivedEventArgs e) {
                if (e.Data is null)
                    return;
                lock (gate)
                    output.Append(e.Data).Append('\n');
            }
            process.OutputDataReceived += Append;
            process.ErrorDataReceived += Append;
            process.Start();
            process.StandardInput.Close();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            while (!process.WaitForExit(100)) {
                if (token.IsCancellationRequested) {
                    try {
                        process.Kill(entireProcessTree: true);
                        process.WaitForExit(5000);
                    } catch (Exception ex) {
                        DataCaching.ErrorLogging.LogException(ex, "Failed to stop factorio after cancellation");
                    }
                    onCancelled?.Invoke();
                    return new FactorioRunResult("", -1, crashed: false);
                }
            }
            process.WaitForExit(); //flush async output readers

            string resultString;
            lock (gate)
                resultString = output.ToString();
            int exitCode = process.ExitCode;
            bool crashed = IsCrashOutput(resultString) || (exitCode != 0 && resultString.Contains("Unexpected error occurred", StringComparison.Ordinal));
            return new FactorioRunResult(resultString, exitCode, crashed);
        }
    }
}
