using System;
using System.Collections.Generic;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dashboard
{
    public enum MinimapMarkerKind : byte
    {
        Crawler = 0,
        Party = 1,
        Fight = 2,
        Caravan = 3,
    }

    public readonly struct MinimapRoom
    {
        public readonly float X, Y, Width, Height;
        public readonly byte SectorId;
        public readonly bool Explored, Hazardous, Facility;

        public MinimapRoom(float x, float y, float width, float height, byte sectorId, bool explored, bool hazardous, bool facility)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            SectorId = sectorId;
            Explored = explored;
            Hazardous = hazardous;
            Facility = facility;
        }
    }

    public readonly struct MinimapMarker
    {
        public readonly float X, Y;
        public readonly MinimapMarkerKind Kind;

        public MinimapMarker(float x, float y, MinimapMarkerKind kind)
        {
            X = x;
            Y = y;
            Kind = kind;
        }
    }

    public readonly struct MinimapCameraBox
    {
        public readonly float X, Y, Width, Height;
        public readonly bool Valid;

        public MinimapCameraBox(float x, float y, float width, float height, bool valid)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Valid = valid;
        }
    }

    /// <summary>
    /// Normalized map overview model for the bottom-right corner minimap (Epic UI-6, UI6-3).
    /// Reads simulation snapshots &amp; view transforms cleanly with pooled buffers; click-to-pan dispatches only via <see cref="DashboardModel.FocusPoint"/>.
    /// </summary>
    public sealed class MinimapModel
    {
        /// <summary>Default canvas aspect ratio (192x112 in MinimapView) so normalized coordinates render at true 1:1 world aspect.</summary>
        public const float DefaultAspect = 192f / 112f;

        private readonly DashboardModel _dashboard;
        private readonly DashboardContext _context;
        private readonly List<MinimapRoom> _rooms = new List<MinimapRoom>(24);
        private readonly List<MinimapMarker> _markers = new List<MinimapMarker>(32);

        private MapDefinition _builtMap;
        private string _title = "OUTPOST";
        private RectF _bounds;
        private float _scaleX = 1f, _scaleY = 1f, _offsetX, _offsetY;
        private float _aspect = DefaultAspect;

        internal MinimapModel(DashboardModel dashboard, DashboardContext context)
        {
            _dashboard = dashboard;
            _context = context;
        }

        public bool HasMap
        {
            get
            {
                EnsureMap();
                return _builtMap != null && _rooms.Count > 0;
            }
        }

        public bool Collapsed { get; set; }

        public string Title
        {
            get
            {
                EnsureMap();
                return _title;
            }
        }

        public IReadOnlyList<MinimapRoom> Rooms => _rooms;
        public IReadOnlyList<MinimapMarker> Markers => _markers;
        public MinimapCameraBox CameraBox { get; private set; }

        public void Reset()
        {
            _builtMap = null;
            _title = "OUTPOST";
            _rooms.Clear();
            _markers.Clear();
            CameraBox = default;
        }

        public void Refresh(WorldViewFrame frame, View view)
        {
            EnsureMap();
            if (_builtMap == null)
            {
                _markers.Clear();
                CameraBox = default;
                return;
            }

            var sectors = _context.Sectors;
            if (sectors != null)
            {
                for (int i = 0; i < _rooms.Count; i++)
                {
                    var r = _rooms[i];
                    bool explored = sectors.IsExplored(r.SectorId);
                    if (explored != r.Explored)
                        _rooms[i] = new MinimapRoom(r.X, r.Y, r.Width, r.Height, r.SectorId, explored, r.Hazardous, r.Facility);
                }
            }

            _markers.Clear();
            if (frame != null)
            {
                var registry = _context.Registry;
                for (int i = 0; i < frame.Count; i++)
                {
                    ref readonly var entity = ref frame[i];
                    if (entity.IsCrawler)
                    {
                        if (!IsPositionVisible(frame, sectors, _builtMap, entity.SectorId, entity.Position)) continue;
                        var pt = WorldToNormalized(entity.Position);
                        bool danger = (entity.Flags & (CrawlerFlags.Hurt | CrawlerFlags.Collapsed)) != 0;
                        if (danger)
                        {
                            _markers.Add(new MinimapMarker(pt.X, pt.Y, MinimapMarkerKind.Fight));
                            continue;
                        }
                        var agent = registry?.GetEntity(entity.Id)?.Agent;
                        bool inParty = agent != null && agent.Expedition.IsActive;
                        _markers.Add(new MinimapMarker(pt.X, pt.Y, inParty ? MinimapMarkerKind.Party : MinimapMarkerKind.Crawler));
                    }
                    else if (entity.IsCreature && (entity.CreatureMode == CreatureMode.Chase || entity.Striking))
                    {
                        int sectorId = entity.SectorId >= 0 ? entity.SectorId : (sectors != null ? sectors.GetSectorAt(entity.Position).Id : 0);
                        if (!IsPositionVisible(frame, sectors, _builtMap, sectorId, entity.Position)) continue;
                        var pt = WorldToNormalized(entity.Position);
                        _markers.Add(new MinimapMarker(pt.X, pt.Y, MinimapMarkerKind.Fight));
                    }
                }

                if (frame.Caravan.IsOnTheMap)
                {
                    var cp = WorldToNormalized(frame.Caravan.Position);
                    _markers.Add(new MinimapMarker(cp.X, cp.Y, MinimapMarkerKind.Caravan));
                }
            }

            if (view.Projection != null && view.ViewportWidth > 0 && view.ViewportHeight > 0)
            {
                var p0 = WorldToNormalized(view.ScreenToFloor(new Vec2(0f, 0f)));
                var p1 = WorldToNormalized(view.ScreenToFloor(new Vec2(view.ViewportWidth, 0f)));
                var p2 = WorldToNormalized(view.ScreenToFloor(new Vec2(0f, view.ViewportHeight)));
                var p3 = WorldToNormalized(view.ScreenToFloor(new Vec2(view.ViewportWidth, view.ViewportHeight)));
                float minX = Math.Clamp(Math.Min(Math.Min(p0.X, p1.X), Math.Min(p2.X, p3.X)), 0f, 1f);
                float maxX = Math.Clamp(Math.Max(Math.Max(p0.X, p1.X), Math.Max(p2.X, p3.X)), 0f, 1f);
                float minY = Math.Clamp(Math.Min(Math.Min(p0.Y, p1.Y), Math.Min(p2.Y, p3.Y)), 0f, 1f);
                float maxY = Math.Clamp(Math.Max(Math.Max(p0.Y, p1.Y), Math.Max(p2.Y, p3.Y)), 0f, 1f);
                float boxW = Math.Clamp(Math.Max(0.03f, maxX - minX), 0.03f, 1f);
                float boxH = Math.Clamp(Math.Max(0.03f, maxY - minY), 0.03f, 1f);
                float boxX = Math.Clamp(minX, 0f, 1f - boxW);
                float boxY = Math.Clamp(minY, 0f, 1f - boxH);
                CameraBox = new MinimapCameraBox(boxX, boxY, boxW, boxH, valid: true);
            }
            else
            {
                CameraBox = default;
            }
        }

        public Vec2 WorldToNormalized(Vec2 world)
        {
            float nx = (world.X - _bounds.XMin) * _scaleX + _offsetX;
            float ny = (_bounds.YMax - world.Y) * _scaleY + _offsetY;
            return new Vec2(Math.Clamp(nx, 0f, 1f), Math.Clamp(ny, 0f, 1f));
        }

        public Vec2 NormalizedToWorld(float nx, float ny)
        {
            if (_scaleX <= 0f || _scaleY <= 0f) return _bounds.Center;
            float wx = _bounds.XMin + (Math.Clamp(nx, 0f, 1f) - _offsetX) / _scaleX;
            float wy = _bounds.YMax - (Math.Clamp(ny, 0f, 1f) - _offsetY) / _scaleY;
            return new Vec2(
                Math.Clamp(wx, _bounds.XMin, _bounds.XMax),
                Math.Clamp(wy, _bounds.YMin, _bounds.YMax));
        }

        public void PanToNormalized(float nx, float ny)
        {
            EnsureMap();
            if (_builtMap == null) return;
            _dashboard.FocusPoint(NormalizedToWorld(nx, ny));
        }

        private void EnsureMap()
        {
            var map = _context.Sectors?.Map;
            if (ReferenceEquals(map, _builtMap)) return;
            _builtMap = map;
            _title = FormatTitle(map != null && !string.IsNullOrWhiteSpace(map.Name) ? map.Name : _context.Sessions?.Current?.DisplayName);
            _rooms.Clear();
            if (map == null || map.Sectors.Count == 0) return;

            var bounds = map.CameraFrame;
            if (bounds.Width <= 0f || bounds.Height <= 0f)
            {
                var first = map.Sectors[0].Bounds;
                float xMin = first.XMin, yMin = first.YMin, xMax = first.XMax, yMax = first.YMax;
                for (int i = 1; i < map.Sectors.Count; i++)
                {
                    var b = map.Sectors[i].Bounds;
                    if (b.XMin < xMin) xMin = b.XMin;
                    if (b.YMin < yMin) yMin = b.YMin;
                    if (b.XMax > xMax) xMax = b.XMax;
                    if (b.YMax > yMax) yMax = b.YMax;
                }
                bounds = new RectF(xMin, yMin, Math.Max(1f, xMax - xMin), Math.Max(1f, yMax - yMin));
            }
            _bounds = bounds;

            const float pad = 0.05f;
            float usable = 1f - 2f * pad;
            float aspect = _aspect > 0.01f ? _aspect : DefaultAspect;
            // Scale uniformly in pixel space (canvas width = aspect, height = 1) so rooms keep their true world aspect ratio.
            float pxPerWorld = Math.Min((usable * aspect) / Math.Max(1f, bounds.Width), usable / Math.Max(1f, bounds.Height));
            _scaleX = pxPerWorld / aspect;
            _scaleY = pxPerWorld;
            float drawW = bounds.Width * _scaleX;
            float drawH = bounds.Height * _scaleY;
            _offsetX = (1f - drawW) * 0.5f;
            _offsetY = (1f - drawH) * 0.5f;

            var sectors = _context.Sectors;
            for (int i = 0; i < map.Sectors.Count; i++)
            {
                var sector = map.Sectors[i];
                if (sector.Id == 0) continue;
                bool explored = sectors != null ? sectors.IsExplored(sector.Id) : sector.StartsExplored;
                for (int p = 0; p < sector.PartCount; p++)
                {
                    var part = sector.Part(p);
                    float rx = (part.XMin - bounds.XMin) * _scaleX + _offsetX;
                    float ry = (bounds.YMax - part.YMax) * _scaleY + _offsetY;
                    float rw = Math.Max(0.01f, part.Width * _scaleX);
                    float rh = Math.Max(0.01f, part.Height * _scaleY);
                    _rooms.Add(new MinimapRoom(rx, ry, rw, rh, sector.Id, explored, sector.Hazard.IsHazardous, sector.Facility));
                }
            }
        }

        private static string FormatTitle(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "OUTPOST";
            string trimmed = raw.Trim();
            Span<char> buf = stackalloc char[Math.Min(trimmed.Length * 2, 128)];
            int len = 0;
            bool prevLower = false, prevSpace = true;
            for (int i = 0; i < trimmed.Length && len < buf.Length; i++)
            {
                char c = trimmed[i];
                if (c == '_' || c == '-' || char.IsWhiteSpace(c))
                {
                    if (!prevSpace && len < buf.Length) { buf[len++] = ' '; prevSpace = true; }
                    prevLower = false;
                    continue;
                }
                if (prevLower && (char.IsUpper(c) || char.IsDigit(c)) && !prevSpace && len + 1 < buf.Length)
                {
                    buf[len++] = ' ';
                }
                buf[len++] = char.ToUpperInvariant(c);
                prevLower = char.IsLower(c);
                prevSpace = false;
            }
            return len > 0 ? new string(buf[..len]) : "OUTPOST";
        }

        private static bool IsPositionVisible(WorldViewFrame frame, ISectorRegistry sectors, MapDefinition map, int sectorId, Vec2 position)
        {
            if (frame != null) return frame.IsPositionCharted(map, sectorId, position);
            return WorldViewFrame.IsPositionExplored(sectors, sectorId, position);
        }
    }
}
