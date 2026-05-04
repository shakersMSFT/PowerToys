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
            var rootCommand = new RootCommand("winenv — Windows environment manager (PowerToys)");

            rootCommand.AddCommand(BuildListCommand());
            rootCommand.AddCommand(BuildUseCommand());
            rootCommand.AddCommand(BuildOffCommand());
            rootCommand.AddCommand(BuildDiffCommand());
            rootCommand.AddCommand(BuildExportCommand());
            rootCommand.AddCommand(BuildImportCommand());
            rootCommand.AddCommand(BuildInitCommand());
            rootCommand.AddCommand(BuildAllowCommand());
            rootCommand.AddCommand(BuildDenyCommand());
            rootCommand.AddCommand(BuildHookCommand());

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

        private static Command BuildInitCommand()
        {
            var shellArg = new Argument<string>(
                "shell",
                "Shell to generate hook for (powershell, cmd, bash)");
            var cmd = new Command("init", "Print shell hook for auto-activation") { shellArg };
            cmd.SetHandler(
                (string shell) =>
                {
                    switch (shell.ToLowerInvariant())
                    {
                        case "powershell":
                        case "pwsh":
                            PrintPowerShellHook();
                            break;
                        case "cmd":
                            PrintCmdHook();
                            break;
                        case "bash":
                        case "git-bash":
                            PrintBashHook();
                            break;
                        default:
                            Console.Error.WriteLine($"Unsupported shell: {shell}");
                            Console.Error.WriteLine("Supported shells: powershell, cmd, bash");
                            break;
                    }
                },
                shellArg);
            return cmd;
        }

        private static Command BuildAllowCommand()
        {
            var cmd = new Command("allow", "Trust the winenv.json in the current directory");
            cmd.SetHandler(() =>
            {
                var configPath = TrustStore.FindConfigFile(Directory.GetCurrentDirectory());
                if (configPath == null)
                {
                    Console.Error.WriteLine("No winenv.json found in the current directory.");
                    return;
                }

                TrustStore.Trust(configPath);
                Console.WriteLine($"Trusted: {configPath}");
                Console.WriteLine($"  Hash: {TrustStore.ComputeHash(configPath)}");
                Console.WriteLine("Auto-activation will now work for this config.");
            });
            return cmd;
        }

        private static Command BuildDenyCommand()
        {
            var cmd = new Command("deny", "Revoke trust for the winenv.json in the current directory");
            cmd.SetHandler(() =>
            {
                var configPath = TrustStore.FindConfigFile(Directory.GetCurrentDirectory());
                if (configPath == null)
                {
                    Console.Error.WriteLine("No winenv.json found in the current directory.");
                    return;
                }

                TrustStore.Revoke(configPath);
                Console.WriteLine($"Revoked trust for: {configPath}");
            });
            return cmd;
        }

        private static Command BuildHookCommand()
        {
            var cmd = new Command("hook", "Internal: called by shell hooks on directory change");
            cmd.IsHidden = true;

            var shellArg = new Argument<string>("shell", "Shell type (powershell, cmd, bash)");
            cmd.AddArgument(shellArg);

            cmd.SetHandler(
                (string shell) =>
                {
                    HandleHook(shell);
                },
                shellArg);
            return cmd;
        }

        private static void HandleHook(string shell)
        {
            var cwd = Directory.GetCurrentDirectory();
            var configPath = TrustStore.FindConfigFile(cwd);
            var stateFile = GetHookStatePath();
            var previousDir = ReadHookState(stateFile);

            // Same directory — no action needed
            if (string.Equals(previousDir, cwd, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string deactivatedName = null;

            // Left a directory that had a config — deactivate
            if (!string.IsNullOrEmpty(previousDir))
            {
                var prevConfig = TrustStore.FindConfigFile(previousDir);
                if (prevConfig != null)
                {
                    var prevDirConfig = ReadDirectoryConfig(prevConfig);
                    if (prevDirConfig != null)
                    {
                        deactivatedName = prevDirConfig.Name ?? Path.GetFileName(previousDir);

                        // Unset env vars
                        foreach (var kvp in prevDirConfig.Env)
                        {
                            PrintUnsetCommand(shell, kvp.Key);
                        }

                        // Restore original PATH (remove prepend/append entries)
                        if (prevDirConfig.Path != null)
                        {
                            PrintRestorePathCommand(shell);
                        }
                    }
                }
            }

            // Entered a directory with a config — activate (if trusted)
            if (configPath != null)
            {
                if (!TrustStore.IsTrusted(configPath))
                {
                    PrintMessage(
                        shell,
                        "winenv: untrusted config found. Run 'winenv allow' to trust it.");
                    WriteHookState(stateFile, string.Empty);
                    return;
                }

                var dirConfig = ReadDirectoryConfig(configPath);
                if (dirConfig != null)
                {
                    var activatedName = dirConfig.Name ?? Path.GetFileName(cwd);
                    var varCount = dirConfig.Env.Count;
                    var pathCount = (dirConfig.Path?.Prepend?.Count ?? 0) + (dirConfig.Path?.Append?.Count ?? 0);

                    // Set env vars
                    foreach (var kvp in dirConfig.Env)
                    {
                        PrintSetCommand(shell, kvp.Key, kvp.Value);
                    }

                    // Modify PATH (save original, then prepend/append)
                    if (dirConfig.Path != null && pathCount > 0)
                    {
                        PrintSaveAndModifyPathCommand(shell, dirConfig.Path);
                    }

                    // Build activation message matching spec format
                    if (deactivatedName != null)
                    {
                        PrintMessage(
                            shell,
                            $"winenv: deactivated \"{deactivatedName}\" → activated \"{activatedName}\" ({varCount} vars, {pathCount} PATH entries)");
                    }
                    else
                    {
                        PrintMessage(
                            shell,
                            $"winenv: activated \"{activatedName}\" ({varCount} vars, {pathCount} PATH entries)");
                    }

                    WriteHookState(stateFile, cwd);
                    return;
                }
            }
            else if (deactivatedName != null)
            {
                PrintMessage(
                    shell,
                    $"winenv: deactivated \"{deactivatedName}\"");
            }

            // No config in new directory
            WriteHookState(stateFile, string.Empty);
        }

        private static DirectoryConfig ReadDirectoryConfig(string configPath)
        {
            try
            {
                var json = File.ReadAllText(configPath);
                return JsonSerializer.Deserialize<DirectoryConfig>(json);
            }
            catch
            {
                return null;
            }
        }

        private static void PrintSaveAndModifyPathCommand(string shell, PathConfig pathConfig)
        {
            switch (shell.ToLowerInvariant())
            {
                case "powershell":
                case "pwsh":
                    Console.WriteLine("if (-not $env:__WINENV_PATH_BACKUP) { $env:__WINENV_PATH_BACKUP = $env:PATH }");
                    if (pathConfig.Prepend?.Count > 0)
                    {
                        var prepend = string.Join(";", pathConfig.Prepend);
                        Console.WriteLine($"$env:PATH = '{prepend.Replace("'", "''")}' + ';' + $env:PATH");
                    }

                    if (pathConfig.Append?.Count > 0)
                    {
                        var append = string.Join(";", pathConfig.Append);
                        Console.WriteLine($"$env:PATH = $env:PATH + ';' + '{append.Replace("'", "''")}'");
                    }

                    break;
                case "cmd":
                    Console.WriteLine("IF NOT DEFINED __WINENV_PATH_BACKUP SET \"__WINENV_PATH_BACKUP=%PATH%\"");
                    if (pathConfig.Prepend?.Count > 0)
                    {
                        var prepend = string.Join(";", pathConfig.Prepend);
                        Console.WriteLine($"SET \"PATH={prepend};%PATH%\"");
                    }

                    if (pathConfig.Append?.Count > 0)
                    {
                        var append = string.Join(";", pathConfig.Append);
                        Console.WriteLine($"SET \"PATH=%PATH%;{append}\"");
                    }

                    break;
                case "bash":
                case "git-bash":
                    Console.WriteLine("if [ -z \"$__WINENV_PATH_BACKUP\" ]; then export __WINENV_PATH_BACKUP=\"$PATH\"; fi");
                    if (pathConfig.Prepend?.Count > 0)
                    {
                        var prepend = string.Join(":", pathConfig.Prepend).Replace("\\", "/");
                        Console.WriteLine($"export PATH='{prepend}':\"$PATH\"");
                    }

                    if (pathConfig.Append?.Count > 0)
                    {
                        var append = string.Join(":", pathConfig.Append).Replace("\\", "/");
                        Console.WriteLine($"export PATH=\"$PATH\":'{append}'");
                    }

                    break;
            }
        }

        private static void PrintRestorePathCommand(string shell)
        {
            switch (shell.ToLowerInvariant())
            {
                case "powershell":
                case "pwsh":
                    Console.WriteLine("if ($env:__WINENV_PATH_BACKUP) { $env:PATH = $env:__WINENV_PATH_BACKUP; Remove-Item Env:\\__WINENV_PATH_BACKUP }");
                    break;
                case "cmd":
                    Console.WriteLine("IF DEFINED __WINENV_PATH_BACKUP (SET \"PATH=%__WINENV_PATH_BACKUP%\" & SET \"__WINENV_PATH_BACKUP=\")");
                    break;
                case "bash":
                case "git-bash":
                    Console.WriteLine("if [ -n \"$__WINENV_PATH_BACKUP\" ]; then export PATH=\"$__WINENV_PATH_BACKUP\"; unset __WINENV_PATH_BACKUP; fi");
                    break;
            }
        }

        private static string GetHookStatePath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "PowerToys",
                "EnvironmentVariables",
                "hook-state.txt");
        }

        private static string ReadHookState(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : string.Empty;
        }

        private static void WriteHookState(string path, string directory)
        {
            var dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir!);
            }

            File.WriteAllText(path, directory);
        }

        private static void PrintSetCommand(string shell, string name, string value)
        {
            switch (shell.ToLowerInvariant())
            {
                case "powershell":
                case "pwsh":
                    Console.WriteLine($"$env:{name} = '{value.Replace("'", "''")}'");
                    break;
                case "cmd":
                    Console.WriteLine($"SET \"{name}={value}\"");
                    break;
                case "bash":
                case "git-bash":
                    Console.WriteLine($"export {name}='{value.Replace("'", "'\\''")}'");
                    break;
            }
        }

        private static void PrintUnsetCommand(string shell, string name)
        {
            switch (shell.ToLowerInvariant())
            {
                case "powershell":
                case "pwsh":
                    Console.WriteLine($"Remove-Item Env:\\{name} -ErrorAction SilentlyContinue");
                    break;
                case "cmd":
                    Console.WriteLine($"SET \"{name}=\"");
                    break;
                case "bash":
                case "git-bash":
                    Console.WriteLine($"unset {name}");
                    break;
            }
        }

        private static void PrintMessage(string shell, string message)
        {
            switch (shell.ToLowerInvariant())
            {
                case "powershell":
                case "pwsh":
                    Console.WriteLine($"Write-Host '{message.Replace("'", "''")}' -ForegroundColor DarkCyan");
                    break;
                case "cmd":
                    Console.WriteLine($"@echo {message}");
                    break;
                case "bash":
                case "git-bash":
                    Console.WriteLine($"echo '{message.Replace("'", "'\\''")}'");
                    break;
            }
        }

        private static void PrintPowerShellHook()
        {
            var exePath = Environment.ProcessPath ?? "winenv";
            Console.WriteLine(@"# winenv — shell hook for auto-activation");
            Console.WriteLine(@"# Add this to your $PROFILE:");
            Console.WriteLine();
            Console.WriteLine($@"function __winenv_hook {{");
            Console.WriteLine($@"    $output = & '{exePath}' hook powershell 2>$null");
            Console.WriteLine(@"    if ($output) { $output | ForEach-Object { Invoke-Expression $_ } }");
            Console.WriteLine(@"}");
            Console.WriteLine();
            Console.WriteLine(@"# Install as a prompt hook (runs on every prompt)");
            Console.WriteLine(@"if (-not $__winenv_original_prompt) {");
            Console.WriteLine(@"    $__winenv_original_prompt = $function:prompt");
            Console.WriteLine(@"    function prompt {");
            Console.WriteLine(@"        __winenv_hook");
            Console.WriteLine(@"        & $__winenv_original_prompt");
            Console.WriteLine(@"    }");
            Console.WriteLine(@"}");
        }

        private static void PrintCmdHook()
        {
            var exePath = Environment.ProcessPath ?? "winenv";
            Console.WriteLine(@"@REM winenv — CMD hook for auto-activation");
            Console.WriteLine(@"@REM To install, run:  winenv init cmd | more");
            Console.WriteLine(@"@REM Then add a DOSKEY macro or AutoRun registry key.");
            Console.WriteLine(@"@REM");
            Console.WriteLine(@"@REM Option 1: Add to HKCU\Software\Microsoft\Command Processor\AutoRun:");
            Console.WriteLine($@"@REM   reg add ""HKCU\Software\Microsoft\Command Processor"" /v AutoRun /t REG_SZ /d ""@FOR /F """"tokens=*"""" %%i IN ('{exePath} hook cmd') DO @@%%i"" /f");
            Console.WriteLine(@"@REM");
            Console.WriteLine(@"@REM Option 2: Create a wrapper script and call it from your prompt:");
            Console.WriteLine($@"@FOR /F ""tokens=*"" %%i IN ('{exePath} hook cmd') DO @%%i");
        }

        private static void PrintBashHook()
        {
            var exePath = Environment.ProcessPath ?? "winenv";
            Console.WriteLine(@"# winenv — bash hook for auto-activation");
            Console.WriteLine(@"# Add this to your ~/.bashrc or ~/.bash_profile:");
            Console.WriteLine();
            Console.WriteLine($@"__winenv_hook() {{");
            Console.WriteLine($@"    eval ""$(""{exePath}"" hook bash 2>/dev/null)""");
            Console.WriteLine(@"}");
            Console.WriteLine();
            Console.WriteLine(@"PROMPT_COMMAND=""__winenv_hook;$PROMPT_COMMAND""");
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
