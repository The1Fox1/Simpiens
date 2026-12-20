using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework.Audio;
using Simpiens.Diagnostics;
using Simpiens.Presentation.Audio;
using ZLogger;

namespace Simpiens.Client.Audio
{
    /// <summary>
    /// Standard XNA 4 <see cref="SoundEffect"/> backend for KNI and MonoGame parity (Epic AUDIO, AUD-1).
    /// Degrades gracefully to silent if audio hardware / OpenAL initialization fails.
    /// </summary>
    public sealed class XnaAudioBackend : IAudioBackend
    {
        public const int MaxOneShotInstances = 12;
        private const int AmbientCount = 4;

        private struct VoiceSlot
        {
            public SoundId Id;
            public SoundEffectInstance Instance;
            public byte Priority;
            public uint Sequence;
        }

        private readonly SoundEffect[] _effects = new SoundEffect[AudioSpecs.Count];
        private readonly SoundEffectInstance[] _ambient = new SoundEffectInstance[AmbientCount];
        private readonly VoiceSlot[] _voices = new VoiceSlot[MaxOneShotInstances];
        private uint _sequence;
        private bool _loaded;
        private bool _disposed;

        public bool IsAvailable { get; private set; }

        public void Load()
        {
            if (_loaded || _disposed) return;
            _loaded = true;
            if (!HasAudioRuntime())
            {
                IsAvailable = false;
                SimLog.Bootstrap.ZLogWarning($"Audio disabled: native OpenAL runtime not available.");
                return;
            }
            try
            {
                for (int i = 0; i < AudioSpecs.Count; i++)
                {
                    var id = (SoundId)i;
                    byte[] pcm = SoundBankGenerator.GeneratePcm(id);
                    _effects[i] = new SoundEffect(pcm, SoundBankGenerator.SampleRate, AudioChannels.Mono);
                }

                for (int i = 0; i < AmbientCount; i++)
                {
                    var inst = _effects[i].CreateInstance();
                    inst.IsLooped = true;
                    inst.Volume = 0f;
                    _ambient[i] = inst;
                }

                IsAvailable = true;
            }
            catch (Exception e)
            {
                IsAvailable = false;
                SimLog.Bootstrap.ZLogWarning($"Audio disabled ({e.GetType().Name}): {e.Message}");
                ReleaseNativeResources();
            }
        }

        public void Play(in AudioCommand command, float busGain)
        {
            if (!IsAvailable || _disposed) return;
            int idIndex = (int)command.Id;
            if ((uint)idIndex >= (uint)_effects.Length) return;
            SoundEffect effect = _effects[idIndex];
            if (effect == null) return;

            float volume = Math.Clamp(command.Volume * busGain, 0f, 1f);
            if (volume <= 0.001f) return;

            int slotIndex = FindVoiceSlot(command.Id, command.Priority);
            if (slotIndex < 0) return;

            try
            {
                ref var slot = ref _voices[slotIndex];
                if (slot.Instance == null || slot.Instance.IsDisposed || slot.Id != command.Id)
                {
                    if (slot.Instance != null && !slot.Instance.IsDisposed)
                    {
                        if (slot.Instance.State == SoundState.Playing) slot.Instance.Stop();
                        slot.Instance.Dispose();
                    }
                    slot.Id = command.Id;
                    slot.Instance = effect.CreateInstance();
                    slot.Instance.IsLooped = false;
                }
                else if (slot.Instance.State == SoundState.Playing)
                {
                    slot.Instance.Stop();
                }

                slot.Priority = command.Priority;
                slot.Sequence = ++_sequence;
                slot.Instance.Volume = volume;
                slot.Instance.Pitch = Math.Clamp(command.Pitch, -0.5f, 0.5f);
                slot.Instance.Pan = Math.Clamp(command.Pan, -1f, 1f);
                slot.Instance.Play();
            }
            catch (Exception e)
            {
                IsAvailable = false;
                SimLog.Bootstrap.ZLogWarning($"Audio playback disabled ({e.GetType().Name}): {e.Message}");
                ReleaseNativeResources();
            }
        }

        public void UpdateAmbient(in AmbientMix mix, float ambientGain, bool active)
        {
            if (!IsAvailable || _disposed) return;
            try
            {
                UpdateAmbientSlot(0, mix.CaveWind, ambientGain, active);
                UpdateAmbientSlot(1, mix.HearthCrackle, ambientGain, active);
                UpdateAmbientSlot(2, mix.TavernEvening, ambientGain, active);
                UpdateAmbientSlot(3, mix.WorkshopHum, ambientGain, active);
            }
            catch (Exception e)
            {
                IsAvailable = false;
                SimLog.Bootstrap.ZLogWarning($"Ambient audio disabled ({e.GetType().Name}): {e.Message}");
                ReleaseNativeResources();
            }
        }

        public void Update(float realSeconds, bool active) { }

        public void StopOneShots()
        {
            if (_disposed) return;
            for (int i = 0; i < _voices.Length; i++)
            {
                var inst = _voices[i].Instance;
                if (inst == null || inst.IsDisposed) continue;
                try
                {
                    if (inst.State != SoundState.Stopped) inst.Stop();
                }
                catch { }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            IsAvailable = false;
            ReleaseNativeResources();
        }

        private void UpdateAmbientSlot(int index, float weight, float ambientGain, bool active)
        {
            var inst = _ambient[index];
            if (inst == null || inst.IsDisposed) return;
            float baseVol = AudioSpecs.Get((SoundId)index).BaseVolume;
            float target = active ? Math.Clamp(weight * baseVol * ambientGain, 0f, 1f) : 0f;
            if (target <= 0.001f)
            {
                if (inst.State == SoundState.Playing)
                {
                    inst.Volume = 0f;
                    inst.Pause();
                }
                return;
            }
            if (MathF.Abs(inst.Volume - target) > 0.002f) inst.Volume = target;
            if (inst.State == SoundState.Paused) inst.Resume();
            else if (inst.State != SoundState.Playing) inst.Play();
        }

        private int FindVoiceSlot(SoundId id, byte incomingPriority)
        {
            int firstFree = -1;
            int victim = -1;
            byte lowestPriority = byte.MaxValue;
            uint oldestSequence = uint.MaxValue;

            for (int i = 0; i < _voices.Length; i++)
            {
                var inst = _voices[i].Instance;
                if (inst == null || inst.IsDisposed)
                {
                    if (firstFree < 0) firstFree = i;
                    continue;
                }
                if (inst.State == SoundState.Stopped)
                {
                    // Prefer reusing a stopped instance already bound to the same SoundId (zero native churn).
                    if (_voices[i].Id == id) return i;
                    if (firstFree < 0) firstFree = i;
                    continue;
                }
                byte p = _voices[i].Priority;
                uint seq = _voices[i].Sequence;
                if (p < lowestPriority || (p == lowestPriority && seq < oldestSequence))
                {
                    lowestPriority = p;
                    oldestSequence = seq;
                    victim = i;
                }
            }

            if (firstFree >= 0) return firstFree;
            return victim >= 0 && incomingPriority >= lowestPriority ? victim : -1;
        }

        private static bool HasAudioRuntime()
        {
            if (!OperatingSystem.IsLinux()) return true;
            if (TryLoadNative("libopenal.so.1") || TryLoadNative("libopenal.so")) return true;
            return false;
        }

        private static bool TryLoadNative(string libraryName)
        {
            if (!NativeLibrary.TryLoad(libraryName, typeof(XnaAudioBackend).Assembly, searchPath: null, out IntPtr handle))
            {
                if (!NativeLibrary.TryLoad(libraryName, out handle)) return false;
            }
            NativeLibrary.Free(handle);
            return true;
        }

        private void ReleaseNativeResources()
        {
            for (int i = 0; i < _ambient.Length; i++)
            {
                try
                {
                    var inst = _ambient[i];
                    if (inst != null && !inst.IsDisposed)
                    {
                        if (inst.State == SoundState.Playing) inst.Stop();
                        inst.Dispose();
                    }
                }
                catch { }
                _ambient[i] = null;
            }

            for (int i = 0; i < _voices.Length; i++)
            {
                try
                {
                    var inst = _voices[i].Instance;
                    if (inst != null && !inst.IsDisposed)
                    {
                        if (inst.State == SoundState.Playing) inst.Stop();
                        inst.Dispose();
                    }
                }
                catch { }
                _voices[i] = default;
            }

            for (int i = 0; i < _effects.Length; i++)
            {
                try { _effects[i]?.Dispose(); }
                catch { }
                _effects[i] = null;
            }
        }
    }
}
