using Foreman.DataCaching;
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace Foreman {
    public static class FactorioInstallValidator {
        public static bool TryValidateExecutable(string factorioExePath, [NotNullWhen(false)] out string? userMessage) =>
            TryValidateExecutable(factorioExePath, out userMessage, out _);

        public static bool TryValidateExecutable(string factorioExePath, [NotNullWhen(false)] out string? userMessage, out Version? factorioVersion) {
            userMessage = null;
            factorioVersion = null;
            if (string.IsNullOrEmpty(factorioExePath) || !File.Exists(factorioExePath)) {
                userMessage = "Could not find " + FactorioPathsProcessor.ExecutableFileName + ". Please select a valid Factorio install location.";
                return false;
            }

            factorioVersion = FactorioPathsProcessor.GetFactorioVersion(factorioExePath);
            return TryValidateVersion(factorioVersion, out userMessage);
        }

        internal static bool TryValidateVersion(Version? factorioVersion, [NotNullWhen(false)] out string? userMessage) {
            userMessage = null;
            if (factorioVersion is null) {
                userMessage = "Could not determine the Factorio version of the selected install. Please select a valid Factorio 2.x install location.";
                ErrorLogging.LogLine("Factorio version could not be determined.");
                return false;
            }

            if (factorioVersion.Major < 2) {
                userMessage = "Factorio Version below 2.0 can not be used with this version of Foreman. Please use Factorio 2.0 or newer. Alternatively download dev.13 or under of foreman 2.0 for pre factorio 2.0.";
                ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "Factorio version 0.x or 1.x instead of 2.x - use Foreman dev.13 or below for these factorio installs. ({0})", factorioVersion));
                return false;
            }

            if (factorioVersion.Major > 2) {
                userMessage = "Factorio Version 3.x+ can not be used with this version of Foreman. Sit tight and wait for update...\nYou can also try to msg me on discord (u\\DanielKotes) if for some reason I am not already aware of this.";
                ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "Factorio version 3.x+ isnt supported. ({0})", factorioVersion));
                return false;
            }

            if (factorioVersion.Minor == 0 && Math.Max(0, factorioVersion.Build) < 7) {
                userMessage = "Factorio version (" + factorioVersion + ") can not be used with Foreman. Please use Factorio 2.0.7 or newer.";
                ErrorLogging.LogLine(string.Format(CultureInfo.InvariantCulture, "Factorio version was too old. {0} instead of 2.0.7+", factorioVersion));
                return false;
            }

            return true;
        }
    }
}
