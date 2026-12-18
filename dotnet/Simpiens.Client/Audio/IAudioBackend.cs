using System;
using Simpiens.Presentation.Audio;

namespace Simpiens.Client.Audio
{
    /// <summary>Client audio output contract; implemented by <see cref="XnaAudioBackend"/> and test/headless doubles.</summary>
    public interface IAudioBackend : IDisposable
    {
        bool IsAvailable { get; }
        void Load();
        void Play(in AudioCommand command, float busGain);
        void UpdateAmbient(in AmbientMix mix, float ambientGain, bool active);
        void Update(float realSeconds, bool active);
        /// <summary>Silences any currently ringing one-shot voices (e.g., on mute or window focus loss).</summary>
        void StopOneShots() { }
    }
}
