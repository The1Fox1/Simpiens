# Epic AUDIO — Plan 2 (`AUD-2`): World Audio Director & Ambient Mixing

**Complexity:** Possibly Complex (zero-allocation frame-driven audio director translating chronicle events, combat, stations, and proximity into spatially panned SFX + smoothed ambient beds with `10×` speed throttling and voice capping).

---

## Phase 1: Engine-Free World Audio Director `[Possibly Complex]`

### Step 1.1: Implement `dotnet/Simpiens.Presentation/Audio/WorldAudioDirector.cs` `[Possibly Complex: spatialization, throttling, zero-alloc state]`
- Track per-tick `EntityId -> health` baselines cleanly across epochs (resetting on epoch changes without emitting startup bursts).
- Map `frame.Events` (`ChronicleEventType`), `frame.Shots`, crawler/creature HP deltas, creature `Striking` (boss vs standard), harvesting (`MinePick` / `ForageRustle`), lit `Forge`/`Still` stations, and zoomed footsteps into `AudioCommand`s.
- Compute stereo `Pan` (`[-0.85, +0.85]`) and camera-distance attenuation from `view.WorldToScreen(worldPos)`, leaving stings global & centered.
- Enforce per-sound real-time cooldowns, `>= 4×` speed cooldown extension (`2×` cooldown / `0.75×` routine volume), pause one-shot suppression, and priority-ordered cap (`MaxCommandsPerFrame = 12`).
- Compute and slew `AmbientMix` (`CaveWind`, `HearthCrackle`, `TavernEvening`, `WorkshopHum`) based on zoom, proximity to Hearth/lit stations/Tavern Hall, and time of day (`OutpostClock`).

---

## Phase 2: Client Wiring & Director Verification `[Basic]`

### Step 2.1: Wire `WorldAudioDirector` into `ClientAudio` and `SimpiensGame` `[Basic]`
- Expose `Director` and `UpdateWorld(...)` on `ClientAudio` to advance `WorldAudioDirector`, route emitted `AudioCommand`s through `World`/`Sting` bus gains to `IAudioBackend`, and feed `_ambientMix`.
- Call `Audio?.UpdateWorld(...)` from `SimpiensGame.Update` cleanly and reset `Director` on `Restart`.

### Step 2.2: Add `AudioDirectorTests` and verify builds, allocations, and golden hashes `[Basic]`
- Cover chronicle cues, ranged/melee combat, boss slams, harvesting, active stations, spatial left/right pan + distance attenuation, cooldowns + `10×` throttling, pause suppression, priority cap, ambient crossfades, and **0-byte** steady-frame allocation.
- Verify KNI + MonoGame 0 warnings, `Client.Tests` filter pass, and `golden check` 3/3 exact.
