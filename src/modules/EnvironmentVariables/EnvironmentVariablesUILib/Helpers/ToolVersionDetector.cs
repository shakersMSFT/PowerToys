// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.RegularExpressions;

using EnvironmentVariablesUILib.Models;

namespace EnvironmentVariablesUILib.Helpers
{
    /// <summary>
    /// Detects tool names and versions from PATH entry directory paths using regex pattern matching.
    /// v1: No executable probing — uses directory naming conventions of known version managers only.
    /// </summary>
    internal static class ToolVersionDetector
    {
        private static readonly ConcurrentDictionary<string, (string Tool, string Version, string Manager)> _cache = new(StringComparer.OrdinalIgnoreCase);

        private static readonly List<ToolPattern> _patterns = new()
        {
            // nvm-windows: %NVM_HOME%\v20.11.0 or %APPDATA%\nvm\v20.11.0
            new ToolPattern(@"[/\\]nvm[/\\]v?(\d+\.\d+\.\d+)$", "Node", "nvm"),

            // pyenv-win: %USERPROFILE%\.pyenv\versions\3.12.0\Scripts or \3.12.0
            new ToolPattern(@"[/\\]\.pyenv[/\\](?:pyenv-win[/\\])?versions[/\\](\d+\.\d+\.\d+)", "Python", "pyenv"),

            // scoop: %USERPROFILE%\scoop\apps\<tool>\<version>
            new ToolPattern(@"[/\\]scoop[/\\]apps[/\\]python[/\\](\d+\.\d+\.\d+)", "Python", "scoop"),
            new ToolPattern(@"[/\\]scoop[/\\]apps[/\\]nodejs[/\\](\d+\.\d+\.\d+)", "Node", "scoop"),
            new ToolPattern(@"[/\\]scoop[/\\]apps[/\\]go[/\\](\d+\.\d+\.\d+)", "Go", "scoop"),
            new ToolPattern(@"[/\\]scoop[/\\]apps[/\\]ruby[/\\](\d+\.\d+\.\d+)", "Ruby", "scoop"),
            new ToolPattern(@"[/\\]scoop[/\\]apps[/\\]java[/\\]([\w\d._-]+)", "Java", "scoop"),
            new ToolPattern(@"[/\\]scoop[/\\]apps[/\\]rustup[/\\]", "Rust", "scoop"),

            // rustup/cargo: %USERPROFILE%\.cargo\bin
            new ToolPattern(@"[/\\]\.cargo[/\\]bin$", "Rust", "rustup"),

            // Go manual: %USERPROFILE%\go\1.22.0\bin or C:\Go\bin
            new ToolPattern(@"[/\\]go[/\\](\d+\.\d+\.\d+)[/\\]bin$", "Go", null),
            new ToolPattern(@"[/\\]Go[/\\]bin$", "Go", null),

            // Ruby: %USERPROFILE%\.rubies\3.2.0\bin or Ruby30-x64\bin
            new ToolPattern(@"[/\\]\.rubies[/\\](\d+\.\d+\.\d+)[/\\]bin$", "Ruby", "rbenv"),
            new ToolPattern(@"[/\\]Ruby(\d+)-x64[/\\]bin$", "Ruby", null),

            // juliaup: %USERPROFILE%\.julia\juliaup\julia-1.10.0+0.x64.w64.mingw32\bin
            new ToolPattern(@"[/\\]\.julia[/\\]juliaup[/\\]julia-(\d+\.\d+\.\d+)", "Julia", "juliaup"),

            // Python standard: C:\Python312\, C:\Python\3.12\
            new ToolPattern(@"[/\\]Python(\d)(\d+)[/\\]", "Python", null, versionTransform: m => $"{m.Groups[1].Value}.{m.Groups[2].Value}"),

            // Java: jdk-21.0.1, jdk1.8.0_391
            new ToolPattern(@"[/\\]jdk-?(\d+[\.\d]*)", "Java", null),

            // .NET SDK: dotnet
            new ToolPattern(@"[/\\]dotnet[/\\]?$", ".NET", null),

            // Node.js standard install: C:\Program Files\nodejs
            new ToolPattern(@"[/\\]nodejs[/\\]?$", "Node", null),
        };

        /// <summary>
        /// Attempts to detect a tool name, version, and version manager from a PATH entry directory path.
        /// Returns null if no pattern matches.
        /// </summary>
        internal static PathEntrySource DetectTool(string pathEntry)
        {
            if (string.IsNullOrWhiteSpace(pathEntry))
            {
                return null;
            }

            // Expand environment variables for matching
            var expanded = Environment.ExpandEnvironmentVariables(pathEntry);

            if (_cache.TryGetValue(expanded, out var cached))
            {
                if (cached.Tool == null)
                {
                    return null;
                }

                return new PathEntrySource
                {
                    DetectedTool = cached.Tool,
                    DetectedVersion = cached.Version,
                    DetectedManager = cached.Manager,
                };
            }

            foreach (var pattern in _patterns)
            {
                var match = Regex.Match(expanded, pattern.Pattern, RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    string version = null;
                    if (pattern.VersionTransform != null)
                    {
                        version = pattern.VersionTransform(match);
                    }
                    else if (match.Groups.Count > 1 && match.Groups[1].Success)
                    {
                        version = match.Groups[1].Value;
                    }

                    _cache[expanded] = (pattern.ToolName, version, pattern.ManagerName);
                    return new PathEntrySource
                    {
                        DetectedTool = pattern.ToolName,
                        DetectedVersion = version,
                        DetectedManager = pattern.ManagerName,
                    };
                }
            }

            _cache[expanded] = (null, null, null);
            return null;
        }

        /// <summary>
        /// Enriches a PathEntrySource with tool version detection.
        /// Merges tool info onto an existing source without overwriting SourceType/SourceLabel.
        /// </summary>
        internal static void EnrichWithToolInfo(PathEntrySource source, string pathEntry)
        {
            var toolInfo = DetectTool(pathEntry);
            if (toolInfo != null)
            {
                source.DetectedTool = toolInfo.DetectedTool;
                source.DetectedVersion = toolInfo.DetectedVersion;
                source.DetectedManager = toolInfo.DetectedManager;
            }
        }

        internal static void ClearCache()
        {
            _cache.Clear();
        }

        private sealed class ToolPattern
        {
            public string Pattern { get; }

            public string ToolName { get; }

            public string ManagerName { get; }

            public Func<Match, string> VersionTransform { get; }

            public ToolPattern(string pattern, string toolName, string managerName, Func<Match, string> versionTransform = null)
            {
                Pattern = pattern;
                ToolName = toolName;
                ManagerName = managerName;
                VersionTransform = versionTransform;
            }
        }
    }
}
