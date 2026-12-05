[CmdletBinding()]
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\LOCKDOWN Protocol",
    [switch]$WithProbe
)

$ErrorActionPreference = "Stop"

$repo = Split-Path -Parent $PSScriptRoot
$mods = Join-Path $GameDir "LockdownProtocol\Binaries\Win64\ue4ss\Mods"
if (-not (Test-Path $mods)) {
    throw "UE4SS Mods folder not found: $mods"
}

$backupRoot = Join-Path $env:LOCALAPPDATA "lp-tts\backups"
New-Item -ItemType Directory -Force -Path $backupRoot | Out-Null

function Deploy-Mod {
    param(
        [string]$Name,
        [string]$Source
    )

    if (-not (Test-Path $Source)) {
        throw "Mod source not found: $Source"
    }

    $target = Join-Path $mods $Name

    if (Test-Path $target) {
        $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
        $backup = Join-Path $backupRoot "$Name-$stamp"
        New-Item -ItemType Directory -Force -Path $backup | Out-Null
        Copy-Item -Path (Join-Path $target "*") -Destination $backup -Recurse -Force
        Remove-Item -Path $target -Recurse -Force
        Write-Host "Backed up $Name -> $backup"
    }

    Copy-Item -Path $Source -Destination $target -Recurse -Force
    Write-Host "Deployed $Name -> $target"
}

Deploy-Mod -Name "lp-tts" -Source (Join-Path $repo "mod\lp-tts")

# lp-tts is intentionally hook-free: it renders nothing in the game process,
# so it cannot collide with DexPatch, jrGUI or any other Present/ImGui overlay.
# The visible panel is drawn by the desktop app instead.

if ($WithProbe) {
    Deploy-Mod -Name "lp-tts-probe" -Source (Join-Path $repo "mod\lp-tts-probe")
}

Write-Host ""
Write-Host "Done. Start the game; the mods load automatically."
Write-Host "Overlay panel: F8 in game, or Ctrl+Alt+T anywhere. Probe log: $env:LOCALAPPDATA\lp-tts\probe.log"
