using System;
using Simpiens.Presentation.Art;
using Simpiens.Simulation.Items;

namespace Simpiens.Presentation
{
    /// <summary>
    /// The lights at night (Epic PLACES plan 4, N.2, D7), presentation only: the lights a prop gives (the hearth's fire, the bar's lamp,
    /// active forge coals and alchemy stills), as art data by art key or station state, beside decor's, whose light is its row's
    /// (<see cref="Simpiens.Simulation.Places.DecorKindDefinition.LightRadius"/>). Each light contributes a warm pool to the 2D lightmap
    /// with deterministic firelight flicker (Epic ATMOSPHERE, ATM-1).
    /// </summary>
    public static class NightLights
    {
        /// <summary>A glow's opacity at its centre at the night's deepest.</summary>
        public const float GlowAlpha = 0.5f;

        /// <summary>The hearth's fire: a wide, red-gold glow.</summary>
        public static readonly Rgba32 Fire = new Rgba32(255, 160, 82, 255);

        /// <summary>The bar's lamp: a candle's warm yellow, as a lantern's.</summary>
        public static readonly Rgba32 Lamp = new Rgba32(255, 210, 132, 255);

        /// <summary>An active forge's hot coals: deep orange-red ember light.</summary>
        public static readonly Rgba32 Ember = new Rgba32(255, 118, 52, 255);

        /// <summary>An active alchemy still's burner: soft seafoam-emerald glow.</summary>
        public static readonly Rgba32 StillGlow = new Rgba32(132, 232, 168, 255);

        /// <summary>The light a prop drawn as <paramref name="artKey"/> gives at night: its reach in world units and its colour; false for none.</summary>
        public static bool TryOf(string artKey, out float radius, out Rgba32 colour)
        {
            switch (artKey)
            {
                case ArtKeys.PropHearth:
                    radius = 4.5f;
                    colour = Fire;
                    return true;
                case ArtKeys.PropBar:
                    radius = 3f;
                    colour = Lamp;
                    return true;
                default:
                    radius = 0f;
                    colour = default;
                    return false;
            }
        }

        /// <summary>The light a station gives at night based on whether it is built and currently lit (active coals/burners).</summary>
        public static bool TryOfStation(StationKind kind, bool built, bool lit, out float radius, out Rgba32 colour, out bool flickers)
        {
            if (built)
            {
                switch (kind)
                {
                    case StationKind.Bar:
                        radius = 3f;
                        colour = Lamp;
                        flickers = true;
                        return true;
                    case StationKind.Forge when lit:
                        radius = 3.8f;
                        colour = Ember;
                        flickers = true;
                        return true;
                    case StationKind.Still when lit:
                        radius = 2.6f;
                        colour = StillGlow;
                        flickers = true;
                        return true;
                }
            }
            radius = 0f;
            colour = default;
            flickers = false;
            return false;
        }

        /// <summary>Deterministic firelight radius multiplier at <paramref name="at"/>; returns 1 when <paramref name="viewSeconds"/> is 0 or less.</summary>
        public static float Flicker(Vec2 at, float viewSeconds)
        {
            if (viewSeconds <= 0f) return 1f;
            float phase = at.X * 1.37f + at.Y * 2.11f;
            return 1f + 0.055f * MathF.Sin(viewSeconds * 7.1f + phase) + 0.03f * MathF.Sin(viewSeconds * 13.7f + phase * 1.6f);
        }
    }
}
