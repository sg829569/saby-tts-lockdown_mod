# Builds the distributable installer.
#
#   powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1
#
# It publishes LpTTs as a self-contained single file, bundles it with the Lua
# mod, and embeds that zip inside LpTTs-Setup.exe. Other users need no .NET
# runtime and no network connection.

[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$payload = Join-Path $root 'installer\payload'
$appOut = Join-Path $payload 'app'
$modOut = Join-Path $payload 'mod\lp-tts'
$payloadZip = Join-Path $root 'installer\LpTTsInstaller\payload.zip'
$dist = Join-Path $root 'dist'

function Invoke-DotNet {
    param([string[]]$Arguments)

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments[0]) failed with exit code $LASTEXITCODE."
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

LpTTs-Setup.exe ($([Math]::Round($size, 1)) MB) installs LpTTs and the lp-tts
UE4SS mod. Everything is embedded: no .NET runtime, no download, no admin
rights, no registry entries.

Before you run it
  1. LOCKDOWN Protocol, installed through Steam.
  2. UE4SS installed in:
       <game>\LockdownProtocol\Binaries\Win64\
     The setup refuses to install the mod when UE4SS is missing. UE4SS is not
     bundled with this setup.
  3. A virtual microphone such as Voicemod, Clownfish or VB-CABLE. LpTTs plays
     the speech into the matching virtual playback device; the game records the
     virtual microphone.

Install
  Run LpTTs-Setup.exe. Windows SmartScreen may warn because the file is not
  code-signed: choose More info, then Run anyway.

  Confirm the detected game folder (or press Browse), then Install. The setup
  copies:
    - LpTTs.exe to your Desktop;
    - lp-tts\ to ...\Binaries\Win64\ue4ss\Mods\lp-tts\.

  Keep LpTTs-Setup.exe somewhere (for example in Downloads): it is also the
  uninstaller.

Using it
  Start LpTTs.exe, pick the voice changer's playback device (for example
  "Dummy Output (Voicemod)"), and press Test route. Enter the game and press F8
  for the TTS panel, or type in the standalone window.

Uninstall
  Run LpTTs-Setup.exe again and press Remove... on the welcome page, or run:
    LpTTs-Setup.exe --uninstall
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
