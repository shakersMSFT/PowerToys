// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EnvironmentVariablesUILib.Helpers
{
    /// <summary>
    /// Performs environment health diagnostics.
    /// Independent C# implementation for the GUI; the PowerShell module has its own.
    /// </summary>
    public static class EnvironmentDiagnostics
    {
        public enum CheckStatus
        {
            OK,
            Warning,
            Error,
        }

        public class DiagnosticResult
        {
            public string CheckName { get; set; }

            public CheckStatus Status { get; set; }

            public string Message { get; set; }

            public List<string> Details { get; set; } = new List<string>();

            public string DetailsText => Details.Count > 0 ? string.Join("; ", Details) : null;

            public string StatusIcon => Status switch
            {
                CheckStatus.OK => "\uE73E",
                CheckStatus.Warning => "\uE7BA",
                CheckStatus.Error => "\uE711",
                _ => "?",
            };
        }

        /// <summary>
        /// Runs all diagnostic checks and returns results.
        /// </summary>
        public static List<DiagnosticResult> RunAllChecks()
        {
            var results = new List<DiagnosticResult>
            {
                CheckDuplicatePathEntries(),
                CheckBrokenPathEntries(),
                CheckShadowedTools(),
                CheckShellHookInstallation(),
            };

            return results;
        }

        /// <summary>
        /// Checks for duplicate PATH entries.
        /// </summary>
        public static DiagnosticResult CheckDuplicatePathEntries()
        {
            var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Process) ?? string.Empty;
            var entries = path.Split(';', StringSplitOptions.RemoveEmptyEntries);
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var duplicates = new List<string>();

            foreach (var entry in entries)
            {
                var normalized = entry.TrimEnd('\\', '/');
                if (seen.TryGetValue(normalized, out var count))
                {
                    seen[normalized] = count + 1;
                    if (count + 1 == 2)
                    {
                        duplicates.Add(normalized);
                    }
                }
                else
                {
                    seen[normalized] = 1;
                }
            }

            if (duplicates.Count == 0)
            {
                return new DiagnosticResult
                {
                    CheckName = "Duplicate PATH entries",
                    Status = CheckStatus.OK,
                    Message = "No duplicates found.",
                };
            }

            return new DiagnosticResult
            {
                CheckName = "Duplicate PATH entries",
                Status = CheckStatus.Warning,
                Message = $"{duplicates.Count} duplicate(s) found.",
                Details = duplicates,
            };
        }

        /// <summary>
        /// Checks for PATH entries pointing to nonexistent directories.
        /// </summary>
        public static DiagnosticResult CheckBrokenPathEntries()
        {
            var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Process) ?? string.Empty;
            var entries = path.Split(';', StringSplitOptions.RemoveEmptyEntries);
            var broken = new List<string>();

            foreach (var entry in entries)
            {
                var expanded = Environment.ExpandEnvironmentVariables(entry);
                if (!Directory.Exists(expanded))
                {
                    broken.Add(entry);
                }
            }

            if (broken.Count == 0)
            {
                return new DiagnosticResult
                {
                    CheckName = "Broken PATH entries",
                    Status = CheckStatus.OK,
                    Message = "All PATH directories exist.",
                };
            }

            return new DiagnosticResult
            {
                CheckName = "Broken PATH entries",
                Status = CheckStatus.Warning,
                Message = $"{broken.Count} broken path(s) found.",
                Details = broken,
            };
        }

        /// <summary>
        /// Checks for shadowed tools (same executable name in multiple PATH entries).
        /// Focuses on common tools: python, node, java, go, rustc, ruby, dotnet.
        /// </summary>
        public static DiagnosticResult CheckShadowedTools()
        {
            var toolNames = new[] { "python.exe", "node.exe", "java.exe", "go.exe", "rustc.exe", "ruby.exe", "dotnet.exe" };
            var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Process) ?? string.Empty;
            var entries = path.Split(';', StringSplitOptions.RemoveEmptyEntries);
            var shadows = new List<string>();

            foreach (var tool in toolNames)
            {
                var locations = new List<string>();
                foreach (var entry in entries)
                {
                    var expanded = Environment.ExpandEnvironmentVariables(entry);
                    var fullPath = Path.Combine(expanded, tool);
                    if (File.Exists(fullPath))
                    {
                        locations.Add(expanded);
                    }
                }

                if (locations.Count > 1)
                {
                    shadows.Add($"{tool}: found in {locations.Count} locations (active: {locations[0]})");
                }
            }

            if (shadows.Count == 0)
            {
                return new DiagnosticResult
                {
                    CheckName = "Shadowed tools",
                    Status = CheckStatus.OK,
                    Message = "No shadowed tools detected.",
                };
            }

            return new DiagnosticResult
            {
                CheckName = "Shadowed tools",
                Status = CheckStatus.Warning,
                Message = $"{shadows.Count} tool(s) found in multiple PATH locations.",
                Details = shadows,
            };
        }

        /// <summary>
        /// Checks whether the PowerToys shell hook is installed in PowerShell profile.
        /// </summary>
        public static DiagnosticResult CheckShellHookInstallation()
        {
            var modulePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "PowerToys",
                "EnvironmentVariables",
                "ShellIntegration",
                "PowerToysEnvHook.psm1");

            if (!File.Exists(modulePath))
            {
                return new DiagnosticResult
                {
                    CheckName = "Shell hook installation",
                    Status = CheckStatus.Warning,
                    Message = "PowerToysEnvHook.psm1 not found. Enable directory profiles in Settings to deploy it.",
                };
            }

            // Check if any PowerShell profile references the module
            var profilePaths = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PowerShell", "Microsoft.PowerShell_profile.ps1"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WindowsPowerShell", "Microsoft.PowerShell_profile.ps1"),
            };

            foreach (var profilePath in profilePaths)
            {
                try
                {
                    if (File.Exists(profilePath))
                    {
                        var content = File.ReadAllText(profilePath);
                        if (content.Contains("PowerToysEnvHook", StringComparison.OrdinalIgnoreCase))
                        {
                            return new DiagnosticResult
                            {
                                CheckName = "Shell hook installation",
                                Status = CheckStatus.OK,
                                Message = $"Hook found in {Path.GetFileName(Path.GetDirectoryName(profilePath))} profile.",
                            };
                        }
                    }
                }
                catch
                {
                    // Profile read failed — continue checking others
                }
            }

            return new DiagnosticResult
            {
                CheckName = "Shell hook installation",
                Status = CheckStatus.Warning,
                Message = "Shell hook module exists but is not imported in any PowerShell profile. Add: Import-Module \"" + modulePath + "\"",
            };
        }
    }
}
