# PowerToys Environment Variables - Shell Integration Module
# Provides: prompt hook for directory-based env profiles, ptenv CLI, diagnostics

#region --- Configuration ---

$script:ConfigFileName = '.powertoys-env.json'
$script:PTDataRoot = Join-Path $env:LOCALAPPDATA 'Microsoft\PowerToys\EnvironmentVariables'
$script:TrustedConfigsPath = Join-Path $script:PTDataRoot 'trusted.json'
$script:UserScopeLockPath = Join-Path $script:PTDataRoot '.user-scope-lock.json'
$script:BackupPrefix = '_PowerToys_'

# State tracking
$script:ActiveProfile = $null          # Currently active DirectoryProfile object
$script:ActiveProfilePath = $null      # Path to the active config file
$script:LastCheckedDir = $null         # Last $PWD we checked (perf optimization)
$script:LastConfigHash = $null         # Hash of last-loaded config (change detection)
$script:SavedEnv = @{}                 # Stashed original env vars for shell-scope restore
$script:SavedPath = $null              # Stashed original PATH for shell-scope restore
$script:IsDeactivated = $false         # Manual deactivation flag
$script:ShowPromptIndicator = $true    # Show [PowerToys Env: name] in prompt

#endregion

#region --- Native Methods for WM_SETTINGCHANGE ---

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;

namespace PowerToysEnvHook {
    public static class NativeMethods {
        public const int HWND_BROADCAST = 0xFFFF;
        public const int WM_SETTINGCHANGE = 0x001A;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern bool SendNotifyMessage(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam);

        public static void BroadcastSettingChange() {
            SendNotifyMessage((IntPtr)HWND_BROADCAST, WM_SETTINGCHANGE, (UIntPtr)0, "Environment");
        }
    }
}
'@ -ErrorAction SilentlyContinue

#endregion

#region --- Helpers ---

function Get-ConfigHash {
    param([string]$Content)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($Content)
    $hash = $sha.ComputeHash($bytes)
    return [System.Convert]::ToHexString($hash)
}

function Find-ConfigFile {
    param([string]$StartDir)
    $dir = $StartDir
    while ($dir) {
        $configPath = Join-Path $dir $script:ConfigFileName
        if (Test-Path $configPath -PathType Leaf) {
            return $configPath
        }
        $parent = Split-Path $dir -Parent
        if ($parent -eq $dir) { break }
        $dir = $parent
    }
    return $null
}

function Read-DirectoryProfile {
    param([string]$ConfigPath)
    try {
        $content = Get-Content $ConfigPath -Raw -Encoding UTF8
        $profile = $content | ConvertFrom-Json
        $profile | Add-Member -NotePropertyName '_SourceFilePath' -NotePropertyValue (Resolve-Path $ConfigPath).Path -Force
        $profile | Add-Member -NotePropertyName '_SourceDirectory' -NotePropertyValue (Split-Path $ConfigPath -Parent) -Force
        $profile | Add-Member -NotePropertyName '_ContentHash' -NotePropertyValue (Get-ConfigHash $content) -Force
        return $profile
    }
    catch {
        Write-Warning "PowerToys Env: Failed to read $ConfigPath - $_"
        return $null
    }
}

function Get-TrustedConfigs {
    if (Test-Path $script:TrustedConfigsPath -PathType Leaf) {
        try {
            return (Get-Content $script:TrustedConfigsPath -Raw | ConvertFrom-Json)
        }
        catch { return [PSCustomObject]@{} }
    }
    return [PSCustomObject]@{}
}

function Save-TrustedConfigs {
    param($Entries)
    $dir = Split-Path $script:TrustedConfigsPath -Parent
    if (-not (Test-Path $dir)) { New-Item -Path $dir -ItemType Directory -Force | Out-Null }
    $Entries | ConvertTo-Json -Depth 10 | Set-Content $script:TrustedConfigsPath -Encoding UTF8
}

function Test-ProfileTrusted {
    param($Profile)
    $trusted = Get-TrustedConfigs
    $path = $Profile._SourceFilePath
    $hash = $Profile._ContentHash
    $storedHash = $trusted.PSObject.Properties[$path]
    return ($null -ne $storedHash -and $storedHash.Value -eq $hash)
}

function Get-ProfileScope {
    param($Profile)
    if ($Profile.scope -and $Profile.scope -eq 'user') { return 'user' }
    return 'shell'
}

function Resolve-ProfilePaths {
    param([string[]]$Paths, [string]$BaseDir)
    $resolved = @()
    foreach ($p in $Paths) {
        $expanded = [Environment]::ExpandEnvironmentVariables($p)
        if ($expanded.StartsWith('./') -or $expanded.StartsWith('.\')) {
            $expanded = Join-Path $BaseDir $expanded | Resolve-Path -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Path
            if (-not $expanded) { continue }
        }
        $resolved += $expanded
    }
    return $resolved
}

#endregion

#region --- User-Scope Lock ---

function Test-UserScopeLock {
    if (-not (Test-Path $script:UserScopeLockPath -PathType Leaf)) { return $false }
    try {
        $lock = Get-Content $script:UserScopeLockPath -Raw | ConvertFrom-Json
        $process = Get-Process -Id $lock.pid -ErrorAction SilentlyContinue
        if ($null -eq $process) {
            # Stale lock — owning process is dead
            Remove-Item $script:UserScopeLockPath -Force -ErrorAction SilentlyContinue
            return $false
        }
        return $true
    }
    catch {
        Remove-Item $script:UserScopeLockPath -Force -ErrorAction SilentlyContinue
        return $false
    }
}

function Get-UserScopeLockInfo {
    if (Test-Path $script:UserScopeLockPath -PathType Leaf) {
        return (Get-Content $script:UserScopeLockPath -Raw | ConvertFrom-Json)
    }
    return $null
}

function Set-UserScopeLock {
    param([string]$ProfileName, [string]$ConfigDir)
    $lock = @{ profile = $ProfileName; pid = $PID; path = $ConfigDir }
    $dir = Split-Path $script:UserScopeLockPath -Parent
    if (-not (Test-Path $dir)) { New-Item -Path $dir -ItemType Directory -Force | Out-Null }
    $lock | ConvertTo-Json | Set-Content $script:UserScopeLockPath -Encoding UTF8
}

function Remove-UserScopeLock {
    if (Test-Path $script:UserScopeLockPath -PathType Leaf) {
        try {
            $lock = Get-Content $script:UserScopeLockPath -Raw | ConvertFrom-Json
            if ($lock.pid -eq $PID) {
                Remove-Item $script:UserScopeLockPath -Force -ErrorAction SilentlyContinue
            }
        }
        catch { Remove-Item $script:UserScopeLockPath -Force -ErrorAction SilentlyContinue }
    }
}

#endregion

#region --- Activation / Deactivation ---

function Invoke-ActivateShellScope {
    param($Profile)
    # Stash current env vars
    $script:SavedEnv = @{}
    if ($Profile.env) {
        $Profile.env.PSObject.Properties | ForEach-Object {
            $script:SavedEnv[$_.Name] = [Environment]::GetEnvironmentVariable($_.Name)
            [Environment]::SetEnvironmentVariable($_.Name, $_.Value)
        }
    }

    # Stash and modify PATH
    $script:SavedPath = $env:PATH
    $prepend = Resolve-ProfilePaths -Paths ($Profile.path_prepend ?? @()) -BaseDir $Profile._SourceDirectory
    $append  = Resolve-ProfilePaths -Paths ($Profile.path_append ?? @())  -BaseDir $Profile._SourceDirectory

    $newPath = $env:PATH
    if ($prepend.Count -gt 0) { $newPath = ($prepend -join ';') + ';' + $newPath }
    if ($append.Count -gt 0)  { $newPath = $newPath + ';' + ($append -join ';') }
    $env:PATH = $newPath

    $script:ActiveProfile = $Profile
    $script:ActiveProfilePath = $Profile._SourceFilePath
    $script:LastConfigHash = $Profile._ContentHash
    $script:IsDeactivated = $false
}

function Invoke-DeactivateShellScope {
    if ($null -eq $script:ActiveProfile) { return }

    # Restore env vars
    foreach ($kvp in $script:SavedEnv.GetEnumerator()) {
        if ($null -eq $kvp.Value) {
            [Environment]::SetEnvironmentVariable($kvp.Key, $null)
        }
        else {
            [Environment]::SetEnvironmentVariable($kvp.Key, $kvp.Value)
        }
    }

    # Restore PATH
    if ($null -ne $script:SavedPath) {
        $env:PATH = $script:SavedPath
    }

    $script:SavedEnv = @{}
    $script:SavedPath = $null
    $script:ActiveProfile = $null
    $script:ActiveProfilePath = $null
    $script:LastConfigHash = $null
}

function Invoke-ActivateUserScope {
    param($Profile)
    if (Test-UserScopeLock) {
        $lockInfo = Get-UserScopeLockInfo
        Write-Warning "PowerToys Env: User-scoped profile '$($lockInfo.profile)' is active in another terminal (PID $($lockInfo.pid)). Activating '$($Profile.name)' in shell-scope only."
        Invoke-ActivateShellScope $Profile
        return
    }

    # Direct registry writes using the backup naming convention
    $regKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
    if ($null -eq $regKey) {
        Write-Warning 'PowerToys Env: Failed to open HKCU\Environment registry key.'
        return
    }

    try {
        if ($Profile.env) {
            $Profile.env.PSObject.Properties | ForEach-Object {
                $varName = $_.Name
                $varValue = $_.Value
                $backupName = "${varName}${script:BackupPrefix}$($Profile.name)"

                # Backup existing value
                $existing = $regKey.GetValue($varName, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
                if ($null -ne $existing) {
                    if ($varValue.Contains('%')) {
                        $regKey.SetValue($backupName, $existing, [Microsoft.Win32.RegistryValueKind]::ExpandString)
                    }
                    else {
                        $regKey.SetValue($backupName, $existing, [Microsoft.Win32.RegistryValueKind]::String)
                    }
                }

                # Set new value
                if ($varValue.Contains('%')) {
                    $regKey.SetValue($varName, $varValue, [Microsoft.Win32.RegistryValueKind]::ExpandString)
                }
                else {
                    $regKey.SetValue($varName, $varValue, [Microsoft.Win32.RegistryValueKind]::String)
                }
            }
        }

        # Handle PATH prepend/append via registry
        $prepend = Resolve-ProfilePaths -Paths ($Profile.path_prepend ?? @()) -BaseDir $Profile._SourceDirectory
        $append  = Resolve-ProfilePaths -Paths ($Profile.path_append ?? @())  -BaseDir $Profile._SourceDirectory

        if ($prepend.Count -gt 0 -or $append.Count -gt 0) {
            $currentPath = $regKey.GetValue('PATH', '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
            $backupPathName = "PATH${script:BackupPrefix}$($Profile.name)"
            $regKey.SetValue($backupPathName, $currentPath, [Microsoft.Win32.RegistryValueKind]::ExpandString)

            $newPath = $currentPath
            if ($prepend.Count -gt 0) { $newPath = ($prepend -join ';') + ';' + $newPath }
            if ($append.Count -gt 0)  { $newPath = $newPath + ';' + ($append -join ';') }
            $regKey.SetValue('PATH', $newPath, [Microsoft.Win32.RegistryValueKind]::ExpandString)
        }
    }
    finally {
        $regKey.Dispose()
    }

    # Broadcast WM_SETTINGCHANGE
    [PowerToysEnvHook.NativeMethods]::BroadcastSettingChange()

    Set-UserScopeLock -ProfileName $Profile.name -ConfigDir $Profile._SourceDirectory
    $script:ActiveProfile = $Profile
    $script:ActiveProfilePath = $Profile._SourceFilePath
    $script:LastConfigHash = $Profile._ContentHash
    $script:IsDeactivated = $false
}

function Invoke-DeactivateUserScope {
    if ($null -eq $script:ActiveProfile) { return }

    $profileName = $script:ActiveProfile.name
    $regKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
    if ($null -eq $regKey) { return }

    try {
        # Restore backed-up env vars
        if ($script:ActiveProfile.env) {
            $script:ActiveProfile.env.PSObject.Properties | ForEach-Object {
                $varName = $_.Name
                $backupName = "${varName}${script:BackupPrefix}${profileName}"

                # Remove the profile's value
                $regKey.DeleteValue($varName, $false)

                # Restore backup if it exists
                $backup = $regKey.GetValue($backupName, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
                if ($null -ne $backup) {
                    if ($backup.Contains('%')) {
                        $regKey.SetValue($varName, $backup, [Microsoft.Win32.RegistryValueKind]::ExpandString)
                    }
                    else {
                        $regKey.SetValue($varName, $backup, [Microsoft.Win32.RegistryValueKind]::String)
                    }
                    $regKey.DeleteValue($backupName, $false)
                }
            }
        }

        # Restore PATH backup
        $backupPathName = "PATH${script:BackupPrefix}${profileName}"
        $backupPath = $regKey.GetValue($backupPathName, $null, [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
        if ($null -ne $backupPath) {
            $regKey.SetValue('PATH', $backupPath, [Microsoft.Win32.RegistryValueKind]::ExpandString)
            $regKey.DeleteValue($backupPathName, $false)
        }
    }
    finally {
        $regKey.Dispose()
    }

    [PowerToysEnvHook.NativeMethods]::BroadcastSettingChange()
    Remove-UserScopeLock

    $script:ActiveProfile = $null
    $script:ActiveProfilePath = $null
    $script:LastConfigHash = $null
}

#endregion

#region --- Prompt Hook ---

$script:OriginalPrompt = $null

function Install-PromptHook {
    # Save original prompt function
    $script:OriginalPrompt = Get-Command prompt -ErrorAction SilentlyContinue | Select-Object -ExpandProperty ScriptBlock

    function global:prompt {
        # Check directory on every prompt (with caching)
        $currentDir = (Get-Location).Path
        if ($currentDir -ne $script:LastCheckedDir -and -not $script:IsDeactivated) {
            $script:LastCheckedDir = $currentDir
            Update-DirectoryProfile $currentDir
        }

        # Build prompt with optional indicator
        $indicator = ''
        if ($script:ActiveProfile -and $script:ShowPromptIndicator) {
            $indicator = "[PowerToys Env: $($script:ActiveProfile.name)] "
        }

        # Call original prompt
        $originalOutput = if ($script:OriginalPrompt) { & $script:OriginalPrompt } else { "PS $($executionContext.SessionState.Path.CurrentLocation)> " }
        return "${indicator}${originalOutput}"
    }
}

function Update-DirectoryProfile {
    param([string]$CurrentDir)
    $configPath = Find-ConfigFile $CurrentDir

    if ($null -eq $configPath) {
        # No config in this tree — deactivate if active
        if ($null -ne $script:ActiveProfile) {
            $scope = Get-ProfileScope $script:ActiveProfile
            if ($scope -eq 'user') { Invoke-DeactivateUserScope }
            else { Invoke-DeactivateShellScope }
        }
        return
    }

    # Same config file and hash — no change needed
    if ($configPath -eq $script:ActiveProfilePath) {
        $content = Get-Content $configPath -Raw -Encoding UTF8
        $hash = Get-ConfigHash $content
        if ($hash -eq $script:LastConfigHash) { return }
        # Config changed on disk — re-activate
    }

    # Different config or changed content — switch
    $profile = Read-DirectoryProfile $configPath
    if ($null -eq $profile) { return }

    # Trust check
    if (-not (Test-ProfileTrusted $profile)) {
        Write-Host ''
        Write-Host "PowerToys Env: Untrusted config detected at $configPath" -ForegroundColor Yellow
        Write-Host "  Profile: $($profile.name) | Scope: $(Get-ProfileScope $profile)" -ForegroundColor Yellow
        $response = Read-Host '  Trust and activate? [y/N]'
        if ($response -ne 'y' -and $response -ne 'Y') {
            Write-Host '  Skipped. Run "ptenv trust" to trust this config later.' -ForegroundColor DarkGray
            return
        }
        # Trust it
        $trusted = Get-TrustedConfigs
        $trusted | Add-Member -NotePropertyName $profile._SourceFilePath -NotePropertyValue $profile._ContentHash -Force
        Save-TrustedConfigs $trusted
    }

    # Deactivate current if switching
    if ($null -ne $script:ActiveProfile) {
        $oldScope = Get-ProfileScope $script:ActiveProfile
        if ($oldScope -eq 'user') { Invoke-DeactivateUserScope }
        else { Invoke-DeactivateShellScope }
    }

    # Activate new
    $scope = Get-ProfileScope $profile
    if ($scope -eq 'user') { Invoke-ActivateUserScope $profile }
    else { Invoke-ActivateShellScope $profile }
}

#endregion

#region --- ptenv CLI ---

function Invoke-Ptenv {
    param(
        [Parameter(Position = 0)]
        [string]$Command,

        [Parameter(Position = 1, ValueFromRemainingArguments = $true)]
        [string[]]$Args
    )

    switch ($Command) {
        'status'     { Invoke-PtenvStatus }
        'init'       { Invoke-PtenvInit @Args }
        'add'        { Invoke-PtenvAdd @Args }
        'path'       { Invoke-PtenvPath @Args }
        'diff'       { Invoke-PtenvDiff }
        'trust'      { Invoke-PtenvTrust @Args }
        'doctor'     { Invoke-PowerToysEnvDoctor }
        'edit'       { Invoke-PtenvEdit }
        'deactivate' { Invoke-PtenvDeactivate }
        'activate'   { Invoke-PtenvActivate @Args }
        'hook'       { Invoke-PtenvHook @Args }
        default {
            Write-Host 'Usage: ptenv <command>' -ForegroundColor Cyan
            Write-Host ''
            Write-Host 'Commands:'
            Write-Host '  status      Show active directory profile and env var overrides'
            Write-Host '  init        Create a .powertoys-env.json template'
            Write-Host '  add         Add or update an env var in the config'
            Write-Host '  path        Add PATH entries (prepend/append)'
            Write-Host '  diff        Preview env changes without applying'
            Write-Host '  trust       Mark a config as trusted'
            Write-Host '  doctor      Run environment health diagnostics'
            Write-Host '  edit        Open the config in your editor'
            Write-Host '  deactivate  Temporarily deactivate the active profile'
            Write-Host '  activate    Re-activate a directory profile'
            Write-Host '  hook        Output shell hook setup command'
        }
    }
}

function Invoke-PtenvStatus {
    if ($null -eq $script:ActiveProfile) {
        Write-Host 'No directory profile active.' -ForegroundColor DarkGray
        return
    }

    Write-Host "Active profile: $($script:ActiveProfile.name)" -ForegroundColor Green
    Write-Host "  Config: $($script:ActiveProfilePath)"
    Write-Host "  Scope: $(Get-ProfileScope $script:ActiveProfile)"
    Write-Host ''

    if ($script:ActiveProfile.env) {
        Write-Host '  Environment variables:' -ForegroundColor Cyan
        $script:ActiveProfile.env.PSObject.Properties | ForEach-Object {
            Write-Host "    $($_.Name) = $($_.Value)"
        }
    }

    $prepend = $script:ActiveProfile.path_prepend
    $append = $script:ActiveProfile.path_append
    if ($prepend -and $prepend.Count -gt 0) {
        Write-Host '  PATH prepend:' -ForegroundColor Cyan
        $prepend | ForEach-Object { Write-Host "    $_" }
    }
    if ($append -and $append.Count -gt 0) {
        Write-Host '  PATH append:' -ForegroundColor Cyan
        $append | ForEach-Object { Write-Host "    $_" }
    }
}

function Invoke-PtenvInit {
    param(
        [string]$Name,
        [string[]]$Env,
        [string[]]$PathPrepend
    )

    $configPath = Join-Path (Get-Location).Path $script:ConfigFileName
    if (Test-Path $configPath) {
        Write-Warning "Config already exists: $configPath. Use 'ptenv edit' instead."
        return
    }

    $profileName = if ($Name) { $Name } else { Split-Path (Get-Location).Path -Leaf }
    $envObj = [ordered]@{}
    if ($Env) {
        foreach ($e in $Env) {
            $parts = $e -split '=', 2
            if ($parts.Count -eq 2) { $envObj[$parts[0]] = $parts[1] }
        }
    }

    $profile = [ordered]@{
        name         = $profileName
        env          = $envObj
        path_prepend = @( $(if ($PathPrepend) { $PathPrepend } else { @() }) )
        path_append  = @()
        scope        = 'shell'
    }

    $profile | ConvertTo-Json -Depth 10 | Set-Content $configPath -Encoding UTF8
    Write-Host "Created: $configPath" -ForegroundColor Green
}

function Invoke-PtenvAdd {
    param(
        [Parameter(Position = 0, Mandatory)]
        [string]$VarName,
        [Parameter(Position = 1, Mandatory)]
        [string]$VarValue
    )

    $configPath = Join-Path (Get-Location).Path $script:ConfigFileName
    if (-not (Test-Path $configPath)) {
        Write-Host 'No config found. Creating one first...' -ForegroundColor Yellow
        Invoke-PtenvInit
    }

    $content = Get-Content $configPath -Raw | ConvertFrom-Json
    if (-not $content.env) {
        $content | Add-Member -NotePropertyName 'env' -NotePropertyValue ([PSCustomObject]@{}) -Force
    }
    if ($content.env.PSObject.Properties[$VarName]) {
        $content.env.$VarName = $VarValue
    }
    else {
        $content.env | Add-Member -NotePropertyName $VarName -NotePropertyValue $VarValue -Force
    }

    $content | ConvertTo-Json -Depth 10 | Set-Content $configPath -Encoding UTF8
    Write-Host "Set $VarName = $VarValue in $configPath" -ForegroundColor Green
}

function Invoke-PtenvPath {
    param(
        [Parameter(Position = 0, Mandatory)]
        [ValidateSet('prepend', 'append')]
        [string]$Action,
        [Parameter(Position = 1, Mandatory)]
        [string]$Dir
    )

    $configPath = Join-Path (Get-Location).Path $script:ConfigFileName
    if (-not (Test-Path $configPath)) {
        Write-Host 'No config found. Creating one first...' -ForegroundColor Yellow
        Invoke-PtenvInit
    }

    $content = Get-Content $configPath -Raw | ConvertFrom-Json
    $fieldName = "path_$Action"

    if (-not $content.$fieldName) {
        $content | Add-Member -NotePropertyName $fieldName -NotePropertyValue @() -Force
    }

    $existing = @($content.$fieldName)
    if ($existing -contains $Dir) {
        Write-Host "$Dir already in $fieldName" -ForegroundColor Yellow
        return
    }

    $existing += $Dir
    $content.$fieldName = $existing
    $content | ConvertTo-Json -Depth 10 | Set-Content $configPath -Encoding UTF8
    Write-Host "Added $Dir to $fieldName" -ForegroundColor Green
}

function Invoke-PtenvDiff {
    $configPath = Find-ConfigFile (Get-Location).Path
    if (-not $configPath) {
        Write-Host 'No .powertoys-env.json found in current directory tree.' -ForegroundColor Yellow
        return
    }

    $profile = Read-DirectoryProfile $configPath
    if (-not $profile) { return }

    $changes = @()

    # Env var diff
    if ($profile.env) {
        $profile.env.PSObject.Properties | ForEach-Object {
            $current = [Environment]::GetEnvironmentVariable($_.Name)
            $proposed = $_.Value
            $type = if ($null -eq $current) { '+' } elseif ($current -ne $proposed) { '~' } else { '=' }
            if ($type -ne '=') {
                $changes += [PSCustomObject]@{
                    Change   = $type
                    Variable = $_.Name
                    Current  = $(if ($null -eq $current) { '(not set)' } else { $current })
                    Proposed = $proposed
                }
            }
        }
    }

    # PATH diff
    $prepend = $profile.path_prepend
    $append = $profile.path_append
    if (($prepend -and $prepend.Count -gt 0) -or ($append -and $append.Count -gt 0)) {
        $changes += [PSCustomObject]@{
            Change   = '~'
            Variable = 'PATH'
            Current  = '(current PATH)'
            Proposed = "prepend: $($prepend -join ', ') | append: $($append -join ', ')"
        }
    }

    if ($changes.Count -eq 0) {
        Write-Host 'No changes.' -ForegroundColor DarkGray
    }
    else {
        $changes | Format-Table -AutoSize
    }
}

function Invoke-PtenvTrust {
    param([string]$Path)

    $targetDir = if ($Path) { Resolve-Path $Path -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Path } else { (Get-Location).Path }
    $configPath = Join-Path $targetDir $script:ConfigFileName
    if (-not (Test-Path $configPath)) {
        $configPath = Find-ConfigFile $targetDir
        if (-not $configPath) {
            Write-Warning "No $($script:ConfigFileName) found at $targetDir"
            return
        }
    }

    $profile = Read-DirectoryProfile $configPath
    if (-not $profile) { return }

    $trusted = Get-TrustedConfigs
    $trusted | Add-Member -NotePropertyName $profile._SourceFilePath -NotePropertyValue $profile._ContentHash -Force
    Save-TrustedConfigs $trusted
    Write-Host "Trusted: $($profile._SourceFilePath)" -ForegroundColor Green
}

function Invoke-PtenvEdit {
    $configPath = Join-Path (Get-Location).Path $script:ConfigFileName
    if (-not (Test-Path $configPath)) {
        Write-Host 'No config found. Creating one first...' -ForegroundColor Yellow
        Invoke-PtenvInit
    }

    $editor = $env:EDITOR
    if (-not $editor -and (Get-Command code -ErrorAction SilentlyContinue)) { $editor = 'code' }
    if (-not $editor) { $editor = 'notepad' }

    & $editor $configPath
}

function Invoke-PtenvDeactivate {
    if ($null -eq $script:ActiveProfile) {
        Write-Host 'No active profile to deactivate.' -ForegroundColor Yellow
        return
    }

    $scope = Get-ProfileScope $script:ActiveProfile
    $name = $script:ActiveProfile.name
    if ($scope -eq 'user') { Invoke-DeactivateUserScope }
    else { Invoke-DeactivateShellScope }
    $script:IsDeactivated = $true
    Write-Host "Deactivated: $name" -ForegroundColor Green
}

function Invoke-PtenvActivate {
    param([string]$Path)

    $targetDir = if ($Path) { Resolve-Path $Path -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Path } else { (Get-Location).Path }
    $configPath = Find-ConfigFile $targetDir
    if (-not $configPath) {
        Write-Warning "No $($script:ConfigFileName) found in $targetDir tree."
        return
    }

    $profile = Read-DirectoryProfile $configPath
    if (-not $profile) { return }

    if (-not (Test-ProfileTrusted $profile)) {
        Write-Warning "Config is not trusted. Run 'ptenv trust' first."
        return
    }

    # Deactivate current if any
    if ($null -ne $script:ActiveProfile) {
        $oldScope = Get-ProfileScope $script:ActiveProfile
        if ($oldScope -eq 'user') { Invoke-DeactivateUserScope }
        else { Invoke-DeactivateShellScope }
    }

    $scope = Get-ProfileScope $profile
    if ($scope -eq 'user') { Invoke-ActivateUserScope $profile }
    else { Invoke-ActivateShellScope $profile }

    $script:IsDeactivated = $false
    Write-Host "Activated: $($profile.name) ($scope scope)" -ForegroundColor Green
}

function Invoke-PtenvHook {
    param([string]$Shell = 'pwsh')
    $modulePath = Join-Path $script:PTDataRoot 'ShellIntegration\PowerToysEnvHook.psm1'
    Write-Host "Import-Module `"$modulePath`"" -ForegroundColor Cyan
}

#endregion

#region --- ptenv Doctor (Diagnostics) ---

function Invoke-PowerToysEnvDoctor {
    [CmdletBinding()]
    param(
        [switch]$OutputFormat  # Reserved for future JSON output
    )

    Write-Host ''
    Write-Host '  PowerToys Environment Doctor' -ForegroundColor Cyan
    Write-Host '  ============================' -ForegroundColor Cyan
    Write-Host ''

    # 1. Duplicate PATH entries
    $pathEntries = ($env:PATH -split ';') | Where-Object { $_ -ne '' }
    $seen = @{}; $dupes = @()
    foreach ($entry in $pathEntries) {
        $normalized = $entry.TrimEnd('\', '/')
        if ($seen.ContainsKey($normalized)) { $dupes += $normalized }
        else { $seen[$normalized] = $true }
    }
    if ($dupes.Count -eq 0) {
        Write-Host '  [OK] No duplicate PATH entries' -ForegroundColor Green
    }
    else {
        Write-Host "  [!!] $($dupes.Count) duplicate PATH entries:" -ForegroundColor Yellow
        $dupes | ForEach-Object { Write-Host "        $_" -ForegroundColor Yellow }
    }

    # 2. Broken PATH entries
    $broken = @()
    foreach ($entry in $pathEntries) {
        $expanded = [Environment]::ExpandEnvironmentVariables($entry)
        if (-not (Test-Path $expanded -PathType Container -ErrorAction SilentlyContinue)) {
            $broken += $entry
        }
    }
    if ($broken.Count -eq 0) {
        Write-Host '  [OK] All PATH directories exist' -ForegroundColor Green
    }
    else {
        Write-Host "  [!!] $($broken.Count) broken PATH entries (directories don't exist):" -ForegroundColor Yellow
        $broken | ForEach-Object { Write-Host "        $_" -ForegroundColor Yellow }
    }

    # 3. Shadowed tools
    $tools = @('python.exe', 'node.exe', 'java.exe', 'go.exe', 'rustc.exe', 'ruby.exe', 'dotnet.exe')
    $shadowCount = 0
    foreach ($tool in $tools) {
        $locations = @()
        foreach ($entry in $pathEntries) {
            $expanded = [Environment]::ExpandEnvironmentVariables($entry)
            $fullPath = Join-Path $expanded $tool
            if (Test-Path $fullPath -PathType Leaf -ErrorAction SilentlyContinue) {
                $locations += $expanded
            }
        }
        if ($locations.Count -gt 1) {
            $shadowCount++
            Write-Host "  [!!] $tool found in $($locations.Count) locations (active: $($locations[0]))" -ForegroundColor Yellow
            $locations | Select-Object -Skip 1 | ForEach-Object {
                Write-Host "        shadowed: $_" -ForegroundColor DarkGray
            }
        }
    }
    if ($shadowCount -eq 0) {
        Write-Host '  [OK] No shadowed tools detected' -ForegroundColor Green
    }

    # 4. Active directory profile
    if ($null -ne $script:ActiveProfile) {
        Write-Host "  [OK] Active profile: $($script:ActiveProfile.name) ($(Get-ProfileScope $script:ActiveProfile) scope)" -ForegroundColor Green
    }
    else {
        Write-Host '  [--] No directory profile active' -ForegroundColor DarkGray
    }

    # 5. Shell hook status
    $modulePath = Join-Path $script:PTDataRoot 'ShellIntegration\PowerToysEnvHook.psm1'
    if (Test-Path $modulePath) {
        Write-Host '  [OK] Shell hook module deployed' -ForegroundColor Green
    }
    else {
        Write-Host '  [!!] Shell hook module not found. Enable directory profiles in PowerToys Settings.' -ForegroundColor Yellow
    }

    # 6. User-scope lock
    if (Test-UserScopeLock) {
        $lockInfo = Get-UserScopeLockInfo
        Write-Host "  [!!] User-scope lock held by PID $($lockInfo.pid) for profile '$($lockInfo.profile)'" -ForegroundColor Yellow
    }
    else {
        Write-Host '  [OK] No user-scope lock active' -ForegroundColor Green
    }

    Write-Host ''
}

#endregion

#region --- Tab Completion ---

Register-ArgumentCompleter -CommandName Invoke-Ptenv -ParameterName Command -ScriptBlock {
    param($commandName, $parameterName, $wordToComplete, $commandAst, $fakeBoundParameters)
    @('status', 'init', 'add', 'path', 'diff', 'trust', 'doctor', 'edit', 'deactivate', 'activate', 'hook') |
        Where-Object { $_ -like "${wordToComplete}*" } |
        ForEach-Object { [System.Management.Automation.CompletionResult]::new($_, $_, 'ParameterValue', $_) }
}

#endregion

#region --- Module Init ---

# Create alias
Set-Alias -Name ptenv -Value Invoke-Ptenv -Scope Global

# Install prompt hook
Install-PromptHook

# Cleanup on module removal
$MyInvocation.MyCommand.ScriptBlock.Module.OnRemove = {
    # Deactivate any active profile
    if ($null -ne $script:ActiveProfile) {
        $scope = Get-ProfileScope $script:ActiveProfile
        if ($scope -eq 'user') { Invoke-DeactivateUserScope }
        else { Invoke-DeactivateShellScope }
    }

    # Restore original prompt
    if ($null -ne $script:OriginalPrompt) {
        Set-Item Function:\prompt $script:OriginalPrompt
    }

    Remove-Item Alias:\ptenv -ErrorAction SilentlyContinue
}

# Export functions
Export-ModuleMember -Function Invoke-Ptenv, Invoke-PowerToysEnvDoctor -Alias ptenv

#endregion
