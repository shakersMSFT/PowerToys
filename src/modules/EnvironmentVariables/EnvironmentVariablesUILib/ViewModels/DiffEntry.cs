// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace EnvironmentVariablesUILib.ViewModels
{
    public enum DiffChangeType
    {
        Added,
        Modified,
        Removed,
        Unchanged,
    }

    public class DiffEntry
    {
        public string VariableName { get; set; }

        public string CurrentValue { get; set; }

        public string ProposedValue { get; set; }

        public DiffChangeType ChangeType { get; set; }

        public string ChangeTypeDisplay => ChangeType switch
        {
            DiffChangeType.Added => "+",
            DiffChangeType.Modified => "~",
            DiffChangeType.Removed => "-",
            DiffChangeType.Unchanged => "=",
            _ => "?",
        };

        public Microsoft.UI.Xaml.Visibility IsModifiedOrRemoved =>
            ChangeType == DiffChangeType.Modified || ChangeType == DiffChangeType.Removed
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;

        public Microsoft.UI.Xaml.Visibility IsAddedOrModified =>
            ChangeType == DiffChangeType.Added || ChangeType == DiffChangeType.Modified
                ? Microsoft.UI.Xaml.Visibility.Visible
                : Microsoft.UI.Xaml.Visibility.Collapsed;
    }
}
