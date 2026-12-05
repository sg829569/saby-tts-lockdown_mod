# lp-tts

Text-to-speech for **Lockdown Protocol** voice chat.

Type text, pick a Windows SAPI voice, and have it spoken into the game's
microphone stream. The project ships two front-ends that share the same
speech engine:

* **Standalone app** (`app/LpTTs`) - a small Windows GUI; can also run
  headless (`--say "..."`).
* **In-game UI** - a compact always-on-top panel drawn by the same app and
  toggled from inside the game (`F8`), plus a hook-free UE4SS mod
  (`mod/lp-tts`) that only relays commands.

Both front-ends drive one speech queue, so they can be used together.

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
- [ ] Optional in-process injection (not needed while a virtual mic exists)

Speech is rendered into the voice changer's **virtual playback** endpoint
(for example `Dummy Output (Voicemod)`). The driver presents that audio on the
matching **virtual microphone** (`Microphone (Voicemod)`), which the game and
Steam already record from. Voicemod, Clownfish and VB-Cable all work this way;
`--route-test` proves the loop end-to-end in about a second.

If no virtual microphone is installed the app falls back to the normal
speakers, where only you hear it.

## Coexistence with other overlay mods

`DexPatch` (and `jrGUI`) install their own `IDXGISwapChain::Present` hooks and
their own ImGui contexts. A second ImGui overlay in the same process makes
those hooks re-enter `NewFrame()` without a matching `Render()`, which trips
DexPatch's debug assertion:

> `Forgot to call Render() or EndFrame() at the end of the previous frame?`

To stay compatible, `lp-tts` renders **nothing** inside the game process. The
UE4SS mod is a pure file bridge; the visible panel is a normal Win32 window
owned by the desktop app. That means lp-tts can load next to DexPatch, jrGUI
and any other swap-chain overlay without conflict.

## Build

```powershell
cd app/LpTTs
dotnet build -c Release
# single-file-ish output:
dotnet publish -c Release -r win-x64 --self-contained false -o ../../publish
```

Requires the .NET 8 SDK and Windows 10/11 (SAPI voices come from Windows).

## Run

```powershell
# GUI
.\publish\LpTTs.exe

# Speak once and exit
.\publish\LpTTs.exe --say "Hello from Lockdown Protocol"

# Render to a WAV file instead of playing it
.\publish\LpTTs.exe --wav hello.wav --say "Hello"

# Inspect devices / prove the virtual-mic loop
.\publish\LpTTs.exe --devices
.\publish\LpTTs.exe --route-test
```

## Audio setup (voices and the game)

1. Install a voice changer with a virtual microphone (Voicemod is what this
   machine uses) and leave it running.
2. In the app, set **Output** to `Automatic`, or pick the voice changer's
   playback endpoint such as `Dummy Output (Voicemod)`. **Test route** plays a
   tone and records the virtual mic; it should report `PASS`.
3. Select `Microphone (Voicemod)` as the microphone in the game / Steam
   (Steam -> Settings -> Voice). Steam's `DefaultMicrophoneName` already does
   this here.
4. Leave **Play audio** checked. **Also hear it on speakers** plays the same
   speech on your headphones so you can hear what the game hears.

No virtual audio cable or driver is installed by this project, and the game
process is never patched.

### Voices

`--list-voices` shows OneCore voices (Windows.Media) merged with classic SAPI
voices. **Microsoft Katja** is the default whenever it is installed; pick any
other voice in the GUI. OneCore voices need the Windows 10/11 speech
components, which are present on a normal install.

## In-game mod

The mod is a normal UE4SS mod and contains no DLLs. Copy `mod/lp-tts` into
`<game>\LockdownProtocol\Binaries\Win64\ue4ss\Mods\` (or run
`tools/deploy-mod.ps1`).

| Input | Action |
| --- | --- |
| `F8` | Show/hide the always-on-top TTS panel |
| `Ctrl+Alt+T` | Same, works outside the game too |
| `lptts <text>` (console) | Queue text |
| `lptts stop` | Stop the current utterance |
| `lptts status` | Print queue/output route state |

The mod writes `say_*.txt` / `stop.txt` / `toggle.txt` into
`%LOCALAPPDATA%\lp-tts\commands\`, which the standalone app watches. The app
runs in the tray, so keep `LpTTs.exe` running while the game is open. Start it
with `LpTTs.exe --overlay` to boot straight into the panel with no main
window.

## Auto-hide and footprint

The app polls for `LockdownProtocol-Win64-Shipping.exe` every two seconds. When
the game starts it hides the main window to the tray (and brings it back when
the game exits). The floating panel stays available over the game; hide it too
with **Hide panel when game starts** in the tray menu.

The panel only redraws while it is visible (twice a second, and only when the
text actually changes). While the game is running and nothing is queued the app
releases its working set, so idle memory drops to roughly 10-25 MB instead of
the 80-100 MB the speech runtime touches during synthesis. Pages reload on
demand; speech is not affected.

## Layout

```
app/LpTTs/          standalone WinForms app, speech engine + overlay panel
mod/lp-tts/         UE4SS mod (Lua file bridge, no ImGui)
mod/lp-tts-probe/   read-only voice-path probe (diagnostics only)
tools/              deploy helper
MODLOG.md           running engineering log
```

## Safety

This project only touches the user's own game install and their own audio.
No game files, extracted assets, decompiled code or third-party DLLs are
committed.
