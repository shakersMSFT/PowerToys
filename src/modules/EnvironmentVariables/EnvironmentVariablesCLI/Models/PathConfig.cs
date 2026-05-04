// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace EnvironmentVariablesCLI.Models
{
    /// <summary>
    /// PATH modifications in a winenv.json config.
    /// </summary>
    internal sealed class PathConfig
    {
        [JsonPropertyName("prepend")]
        public List<string> Prepend { get; set; } = new();

        [JsonPropertyName("append")]
        public List<string> Append { get; set; } = new();
    }
}
