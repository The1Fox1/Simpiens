using System;
using System.Collections.Generic;
using Simpiens.Entities;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Art.Baked;
using Simpiens.Presentation.Art.People;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation
{
    /// <summary>How the walls in front of rooms are drawn (M3 design D7, producer P2: cutaway).</summary>
    public enum WallStyle : byte
    {
        /// <summary>A wall stands full height only where no floor lies behind it: the far walls stand, every nearer one is a stub (The Sims' cutaway).</summary>
        Cutaway = 0,
        /// <summary>Every wall full height: what is behind a wall is hidden by it.</summary>
        Full = 1,
        /// <summary>Every wall a stub.</summary>
        Low = 2,
    }

    /// <summary>
    /// What the view shows this frame, as a sorted <see cref="DrawList"/> (Epic CLIENT): the map's tiles and room names,
    /// the props (resource nodes, the hearth, bunks, the stall with its goods), the crawlers with their animation,
    /// their worn gear and what they carry (graphics V5), and the creatures (Epic 10 Part 3, K2.5). What stands in an
    /// uncharted sector is hidden by its fog and fades in with it (<see cref="FogOfWar.Visibility"/>). It reads the view's frames (<see cref="WorldViewFrames"/>,
    /// review A3), never the live simulation. The map's tiles are built once per map. What each thing looks like
    /// (sprite, size, pivot, frames) comes from the view mode's art catalogue (<see cref="Catalog"/>, graphics V2), and
    /// which art a thing has, from its visuals (<see cref="EntityVisuals"/>); where it goes and in what order, from the
    /// projection.
    /// </summary>
    public sealed class WorldScene
    {
        private DressingLayer _dressing; // the map's tiles and how they are dressed (Epic PLACES plan 4, phase L), built once per map
        private readonly ScenePen _pen;
        private uint _epoch; // the world the fog and the poses were loaded for (review A5)

        public DrawList Items { get; } = new DrawList();

        /// <summary>How the view projects the world: it gives each item its depth and layer.</summary>
        public IViewProjection Projection { get; set; } = TopDownProjection.Instance;

        /// <summary>What things look like in this view, as data: their sprites, frames, sizes and pivots. Setting it resolves the scene's art ids.</summary>
        public ArtCatalog Catalog
        {
            get => _catalog;
            set
            {
                _catalog = value ?? throw new ArgumentNullException(nameof(value));
                _sign = value.Id(ArtKeys.DecorSign);
                foreach (var row in Simpiens.Simulation.Places.FurnitureTable.All) // furniture by kind (Epic PLACES plan 1, F.5); a bunk is drawn by its bed's entity
                    if ((uint)row.Kind < (uint)_furniture.Length)
                        _furniture[(int)row.Kind] = row.Beds.Count > 0 ? ArtId.None : value.Id(ArtKeys.Furniture(row.ArtKey));
                foreach (var row in Simpiens.Simulation.Places.DecorTable.All)
                    if ((uint)row.Kind < (uint)_decor.Length)
                        _decor[(int)row.Kind] = value.Id(ArtKeys.Decor(row.ArtKey)); // decor by kind (Epic PLACES plan 4, E.2)
                foreach (var row in LandmarkTable.All)
                    if ((uint)row.Kind < (uint)_landmarks.Length)
                        _landmarks[(int)row.Kind] = value.TryId(ArtKeys.Landmark(row.ArtKey), out var lm) ? lm : ArtId.None;
                _bakedOverlays = BakedArtOverlays.Build(value);
                _ring = value.Id(ArtKeys.SelectionRing);
                _shadow = value.TryId(ArtKeys.CrawlerShadow, out var shadow) ? shadow : ArtId.None;
                _bar = value.TryId(ArtKeys.FxBar, out var bar) ? bar : ArtId.None;
                for (int r = 0; r < _badges.Length; r++)
                {
                    string badge = ArtKeys.Badge((Simpiens.Simulation.Skills.PartyRole)r);
                    _badges[r] = badge != null && value.TryId(badge, out var id) ? id : ArtId.None;
                }
                _namedBadge = value.TryId(ArtKeys.BadgeNamed, out var named) ? named : ArtId.None;
                for (int a = 0; a < _activities.Length; a++)
                {
                    string key = ArtKeys.Activity((Simpiens.Simulation.Life.Activity)a);
                    _activities[a] = key != null && value.TryId(key, out var icon) ? icon : ArtId.None;
                }
                _gate = value.TryId(ArtKeys.PropGate, out var gate) ? gate : ArtId.None;
                _gateOpen = value.TryId(ArtKeys.PropGateOpen, out var open) ? open : ArtId.None;
                _caravan = value.TryId(ArtKeys.PropCaravan, out var caravan) ? caravan : ArtId.None;
                _shotArt = value.TryId(ArtKeys.FxShot, out var shot) ? shot : ArtId.None;
                _spitArt = value.TryId(ArtKeys.FxSpit, out var spit) ? spit : ArtId.None;
                for (int i = 0; i < _hazards.Length; i++)
                {
                    string key = ArtKeys.Hazard((HazardKind)i);
                    _hazards[i] = key != null && value.TryId(key, out var art) ? art : ArtId.None;
                }
                Visuals = new EntityVisuals(value);
            }
        }

        /// <summary>Which art each entity of the frames is drawn with, in <see cref="Catalog"/>.</summary>
        public EntityVisuals Visuals { get; private set; }

        /// <summary>
        /// The bodies baked for the texture this scene is drawn with (Epic UI-Beta B2): with it, a crawler with a look is
        /// drawn as its own body; without it (tests, tools), as today's figure. The client gives it its world texture's.
        /// </summary>
        public CrawlerBodies Bodies { get; set; }

        private ArtCatalog _catalog;
        private BakedArtOverlays _bakedOverlays;
        private ArtId _sign;
        private readonly ArtId[] _furniture = new ArtId[MaxEnumValue(typeof(Simpiens.Simulation.Places.FurnitureKind)) + 1]; // by FurnitureKind
        private readonly ArtId[] _decor = new ArtId[MaxEnumValue(typeof(Simpiens.Simulation.Places.DecorKind)) + 1]; // by DecorKind
        private readonly ArtId[] _landmarks = new ArtId[MaxEnumValue(typeof(LandmarkKind)) + 1]; // by LandmarkKind
        private ArtId _ring, _shadow, _caravan, _bar, _gate, _gateOpen;
        private readonly ArtId[] _badges = new ArtId[MaxEnumValue(typeof(Simpiens.Simulation.Skills.PartyRole)) + 1]; // by PartyRole (Epic 11, S5.8; Scout in Epic 12, D2.3)
        private ArtId _namedBadge; // a named creature's mark (Epic 11, S7.7)
        private readonly ArtId[] _activities = new ArtId[Simpiens.Simulation.Life.ActivityTable.Capacity]; // what a crawler is doing with its free time, by Activity (Epic LIFE-1 plan 3, V.4)
        private readonly ArtId[] _hazards = new ArtId[MaxEnumValue(typeof(HazardKind)) + 1]; // by HazardKind

        private static int MaxEnumValue(Type enumType)
        {
            int max = 0;
            foreach (var v in Enum.GetValues(enumType))
            {
                int n = Convert.ToInt32(v);
                if (n > max) max = n;
            }
            return max;
        }

        /// <summary>Where and when the hazards' animations play (Epic 10 Part 2, the stretch, D69).</summary>
        public HazardEffects Hazards { get; } = new HazardEffects();

        public WorldScene()
        {
            _pen = new ScenePen(Items);
            Catalog = TopDownArtTable.Catalog;
        }

        /// <summary>How walls in front of rooms are drawn; only a catalogue with a stub (isometric) shows a difference.</summary>
        public WallStyle WallStyle { get; set; } = WallStyle.Cutaway;

        /// <summary>The projection and the art catalogue together (<see cref="ViewMode"/>).</summary>
        public ViewMode Mode
        {
            set
            {
                Projection = value.Projection;
                Catalog = value.Catalog;
            }
        }

        /// <summary>True when the presented frame needs 2D multiplicative night lighting (dusk, night, or dawn).</summary>
        public bool HasNightLighting { get; private set; }

        /// <summary>The 2D lightmap ambient colour for the presented frame.</summary>
        public Rgba32 NightAmbient { get; private set; } = NightTint.DayAmbient;

        /// <summary>The map's text this frame: room names, "UNCHARTED", the selected crawler's name (laid out on screen by <see cref="MapLabelLayout"/>).</summary>
        public List<WorldLabel> Labels { get; } = new List<WorldLabel>(16);

        /// <summary>The tiles of the map last built, or null before the first build.</summary>
        public MapTileLayer Tiles => _dressing?.Tiles;

        /// <summary>How the map last built is dressed (Epic PLACES plan 4, phase L), or null before the first build.</summary>
        public DressingLayer Dressing => _dressing;

        /// <summary>
        /// A review switch (Epic PLACES plan 4, L.0): every ground dressed, its row live or still under review, for a look at the whole floor
        /// before each ground is tuned. Off in the game; a capture turns it on. Changing it dresses the map afresh.
        /// </summary>
        public bool DressEveryGround
        {
            get => _dressEveryGround;
            set
            {
                if (value == _dressEveryGround) return;
                _dressEveryGround = value;
                _dressing = null;
            }
        }

        private bool _dressEveryGround;

        /// <summary>Each crawler's displayed state across frames.</summary>
        public CrawlerAppearance Appearance { get; } = new CrawlerAppearance();

        /// <summary>Each creature's facing and stride across frames (Epic 10 Part 3, K2.5).</summary>
        public CreatureAppearance Creatures { get; } = new CreatureAppearance();

        /// <summary>The fog over uncharted sectors, and its fades.</summary>
        public FogOfWar Fog { get; } = new FogOfWar();

        /// <summary>Transient world-space combat, mining, crafting, and economy juice (Epic ATMOSPHERE, ATM-2).</summary>
        public WorldEffects Effects { get; } = new WorldEffects();

        /// <summary>
        /// Ingests a single completed simulation tick immediately upon capture (via <see cref="WorldViewFrames.Captured"/>)
        /// so multi-tick render frames at high speed (5x/10x) never drop intermediate shots, combat blows, or chronicle popups.
        /// </summary>
        public void ObserveTick(MapDefinition map, WorldViewFrames frames, float viewSeconds)
        {
            var frame = frames?.Current;
            uint epoch = frames != null ? frames.Epoch : 0;
            bool newEpoch = epoch == 0 || epoch != _epoch;
            if (newEpoch)
            {
                ResetForEpoch(map, frame, epoch);
            }
            if (frame == null) return;
            UpdateHitFlashes(frame, viewSeconds, newEpoch);
            AdvanceShots(frame, viewSeconds);
            Effects.Advance(frame, frames, Projection, viewSeconds);
        }

        private readonly Dictionary<EntityId, float> _hitFlashStart = new Dictionary<EntityId, float>(16);
        private readonly List<EntityId> _hitFlashGone = new List<EntityId>(4);
        private long _hitFlashTick = long.MinValue;

        private void UpdateHitFlashes(WorldViewFrame frame, float viewSeconds, bool seedEpoch)
        {
            if (frame == null || (!seedEpoch && frame.Tick == _hitFlashTick)) return;
            _hitFlashTick = frame.Tick;
            int hurtSeen = 0;
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                if (!entity.IsCrawler) continue;
                if ((entity.Flags & CrawlerFlags.Hurt) != 0)
                {
                    hurtSeen++;
                    if (!_hitFlashStart.ContainsKey(entity.Id))
                        _hitFlashStart[entity.Id] = seedEpoch ? 0f : viewSeconds;
                }
                else if (_hitFlashStart.Count > 0)
                {
                    _hitFlashStart.Remove(entity.Id);
                }
            }
            if (_hitFlashStart.Count > hurtSeen)
            {
                _hitFlashGone.Clear();
                foreach (var pair in _hitFlashStart)
                    if (!frame.TryGetIndex(pair.Key, out _)) _hitFlashGone.Add(pair.Key);
                for (int i = 0; i < _hitFlashGone.Count; i++) _hitFlashStart.Remove(_hitFlashGone[i]);
            }
        }

        private void ResetForEpoch(MapDefinition map, WorldViewFrame frame, uint epoch)
        {
            Fog.Load(map, frame);
            Appearance.Reset();
            Creatures.Reset();
            Effects.Reset();
            _hitFlashStart.Clear();
            _hitFlashTick = long.MinValue;
            _trails.Clear();
            _shotsTick = long.MinValue;
            _shotsEpoch = 0;
            Items.Clear();
            _epoch = epoch;
        }

        /// <summary>
        /// The view's state step, once per update (review A6): a new world reloads the fog and forgets the crawlers'
        /// poses; a newly charted sector starts its fade, a finished one is removed; each crawler's shown state moves on
        /// to the frame's tick. <paramref name="viewSeconds"/> drives the fades: real time in the game, the tick's time in tests.
        /// </summary>
        public void Advance(MapDefinition map, WorldViewFrames frames, float viewSeconds)
        {
            var frame = frames?.Current;
            // A new world (a respawn, a switch or a load: frames.Epoch): the fog and the crawlers' poses start afresh.
            // Without frames there is no world to key on, so the fog is loaded for the map every step.
            uint epoch = frames != null ? frames.Epoch : 0;
            bool newEpoch = epoch == 0 || epoch != _epoch;
            if (newEpoch)
            {
                ResetForEpoch(map, frame, epoch);
            }
            UpdateHitFlashes(frame, viewSeconds, newEpoch);
            AdvanceShots(frame, viewSeconds);
            Fog.Update(frame, viewSeconds);
            if (frame == null) return;
            if (!(Projection is IsometricProjection && ModularCrawlerArt.IsReady))
                Bodies?.Update(frame); // top-down dynamic bodies only; modular isometric uses baked layers
            int crawlers = 0;
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                if (!entity.IsCrawler) continue;
                Appearance.Advance(entity.Id, entity.VisualState, entity.Flags, frame.Tick); // its dwell runs under the fog too
                crawlers++;
            }
            Appearance.ForgetAbsent(frame.Tick, crawlers);
            Appearance.AdvanceFacing(frames, Projection);
            Creatures.Advance(frames, Projection, viewSeconds);
            Effects.Advance(frame, frames, Projection, viewSeconds);
        }

        /// <summary>
        /// Fills <see cref="Items"/> and <see cref="Labels"/> for <paramref name="map"/> and what <paramref name="frames"/>
        /// captured of the world (its entities and which sectors are charted), from the state <see cref="Advance"/> left.
        /// Changes no view state, so a draw, a capture or a second view at any size give the same picture (review A6).
        /// <paramref name="viewSeconds"/> drives the animations and fades. With <paramref name="cullTo"/>, what can't land in
        /// that view's viewport is dropped before sorting (<see cref="DrawList.Cull"/>).
        /// </summary>
        public void Present(MapDefinition map, WorldViewFrames frames, float viewSeconds, WorldSelection selection = null, in View cullTo = default, EntityId hovered = default)
        {
            Items.Clear();
            Labels.Clear();
            HasNightLighting = false;
            NightAmbient = NightTint.DayAmbient;
            var frame = frames?.Current;
            long lightTick = LightingTickOverride ?? frame?.Tick ?? 0;
            _pen.Begin(Projection);
            if (map != null)
            {
                if (_dressing == null || !ReferenceEquals(_dressing.Map, map)) _dressing = DressingLayer.Build(MapTileLayer.Build(map), _dressEveryGround); // derived from the map alone
                _dressing.Resolve(_catalog);
                AddTiles(_dressing);
                AddRoomNames(map);
                Fog.Draw(Items, viewSeconds, Projection);
                AddUnchartedLabels(map, viewSeconds);
                AddHazardNotes(map);
                AddHazardEffects(map, viewSeconds);
                AddBuildings(map, viewSeconds);
                AddFurniture(map, viewSeconds);
                AddDecor(map, frame, viewSeconds);
                _dressing.Draw(_pen, Fog, viewSeconds, lightTick, _bakedOverlays, frame); // the layers laid over the floor (phase L + L8.4 fauna)
            }

            if (frame != null)
            {
                for (int i = 0; i < frame.Count; i++)
                {
                    ref readonly var entity = ref frame[i];
                    if (entity.IsCrawler) AddCrawler(entity, frames.DrawnPosition(i), viewSeconds);
                    else if (entity.IsCreature) AddCreature(entity, frames.DrawnPosition(i), viewSeconds, frames, selection);
                    else AddProp(entity, viewSeconds);
                }
                for (int i = 0; i < frame.StallCount; i++) AddStall(frame.Stall(i), viewSeconds);
                for (int i = 0; i < frame.StationCount; i++) AddStation(frame.Station(i), viewSeconds);
                if (map != null) AddGates(map, frame.GateBreached, viewSeconds);
                AddCaravan(frame.Caravan, frames.DrawnCaravanPosition(), viewSeconds);
            }
            AddShots(viewSeconds);
            Effects.Present(Labels, Fog, _pen, Projection, viewSeconds);

            if (selection != null) AddSelection(selection, frames, viewSeconds);
            if (hovered != default) AddHover(map, frames, selection, hovered, viewSeconds);
            if (map != null && frame != null)
            {
                AddNight(map, lightTick); // the night over it all (Epic PLACES plan 4, N.1)
                if (HasNightLighting)
                {
                    AddLights(map, frame, lightTick, viewSeconds); // and its lights (N.2)
                    AddEmissives(map, frame, frames, lightTick, viewSeconds); // flame cores, lit coals, crystals, boss eyes (ATM-1)
                }
            }

            if (cullTo.Projection != null) Items.Cull(cullTo);
            Items.Sort();
        }

        /// <summary>A one-off picture (tests, tools): <see cref="Advance"/>, then <see cref="Present"/>.</summary>
        public void Build(MapDefinition map, WorldViewFrames frames, float viewSeconds, WorldSelection selection = null)
        {
            Advance(map, frames, viewSeconds);
            Present(map, frames, viewSeconds, selection);
        }

        /// <summary>A gold ring under the selected crawler, its name above it, and fog-safe bond arcs to close peers.</summary>
        private void AddSelection(WorldSelection selection, WorldViewFrames frames, float viewSeconds)
        {
            if (!selection.TryGetSelectedPosition(out var at)) return; // a crawler or a creature (K2.5)
            float shown = Fog.Visibility(at, viewSeconds);
            if (shown <= 0f) return;
            Add(DrawRole.Selection, 0f, _catalog.Piece(_ring, viewSeconds), at, Shown(White, shown));
            float nameHeight = _catalog.NameHeight;
            if (selection.SelectedCreature != default && frames?.Current != null && frames.Current.TryGetIndex(selection.SelectedCreature, out int idx))
                nameHeight = CreatureNameHeight(frames.Current[idx].Creature);
            Labels.Add(new WorldLabel(selection.SelectedName(), at + _catalog.NameOffset, LabelKind.Name, Shown(NameColor, shown), nameHeight));
            AddBondArcs(selection.SelectedCrawler, at, shown, frames, viewSeconds);
        }

        private float CreatureNameHeight(Simpiens.Simulation.Creatures.CreatureKind kind)
        {
            if (!(Projection is IsometricProjection iso)) return _catalog.NameHeight;
            var art = Visuals.Creature(kind);
            if (art.IsNone) return _catalog.NameHeight;
            var piece = _catalog.Piece(art, 0f);
            var def = Simpiens.Simulation.Creatures.CreatureCatalog.Get(kind);
            float height = (piece.Height * piece.PivotY + 6f) / iso.HeightPixelsPerUnit;
            if (def != null && def.IsBoss) height += 0.35f;
            return MathF.Max(_catalog.NameHeight, height);
        }

        private static readonly Rgba32 BondPartnerColor = new Rgba32(238, 138, 160, 215);
        private static readonly Rgba32 BondRivalColor = new Rgba32(204, 82, 82, 185);
        private static readonly Rgba32 BondFriendColor = new Rgba32(92, 194, 182, 185);

        /// <summary>
        /// Draws subtle curved bead arcs from the selected crawler to visible charted Partner, Courting, CloseFriend,
        /// and Rival peers (Epic LIFE-2, L6.5, Q10). Draws nothing unselected; zero steady-frame allocations.
        /// </summary>
        private void AddBondArcs(EntityId selected, Vec2 at, float shown, WorldViewFrames frames, float viewSeconds)
        {
            var frame = frames?.Current;
            if (selected == default || _bar.IsNone || frame == null || frame.BondCount == 0) return;
            var piece = _catalog.Piece(_bar, 0f);
            float baseDepth = Projection.Depth(at);

            for (int i = 0; i < frame.BondCount; i++)
            {
                ref readonly var link = ref frame.Bond(i);
                EntityId peerId;
                if (link.From == selected) peerId = link.To;
                else if (link.To == selected) peerId = link.From;
                else continue;

                if (!frames.TryGetDrawnPosition(peerId, out var peerPos)) continue;
                float peerShown = Fog.Visibility(peerPos, viewSeconds);
                if (peerShown <= 0f) continue;

                Rgba32 colour = Simpiens.Simulation.Social.BondStageTable.IsPartnerOrCourting(link.Stage)
                    ? BondPartnerColor
                    : Simpiens.Simulation.Social.BondStageTable.IsHostile(link.Stage)
                        ? BondRivalColor
                        : BondFriendColor;
                var tinted = Shown(colour, SimMath.Min(shown, peerShown));

                float beadSize = 3f * (Projection.ArtPixelsPerUnit / 16f);
                for (int k = 0; k < 9; k++)
                {
                    float t = (k + 1) / 10f;
                    float x = at.X + (peerPos.X - at.X) * t;
                    float y = at.Y + (peerPos.Y - at.Y) * t;
                    float z = 0.25f + 0.55f * 4f * t * (1f - t);
                    ref var item = ref _pen.AddSprite(DrawRole.Selection, baseDepth + 0.001f, piece.Sprite, x, y, beadSize, beadSize, tinted, DrawSheet.World);
                    item.Z = z;
                    item.SnapToPixel = false;
                }
            }
        }

        /// <summary><paramref name="colour"/> with its alpha scaled by how much shows through the fog.</summary>
        private static Rgba32 Shown(Rgba32 colour, float shown)
            => shown >= 1f ? colour : new Rgba32(colour.R, colour.G, colour.B, (byte)(colour.A * shown));

        private static readonly Rgba32 NameColor = Rgba32.From(new Rgba(1f, 0.92f, 0.55f));
        private static readonly Rgba32 HoverRingColor = new Rgba32(255, 240, 200, 165);

        /// <summary>Soft highlight ring beneath whatever interactive world element is under the cursor (zero alloc).</summary>
        private void AddHover(MapDefinition map, WorldViewFrames frames, WorldSelection selection, EntityId hovered, float viewSeconds)
        {
            if (hovered == default || _ring.IsNone) return;
            if (selection != null && selection.Selected == hovered) return;
            var frame = frames?.Current;
            Vec2 at = default;
            bool found = false;
            if (frames != null && frames.TryGetDrawnPosition(hovered, out at))
            {
                found = true;
            }
            else if (frame != null)
            {
                for (int i = 0; i < frame.StallCount && !found; i++)
                {
                    if (frame.Stall(i).StallEntityId == hovered) { at = frame.Stall(i).Position; found = true; }
                }
                if (!found && StationPick.TryIndex(hovered, frame, out int station))
                {
                    at = frame.Station(station).Position;
                    found = true;
                }
                if (!found && map != null && BuildingPick.TryIndex(hovered, map, out int building))
                {
                    at = map.Buildings[building].Sign;
                    found = true;
                }
                if (!found && CaravanPick.IsCaravan(hovered) && frame.Caravan.IsOnTheMap)
                {
                    at = frames.DrawnCaravanPosition();
                    found = true;
                }
                if (!found && map != null && GatePick.TryIndex(hovered, map, out int gatePoi))
                {
                    at = map.Pois[gatePoi].Position;
                    found = true;
                }
            }
            if (!found) return;
            float shown = Fog.Visibility(at, viewSeconds);
            if (shown <= 0f) return;
            Add(DrawRole.Selection, 0f, _catalog.Piece(_ring, viewSeconds), at, Shown(HoverRingColor, shown));
        }

        /// <summary>The fallen lie on their side (K5.8a): a quarter turn.</summary>
        public const float LyingDegrees = 90f;

        private void AddCrawler(in EntityView entity, Vec2 position, float viewSeconds)
        {
            var pose = Appearance.Pose(entity.Id, entity.VisualState, entity.Flags, viewSeconds);
            float shown = Fog.Visibility(position, viewSeconds);
            if (shown <= 0f) return;
            // The fallen (Epic 10 Part 3, K5.8a): collapsed, it lies on its side where it fell; carried, it lies across its
            // rescuer's back, raised and with no shadow of its own
            bool ridden = (entity.Flags & CrawlerFlags.Carried) != 0;
            bool lying = ridden || (entity.Flags & CrawlerFlags.Collapsed) != 0;
            bool crispIso = Projection is IsometricProjection;
            float depth = Projection.Depth(position);
            int pick = Items.Pickable(entity.Id);
            var drawnAt = ridden ? position + _catalog.RideOffset : position;

            // Hurt (S3, D71): its red coat, the same sprite as a silhouette right over it; fresh hits always flash at peak for 250ms, then sync to the 2 Hz blink
            float coat = 0f;
            if ((entity.Flags & CrawlerFlags.Hurt) != 0)
            {
                float strength = HurtCoat.Strength(viewSeconds);
                if (_hitFlashStart.TryGetValue(entity.Id, out float start) && start > 0f)
                {
                    float local = viewSeconds - start;
                    if (local >= 0f && local < 0.25f)
                        strength = MathF.Max(strength, HurtCoat.Strength(local));
                }
                coat = strength * shown;
            }

            if (crispIso && ModularCrawlerArt.IsReady)
            {
                // Epic ART Plan 3 (ART-3B): live 4-way 32x48 Tactics Ogre modular paper-doll stack (0 allocs, pixel-snapped, native prone collapsed pose)
                ModularCrawlerArt.Resolve(entity, pose.State, Appearance.FacingOf(entity.Id), viewSeconds, out var mod);
                float z = ridden ? _catalog.RideHeight : 0f;
                if (mod.ShadowSprite >= 0)
                {
                    ref var shad = ref _pen.AddSprite(DrawRole.Shadow, 0f, mod.ShadowSprite, position.X, position.Y, mod.Width, mod.Height, Shown(White, shown), DrawSheet.World);
                    shad.PivotX = mod.PivotX;
                    shad.PivotY = mod.PivotY;
                    shad.FlipX = mod.FlipX;
                    shad.SnapToPixel = true;
                }

                var coatColour = coat > 0f
                    ? new Rgba32(HurtCoat.Colour.R, HurtCoat.Colour.G, HurtCoat.Colour.B, (byte)(HurtCoat.Colour.A * coat))
                    : default;

                void EmitNormal(int spriteIndex, Rgba32 layerTint)
                {
                    if (spriteIndex < 0) return;
                    ref var layer = ref _pen.AddSprite(DrawRole.Crawler, depth, spriteIndex, drawnAt.X, drawnAt.Y, mod.Width, mod.Height, Shown(layerTint, shown), DrawSheet.World);
                    layer.PivotX = mod.PivotX;
                    layer.PivotY = mod.PivotY;
                    layer.FlipX = mod.FlipX;
                    layer.SnapToPixel = true;
                    layer.Pick = pick;
                    layer.Z = z;
                }

                void EmitSilhouette(int spriteIndex)
                {
                    if (spriteIndex < 0) return;
                    ref var sil = ref _pen.AddSprite(DrawRole.Crawler, depth, spriteIndex, drawnAt.X, drawnAt.Y, mod.Width, mod.Height, coatColour, DrawSheet.World);
                    sil.PivotX = mod.PivotX;
                    sil.PivotY = mod.PivotY;
                    sil.FlipX = mod.FlipX;
                    sil.SnapToPixel = true;
                    sil.Silhouette = true;
                    sil.Pick = pick;
                    sil.Z = z;
                }

                // Emit all normal layers contiguously, then all HurtCoat silhouettes in one batch (2 flushes instead of 14-16)
                EmitNormal(mod.BodySprite, mod.SkinTint);
                EmitNormal(mod.FaceSprite, White);
                EmitNormal(mod.TrousersSprite, mod.TrousersTint);
                EmitNormal(mod.TunicSprite, mod.TunicTint);
                EmitNormal(mod.ArmourSprite, mod.ArmourTint);
                EmitNormal(mod.TabardSprite, White);
                EmitNormal(mod.BeardSprite, mod.HairTint);
                EmitNormal(mod.HairSprite, mod.HairTint);
                EmitNormal(mod.HelmSprite, mod.HelmTint);
                EmitNormal(mod.HandSprite, mod.HandTint);

                if (coat > 0f)
                {
                    EmitSilhouette(mod.BodySprite);
                    EmitSilhouette(mod.TrousersSprite);
                    EmitSilhouette(mod.TunicSprite);
                    EmitSilhouette(mod.ArmourSprite);
                    EmitSilhouette(mod.TabardSprite);
                    EmitSilhouette(mod.BeardSprite);
                    EmitSilhouette(mod.HairSprite);
                    EmitSilhouette(mod.HelmSprite);
                }
            }
            else
            {
                // Top-down view (unchanged): 16x16 BodyKit / procedural figure
                float tilt = lying ? LyingDegrees : pose.TiltDegrees;
                float scaleX = pose.ScaleX;
                float scaleY = pose.ScaleY;
                if (!_shadow.IsNone && !ridden) Add(DrawRole.Shadow, 0f, _catalog.Piece(_shadow, viewSeconds), position, Shown(White, shown));
                var art = _catalog.Piece(Visuals.Crawler(pose.State, entity.Worn.Topmost), pose.Frame, scaleX, scaleY);
                if (Bodies != null && Bodies.TryCell(entity, pose.State, pose.Frame, out int body)) art = art.WithSprite(body, DrawSheet.Bodies);
                ref var figure = ref Add(DrawRole.Crawler, depth, art, drawnAt, Shown(White, shown), tilt * DegreesToRadians);
                figure.Pick = pick;
                if (ridden) figure.Z = _catalog.RideHeight;
                if (coat > 0f)
                {
                    var colour = HurtCoat.Colour;
                    ref var silhouette = ref Add(DrawRole.Crawler, depth, art, drawnAt, new Rgba32(colour.R, colour.G, colour.B, (byte)(colour.A * coat)), tilt * DegreesToRadians);
                    silhouette.Silhouette = true;
                    silhouette.Pick = pick;
                    if (ridden) silhouette.Z = _catalog.RideHeight;
                }
            }
            // A guild member's role badge (Epic 11, S5.8, D24), where the catalogue hangs it; not on the fallen
            int role = (int)entity.Role;
            if (role > 0 && role < _badges.Length && !_badges[role].IsNone && !lying)
            {
                ref var badge = ref Add(DrawRole.Crawler, depth, _catalog.Piece(_badges[role], viewSeconds), position + _catalog.BadgeOffset, Shown(White, shown));
                badge.Z = _catalog.BadgeHeight;
                badge.Pick = pick;
            }
            // What it is doing with its free time (Epic LIFE-1 plan 3, V.4, D38): its icon, where the catalogue hangs it
            int activity = (int)entity.Activity;
            if (activity > 0 && activity < _activities.Length && !_activities[activity].IsNone && !lying)
            {
                ref var thought = ref Add(DrawRole.Crawler, depth, _catalog.Piece(_activities[activity], viewSeconds), position + _catalog.ThoughtOffset, Shown(White, shown));
                thought.Z = _catalog.ThoughtHeight;
                thought.Pick = pick;
            }
            if (entity.Carried != ItemType.None)
            {
                // What it carries hangs over it, drawn after it at its depth; a click on it picks the carrier
                var carried = _catalog.Piece(_catalog.Picture(ItemCatalog.Get(entity.Carried)?.ArtKey, ItemPicture.Carried), viewSeconds);
                ref var bundle = ref Add(DrawRole.Crawler, depth, carried, position + _catalog.CarryOffset, Shown(White, shown));
                bundle.Z = _catalog.CarryHeight;
                bundle.Pick = pick;
            }
            if (!ridden && entity.CrawlerHealth > 0f && entity.CrawlerHealth < 0.995f)
                AddHealthPip(entity.CrawlerHealth, drawnAt, shown, viewSeconds);
        }

        /// <summary>
        /// A creature (Epic 10 Part 3, K2.5), as its kind, where it is drawn between ticks, standing among the crawlers by
        /// depth on the shadow they stand on: scuttling through its frames while it moves, its first frame while it stands,
        /// mirrored when it last went left on screen (<see cref="CreatureAppearance"/>). The fog hides it in an uncharted
        /// sector, as it hides a crawler (D1 = C). Striking, it lunges at its quarry, facing it (<see cref="LungeDistance"/>,
        /// the strike pose); its shadow stays where it stands. A click on it selects it, and the inspector shows it.
        /// </summary>
        private void ResolveCreaturePose(
            in EntityView entity,
            Vec2 position,
            float viewSeconds,
            WorldViewFrames frames,
            long tick,
            out Vec2 drawnAt,
            out bool facesLeft,
            out bool dormant,
            out float animSeconds,
            out Simpiens.Simulation.Creatures.CreatureDefinition kind)
        {
            facesLeft = Creatures.FacesLeft(entity.Id);
            drawnAt = position;
            float lunge = Creatures.Lunge(entity.Id, viewSeconds);
            if (lunge > 0f && frames != null && frames.TryGetDrawnPosition(entity.CreatureTarget, out var quarry))
            {
                var toward = quarry - position;
                float distance = toward.Magnitude;
                if (distance > 1e-4f)
                {
                    drawnAt = position + toward * (LungeDistance * lunge / distance);
                    float across = Projection.ToView(quarry).X - Projection.ToView(position).X;
                    if (across != 0f) facesLeft = across < 0f;
                }
            }
            kind = Simpiens.Simulation.Creatures.CreatureCatalog.Get(entity.Creature);
            dormant = entity.CreatureMode == Simpiens.Simulation.Creatures.CreatureMode.Rest
                && kind != null
                && frames?.Current != null
                && Simpiens.Simulation.Creatures.CreatureCycleRules.IsOffCycle(kind.Cycle, DayClock.HourOfDay(tick));
            animSeconds = !dormant && Creatures.Moving(entity.Id) ? viewSeconds : 0f;
        }

        private void AddCreature(in EntityView entity, Vec2 position, float viewSeconds, WorldViewFrames frames, WorldSelection selection)
        {
            var art = Visuals.Creature(entity.Creature);
            if (art.IsNone) return;
            float shown = Fog.Visibility(position, viewSeconds);
            if (shown <= 0f) return;
            var tint = Shown(White, shown);
            long tick = frames?.Current?.Tick ?? 0;
            ResolveCreaturePose(entity, position, viewSeconds, frames, tick, out var drawnAt, out bool facesLeft, out bool dormant, out float animSeconds, out var kind);
            var bodyTint = dormant ? Shown(new Rgba32(210, 210, 224, 255), shown) : tint;
            int pick = Items.Pickable(entity.Id);
            if (!TryAddBaked(DrawRole.Crawler, Projection.Depth(position), art, drawnAt, bodyTint, active: !dormant, animSeconds, pick: pick, flipX: facesLeft, drawShadow: true, shadowAt: position, shadowTint: tint))
            {
                if (!_shadow.IsNone) Add(DrawRole.Shadow, 0f, _catalog.Piece(_shadow, viewSeconds), position, tint);
                ref var item = ref Add(DrawRole.Crawler, Projection.Depth(position), _catalog.Piece(art, animSeconds), drawnAt, bodyTint);
                item.FlipX = facesLeft;
                item.Pick = pick; // a click selects it, and the inspector shows it
            }
            if (kind != null && kind.IsBoss) AddBossBar(kind, art, entity.CreatureHealth, position, shown, viewSeconds);
            else if (entity.CreatureHealth > 0f && entity.CreatureHealth < 0.995f) AddHealthPip(entity.CreatureHealth, drawnAt, shown, viewSeconds);
            if (entity.CreatureRank > 0) AddNamed(entity, position, shown, viewSeconds, selection);
        }

        /// <summary>
        /// A named creature (Epic 11, S7.7, D37): its mark where a role badge hangs, and its name over it in amber, as a crawler's
        /// over the selection; the selection names it itself when it is the one selected. Faded with the fog, as it is.
        /// </summary>
        private void AddNamed(in EntityView entity, Vec2 position, float shown, float viewSeconds, WorldSelection selection)
        {
            if (!_namedBadge.IsNone)
            {
                ref var mark = ref Add(DrawRole.Crawler, Projection.Depth(position), _catalog.Piece(_namedBadge, viewSeconds), position + _catalog.BadgeOffset, Shown(White, shown));
                mark.Z = _catalog.BadgeHeight;
                mark.Pick = Items.Pickable(entity.Id);
            }
            if (selection == null || selection.SelectedCreature == entity.Id) return;
            string name = selection.NameOf(entity.Id);
            if (name.Length > 0) Labels.Add(new WorldLabel(name, position + _catalog.NameOffset, LabelKind.Name, Shown(NamedColor, shown), CreatureNameHeight(entity.Creature)));
        }

        /// <summary>A named creature's name (Epic 11, S7.7, D37): the interface's amber.</summary>
        private static readonly Rgba32 NamedColor = new Rgba32(232, 160, 64, 255);

        /// <summary>
        /// The descent gate (Epic 10 Part 3, K10.5c, Q13), a prop at each of the map's gates: sealed, or once the world's flag
        /// says so, breached on stairs going down into the dark. Faded with the fog, as any prop is.
        /// </summary>
        private void AddGates(MapDefinition map, bool breached, float viewSeconds)
        {
            var pois = map.Pois;
            for (int i = 0; i < pois.Count; i++)
            {
                if (pois[i].Kind != PoiKind.DescentGate) continue;
                var art = breached ? _gateOpen : _gate;
                if (art.IsNone) continue;
                float shown = Fog.Visibility(pois[i].Position, viewSeconds);
                if (shown <= 0f) continue;
                var gateTint = Shown(White, shown);
                int pick = Items.Pickable(GatePick.Of(i));
                if (!TryAddBaked(DrawRole.Prop, Projection.Depth(pois[i].Position), art, pois[i].Position, gateTint, active: true, viewSeconds, pick: pick))
                    Add(DrawRole.Prop, Projection.Depth(pois[i].Position), _catalog.Piece(art, viewSeconds), pois[i].Position, gateTint).Pick = pick;
            }
        }

        /// <summary>A building's name over its sign: parchment, warmer than a room's name.</summary>
        public static readonly Rgba BuildingNameColor = new Rgba(0.95f, 0.86f, 0.66f, 1f);

        /// <summary>
        /// Each standing building's sign beside its main door, and its name over the sign (Epic PLACES plan 1, B.4, D10): a lot has
        /// neither, and a building whose zone already bears its name (the bunkhouse filling its room) isn't named twice. Faded
        /// with the fog, as any prop is; its name hidden while its zone is uncharted.
        /// </summary>
        private void AddBuildings(MapDefinition map, float viewSeconds)
        {
            var buildings = map.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                var building = buildings[i];
                if (building.IsLot) continue;
                float shown = Fog.Visibility(building.Sign, viewSeconds);
                if (shown <= 0f) continue;
                var signTint = Shown(White, shown);
                int signPick = Items.Pickable(BuildingPick.Of(i));
                if (!TryAddBaked(DrawRole.Prop, Projection.Depth(building.Sign), _sign, building.Sign, signTint, active: true, viewSeconds, pick: signPick))
                    Add(DrawRole.Prop, Projection.Depth(building.Sign), _catalog.Piece(_sign, viewSeconds), building.Sign, signTint).Pick = signPick;
                string title = building.Row.Title;
                if (Fog.Covers(building.SectorId) || ZoneBears(map, building.SectorId, title)) continue;
                Labels.Add(new WorldLabel(title, building.Sign + _catalog.NameOffset, LabelKind.Building, Shown(Rgba32.From(BuildingNameColor), shown), _catalog.NameHeight, building.SectorId));
            }
        }

        /// <summary>
        /// The map's furniture (Epic PLACES plan 1, F.5): a piece that stands in the way (a table) stands as a prop, sorted by depth;
        /// a seat lies with the floor marks, under whoever sits on it. A piece with beds is drawn by its bed's bunk. Faded with the fog.
        /// </summary>
        private void AddFurniture(MapDefinition map, float viewSeconds)
        {
            var furniture = map.Furniture;
            for (int i = 0; i < furniture.Count; i++)
            {
                var piece = furniture[i];
                var art = (uint)piece.Kind < (uint)_furniture.Length ? _furniture[(int)piece.Kind] : ArtId.None;
                if (art.IsNone) continue;
                float shown = Fog.Visibility(piece.Position, viewSeconds);
                if (shown <= 0f) continue;
                bool stands = piece.Row.Blocks;
                var fRole = stands ? DrawRole.Prop : DrawRole.FloorMark;
                float fDepth = stands ? Projection.Depth(piece.Position) : 0f;
                var fTint = Shown(White, shown);
                if (!TryAddBaked(fRole, fDepth, art, piece.Position, fTint, active: true, viewSeconds, drawShadow: stands))
                    Add(fRole, fDepth, _catalog.Piece(art, viewSeconds), piece.Position, fTint);
            }
        }

        /// <summary>
        /// The decor in its slots (Epic PLACES plan 4, E.2; what the frame saw in place since E.5): a piece that stands (a lantern, a banner on its wall) stands as a prop, sorted
        /// by depth; a rug lies on the floor at its footprint with the floor marks, under whoever walks over it. Faded with the fog.
        /// </summary>
        private void AddDecor(MapDefinition map, WorldViewFrame frame, float viewSeconds)
        {
            var slots = map.DecorSlots;
            bool captured = frame != null && frame.KnowsDecor;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var piece = captured ? frame.DecorIn(i) : slot.Piece; // what the frame saw in place, else the map's first piece (E.5)
                var row = Simpiens.Simulation.Places.DecorTable.Get(piece);
                if (row == null || (uint)piece >= (uint)_decor.Length) continue;
                var art = _decor[(int)piece];
                if (art.IsNone) continue;
                float shown = Fog.Visibility(slot.Position, viewSeconds);
                if (shown <= 0f) continue;
                if (!row.LiesFlat)
                {
                    var dTint = Shown(White, shown);
                    if (!TryAddBaked(DrawRole.Prop, Projection.Depth(slot.Position), art, slot.Position, dTint, active: true, viewSeconds))
                        Add(DrawRole.Prop, Projection.Depth(slot.Position), _catalog.Piece(art, viewSeconds), slot.Position, dTint);
                    continue;
                }
                // A rug lies on the floor at its footprint: native 2:1 pixel-snapped sprite in isometric (ART-1, zero affine shear), floor-transformed in top-down
                var footprint = slot.FootprintOf(piece);
                ref var item = ref Add(DrawRole.FloorMark, 0f, _catalog.Piece(art, viewSeconds), footprint.Center, Shown(White, shown));
                if (Projection is IsometricProjection)
                {
                    item.PivotX = 0.5f;
                    item.PivotY = 0.5f;
                    item.SnapToPixel = true;
                }
                else
                {
                    item.OnFloor = true;
                    item.Width = footprint.Width;
                    item.Height = footprint.Height;
                    item.PivotX = 0.5f;
                    item.PivotY = 0.5f;
                    item.SnapToPixel = false;
                }
            }
        }

        /// <summary>Optional lighting-only tick override (e.g., Title Screen dusk diorama; Epic SHELL, SHL-2, D3). Null uses <see cref="WorldViewFrame.Tick"/>.</summary>
        public long? LightingTickOverride { get; set; }

        /// <summary>How far past the map's playable bounds the night's shade reaches, in world units: over the walls' rise at its edges.</summary>
        public const float NightMargin = 8f;

        private static readonly int ShadeSprite = Art.SpriteSheets.Night.IndexOf(Art.NightSprites.Shade);

        /// <summary>
        /// The night (Epic PLACES plan 4, N.1, D7): from the frame's tick, a shade of the night's colour laid on the floor over the whole
        /// map and past its edges, under the floor transform as the fog's cloud is; drawn after the world and under the map's text.
        /// Nothing by day, so a daytime picture is as before.
        /// </summary>
        private void AddNight(MapDefinition map, long tick)
        {
            var shade = NightTint.ShadeAt(tick);
            if (shade.A == 0) return;
            HasNightLighting = true;
            NightAmbient = FloorBiome.For(map).MultiplyNightAmbient(NightTint.AmbientAt(tick));
            var bounds = map.PlayableBounds;
            ref var item = ref _pen.AddSprite(DrawRole.Night, 0f, ShadeSprite, bounds.Center.X, bounds.Center.Y,
                bounds.Width + 2f * NightMargin, bounds.Height + 2f * NightMargin, shade, DrawSheet.Night);
            item.OnFloor = true;
        }

        private static readonly int GlowSprite = Art.SpriteSheets.Night.IndexOf(Art.NightSprites.Glow);

        /// <summary>
        /// The lights at night (Epic PLACES plan 4, N.2, D7; Epic ATMOSPHERE, ATM-1): each light adds a warm pool to the 2D
        /// lightmap with subtle firelight flicker on flames and lamps, plus active lit Forge and Still lights. A light in an
        /// uncharted sector stays hidden with what stands there.
        /// </summary>
        private void AddLights(MapDefinition map, WorldViewFrame frame, long tick, float viewSeconds)
        {
            float darkness = NightTint.DarknessAt(tick);
            if (darkness <= 0f) return;
            var slots = map.DecorSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                var row = Simpiens.Simulation.Places.DecorTable.Get(frame.KnowsDecor ? frame.DecorIn(i) : slots[i].Piece);
                if (row != null && row.Lights) AddGlow(slots[i].Position, row.LightRadius * NightLights.Flicker(slots[i].Position, viewSeconds), Rgba32.From(row.LightColour), darkness, viewSeconds);
            }
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                if (entity.Type == EntityType.Anchor && NightLights.TryOf(ArtKeys.PropHearth, out float radius, out var colour))
                    AddGlow(entity.Position, radius * NightLights.Flicker(entity.Position, viewSeconds), colour, darkness, viewSeconds);
            }
            for (int i = 0; i < frame.StationCount; i++)
            {
                ref readonly var station = ref frame.Station(i);
                if (NightLights.TryOfStation(station.Kind, station.Built, station.Lit, out float radius, out var colour, out bool flickers))
                    AddGlow(station.Position, flickers ? radius * NightLights.Flicker(station.Position, viewSeconds) : radius, colour, darkness, viewSeconds);
            }
            var landmarks = map.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                if (landmarks[i].Row is { Lights: true } row) AddGlow(landmarks[i].Position, row.LightRadius, Rgba32.From(row.LightColour), darkness, viewSeconds);
            }
        }

        /// <summary>A glow of <paramref name="colour"/> reaching <paramref name="radius"/> round <paramref name="at"/>, laid on the floor, as deep as the night.</summary>
        private void AddGlow(Vec2 at, float radius, Rgba32 colour, float darkness, float viewSeconds)
        {
            float shown = Fog.Visibility(at, viewSeconds);
            if (shown <= 0f) return;
            byte alpha = (byte)SimMath.RoundToInt(darkness * NightLights.GlowAlpha * shown * 255f);
            ref var item = ref _pen.AddSprite(DrawRole.Light, 0f, GlowSprite, at.X, at.Y, 2f * radius, 2f * radius,
                new Rgba32(colour.R, colour.G, colour.B, alpha), DrawSheet.Night);
            item.OnFloor = true;
        }

        /// <summary>Emissive luminous accents rendered additively over the lightmap at night (Epic ATMOSPHERE, ATM-1).</summary>
        private void AddEmissives(MapDefinition map, WorldViewFrame frame, WorldViewFrames frames, long tick, float viewSeconds)
        {
            float darkness = NightTint.DarknessAt(tick);
            if (darkness <= 0f) return;
            var slots = map.DecorSlots;
            for (int i = 0; i < slots.Count; i++)
            {
                var piece = frame.KnowsDecor ? frame.DecorIn(i) : slots[i].Piece;
                var row = Simpiens.Simulation.Places.DecorTable.Get(piece);
                if (row == null) continue;
                if ((uint)piece < (uint)_decor.Length && TryAddBakedEmissive(_decor[(int)piece], slots[i].Position, active: true, darkness, viewSeconds))
                    continue;
                if (row.Lights) AddEmissiveCore(slots[i].Position, 0.45f, 9f, Rgba32.From(row.LightColour), darkness, 0.65f, viewSeconds);
            }
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                if (entity.Type == EntityType.Anchor)
                {
                    if (Visuals.TryProp(entity, out var anchorArt) && TryAddBakedEmissive(anchorArt, entity.Position, active: true, darkness, viewSeconds))
                        continue;
                    AddEmissiveCore(entity.Position, 0.25f, 11f * NightLights.Flicker(entity.Position, viewSeconds), NightLights.Fire, darkness, 0.85f, viewSeconds);
                }
                else if (entity.IsCreature)
                {
                    var crPos = frames != null ? frames.DrawnPosition(i) : entity.Position;
                    ResolveCreaturePose(entity, crPos, viewSeconds, frames, frame.Tick, out var drawnAt, out bool facesLeft, out bool dormant, out float animSeconds, out var kind);
                    if (TryAddBakedEmissive(Visuals.Creature(entity.Creature), drawnAt, active: !dormant, darkness, animSeconds, flipX: facesLeft))
                        continue;
                    if (kind != null && kind.IsBoss && !dormant)
                        AddEmissiveCore(drawnAt, 0.55f, 8f, NightLights.Ember, darkness, 0.7f, viewSeconds);
                }
                else if (entity.Type == EntityType.Resource && Visuals.TryProp(entity, out var nodeArt))
                {
                    TryAddBakedEmissive(nodeArt, entity.Position, active: true, darkness, viewSeconds);
                }
            }
            for (int i = 0; i < frame.StationCount; i++)
            {
                ref readonly var station = ref frame.Station(i);
                var stationArt = Visuals.Station(station.Kind, station.Built);
                if (TryAddBakedEmissive(stationArt, station.Position, station.Lit, darkness, viewSeconds))
                    continue;
                if (NightLights.TryOfStation(station.Kind, station.Built, station.Lit, out _, out var colour, out bool flickers))
                {
                    float size = flickers ? 9f * NightLights.Flicker(station.Position, viewSeconds) : 9f;
                    AddEmissiveCore(station.Position, 0.30f, size, colour, darkness, station.Kind == StationKind.Bar ? 0.65f : 0.8f, viewSeconds);
                }
            }
            var pois = map.Pois;
            var gateArt = frame.GateBreached ? _gateOpen : _gate;
            for (int i = 0; i < pois.Count; i++)
            {
                if (pois[i].Kind == PoiKind.DescentGate)
                    TryAddBakedEmissive(gateArt, pois[i].Position, active: true, darkness, viewSeconds);
            }
            var landmarks = map.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                int lmKind = (int)landmarks[i].Kind;
                if ((uint)lmKind < (uint)_landmarks.Length && TryAddBakedEmissive(_landmarks[lmKind], landmarks[i].Position, active: true, darkness, viewSeconds, flipX: landmarks[i].Flip))
                    continue;
                if (landmarks[i].Row is { Lights: true } row)
                    AddEmissiveCore(landmarks[i].Position, 0.45f, 10f, Rgba32.From(row.LightColour), darkness, 0.75f, viewSeconds);
            }
            if (frame.Caravan.IsOnTheMap && !_caravan.IsNone)
            {
                var caravanAt = frames != null ? frames.DrawnCaravanPosition() : frame.Caravan.Position;
                float fade = MathF.Min(1f, frame.Caravan.Progress / CaravanFade);
                float walking = frame.Caravan.Stage == CaravanStage.Trading ? 0f : viewSeconds;
                if (fade > 0f) TryAddBakedEmissive(_caravan, caravanAt, active: true, darkness * fade, walking);
            }
            if (_dressing != null)
            {
                var fauna = _dressing.Fauna;
                int hour = DayClock.HourOfDay(tick);
                var fireflyColour = new Rgba32(204, 240, 112, 255);
                for (int i = 0; i < fauna.Fireflies.Count; i++)
                {
                    if (fauna.TryFireflyState(i, viewSeconds, hour, out var pos, out float height, out float pulse))
                        AddEmissiveCore(pos, height, 7f * pulse, fireflyColour, darkness, 0.72f * pulse, viewSeconds);
                }
            }
        }

        private void AddEmissiveCore(Vec2 at, float z, float sizePixels, Rgba32 colour, float darkness, float strength, float viewSeconds)
        {
            float shown = Fog.Visibility(at, viewSeconds);
            if (shown <= 0f) return;
            byte alpha = (byte)SimMath.RoundToInt(darkness * shown * strength * 255f);
            if (alpha == 0) return;
            float scaled = sizePixels * (Projection.ArtPixelsPerUnit / 16f);
            ref var item = ref _pen.AddSprite(DrawRole.Emissive, Projection.Depth(at), GlowSprite, at.X, at.Y, scaled, scaled,
                new Rgba32(colour.R, colour.G, colour.B, alpha), DrawSheet.Night);
            item.Z = z;
        }

        /// <summary>Whether a label of the map in zone <paramref name="sectorId"/> already reads <paramref name="title"/>.</summary>
        private static bool ZoneBears(MapDefinition map, int sectorId, string title)
        {
            if (!map.TryGetSector((byte)sectorId, out var sector)) return false;
            for (int i = 0; i < map.Labels.Count; i++)
            {
                if (map.Labels[i].Text == title && sector.Contains(map.Labels[i].Position)) return true;
            }
            return false;
        }

        private static readonly Rgba32 BarBack = new Rgba32(20, 18, 24, 220), BarFill = new Rgba32(220, 64, 52, 255), BarFury = new Rgba32(255, 150, 60, 255);
        private static readonly Rgba32 PipHigh = new Rgba32(118, 212, 108, 255), PipMid = new Rgba32(236, 184, 68, 255), PipLow = new Rgba32(226, 72, 62, 255);

        /// <summary>Compact overhead health bar shown only when an entity is injured (Epic ATMOSPHERE, ATM-2).</summary>
        private void AddHealthPip(float health, Vec2 position, float shown, float viewSeconds)
        {
            if (_bar.IsNone) return;
            var piece = _catalog.Piece(_bar, viewSeconds);
            var at = position + _catalog.NameOffset * 0.65f;
            float depth = Projection.Depth(position) + 0.002f;
            float w = piece.Width * 0.65f;
            float h = piece.Height * 0.7f;
            float z = _catalog.NameHeight * 0.85f;
            ref var back = ref Add(DrawRole.Crawler, depth, piece, at, Shown(BarBack, shown));
            back.Width = w;
            back.Height = h;
            back.Z = z;
            back.SnapToPixel = false;
            float share = SimMath.Clamp01(health);
            if (share <= 0f) return;
            var fillColour = share > 0.6f ? PipHigh : share > 0.3f ? PipMid : PipLow;
            ref var fill = ref Add(DrawRole.Crawler, depth, piece, at, Shown(fillColour, shown));
            fill.Width = w * share;
            fill.Height = h;
            fill.Z = z;
            fill.PivotX = 0.5f / share;
            fill.SnapToPixel = false;
        }

        /// <summary>
        /// A boss's health bar (Epic 10 Part 3, K10.5b), over its head where a name hangs, scaled with its canvas: a dark bar,
        /// and over it the share of health left from its left edge, red, ember in its fury. Faded with the fog, as the boss is.
        /// </summary>
        private void AddBossBar(Simpiens.Simulation.Creatures.CreatureDefinition kind, ArtId art, float health, Vec2 position, float shown, float viewSeconds)
        {
            if (_bar.IsNone) return;
            var spritePiece = _catalog.Piece(art, 0f);
            float scale = Projection is IsometricProjection
                ? MathF.Max(1f, spritePiece.Height / 32f)
                : spritePiece.Height / (TopDownArtTable.CrawlerSize * TopDownProjection.BasePixelsPerUnit);
            var piece = _catalog.Piece(_bar, viewSeconds);
            var at = position + _catalog.NameOffset * scale;
            float depth = Projection.Depth(position);
            float barZ = MathF.Min(_catalog.NameHeight, 1.15f) * scale;
            if (Projection is IsometricProjection iso)
                barZ = MathF.Max(barZ, (spritePiece.Height * spritePiece.PivotY + 4f) / iso.HeightPixelsPerUnit);
            ref var back = ref Add(DrawRole.Crawler, depth, piece, at, Shown(BarBack, shown));
            back.Width = piece.Width * scale;
            back.Height = piece.Height * scale;
            back.Z = barZ;
            back.SnapToPixel = false;
            float share = SimMath.Clamp01(health);
            if (share <= 0f) return;
            ref var fill = ref Add(DrawRole.Crawler, depth, piece, at, Shown(kind.InFury(share * kind.MaxHealth) ? BarFury : BarFill, shown));
            fill.Width = piece.Width * scale * share;
            fill.Height = piece.Height * scale;
            fill.Z = barZ;
            fill.PivotX = 0.5f / share; // its left edge on the bar's
            fill.SnapToPixel = false;
        }

        /// <summary>How far a creature's strike lunges toward its quarry at its deepest, in world units (K2.5's strike pose).</summary>
        public const float LungeDistance = 0.2f;

        /// <summary>
        /// The trade stall (graphics V5): its counter at its place, and on it, in its display slots, the goods it holds in
        /// stock, in its table's order, as the catalogue's display picture. Drawn at the stall's depth, after it, so they
        /// stand on its counter; faded with the fog like any prop.
        /// </summary>
        private void AddStall(in TradeStallData stall, float viewSeconds)
        {
            if (Visuals.Stall.IsNone || !stall.IsActive) return;
            var position = stall.Position;
            float shown = Fog.Visibility(position, viewSeconds);
            if (shown <= 0f) return;
            var tint = Shown(White, shown);
            float depth = Projection.Depth(position);
            // Pickable under the stall's own id (Epic UI-Beta B5): a click on it opens the merchant terminal
            int stallPick = Items.Pickable(stall.StallEntityId);
            if (!TryAddBaked(DrawRole.Prop, depth, Visuals.Stall, position, tint, active: true, viewSeconds, pick: stallPick))
                Add(DrawRole.Prop, depth, _catalog.Piece(Visuals.Stall, viewSeconds), position, tint).Pick = stallPick;
            var slots = _catalog.DisplaySlots;
            int slot = 0;
            for (int i = 0; i < TradeStallData.GoodsCapacity && slot < slots.Count; i++)
            {
                var good = stall.GoodAt(i);
                if (good.Item == ItemType.None || good.Stock == 0) continue;
                var picture = _catalog.Piece(_catalog.Picture(ItemCatalog.Get(good.Item)?.ArtKey, _catalog.DisplayPicture), viewSeconds);
                ref var shownGood = ref Add(DrawRole.Prop, depth, picture, position + slots[slot].Offset, tint);
                shownGood.Z = slots[slot].Height;
                slot++;
            }
        }

        /// <summary>
        /// A station (Epic 10 Part 2, W1.6a): the forge or the still once built, standing at its place; before that its
        /// empty plot, lying on the floor. Either is pickable under the station's own id (<see cref="StationPick"/>): a
        /// click on it opens the station's window.
        /// </summary>
        private void AddStation(in StationView station, float viewSeconds)
        {
            var position = station.Position;
            float shown = Fog.Visibility(position, viewSeconds);
            if (shown <= 0f) return;
            var art = Visuals.Station(station.Kind, station.Built);
            if (art.IsNone) return;
            var role = station.Built ? DrawRole.Prop : DrawRole.FloorMark;
            float depth = station.Built ? Projection.Depth(position) : 0f;
            var tint = Shown(White, shown);
            int pick = Items.Pickable(StationPick.Of(station.Index));
            if (!TryAddBaked(role, depth, art, position, tint, active: station.Lit, viewSeconds, pick: pick, drawShadow: station.Built))
                Add(role, depth, _catalog.Piece(art, viewSeconds), position, tint).Pick = pick;
        }

        /// <summary>The share of its route over which the caravan fades in from the road, and out again (D70).</summary>
        public const float CaravanFade = 0.08f;

        /// <summary>How long a shot is drawn flying from its shooter to its target (Epic 10 Part 3, K8.4a), in the view's seconds.</summary>
        public const float ShotSeconds = 0.25f;

        private struct ShotTrail
        {
            public Vec2 From, To;
            public float Start;
            public bool ByCreature;
        }

        private readonly List<ShotTrail> _trails = new List<ShotTrail>(8);
        private long _shotsTick = long.MinValue;
        private uint _shotsEpoch;
        private ArtId _shotArt, _spitArt;

        /// <summary>The shots in flight, presentation only: each frame's shots start once, when the frame is new, and fly for <see cref="ShotSeconds"/>.</summary>
        public int ShotsInFlight => _trails.Count;

        private static readonly int TrailSparkSprite = Art.SpriteSheets.World.IndexOf(Art.EffectSprites.Spark);
        private static readonly Rgba32 BoltTrailColour = new Rgba32(236, 226, 198, 255);
        private static readonly Rgba32 SpitTrailColour = new Rgba32(162, 228, 78, 255);

        private void AdvanceShots(WorldViewFrame frame, float viewSeconds)
        {
            for (int i = _trails.Count - 1; i >= 0; i--)
            {
                if (viewSeconds - _trails[i].Start >= ShotSeconds)
                {
                    Effects.SpawnImpact(_trails[i].To, _trails[i].ByCreature, viewSeconds);
                    _trails.RemoveAt(i);
                }
                else if (viewSeconds < _trails[i].Start)
                {
                    _trails.RemoveAt(i);
                }
            }
            if (frame == null || (frame.Tick == _shotsTick && frame.Epoch == _shotsEpoch)) return;
            _shotsTick = frame.Tick;
            _shotsEpoch = frame.Epoch;
            for (int i = 0; i < frame.ShotCount; i++)
            {
                ref readonly var shot = ref frame.Shot(i);
                _trails.Add(new ShotTrail { From = shot.From, To = shot.To, Start = viewSeconds, ByCreature = shot.ByCreature });
            }
        }

        /// <summary>Each shot in flight rotated along its trajectory with fading trail motes; hidden by the fog.</summary>
        private void AddShots(float viewSeconds)
        {
            const float shotHeight = 0.625f;
            for (int i = 0; i < _trails.Count; i++)
            {
                var trail = _trails[i];
                var art = trail.ByCreature ? _spitArt : _shotArt;
                if (art.IsNone) continue;
                float t = Math.Clamp((viewSeconds - trail.Start) / ShotSeconds, 0f, 1f);
                var at = trail.From + (trail.To - trail.From) * t;
                float shown = Fog.Visibility(at, viewSeconds);
                if (shown <= 0f) continue;
                var viewDir = Projection.ToView(trail.To - trail.From);
                float rotation = viewDir.SqrMagnitude > 1e-6f ? MathF.Atan2(viewDir.Y, viewDir.X) : 0f;
                ref var shotItem = ref Add(DrawRole.Crawler, Projection.Depth(at) + 0.015f, _catalog.Piece(art, 0f), at, Shown(White, shown), rotation);
                shotItem.Z = shotHeight;

                var trailColour = trail.ByCreature ? SpitTrailColour : BoltTrailColour;
                for (int k = 1; k <= 2; k++)
                {
                    float backT = t - k * 0.10f;
                    if (backT <= 0f) continue;
                    var tailAt = trail.From + (trail.To - trail.From) * backT;
                    float tailShown = Fog.Visibility(tailAt, viewSeconds);
                    if (tailShown <= 0f) continue;
                    byte alpha = (byte)SimMath.RoundToInt((k == 1 ? 165f : 85f) * tailShown);
                    float sparkSize = 3f * (Projection.ArtPixelsPerUnit / 16f);
                    ref var sparkItem = ref _pen.AddSprite(DrawRole.Crawler, Projection.Depth(tailAt) + 0.01f, TrailSparkSprite, tailAt.X, tailAt.Y, sparkSize, sparkSize,
                        new Rgba32(trailColour.R, trailColour.G, trailColour.B, alpha), DrawSheet.World);
                    sparkItem.Z = shotHeight;
                }
            }
        }

        /// <summary>
        /// The trade caravan (Epic 10 Part 2, the stretch, D70), where the frame's schedule puts it: walking in from the road
        /// (fading in), standing at the stall while it trades, walking back out (fading away).
        /// </summary>
        private void AddCaravan(in CaravanState caravan, Vec2 position, float viewSeconds)
        {
            if (!caravan.IsOnTheMap || _caravan.IsNone) return;
            float shown = Fog.Visibility(position, viewSeconds) * MathF.Min(1f, caravan.Progress / CaravanFade);
            if (shown <= 0f) return;
            float walking = caravan.Stage == CaravanStage.Trading ? 0f : viewSeconds; // it stands while it trades
            var caravanTint = Shown(White, shown);
            int pick = Items.Pickable(CaravanPick.Id);
            if (!TryAddBaked(DrawRole.Prop, Projection.Depth(position), _caravan, position, caravanTint, active: true, walking, pick: pick))
                Add(DrawRole.Prop, Projection.Depth(position), _catalog.Piece(_caravan, walking), position, caravanTint).Pick = pick;
        }

        /// <summary>The props (resource nodes, the hearth, bunks), each as its visual says; other kinds have no picture.</summary>
        private void AddProp(in EntityView entity, float viewSeconds)
        {
            var position = entity.Position;
            float shown = Fog.Visibility(position, viewSeconds);
            if (shown <= 0f || !Visuals.TryProp(entity, out var art)) return;
            var propTint = Shown(White, shown);
            if (!TryAddBaked(DrawRole.Prop, Projection.Depth(position), art, position, propTint, active: true, viewSeconds))
                Add(DrawRole.Prop, Projection.Depth(position), _catalog.Piece(art, viewSeconds), position, propTint);
        }

        /// <summary>The map's tiles, each drawn as its dressing says (Epic PLACES plan 4, phase L): floors and rock lying, walls standing or cut away.</summary>
        private void AddTiles(DressingLayer dressing)
        {
            var tiles = dressing.Tiles;
            var stands = WallsStanding(tiles);
            var list = tiles.Tiles;
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                var centre = tiles.CellCentre(tile.X, tile.Y);
                switch (tile.Kind)
                {
                    case TileKind.Floor: Add(DrawRole.Floor, 0f, _catalog.Piece(dressing.Art(i), 0f), centre, dressing.Tint(i)).FlipX = dressing.Flip(i); break;
                    case TileKind.Rock: Add(DrawRole.Rock, 0f, _catalog.Piece(dressing.Art(i), 0f), centre, dressing.Tint(i)); break;
                    // Walls stand: in isometric they interleave with crawlers by depth (in top-down they never overlap)
                    default: Add(DrawRole.Wall, Projection.Depth(centre), _catalog.Piece(Stands(stands, i) ? dressing.Art(i) : dressing.Low(i), 0f), centre, dressing.Tint(i)); break;
                }
            }
        }

        /// <summary>The red a hazard sector's danger is written in.</summary>
        public static readonly Rgba HazardColor = new Rgba(0.98f, 0.45f, 0.40f, 1f);

        /// <summary>What a hazard sector's note says (Epic 10 G2).</summary>
        public static string HazardText(HazardKind kind) => kind switch
        {
            HazardKind.FoulAir => "FOUL AIR",
            HazardKind.FallingRock => "FALLING ROCK",
            HazardKind.Flooding => "FLOODED",
            HazardKind.BitingChill => "BITING CHILL",
            _ => "DANGER",
        };

        /// <summary>
        /// Each hazard sector's danger under its room's name; none while the fog covers the sector, whose "UNCHARTED"
        /// takes that line (the fog hides what an uncharted sector holds).
        /// </summary>
        /// <summary>
        /// The hazards' animations (Epic 10 Part 2, the stretch, D69), where the fog lets them show, each drawn as
        /// <see cref="HazardEffects.RoleOf"/> says.
        /// </summary>
        private void AddHazardEffects(MapDefinition map, float viewSeconds)
        {
            Hazards.Load(map);
            var spots = Hazards.Spots;
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                var art = (uint)spot.Kind < (uint)_hazards.Length ? _hazards[(int)spot.Kind] : ArtId.None;
                float local = HazardEffects.LocalSeconds(spot, viewSeconds);
                if (art.IsNone || local < 0f) continue;
                float shown = Fog.Visibility(spot.Position, viewSeconds);
                if (shown <= 0f) continue;
                var role = HazardEffects.RoleOf(spot.Kind);
                Add(role, role == DrawRole.Prop ? Projection.Depth(spot.Position) : 0f, _catalog.Piece(art, local), spot.Position, Shown(White, shown));
            }
        }

        /// <summary>Adds each fog overlay's "UNCHARTED" label paired with its shifted room label anchor.</summary>
        private void AddUnchartedLabels(MapDefinition map, float viewSeconds)
        {
            int start = Labels.Count;
            Fog.AddLabels(Labels, viewSeconds);
            if (_labelSectors == null || _labelPositions == null) return;
            for (int i = start; i < Labels.Count; i++)
            {
                var l = Labels[i];
                if (l.Kind != LabelKind.Uncharted || l.SectorId < 0) continue;
                for (int r = 0; r < _labelSectors.Length; r++)
                {
                    if (_labelSectors[r] != l.SectorId) continue;
                    Labels[i] = new WorldLabel(l.Text, _labelPositions[r], l.Kind, l.Color, l.Height, l.SectorId);
                    break;
                }
            }
        }

        private void AddHazardNotes(MapDefinition map)
        {
            EnsureLabelAnchors(map);
            for (int s = 0; s < map.Sectors.Count; s++)
            {
                var sector = map.Sectors[s];
                if (!sector.Hazard.IsHazardous || Fog.Covers(sector.Id)) continue;
                var at = sector.Part(0).Center;
                for (int i = 0; i < map.Labels.Count; i++)
                {
                    if (_labelSectors[i] == sector.Id) { at = _labelPositions[i]; break; }
                }
                Labels.Add(new WorldLabel(HazardText(sector.Hazard.Kind), at, LabelKind.Hazard, Rgba32.From(HazardColor), sectorId: sector.Id));
            }
        }

        /// <summary>
        /// The map's room names, hung on their points (shifted off landmarks and building signs when needed); drawn in screen space
        /// (<see cref="MapLabelLayout"/>). Each carries the sector it stands in (in map order), pairing it with "UNCHARTED".
        /// </summary>
        private void AddRoomNames(MapDefinition map)
        {
            EnsureLabelAnchors(map);
            for (int i = 0; i < map.Labels.Count; i++)
            {
                var label = map.Labels[i];
                Labels.Add(new WorldLabel(label.Text, _labelPositions[i], LabelKind.Room, Rgba32.From(label.Color), sectorId: _labelSectors[i]));
            }
        }

        private void EnsureLabelAnchors(MapDefinition map)
        {
            if (ReferenceEquals(_labelSectorsMap, map)) return;
            _labelSectors = new int[map.Labels.Count];
            _labelPositions = new Vec2[map.Labels.Count];
            for (int i = 0; i < map.Labels.Count; i++)
            {
                int sectorIdx = -1;
                int sectorId = -1;
                for (int s = 0; s < map.Sectors.Count; s++)
                {
                    if (!map.Sectors[s].Contains(map.Labels[i].Position)) continue;
                    sectorIdx = s;
                    sectorId = map.Sectors[s].Id;
                    break;
                }
                _labelSectors[i] = sectorId;
                var pos = map.Labels[i].Position;
                if (sectorIdx >= 0 && TooCloseToFeature(map, pos))
                {
                    var sector = map.Sectors[sectorIdx];
                    var best = pos;
                    float bestClear = MinFeatureDistance(map, pos);
                    foreach (var offset in new[] { new Vec2(0f, -1.5f), new Vec2(0f, 1.5f), new Vec2(1.5f, 0f), new Vec2(-1.5f, 0f) })
                    {
                        var candidate = pos + offset;
                        if (!sector.Contains(candidate)) continue;
                        float clear = MinFeatureDistance(map, candidate);
                        if (clear > bestClear) { bestClear = clear; best = candidate; }
                    }
                    pos = best;
                }
                _labelPositions[i] = pos;
            }
            _labelSectorsMap = map; // derived from the map alone
        }

        private static bool TooCloseToFeature(MapDefinition map, Vec2 at) => MinFeatureDistance(map, at) < 1.25f;

        private static float MinFeatureDistance(MapDefinition map, Vec2 at)
        {
            float min = float.MaxValue;
            for (int i = 0; i < map.Landmarks.Count; i++)
            {
                float d = Vec2.Distance(at, map.Landmarks[i].Position);
                if (d < min) min = d;
            }
            for (int i = 0; i < map.Buildings.Count; i++)
            {
                if (map.Buildings[i].IsLot) continue;
                float d = Vec2.Distance(at, map.Buildings[i].Sign);
                if (d < min) min = d;
            }
            return min;
        }

        private int[] _labelSectors;
        private Vec2[] _labelPositions;
        private MapDefinition _labelSectorsMap;

        private bool Stands(bool[] cutaway, int tile) => WallStyle == WallStyle.Full || (WallStyle == WallStyle.Cutaway && cutaway[tile]);

        private bool[] _standing; // per tile: a wall with no floor behind it, for the cutaway
        private MapTileLayer _standingTiles;
        private IViewProjection _standingProjection;

        /// <summary>
        /// For each tile, whether a wall there has no floor behind it: none of its eight neighbours further from the viewer
        /// (by the projection's depth) is floor. The diagonals count, or a wall meeting the front wall would stand as a lone
        /// post. Derived from the map and the projection alone, so it is kept until either changes.
        /// </summary>
        private bool[] WallsStanding(MapTileLayer tiles)
        {
            if (ReferenceEquals(tiles, _standingTiles) && ReferenceEquals(Projection, _standingProjection)) return _standing;
            var list = tiles.Tiles;
            var standing = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var tile = list[i];
                if (tile.Kind != TileKind.Wall) continue;
                float depth = Projection.Depth(tiles.CellCentre(tile.X, tile.Y));
                bool behind = false;
                for (int dy = -1; dy <= 1 && !behind; dy++)
                    for (int dx = -1; dx <= 1 && !behind; dx++)
                        behind = (dx != 0 || dy != 0) && FloorBehind(tiles, tile.X + dx, tile.Y + dy, depth);
                standing[i] = !behind;
            }
            _standing = standing;
            _standingTiles = tiles;
            _standingProjection = Projection;
            return standing;
        }

        private bool FloorBehind(MapTileLayer tiles, int x, int y, float depth) => tiles.IsFloor(x, y) && Projection.Depth(tiles.CellCentre(x, y)) < depth;

        /// <summary>Adds <paramref name="piece"/> standing at <paramref name="at"/> as an item of <paramref name="role"/>, through the scene's pen (<see cref="ScenePen.Add"/>).</summary>
        private ref DrawItem Add(DrawRole role, float depth, in ArtPiece piece, Vec2 at, Rgba32 tint, float rotation = 0f) => ref _pen.Add(role, depth, piece, at, tint, rotation);

        /// <summary>Emits a baked Aseprite override (with optional contact shadow) when <paramref name="art"/> has one in <see cref="_bakedOverlays"/>.</summary>
        private bool TryAddBaked(
            DrawRole role,
            float depth,
            ArtId art,
            Vec2 at,
            Rgba32 tint,
            bool active,
            float viewSeconds,
            int pick = -1,
            bool flipX = false,
            bool drawShadow = true,
            Vec2? shadowAt = null,
            Rgba32? shadowTint = null)
        {
            if (_bakedOverlays == null || !_bakedOverlays.TryResolveState(art, active, viewSeconds, out var ov))
                return false;
            if (drawShadow && ov.ShadowSprite >= 0)
            {
                var shPos = shadowAt ?? at;
                ref var shad = ref _pen.AddSprite(DrawRole.Shadow, 0f, ov.ShadowSprite, shPos.X, shPos.Y,
                    ov.Width, ov.Height, shadowTint ?? tint, ov.Sheet);
                shad.PivotX = ov.PivotX;
                shad.PivotY = ov.PivotY;
                shad.FlipX = flipX;
                shad.SnapToPixel = true;
            }
            ref var body = ref _pen.AddSprite(role, depth, ov.BodySprite, at.X, at.Y,
                ov.Width, ov.Height, tint, ov.Sheet);
            body.PivotX = ov.PivotX;
            body.PivotY = ov.PivotY;
            body.FlipX = flipX;
            body.SnapToPixel = true;
            body.Pick = pick;
            return true;
        }

        /// <summary>Emits a baked Aseprite night emissive overlay when <paramref name="art"/> carries a visible <c>emissive</c> layer and is active.</summary>
        private bool TryAddBakedEmissive(ArtId art, Vec2 at, bool active, float darkness, float viewSeconds, bool flipX = false)
        {
            if (_bakedOverlays == null || !_bakedOverlays.TryResolveEmissive(art, active, viewSeconds, out var ov))
                return false;
            float shown = Fog.Visibility(at, viewSeconds);
            byte alpha = (byte)SimMath.RoundToInt(darkness * shown * 255f);
            if (alpha == 0) return true;
            ref var em = ref _pen.AddSprite(DrawRole.Emissive, Projection.Depth(at), ov.EmissiveSprite,
                at.X, at.Y, ov.Width, ov.Height, new Rgba32(255, 255, 255, alpha), ov.Sheet);
            em.PivotX = ov.PivotX;
            em.PivotY = ov.PivotY;
            em.FlipX = flipX;
            em.SnapToPixel = true;
            return true;
        }

        private const float DegreesToRadians = MathF.PI / 180f;
        private static readonly Rgba32 White = new Rgba32(255, 255, 255, 255);
    }
}
