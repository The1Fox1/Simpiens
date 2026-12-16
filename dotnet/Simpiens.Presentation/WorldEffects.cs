using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Items;

namespace Simpiens.Presentation
{
    /// <summary>
    /// Transient world-space visual feedback (Epic ATMOSPHERE, ATM-2): melee slash arcs, ambient &amp; impact particles
    /// (footstep dust, mining sparks, forge embers, alchemy steam, healing motes, bleeding drops, projectile impacts), and
    /// floating damage/gold/milestone popups. Backed by fixed struct ring buffers and pre-cached strings so steady frames
    /// allocate zero bytes. Advances exclusively in <see cref="Advance"/> and draws read-only in <see cref="Present"/>.
    /// </summary>
    public sealed class WorldEffects
    {
        public const float SlashDuration = 0.18f;
        public const float DustDuration = 0.35f;
        public const float SparkDuration = 0.30f;
        public const float EmberDuration = 0.55f;
        public const float SteamDuration = 0.65f;
        public const float HealDuration = 0.50f;
        public const float BleedDuration = 0.40f;
        public const float PopupDuration = 0.95f;

        private const int MaxNumberedLabel = 250;
        private static readonly string[] DamageLabels = BuildNumberedLabels("-", "");
        private static readonly string[] HealLabels = BuildNumberedLabels("+", "");
        private static readonly string[] GoldGainLabels = BuildNumberedLabels("+", "g");
        private static readonly string[] GoldSpendLabels = BuildNumberedLabels("-", "g");

        private static readonly int SlashSprite = SpriteSheets.World.IndexOf(EffectSprites.Slash);
        private static readonly int SparkSprite = SpriteSheets.World.IndexOf(EffectSprites.Spark);
        private static readonly int DustSprite = SpriteSheets.World.IndexOf(EffectSprites.Dust);

        private static readonly Rgba32 DustColour = new Rgba32(188, 172, 146, 130);
        private static readonly Rgba32 OreSparkColour = new Rgba32(255, 226, 128, 240);
        private static readonly Rgba32 ForgeEmberColour = new Rgba32(255, 142, 62, 235);
        private static readonly Rgba32 SteamColour = new Rgba32(198, 236, 224, 155);
        private static readonly Rgba32 HealColour = new Rgba32(138, 242, 148, 235);
        private static readonly Rgba32 BleedColour = new Rgba32(212, 42, 42, 220);
        private static readonly Rgba32 BoltImpactColour = new Rgba32(255, 226, 168, 245);
        private static readonly Rgba32 SpitImpactColour = new Rgba32(168, 232, 84, 240);
        private static readonly Rgba32 SlashColour = new Rgba32(255, 244, 214, 240);
        private static readonly Rgba32 DamagePopupColour = new Rgba32(255, 118, 96, 255);
        private static readonly Rgba32 CreatureDamagePopupColour = new Rgba32(255, 234, 184, 255);
        private static readonly Rgba32 HealPopupColour = new Rgba32(132, 240, 148, 255);
        private static readonly Rgba32 GoldPopupColour = new Rgba32(255, 214, 102, 255);
        private static readonly Rgba32 GoldOutPopupColour = new Rgba32(236, 156, 112, 255);
        private static readonly Rgba32 MilestonePopupColour = new Rgba32(255, 206, 86, 255);
        private static readonly Rgba32 NemesisPopupColour = new Rgba32(255, 92, 92, 255);

        private struct SlashArc
        {
            public float X, Y, Z, Angle, Start, Duration;
            public Rgba32 Colour;
        }

        private struct Particle
        {
            public float X, Y, Z, Vx, Vy, Vz, Start, Duration, Size;
            public int Sprite;
            public Rgba32 Colour;
        }

        private struct WorldPopup
        {
            public float X, Y, Z, Start, Duration;
            public string Text;
            public Rgba32 Colour;
        }

        private readonly SlashArc[] _slashes = new SlashArc[16];
        private int _slashNext, _slashCount;

        private readonly Particle[] _particles = new Particle[128];
        private int _particleNext, _particleCount;

        private readonly WorldPopup[] _popups = new WorldPopup[24];
        private int _popupNext, _popupCount;

        private readonly Dictionary<EntityId, float> _prevCrawlerHp = new Dictionary<EntityId, float>(64);
        private readonly Dictionary<EntityId, float> _prevCreatureHp = new Dictionary<EntityId, float>(64);
        private long _lastTick = long.MinValue;
        private uint _lastEpoch;
        private long _lastStallGold;

        public int ActiveSlashes => _slashCount;
        public int ActiveParticles => _particleCount;
        public int ActivePopups => _popupCount;

        public void Reset()
        {
            _slashNext = 0;
            _slashCount = 0;
            _particleNext = 0;
            _particleCount = 0;
            _popupNext = 0;
            _popupCount = 0;
            _prevCrawlerHp.Clear();
            _prevCreatureHp.Clear();
            _lastTick = long.MinValue;
            _lastEpoch = 0;
            _lastStallGold = 0;
        }

        public void Advance(WorldViewFrame frame, WorldViewFrames frames, IViewProjection projection, float viewSeconds)
        {
            if (frame == null) return;
            if (frame.Epoch != _lastEpoch)
            {
                SeedBaseline(frame);
                return;
            }
            if (frame.Tick == _lastTick) return;

            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                var drawn = frames != null ? frames.DrawnPosition(i) : entity.Position;
                if (entity.IsCrawler)
                {
                    float hp = entity.CrawlerHealth * Vitality.MaxHealth;
                    if (_prevCrawlerHp.TryGetValue(entity.Id, out float prev))
                    {
                        float delta = hp - prev;
                        if (delta <= -3f)
                        {
                            int dmg = SimMath.Clamp(SimMath.RoundToInt(-delta), 1, MaxNumberedLabel);
                            AddPopup(drawn, 1.15f, DamageLabels[dmg], DamagePopupColour, viewSeconds);
                            SpawnBurst(drawn, 0.25f, 3, SparkSprite, BoltImpactColour, SparkDuration, 4f, viewSeconds, Hash(entity.Id.GetHashCode(), frame.Tick));
                        }
                        else if (delta >= 8f)
                        {
                            int heal = SimMath.Clamp(SimMath.RoundToInt(delta), 1, MaxNumberedLabel);
                            AddPopup(drawn, 1.15f, HealLabels[heal], HealPopupColour, viewSeconds);
                            SpawnRising(drawn, 0.2f, 3, SparkSprite, HealColour, HealDuration, 4f, viewSeconds, Hash(entity.Id.GetHashCode(), frame.Tick));
                        }
                    }
                    _prevCrawlerHp[entity.Id] = hp;

                    uint h = Hash(entity.Id.GetHashCode(), frame.Tick);
                    if ((entity.Flags & CrawlerFlags.Collapsed) != 0)
                    {
                        if ((h & 3u) == 0u) SpawnParticle(drawn.X, drawn.Y, 0.12f, 0f, -0.35f, -0.25f, SparkSprite, BleedColour, BleedDuration, 4f, viewSeconds);
                    }
                    else if (entity.VisualState == AgentVisualState.Walking && (h & 7u) == 0u)
                    {
                        float jx = ((h >> 3) & 3u) * 0.05f - 0.08f;
                        float jy = ((h >> 5) & 3u) * 0.05f - 0.08f;
                        SpawnParticle(drawn.X + jx, drawn.Y + jy, 0.04f, 0f, 0f, 0.18f, DustSprite, DustColour, DustDuration, 6f, viewSeconds);
                    }
                    else if (entity.VisualState == AgentVisualState.Harvesting && (h & 3u) == 0u)
                    {
                        SpawnBurst(drawn, 0.28f, 2, SparkSprite, OreSparkColour, SparkDuration, 4f, viewSeconds, h);
                    }
                }
                else if (entity.IsCreature)
                {
                    var kind = CreatureCatalog.Get(entity.Creature);
                    float maxHp = kind?.MaxHealth ?? 100f;
                    float hp = entity.CreatureHealth * maxHp;
                    if (entity.Striking)
                    {
                        Vec2 dir = new Vec2(1f, 0f);
                        if (frames != null && frames.TryGetDrawnPosition(entity.CreatureTarget, out var quarry))
                        {
                            var delta = quarry - drawn;
                            if (delta.SqrMagnitude > 1e-4f) dir = delta.Normalized;
                        }
                        var viewDir = projection != null ? projection.ToView(dir) : dir;
                        float angle = viewDir.SqrMagnitude > 1e-6f ? MathF.Atan2(viewDir.Y, viewDir.X) : 0f;
                        AddSlash(drawn + dir * 0.35f, 0.30f, angle, SlashColour, viewSeconds);
                    }
                    if (_prevCreatureHp.TryGetValue(entity.Id, out float prev))
                    {
                        float delta = hp - prev;
                        if (delta <= -3f)
                        {
                            int dmg = SimMath.Clamp(SimMath.RoundToInt(-delta), 1, MaxNumberedLabel);
                            AddPopup(drawn, 1.05f, DamageLabels[dmg], CreatureDamagePopupColour, viewSeconds);
                            uint h = Hash(entity.Id.GetHashCode(), frame.Tick);
                            AddSlash(drawn, 0.28f, ((h & 7u) - 3.5f) * 0.45f, SlashColour, viewSeconds);
                            SpawnBurst(drawn, 0.25f, 3, SparkSprite, BoltImpactColour, SparkDuration, 4f, viewSeconds, h);
                        }
                    }
                    _prevCreatureHp[entity.Id] = hp;
                }
            }

            for (int i = 0; i < frame.StationCount; i++)
            {
                ref readonly var station = ref frame.Station(i);
                if (!station.Built || !station.Lit) continue;
                uint h = Hash(station.Index + 17, frame.Tick);
                if (station.Kind == StationKind.Forge && (h & 1u) == 0u)
                    SpawnRising(station.Position, 0.35f, 1, SparkSprite, ForgeEmberColour, EmberDuration, 4f, viewSeconds, h);
                else if (station.Kind == StationKind.Still && (h & 3u) == 0u)
                    SpawnRising(station.Position, 0.40f, 1, DustSprite, SteamColour, SteamDuration, 5f, viewSeconds, h);
            }

            int goldDelta = frame.StallCount > 0 ? (int)(frame.Stall(0).TreasuryGold - _lastStallGold) : 0;
            bool sawTrade = false;
            var events = frame.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                switch (ev.EventType)
                {
                    case ChronicleEventType.TradeTransaction:
                        sawTrade = true;
                        break;
                    case ChronicleEventType.BountyFulfilled when ev.ExtraData >= 1f:
                    {
                        int reward = SimMath.Clamp(SimMath.RoundToInt(ev.ExtraData), 1, MaxNumberedLabel);
                        var at = FindEntityOrStall(frame, frames, ev.ActorAId);
                        AddPopup(at, 0.85f, GoldGainLabels[reward], GoldPopupColour, viewSeconds);
                        break;
                    }
                    case ChronicleEventType.MasterpieceMade:
                        AddPopup(FindEntityOrStall(frame, frames, ev.ActorAId), 0.90f, "Masterpiece!", MilestonePopupColour, viewSeconds);
                        break;
                    case ChronicleEventType.EpithetEarned:
                        AddPopup(FindEntityOrStall(frame, frames, ev.ActorAId), 0.90f, "Epithet!", MilestonePopupColour, viewSeconds);
                        break;
                    case ChronicleEventType.CreatureNamed:
                        AddPopup(FindEntityOrStall(frame, frames, ev.ActorAId), 0.90f, "Nemesis!", NemesisPopupColour, viewSeconds);
                        break;
                }
            }
            if (sawTrade && goldDelta != 0 && frame.StallCount > 0)
            {
                int abs = SimMath.Clamp(Math.Abs(goldDelta), 1, MaxNumberedLabel);
                var stallAt = frame.Stall(0).Position;
                if (goldDelta > 0) AddPopup(stallAt, 0.85f, GoldGainLabels[abs], GoldPopupColour, viewSeconds);
                else AddPopup(stallAt, 0.85f, GoldSpendLabels[abs], GoldOutPopupColour, viewSeconds);
            }

            _lastStallGold = frame.StallCount > 0 ? frame.Stall(0).TreasuryGold : 0;
            _lastTick = frame.Tick;
        }

        /// <summary>Spawns impact sparks when a projectile reaches its destination.</summary>
        public void SpawnImpact(Vec2 at, bool byCreature, float viewSeconds)
        {
            var colour = byCreature ? SpitImpactColour : BoltImpactColour;
            SpawnBurst(at, 0.22f, 3, SparkSprite, colour, SparkDuration, 4f, viewSeconds, Hash((int)(at.X * 100f), (int)(at.Y * 100f) + (int)(viewSeconds * 60f)));
        }

        /// <summary>Adds active transient particles, slashes, and floating popups to the frame (read-only).</summary>
        public void Present(DrawList items, List<WorldLabel> labels, FogOfWar fog, ScenePen pen, IViewProjection projection, float viewSeconds)
        {
            if (pen == null || projection == null) return;

            for (int i = 0; i < _particleCount; i++)
            {
                ref readonly var p = ref _particles[i];
                float age = viewSeconds - p.Start;
                if (age < 0f || age >= p.Duration) continue;
                float t = age / p.Duration;
                var at = new Vec2(p.X + p.Vx * age, p.Y + p.Vy * age);
                float shown = fog != null ? fog.Visibility(at, viewSeconds) : 1f;
                if (shown <= 0f) continue;
                byte alpha = (byte)SimMath.RoundToInt(p.Colour.A * (1f - t) * shown);
                if (alpha == 0) continue;
                ref var item = ref pen.AddSprite(DrawRole.Prop, projection.Depth(at) + 0.01f, p.Sprite, at.X, at.Y, p.Size, p.Size,
                    new Rgba32(p.Colour.R, p.Colour.G, p.Colour.B, alpha), DrawSheet.World);
                item.Z = MathF.Max(0f, p.Z + p.Vz * age);
            }

            for (int i = 0; i < _slashCount; i++)
            {
                ref readonly var s = ref _slashes[i];
                float age = viewSeconds - s.Start;
                if (age < 0f || age >= s.Duration) continue;
                float t = age / s.Duration;
                var at = new Vec2(s.X, s.Y);
                float shown = fog != null ? fog.Visibility(at, viewSeconds) : 1f;
                if (shown <= 0f) continue;
                byte alpha = (byte)SimMath.RoundToInt(s.Colour.A * (1f - t * t) * shown);
                if (alpha == 0) continue;
                ref var item = ref pen.AddSprite(DrawRole.Prop, projection.Depth(at) + 0.02f, SlashSprite, at.X, at.Y, 12f, 12f,
                    new Rgba32(s.Colour.R, s.Colour.G, s.Colour.B, alpha), DrawSheet.World);
                item.Z = s.Z;
                item.Rotation = s.Angle + (t - 0.5f) * 0.55f;
            }

            if (labels == null) return;
            for (int i = 0; i < _popupCount; i++)
            {
                ref readonly var pop = ref _popups[i];
                float age = viewSeconds - pop.Start;
                if (age < 0f || age >= pop.Duration) continue;
                float t = age / pop.Duration;
                var at = new Vec2(pop.X, pop.Y);
                float shown = fog != null ? fog.Visibility(at, viewSeconds) : 1f;
                if (shown <= 0f) continue;
                float fade = t <= 0.65f ? 1f : 1f - (t - 0.65f) / 0.35f;
                byte alpha = (byte)SimMath.RoundToInt(pop.Colour.A * fade * shown);
                if (alpha == 0) continue;
                labels.Add(new WorldLabel(pop.Text, at, LabelKind.Popup, new Rgba32(pop.Colour.R, pop.Colour.G, pop.Colour.B, alpha), pop.Z + t * 0.65f));
            }
        }

        private void SeedBaseline(WorldViewFrame frame)
        {
            _prevCrawlerHp.Clear();
            _prevCreatureHp.Clear();
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                if (entity.IsCrawler) _prevCrawlerHp[entity.Id] = entity.CrawlerHealth * Vitality.MaxHealth;
                else if (entity.IsCreature)
                {
                    float maxHp = CreatureCatalog.Get(entity.Creature)?.MaxHealth ?? 100f;
                    _prevCreatureHp[entity.Id] = entity.CreatureHealth * maxHp;
                }
            }
            _lastStallGold = frame.StallCount > 0 ? frame.Stall(0).TreasuryGold : 0;
            _lastEpoch = frame.Epoch;
            _lastTick = frame.Tick;
        }

        private static Vec2 FindEntityOrStall(WorldViewFrame frame, WorldViewFrames frames, EntityId id)
        {
            if (id != default && frames != null && frames.TryGetDrawnPosition(id, out var pos)) return pos;
            if (id != default && frame.TryGetIndex(id, out int idx)) return frame[idx].Position;
            return frame.StallCount > 0 ? frame.Stall(0).Position : Vec2.Zero;
        }

        private void AddSlash(Vec2 at, float z, float angle, Rgba32 colour, float viewSeconds)
        {
            _slashes[_slashNext] = new SlashArc { X = at.X, Y = at.Y, Z = z, Angle = angle, Start = viewSeconds, Duration = SlashDuration, Colour = colour };
            _slashNext = (_slashNext + 1) % _slashes.Length;
            if (_slashCount < _slashes.Length) _slashCount++;
        }

        private void AddPopup(Vec2 at, float z, string text, Rgba32 colour, float viewSeconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            _popups[_popupNext] = new WorldPopup { X = at.X, Y = at.Y, Z = z, Start = viewSeconds, Duration = PopupDuration, Text = text, Colour = colour };
            _popupNext = (_popupNext + 1) % _popups.Length;
            if (_popupCount < _popups.Length) _popupCount++;
        }

        private void SpawnParticle(float x, float y, float z, float vx, float vy, float vz, int sprite, Rgba32 colour, float duration, float size, float viewSeconds)
        {
            _particles[_particleNext] = new Particle { X = x, Y = y, Z = z, Vx = vx, Vy = vy, Vz = vz, Sprite = sprite, Colour = colour, Start = viewSeconds, Duration = duration, Size = size };
            _particleNext = (_particleNext + 1) % _particles.Length;
            if (_particleCount < _particles.Length) _particleCount++;
        }

        private void SpawnBurst(Vec2 at, float z, int count, int sprite, Rgba32 colour, float duration, float size, float viewSeconds, uint seed)
        {
            for (int i = 0; i < count; i++)
            {
                uint h = Hash((int)seed + i * 31, i);
                float angle = (h & 255u) * (MathF.PI * 2f / 256f);
                float speed = 0.6f + ((h >> 8) & 15u) * 0.05f;
                SpawnParticle(at.X, at.Y, z, MathF.Cos(angle) * speed, MathF.Sin(angle) * speed, 0.9f, sprite, colour, duration, size, viewSeconds);
            }
        }

        private void SpawnRising(Vec2 at, float z, int count, int sprite, Rgba32 colour, float duration, float size, float viewSeconds, uint seed)
        {
            for (int i = 0; i < count; i++)
            {
                uint h = Hash((int)seed + i * 19, i + 7);
                float ox = ((h & 15u) / 15f - 0.5f) * 0.35f;
                float oy = (((h >> 4) & 15u) / 15f - 0.5f) * 0.35f;
                float vz = 0.65f + ((h >> 8) & 7u) * 0.08f;
                SpawnParticle(at.X + ox, at.Y + oy, z, ox * 0.3f, oy * 0.3f, vz, sprite, colour, duration, size, viewSeconds);
            }
        }

        private static uint Hash(int a, long b)
        {
            unchecked
            {
                uint h = (uint)(a * 374761393 + (int)b * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        private static string[] BuildNumberedLabels(string prefix, string suffix)
        {
            var labels = new string[MaxNumberedLabel + 1];
            labels[0] = "";
            for (int i = 1; i <= MaxNumberedLabel; i++) labels[i] = string.Concat(prefix, i.ToString(), suffix);
            return labels;
        }
    }
}
