// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace EnvironmentVariablesUILib.Models
{
    /// <summary>
    /// Represents a per-directory environment profile loaded from a .powertoys-env.json file.
    /// </summary>
    public class DirectoryProfile
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("env")]
        public Dictionary<string, string> Env { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        [JsonPropertyName("path_prepend")]
        public List<string> PathPrepend { get; set; } = new List<string>();

        [JsonPropertyName("path_append")]
        public List<string> PathAppend { get; set; } = new List<string>();

        [JsonPropertyName("inherit_profile")]
        public string InheritProfile { get; set; }

        [JsonPropertyName("scope")]
        public string Scope { get; set; } = "shell";

        /// <summary>
        /// Gets or sets the directory containing the .powertoys-env.json file. Set at load time, not serialized.
        /// </summary>
        [JsonIgnore]
        public string SourceDirectory { get; set; }

        /// <summary>
        /// Gets or sets the full path to the .powertoys-env.json file. Set at load time, not serialized.
        /// </summary>
        [JsonIgnore]
        public string SourceFilePath { get; set; }

        /// <summary>
        /// Gets or sets the SHA-256 hash of the file content at load time. Used for trust verification.
        /// </summary>
        [JsonIgnore]
        public string ContentHash { get; set; }

        [JsonIgnore]
        public bool IsShellScoped => string.Equals(Scope, "shell", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(Scope);

        [JsonIgnore]
        public bool IsUserScoped => string.Equals(Scope, "user", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Resolves relative paths (./ or .\) against SourceDirectory and expands %VAR% references.
        /// </summary>
        public List<string> GetResolvedPathPrepend()
        {
            return ResolvePaths(PathPrepend);
        }

        /// <summary>
        /// Resolves relative paths (./ or .\) against SourceDirectory and expands %VAR% references.
        /// </summary>
        public List<string> GetResolvedPathAppend()
        {
            return ResolvePaths(PathAppend);
        }

        private List<string> ResolvePaths(List<string> paths)
        {
            if (paths == null || paths.Count == 0)
            {
                return new List<string>();
            }

            var resolved = new List<string>(paths.Count);
            foreach (var path in paths)
            {
                var expanded = Environment.ExpandEnvironmentVariables(path);

                // Resolve relative paths against the config file's directory
                if ((expanded.StartsWith("./", StringComparison.Ordinal) || expanded.StartsWith(".\\", StringComparison.Ordinal))
                    && !string.IsNullOrEmpty(SourceDirectory))
                {
                    expanded = System.IO.Path.GetFullPath(System.IO.Path.Combine(SourceDirectory, expanded));
                }

                resolved.Add(expanded);
            }

            return resolved;
        }

        public bool Validate(out List<string> errors)
        {
            errors = new List<string>();

            if (string.IsNullOrWhiteSpace(Name))
            {
                errors.Add("'name' field is required.");
            }

            if (!string.IsNullOrEmpty(Scope) &&
                !string.Equals(Scope, "shell", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(Scope, "user", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Invalid scope '{Scope}'. Must be 'shell' or 'user'.");
            }

            return errors.Count == 0;
        }
    }
}
