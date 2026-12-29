using System;
using Simpiens.Simulation.World;

namespace Simpiens.Presentation.Dressing
{
    /// <summary>
    /// Procedural biome tinting per floor (Epic 12, D3.4, Q8).
    /// Floor 1 uses neutral multipliers so every existing Floor 1 baseline stays bit-exact;
    /// Floor 2 ("The Sunken Galleries") tints stone floors, walls, and rock cool slate-blue while keeping
    /// timber walls and plank floors warm Hearthlight.
    /// </summary>
    public sealed class FloorBiome
    {
        public static readonly FloorBiome Default = new FloorBiome(
            isDefault: true,
            stoneFloorMul: new Rgba(1f, 1f, 1f),
            stoneWallTint: new Rgba32(255, 255, 255, 255),
            rockTint: new Rgba32(255, 255, 255, 255),
            nightAmbientMul: new Rgba(1f, 1f, 1f));

        public static readonly FloorBiome SunkenGalleries = new FloorBiome(
            isDefault: false,
            stoneFloorMul: new Rgba(0.84f, 0.90f, 1.04f),
            stoneWallTint: new Rgba32(212, 224, 248, 255),
            rockTint: new Rgba32(198, 212, 240, 255),
            nightAmbientMul: new Rgba(0.88f, 0.94f, 1.08f));

        public static readonly Rgba ChillLean = new Rgba(0.76f, 0.92f, 1.0f);

        private FloorBiome(bool isDefault, Rgba stoneFloorMul, Rgba32 stoneWallTint, Rgba32 rockTint, Rgba nightAmbientMul)
        {
            IsDefault = isDefault;
            StoneFloorMul = stoneFloorMul;
            StoneWallTint = stoneWallTint;
            RockTint = rockTint;
            NightAmbientMul = nightAmbientMul;
        }

        public bool IsDefault { get; }
        public Rgba StoneFloorMul { get; }
        public Rgba32 StoneWallTint { get; }
        public Rgba32 RockTint { get; }
        public Rgba NightAmbientMul { get; }

        public static FloorBiome For(MapDefinition map)
            => map != null && string.Equals(map.Name, "Floor2", StringComparison.Ordinal) ? SunkenGalleries : Default;

        public static Rgba HazardLean(HazardKind kind)
            => kind == HazardKind.BitingChill ? ChillLean : DressingLayer.DangerLean;

        public Rgba32 MultiplyFloor(Rgba32 c)
        {
            if (IsDefault) return c;
            return new Rgba32(
                ClampByte(c.R * StoneFloorMul.R),
                ClampByte(c.G * StoneFloorMul.G),
                ClampByte(c.B * StoneFloorMul.B),
                c.A);
        }

        public Rgba32 MultiplyNightAmbient(Rgba32 c)
        {
            if (IsDefault) return c;
            return new Rgba32(
                ClampByte(c.R * NightAmbientMul.R),
                ClampByte(c.G * NightAmbientMul.G),
                ClampByte(c.B * NightAmbientMul.B),
                c.A);
        }

        private static byte ClampByte(float v)
        {
            int i = SimMath.RoundToInt(v);
            return (byte)(i < 0 ? 0 : i > 255 ? 255 : i);
        }
    }
}
