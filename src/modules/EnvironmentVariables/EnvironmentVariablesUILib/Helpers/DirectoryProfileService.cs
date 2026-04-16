// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using EnvironmentVariablesUILib.Models;

namespace EnvironmentVariablesUILib.Helpers
{
    /// <summary>
    /// Service for discovering, loading, validating, and trusting .powertoys-env.json directory profile files.
    /// </summary>
    internal sealed class DirectoryProfileService
    {
        public const string ConfigFileName = ".powertoys-env.json";

        private static readonly string TrustedConfigsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft",
            "PowerToys",
            "EnvironmentVariables",
            "trusted.json");

        private readonly JsonSerializerOptions _serializerOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        /// <summary>
        /// Walks up from <paramref name="startDirectory"/> to find the nearest .powertoys-env.json.
        /// Returns null if none is found.
        /// </summary>
        public string FindConfigFile(string startDirectory)
        {
            if (string.IsNullOrEmpty(startDirectory))
            {
                return null;
            }

            var dir = new DirectoryInfo(startDirectory);
            while (dir != null)
            {
                var configPath = Path.Combine(dir.FullName, ConfigFileName);
                if (File.Exists(configPath))
                {
                    return configPath;
                }

                dir = dir.Parent;
            }

            return null;
        }

        /// <summary>
        /// Loads and validates a DirectoryProfile from the given .powertoys-env.json path.
        /// </summary>
        public DirectoryProfile LoadProfile(string configFilePath, out List<string> errors)
        {
            errors = new List<string>();

            if (!File.Exists(configFilePath))
            {
                errors.Add($"Config file not found: {configFilePath}");
                return null;
            }

            try
            {
                var content = File.ReadAllText(configFilePath, Encoding.UTF8);
                var profile = JsonSerializer.Deserialize<DirectoryProfile>(content, _serializerOptions);

                if (profile == null)
                {
                    errors.Add("Failed to deserialize config file (null result).");
                    return null;
                }

                profile.SourceFilePath = Path.GetFullPath(configFilePath);
                profile.SourceDirectory = Path.GetDirectoryName(profile.SourceFilePath);
                profile.ContentHash = ComputeHash(content);

                if (!profile.Validate(out var validationErrors))
                {
                    errors.AddRange(validationErrors);
                    return null;
                }

                return profile;
            }
            catch (JsonException ex)
            {
                errors.Add($"JSON parse error: {ex.Message}");
                return null;
            }
            catch (IOException ex)
            {
                errors.Add($"File read error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Checks whether the given profile is trusted (path + content hash match).
        /// </summary>
        public bool IsTrusted(DirectoryProfile profile)
        {
            var trustedEntries = LoadTrustedEntries();
            return trustedEntries.TryGetValue(profile.SourceFilePath, out var trustedHash)
                && string.Equals(trustedHash, profile.ContentHash, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Marks a profile as trusted by storing its path and content hash.
        /// </summary>
        public void Trust(DirectoryProfile profile)
        {
            var trustedEntries = LoadTrustedEntries();
            trustedEntries[profile.SourceFilePath] = profile.ContentHash;
            SaveTrustedEntries(trustedEntries);
        }

        /// <summary>
        /// Removes trust for a specific config file path.
        /// </summary>
        public void Untrust(string configFilePath)
        {
            var trustedEntries = LoadTrustedEntries();
            var fullPath = Path.GetFullPath(configFilePath);
            if (trustedEntries.Remove(fullPath))
            {
                SaveTrustedEntries(trustedEntries);
            }
        }

        /// <summary>
        /// Creates a template .powertoys-env.json in the specified directory.
        /// </summary>
        public string CreateTemplate(string directory, string name = null, Dictionary<string, string> env = null, List<string> pathPrepend = null)
        {
            var profile = new DirectoryProfile
            {
                Name = name ?? Path.GetFileName(directory) ?? "my-project",
                Env = env ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
                PathPrepend = pathPrepend ?? new List<string>(),
                PathAppend = new List<string>(),
                Scope = "shell",
            };

            var configPath = Path.Combine(directory, ConfigFileName);
            var json = JsonSerializer.Serialize(profile, _serializerOptions);
            File.WriteAllText(configPath, json, Encoding.UTF8);

            return configPath;
        }

        internal static string ComputeHash(string content)
        {
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
            return Convert.ToHexString(hashBytes);
        }

        private Dictionary<string, string> LoadTrustedEntries()
        {
            try
            {
                if (File.Exists(TrustedConfigsPath))
                {
                    var content = File.ReadAllText(TrustedConfigsPath, Encoding.UTF8);
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(content) ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
            }
            catch
            {
                // Corrupted trust store — start fresh
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private void SaveTrustedEntries(Dictionary<string, string> entries)
        {
            var dir = Path.GetDirectoryName(TrustedConfigsPath);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(entries, _serializerOptions);
            File.WriteAllText(TrustedConfigsPath, json, Encoding.UTF8);
        }
    }
}
