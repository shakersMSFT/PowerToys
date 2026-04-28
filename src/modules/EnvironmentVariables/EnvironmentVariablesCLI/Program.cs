// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.CommandLine;
using System.IO;
using System.Linq;
using System.Text.Json;

using EnvironmentVariablesCLI.Models;

namespace EnvironmentVariablesCLI
{
    internal static class Program
    {
        private static readonly string[] OutputOptionAliases = new[] { "--output", "-o" };

        private static readonly JsonSerializerOptions IndentedJsonOptions = new() { WriteIndented = true };

        private static int Main(string[] args)
        {
            var rootCommand = new RootCommand("PowerToys Environment Variables CLI — manage profiles from the terminal");

            rootCommand.AddCommand(BuildListCommand());
            rootCommand.AddCommand(BuildUseCommand());
            rootCommand.AddCommand(BuildOffCommand());
            rootCommand.AddCommand(BuildDiffCommand());
            rootCommand.AddCommand(BuildExportCommand());
            rootCommand.AddCommand(BuildImportCommand());

            return rootCommand.Invoke(args);
        }

        private static Command BuildListCommand()
        {
            var cmd = new Command("list", "List all profiles and their status");
            cmd.SetHandler(() =>
            {
                var profiles = ProfileStore.ReadProfiles();
                if (profiles.Count == 0)
                {
                    Console.WriteLine("No profiles found.");
                    Console.WriteLine($"  Profiles path: {ProfileStore.GetProfilesPath()}");
                    return;
                }

                Console.WriteLine($"{"Status",-10} {"Name",-30} {"Variables",10}");
                Console.WriteLine(new string('─', 52));

                foreach (var p in profiles)
                {
                    var status = p.IsEnabled ? "● active" : "  off";
                    Console.WriteLine($"{status,-10} {p.Name,-30} {p.Variables.Count,10}");
                }
            });
            return cmd;
        }

        private static Command BuildUseCommand()
        {
            var nameArg = new Argument<string>("name", "Profile name to activate");
            var cmd = new Command("use", "Activate a profile") { nameArg };
            cmd.SetHandler(
                (string name) =>
                {
                    var profiles = ProfileStore.ReadProfiles();
                    var target = FindProfile(profiles, name);
                    if (target == null)
                    {
                        return;
                    }

                    // Deactivate any currently active profile
                    foreach (var p in profiles.Where(p => p.IsEnabled && p.Id != target.Id))
                    {
                        Console.WriteLine($"Deactivating \"{p.Name}\"...");
                        RegistryHelper.UnapplyProfile(p);
                        p.IsEnabled = false;
                    }

                    if (target.IsEnabled)
                    {
                        Console.WriteLine($"Profile \"{target.Name}\" is already active.");
                        return;
                    }

                    // Show diff before applying
                    PrintDiff(target);

                    // Apply
                    RegistryHelper.ApplyProfile(target);
                    target.IsEnabled = true;
                    ProfileStore.WriteProfiles(profiles);

                    Console.WriteLine();
                    Console.WriteLine($"Profile \"{target.Name}\" activated.");
                },
                nameArg);
            return cmd;
        }

        private static Command BuildOffCommand()
        {
            var cmd = new Command("off", "Deactivate the current profile");
            cmd.SetHandler(() =>
            {
                var profiles = ProfileStore.ReadProfiles();
                var active = profiles.Where(p => p.IsEnabled).ToList();

                if (active.Count == 0)
                {
                    Console.WriteLine("No profile is currently active.");
                    return;
                }

                foreach (var p in active)
                {
                    Console.WriteLine($"Deactivating \"{p.Name}\"...");
                    RegistryHelper.UnapplyProfile(p);
                    p.IsEnabled = false;
                }

                ProfileStore.WriteProfiles(profiles);
                Console.WriteLine("Done. All profiles deactivated.");
            });
            return cmd;
        }

        private static Command BuildDiffCommand()
        {
            var nameArg = new Argument<string>("name", "Profile name to preview");
            var cmd = new Command("diff", "Preview what a profile would change") { nameArg };
            cmd.SetHandler(
                (string name) =>
                {
                    var profiles = ProfileStore.ReadProfiles();
                    var target = FindProfile(profiles, name);
                    if (target == null)
                    {
                        return;
                    }

                    PrintDiff(target);
                },
                nameArg);
            return cmd;
        }

        private static Command BuildExportCommand()
        {
            var nameArg = new Argument<string>("name", "Profile name to export");
            var fileOption = new Option<FileInfo>(OutputOptionAliases, "Output file path (default: stdout)");
            var cmd = new Command("export", "Export a profile to JSON") { nameArg, fileOption };
            cmd.SetHandler(
                (string name, FileInfo output) =>
                {
                    var profiles = ProfileStore.ReadProfiles();
                    var target = FindProfile(profiles, name);
                    if (target == null)
                    {
                        return;
                    }

                    var json = JsonSerializer.Serialize(target, IndentedJsonOptions);

                    if (output != null)
                    {
                        File.WriteAllText(output.FullName, json);
                        Console.WriteLine($"Profile \"{target.Name}\" exported to {output.FullName}");
                    }
                    else
                    {
                        Console.WriteLine(json);
                    }
                },
                nameArg,
                fileOption);
            return cmd;
        }

        private static Command BuildImportCommand()
        {
            var fileArg = new Argument<FileInfo>("file", "JSON file to import");
            var cmd = new Command("import", "Import a profile from JSON") { fileArg };
            cmd.SetHandler(
                (FileInfo file) =>
                {
                    if (!file.Exists)
                    {
                        Console.Error.WriteLine($"File not found: {file.FullName}");
                        return;
                    }

                    var json = File.ReadAllText(file.FullName);
                    Profile imported;
                    try
                    {
                        imported = JsonSerializer.Deserialize<Profile>(json);
                    }
                    catch (JsonException ex)
                    {
                        Console.Error.WriteLine($"Invalid JSON: {ex.Message}");
                        return;
                    }

                    if (imported == null || string.IsNullOrWhiteSpace(imported.Name))
                    {
                        Console.Error.WriteLine("Invalid profile: missing Name field.");
                        return;
                    }

                    var profiles = ProfileStore.ReadProfiles();

                    // Check for duplicate name
                    var existing = profiles.FirstOrDefault(
                        p => p.Name.Equals(imported.Name, StringComparison.OrdinalIgnoreCase));
                    if (existing != null)
                    {
                        Console.Error.WriteLine($"Profile \"{imported.Name}\" already exists (id: {existing.Id}).");
                        Console.Error.WriteLine("Remove it first or rename the imported profile.");
                        return;
                    }

                    // Assign new ID if missing
                    if (imported.Id == Guid.Empty)
                    {
                        imported.Id = Guid.NewGuid();
                    }

                    imported.IsEnabled = false;
                    profiles.Add(imported);
                    ProfileStore.WriteProfiles(profiles);

                    Console.WriteLine($"Profile \"{imported.Name}\" imported ({imported.Variables.Count} variable(s)).");
                },
                fileArg);
            return cmd;
        }

        private static Profile FindProfile(List<Profile> profiles, string name)
        {
            var match = profiles.FirstOrDefault(
                p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (match == null)
            {
                Console.Error.WriteLine($"Profile \"{name}\" not found.");
                Console.Error.WriteLine("Available profiles:");
                foreach (var p in profiles)
                {
                    Console.Error.WriteLine($"  {p.Name}");
                }
            }

            return match;
        }

        private static void PrintDiff(Profile profile)
        {
            Console.WriteLine($"Profile: {profile.Name}");
            Console.WriteLine(new string('─', 60));

            foreach (var v in profile.Variables)
            {
                var scope = v.ApplyToSystem ? "System" : "User";
                var current = RegistryHelper.GetExistingValue(v.Name, fromMachine: v.ApplyToSystem);

                if (current == null)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"  + {v.Name} = {v.Values}  [{scope}]");
                }
                else if (current == v.Values)
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine($"  = {v.Name}  (unchanged)  [{scope}]");
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"  ~ {v.Name}  [{scope}]");
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"    - {current}");
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"    + {v.Values}");
                }

                Console.ResetColor();
            }
        }
    }
}
