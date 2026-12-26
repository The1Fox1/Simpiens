using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Entities;

namespace Simpiens.Presentation
{
    /// <summary>
    /// 4-way isometric facing for modular Tactics Ogre crawlers (Epic ART Plan 3, ART-3A):
    /// SE and NE are drawn natively; SW mirrors SE and NW mirrors NE via <see cref="DrawItem.FlipX"/>.
    /// </summary>
    public enum CrawlerFacing : byte
    {
        SouthEast = 0,
        SouthWest = 1,
        NorthEast = 2,
        NorthWest = 3,
    }

    /// <summary>
    /// How a crawler looks this frame: its state, its animation frame, and the tilt and squash of its micro-animation.
    /// Which pixels that is, is the view mode's art (graphics V2): the pose decides no sprite.
    /// </summary>
    public readonly struct CrawlerPose
    {
        public CrawlerPose(AgentVisualState state, int frame, float tiltDegrees, float scaleX, float scaleY)
        {
            State = state;
            Frame = frame;
            TiltDegrees = tiltDegrees;
            ScaleX = scaleX;
            ScaleY = scaleY;
        }

        public AgentVisualState State { get; }
        /// <summary>The state's animation frame, 0 or 1 (<see cref="CrawlerAppearance.AnimationFrame"/>).</summary>
        public int Frame { get; }
        /// <summary>Counter-clockwise, as Unity's z rotation.</summary>
        public float TiltDegrees { get; }
        /// <summary>Multipliers of the crawler's size (<see cref="Art.TopDownArtTable.CrawlerSize"/>).</summary>
        public float ScaleX { get; }
        public float ScaleY { get; }
    }

    /// <summary>
    /// A crawler's look (Epic CLIENT M1): a port of Unity's <c>AgentView</c>, rule for rule. The state shown is the
    /// simulation's visual state with the crises and social moments on top; a state is held for
    /// <see cref="MinDisplayTicks"/> ticks before it may change, so sub-tick flashes stay readable; each state has its
    /// two-frame animation and its micro-animation, on the view's clock (seconds). View state only: it reads what a
    /// frame captured of each crawler (<see cref="EntityView"/>), never the crawler itself.
    /// </summary>
    public sealed class CrawlerAppearance
    {
        /// <summary>
        /// Minimum logical ticks a displayed state is held before switching (Unity's <c>AgentView.MinDisplayTicks</c>):
        /// at most 3 switches per 0.9 simulated seconds.
        /// </summary>
        public const int MinDisplayTicks = 3;

        private struct Shown
        {
            public AgentVisualState State;
            public long SinceTick;
            /// <summary>The last frame's tick that had this crawler.</summary>
            public long SeenTick;
        }

        private readonly Dictionary<EntityId, Shown> _shown = new Dictionary<EntityId, Shown>(64);
        private readonly Dictionary<EntityId, CrawlerFacing> _facing = new Dictionary<EntityId, CrawlerFacing>(64);
        private readonly Dictionary<EntityId, long> _facingSeen = new Dictionary<EntityId, long>(64);
        private readonly List<EntityId> _gone = new List<EntityId>(8);

        /// <summary>Less than this many world units over a tick is standing still when updating 4-way facing.</summary>
        public const float StillDistance = 0.01f;

        /// <summary>Crawlers whose shown state is kept.</summary>
        public int Remembered => _shown.Count;

        /// <summary>Forgets every crawler's displayed state and facing: a new world (entity ids repeat per seed). The scene calls it on a new epoch.</summary>
        public void Reset()
        {
            _shown.Clear();
            _facing.Clear();
            _facingSeen.Clear();
        }

        /// <summary>True when <paramref name="facing"/> faces away from the camera (NE or NW back-3/4 sprites).</summary>
        public static bool IsBack(CrawlerFacing facing) => facing == CrawlerFacing.NorthEast || facing == CrawlerFacing.NorthWest;

        /// <summary>True when <paramref name="facing"/> mirrors the right-facing sprite horizontally (SW or NW).</summary>
        public static bool FlipX(CrawlerFacing facing) => facing == CrawlerFacing.SouthWest || facing == CrawlerFacing.NorthWest;

        /// <summary>
        /// Updates every crawler's 4-way isometric facing from its screen-space motion between the previous and current
        /// frames (Epic ART Plan 3, ART-3A). Zero allocation once warm; preserves last facing when stationary.
        /// </summary>
        public void AdvanceFacing(WorldViewFrames frames, IViewProjection projection)
        {
            var now = frames?.Current;
            if (now == null || projection == null) return;
            var before = frames.Previous;
            bool sameWorld = before != null && before.Epoch == now.Epoch;
            int present = 0;
            for (int i = 0; i < now.Count; i++)
            {
                ref readonly var entity = ref now[i];
                if (!entity.IsCrawler) continue;
                present++;
                _facingSeen[entity.Id] = now.Tick;
                if (!_facing.TryGetValue(entity.Id, out var facing))
                    facing = DefaultFacing(entity.Id);

                if (sameWorld && before.TryGetIndex(entity.Id, out int j))
                {
                    var from = before[j].Position;
                    if ((entity.Position - from).SqrMagnitude > StillDistance * StillDistance)
                    {
                        var delta = projection.ToView(entity.Position) - projection.ToView(from);
                        // In View space, +X is screen right and +Y is screen up (-Y is down toward viewer).
                        bool back = delta.Y > 0.0005f;
                        bool left = delta.X < -0.0005f ? true : delta.X > 0.0005f ? false : FlipX(facing);
                        facing = back
                            ? (left ? CrawlerFacing.NorthWest : CrawlerFacing.NorthEast)
                            : (left ? CrawlerFacing.SouthWest : CrawlerFacing.SouthEast);
                    }
                }
                _facing[entity.Id] = facing;
            }
            if (_facing.Count > present)
            {
                _gone.Clear();
                foreach (var pair in _facingSeen)
                    if (pair.Value != now.Tick) _gone.Add(pair.Key);
                for (int i = 0; i < _gone.Count; i++)
                {
                    _facing.Remove(_gone[i]);
                    _facingSeen.Remove(_gone[i]);
                }
            }
        }

        /// <summary>Current 4-way facing for <paramref name="id"/>, or a deterministic front facing if not yet seen moving.</summary>
        public CrawlerFacing FacingOf(EntityId id) => _facing.TryGetValue(id, out var f) ? f : DefaultFacing(id);

        /// <summary>Deterministic initial front facing (SE or SW) so idle groups at tick 0 face naturally varied directions.</summary>
        public static CrawlerFacing DefaultFacing(EntityId id) => ((uint)id.GetHashCode() & 1u) == 0u ? CrawlerFacing.SouthEast : CrawlerFacing.SouthWest;

        /// <summary>
        /// Frame index inside an animation tag [<paramref name="fromFrame"/> .. <paramref name="fromFrame"/> + <paramref name="frameCount"/> - 1]
        /// with a deterministic per-crawler phase offset so groups walking together do not step in lockstep.
        /// </summary>
        public static int ModularFrame(int fromFrame, int frameCount, float fps, float viewSeconds, EntityId id)
        {
            if (frameCount <= 1 || fps <= 0f) return fromFrame;
            float phase = (((uint)id.GetHashCode() * 2654435761u) & 0xFFFFu) / 65536f;
            int step = (int)MathF.Floor(viewSeconds * fps + phase * frameCount);
            int mod = ((step % frameCount) + frameCount) % frameCount;
            return fromFrame + mod;
        }

        /// <summary>
        /// Moves the crawler's shown state on to <paramref name="tick"/> (the dwell), from its simulated
        /// <paramref name="state"/> and passing <paramref name="flags"/>; returns the state shown. Once per update
        /// (review A6); the same tick twice changes nothing.
        /// </summary>
        public AgentVisualState Advance(EntityId id, AgentVisualState state, CrawlerFlags flags, long tick) => Displayed(id, Desired(state, flags), tick);

        /// <summary>
        /// The crawler's look, with <paramref name="viewSeconds"/> driving the animation: the state <see cref="Advance"/>
        /// last showed, or the desired one for a crawler it hasn't seen. Changes nothing, so any number of draws agree.
        /// </summary>
        public CrawlerPose Pose(EntityId id, AgentVisualState state, CrawlerFlags flags, float viewSeconds)
        {
            state = _shown.TryGetValue(id, out var shown) ? shown.State : Desired(state, flags);
            MicroAnimation(state, viewSeconds, out float tilt, out float scaleX, out float scaleY);
            return new CrawlerPose(state, AnimationFrame(state, viewSeconds), tilt, scaleX, scaleY);
        }

        /// <summary>
        /// The state to show before the dwell: a tantrum or starvation shows as panic, sleep stays sleep (brief social
        /// looks don't sit the sleeper up), then yielding, sharing and gossiping persist over the simulation's state.
        /// </summary>
        public static AgentVisualState Desired(AgentVisualState state, CrawlerFlags flags)
        {
            if ((flags & (CrawlerFlags.Tantrum | CrawlerFlags.StarvationPanic)) != 0) return AgentVisualState.Panicking;
            if (state == AgentVisualState.Sleeping) return state;
            if ((flags & CrawlerFlags.Yielding) != 0) return AgentVisualState.Yielding;
            if ((flags & CrawlerFlags.Sharing) != 0) return AgentVisualState.Sharing;
            if ((flags & CrawlerFlags.Gossiping) != 0) return AgentVisualState.Gossiping;
            return state;
        }

        private AgentVisualState Displayed(EntityId id, AgentVisualState desired, long tick)
        {
            if (!_shown.TryGetValue(id, out var shown))
            {
                _shown[id] = new Shown { State = desired, SinceTick = tick, SeenTick = tick };
                return desired;
            }
            shown.SeenTick = tick;
            // Hold the shown state until the dwell elapses
            if (desired != shown.State && tick - shown.SinceTick >= MinDisplayTicks)
            {
                shown.State = desired;
                shown.SinceTick = tick;
            }
            _shown[id] = shown;
            return shown.State;
        }

        /// <summary>
        /// Forgets the crawlers the frame at <paramref name="tick"/> no longer has (review S1: a crawler that leaves the
        /// world, a death or a departure, would otherwise be kept for the rest of the session). Call after advancing the
        /// frame's <paramref name="present"/> crawlers; with none gone it does nothing, and it never allocates once warm.
        /// </summary>
        public void ForgetAbsent(long tick, int present)
        {
            if (_shown.Count <= present) return;
            _gone.Clear();
            foreach (var pair in _shown)
            {
                if (pair.Value.SeenTick != tick) _gone.Add(pair.Key);
            }
            for (int i = 0; i < _gone.Count; i++) _shown.Remove(_gone[i]);
        }

        /// <summary>The sprite frame (0 or 1): 8 frames a second panicking, 1.5 asleep, 4 otherwise (Unity's speeds).</summary>
        public static int AnimationFrame(AgentVisualState state, float viewSeconds)
        {
            float framesPerSecond = state == AgentVisualState.Panicking ? 8f : state == AgentVisualState.Sleeping ? 1.5f : 4f;
            return (int)(viewSeconds * framesPerSecond) & 1;
        }

        /// <summary>Unity's per-state micro-animation: tilt (degrees, counter-clockwise) and scale multipliers.</summary>
        public static void MicroAnimation(AgentVisualState state, float t, out float tiltDegrees, out float scaleX, out float scaleY)
        {
            tiltDegrees = 0f;
            scaleX = scaleY = 1f;
            switch (state)
            {
                case AgentVisualState.Walking:
                    tiltDegrees = MathF.Sin(t * 10f) * 3f; // walking bob and slight body tilt
                    break;
                case AgentVisualState.Gossiping:
                    scaleX = scaleY = 1f + MathF.Abs(MathF.Sin(t * 5f)) * 0.08f; // gentle interaction bounce
                    break;
                case AgentVisualState.Harvesting:
                    tiltDegrees = MathF.Sin(t * 7f) * 6f; // rhythmic gathering lean
                    break;
                case AgentVisualState.Panicking:
                    tiltDegrees = MathF.Sin(t * 22f) * 8f; // frantic tremor
                    scaleX = scaleY = 1f + MathF.Sin(t * 18f) * 0.1f;
                    break;
                case AgentVisualState.Thinking:
                    tiltDegrees = MathF.Sin(t * 3f) * 2f; // gentle thought float
                    break;
                case AgentVisualState.Resting:
                {
                    float breath = 1f + MathF.Sin(t * 1.5f) * 0.04f; // snoozing breath and relaxed slump
                    scaleX = breath;
                    scaleY = 2f - breath;
                    tiltDegrees = 2f;
                    break;
                }
                case AgentVisualState.Sleeping:
                    scaleY = 1f + MathF.Sin(t * 1.2f) * 0.03f; // slow breathing; width held inside the bunk
                    break;
                case AgentVisualState.Yielding:
                    tiltDegrees = MathF.Sin(t * 8f) * -5f; // cowering flinch
                    scaleX = scaleY = 1f - MathF.Abs(MathF.Sin(t * 6f)) * 0.08f;
                    break;
                case AgentVisualState.Sharing:
                    tiltDegrees = -3f; // offering: forward tilt and soft pulse
                    scaleX = scaleY = 1f + MathF.Abs(MathF.Sin(t * 6f)) * 0.08f;
                    break;
                case AgentVisualState.Rallying:
                    tiltDegrees = MathF.Sin(t * 6f) * 2f; // marching bob, upright
                    scaleX = scaleY = 1f + MathF.Abs(MathF.Sin(t * 8f)) * 0.08f;
                    break;
                case AgentVisualState.Defiant:
                    tiltDegrees = MathF.Sin(t * 14f) * 4f; // rigid stance, defiant jitter
                    scaleX = scaleY = 1f + MathF.Sin(t * 12f) * 0.05f;
                    break;
                default:
                {
                    float breath = 1f + MathF.Sin(t * 2f) * 0.03f; // idle: calm breathing
                    scaleX = breath;
                    scaleY = 2f - breath;
                    break;
                }
            }
        }
    }
}
