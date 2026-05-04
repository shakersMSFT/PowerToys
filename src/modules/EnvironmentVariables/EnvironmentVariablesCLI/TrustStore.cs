// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace EnvironmentVariablesCLI
{
    /// <summary>
    /// Manages trust decisions for per-directory winenv.json files.
    /// Trust is based on content hash (SHA-256). A file must be explicitly
    /// trusted via 'winenv allow' before auto-activation will use it.
    /// </summary>
    internal static class TrustStore
    {
        private const string ConfigFileName = "winenv.json";
        private const string TrustFileName = "trusted.json";

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
        };

        internal static string GetTrustStorePath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "PowerToys",
                "EnvironmentVariables",
                TrustFileName);
        }

        internal static string FindConfigFile(string directory)
        {
            var path = Path.Combine(directory, ConfigFileName);
            return File.Exists(path) ? path : null;
        }

        internal static string ComputeHash(string filePath)
        {
            var bytes = File.ReadAllBytes(filePath);
            var hashBytes = SHA256.HashData(bytes);
            return Convert.ToHexStringLower(hashBytes);
        }

        internal static Dictionary<string, string> ReadTrustedEntries()
        {
            var path = GetTrustStorePath();
            if (!File.Exists(path))
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var json = File.ReadAllText(path);
            var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            return entries != null
                ? new Dictionary<string, string>(entries, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        internal static void WriteTrustedEntries(Dictionary<string, string> entries)
        {
            var path = GetTrustStorePath();
            var dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir!);
            }

            var json = JsonSerializer.Serialize(entries, SerializerOptions);
            File.WriteAllText(path, json);
        }

        internal static bool IsTrusted(string configPath)
        {
            var fullPath = Path.GetFullPath(configPath);
            var entries = ReadTrustedEntries();

            if (!entries.TryGetValue(fullPath, out var trustedHash))
            {
                return false;
            }

            var currentHash = ComputeHash(configPath);
            return string.Equals(trustedHash, currentHash, StringComparison.OrdinalIgnoreCase);
        }

        internal static void Trust(string configPath)
        {
            var fullPath = Path.GetFullPath(configPath);
            var hash = ComputeHash(configPath);
            var entries = ReadTrustedEntries();
            entries[fullPath] = hash;
            WriteTrustedEntries(entries);
        }

        internal static void Revoke(string configPath)
        {
            var fullPath = Path.GetFullPath(configPath);
            var entries = ReadTrustedEntries();
            entries.Remove(fullPath);
            WriteTrustedEntries(entries);
        }
    }
}
