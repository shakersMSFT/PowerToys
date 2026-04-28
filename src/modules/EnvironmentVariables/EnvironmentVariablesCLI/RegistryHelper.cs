// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Runtime.InteropServices;

using EnvironmentVariablesCLI.Models;
using Microsoft.Win32;

namespace EnvironmentVariablesCLI
{
    /// <summary>
    /// Registry-based environment variable operations.
    /// Mirrors the logic in EnvironmentVariablesHelper from the GUI project.
    /// </summary>
    internal static class RegistryHelper
    {
        internal static string GetBackupVariableName(string variableName, string profileName)
        {
            return variableName + "_PowerToys_" + profileName;
        }

        internal static void ApplyProfile(Profile profile)
        {
            foreach (var variable in profile.Variables)
            {
                // Get existing variable with the same name
                var existing = GetExistingValue(variable.Name, fromMachine: false);

                // Backup existing user variable if present
                if (existing != null)
                {
                    var backupName = GetBackupVariableName(variable.Name, profile.Name);
                    SetVariableWithoutNotify(backupName, existing, fromMachine: false);
                }

                SetVariableWithoutNotify(variable.Name, variable.Values, fromMachine: variable.ApplyToSystem);
            }

            NotifyEnvironmentChange();
        }

        internal static void UnapplyProfile(Profile profile)
        {
            foreach (var variable in profile.Variables)
            {
                // Remove the profile variable
                SetVariableWithoutNotify(variable.Name, null, fromMachine: variable.ApplyToSystem);

                // Restore backup if it exists
                var backupName = GetBackupVariableName(variable.Name, profile.Name);
                var backupValue = GetExistingValue(backupName, fromMachine: false);
                if (backupValue != null)
                {
                    SetVariableWithoutNotify(variable.Name, backupValue, fromMachine: false);
                    SetVariableWithoutNotify(backupName, null, fromMachine: false);
                }
            }

            NotifyEnvironmentChange();
        }

        internal static string GetExistingValue(string name, bool fromMachine)
        {
            using var key = OpenEnvironmentKey(fromMachine, writable: false);
            return key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
        }

        private static void SetVariableWithoutNotify(string name, string value, bool fromMachine)
        {
            using var key = OpenEnvironmentKey(fromMachine, writable: true);
            if (key == null)
            {
                return;
            }

            if (value == null)
            {
                key.DeleteValue(name, throwOnMissingValue: false);
            }
            else if (value.Contains('%'))
            {
                key.SetValue(name, value, RegistryValueKind.ExpandString);
            }
            else
            {
                key.SetValue(name, value, RegistryValueKind.String);
            }
        }

        private static RegistryKey OpenEnvironmentKey(bool fromMachine, bool writable)
        {
            if (fromMachine)
            {
                return Registry.LocalMachine.OpenSubKey(
                    @"System\CurrentControlSet\Control\Session Manager\Environment",
                    writable: writable);
            }

            return Registry.CurrentUser.OpenSubKey("Environment", writable: writable);
        }

        internal static void NotifyEnvironmentChange()
        {
            nint hwndBroadcast = 0xFFFF;
            nint lParam = Marshal.StringToHGlobalUni("Environment");
            try
            {
                _ = SendNotifyMessage(hwndBroadcast, WmSettingChange, 0x12345, lParam);
            }
            finally
            {
                Marshal.FreeHGlobal(lParam);
            }
        }

        private const uint WmSettingChange = 0x001A;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SendNotifyMessage(nint hWnd, uint msg, nint wParam, nint lParam);
    }
}
