<#
.SYNOPSIS
    Environment Variables improvements demo script.
    Run each section one at a time (select lines and press F8, or paste into terminal).

.DESCRIPTION
    Pre-requisites:
    1. Build the GUI:  .\tools\build\build.cmd -Path src\modules\EnvironmentVariables\EnvironmentVariables -Platform x64 -Configuration Debug /p:SpectreMitigation=false
    2. Build the CLI:  dotnet build src/modules/EnvironmentVariables/EnvironmentVariablesCLI/EnvironmentVariablesCLI.csproj -c Debug -p:Platform=x64
    3. Run this setup section first to load demo profiles.
#>

# ============================================================
# SETUP — Run this once before the demo
# ============================================================

$profilesPath = Join-Path $env:LOCALAPPDATA "Microsoft\PowerToys\EnvironmentVariables\profiles.json"
$guiExe       = ".\x64\Debug\WinUI3Apps\PowerToys.EnvironmentVariables.exe"
$cliExe       = ".\x64\Debug\WinUI3Apps\powertoys-env.exe"

# Seed three demo profiles
$json = @'
[
  {
    "Id": "a1b2c3d4-1111-4000-a000-000000000001",
    "Name": "Node 18 Dev",
    "IsEnabled": false,
    "Variables": [
      { "Name": "NODE_HOME", "Values": "C:\\Program Files\\nodejs", "ApplyToSystem": false },
      { "Name": "NODE_ENV", "Values": "development", "ApplyToSystem": false },
      { "Name": "NPM_CONFIG_REGISTRY", "Values": "https://registry.npmjs.org", "ApplyToSystem": false }
    ]
  },
  {
    "Id": "a1b2c3d4-2222-4000-a000-000000000002",
    "Name": "Python ML",
    "IsEnabled": false,
    "Variables": [
      { "Name": "PYTHON_HOME", "Values": "C:\\Python311", "ApplyToSystem": false },
      { "Name": "VIRTUAL_ENV", "Values": "C:\\Projects\\ml-pipeline\\.venv", "ApplyToSystem": false },
      { "Name": "CUDA_PATH", "Values": "C:\\Program Files\\NVIDIA GPU Computing Toolkit\\CUDA\\v12.0", "ApplyToSystem": false },
      { "Name": "PYTORCH_CUDA_ALLOC_CONF", "Values": "expandable_segments:True", "ApplyToSystem": false }
    ]
  },
  {
    "Id": "a1b2c3d4-3333-4000-a000-000000000003",
    "Name": "Java Spring",
    "IsEnabled": false,
    "Variables": [
      { "Name": "JAVA_HOME", "Values": "C:\\Program Files\\Java\\jdk-21", "ApplyToSystem": false },
      { "Name": "MAVEN_HOME", "Values": "C:\\Tools\\apache-maven-3.9.6", "ApplyToSystem": false },
      { "Name": "SPRING_PROFILES_ACTIVE", "Values": "dev,debug", "ApplyToSystem": false },
      { "Name": "GRADLE_HOME", "Values": "C:\\Tools\\oldGradle", "ApplyToSystem": false }
    ]
  }
]
'@

Set-Content -Path $profilesPath -Value $json -Encoding UTF8
Write-Host "Demo profiles written to $profilesPath" -ForegroundColor Green

# ============================================================
# ACT 1: GUI — Launch the app
# ============================================================
# Talking point: "Let me show you the improved Environment Variables experience."

Start-Process $guiExe

# ────────────────────────────────────────────────────────────
# DEMO STEP 1: Search & Filter
# ────────────────────────────────────────────────────────────
# In the GUI:
#   1. Look at the right panel — "Applied Variables" shows all current env vars
#   2. Click the search box at the top of the Applied Variables panel
#   3. Type "PATH" → list instantly filters to PATH and any *PATH* variables
#   4. Clear, type "JAVA" → shows JAVA_HOME if Java is installed
#   5. Clear the search
#
# Talking point: "No more scrolling through 50+ variables. Instant search."

# ────────────────────────────────────────────────────────────
# DEMO STEP 2: Split-Path Editing
# ────────────────────────────────────────────────────────────
# In the GUI:
#   1. Find the PATH variable (use search if needed)
#   2. Click to edit it
#   3. Notice it auto-detected the semicolons and split into individual rows
#   4. Each path segment is its own editable text box
#   5. Drag a row to reorder it (or use the up/down arrows)
#   6. Cancel out (don't save changes to real PATH)
#
# Talking point: "PATH editing used to mean squinting at one giant semicolon
#   string. Now each entry is a separate row you can drag to reorder."

# ────────────────────────────────────────────────────────────
# DEMO STEP 3: Profiles & Source Badges
# ────────────────────────────────────────────────────────────
# In the GUI:
#   1. Look at the left panel — three profiles: Node 18 Dev, Python ML, Java Spring
#   2. Click on "Node 18 Dev" to expand it — shows NODE_HOME, NODE_ENV, etc.
#   3. Point out the User/System badges on variables in the right panel
#
# Talking point: "You can see at a glance where every variable comes from —
#   user, system, or which profile set it."

# ────────────────────────────────────────────────────────────
# DEMO STEP 4: Diff Preview (before activating a profile)
# ────────────────────────────────────────────────────────────
# In the GUI:
#   1. Toggle the "Node 18 Dev" profile to enabled
#   2. A diff preview dialog appears showing:
#      + NODE_HOME = C:\Program Files\nodejs  (green — will be added)
#      + NODE_ENV = development               (green — will be added)
#      + NPM_CONFIG_REGISTRY = https://...    (green — will be added)
#   3. Click "Apply" to confirm, or "Cancel" to back out
#
# Talking point: "Before any change is applied, you see exactly what will
#   happen — green for new, yellow for modified, red for removed."

# ────────────────────────────────────────────────────────────
# DEMO STEP 5: Diagnostics
# ────────────────────────────────────────────────────────────
# In the GUI:
#   1. Click "Run Environment Diagnostics" button
#   2. Results appear: checks for duplicate PATH entries, broken paths,
#      and shadowed tools (e.g., python.exe in multiple PATH directories)
#   3. If "Java Spring" profile is active, GRADLE_HOME = C:\Tools\oldGradle
#      should be flagged as a nonexistent path
#
# Talking point: "The diagnostics check catches problems before they bite —
#   broken paths, duplicates, and shadowed tools."


# ============================================================
# ACT 2: CLI — Switch to the terminal
# ============================================================
# Talking point: "But developers live in the terminal.
#   So we built a CLI that shares the same profiles."

# ────────────────────────────────────────────────────────────
# DEMO STEP 6: List profiles from the terminal
# ────────────────────────────────────────────────────────────

& $cliExe list

# Expected output:
#   Status     Name                            Variables
#   ────────────────────────────────────────────────────
#     off      Node 18 Dev                             3
#     off      Python ML                               4
#     off      Java Spring                             4

# ────────────────────────────────────────────────────────────
# DEMO STEP 7: Preview changes with diff
# ────────────────────────────────────────────────────────────

& $cliExe diff "Python ML"

# Expected output (color-coded in terminal):
#   Profile: Python ML
#   ────────────────────────────────────────────────────
#   + PYTHON_HOME = C:\Python311  [User]
#   + VIRTUAL_ENV = C:\Projects\ml-pipeline\.venv  [User]
#   + CUDA_PATH = C:\Program Files\NVIDIA GPU Computing Toolkit\CUDA\v12.0  [User]
#   + PYTORCH_CUDA_ALLOC_CONF = expandable_segments:True  [User]
#
# Talking point: "Same safety net as the GUI — always preview before you commit."

# ────────────────────────────────────────────────────────────
# DEMO STEP 8: Activate a profile
# ────────────────────────────────────────────────────────────

& $cliExe use "Node 18 Dev"

# Now verify it took effect:
& $cliExe list
# Node 18 Dev should now show "ACTIVE"

# ────────────────────────────────────────────────────────────
# DEMO STEP 9: Switch profiles (one command)
# ────────────────────────────────────────────────────────────

& $cliExe use "Python ML"

# This deactivates Node 18 Dev and activates Python ML in one step.
& $cliExe list
# Python ML → ACTIVE, Node 18 Dev → off
#
# Talking point: "One command to switch. No dialogs, no clicking through menus."

# ────────────────────────────────────────────────────────────
# DEMO STEP 10: Deactivate everything
# ────────────────────────────────────────────────────────────

& $cliExe off

& $cliExe list
# All profiles → off
#
# Talking point: "And one command to clean up."

# ────────────────────────────────────────────────────────────
# DEMO STEP 11: Export & Import (team sharing)
# ────────────────────────────────────────────────────────────

# Export a profile to a file your team can share
& $cliExe export "Node 18 Dev" -o "$env:TEMP\node18-profile.json"
Write-Host "`nExported to: $env:TEMP\node18-profile.json" -ForegroundColor Cyan
Get-Content "$env:TEMP\node18-profile.json"

# A teammate would import it with:
#   powertoys-env import .\node18-profile.json
#
# Talking point: "Export a profile, drop it in your repo's docs folder,
#   new team members import it in one command. Onboarding done."

# ────────────────────────────────────────────────────────────
# DEMO STEP 12: GUI stays in sync
# ────────────────────────────────────────────────────────────
# Switch back to the GUI window — it reads the same profiles.json.
# Any profile you activated/deactivated from the CLI is reflected there.
#
# Talking point: "One source of truth. Two interfaces. Zero friction."


# ============================================================
# CLEANUP — Run after the demo to remove demo variables
# ============================================================

# Deactivate all profiles so no demo vars linger in the registry
& $cliExe off

# Optionally reset profiles.json to empty
# Set-Content -Path $profilesPath -Value "[]" -Encoding UTF8
# Write-Host "Profiles reset." -ForegroundColor Yellow
