// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

using CommunityToolkit.Mvvm.ComponentModel;
using EnvironmentVariablesUILib.Models;

namespace EnvironmentVariablesUILib.ViewModels
{
    public partial class DiffViewModel : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<DiffEntry> _entries = new();

        [ObservableProperty]
        private string _profileName;

        [ObservableProperty]
        private bool _hasChanges;

        public string SummaryText
        {
            get
            {
                if (!HasChanges)
                {
                    return "No changes to apply.";
                }

                int added = Entries.Count(e => e.ChangeType == DiffChangeType.Added);
                int modified = Entries.Count(e => e.ChangeType == DiffChangeType.Modified);
                int removed = Entries.Count(e => e.ChangeType == DiffChangeType.Removed);
                var parts = new List<string>();
                if (added > 0)
                {
                    parts.Add($"{added} added");
                }

                if (modified > 0)
                {
                    parts.Add($"{modified} modified");
                }

                if (removed > 0)
                {
                    parts.Add($"{removed} removed");
                }

                return string.Join(", ", parts);
            }
        }

        /// <summary>
        /// Computes the diff between current environment state and a profile's proposed changes.
        /// </summary>
        public void ComputeDiff(ProfileVariablesSet profile, IEnumerable<Variable> currentVariables)
        {
            var entries = new List<DiffEntry>();
            var currentMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var variable in currentVariables)
            {
                currentMap[variable.Name] = variable.Values;
            }

            ProfileName = profile.Name;

            foreach (var profileVar in profile.Variables)
            {
                if (currentMap.TryGetValue(profileVar.Name, out var currentValue))
                {
                    if (string.Equals(currentValue, profileVar.Values, StringComparison.Ordinal))
                    {
                        entries.Add(new DiffEntry
                        {
                            VariableName = profileVar.Name,
                            CurrentValue = currentValue,
                            ProposedValue = profileVar.Values,
                            ChangeType = DiffChangeType.Unchanged,
                        });
                    }
                    else
                    {
                        entries.Add(new DiffEntry
                        {
                            VariableName = profileVar.Name,
                            CurrentValue = currentValue,
                            ProposedValue = profileVar.Values,
                            ChangeType = DiffChangeType.Modified,
                        });
                    }
                }
                else
                {
                    entries.Add(new DiffEntry
                    {
                        VariableName = profileVar.Name,
                        CurrentValue = null,
                        ProposedValue = profileVar.Values,
                        ChangeType = DiffChangeType.Added,
                    });
                }
            }

            Entries = new ObservableCollection<DiffEntry>(entries.Where(e => e.ChangeType != DiffChangeType.Unchanged));
            HasChanges = Entries.Count > 0;
        }

        /// <summary>
        /// Computes the diff for a directory profile against current process environment.
        /// </summary>
        public void ComputeDirectoryProfileDiff(DirectoryProfile dirProfile)
        {
            var entries = new List<DiffEntry>();
            ProfileName = dirProfile.Name;

            // Env var changes
            foreach (var kvp in dirProfile.Env)
            {
                var currentValue = Environment.GetEnvironmentVariable(kvp.Key);
                if (currentValue == null)
                {
                    entries.Add(new DiffEntry
                    {
                        VariableName = kvp.Key,
                        CurrentValue = null,
                        ProposedValue = kvp.Value,
                        ChangeType = DiffChangeType.Added,
                    });
                }
                else if (!string.Equals(currentValue, kvp.Value, StringComparison.Ordinal))
                {
                    entries.Add(new DiffEntry
                    {
                        VariableName = kvp.Key,
                        CurrentValue = currentValue,
                        ProposedValue = kvp.Value,
                        ChangeType = DiffChangeType.Modified,
                    });
                }
            }

            // PATH changes
            var currentPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var prepend = dirProfile.GetResolvedPathPrepend();
            var append = dirProfile.GetResolvedPathAppend();

            if (prepend.Count > 0 || append.Count > 0)
            {
                var proposedPath = string.Join(";", prepend) + ";" + currentPath;
                if (append.Count > 0)
                {
                    proposedPath += ";" + string.Join(";", append);
                }

                entries.Add(new DiffEntry
                {
                    VariableName = "PATH",
                    CurrentValue = currentPath,
                    ProposedValue = proposedPath,
                    ChangeType = DiffChangeType.Modified,
                });
            }

            Entries = new ObservableCollection<DiffEntry>(entries);
            HasChanges = Entries.Count > 0;
        }
    }
}
