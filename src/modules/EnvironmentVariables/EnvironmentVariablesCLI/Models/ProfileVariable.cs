// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json.Serialization;

namespace EnvironmentVariablesCLI.Models
{
    internal sealed class ProfileVariable
    {
        [JsonPropertyName("Name")]
        public string Name { get; set; }

        [JsonPropertyName("Values")]
        public string Values { get; set; }

        [JsonPropertyName("ApplyToSystem")]
        public bool ApplyToSystem { get; set; }
    }
}
