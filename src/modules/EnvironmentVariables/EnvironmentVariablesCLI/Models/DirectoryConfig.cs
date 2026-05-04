// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace EnvironmentVariablesCLI.Models
{
    /// <summary>
    /// Represents a winenv.json per-directory config file.
    /// Schema: { "name": "...", "env": { "KEY": "VALUE" }, "path": { "prepend": [...], "append": [...] } }
    /// </summary>
    internal sealed class DirectoryConfig
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("env")]
        public Dictionary<string, string> Env { get; set; } = new();

        [JsonPropertyName("path")]
        public PathConfig Path { get; set; }
    }
}
