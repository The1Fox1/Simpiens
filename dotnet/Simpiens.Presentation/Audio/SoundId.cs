using System;

namespace Simpiens.Presentation.Audio
{
    /// <summary>Mixer bus a <see cref="SoundId"/> routes through.</summary>
    public enum SoundBus : byte
    {
        Ambient = 0,
        World = 1,
        Ui = 2,
        Sting = 3,
    }

    /// <summary>Every procedural audio cue in Simpiens (Epic AUDIO, AUD-1).</summary>
    public enum SoundId : byte
    {
        // Ambient beds (4s seamless loops)
        AmbientCaveWind = 0,
        AmbientHearthCrackle = 1,
        AmbientTavernEvening = 2,
        AmbientWorkshopHum = 3,

        // UI SFX
        UiClick = 4,
        UiWindowOpen = 5,
        UiWindowClose = 6,
        UiSliderTick = 7,
        UiCoin = 8,
        UiParchment = 9,
        UiPause = 10,
        UiAlert = 11,

        // World & Economy SFX
        TradeCoins = 12,
        MinePick = 13,
        ForageRustle = 14,
        ForgeHammer = 15,
        StillBubble = 16,
        StationBuild = 17,
        CaravanBell = 18,
        HealChime = 19,
        FootstepSoft = 20,
        DoorWood = 21,

        // Combat SFX
        MeleeSwing = 22,
        MeleeHit = 23,
        BowLoose = 24,
        SpitLaunch = 25,
        CreatureSlain = 26,
        BossSlam = 27,

        // Story, Crisis & Milestone Stings
        StingCrisis = 28,
        StingNemesis = 29,
        StingMilestone = 30,
        StingMasterpiece = 31,
    }

    /// <summary>User-configurable volume mix and mute flags, stored alongside client settings.</summary>
    public struct AudioSettings : IEquatable<AudioSettings>
    {
        public float Master;
        public float Ambient;
        public float Sfx;
        public float Ui;
        public bool Muted;
        public bool MuteWhenUnfocused;

        public static AudioSettings Default => new AudioSettings
        {
            Master = 0.75f,
            Ambient = 0.70f,
            Sfx = 0.85f,
            Ui = 0.80f,
            Muted = false,
            MuteWhenUnfocused = true,
        };

        /// <summary>Returns a copy with all gains safely clamped into [0, 1].</summary>
        public readonly AudioSettings Clamp() => new AudioSettings
        {
            Master = Clamp01(Master),
            Ambient = Clamp01(Ambient),
            Sfx = Clamp01(Sfx),
            Ui = Clamp01(Ui),
            Muted = Muted,
            MuteWhenUnfocused = MuteWhenUnfocused,
        };

        /// <summary>Effective linear volume multiplier for <paramref name="bus"/> when active.</summary>
        public readonly float GainFor(SoundBus bus)
        {
            if (Muted) return 0f;
            float master = Clamp01(Master);
            return bus switch
            {
                SoundBus.Ambient => master * Clamp01(Ambient),
                SoundBus.World => master * Clamp01(Sfx),
                SoundBus.Sting => master * Clamp01(Sfx),
                SoundBus.Ui => master * Clamp01(Ui),
                _ => master,
            };
        }

        public readonly bool Equals(AudioSettings other)
            => Master == other.Master
            && Ambient == other.Ambient
            && Sfx == other.Sfx
            && Ui == other.Ui
            && Muted == other.Muted
            && MuteWhenUnfocused == other.MuteWhenUnfocused;

        public override readonly bool Equals(object obj) => obj is AudioSettings other && Equals(other);

        public override readonly int GetHashCode() => HashCode.Combine(Master, Ambient, Sfx, Ui, Muted, MuteWhenUnfocused);

        public static bool operator ==(AudioSettings left, AudioSettings right) => left.Equals(right);
        public static bool operator !=(AudioSettings left, AudioSettings right) => !left.Equals(right);

        private static float Clamp01(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Math.Clamp(v, 0f, 1f);
    }

    /// <summary>A single one-shot playback instruction emitted by UI or <c>WorldAudioDirector</c>.</summary>
    public readonly struct AudioCommand
    {
        public AudioCommand(SoundId id, SoundBus bus, float volume, float pitch, float pan, byte priority)
        {
            Id = id;
            Bus = bus;
            Volume = Math.Clamp(volume, 0f, 1f);
            Pitch = Math.Clamp(pitch, -0.5f, 0.5f);
            Pan = Math.Clamp(pan, -1f, 1f);
            Priority = priority;
        }

        public SoundId Id { get; }
        public SoundBus Bus { get; }
        public float Volume { get; }
        public float Pitch { get; }
        public float Pan { get; }
        public byte Priority { get; }
    }

    /// <summary>Target relative weights [0..1] for the four continuous ambient soundscape beds.</summary>
    public struct AmbientMix
    {
        public float CaveWind;
        public float HearthCrackle;
        public float TavernEvening;
        public float WorkshopHum;

        public readonly AmbientMix Scaled(float factor)
        {
            float f = Math.Clamp(factor, 0f, 1f);
            return new AmbientMix
            {
                CaveWind = CaveWind * f,
                HearthCrackle = HearthCrackle * f,
                TavernEvening = TavernEvening * f,
                WorkshopHum = WorkshopHum * f,
            };
        }
    }

    /// <summary>Static metadata for each <see cref="SoundId"/>: bus, base gain, cooldown, priority, jitter and loop flag.</summary>
    public readonly struct AudioCueSpec
    {
        public AudioCueSpec(SoundId id, SoundBus bus, float baseVolume, float cooldownSeconds, byte priority, float pitchJitter, bool isLoop = false)
        {
            Id = id;
            Bus = bus;
            BaseVolume = baseVolume;
            CooldownSeconds = cooldownSeconds;
            Priority = priority;
            PitchJitter = pitchJitter;
            IsLoop = isLoop;
        }

        public SoundId Id { get; }
        public SoundBus Bus { get; }
        public float BaseVolume { get; }
        public float CooldownSeconds { get; }
        public byte Priority { get; }
        public float PitchJitter { get; }
        public bool IsLoop { get; }
    }

    /// <summary>Static table of all 32 <see cref="AudioCueSpec"/> definitions, indexed directly with zero allocation.</summary>
    public static class AudioSpecs
    {
        public const int Count = 32;

        private static readonly AudioCueSpec[] Table = Build();

        public static ref readonly AudioCueSpec Get(SoundId id)
        {
            int index = (int)id;
            if ((uint)index >= (uint)Table.Length) index = 0;
            return ref Table[index];
        }

        private static AudioCueSpec[] Build()
        {
            var specs = new AudioCueSpec[Count];
            // Ambient beds
            Add(specs, new AudioCueSpec(SoundId.AmbientCaveWind,      SoundBus.Ambient, 0.34f, 0f,    10,  0f,    isLoop: true));
            Add(specs, new AudioCueSpec(SoundId.AmbientHearthCrackle, SoundBus.Ambient, 0.38f, 0f,    10,  0f,    isLoop: true));
            Add(specs, new AudioCueSpec(SoundId.AmbientTavernEvening, SoundBus.Ambient, 0.32f, 0f,    10,  0f,    isLoop: true));
            Add(specs, new AudioCueSpec(SoundId.AmbientWorkshopHum,   SoundBus.Ambient, 0.30f, 0f,    10,  0f,    isLoop: true));

            // UI SFX
            Add(specs, new AudioCueSpec(SoundId.UiClick,       SoundBus.Ui, 0.55f, 0.03f, 80, 0.04f));
            Add(specs, new AudioCueSpec(SoundId.UiWindowOpen,  SoundBus.Ui, 0.58f, 0.05f, 85, 0.02f));
            Add(specs, new AudioCueSpec(SoundId.UiWindowClose, SoundBus.Ui, 0.52f, 0.05f, 85, 0.02f));
            Add(specs, new AudioCueSpec(SoundId.UiSliderTick,  SoundBus.Ui, 0.38f, 0.04f, 70, 0.05f));
            Add(specs, new AudioCueSpec(SoundId.UiCoin,        SoundBus.Ui, 0.56f, 0.06f, 85, 0.04f));
            Add(specs, new AudioCueSpec(SoundId.UiParchment,   SoundBus.Ui, 0.58f, 0.08f, 85, 0.04f));
            Add(specs, new AudioCueSpec(SoundId.UiPause,       SoundBus.Ui, 0.55f, 0.05f, 90, 0.01f));
            Add(specs, new AudioCueSpec(SoundId.UiAlert,       SoundBus.Ui, 0.62f, 0.12f, 92, 0.02f));

            // World & Economy SFX
            Add(specs, new AudioCueSpec(SoundId.TradeCoins,    SoundBus.World, 0.45f, 0.35f, 55, 0.06f));
            Add(specs, new AudioCueSpec(SoundId.MinePick,      SoundBus.World, 0.36f, 0.55f, 35, 0.10f));
            Add(specs, new AudioCueSpec(SoundId.ForageRustle,  SoundBus.World, 0.28f, 0.65f, 25, 0.12f));
            Add(specs, new AudioCueSpec(SoundId.ForgeHammer,   SoundBus.World, 0.44f, 0.85f, 45, 0.08f));
            Add(specs, new AudioCueSpec(SoundId.StillBubble,   SoundBus.World, 0.32f, 0.90f, 35, 0.10f));
            Add(specs, new AudioCueSpec(SoundId.StationBuild,  SoundBus.World, 0.65f, 0.30f, 75, 0.04f));
            Add(specs, new AudioCueSpec(SoundId.CaravanBell,   SoundBus.World, 0.72f, 1.50f, 88, 0.02f));
            Add(specs, new AudioCueSpec(SoundId.HealChime,     SoundBus.World, 0.46f, 0.45f, 60, 0.04f));
            Add(specs, new AudioCueSpec(SoundId.FootstepSoft,  SoundBus.World, 0.16f, 0.24f, 15, 0.12f));
            Add(specs, new AudioCueSpec(SoundId.DoorWood,      SoundBus.World, 0.32f, 0.50f, 30, 0.06f));

            // Combat SFX
            Add(specs, new AudioCueSpec(SoundId.MeleeSwing,    SoundBus.World, 0.42f, 0.16f, 55, 0.10f));
            Add(specs, new AudioCueSpec(SoundId.MeleeHit,      SoundBus.World, 0.54f, 0.10f, 70, 0.08f));
            Add(specs, new AudioCueSpec(SoundId.BowLoose,      SoundBus.World, 0.46f, 0.14f, 60, 0.08f));
            Add(specs, new AudioCueSpec(SoundId.SpitLaunch,    SoundBus.World, 0.44f, 0.18f, 58, 0.08f));
            Add(specs, new AudioCueSpec(SoundId.CreatureSlain, SoundBus.World, 0.62f, 0.22f, 80, 0.06f));
            Add(specs, new AudioCueSpec(SoundId.BossSlam,      SoundBus.World, 0.80f, 0.40f, 95, 0.04f));

            // Stings
            Add(specs, new AudioCueSpec(SoundId.StingCrisis,      SoundBus.Sting, 0.76f, 2.00f, 100, 0f));
            Add(specs, new AudioCueSpec(SoundId.StingNemesis,     SoundBus.Sting, 0.78f, 2.00f, 102, 0f));
            Add(specs, new AudioCueSpec(SoundId.StingMilestone,   SoundBus.Sting, 0.68f, 1.50f, 96,  0f));
            Add(specs, new AudioCueSpec(SoundId.StingMasterpiece, SoundBus.Sting, 0.82f, 2.50f, 105, 0f));
            return specs;
        }

        private static void Add(AudioCueSpec[] specs, in AudioCueSpec spec) => specs[(int)spec.Id] = spec;
    }
}
