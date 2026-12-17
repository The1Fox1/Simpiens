# Epic AUDIO — Plan 3 (`AUD-3` & `AUD-G`): UI SFX, Volume Mixers, Settings Persistence, Mute Hotkey & Live Gate

**Complexity:** Possibly Complex (header menu audio controls, `ClientSettings` persistence, `F8` key binding, dashboard/map UI SFX hooks, and full live-gate verification).

---

## Phase 1: Settings Persistence, `F8` Mute Hotkey & Header Mixer `[Possibly Complex]`

### Step 1.1: Persist audio preferences in `ClientSettings` and wire `Simpiens.Desktop` + `SimpiensGame.SetAudioSettings` `[Basic: settings lines + backward compat]`
- Add `AudioMaster`, `AudioAmbient`, `AudioSfx`, `AudioUi`, `AudioMuted`, `HasAudioSettings`, `ToAudioSettings()`, and `ApplyAudioSettings(in AudioSettings)` to `dotnet/Simpiens.Client/ClientSettings.cs` (`audio.master`, `audio.ambient`, `audio.sfx`, `audio.ui`, `audio.muted`, keeping window-only saves byte-identical unless audio settings are loaded/applied).
- Apply loaded `ClientSettings` in `dotnet/Simpiens.Desktop/Program.cs`, and add `SimpiensGame.SetAudioSettings(in AudioSettings settings, bool persist = true)`.

### Step 1.2: Add `F8` mute hotkey (`ToggleMute`) `[Basic: binding pattern]`
- Add `InputAction.ToggleMute` in `InputActions.cs`, `ToggleMutePressed` in `CameraInput.cs`, `Keys.F8 -> InputAction.ToggleMute` in `KeyBindings.cs`, and description in `KeyHelpOverlay.cs`.

### Step 1.3: Add Master / Ambient / SFX / UI sliders & Mute button to `HeaderBar.Menu` `[Possibly Complex: Gum layout + UiTextTests compliance]`
- Inside `HeaderBar.Menu` under `WINDOW SIZE`, add `AUDIO` section with 4 baked-font slider rows (`MasterVolumeSlider`, `AmbientVolumeSlider`, `SfxVolumeSlider`, `UiVolumeSlider`) and `MuteAudioButton` (`Mute audio (F8)`, lit when muted), plus `BindAudioSettings(in AudioSettings)`.

---

## Phase 2: Tactile UI SFX Hooks, Verification & Epic Close-Out `[Possibly Complex]`

### Step 2.1: Hook tactile UI SFX into `DashboardView`, `PlayScreen`, and key action controls `[Basic]`
- Add `PlaySound` delegate on `DashboardView`, `IsBinding` guard on `MerchantWindow`, `Activated` callback on `AlertRail`, and `DecorChanged` callback on `BuildingWindow`.
- Emit `UiWindowOpen`, `UiWindowClose`, `UiPause`, `UiClick`, `UiSliderTick`, `UiParchment`, `UiCoin`, and `UiAlert` across panel/window toggles, close buttons, speed/pause, tabs, alerts, merchant sliders, bounties, expeditions, and decor.

### Step 2.2: Add `AudioPolishTests` (`AudG_FullAudioPipelineGate`) and run full verification `[Possibly Complex: full live gate + container suite]`
- Verify `ClientSettings` audio persistence + clamping + backward compatibility, Header mixer controls + `F8` hotkey, `DashboardView` UI SFX routing, and `AudG_FullAudioPipelineGate`.
- Run `Simpiens.slnx` + MonoGame builds (`0` warnings), `scripts/test-client-in-container.sh` (`100%`), `Simpiens.Core.Tests` (`402/402`), and `golden check` (`3/3` exact).

### Step 2.3: Commit Plan 3 and close out `Epic AUDIO` & Milestone 6A `[Basic]`
- Commit Plan 3 code + tests, then update `docs/ROADMAP.md` first, `docs/epics/epic-audio.md`, `.agents/curentfocus.txt`, `.agents/architecture_history.md`, remove temporary `.agents/audio_plan*.md` files, and commit close-out docs on `feat/audio`.
