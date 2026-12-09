# MODLOG - lp-tts

Running engineering log. Newest entries at the top.

## 2026-12-09 (setup carries UE4SS)

### Goal
The setup was reported as "does not work" on another player's PC. The app and
the Lua mod were already embedded; the one thing it still asked for was a
separate UE4SS install, and that is the step most likely to be missing. Make the
download the only thing a player needs.

### Change
- `tools/build-installer.ps1` now stages a UE4SS install into the payload:
  the proxy DLL (`dwmapi.dll`, or whichever of
  `xinput1_3`/`winmm`/`version`/`d3d11` is present), the boost/tbb DLLs from
  `Binaries\Win64`, and `ue4ss\UE4SS.dll` + `UE4SS-settings.ini` + `LICENSE` +
  `UE4SS_Signatures`. UE4SS is read from the locally installed game (found
  through the Steam registry + `libraryfolders.vdf`), `-Ue4ssSource <Win64>` or
  `UE4SS_SOURCE`; `-SkipUe4ss` produces the old UE4SS-less setup for testing.
- `InstallerEngine.Install` takes `installUe4ss`. When the selected game has no
  UE4SS it copies the bundled one with a new `MergeDirectory` that **never
  overwrites an existing file**, so `UE4SS-settings.ini` and `Mods` of an
  existing install (DexPatch, jrGUI, plain UE4SS) are untouched. When UE4SS is
  already present (either layout) nothing is copied.
- `InstallState` records `Ue4ssInstalledBySetup` and `Ue4ssPath`; uninstall
  always leaves UE4SS in place, because other mods use it. Re-installing
  therefore does not stack a second copy.
- Wizard: the folder page grows a checkbox, "Install the included UE4SS 3.0.1
  (the mod needs it)", shown only when UE4SS is missing; the hint explains the
  two outcomes, and the "Ready to Install" dialog and finish page both name
  what will happen to UE4SS. The welcome/readme text says UE4SS is included.
- New `--no-ue4ss` switch for headless installs, and `GameLocator` no longer
  refuses a game without UE4SS (it only validates the game folder).
- README and `dist/README.txt` updated: no prerequisite, UE4SS is bundled under
  its MIT license.

### Verified
- Headless, four fake game trees: clean game → bundled UE4SS.dll, proxy,
  `LICENSE`, signatures, mod and app installed, state says
  `Ue4ssInstalledBySetup: true`, uninstall removes app + mod and keeps UE4SS;
  existing nested UE4SS → untouched, no proxy added, mod installed beside it;
  plain `Win64\UE4SS.dll` layout → untouched; `--no-ue4ss` → app + mod only.
- GUI wizard driven with UI Automation against a clean fake tree: the UE4SS
  checkbox appears ticked, the hint says the included UE4SS will be installed,
  confirm dialog → install → finish page says "UE4SS 3.0.1 was installed". The
  Desktop EXE and the mod are written, then removed by `--uninstall` while UE4SS
  stays.
- The setup EXE was copied alone into an empty folder and run there: it still
  installed the 69.3 MB app, the mod **and** UE4SS, then uninstalled cleanly.
  So the single file is genuinely self-contained.
- `dist/LpTTs-Setup.exe` is 134.1 MB, SHA-256
  `341ed68e9236f0e88de3b4308d78dbafa3c72e9de127107b3a7a8d4d215ad167`.
- Test leftovers removed; the real game's `lp-tts` mod is still in place and
  matches the source.

### Docs
- `README.md` rewritten around the two audiences, with a link row at the top:
  - **For players**: requirements, the wizard in three steps, the audio route
    (Voicemod playback -> virtual mic), in-game keys, uninstall, and the installer
    CLI flags.
  - **Build it yourself**: .NET 8 build, single-file publish, `deploy-mod.ps1`,
    `build-installer.ps1` (including `-Ue4ssSource` / `-SkipUe4ss`), and the
    project layout.
  - **How it works** and **Troubleshooting**: kept the architecture notes and
    added symptom-based fixes (SmartScreen, wizard behind other windows, folder
    rejected, mod not loading, F8 dead, game hears nothing, no voice).

### Note
- Uninstalling LpTTs removes only the app and the mod. A UE4SS that the setup
  added stays behind, as it does with any UE4SS install; removing it
  automatically could break other mods in the same folder.

## 2026-12-04 (classic setup UI + icon)

### Goal
Make the setup look like an installer from 2000-2008, and give it a distinct
icon: a green plus with a big "jr" beside it.

### UI
- Rewrote `SetupForm` as a four-page wizard: Welcome, game folder/options,
  copying files, finished. Back/Next/Cancel and a status bar, like InstallShield.
- New `ClassicControls.cs`:
  - `ClassicButton` and `ClassicCheckBox` are owner-drawn: grey face, 3D bevels,
    dotted focus rectangle, MS Sans Serif. Visual styles are bypassed.
  - `ClassicProgress` is the segmented blue Win95/2000 bar with a marquee mode
    while copying and a real percentage at the end.
  - `SunkenPanel` for the readme box, `EtchedLine` separators, and a
    `BannerPanel` with the navy-to-teal gradient, beveled logo tile and two
    lines of white text.
- Palette is pinned to `#D4D0C8` (Windows 11 would otherwise report near-white
  `SystemColors.Control`), so it looks the same on every Windows version.
- The welcome page offers **Remove...** plus an optional settings checkbox when
  an install record exists; uninstall runs on the same progress page.
- Cancel is hidden while copying, and Next is blocked until the folder validates
  and UE4SS is present, matching the old wizard behaviour.

### Icon
- `tools/make-icon.ps1` draws the icon with GDI+: green plus on the left, big
  gradient-green "jr" immediately to its right, white halo for contrast.
- Writes 7 frames (16, 24, 32, 48, 64, 128, 256) into
  `installer/LpTTsInstaller/jr.ico`.
- `LpTTsInstaller.csproj` sets `ApplicationIcon`, and the form loads the same
  icon through `Icon.ExtractAssociatedIcon`, so Explorer, the taskbar and the
  title bar all show it.
- `tools/build-installer.ps1` regenerates the icon on every build.

### Hand-off
- The build now also writes `dist/README.txt` with the install/uninstall steps
  and the SHA-256 of the setup, so the EXE can be handed to another player as
  a two-file drop.
- README documents that the recipient needs UE4SS and their own virtual
  microphone, and that the setup EXE is also the uninstaller.

### Verified
- GUI wizard driven with UI Automation against a fake game tree (shipping exe +
  `ue4ss\UE4SS.dll`): folder hint, Back, the "Ready to Install" confirm dialog,
  install, finish page, and the "Launch LpTTs now" checkbox all work. The
  installed Desktop EXE starts.
- Headless: `--detect` finds the real Steam install; `--install`/`--uninstall`
  against a fake tree copy `LpTTs.exe` + `lp-tts` and remove them again, keeping
  settings. `install.json`, the Desktop copy and game backups were cleaned up
  afterwards.
- `GameLocator` now accepts both UE4SS layouts (`Win64\ue4ss\UE4SS.dll` and
  `Win64\UE4SS.dll`) instead of assuming one.
- `dist/LpTTs-Setup.exe` is 126.6 MB, SHA-256
  `faed11f5d9f1254e6b6f2f0e8d0f508a449e9da9d01669a9e36f87b9b8f12d99`.
- Version metadata for Explorer: Product "LpTTs for LOCKDOWN Protocol",
  description "Lockdown Protocol TTS Setup", company "jr".

## 2026-12-04 (installer)

### Goal
One downloadable setup for other players: app on the Desktop, Lua mod in the
game's `ue4ss\Mods`, no .NET install and no network needed.

### Build
- `app/LpTTs` is published self-contained, single-file, win-x64
  (`PublishSingleFile` + `IncludeNativeLibrariesForSelfExtract` +
  compression). Result: one 69.3 MB `LpTTs.exe` that speaks and lists voices on
  a machine without a separate runtime.
- `installer/LpTTsInstaller` (new WinForms project) embeds the app + mod as
  `payload.zip`. Final `dist/LpTTs-Setup.exe`: **126.6 MB**, also
  self-contained and single-file, so it runs before .NET exists on the user's
  PC.
- `tools/build-installer.ps1` publishes both stages, zips the payload and names
  the output `dist/LpTTs-Setup.exe`.

### Installer behaviour
- Detects the game through the Steam registry + `libraryfolders.vdf`, falling
  back to common library paths; **Browse** accepts the game root, the
  `LockdownProtocol` folder, `Win64`, `ue4ss` or `Mods`.
- Requires `ue4ss\UE4SS.dll` next to the shipping exe and refuses a game where
  the loader is missing.
- Copies `LpTTs.exe` to the user's Desktop and `lp-tts` to
  `...\Win64\ue4ss\Mods\lp-tts\`.
- Backs up an existing mod to `%LOCALAPPDATA%\lp-tts\backups` and an existing
  Desktop exe to `%LOCALAPPDATA%\LpTTsSetup\backups` before replacing them.
- Writes `%LOCALAPPDATA%\LpTTsSetup\install.json` for uninstall. No registry
  writes and no elevation manifest (runs as the user).
- Uninstall removes the app + mod and keeps settings/backups unless the
  checkbox is ticked. It never removes UE4SS or other mods.
- Headless: `--detect`, `--install`, `--uninstall`, `--game`, `--desktop`,
  `--launch`, `--settings`, `--quiet`. Useful for testing and for the README.

### Verification
- `--detect` found the real install:
  `...\steamapps\common\LOCKDOWN Protocol\...\Win64` and reported UE4SS found.
- Fake game tree + fake Desktop: install wrote both targets, a second install
  created `lp-tts-YYYYMMDD-HHMMSS` and `LpTTs-...exe` backups, and uninstall
  removed only the app and mod.
- The copied Desktop app runs: `--list-voices` shows Katja as default.
- GUI opens with title "Lockdown Protocol TTS Setup".
- Not signed, so SmartScreen needs **More info -> Run anyway**; documented in
  the README.

### Next
- Host `dist/LpTTs-Setup.exe` somewhere (GitHub release, Nexus) and add the
  download link to the README.

## 2026-12-04 (game auto-hide + footprint)

### End-to-end confirmation without the game
- OBS **Audio Input Capture -> `Microphone (Voicemod)`** moves while the app
  speaks and is silent between phrases. OBS records the same endpoint the game
  and Steam use, so the route is proven without restarting Lockdown Protocol.

### Auto-hide
- `GameDetector` (new): cheap 2 s poll for `LockdownProtocol-Win64-Shipping` /
  `LockdownProtocol`, raised on state edges only. The first poll always fires,
  so starting the app while the game is already open still hides it.
- The main window hides to the tray when the game starts and reopens when the
  game exits *if the auto-hide feature was what closed it*. Manually hiding the
  window first is respected.
- Tray menu toggles: **Hide window when game starts** (default on) and
  **Hide panel when game starts** (default off, because the panel is meant to
  sit over the game).

### Memory
- `MemoryTrim` (new): `EmptyWorkingSet` while the game is running, nothing is
  queued, and at most once per 20 s. The working set returns on demand; speech
  is unaffected.
- The standalone timer stops while the window is in the tray, so hidden
  windows do not keep repainting labels.
- Overlay timer 250 ms -> 500 ms, label text only assigned when it changed, and
  the form is fully opaque again so Windows does not pay for a layered window.
- Measured with the panel open: 84 MB -> 24 MB after the game-start trim;
  after closing the panel the working set was 10 MB (private bytes ~20 MB).
- Verified speech still works after trimming: `voice=Microsoft Katja`,
  `out=Automatic (Dummy Output (Voicemod))`, no error.

### Next
- Join a live lobby with a friend and confirm they hear the TTS through the
  Voicemod mic.

## 2026-12-04 (voice routing)

### Decision - use the voice changer's virtual mic, no game hook
- The machine already runs Voicemod and Clownfish. Device inventory shows
  `Dummy Output (Voicemod)` (render) and `Microphone (Voicemod)` (capture).
- Steam's own config (`userdata/<id>/config/localconfig.vdf`) has
  `DefaultMicrophoneName = "Microphone (Voicemod)"`, so Steam voice records
  from the virtual mic.
- Therefore: render TTS into the voice changer's playback endpoint, let the
  driver present it on the virtual mic, and the game transmits it exactly like
  a real microphone. No virtual cable install, no in-process hook, no collision
  with DexPatch or jrGUI.
- `--route-test` plays a 1.2 s tone into `Dummy Output (Voicemod)` and records
  `Microphone (Voicemod)`: **PASS, 35% peak**.

### App changes
- `AudioRoute` (new): enumerates render/capture endpoints, ranks virtual-mic
  feeders (Voicemod > Clownfish > VB-Cable > ...), resolves a saved route,
  self-tests the loop, and reports the route to the UI.
- `Output` picker + `Test route` button in the main window; `Also hear it on
  speakers` monitors the same speech on the default output.
- Fixed a wiring bug where the main window built its own `SpeakRequest` and
  dropped the new output fields, so GUI speech would have bypassed Voicemod.
- The dead "Send to game (hook not installed)" checkbox is gone; the status bar
  and overlay now show the real output route, and `status.txt` gained `out=`.
- CLI: `--devices`, `--route-test`, `--speakers`; `--say` now resolves the same
  saved route as the GUI instead of always using the default speakers.

### Voices
- `Microsoft Katja` is a **OneCore** voice (`Speech_OneCore`), invisible to
  `System.Speech`; added `WinRtTts` (Windows.Media.SpeechSynthesis) and made it
  the default voice when installed.
- Target framework raised to `net8.0-windows10.0.19041.0` for WinRT.
- Bug found while testing: `SpeechSynthesizerOptions.AudioVolume` is 0.0-1.0,
  not 0-100. Passing 100 made every OneCore synthesis fail with
  "The parameter is incorrect". Now divided by 100.
- Verified: Katja renders 3.97 s of 48 kHz mono 16-bit PCM for a test phrase.
- First live run still spoke with David: `settings.json` held the old
  `Microsoft David Desktop` name, the combo failed to match it, auto-selected
  item 0 and overwrote the setting. Fixed by dropping voices that no longer
  exist at load, matching legacy `Desktop` names by base name, and not saving
  the combo's selection while the list is being populated. `status.txt` now has
  `voice=` so the engine can be checked without listening.
- Confirmed live: `voice=Microsoft Katja` in `status.txt` after speaking.

### Smoke test (app side)
- New build starts, `status.txt` shows
  `out=Automatic (Dummy Output (Voicemod))`.
- A queued `say_*.txt` was consumed and spoken with no error
  (`last=T T S routing works.`).
- Both Windows default roles now report `Microphone (Voicemod)` (multimedia
  and communications), so UE/OpenAL and Steam record from the same virtual mic.

### Next
- Join a live lobby with a friend and confirm they hear the TTS through the
  Voicemod mic; then record the final verification here.

## 2026-12-04 (later)

### DexPatch conflict - root cause
- Symptom: ImGui assertion dialog in game, "Forgot to call Render() or
  EndFrame() at the end of the previous frame?" (line 10169).
- That string exists in `DexPatch.dll` but not in `imgui_binding.dll` or
  `UE4SS.dll`, so DexPatch ships its own **debug** ImGui. Both DLLs also
  install a `Present` hook: `imgui_binding.dll` rewrites swapchain
  `vtable[8]` (and re-applies it via `VerifyPresentHook`), while DexPatch
  MinHooks `Present`, `Present1`, `ResizeBuffers` and `ExecuteCommandLists`.
  Three Present paths per frame -> DexPatch's `NewFrame()` runs twice with no
  `Render()` in between -> assertion.
- `imgui_binding.dll` is single-producer: `BeginFrame()` clears one global
  command list, so jrGUI's copy cannot be shared by a second menu either.
- DexPatch's only coexistence contract is a hard-coded
  `?RenderRiceModPanel@Panels@Overlay@@YAXXZ` export; there is no public
  "register a panel" API.

### Fix - hook-free lp-tts
- Removed all ImGui usage from `mod/lp-tts`. The mod now only writes command
  files (`say_*.txt`, `stop.txt`, `toggle.txt`) and reads `status.txt`.
- New app pieces: `TtsController` (single shared queue/watcher/sink),
  `OverlayForm` (always-on-top borderless panel owned by the app), and a
  `--overlay` launch flag.
- `F8` in game, `Ctrl+Alt+T` globally, and the tray menu all toggle the same
  overlay. `CommandWatcher` now also watches `toggle.txt`.
- `tools/deploy-mod.ps1` no longer copies `imgui_binding.dll`; redeployed and
  confirmed `lp-tts/Scripts` contains only `main.lua`.
- Result: no D3D11 or ImGui hook from lp-tts, so it cannot collide with
  DexPatch, jrGUI or any other Present overlay.

### Smoke test (app side)
- `LpTTs.exe --overlay` starts with only the panel visible; `status.txt` is
  written with `speaking=0 queued=0 hook=0`.
- Dropping `commands\toggle.txt` hid the panel; dropping it again showed it
  (window enumerated as visible under the app PID).
- Dropping `commands\say_*.txt` was consumed and spoken; `status.txt` then
  reported `last=hello from the bridge test`.
- Mod script now treats a `status.txt` older than 15 s as "app not running",
  so a closed app cannot leave a stale "speaking" line in the console.

### Next
- Launch the game with `DexPatch` + `jrGUI` + `lp-tts` enabled and confirm the
  ImGui assert is gone and `F8` toggles the app panel over the game.
- Then resume the live voice probe (join a lobby, talk) and build the native
  in-process hook against the winning path.

### Deployed
- `tools/deploy-mod.ps1 -WithProbe` copied `lp-tts` and `lp-tts-probe` into the
  UE4SS `Mods` folder (the old build also copied `imgui_binding.dll` from
  `jr-yay`; that copy is gone in the hook-free redesign).
- Verified both mod folders and their `Scripts`/`enabled.txt` files on disk.
- Wiped the temporary test `settings.json` (was `Volume=0`, `PlayLocally=false`)
  plus stale `status.txt`, `commands\*` and `probe.log` so the app starts clean.

### Next
- Launch the game, join a lobby, talk, and read `%LOCALAPPDATA%\lp-tts\probe.log`
  to settle Steam `GetVoice` vs UE `UVOIPTalker`.
- Then build the native in-process hook against the winning path.

## 2026-12-02

### Goal
Standalone + in-game GUI TTS that speaks into Lockdown Protocol's voice chat,
without installing a virtual audio cable. Two front-ends, toggleable.

### Decisions
- Separate UE4SS mod (`lp-tts`), not part of jrGUI / `jr-yay`.
- Reuse `imgui_binding.dll` from jrGUI for the in-game panel.
  *(superseded 2026-12-04: the second ImGui Present hook conflicts with
  DexPatch; the panel is now a window owned by the app. See the top entry.)*
- TTS runs in the standalone .NET 8 app (SAPI). The mod queues text via files.
- Audio injection will be an in-process native hook (Steam voice or UE VOIP),
  chosen after a runtime probe.

### Evidence so far
- Game: Unreal Engine 5.5.4, UE4SS loaded via `dwmapi.dll` proxy.
- The game process opens the microphone itself (Windows mic-usage registry).
- The exe contains libopus (`opus_encoder.c`, `silk/*`, `celt_encoder.c`).
- `SteamCorePro` exposes `GetVoice`, `GetAvailableVoice`, `DecompressVoice`,
  `StartVoiceRecording`, and `USteamCoreProVoice : USoundWaveProcedural`.
- `Mec_C` has `Mic_Capture` (`UAudioCaptureComponent`), `PlayerVoice`
  (`USteamCoreProVoice`), `VOIP` (`UVOIPTalker`), and `Can_Talk` /
  `Can_Hear`.
- Both engine VOIP and Steam voice code exist; runtime probe needed.

### This session
- Scaffolded the standalone app (WinForms, SAPI, NAudio playback, 48 kHz mono).
- Added headless `--say` / `--wav` / `--list-voices` modes.
- Added file queue in `%LOCALAPPDATA%\lp-tts\` and a status file for the mod.
- Wrote the UE4SS Lua ImGui panel (F8), which writes queue commands.
- Next: build, smoke-test the app, deploy the mod, then probe the voice path
  in a live session.

### Risks / open questions
- Which voice path actually sends: Steam `GetVoice` or UE `UVOIPTalker`?
- Can UE4SS Lua use `io`? If not, the panel needs a native file helper.
- Voice-chat packet pacing / Opus settings for the native hook.
