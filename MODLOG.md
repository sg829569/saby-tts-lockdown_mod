# MODLOG - lp-tts

Running engineering log. Newest entries at the top.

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
