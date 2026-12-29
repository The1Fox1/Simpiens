using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Simpiens.Presentation;

namespace Simpiens.Client
{
    /// <summary>
    /// How the world is drawn (Epic CLIENT, review A4): the projection, the camera rig and its controls, the scene, the
    /// map's text and picking, over a <see cref="ClientSession"/>. Its state moves on in <see cref="Update"/>; a draw only
    /// presents it (review A6). Everything but <see cref="LoadContent"/> and <see cref="Draw"/> works without a GPU.
    /// </summary>
    public sealed class WorldView : IDisposable
    {
        /// <summary>The colour behind the map (outside the floor and rock).</summary>
        public static readonly Color Background = new Color(12, 14, 20);

        private readonly ClientSession _session;
        private readonly MapLabelLayout _labelLayout = new MapLabelLayout();
        private readonly List<ScreenGlyph> _glyphs = new List<ScreenGlyph>(512);
        private readonly Vec2[] _pendingBossStrikes = new Vec2[8];
        private int _pendingBossStrikeCount;
        private bool _pendingGateBreach;
        private ClientGraphics _graphics;
        private object _framedMap;
        private bool _wasFollowing;
        private EntityId _directed;
        private long _shakeTick = long.MinValue;
        private uint _shakeEpoch;
        private bool _shakeBreachSeen;

        public WorldView(ClientSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _session.Selection.Changed += OnSelectionChanged;
            _session.Frames.Captured += OnFrameCaptured;
            Rig.SnapZoom = _session.Options.SnapZoom;
            Controls.PanSpeedScale = Math.Clamp(_session.Options.CameraPanSpeedPercent, 50, 200) / 100f;
            Controls.EdgeScroll = _session.Options.EdgeScroll;
            Mode = _session.Options.View ?? ViewMode.Isometric;

            // The first map framed for the window asked for; updates keep the rig on the real window and later maps,
            // so drawing never changes the camera (review A6)
            var map = _session.Simulation.Host.ActiveMap;
            if (map != null)
            {
                var options = _session.Options;
                Rig.Configure(map.CameraFrame, (float)options.Width / options.Height, options.Height);
                View = Rig.ToView(options.Width, options.Height);
                _framedMap = map;
            }
            var initial = _session.Frames.Current;
            if (initial != null)
            {
                _shakeEpoch = initial.Epoch;
                _shakeTick = initial.Tick;
                _shakeBreachSeen = initial.GateBreached;
            }
        }

        /// <summary>What the view shows: its state advanced once per update, its picture presented from the frames on every draw.</summary>
        public WorldScene Scene { get; } = new WorldScene();

        /// <summary>The view of the last frame drawn: its projection and camera.</summary>
        public View View { get; private set; }

        /// <summary>
        /// How the world is looked at: its projection and its art (M3 design D4). The camera rig and the scene take it
        /// together, so they can't disagree.
        /// </summary>
        public ViewMode Mode
        {
            get => _mode;
            set
            {
                _mode = value ?? throw new ArgumentNullException(nameof(value));
                Rig.Projection = _mode.Projection;
                Scene.Mode = _mode;
                if (_graphics != null && !UsesModularIso)
                {
                    _graphics.Bodies.Update(_session.Frames.Current);
                    _graphics.WriteBodies();
                }
            }
        }

        private bool UsesModularIso => _mode?.Projection is IsometricProjection && Simpiens.Presentation.Art.People.ModularCrawlerArt.IsReady;

        private ViewMode _mode = ViewMode.TopDown;

        /// <summary>The mode's projection.</summary>
        public IViewProjection Projection => _mode.Projection;

        /// <summary>The player's view of the map: where it looks and how close (Unity's camera rig).</summary>
        public CameraRig Rig { get; } = new CameraRig();

        /// <summary>The player's camera controls, fed from the mouse and keyboard each update.</summary>
        public CameraInput Controls { get; } = new CameraInput();

        /// <summary>What the controls asked for in the last update (a click, a stop to following).</summary>
        public CameraInputResult LastInput { get; private set; }

        /// <summary>Entity, stall, station or building sign under the cursor during the last update (Epic UI-6, UI6-2).</summary>
        public EntityId HoveredEntity { get; private set; }

        /// <summary>True while right/middle drag panning is active.</summary>
        public bool IsDragging => Controls.IsDragging;

        /// <summary>
        /// The crawler a dynamic scene sent the camera to, or default (M3 design D9). The player keeps control (producer
        /// P8): their own pan, Home, or following a crawler of their own takes the camera back.
        /// </summary>
        public EntityId DirectedAt => _directed;

        /// <summary>Sends the camera after <paramref name="crawler"/> (a dynamic scene's focus), until the player takes it back.</summary>
        public void DirectCamera(EntityId crawler)
        {
            if (crawler != _directed) Rig.ResetFollow();
            _directed = crawler;
        }

        public void ReleaseCamera()
        {
            if (_directed == default) return;
            _directed = default;
            Rig.ResetFollow(); // a follow resumed afterwards starts afresh, without the scene's last target
        }

        /// <summary>The baked fonts' metrics (loaded with the content).</summary>
        public FontLibrary Fonts => _graphics?.Fonts;

        /// <summary>How the map's text was placed in the last frame drawn.</summary>
        public MapLabelLayout LabelLayout => _labelLayout;

        /// <summary>
        /// What it draws with: the sheets, the renderer and the fonts, made by the shell once the device exists. The scene
        /// draws crawlers as their bodies from the graphics' table (Epic UI-Beta B2); the bodies of the frame already
        /// captured are baked into the new texture now, so a draw before the next update shows them.
        /// </summary>
        public void LoadContent(ClientGraphics graphics)
        {
            _graphics = graphics;
            Scene.Bodies = graphics?.Bodies;
            if (graphics == null || UsesModularIso) return;
            graphics.Bodies.Update(_session.Frames.Current);
            graphics.WriteBodies();
        }

        /// <summary>
        /// One update of the view, in this order: the selection catches up with the frames, the rig follows the map and
        /// the window, the player's input applies (when <paramref name="hasInput"/>: the screen read and filtered it), the
        /// camera follows the selected crawler, and the scene's state moves on. <paramref name="cameraSeconds"/> is
        /// unscaled, so the camera feels the same paused or at 10x.
        /// </summary>
        public void Update(float cameraSeconds, int viewportWidth, int viewportHeight, PointerInput pointer, KeyInput keys, bool hasInput)
        {
            var map = _session.Simulation.Host.ActiveMap;
            var selection = _session.Selection;
            if (map != null && viewportWidth > 0 && viewportHeight > 0)
            {
                // A rebuilt world drops the selection (a new epoch of the frames); a new map is framed whole
                selection.Update();
                float aspect = (float)viewportWidth / viewportHeight;
                if (!ReferenceEquals(map, _framedMap))
                {
                    Rig.Configure(map.CameraFrame, aspect, viewportHeight);
                    _framedMap = map;
                }
                Rig.SetPixelHeight(viewportHeight);
                Rig.SetAspect(aspect);

                LastInput = default;
                HoveredEntity = default;
                if (hasInput)
                {
                    var currentView = Rig.ToView(viewportWidth, viewportHeight);
                    LastInput = Controls.Update(pointer, keys, cameraSeconds, Rig, currentView);
                    if (LastInput.StopFollowing)
                    {
                        selection.StopFollowing();
                        ReleaseCamera(); // the player's own pan takes the camera back from a scene
                    }
                    if (!pointer.OverUi && View.Projection != null && !Controls.IsDragging)
                    {
                        WorldPicker.TryPick(Scene.Items, View, pointer.Position, out var hovered);
                        HoveredEntity = hovered;
                    }
                    if (LastInput.Clicked) ClickMap(LastInput.ClickScreen);
                }

                // The camera follows the selected crawler (Unity did this after the input, in LateUpdate); one that left the world is dropped
                selection.Update();
                if (_directed != default && _session.Frames.TryGetDrawnPosition(_directed, out var directed)) Rig.Follow(directed, cameraSeconds);
                else if (selection.Following && selection.TryGetSelectedPosition(out var followed)) Rig.Follow(followed, cameraSeconds); // a crawler or a creature
            }
            Scene.Advance(map, _session.Frames, _session.ViewSeconds); // fades and poses move on here, never in a draw
            Rig.AdvanceShake(cameraSeconds);
            var shakeFrame = _session.Frames.Current;
            if (shakeFrame != null && shakeFrame.Epoch != _shakeEpoch)
            {
                _shakeEpoch = shakeFrame.Epoch;
                _shakeTick = shakeFrame.Tick;
                _shakeBreachSeen = shakeFrame.GateBreached;
                _pendingBossStrikeCount = 0;
                _pendingGateBreach = false;
                Rig.ResetShake();
            }
            if (viewportWidth > 0 && viewportHeight > 0) View = Rig.ToView(viewportWidth, viewportHeight);
            if (_session.Options.UiMotion)
            {
                if (_pendingGateBreach)
                {
                    _pendingGateBreach = false;
                    Rig.AddShake(0.24f);
                }
                if (_pendingBossStrikeCount > 0)
                {
                    for (int i = 0; i < _pendingBossStrikeCount; i++)
                    {
                        var pos = _pendingBossStrikes[i];
                        if (Scene.Fog.Visibility(pos, _session.ViewSeconds) <= 0f) continue;
                        if (!IsNearViewport(pos, View)) continue;
                        Rig.AddShake(0.18f);
                        break;
                    }
                    _pendingBossStrikeCount = 0;
                }
            }
            else
            {
                _pendingBossStrikeCount = 0;
                _pendingGateBreach = false;
            }
            if (viewportWidth > 0 && viewportHeight > 0) View = Rig.ToView(viewportWidth, viewportHeight);
            if (!UsesModularIso) _graphics?.WriteBodies(); // top-down bodies baked into the Bodies texture before draw
        }

        private void OnFrameCaptured(WorldViewFrames frames)
        {
            var frame = frames?.Current;
            if (frame == null) return;
            var map = _session.Simulation.Host.ActiveMap;
            Scene.ObserveTick(map, frames, _session.ViewSeconds);

            if (frame.Epoch != _shakeEpoch)
            {
                _shakeEpoch = frame.Epoch;
                _shakeTick = frame.Tick;
                _shakeBreachSeen = frame.GateBreached;
                _pendingBossStrikeCount = 0;
                _pendingGateBreach = false;
                Rig.ResetShake();
                return;
            }
            if (frame.Tick == _shakeTick) return;
            _shakeTick = frame.Tick;

            if (!_session.Options.UiMotion) return;
            if (frame.GateBreached && !_shakeBreachSeen)
            {
                _shakeBreachSeen = true;
                _pendingGateBreach = true;
            }
            for (int i = 0; i < frame.Count; i++)
            {
                ref readonly var entity = ref frame[i];
                if (!entity.IsCreature || !entity.Striking) continue;
                var kind = Simpiens.Simulation.Creatures.CreatureCatalog.Get(entity.Creature);
                if (kind == null || !kind.IsBoss) continue;
                if (!frame.IsPositionCharted(map, entity.SectorId, entity.Position)) continue;
                if (_pendingBossStrikeCount < _pendingBossStrikes.Length)
                    _pendingBossStrikes[_pendingBossStrikeCount++] = entity.Position;
            }
        }

        private static bool IsNearViewport(Vec2 worldPos, in View view)
        {
            if (view.Projection == null || view.ViewportWidth <= 0 || view.ViewportHeight <= 0) return true;
            var screen = view.WorldToScreen(worldPos);
            float halfW = MathF.Max(1f, view.ViewportWidth * 0.5f);
            float halfH = MathF.Max(1f, view.ViewportHeight * 0.5f);
            float dx = MathF.Abs(screen.X - halfW) / halfW;
            float dy = MathF.Abs(screen.Y - halfH) / halfH;
            return dx <= 1.5f && dy <= 1.5f;
        }

        /// <summary>
        /// Isometric to top-down and back (M3 design D8). The camera keeps the floor point at the centre and its scale in
        /// screen pixels per art pixel (both view modes' catalogues have 16 art pixels a unit), clamped to the new view's limits.
        /// </summary>
        public void ToggleView() => Mode = ReferenceEquals(Mode, ViewMode.Isometric) ? ViewMode.TopDown : ViewMode.Isometric;

        /// <summary>The next wall style: cutaway, full, low, and round again (M3 design D7).</summary>
        public void CycleWallStyle() => Scene.WallStyle = (WallStyle)(((int)Scene.WallStyle + 1) % 3);

        /// <summary>Optional UI SFX callback when clicking a map facility opens a window.</summary>
        public Action<Simpiens.Presentation.Audio.SoundId> PlaySound { get; set; }

        /// <summary>
        /// A left click on the map at a screen point: it picks what the last frame drew there (the picture the player
        /// clicked on), and selects that crawler or the room under the point; a click on the stall opens the merchant
        /// terminal (Epic UI-Beta B5), and on a station its window (Epic 10 Part 2). Nothing is picked before the first frame.
        /// </summary>
        public void ClickMap(Vec2 screen)
        {
            if (View.Projection == null) return;
            WorldPicker.TryPick(Scene.Items, View, screen, out var picked);
            if (picked != default && IsStall(picked))
            {
                _session.DashboardModel.OpenMerchant(); // the stall opens the merchant terminal (Epic UI-Beta B5)
                PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
                return;
            }
            if (picked != default && StationPick.TryIndex(picked, _session.Frames.Current, out int station))
            {
                _session.DashboardModel.OpenStation(station); // a station opens its window (Epic 10 Part 2, W1.6a)
                PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
                return;
            }
            if (picked != default && BuildingPick.TryIndex(picked, _session.Simulation.Host.ActiveMap, out int building))
            {
                _session.DashboardModel.OpenBuilding(building); // a building's sign opens its window (Epic PLACES plan 4, W.3, D11)
                PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.DoorWood);
                return;
            }
            if (picked != default && GatePick.TryIndex(picked, _session.Simulation.Host.ActiveMap, out _)
                && _session.Simulation.Host.CanDescend(out _, out _))
            {
                _session.DashboardModel.RequestDescentModal(); // breached gate opens Descent packing modal (Epic 12, D3.1)
                PlaySound?.Invoke(Simpiens.Presentation.Audio.SoundId.UiWindowOpen);
                return;
            }
            _session.Selection.ClickAt(View.ScreenToFloor(screen), picked);
        }

        // One of the frame's stalls
        private bool IsStall(EntityId id)
        {
            var frame = _session.Frames.Current;
            if (frame == null) return false;
            for (int i = 0; i < frame.StallCount; i++) if (frame.Stall(i).StallEntityId == id) return true;
            return false;
        }

        /// <summary>
        /// Draws the map into <paramref name="destination"/> (or the back buffer when null). It presents the scene from the
        /// state the last update left and changes none (review A6), preparing any off-screen 2D lightmap before clearing and
        /// restoring <paramref name="destination"/>.
        /// </summary>
        public void Draw(int width, int height, RenderTarget2D destination = null)
        {
            var map = _session.Simulation.Host.ActiveMap;
            View = Rig.ToView(width, height);
            Scene.Present(map, _session.Frames, _session.ViewSeconds, _session.Selection, View, HoveredEntity); // culled to the view
            if (map != null && Scene.HasNightLighting)
                _graphics.Renderer.PrepareLightmap(Scene.Items, View, Scene.NightAmbient, width, height, destination);

            _graphics.Device.Clear(Background);
            if (map == null) return;

            _graphics.Renderer.Draw(Scene.Items, View, Scene.HasNightLighting);
            _labelLayout.Layout(Scene.Labels, View, Fonts, _glyphs);
            _graphics.Renderer.DrawLabelPills(_labelLayout.Placed);
            _graphics.Renderer.DrawGlyphs(_glyphs, _graphics.FontPages);
        }

        /// <summary>
        /// A newly followed crawler starts the follow afresh, so the camera doesn't carry the last one's motion; the
        /// player following a crawler of their own takes the camera back from a scene.
        /// </summary>
        private void OnSelectionChanged()
        {
            var selection = _session.Selection;
            if (selection.Following && !_wasFollowing)
            {
                Rig.ResetFollow();
                ReleaseCamera();
            }
            _wasFollowing = selection.Following;
        }

        public void Dispose()
        {
            _session.Selection.Changed -= OnSelectionChanged;
            _session.Frames.Captured -= OnFrameCaptured;
        }
    }
}
