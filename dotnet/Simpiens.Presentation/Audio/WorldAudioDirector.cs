using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Audio
{
    /// <summary>
    /// Translates each completed <see cref="WorldViewFrame"/> and camera <see cref="View"/> into spatially panned,
    /// distance-attenuated <see cref="AudioCommand"/>s and a smooth <see cref="AmbientMix"/> (Epic AUDIO, AUD-2).
    /// Strictly read-only toward simulation state and zero-allocation on steady frames.
    /// </summary>
    public sealed class WorldAudioDirector
    {
        public const int MaxCommandsPerFrame = 12;

        private readonly AudioCommand[] _commands = new AudioCommand[MaxCommandsPerFrame];
        private readonly float[] _lastPlayed = new float[AudioSpecs.Count];
        private readonly Dictionary<EntityId, float> _prevCrawlerHp = new Dictionary<EntityId, float>(64);
        private readonly Dictionary<EntityId, float> _prevCreatureHp = new Dictionary<EntityId, float>(64);

        private int _commandCount;
        private float _realTime;
        private uint _playSequence;
        private long _lastTick = long.MinValue;
        private uint _lastEpoch;
        private AmbientMix _ambient;

        public WorldAudioDirector() => Array.Fill(_lastPlayed, -100f);

        public ReadOnlySpan<AudioCommand> Commands => _commands.AsSpan(0, _commandCount);
        public AmbientMix Ambient => _ambient;

        public void Reset()
        {
            _commandCount = 0;
            _realTime = 0f;
            _playSequence = 0;
            _lastTick = long.MinValue;
            _lastEpoch = 0;
            _ambient = default;
            Array.Fill(_lastPlayed, -100f);
            _prevCrawlerHp.Clear();
            _prevCreatureHp.Clear();
        }

        public void Advance(WorldViewFrame frame, WorldViewFrames frames, MapDefinition map, in View view, float realSeconds, float speed, bool paused)
        {
            _commandCount = 0;
            float dt = realSeconds > 0f ? realSeconds : 0f;
            _realTime += dt;

            if (frame == null)
            {
                SlewAmbient(default, dt, paused);
                return;
            }

            if (frame.Epoch != _lastEpoch)
            {
                SeedBaseline(frame);
                UpdateAmbientTarget(frame, map, view, dt, paused);
                return;
            }

            UpdateAmbientTarget(frame, map, view, dt, paused);

            if (frame.Tick == _lastTick) return;
            _lastTick = frame.Tick;

            if (paused)
            {
                SyncHpBaselines(frame);
                return;
            }

            bool fast = speed >= 4f;
            EmitChronicleCues(frame, frames, map, view, fast);
            EmitShotCues(frame, view, fast);
            EmitEntityCues(frame, frames, map, view, fast);
            EmitStationCues(frame, view, fast);
        }

        private void SeedBaseline(WorldViewFrame frame)
        {
            _lastEpoch = frame.Epoch;
            _lastTick = frame.Tick;
            _prevCrawlerHp.Clear();
            _prevCreatureHp.Clear();
            SyncHpBaselines(frame);
        }

        private void SyncHpBaselines(WorldViewFrame frame)
        {
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var e = ref frame[i];
                if (e.IsCrawler) _prevCrawlerHp[e.Id] = e.CrawlerHealth * Vitality.MaxHealth;
                else if (e.IsCreature)
                {
                    var kind = CreatureCatalog.Get(e.Creature);
                    _prevCreatureHp[e.Id] = e.CreatureHealth * (kind?.MaxHealth ?? 100f);
                }
            }
        }

        private void EmitChronicleCues(WorldViewFrame frame, WorldViewFrames frames, MapDefinition map, in View view, bool fast)
        {
            var events = frame.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var evt = events[i];
                if (!TryMapChronicleSound(evt.EventType, out var soundId)) continue;
                var spec = AudioSpecs.Get(soundId);
                if (spec.Bus == SoundBus.Sting)
                {
                    TryEmitGlobal(soundId, 1f, frame.Tick);
                    continue;
                }
                if (TryResolveEventPosition(frame, frames, map, evt, out var pos))
                {
                    float floor = soundId == SoundId.CaravanBell ? 0.75f : 0f;
                    TryEmitSpatial(soundId, pos, view, frame.Tick, fast, floorGain: floor);
                }
                else
                {
                    TryEmitGlobal(soundId, 1f, frame.Tick);
                }
            }
        }

        private static bool TryMapChronicleSound(ChronicleEventType type, out SoundId id)
        {
            switch (type)
            {
                case ChronicleEventType.TradeTransaction:
                    id = SoundId.TradeCoins;
                    return true;
                case ChronicleEventType.SupplyCaravanArrived:
                    id = SoundId.CaravanBell;
                    return true;
                case ChronicleEventType.StationBuilt:
                    id = SoundId.StationBuild;
                    return true;
                case ChronicleEventType.CreatureSlain:
                    id = SoundId.CreatureSlain;
                    return true;
                case ChronicleEventType.BountyPosted:
                case ChronicleEventType.ExpeditionSent:
                    id = SoundId.UiParchment;
                    return true;
                case ChronicleEventType.CrawlerDowned:
                case ChronicleEventType.CrawlerDied:
                case ChronicleEventType.ExpeditionDowned:
                case ChronicleEventType.UpkeepUnpaid:
                case ChronicleEventType.GuildQuit:
                    id = SoundId.StingCrisis;
                    return true;
                case ChronicleEventType.CreatureNamed:
                case ChronicleEventType.CreatureRankRose:
                    id = SoundId.StingNemesis;
                    return true;
                case ChronicleEventType.MasterpieceMade:
                case ChronicleEventType.NamedCreatureSlain:
                case ChronicleEventType.GateBreached:
                    id = SoundId.StingMasterpiece;
                    return true;
                case ChronicleEventType.SkillBandReached:
                case ChronicleEventType.CallingEarned:
                case ChronicleEventType.TechniqueChosen:
                case ChronicleEventType.TechniqueSponsored:
                case ChronicleEventType.EpithetEarned:
                case ChronicleEventType.BountyFulfilled:
                    id = SoundId.StingMilestone;
                    return true;
                default:
                    id = default;
                    return false;
            }
        }

        private void EmitShotCues(WorldViewFrame frame, in View view, bool fast)
        {
            for (int i = 0; i < frame.ShotCount; i++)
            {
                ref readonly var shot = ref frame.Shot(i);
                var sound = shot.ByCreature ? SoundId.SpitLaunch : SoundId.BowLoose;
                TryEmitSpatial(sound, shot.From, view, frame.Tick, fast);
            }
        }

        private void EmitEntityCues(WorldViewFrame frame, WorldViewFrames frames, MapDefinition map, in View view, bool fast)
        {
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var e = ref frame[i];
                var pos = frames != null ? frames.DrawnPosition(i) : e.Position;

                if (e.IsCrawler)
                {
                    float hp = e.CrawlerHealth * Vitality.MaxHealth;
                    if (_prevCrawlerHp.TryGetValue(e.Id, out float prev))
                    {
                        float delta = hp - prev;
                        if (delta <= -3f) TryEmitSpatial(SoundId.MeleeHit, pos, view, frame.Tick, fast);
                        else if (delta >= 8f) TryEmitSpatial(SoundId.HealChime, pos, view, frame.Tick, fast);
                    }
                    _prevCrawlerHp[e.Id] = hp;

                    uint h = MixHash(e.Id.GetHashCode(), frame.Tick);
                    if (e.VisualState == AgentVisualState.Harvesting && (h & 3u) == 0u)
                    {
                        var gatherSound = IsHerbOrGardenHarvest(e.SectorId, map) ? SoundId.ForageRustle : SoundId.MinePick;
                        TryEmitSpatial(gatherSound, pos, view, frame.Tick, fast);
                    }
                    else if (e.VisualState == AgentVisualState.Walking && view.Zoom >= 1.5f && (h & 7u) == 0u)
                    {
                        TryEmitSpatial(SoundId.FootstepSoft, pos, view, frame.Tick, fast);
                    }
                }
                else if (e.IsCreature)
                {
                    var kind = CreatureCatalog.Get(e.Creature);
                    float maxHp = kind?.MaxHealth ?? 100f;
                    float hp = e.CreatureHealth * maxHp;
                    if (e.Striking)
                    {
                        bool boss = kind != null && kind.IsBoss;
                        TryEmitSpatial(boss ? SoundId.BossSlam : SoundId.MeleeSwing, pos, view, frame.Tick, fast);
                    }
                    if (_prevCreatureHp.TryGetValue(e.Id, out float prev))
                    {
                        if (hp - prev <= -3f) TryEmitSpatial(SoundId.MeleeHit, pos, view, frame.Tick, fast);
                    }
                    _prevCreatureHp[e.Id] = hp;
                }
            }
        }

        private void EmitStationCues(WorldViewFrame frame, in View view, bool fast)
        {
            for (int i = 0; i < frame.StationCount; i++)
            {
                ref readonly var st = ref frame.Station(i);
                if (!st.Built || !st.Lit) continue;
                uint h = MixHash(st.Index + 31, frame.Tick);
                if ((h & 3u) != 0u) continue;
                if (st.Kind == StationKind.Forge) TryEmitSpatial(SoundId.ForgeHammer, st.Position, view, frame.Tick, fast);
                else if (st.Kind == StationKind.Still) TryEmitSpatial(SoundId.StillBubble, st.Position, view, frame.Tick, fast);
            }
        }

        private void UpdateAmbientTarget(WorldViewFrame frame, MapDefinition map, in View view, float dt, bool paused)
        {
            Vec2 cam = view.Camera.Centre;
            float zoomOut = Math.Clamp(1.25f - view.Zoom, 0f, 1f);
            float caveWind = 0.42f + 0.28f * zoomOut;

            float hearth = 0f;
            float workshop = 0f;
            float tavern = 0f;

            if (map != null)
            {
                for (int i = 0; i < map.Pois.Count; i++)
                {
                    if (map.Pois[i].Kind != PoiKind.Hearth) continue;
                    float d = Vec2.Distance(cam, map.Pois[i].Position);
                    float w = 0.10f + 0.62f / (1f + (d / 14f) * (d / 14f));
                    if (w > hearth) hearth = w;
                }

                float eveningFactor = EveningWeight(OutpostClock.MinuteOfDay(frame.Tick));
                if (eveningFactor > 0.01f)
                {
                    for (int i = 0; i < map.Buildings.Count; i++)
                    {
                        var b = map.Buildings[i];
                        if (b.Kind != BuildingKind.TavernHall) continue;
                        var center = new Vec2((b.Footprint.XMin + b.Footprint.XMax) * 0.5f, (b.Footprint.YMin + b.Footprint.YMax) * 0.5f);
                        float d = Vec2.Distance(cam, center);
                        float prox = 0.20f + 0.80f / (1f + (d / 20f) * (d / 20f));
                        float w = eveningFactor * prox * 0.60f;
                        if (w > tavern) tavern = w;
                    }
                }
            }

            for (int i = 0; i < frame.StationCount; i++)
            {
                ref readonly var st = ref frame.Station(i);
                if (!st.Built || !st.Lit) continue;
                float d = Vec2.Distance(cam, st.Position);
                float w = 0.12f + 0.42f / (1f + (d / 16f) * (d / 16f));
                if (w > workshop) workshop = w;
            }

            var target = new AmbientMix
            {
                CaveWind = Math.Clamp(caveWind, 0f, 1f),
                HearthCrackle = Math.Clamp(hearth, 0f, 1f),
                TavernEvening = Math.Clamp(tavern, 0f, 1f),
                WorkshopHum = Math.Clamp(workshop, 0f, 1f),
            };
            SlewAmbient(target, dt, paused);
        }

        private void SlewAmbient(in AmbientMix target, float dt, bool paused)
        {
            var goal = paused ? target.Scaled(0.55f) : target;
            float k = dt <= 0f ? 1f : Math.Clamp(dt * 2.5f, 0f, 1f);
            _ambient.CaveWind += (goal.CaveWind - _ambient.CaveWind) * k;
            _ambient.HearthCrackle += (goal.HearthCrackle - _ambient.HearthCrackle) * k;
            _ambient.TavernEvening += (goal.TavernEvening - _ambient.TavernEvening) * k;
            _ambient.WorkshopHum += (goal.WorkshopHum - _ambient.WorkshopHum) * k;
        }

        private static float EveningWeight(int minuteOfDay)
        {
            // Smooth rise 17:00 (1020) -> 19:00 (1140), plateau 19:00-22:30, fade out by 00:30 (30)
            if (minuteOfDay >= 1020 && minuteOfDay < 1140) return (minuteOfDay - 1020) / 120f;
            if (minuteOfDay >= 1140 && minuteOfDay <= 1350) return 1f;
            if (minuteOfDay > 1350) return 1f - (minuteOfDay - 1350) / 120f;
            if (minuteOfDay < 30) return 0.25f * (1f - minuteOfDay / 30f);
            return 0f;
        }

        private void TryEmitGlobal(SoundId id, float gain, long tick)
            => TryQueue(id, gain, pan: 0f, tick, fast: false);

        private void TryEmitSpatial(SoundId id, Vec2 worldPos, in View view, long tick, bool fast, float floorGain = 0f)
        {
            if (view.ViewportWidth <= 0 || view.ViewportHeight <= 0 || view.Projection == null)
            {
                TryQueue(id, 0.85f, pan: 0f, tick, fast);
                return;
            }

            Vec2 screen = view.WorldToScreen(worldPos);
            float halfW = MathF.Max(1f, view.ViewportWidth * 0.5f);
            float halfH = MathF.Max(1f, view.ViewportHeight * 0.5f);
            float dx = (screen.X - halfW) / halfW;
            float dy = (screen.Y - halfH) / halfH;
            float pan = Math.Clamp(dx * 0.90f, -0.85f, 0.85f);
            float normDist = MathF.Sqrt(dx * dx + dy * dy);

            if (normDist > 2.2f && floorGain <= 0f) return;

            float gain;
            if (normDist <= 1.0f) gain = 1f - 0.15f * normDist;
            else
            {
                float t = Math.Clamp((normDist - 1.0f) / 1.2f, 0f, 1f);
                gain = 0.85f * (1f - t) + 0.15f * t;
            }
            if (floorGain > gain) gain = floorGain;

            TryQueue(id, gain, pan, tick, fast);
        }

        private void TryQueue(SoundId id, float spatialGain, float pan, long tick, bool fast)
        {
            ref readonly var spec = ref AudioSpecs.Get(id);
            float cooldown = spec.CooldownSeconds;
            float speedGain = 1f;
            if (fast && IsRoutineSound(id))
            {
                cooldown *= 2f;
                speedGain = 0.75f;
            }

            int idx = (int)id;
            if ((uint)idx >= (uint)_lastPlayed.Length) return;
            if (_realTime - _lastPlayed[idx] < cooldown) return;

            float volume = Math.Clamp(spec.BaseVolume * spatialGain * speedGain, 0f, 1f);
            if (volume <= 0.01f) return;

            float pitch = 0f;
            if (spec.PitchJitter > 0f)
            {
                uint h = MixHash(idx ^ (int)(++_playSequence), tick);
                float unit = (h & 0xFFFFu) / 65535f;
                pitch = (unit * 2f - 1f) * spec.PitchJitter;
            }

            var cmd = new AudioCommand(id, spec.Bus, volume, pitch, pan, spec.Priority);
            if (InsertCommand(cmd)) _lastPlayed[idx] = _realTime;
        }

        private bool InsertCommand(in AudioCommand cmd)
        {
            if (_commandCount < MaxCommandsPerFrame)
            {
                _commands[_commandCount++] = cmd;
                return true;
            }
            int lowestIdx = 0;
            byte lowestPriority = _commands[0].Priority;
            for (int i = 1; i < _commandCount; i++)
            {
                if (_commands[i].Priority < lowestPriority)
                {
                    lowestPriority = _commands[i].Priority;
                    lowestIdx = i;
                }
            }
            if (cmd.Priority <= lowestPriority) return false;
            _commands[lowestIdx] = cmd;
            return true;
        }

        private static bool IsRoutineSound(SoundId id) => id switch
        {
            SoundId.MinePick => true,
            SoundId.ForageRustle => true,
            SoundId.ForgeHammer => true,
            SoundId.StillBubble => true,
            SoundId.FootstepSoft => true,
            SoundId.TradeCoins => true,
            _ => false,
        };

        private static bool IsHerbOrGardenHarvest(int sectorId, MapDefinition map)
        {
            if (map == null || sectorId < 0) return false;
            var g = map.GroundOf((byte)sectorId).Kind;
            return g == GroundKind.Garden || g == GroundKind.Overgrown;
        }

        private static bool TryResolveEventPosition(WorldViewFrame frame, WorldViewFrames frames, MapDefinition map, in ChronicleEvent evt, out Vec2 pos)
        {
            if (evt.ActorAId != EntityId.None && frame.TryGetIndex(evt.ActorAId, out int idx))
            {
                pos = frames != null ? frames.DrawnPosition(idx) : frame[idx].Position;
                return true;
            }
            if (map != null && evt.SectorId >= 0)
            {
                var sectors = map.Sectors;
                for (int i = 0; i < sectors.Count; i++)
                {
                    if (sectors[i].Id != evt.SectorId) continue;
                    var b = sectors[i].Bounds;
                    pos = new Vec2((b.XMin + b.XMax) * 0.5f, (b.YMin + b.YMax) * 0.5f);
                    return true;
                }
            }
            pos = default;
            return false;
        }

        private static uint MixHash(int a, long tick)
        {
            uint h = (uint)a * 2654435761u ^ (uint)tick * 2246822519u;
            h ^= h >> 15;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            return h;
        }
    }
}
