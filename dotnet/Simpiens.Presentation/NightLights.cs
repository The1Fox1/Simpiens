using Simpiens.Presentation.Art;

namespace Simpiens.Presentation
{
    /// <summary>
    /// The lights at night (Epic PLACES plan 4, N.2, D7), presentation only: the lights a prop gives (the hearth's fire, the bar's lamp),
    /// as art data by art key, beside decor's, whose light is its row's (<see cref="Simpiens.Simulation.Places.DecorKindDefinition.LightRadius"/>).
    /// Under the night's shade each light lays a warm glow round it, as deep as the night.
    /// </summary>
    public static class NightLights
    {
        /// <summary>A glow's opacity at its centre at the night's deepest.</summary>
        public const float GlowAlpha = 0.5f;

        /// <summary>The hearth's fire: a wide, red-gold glow.</summary>
        public static readonly Rgba32 Fire = new Rgba32(255, 160, 82, 255);

        /// <summary>The bar's lamp: a candle's warm yellow, as a lantern's.</summary>
        public static readonly Rgba32 Lamp = new Rgba32(255, 210, 132, 255);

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
    }
}
