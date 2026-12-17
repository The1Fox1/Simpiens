# Epic AUDIO: Soundscape & Tactile SFX

- **Status**: ACTIVE (2026-12-16). Plan 1 (`AUD-1`) drafted and under way on `feat/audio`.
- **Track**: Independent (Milestone 6A: Playability & Atmosphere Pass, following [Epic ATMOSPHERE](epic-atmosphere.md) and completing Milestone 6A before `Epic LIFE-2`).
- **Source**: [Critical Product, UX & Visual Polish Review](../reviews/game-critique-and-polish.md) §5 (2026-12-15), accepted by the producer ("Looking good proceed").
- **Builds on**: `Epic CLIENT` (`Simpiens.Presentation` engine-free cues + XNA 4 `SoundEffect` shell with MonoGame parity), `Epic UI-6` (Menu / Header / Hotkey / Alert hooks), `Epic ATMOSPHERE` (aligned combat/world visual feedback triggers).
- **Complexity** ([rubric](../../.agents/rules/complexity-grading.md)): **Possibly Complex** as an epic (3 `Possibly Complex` plans; pure `Simpiens.Presentation` + `Simpiens.Client` audio synthesis, spatial cue director, UI SFX, and persisted audio settings with zero core simulation behaviour changes or save format bumps).

---

## 0. Producer Intent & Scope Boundaries

Simpiens runs an expressive, deeply systemic outpost simulation in complete silence. **Epic AUDIO** brings the outpost to life with a cohesive procedural soundscape and tactile UI feedback purely in C# / XNA 4 standard `SoundEffect` APIs without adding external binary audio asset dependencies:
1. **Views read, never write:** Zero core simulation behaviour changes; `dotnet run --project dotnet/Simpiens.Host -- golden check` stays **3/3 unchanged**; `SessionSaveHeader.CurrentFormatVersion` stays **17**.
2. **Engine parity & headless safety:** All XNA audio calls stay XNA 4 standard (`Microsoft.Xna.Framework.Audio.SoundEffect` / `SoundEffectInstance`) so both KNI (`nkast.Xna.Framework.Audio`) and MonoGame (`-p:XnaFramework=MonoGame`) compile with **0 warnings**. `ClientOptions.Audio` defaults to `false` (enabled `true` in `Simpiens.Desktop`), and `XnaAudioBackend` degrades cleanly to silent if no OpenAL device exists so containerized CI tests never fail.
3. **Calm at 10× speed & zero steady-frame allocations:** Sound cooldowns run on real time (`seconds`) rather than tick deltas, extend cleanly at `>= 4×` speed, pause world one-shots when paused, mute cleanly when unfocused (`IsActive == false`), and allocate **0 bytes/frame** (`FrameAllocationTests` + `WorldAudioDirector` allocation checks).

---

## 1. User Stories

| # | As a player, I want… | So that… | Milestone |
| :-: | :--- | :--- | :-: |
| 1 | a crisp procedural sound bank (ambient beds, UI clicks/coins/parchment, mining/forging/combat SFX, and crisis/milestone stings) with clean XNA audio lifecycle management | every build plays complete, tactile audio out of the box without binary asset blockers or CI failures | `AUD-1` |
| 2 | spatial stereo pan, camera-distance attenuation, ambient room/evening crossfades, and smart 10× speed throttling driven purely by `WorldViewFrame` | I hear distant skirmishes left/right, hear hearths crackle and the tavern warm up at dusk, and never get ear-blasted on fast-forward | `AUD-2` |
| 3 | tactile audio feedback on UI buttons, sliders, bounties, and hotkey toggles, plus persistent Master / Ambient / SFX / UI volume sliders and an `F8` mute toggle | I can tailor my mix across sessions and feel immediate physical responsiveness across the UI | `AUD-3` |

---

## 2. Milestones & Complexity Stamps

| Milestone | Scope | Gate | Complexity |
| :--- | :--- | :--- | :--- |
| **AUD-1** (Plan 1) | **Audio Model, Procedural PCM Bank & XNA Engine Shell:** Engine-free `SoundId` (32 cues across Ambient, World, Ui, Sting), `SoundBus`, `AudioSettings`, `AudioCommand`, `AmbientMix`, `AudioSpecs`, deterministic 16-bit mono `SoundBankGenerator` (including seamlessly crossfaded 4s ambient loops); `nkast.Xna.Framework.Audio` reference; `IAudioBackend`, `NullAudioBackend`, `XnaAudioBackend` (voice pool + OpenAL safety), and `ClientAudio` wired into `SimpiensGame` + `Simpiens.Desktop`. | `AudioBankTests`, `FrameAllocationTests`, `golden check` 3/3, MonoGame 0 warnings | **Possibly Complex** |
| **AUD-2** (Plan 2) | **World Audio Director:** Zero-alloc `WorldAudioDirector` mapping chronicle events, projectiles, combat hits/slams, heals, harvesting, active stations, and zoomed footsteps into spatially panned, distance-attenuated `AudioCommand`s with real-time cooldowns, `10×` throttling, pause suppression, priority voice capping, and slewed `AmbientMix` (CaveWind, HearthCrackle, TavernEvening, WorkshopHum). | `AudioDirectorTests` (including 0-byte alloc test), `AudioBankTests`, `FrameAllocationTests`, `golden check` 3/3, MonoGame 0 warnings | **Possibly Complex** |
| **AUD-3** (Plan 3) | **UI SFX, Volume Mixers, Settings Persistence, `F8` Mute & Gate (`AUD-G`):** `ClientSettings` audio volume/mute persistence; `InputAction.ToggleMute` (`F8`) + `KeyHelpOverlay`; Master/Ambient/SFX/UI volume sliders & Mute button in `HeaderBar.Menu`; tactile `DashboardView` & `PlayScreen` UI SFX hooks; `AudG_FullAudioPipelineGate` live verification + full suite pass & close-out. | `AudioPolishTests` (`AudG_FullAudioPipelineGate`), container `Client.Tests` 100%, `Core.Tests` 100%, `golden check` 3/3, MonoGame 0 warnings | **Possibly Complex** |

---

## 3. Definition of Done

1. **Automated Coverage:** `AudioBankTests`, `AudioDirectorTests` (including zero steady-frame allocation verification), and `AudioPolishTests` (`AudG_FullAudioPipelineGate`) pass in `Simpiens.Client.Tests`.
2. **Invariants & Parity:**
   - `dotnet run --project dotnet/Simpiens.Host -- golden check` passes **3/3 unchanged**; `Simpiens.Core.Tests` passes **100%**.
   - `SessionSaveHeader.CurrentFormatVersion` remains **17**; `FrameAllocationTests` stays **0 bytes**.
   - `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame` compiles with **0 warnings**.
   - `scripts/test-client-in-container.sh` passes **100%** with zero unintended render baseline diffs.
3. **Docs Reconciled:** `docs/ROADMAP.md` updated first, then this spec (`COMPLETED`), `.agents/curentfocus.txt`, and `.agents/architecture_history.md`.

---

## 4. Out of Scope (Owned by Later Epics)

- Custom recorded `.ogg`/`.wav` music tracks or studio-recorded stem assets → Post-MVP Audio Asset Pass
- Title screen, multi-slot saves, onboarding checklist & full Settings modal → `Epic SHELL` (Milestone 6B)
- Social conversations, gifts, bonds & life goals → `Epic LIFE-2` / `Epic LIFE-3` (resuming Milestone 6 right after `Epic AUDIO`)
