# Builds the distributable installer.
#
#   powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1
#
# It publishes LpTTs as a self-contained single file, bundles it with the Lua
# mod and UE4SS, and embeds that zip inside LpTTs-Setup.exe. Other users need no
# .NET runtime, no UE4SS install and no network connection.
#
# UE4SS is read from an existing install. Point the script at one with
#   -Ue4ssSource "D:\SteamLibrary\...\Binaries\Win64"
# or set UE4SS_SOURCE. Without it the script looks in the usual Steam libraries.

[CmdletBinding()]
param(
    [string]$Ue4ssSource,
    [switch]$SkipUe4ss
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$payload = Join-Path $root 'installer\payload'
$appOut = Join-Path $payload 'app'
$modOut = Join-Path $payload 'mod\lp-tts'
$ue4ssOut = Join-Path $payload 'ue4ss'
$payloadZip = Join-Path $root 'installer\LpTTsInstaller\payload.zip'
$dist = Join-Path $root 'dist'

function Invoke-DotNet {
    param([string[]]$Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE."
    }
}

function Find-SteamLibraries {
    $roots = New-Object System.Collections.Generic.List[string]
    foreach ($key in @(
        @('HKCU:\Software\Valve\Steam', 'SteamPath'),
        @('HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'InstallPath'),
        @('HKLM:\SOFTWARE\Valve\Steam', 'InstallPath'))) {
        try {
            $value = (Get-ItemProperty -Path $key[0] -Name $key[1] -ErrorAction Stop).$($key[1])
            if ($value) { [void]$roots.Add($value.Replace('/', '\').TrimEnd('\')) }
        } catch { }
    }
    foreach ($fallback in @(
        'C:\Program Files (x86)\Steam',
        'C:\Program Files\Steam',
        'D:\SteamLibrary',
        'E:\SteamLibrary',
        'D:\Steam',
        'E:\Steam')) {
        [void]$roots.Add($fallback)
    }

    $libraries = New-Object System.Collections.Generic.List[string]
    foreach ($steam in $roots) {
        if (-not (Test-Path $steam)) { continue }
        $vdf = Join-Path $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($match in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $library = $match.Groups[1].Value.Replace('\\', '\').TrimEnd('\')
                if ((Test-Path $library) -and -not $libraries.Contains($library)) {
                    [void]$libraries.Add($library)
                }
            }
        }
        if (-not $libraries.Contains($steam)) { [void]$libraries.Add($steam) }
    }

    return $libraries
}

function Find-Ue4ssWin64 {
    $candidates = @()
    if ($Ue4ssSource) { $candidates += $Ue4ssSource }
    if ($env:UE4SS_SOURCE) { $candidates += $env:UE4SS_SOURCE }

    foreach ($library in Find-SteamLibraries) {
        $candidates += Join-Path $library 'steamapps\common\LOCKDOWN Protocol\LockdownProtocol\Binaries\Win64'
    }

    foreach ($candidate in $candidates) {
        if (-not $candidate) { continue }
        $candidate = $candidate.Replace('/', '\').TrimEnd('\')
        if (Test-Path (Join-Path $candidate 'ue4ss\UE4SS.dll')) {
            return $candidate
        }
    }

    return $null
}

function Copy-Ue4ss {
    param([string]$Source, [string]$Destination)

    $sourceUe4ss = Join-Path $Source 'ue4ss'
    if (-not (Test-Path (Join-Path $sourceUe4ss 'UE4SS.dll'))) {
        throw "UE4SS.dll was not found in $sourceUe4ss."
    }

    $destinationUe4ss = Join-Path $Destination 'ue4ss'
    New-Item -ItemType Directory -Force -Path $destinationUe4ss | Out-Null

    # The proxy DLL the game loads, under whatever name UE4SS was installed as.
    $proxies = @('dwmapi.dll', 'xinput1_3.dll', 'winmm.dll', 'version.dll', 'd3d11.dll')
    $proxyCount = 0
    foreach ($proxy in $proxies) {
        $path = Join-Path $Source $proxy
        if (Test-Path $path) {
            Copy-Item $path $Destination -Force
            $proxyCount++
        }
    }

    if ($proxyCount -eq 0) {
        throw ("No UE4SS proxy DLL (dwmapi.dll, xinput1_3.dll, ...) was found in $Source. " +
               'Point -Ue4ssSource at the game''s Binaries\Win64 folder.')
    }

    foreach ($pattern in @('boost_*.dll', 'tbb*.dll')) {
        Get-ChildItem $Source -File -Filter $pattern -ErrorAction SilentlyContinue |
            Copy-Item -Destination $Destination -Force
    }

    foreach ($file in @('UE4SS.dll', 'UE4SS-settings.ini', 'LICENSE')) {
        $path = Join-Path $sourceUe4ss $file
        if (Test-Path $path) {
            Copy-Item $path $destinationUe4ss -Force
        }
    }

    $signatures = Join-Path $sourceUe4ss 'UE4SS_Signatures'
    if (Test-Path $signatures) {
        Copy-Item $signatures (Join-Path $destinationUe4ss 'UE4SS_Signatures') -Recurse -Force
    }
}

Write-Host 'Drawing the installer icon...'
& (Join-Path $PSScriptRoot 'make-icon.ps1')

Write-Host 'Publishing LpTTs (self-contained, single file)...'
Remove-Item $payload -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $appOut, $modOut | Out-Null

Invoke-DotNet -Arguments @(
    'publish', (Join-Path $root 'app\LpTTs\LpTTs.csproj'),
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=None',
    '-p:DebugSymbols=false',
    '-o', $appOut
)

if (-not (Test-Path (Join-Path $appOut 'LpTTs.exe'))) {
    throw 'LpTTs.exe was not produced.'
}

Write-Host 'Adding the lp-tts mod...'
Copy-Item (Join-Path $root 'mod\lp-tts\*') $modOut -Recurse -Force
if (-not (Test-Path (Join-Path $modOut 'Scripts\main.lua'))) {
    throw 'The lp-tts mod is missing Scripts\main.lua.'
}

if ($SkipUe4ss) {
    Write-Host 'Skipping UE4SS: the setup will require UE4SS to be installed already.'
} else {
    $sourceWin64 = Find-Ue4ssWin64
    if (-not $sourceWin64) {
        throw ('UE4SS was not found in the usual Steam libraries. Install UE4SS, ' +
               'pass -Ue4ssSource <game>\LockdownProtocol\Binaries\Win64, or build ' +
               'with -SkipUe4ss.')
    }

    Write-Host ('Adding UE4SS from {0}...' -f $sourceWin64)
    Copy-Ue4ss -Source $sourceWin64 -Destination $ue4ssOut

    if (-not (Test-Path (Join-Path $ue4ssOut 'ue4ss\UE4SS.dll'))) {
        throw 'UE4SS was not staged into the payload.'
    }
}

Write-Host 'Creating payload.zip...'
Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue
Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $payloadZip -CompressionLevel Optimal

Write-Host 'Building LpTTs-Setup.exe...'
Remove-Item $dist -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $dist | Out-Null

Invoke-DotNet -Arguments @(
    'publish', (Join-Path $root 'installer\LpTTsInstaller\LpTTsInstaller.csproj'),
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=None',
    '-p:DebugSymbols=false',
    '-o', $dist
)

$built = Join-Path $dist 'LpTTsSetup.exe'
$final = Join-Path $dist 'LpTTs-Setup.exe'
if (-not (Test-Path $built)) {
    throw 'LpTTsSetup.exe was not produced.'
}

Move-Item $built $final -Force
Get-ChildItem $dist -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

$size = (Get-Item $final).Length / 1MB
$hash = (Get-FileHash $final -Algorithm SHA256).Hash.ToLowerInvariant()

$readmePath = Join-Path $dist 'README.txt'
$readme = @"
lp-tts for LOCKDOWN Protocol
============================

LpTTs-Setup.exe ($([Math]::Round($size, 1)) MB) installs LpTTs, the lp-tts
UE4SS mod, and UE4SS itself when the game does not have it. Everything is
embedded: no .NET runtime, no download, no admin rights, no registry entries.

Before you run it
  1. LOCKDOWN Protocol, installed through Steam.
  2. A virtual microphone such as Voicemod, Clownfish or VB-CABLE. LpTTs plays
     the speech into the matching virtual playback device; the game records the
     virtual microphone.
  Nothing else is needed. UE4SS 3.0.1 is included (MIT license, see the
  LICENSE file it installs next to the game).

Install
  Run LpTTs-Setup.exe. Windows SmartScreen may warn because the file is not
  code-signed: choose More info, then Run anyway.

  Confirm the detected game folder (or press Browse), then Install. The setup
  copies:
    - LpTTs.exe to your Desktop;
    - lp-tts\ to ...\Binaries\Win64\ue4ss\Mods\lp-tts\;
    - UE4SS into ...\Binaries\Win64\ only when UE4SS is missing. An existing
      UE4SS is never replaced, so other mods keep working.

  Keep LpTTs-Setup.exe somewhere (for example in Downloads): it is also the
  uninstaller.

Using it
  Start LpTTs.exe, pick the voice changer's playback device (for example
  "Dummy Output (Voicemod)"), and press Test route. Enter the game and press F8
  for the TTS panel, or type in the standalone window.

Uninstall
  Run LpTTs-Setup.exe again and press Remove... on the welcome page, or run:
    LpTTs-Setup.exe --uninstall
  This removes LpTTs.exe and the lp-tts mod. UE4SS is left in place.
  Settings and backups in %LOCALAPPDATA%\lp-tts are kept unless you tick the
  checkbox. To remove them too, run --uninstall --settings.

The setup never modifies game files, other mods or the registry.

SHA-256 of LpTTs-Setup.exe:
  $hash
"@

Set-Content -Path $readmePath -Value $readme -Encoding UTF8

Write-Host ''
Write-Host ('Installer ready: {0}' -f $final)
Write-Host ('Size: {0:N1} MB' -f $size)
Write-Host ('SHA-256: {0}' -f $hash)
Write-Host ('Hand-off note: {0}' -f $readmePath)
