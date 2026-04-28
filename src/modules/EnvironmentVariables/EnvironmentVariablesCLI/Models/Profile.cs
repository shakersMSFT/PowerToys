// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace EnvironmentVariablesCLI.Models
{
    /// <summary>
    /// Lightweight profile model for JSON deserialization.
    /// Mirrors the shape of ProfileVariablesSet in EnvironmentVariablesUILib
    /// without any WinUI/MVVM dependencies.
    /// </summary>
    internal sealed class Profile
    {
        [JsonPropertyName("Id")]
        public Guid Id { get; set; }

        [JsonPropertyName("Name")]
        public string Name { get; set; }

        [JsonPropertyName("IsEnabled")]
        public bool IsEnabled { get; set; }

        [JsonPropertyName("Variables")]
        public List<ProfileVariable> Variables { get; set; } = new();
    }
}
