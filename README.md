# lp-tts

Text-to-speech for **Lockdown Protocol** voice chat.

Type text, pick a Windows voice, and have it spoken into the game's microphone
stream. Two front-ends share one speech engine:

* **Standalone app** (`app/LpTTs`) - a small Windows GUI; can also run headless
  (`--say "..."`).
* **In-game panel** - a compact always-on-top window drawn by the same app and
  toggled from inside the game with `F8`, plus a hook-free UE4SS mod
  (`mod/lp-tts`) that only relays commands.

**[For players](#for-players)** &nbsp;·&nbsp;
**[Build it yourself](#build-it-yourself)** &nbsp;·&nbsp;
**[How it works](#how-it-works)** &nbsp;·&nbsp;
**[Troubleshooting](#troubleshooting)**

---

## For players

### What you need

| | |
| --- | --- |
| **Windows** | 10 or 11, 64-bit |
| **Game** | LOCKDOWN Protocol, installed through Steam |
| **Voice changer** | Voicemod, Clownfish or VB-CABLE (any app with a virtual microphone) |
| **Rights** | None - the setup runs as a normal user, no admin prompt |

You do **not** need .NET, UE4SS, a compiler or an internet connection: the setup
carries the app, the Lua mod and UE4SS 3.0.1 inside one file.

### 1. Run the setup

Download `LpTTs-Setup.exe` (about 134 MB) and run it.

Windows SmartScreen may show **"Windows protected your PC"** because the file is
not code-signed. Choose **More info -> Run anyway**. If your antivirus inspects
the file on first launch, that is just the self-extracting payload; the contents
are the app, two Lua files and UE4SS.

The wizard looks like a classic 2000-era installer and takes three clicks:

1. **Welcome** -> **Next**.
2. It finds LOCKDOWN Protocol in your Steam libraries. Check the folder is the
   right one (otherwise press **Browse**) and press **Next**.
   If the game does not have UE4SS yet, a ticked box offers to install the
   included UE4SS 3.0.1. Leave it ticked.
3. Review the paths in the **Ready to Install** dialog -> **Yes** -> **Finish**.

What it copies:

| Where | What | When |
| --- | --- | --- |
| Desktop | `LpTTs.exe` | always |
| `...\Binaries\Win64\ue4ss\Mods\lp-tts\` | the Lua mod | always |
| `...\Binaries\Win64\` | UE4SS 3.0.1 (+ MIT `LICENSE`) | only if UE4SS is missing |

An existing `lp-tts` mod and an existing Desktop `LpTTs.exe` are backed up
first. An existing UE4SS is detected and **never replaced**, so DexPatch, jrGUI
and other mods keep working. The setup writes no registry entries and does not
modify any game file.

Keep `LpTTs-Setup.exe` somewhere (Downloads is fine): it is also the uninstaller.

### 2. Set up the audio route

The game records from a microphone, so the speech has to arrive through a
**virtual microphone**. The app plays the speech into the voice changer's
**playback** side; the voice changer publishes it on its **microphone** side.

1. Install and start Voicemod (or Clownfish / VB-CABLE).
2. Run `LpTTs.exe` from the Desktop. Under **Output**, pick the voice changer's
   playback device, for example `Dummy Output (Voicemod)` (or leave it on
   `Automatic`).
3. Press **Test route**. It records the virtual microphone while playing a tone
   and should report `PASS`.
4. In the game / Steam, select `Microphone (Voicemod)` as the microphone
   (Steam -> Settings -> Voice).
5. Leave **Play audio** ticked. **Also hear it on speakers** plays the same
   speech on your headphones so you can monitor it.

No virtual audio cable or driver is installed by this project, and the game
process is never patched.

### 3. Use it in game

Keep `LpTTs.exe` running - it lives in the tray and hides its main window while
the game is up.

| Input | Action |
| --- | --- |
| `F8` | Show / hide the TTS panel over the game |
| `Ctrl+Alt+T` | Same, and also works outside the game |
| `lptts <text>` in the UE4SS console | Queue text |
| `lptts stop` | Stop the current utterance |
| `lptts status` | Print queue and output route |

Type in the panel, press Enter, and your character speaks it.

### 4. Uninstall

Run `LpTTs-Setup.exe` again and press **Remove...** on the welcome page, or run:

```powershell
.\LpTTs-Setup.exe --uninstall
```

This removes `LpTTs.exe` and the `lp-tts` mod. UE4SS is left in place because
other mods may use it. Settings and backups in `%LOCALAPPDATA%\lp-tts` are kept
unless you tick the checkbox (or pass `--uninstall --settings`).

### Command line

Useful for scripts and for troubleshooting a setup that seems to do nothing:

```powershell
.\LpTTs-Setup.exe --detect      # print the Steam/game/mod paths it found
.\LpTTs-Setup.exe --install     # install silently to the detected game + Desktop
.\LpTTs-Setup.exe --no-ue4ss    # with --install, never add UE4SS
.\LpTTs-Setup.exe --uninstall   # remove app + mod, keep settings
```

`--install` and `--uninstall` print what they do; add `--quiet` for errors only.
The install record is `%LOCALAPPDATA%\LpTTsSetup\install.json`.

---

## Build it yourself

Everything here is source; nothing needs the installer. Use this route if you
want to change the app or the mod, run your own build, or ship your own setup.

### Prerequisites

- Windows 10/11 x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- LOCKDOWN Protocol + UE4SS **only** for the full installer or for testing the
  mod in game (both are optional for a code-only build)

### Build and run the app

```powershell
# compile
dotnet build app\LpTTs\LpTTs.csproj -c Release

# run it from the build output
.\app\LpTTs\bin\Release\net8.0-windows10.0.19041.0\win-x64\LpTTs.exe
```

Headless modes, no GUI needed:

```powershell
LpTTs.exe --say "Hello from Lockdown Protocol"   # speak once and exit
LpTTs.exe --wav hello.wav --say "Hello"          # render to a WAV file
LpTTs.exe --list-voices                          # SAPI + OneCore voices
LpTTs.exe --devices                              # playback/capture endpoints
LpTTs.exe --route-test                           # prove the virtual-mic loop
LpTTs.exe --overlay                              # tray + panel, no main window
```

Publish a single self-contained file (what the installer ships):

```powershell
dotnet publish app\LpTTs\LpTTs.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
  -o publish
# -> publish\LpTTs.exe (~69 MB, no .NET runtime needed on the target PC)
```

### Deploy the mod without the installer

UE4SS must already be in the game (`...\Binaries\Win64\ue4ss\UE4SS.dll`). Then
either copy `mod\lp-tts` into `...\Binaries\Win64\ue4ss\Mods\`, or let the
script do it - it backs up the previous copy and never touches other mods:

```powershell
powershell -ExecutionPolicy Bypass -File tools\deploy-mod.ps1
# different library:
powershell -ExecutionPolicy Bypass -File tools\deploy-mod.ps1 -GameDir "D:\SteamLibrary\steamapps\common\LOCKDOWN Protocol"
# also deploy the read-only voice-path probe:
powershell -ExecutionPolicy Bypass -File tools\deploy-mod.ps1 -WithProbe
```

Start the game and look for `lp-tts` in the UE4SS console. The mod's folder must
end up as `...\ue4ss\Mods\lp-tts\Scripts\main.lua`.

### Build the installer

```powershell
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1
# -> dist\LpTTs-Setup.exe  +  dist\README.txt (steps + SHA-256)
```

The script:

1. redraws the green-plus / "jr" icon (`tools\make-icon.ps1` -> `jr.ico`);
2. publishes `LpTTs.exe` as a self-contained single file into `installer\payload\app`;
3. copies `mod\lp-tts` into `installer\payload\mod`;
4. stages a UE4SS install into `installer\payload\ue4ss` (proxy DLL, boost/tbb
   DLLs, `UE4SS.dll`, `UE4SS-settings.ini`, `LICENSE`, `UE4SS_Signatures`);
5. zips the payload and embeds it as a resource in `LpTTs-Setup.exe`;
6. writes `dist\README.txt` with the install steps and the file's SHA-256.

UE4SS is taken from the locally installed game, found through the Steam
registry and `libraryfolders.vdf`. On a machine without UE4SS:

```powershell
# point at an existing UE4SS install (the game's Binaries\Win64 folder)
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1 `
  -Ue4ssSource "D:\SteamLibrary\steamapps\common\LOCKDOWN Protocol\LockdownProtocol\Binaries\Win64"

# or build a leaner setup that requires the player to install UE4SS first
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1 -SkipUe4ss
```

`UE4SS_SOURCE` works as an alternative to `-Ue4ssSource`. The setup itself is
built with `dotnet publish` (WinForms, `net8.0-windows`, self-contained
single-file), so the resulting EXE runs on a PC with no .NET at all.

### Project layout

```
app/LpTTs/          standalone WinForms app: speech engine, queue, tray + overlay panel
installer/          LpTTs-Setup.exe source; the build stages its payload here
mod/lp-tts/         UE4SS mod (Lua file bridge, no ImGui, no DLLs)
mod/lp-tts-probe/   read-only voice-path probe (diagnostics only)
tools/              build-installer.ps1, deploy-mod.ps1, make-icon.ps1
dist/               built LpTTs-Setup.exe (not committed)
MODLOG.md           running engineering log
```

---

## How it works

### Pipeline

```
text  ->  Windows speech (OneCore / SAPI)  ->  48 kHz 16-bit mono PCM
      ->  voice changer's virtual playback device
      ->  voice changer's virtual microphone
      ->  game / Steam recording
```

The app speaks into the **virtual playback** endpoint (for example
`Dummy Output (Voicemod)`). The driver presents that audio on the matching
**virtual microphone** (`Microphone (Voicemod)`), which the game already records
from. `--route-test` proves that loop end-to-end in about a second. If no
virtual microphone is installed, the app falls back to the normal speakers,
where only you hear it.

No virtual audio cable or driver is installed by this project, and the game
process is never patched.

### Voices

`--list-voices` shows OneCore voices (Windows.Media) merged with classic SAPI
voices. **Microsoft Katja** is the default whenever it is installed; pick any
other voice in the GUI. OneCore voices need the Windows 10/11 speech components,
which are present on a normal install.

### One queue, two windows

The main window and the in-game panel are front-ends over one `TtsController`
(speech queue, command watcher, audio sink), so they can be used together. The
UE4SS mod is a pure file bridge: it writes `say_*.txt` / `stop.txt` /
`toggle.txt` into `%LOCALAPPDATA%\lp-tts\commands\`, which the desktop app
watches. The app runs in the tray, so keep `LpTTs.exe` running while the game is
open.

### Coexistence with other overlay mods

`DexPatch` (and `jrGUI`) install their own `IDXGISwapChain::Present` hooks and
their own ImGui contexts. A second ImGui overlay in the same process makes those
hooks re-enter `NewFrame()` without a matching `Render()`, which trips
DexPatch's debug assertion:

> `Forgot to call Render() or EndFrame() at the end of the previous frame?`

To stay compatible, `lp-tts` renders **nothing** inside the game process. The
UE4SS mod is a pure file bridge; the visible panel is a normal Win32 window
owned by the desktop app. That means lp-tts can load next to DexPatch, jrGUI and
any other swap-chain overlay without conflict. The installer follows the same
rule: it never replaces an existing UE4SS or `Mods` folder.

### Auto-hide and footprint

The app polls for `LockdownProtocol-Win64-Shipping.exe` every two seconds. When
the game starts it hides the main window to the tray (and brings it back when
the game exits). The floating panel stays available over the game; hide it too
with **Hide panel when game starts** in the tray menu.

The panel only redraws while it is visible (twice a second, and only when the
text actually changes). While the game is running and nothing is queued the app
releases its working set, so idle memory drops to roughly 10-25 MB instead of
the 80-100 MB the speech runtime touches during synthesis. Pages reload on
demand; speech is not affected.

---

## Troubleshooting

**Windows says "Windows protected your PC" / the file is blocked.**
The setup is not code-signed. **More info -> Run anyway**. If Explorer still
refuses, right-click the EXE -> **Properties** -> tick **Unblock** -> **OK**.

**The wizard never appears.**
Windows may have opened it behind another window, or the browser's download was
still completing. Start it from a terminal to see it work:

```powershell
.\LpTTs-Setup.exe --detect
.\LpTTs-Setup.exe --install
```

`--detect` prints the paths it found, so a wrong Steam library shows up
immediately.

**"Next" does nothing / the folder is rejected.**
The path must be the LOCKDOWN Protocol game folder and must contain
`LockdownProtocol\Binaries\Win64\LockdownProtocol-Win64-Shipping.exe`. Browse to
`...\steamapps\common\LOCKDOWN Protocol` and try again.

**The install worked but the game does not load the mod.**
UE4SS must be present. The setup installs the included UE4SS 3.0.1 when it is
missing, so this usually means the box was unticked, or the game is a different
copy than the one selected. Check that
`...\Binaries\Win64\ue4ss\UE4SS.dll` exists and that the mod sits at
`...\Binaries\Win64\ue4ss\Mods\lp-tts\Scripts\main.lua`, then confirm `lp-tts`
appears in the UE4SS console window on startup.

**`F8` does nothing in game.**
`LpTTs.exe` must be running. Start it (it goes to the tray), then press `F8`, or
`Ctrl+Alt+T` anywhere. `%LOCALAPPDATA%\lp-tts\status.txt` records the last
command the app saw.

**The game hears nothing.**
1. Is the voice changer running?
2. Does `LpTTs.exe --route-test` report `PASS`?
3. Is the game/Steam microphone set to `Microphone (Voicemod)` (or your
   changer's mic)?
4. Is **Output** set to that changer's playback device?

If the test fails, the app is playing to the speakers instead of the virtual
device - pick the device explicitly rather than `Automatic`.

**No voice at all.**
Run `--list-voices`. The default is **Microsoft Katja**; if it is not installed,
pick another voice in the GUI. On a stripped-down Windows, the OneCore speech
components may be missing; SAPI voices still work.

**Uninstall left UE4SS behind.**
That is on purpose: other mods in the same folder need it. Remove it by hand
only if you know nothing else uses it.

---

## Status

- [x] Standalone TTS GUI (SAPI + OneCore voices -> 48 kHz mono PCM)
- [x] Headless CLI (`--say`, `--wav`, `--list-voices`, `--devices`, `--route-test`)
- [x] File-based queue so the in-game mod can drive the app
- [x] In-game toggle -> always-on-top overlay panel (no ImGui hook)
- [x] Auto-hide the main window while the game is running (panel stays up)
- [x] Idle working-set trimming so the panel stays light over the game
- [x] Audio reaches the game through a virtual microphone (Voicemod, Clownfish,
      VB-Cable or similar) - no driver install, no in-process hook
- [x] Microsoft Katja as the default voice when it is installed
- [x] One-file installer that puts the app on the Desktop, the mod in UE4SS and
      installs UE4SS itself when the game has none
- [ ] Optional in-process injection (not needed while a virtual mic exists)

## Safety

This project only touches the user's own game install and their own audio. No
game files, extracted assets, decompiled code or third-party DLLs are committed.
UE4SS is MIT-licensed and its `LICENSE` is installed next to `UE4SS.dll`.
