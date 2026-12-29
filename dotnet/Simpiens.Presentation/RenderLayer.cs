namespace Simpiens.Presentation
{
    /// <summary>
    /// What a draw item is, for its place in the draw order (review A2). The projection maps each role to a layer
    /// (<see cref="IViewProjection.LayerOf"/>); within a layer, at equal depth, the earlier role draws first, so a bunk
    /// is under its sleeper and a prop under a crawler at the same point.
    /// </summary>
    public enum DrawRole : byte
    {
        Floor = 0,
        Rock = 1,
        /// <summary>The fog's cloud over an uncharted sector.</summary>
        Fog = 2,
        /// <summary>A mark lying on the floor, under whoever stands on it: rugs, scatter, seats, a station's empty plot (Epic 10 Part 2).</summary>
        FloorMark = 3,
        /// <summary>A crawler's or prop's shadow on the floor (isometric).</summary>
        Shadow = 4,
        /// <summary>The ring under the selected crawler.</summary>
        Selection = 5,
        Wall = 6,
        /// <summary>Bunks, the hearth, resource nodes.</summary>
        Prop = 7,
        Crawler = 8,
        /// <summary>The night's shade over the world at dusk and at night (Epic PLACES plan 4, N.1).</summary>
        Night = 9,
        /// <summary>A light's glow over the night's shade (N.2).</summary>
        Light = 10,
        /// <summary>Emissive flame cores, forge coals, lantern glass, crystals, and boss eyes at night (Epic ATMOSPHERE, ATM-1).</summary>
        Emissive = 11,
    }

    /// <summary>
    /// Draw layers, bottom to top: the first part of a draw item's sort key. Top-down (<see cref="TopDownProjection"/>)
    /// keeps Unity's <c>RenderOrder</c> (Epic MAP Phase 4): a layer per role. What an uncharted sector holds, crawlers
    /// included, isn't drawn at all (producer decision D1 = C, <see cref="FogOfWar.Visibility"/>), so the fog's place in
    /// the order only matters while a cloud fades. Isometric (<see cref="IsometricProjection"/>) puts walls, props and crawlers in one
    /// <see cref="World"/> layer sorted by depth, so a crawler can walk behind a wall; the fog and the selection ring lie
    /// on the floor under it.
    /// </summary>
    public static class RenderLayer
    {
        public const int Floor = -30;
        public const int Rock = -20;
        /// <summary>Isometric: the fog's cloud, on the floor under everything standing.</summary>
        public const int FloorOverlay = -15;
        /// <summary>Isometric: the selection ring, on the floor, so a wall in front hides it.</summary>
        public const int FloorMarks = -14;
        public const int Walls = -10;
        public const int Props = 0;      // bunks, hearth, resource nodes
        /// <summary>Isometric: walls, props and crawlers, interleaved by depth.</summary>
        public const int World = 0;
        public const int Fog = 10;
        public const int Crawlers = 20;
        public const int Selection = 25;
        /// <summary>The night's shade (Epic PLACES plan 4, N.1): over everything in the world, under the map's text.</summary>
        public const int Night = 27;
        /// <summary>The lights' glows (N.2): over the night's shade.</summary>
        public const int Light = 28;
        /// <summary>Emissive accents (Epic ATMOSPHERE, ATM-1): drawn additively after the night lightmap, under labels.</summary>
        public const int Emissive = 29;
        /// <summary>The map's text: drawn after the world, in screen space (<see cref="MapLabelLayout"/>), so always on top.</summary>
        public const int Labels = 30;
    }
}
