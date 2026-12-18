using System;
using System.Collections.Generic;

namespace Simpiens.Presentation
{
    public enum LabelKind : byte
    {
        /// <summary>A room's name (the map's labels): grows and shrinks with the zoom, one size per row.</summary>
        Room = 0,
        /// <summary>"UNCHARTED" under an uncharted room's name, one size smaller, fading with the fog.</summary>
        Uncharted = 1,
        /// <summary>The selected crawler's name above it, at one size.</summary>
        Name = 2,
        /// <summary>A hazard sector's danger ("FOUL AIR") under its room's name, placed as <see cref="Uncharted"/> (Epic 10 G2).</summary>
        Hazard = 3,
        /// <summary>
        /// A building's name over its sign (Epic PLACES plan 1, B.4, D10): a size under its zone's name (at the least size in a zone
        /// with none), hidden while its zone's name is, and wherever it would overlap a label placed before it.
        /// </summary>
        Building = 4,
        /// <summary>Transient floating world-space damage, gold, or milestone popup (Epic ATMOSPHERE, ATM-2).</summary>
        Popup = 5,
    }

    /// <summary>Text the map asks for: a world point to hang it on (<see cref="Height"/> above the floor), in a colour (its alpha fades it).</summary>
    public readonly struct WorldLabel
    {
        public readonly string Text;
        public readonly Vec2 At;
        public readonly LabelKind Kind;
        public readonly Rgba32 Color;
        /// <summary>World units above the floor point (visual only): a name over a standing crawler's head.</summary>
        public readonly float Height;
        /// <summary>The sector a room's name or its "UNCHARTED" belongs to, which pairs them (review S2); -1 for neither.</summary>
        public readonly int SectorId;

        public WorldLabel(string text, Vec2 at, LabelKind kind, Rgba32 color, float height = 0f, int sectorId = -1)
        {
            Text = text;
            At = at;
            Kind = kind;
            Color = color;
            Height = height;
            SectorId = sectorId;
        }
    }

    /// <summary>One glyph to draw on screen: a rectangle of a font page, at whole pixels.</summary>
    public readonly struct ScreenGlyph
    {
        /// <summary>The page in the <see cref="FontLibrary"/>'s numbering (<see cref="BitmapFontMetrics.FirstPage"/>): one integer, no lookup by face (review R3).</summary>
        public readonly int Page;
        public readonly int SourceX, SourceY, Width, Height, X, Y;
        public readonly Rgba32 Color;

        public ScreenGlyph(int page, int sourceX, int sourceY, int width, int height, int x, int y, Rgba32 color)
        {
            Page = page;
            SourceX = sourceX;
            SourceY = sourceY;
            Width = width;
            Height = height;
            X = x;
            Y = y;
            Color = color;
        }
    }

    /// <summary>
    /// The map's text on screen (Epic CLIENT text cleanup T3): labels hang on world points but are drawn in screen
    /// space, 1:1 from <see cref="FontSet"/>'s baked faces, every glyph on a whole pixel, so they stay crisp at any zoom.
    /// <list type="bullet">
    /// <item><description>Room names are <see cref="RoomWorldSize"/> world units tall, rounded down to a baked size, so they grow with the map as Unity's labels did, in steps. A row of names shares one size, the largest at which none overlaps its neighbours; a row that fits at no size from <see cref="MinSize"/> is hidden.</description></item>
    /// <item><description>"UNCHARTED" sits under its room's name, one size smaller, and fades with the fog.</description></item>
    /// <item><description>The selected crawler's name sits above its point at <see cref="NameSize"/>.</description></item>
    /// </list>
    /// Every label has a one-pixel dark shadow so it reads on any floor.
    /// </summary>
    public sealed class MapLabelLayout
    {
        public const float RoomWorldSize = 1f;
        public const int MinSize = 10;
        public const int NameSize = 13;
        /// <summary>The least space between two names on a row, in pixels.</summary>
        public const int Gap = 8;
        /// <summary>Names whose anchors are closer than this on screen, in height (world units at the view's scale), share a row.</summary>
        public const float RowTolerance = 0.5f;

        private static readonly Rgba32 Shadow = new Rgba32(0, 0, 0, 150);

        private readonly List<int> _rooms = new List<int>(16);
        private readonly List<int> _row = new List<int>(16);
        private readonly Dictionary<int, int> _roomSize = new Dictionary<int, int>(16);
        private readonly Dictionary<int, int> _roomOfSector = new Dictionary<int, int>(16);
        private readonly List<Vec2> _screenAt = new List<Vec2>(16);
        private readonly Comparison<int> _byScreenX;
        private readonly HashSet<int> _done = new HashSet<int>(); // room labels already in a row, this layout

        public MapLabelLayout()
        {
            _byScreenX = (a, b) => _screenAt[a].X.CompareTo(_screenAt[b].X);
        }

        /// <summary>What was placed last: each label's face and rectangle, or no face when hidden.</summary>
        public List<PlacedLabel> Placed { get; } = new List<PlacedLabel>(16);

        public readonly struct PlacedLabel
        {
            public readonly int Index;
            public readonly bool Shown;
            public readonly LabelKind Kind;
            public readonly FontFace Face;
            public readonly int X, Y, Width, Height;
            public readonly byte Alpha;

            public PlacedLabel(int index, bool shown, LabelKind kind, FontFace face, int x, int y, int width, int height, byte alpha = 255)
            {
                Index = index;
                Shown = shown;
                Kind = kind;
                Face = face;
                X = x;
                Y = y;
                Width = width;
                Height = height;
                Alpha = alpha;
            }
        }

        /// <summary>Room label opacity multiplier by zoom: full at strategic zoom (&lt;= 1.25x), receding cleanly to 0.38x at close-up (&gt;= 2.5x).</summary>
        public static float RoomAlphaFactor(float zoom)
        {
            if (zoom <= 1.25f) return 1f;
            if (zoom >= 2.5f) return 0.38f;
            float t = (zoom - 1.25f) / 1.25f;
            return 1f - t * 0.62f;
        }

        /// <summary>Places <paramref name="labels"/> for <paramref name="view"/> and writes their glyphs (shadows first) to <paramref name="glyphs"/>.</summary>
        public void Layout(IReadOnlyList<WorldLabel> labels, in View view, FontLibrary fonts, List<ScreenGlyph> glyphs)
        {
            glyphs.Clear();
            Placed.Clear();
            _roomSize.Clear();
            _roomOfSector.Clear();
            if (labels == null || fonts == null) return;

            // Room names: a size per row, the largest the zoom allows at which the row's names don't overlap
            // Rows are rows on screen, so the rule holds in any projection
            _rooms.Clear();
            _screenAt.Clear();
            for (int i = 0; i < labels.Count; i++)
            {
                _screenAt.Add(view.WorldToScreen(labels[i].At, labels[i].Height));
                if (labels[i].Kind == LabelKind.Room) _rooms.Add(i);
            }
            int wanted = (int)MathF.Floor(RoomWorldSize * view.PixelsPerUnit);
            float rowTolerance = RowTolerance * view.PixelsPerUnit;
            var done = _done;
            done.Clear();
            foreach (int first in _rooms)
            {
                if (done.Contains(first)) continue;
                _row.Clear();
                foreach (int other in _rooms)
                {
                    if (!done.Contains(other) && MathF.Abs(_screenAt[other].Y - _screenAt[first].Y) < rowTolerance) _row.Add(other);
                }
                _row.Sort(_byScreenX);
                int size = RowSize(labels, _row, wanted, view, fonts);
                foreach (int i in _row)
                {
                    done.Add(i);
                    _roomSize[i] = size;
                    if (labels[i].SectorId >= 0) _roomOfSector.TryAdd(labels[i].SectorId, i); // a sector's first name, as the fog pairs them
                }
            }

            float roomFade = RoomAlphaFactor(view.Zoom);
            for (int i = 0; i < labels.Count; i++)
            {
                var label = labels[i];
                switch (label.Kind)
                {
                    case LabelKind.Room:
                    {
                        int size = _roomSize[i];
                        if (size == 0) { Placed.Add(new PlacedLabel(i, false, label.Kind, default, 0, 0, 0, 0)); break; }
                        var font = fonts[FontSet.Bold(size)];
                        var at = view.WorldToScreen(label.At, label.Height);
                        var tinted = new WorldLabel(label.Text, label.At, label.Kind,
                            new Rgba32(label.Color.R, label.Color.G, label.Color.B, (byte)SimMath.RoundToInt(label.Color.A * roomFade)),
                            label.Height, label.SectorId);
                        Emit(i, tinted, font, Round(at.X - font.Measure(label.Text) * 0.5f), Round(at.Y - font.Base * 0.5f), glyphs);
                        break;
                    }
                    case LabelKind.Uncharted:
                    case LabelKind.Hazard:
                    {
                        // Under its room's name when the room has one (and it shows), else on its own point
                        int size = MinSize;
                        float top;
                        var at = view.WorldToScreen(label.At, label.Height);
                        if (label.SectorId >= 0 && _roomOfSector.TryGetValue(label.SectorId, out int room))
                        {
                            int roomSize = _roomSize[room];
                            if (roomSize == 0) { Placed.Add(new PlacedLabel(i, false, label.Kind, default, 0, 0, 0, 0, 0)); break; }
                            size = Smaller(roomSize);
                            var roomFont = fonts[FontSet.Bold(roomSize)];
                            int pillGap = label.Kind == LabelKind.Hazard ? 2 : 0;
                            top = Round(at.Y - roomFont.Base * 0.5f) + roomFont.LineHeight + pillGap;
                        }
                        else
                        {
                            top = at.Y - fonts[FontSet.Bold(size)].Base * 0.5f;
                        }
                        var font = fonts[FontSet.Bold(size)];
                        var drawnLabel = label.Kind == LabelKind.Uncharted
                            ? new WorldLabel(label.Text, label.At, label.Kind,
                                new Rgba32(label.Color.R, label.Color.G, label.Color.B, (byte)SimMath.RoundToInt(label.Color.A * roomFade)),
                                label.Height, label.SectorId)
                            : label;
                        Emit(i, drawnLabel, font, Round(at.X - font.Measure(label.Text) * 0.5f), Round(top), glyphs);
                        break;
                    }
                    case LabelKind.Building:
                    {
                        int size = MinSize;
                        if (label.SectorId >= 0 && _roomOfSector.TryGetValue(label.SectorId, out int zone))
                        {
                            if (_roomSize[zone] == 0) { Placed.Add(new PlacedLabel(i, false, label.Kind, default, 0, 0, 0, 0)); break; }
                            size = Smaller(_roomSize[zone]);
                        }
                        var font = fonts[FontSet.Bold(size)];
                        var at = view.WorldToScreen(label.At, label.Height);
                        int left = Round(at.X - font.Measure(label.Text) * 0.5f), top = Round(at.Y) - font.LineHeight;
                        if (Overlaps(left, top, font.Measure(label.Text), font.LineHeight)) { Placed.Add(new PlacedLabel(i, false, label.Kind, default, 0, 0, 0, 0)); break; }
                        Emit(i, label, font, left, top, glyphs);
                        break;
                    }
                    case LabelKind.Popup:
                    {
                        var font = fonts[FontSet.Bold(MinSize)];
                        var at = view.WorldToScreen(label.At, label.Height);
                        Emit(i, label, font, Round(at.X - font.Measure(label.Text) * 0.5f), Round(at.Y - font.Base * 0.5f), glyphs);
                        break;
                    }
                    default:
                    {
                        var font = fonts[FontSet.Bold(NameSize)];
                        var at = view.WorldToScreen(label.At, label.Height);
                        Emit(i, label, font, Round(at.X - font.Measure(label.Text) * 0.5f), Round(at.Y) - font.LineHeight, glyphs);
                        break;
                    }
                }
            }
        }

        /// <summary>The largest baked size up to <paramref name="wanted"/> at which the row's names keep <see cref="Gap"/> apart; 0 when none from <see cref="MinSize"/> does.</summary>
        private static int RowSize(IReadOnlyList<WorldLabel> labels, List<int> row, int wanted, in View view, FontLibrary fonts)
        {
            var sizes = FontSet.BoldSizes;
            for (int s = sizes.Length - 1; s >= 0; s--)
            {
                int size = sizes[s];
                if (size > wanted || size < MinSize) continue;
                var font = fonts[FontSet.Bold(size)];
                bool fits = true;
                for (int k = 1; k < row.Count && fits; k++)
                {
                    float left = view.WorldToScreen(labels[row[k - 1]].At, labels[row[k - 1]].Height).X + font.Measure(labels[row[k - 1]].Text) * 0.5f;
                    float right = view.WorldToScreen(labels[row[k]].At, labels[row[k]].Height).X - font.Measure(labels[row[k]].Text) * 0.5f;
                    fits = right - left >= Gap;
                }
                if (fits) return size;
            }
            return 0;
        }

        /// <summary>Whether a rectangle overlaps a label shown so far.</summary>
        private bool Overlaps(int left, int top, int width, int height)
        {
            for (int p = 0; p < Placed.Count; p++)
            {
                var o = Placed[p];
                if (o.Shown && left < o.X + o.Width && o.X < left + width && top < o.Y + o.Height && o.Y < top + height) return true;
            }
            return false;
        }

        /// <summary>The next baked size down (for "UNCHARTED"), not below <see cref="MinSize"/>.</summary>
        private static int Smaller(int size)
        {
            var sizes = FontSet.BoldSizes;
            for (int s = sizes.Length - 1; s >= 0; s--)
            {
                if (sizes[s] < size && sizes[s] >= MinSize) return sizes[s];
            }
            return size;
        }

        private void Emit(int index, in WorldLabel label, BitmapFontMetrics font, int left, int top, List<ScreenGlyph> glyphs)
        {
            Placed.Add(new PlacedLabel(index, true, label.Kind, font.Face, left, top, font.Measure(label.Text), font.LineHeight, label.Color.A));
            var shadow = new Rgba32(Shadow.R, Shadow.G, Shadow.B, (byte)(Shadow.A * label.Color.A / 255));
            AddGlyphs(font, label.Text, left + 1, top + 1, shadow, glyphs);
            AddGlyphs(font, label.Text, left, top, label.Color, glyphs);
        }

        /// <summary>Lays a line of text from its top-left corner, every glyph on a whole pixel.</summary>
        public static void AddGlyphs(BitmapFontMetrics font, string text, int left, int top, Rgba32 color, List<ScreenGlyph> glyphs)
        {
            int pen = left;
            for (int i = 0; i < text.Length; i++)
            {
                var g = font.Glyph(text[i]);
                if (g.Width > 0 && g.Height > 0) glyphs.Add(new ScreenGlyph(font.FirstPage + g.Page, g.X, g.Y, g.Width, g.Height, pen + g.XOffset, top + g.YOffset, color));
                pen += g.XAdvance;
                if (i + 1 < text.Length) pen += font.Kerning(text[i], text[i + 1]);
            }
        }

        private static int Round(float value) => (int)MathF.Floor(value + 0.5f);
    }
}
