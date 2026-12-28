using System;
using Simpiens.Presentation;
using Simpiens.Presentation.Audio;
using Simpiens.Simulation.World;

namespace Simpiens.Client.Audio
{
    /// <summary>
    /// Client-side audio coordinator (Epic AUDIO, AUD-1): owns <see cref="AudioSettings"/>, delegates hardware playback
    /// to an <see cref="IAudioBackend"/>, enforces UI SFX cooldowns, and handles focus-muting cleanly.
    /// </summary>
    public sealed class ClientAudio : IDisposable
    {
        private readonly float[] _lastPlayedAt = new float[AudioSpecs.Count];
        private float _realSeconds;
        private uint _uiSequence;
        private AmbientMix _ambientMix;
        private bool _wasActive = true;

        public ClientAudio(ClientOptions options = null, IAudioBackend backend = null)
        {
            var opts = options ?? new ClientOptions();
            Settings = opts.AudioSettings.Clamp();
            Backend = backend ?? (opts.Audio ? new XnaAudioBackend() : NullAudioBackend.Instance);
            Array.Fill(_lastPlayedAt, -100f);
        }

        public AudioSettings Settings { get; private set; }
        public IAudioBackend Backend { get; }
        public WorldAudioDirector Director { get; } = new WorldAudioDirector();

        public void Load() => Backend.Load();

        /// <summary>Resets session-scoped audio state (ambient mix, director history, UI cooldowns) when reusing this coordinator across restarts.</summary>
        public void ResetSession(in AudioSettings settings)
        {
            _ambientMix = default;
            _realSeconds = 0f;
            Array.Fill(_lastPlayedAt, -100f);
            Director.Reset();
            SetSettings(settings);
        }

        /// <summary>Advances the director's real-time clock at the start of a render frame before multi-tick simulation steps.</summary>
        public void BeginFrame(float realSeconds) => Director.AdvanceClock(realSeconds);

        /// <summary>Ingests a single completed simulation tick immediately on capture so 5x/10x multi-tick frames never drop events.</summary>
        public void ObserveTick(WorldViewFrames frames, MapDefinition map, in View view, float speed, bool paused)
            => Director.ObserveTick(frames?.Current, frames, map, view, speed, paused);

        public void SetSettings(in AudioSettings settings)
        {
            var prev = Settings;
            Settings = settings.Clamp();
            if ((Settings.Muted && !prev.Muted) || Settings.Master <= 0.001f)
                Backend.StopOneShots();
            ApplyAmbient(_wasActive);
        }

        public bool ToggleMute()
        {
            var next = Settings;
            next.Muted = !next.Muted;
            SetSettings(next);
            return Settings.Muted;
        }

        /// <summary>Plays a tactile UI cue subject to its cooldown and active UI bus gain.</summary>
        public void PlayUi(SoundId id, float volumeScale = 1f, float pitch = 0f)
        {
            if (!Backend.IsAvailable) return;
            ref readonly var spec = ref AudioSpecs.Get(id);
            float busGain = Settings.GainFor(spec.Bus);
            if (busGain <= 0.001f) return;

            int index = (int)id;
            if ((uint)index >= (uint)_lastPlayedAt.Length) return;
            if (_realSeconds - _lastPlayedAt[index] < spec.CooldownSeconds) return;
            _lastPlayedAt[index] = _realSeconds;

            float finalPitch = pitch;
            if (finalPitch == 0f && spec.PitchJitter > 0f)
            {
                uint h = ((uint)index * 2654435761u) ^ (++_uiSequence * 2246822519u);
                h ^= h >> 15;
                h *= 0x85EBCA6Bu;
                float unit = (h & 0xFFFFu) / 65535f;
                finalPitch = (unit * 2f - 1f) * spec.PitchJitter;
            }

            var cmd = new AudioCommand(id, spec.Bus, spec.BaseVolume * volumeScale, finalPitch, pan: 0f, spec.Priority);
            Backend.Play(cmd, busGain);
        }

        public void SetAmbientMix(in AmbientMix mix, bool active = true)
        {
            _ambientMix = mix;
            ApplyAmbient(active);
        }

        /// <summary>Advances the engine-free world audio director and routes emitted world/sting cues to the backend.</summary>
        public void UpdateWorld(WorldViewFrames frames, MapDefinition map, in View view, float realSeconds, float speed, bool paused, bool active, bool suppressOneShots = false)
        {
            Director.Advance(frames?.Current, frames, map, view, realSeconds, speed, paused);
            _ambientMix = Director.Ambient;
            if (!Backend.IsAvailable || suppressOneShots) return;
            if (!active && Settings.MuteWhenUnfocused) return;

            var commands = Director.Commands;
            for (int i = 0; i < commands.Length; i++)
            {
                ref readonly var cmd = ref commands[i];
                float busGain = Settings.GainFor(cmd.Bus);
                if (busGain > 0.001f) Backend.Play(cmd, busGain);
            }
        }

        public void Update(float realSeconds, bool active)
        {
            if (realSeconds > 0f) _realSeconds += realSeconds;
            if (!active && _wasActive && Settings.MuteWhenUnfocused)
                Backend.StopOneShots();
            _wasActive = active;
            ApplyAmbient(active);
            Backend.Update(realSeconds, active);
        }

        private void ApplyAmbient(bool active)
        {
            if (!Backend.IsAvailable) return;
            bool audible = active || !Settings.MuteWhenUnfocused;
            float ambientGain = Settings.GainFor(SoundBus.Ambient);
            Backend.UpdateAmbient(_ambientMix, ambientGain, audible);
        }

        public void Dispose() => Backend.Dispose();
    }
}
