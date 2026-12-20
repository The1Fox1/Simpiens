using Simpiens.Presentation.Audio;

namespace Simpiens.Client.Audio
{
    /// <summary>Silent audio backend used by headless tests or when hardware audio is disabled/unavailable.</summary>
    public sealed class NullAudioBackend : IAudioBackend
    {
        public static readonly NullAudioBackend Instance = new NullAudioBackend();

        public bool IsAvailable => false;
        public void Load() { }
        public void Play(in AudioCommand command, float busGain) { }
        public void UpdateAmbient(in AmbientMix mix, float ambientGain, bool active) { }
        public void Update(float realSeconds, bool active) { }
        public void StopOneShots() { }
        public void Dispose() { }
    }
}
