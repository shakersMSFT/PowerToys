// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.ObjectModel;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnvironmentVariablesUILib.Helpers;

namespace EnvironmentVariablesUILib.ViewModels
{
    public partial class DiagnosticsViewModel : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<EnvironmentDiagnostics.DiagnosticResult> _results = new();

        [ObservableProperty]
        private bool _isRunning;

        [ObservableProperty]
        private bool _hasResults;

        [ObservableProperty]
        private int _warningCount;

        [ObservableProperty]
        private int _errorCount;

        [RelayCommand]
        public async Task RunDiagnosticsAsync()
        {
            IsRunning = true;

            var diagnosticResults = await Task.Run(() => EnvironmentDiagnostics.RunAllChecks());

            Results = new ObservableCollection<EnvironmentDiagnostics.DiagnosticResult>(diagnosticResults);
            HasResults = Results.Count > 0;

            int warnings = 0;
            int errors = 0;
            foreach (var result in diagnosticResults)
            {
                if (result.Status == EnvironmentDiagnostics.CheckStatus.Warning)
                {
                    warnings++;
                }
                else if (result.Status == EnvironmentDiagnostics.CheckStatus.Error)
                {
                    errors++;
                }
            }

            WarningCount = warnings;
            ErrorCount = errors;
            IsRunning = false;
        }
    }
}
