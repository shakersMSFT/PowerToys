// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

using EnvironmentVariablesCLI.Models;

namespace EnvironmentVariablesCLI
{
    /// <summary>
    /// Reads and writes the shared profiles.json used by both the GUI and CLI.
    /// Path: %LOCALAPPDATA%\Microsoft\PowerToys\EnvironmentVariables\profiles.json
    /// </summary>
    internal static class ProfileStore
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
        };

        internal static string GetProfilesPath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "PowerToys",
                "EnvironmentVariables",
                "profiles.json");
        }

        internal static List<Profile> ReadProfiles()
        {
            var path = GetProfilesPath();
            if (!File.Exists(path))
            {
                return new List<Profile>();
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<List<Profile>>(json) ?? new List<Profile>();
        }

        internal static void WriteProfiles(List<Profile> profiles)
        {
            var path = GetProfilesPath();
            var dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir!);
            }

            var json = JsonSerializer.Serialize(profiles, SerializerOptions);
            File.WriteAllText(path, json);
        }
    }
}
