using System;
using Simpiens.Presentation.Audio;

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

        public void Load() => Backend.Load();

        public void SetSettings(in AudioSettings settings)
        {
            Settings = settings.Clamp();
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

            var cmd = new AudioCommand(id, spec.Bus, spec.BaseVolume * volumeScale, pitch, pan: 0f, spec.Priority);
            Backend.Play(cmd, busGain);
        }

        public void SetAmbientMix(in AmbientMix mix, bool active = true)
        {
            _ambientMix = mix;
            ApplyAmbient(active);
        }

        public void Update(float realSeconds, bool active)
        {
            if (realSeconds > 0f) _realSeconds += realSeconds;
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
