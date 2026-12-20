using System;
using System.Collections.Generic;
using Simpiens.Client.Audio;
using Simpiens.Presentation.Audio;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class AudioBankTests
    {
        private sealed class RecordingBackend : IAudioBackend
        {
            public readonly List<(AudioCommand Command, float Gain)> Played = new List<(AudioCommand, float)>();
            public AmbientMix LastAmbient;
            public float LastAmbientGain;
            public bool LastAmbientActive;
            public bool IsAvailable { get; set; } = true;
            public bool Loaded { get; private set; }
            public bool Disposed { get; private set; }

            public void Load() => Loaded = true;
            public void Play(in AudioCommand command, float busGain) => Played.Add((command, busGain));

            public void UpdateAmbient(in AmbientMix mix, float ambientGain, bool active)
            {
                LastAmbient = mix;
                LastAmbientGain = ambientGain;
                LastAmbientActive = active;
            }

            public void Update(float realSeconds, bool active) { }
            public void Dispose() => Disposed = true;
        }

        [Fact]
        public void EverySoundIdSynthesizesDeterministicBoundedNonSilentPcm()
        {
            var values = Enum.GetValues<SoundId>();
            Assert.Equal(AudioSpecs.Count, values.Length);

            foreach (SoundId id in values)
            {
                byte[] pcmA = SoundBankGenerator.GeneratePcm(id);
                byte[] pcmB = SoundBankGenerator.GeneratePcm(id);
                Assert.NotEmpty(pcmA);
                Assert.Equal(0, pcmA.Length % 2);
                Assert.Equal(pcmA, pcmB);

                int sampleCount = pcmA.Length / 2;
                double sumSq = 0;
                float peak = 0f;
                for (int i = 0; i < sampleCount; i++)
                {
                    short s16 = (short)(pcmA[i * 2] | (pcmA[i * 2 + 1] << 8));
                    float v = s16 / 32767f;
                    peak = MathF.Max(peak, MathF.Abs(v));
                    sumSq += v * v;
                }

                float rms = MathF.Sqrt((float)(sumSq / sampleCount));
                Assert.True(peak <= 0.96f, $"{id} exceeded headroom ceiling: {peak}");
                Assert.True(rms >= 0.008f, $"{id} was nearly silent: rms={rms}");
            }
        }

        [Fact]
        public void AmbientLoopsHaveExpectedLengthAndSmoothSeam()
        {
            int expectedBytes = SoundBankGenerator.SampleRate * SoundBankGenerator.AmbientLoopSeconds * 2;
            foreach (SoundId id in Enum.GetValues<SoundId>())
            {
                if (!AudioSpecs.Get(id).IsLoop) continue;
                byte[] pcm = SoundBankGenerator.GeneratePcm(id);
                Assert.Equal(expectedBytes, pcm.Length);

                short first = (short)(pcm[0] | (pcm[1] << 8));
                short last = (short)(pcm[pcm.Length - 2] | (pcm[pcm.Length - 1] << 8));
                float delta = MathF.Abs(last - first) / 32767f;
                Assert.True(delta <= 0.15f, $"{id} loop boundary jumped by {delta}");
            }
        }

        [Fact]
        public void AudioSettingsClampAndBusGainsWorkPredictably()
        {
            var raw = new AudioSettings
            {
                Master = 1.8f,
                Ambient = -0.4f,
                Sfx = float.NaN,
                Ui = 0.6f,
                Muted = false,
                MuteWhenUnfocused = true,
            };
            var clamped = raw.Clamp();
            Assert.Equal(1f, clamped.Master);
            Assert.Equal(0f, clamped.Ambient);
            Assert.Equal(0f, clamped.Sfx);
            Assert.Equal(0.6f, clamped.Ui);
            Assert.Equal(0.6f, clamped.GainFor(SoundBus.Ui), 3);

            clamped.Muted = true;
            Assert.Equal(0f, clamped.GainFor(SoundBus.Ui));
            Assert.Equal(0f, clamped.GainFor(SoundBus.World));
            Assert.Equal(0f, clamped.GainFor(SoundBus.Ambient));
        }

        [Fact]
        public void ClientAudioRespectsUiCooldownsMuteAndFocus()
        {
            var backend = new RecordingBackend();
            var audio = new ClientAudio(new ClientOptions(), backend);
            audio.Load();
            Assert.True(backend.Loaded);

            audio.PlayUi(SoundId.UiClick);
            audio.PlayUi(SoundId.UiClick); // cooldown suppressed
            Assert.Single(backend.Played);

            audio.Update(0.05f, active: true);
            audio.PlayUi(SoundId.UiClick);
            Assert.Equal(2, backend.Played.Count);

            audio.SetAmbientMix(new AmbientMix { CaveWind = 0.6f }, active: true);
            Assert.True(backend.LastAmbientActive);
            Assert.True(backend.LastAmbientGain > 0f);

            audio.Update(0.016f, active: false);
            Assert.False(backend.LastAmbientActive);

            Assert.True(audio.ToggleMute());
            audio.PlayUi(SoundId.UiWindowOpen);
            Assert.Equal(2, backend.Played.Count);

            audio.Dispose();
            Assert.True(backend.Disposed);
        }

        [Fact]
        public void DisabledAudioAndXnaAudioBackendAreSafeInHeadlessRuns()
        {
            using var disabled = new ClientAudio(new ClientOptions { Audio = false });
            disabled.Load();
            Assert.False(disabled.Backend.IsAvailable);
            disabled.PlayUi(SoundId.UiClick);
            disabled.Update(0.016f, active: true);

            using var xna = new XnaAudioBackend();
            xna.Load();
            xna.UpdateAmbient(new AmbientMix { CaveWind = 0.5f }, 0.5f, active: true);
            xna.Play(new AudioCommand(SoundId.UiClick, SoundBus.Ui, 0.5f, 0f, 0f, 80), 0.7f);
            xna.Update(0.016f, active: true);
        }
    }
}
