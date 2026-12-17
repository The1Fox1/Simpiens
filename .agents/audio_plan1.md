# Epic AUDIO — Plan 1 (`AUD-1`): Engine-Free Audio Model, Procedural Sound Bank & XNA Audio Shell

**Complexity:** Possibly Complex (new engine-free PCM synthesizer + `nkast.Xna.Framework.Audio` integration across `Simpiens.Presentation`, `Simpiens.Client`, and `Simpiens.Desktop`, with MonoGame parity and zero hardware/CI crashes).

---

## Phase 1: Package Integration & Engine-Free Audio Core `[Possibly Complex]`

### Step 1.1: Wire `nkast.Xna.Framework.Audio` into `Simpiens.Client` `[Basic: one PackageReference + restore]`
- Add `<PackageReference Include="nkast.Xna.Framework.Audio" Version="$(KniVersion)" />` under `<ItemGroup Condition="'$(XnaFramework)' == 'Kni'">` in `dotnet/Simpiens.Client/Simpiens.Client.csproj` (MonoGame DesktopGL already bundles `Microsoft.Xna.Framework.Audio`).
- Restore both KNI (`dotnet restore dotnet/Simpiens.slnx`) and MonoGame (`dotnet restore dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame`).

### Step 1.2: Create engine-free audio data types in `Simpiens.Presentation/Audio/SoundId.cs` `[Possibly Complex: data contract + cue specs]`
- Define `SoundBus` (`Ambient`, `World`, `Ui`, `Sting`), all 32 `SoundId` cues (4 ambient beds, 8 UI cues, 10 world/economy cues, 6 combat cues, 4 story/crisis stings), `AudioSettings` (with `Default`, `Clamp`, and effective bus gain helpers), `AudioCommand`, `AmbientMix`, `AudioCueSpec`, and `AudioSpecs.Get(SoundId)`.

### Step 1.3: Implement deterministic procedural PCM bank in `Simpiens.Presentation/Audio/SoundBankGenerator.cs` `[Possibly Complex: DSP synthesis & loop crossfading]`
- Generate deterministic 16-bit signed mono PCM (`SampleRate = 22050`) for every `SoundId` using filtered noise, envelopes, pitch-swept oscillators, and modal harmonics.
- Synthesize 4.0-second (`88200` samples) overlap-crossfaded seamless ambient loops for `AmbientCaveWind`, `AmbientHearthCrackle`, `AmbientTavernEvening`, and `AmbientWorkshopHum`.
- Clamp/limit peaks safely within `[-0.95, 0.95]`.

---

## Phase 2: XNA Audio Shell, Lifecycle & Verification `[Possibly Complex]`

### Step 2.1: Create `IAudioBackend`, `NullAudioBackend`, `XnaAudioBackend`, and `ClientAudio` in `dotnet/Simpiens.Client/Audio/` `[Possibly Complex: XNA SoundEffect voice pool + graceful OpenAL fallback]`
- Wrap `Microsoft.Xna.Framework.Audio.SoundEffect` / `SoundEffectInstance` strictly inside `XnaAudioBackend` using standard XNA 4 APIs.
- Maintain 4 persistent looped `SoundEffectInstance`s for ambient beds and a fixed `MaxOneShotInstances = 12` voice pool (zero steady-frame allocations; priority-based voice stealing).
- Catch any hardware/OpenAL initialization error, log a single warning, and degrade cleanly to silent.

### Step 2.2: Wire `ClientOptions`, `SimpiensGame`, and `Simpiens.Desktop/Program.cs` `[Basic: lifecycle hooks]`
- Add `Audio` (default `false`) and `AudioSettings` to `ClientOptions`.
- Enable `options.Audio = true` in `Simpiens.Desktop/Program.cs` unless `--no-audio` is passed.
- Load, update (passing `IsActive`), and dispose `ClientAudio` cleanly inside `SimpiensGame` (preserving settings across `Restart`).

### Step 2.3: Add unit tests (`AudioBankTests`) and verify builds, allocations, and golden hashes `[Basic]`
- Verify every `SoundId` produces deterministic, non-empty, non-silent, bounded 16-bit PCM, smooth ambient loop boundaries, `AudioSettings.Clamp()`, and safe no-op handling when disabled.
- Verify `dotnet build dotnet/Simpiens.slnx --no-restore` (0 warnings), `dotnet build dotnet/Simpiens.Desktop -p:XnaFramework=MonoGame --no-restore` (0 warnings), `AudioBankTests` + `FrameAllocationTests` (`0` bytes), and `golden check` (3/3 exact).
