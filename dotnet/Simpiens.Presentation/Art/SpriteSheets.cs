using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Presentation.Cutscenes;

namespace Simpiens.Presentation.Art
{
    /// <summary>
    /// Every sprite sheet and how it is sampled (graphics V0–V3): the one table the client builds its textures from,
    /// and the only place sprite indices come from (<see cref="SpriteSheet"/>). The generators make named pixels and
    /// never read a sheet, so no index exists before its sheet does.
    /// </summary>
    public static class SpriteSheets
    {
        /// <summary>
        /// The world's art, for both view modes (graphics V3.2): the generated 16x16 sprites, then the isometric
        /// placeholders, then the missing art (V3.3), then the items' map sprites and carried markers (V3.6), then
        /// crawlers wearing gear (V5), then the hazards' animations and the caravan (Epic 10 Part 2), then the creatures (Epic 10
        /// Part 3, K2.5), then the region the client bakes bodies into (UI-Beta B2), so either mode's world
        /// (walls, props, crawlers interleaved) is one batch. One sheet since the sampling rules made the picture
        /// independent of the atlas's layout (epic F12).
        /// </summary>
        public static SpriteSheet World { get; } = new SpriteSheet(DrawSheet.World, ProceduralSprites.All.Concat(IsometricSprites.All).Append(MissingArt.Sprite)
            .Concat(ItemSprites.World).Concat(WornSprites.All).Concat(HazardSprites.All).Concat(CaravanSprites.All).Concat(CreatureSprites.All).Concat(ShotSprites.All).Concat(EffectSprites.All)
            .Concat(BarSprites.All).Concat(GateSprites.All).Concat(BadgeSprites.All).Concat(ActivitySprites.All).Concat(BuildingSprites.All).Concat(FurnitureSprites.All).Concat(HallSprites.All).Concat(DecorSprites.All).Concat(GroundSprites.All).Concat(ShadowSprites.All).Concat(ScatterSprites.All).Concat(WallSprites.All).Concat(AmbientSprites.All).Concat(LandmarkSprites.All).Concat(AmbientFaunaSprites.All).Concat(Baked.BakedSprites.Pack.WorldSprites));

        /// <summary>Top-down dynamic crawler body bake slots (<see cref="People.BodySlots"/>), kept separate from <see cref="World"/> for atlas headroom (ART-4A).</summary>
        public static SpriteSheet Bodies { get; } = new SpriteSheet(DrawSheet.Bodies, People.BodySlots.All);

        /// <summary>The fog's cloud, sampled smoothly: alone, so linear sampling clamps at its own edge.</summary>
        public static SpriteSheet Fog { get; } = new SpriteSheet(DrawSheet.Fog, new[] { FogCloud.Sprite });

        /// <summary>The night's shade and the lights' glow (Epic PLACES plan 4, N.1–N.2), sampled smoothly, each in a clear gutter.</summary>
        public static SpriteSheet Night { get; } = new SpriteSheet(DrawSheet.Night, NightSprites.All);

        /// <summary>A hard cutscene's still backdrops and docked eye-level dialogue bust portraits.</summary>
        public static SpriteSheet Backdrop { get; } = new SpriteSheet(DrawSheet.Backdrop, CutsceneArt.Backdrops.Concat(CutsceneArt.Busts));

        /// <summary>The items' menu icons, then the missing art (graphics V3.6), then the interface's pieces (<see cref="UiKit"/>, UI polish U2).</summary>
        public static SpriteSheet Icons { get; } = new SpriteSheet(DrawSheet.Icons, ItemSprites.Icons.Append(MissingArt.Sprite).Concat(UiKit.All));

        /// <summary>The sheet <paramref name="sheet"/>.</summary>
        public static SpriteSheet Contents(DrawSheet sheet) => sheet switch
        {
            DrawSheet.World => World,
            DrawSheet.Fog => Fog,
            DrawSheet.Backdrop => Backdrop,
            DrawSheet.Icons => Icons,
            DrawSheet.Night => Night,
            DrawSheet.Bodies => Bodies,
            _ => throw new ArgumentOutOfRangeException(nameof(sheet), sheet, "No such sprite sheet."),
        };

        /// <summary>Sampled smoothly (the fog's cloud, stretched over a sector); pixel art is point-sampled.</summary>
        public static bool Smooth(DrawSheet sheet) => sheet == DrawSheet.Fog || sheet == DrawSheet.Night;

        /// <summary>
        /// The clear texels after each sprite of <paramref name="sheet"/>: 2 for pixel art; none for the fog's lone cloud, so linear sampling
        /// clamps at its own edge; 2 for the night's sprites, so a glow fades into clear where it meets the shade.
        /// </summary>
        public static int Gutter(DrawSheet sheet) => sheet == DrawSheet.Fog ? 0 : 2;

        /// <summary>Every sheet, by value.</summary>
        public static IReadOnlyList<DrawSheet> All { get; } = (DrawSheet[])Enum.GetValues(typeof(DrawSheet));
    }
}
