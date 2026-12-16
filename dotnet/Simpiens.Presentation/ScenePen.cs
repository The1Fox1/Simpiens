namespace Simpiens.Presentation
{
    /// <summary>
    /// How the scene adds what it draws (Epic PLACES plan 4, L.S): an art piece standing at a floor point, as an item of a role, in the layer
    /// the projection gives that role this build, standing pieces snapped to whole pixels. The scene and the layers drawn beside it
    /// (<see cref="Dressing.DressingLayer"/>) share one, so every item lands in the draw list by the same rules.
    /// </summary>
    public sealed class ScenePen
    {
        private readonly int[] _layers = new int[(int)DrawRole.Emissive + 1]; // each role's layer, this build

        public ScenePen(DrawList items) => Items = items;

        /// <summary>The list items are added to.</summary>
        public DrawList Items { get; }

        /// <summary>The projection of this build: it gives each item its depth and layer.</summary>
        public IViewProjection Projection { get; private set; } = TopDownProjection.Instance;

        /// <summary>Starts a build through <paramref name="projection"/>: each role's layer is read from it once.</summary>
        public void Begin(IViewProjection projection)
        {
            Projection = projection;
            for (int r = 0; r < _layers.Length; r++) _layers[r] = projection.LayerOf((DrawRole)r);
        }

        /// <summary>The layer <paramref name="role"/> is drawn in this build.</summary>
        public int LayerOf(DrawRole role) => _layers[(int)role];

        /// <summary>Whether an item of <paramref name="role"/> lands on a whole screen pixel (graphics F19): the standing pieces, not the tiles.</summary>
        public static bool Snaps(DrawRole role) => role is DrawRole.Prop or DrawRole.Crawler or DrawRole.Shadow or DrawRole.Selection or DrawRole.FloorMark;

        /// <summary>Adds <paramref name="piece"/> standing at <paramref name="at"/> as an item of <paramref name="role"/>, in the layer the projection gives that role.</summary>
        public ref DrawItem Add(DrawRole role, float depth, in ArtPiece piece, Vec2 at, Rgba32 tint, float rotation = 0f)
        {
            ref var item = ref Items.Add(_layers[(int)role], role, depth, piece.Sprite, at.X, at.Y, piece.Width, piece.Height, tint, rotation, piece.Sheet);
            item.PivotX = piece.PivotX;
            item.PivotY = piece.PivotY;
            item.SnapToPixel = Snaps(role); // standing pieces (F19)
            return ref item;
        }

        /// <summary>
        /// Adds sprite <paramref name="sprite"/> of <paramref name="sheet"/> centred at <paramref name="x"/>, <paramref name="y"/>, sized
        /// <paramref name="width"/> by <paramref name="height"/>, as an item of <paramref name="role"/> in its layer: a piece with no
        /// catalogue row (the night's shade, a light's glow).
        /// </summary>
        public ref DrawItem AddSprite(DrawRole role, float depth, int sprite, float x, float y, float width, float height, Rgba32 tint, DrawSheet sheet)
            => ref Items.Add(_layers[(int)role], role, depth, sprite, x, y, width, height, tint, 0f, sheet);
    }
}
