using System;
using Simpiens.Entities;
using Simpiens.Presentation.Art.Baked;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;

namespace Simpiens.Presentation.Art.People
{
    /// <summary>
    /// Resolved zero-allocation draw payload for one 32x48 modular Tactics Ogre isometric crawler (Epic ART Plan 3, ART-3A).
    /// Sprite indices refer to <see cref="DrawSheet.World"/>; <c>-1</c> omits a layer.
    /// </summary>
    public struct ModularCrawlerDraw
    {
        public int ShadowSprite;
        public int BodySprite;
        public int TrousersSprite;
        public int TunicSprite;
        public int ArmourSprite;
        public int TabardSprite;
        public int HairSprite;
        public int HelmSprite;
        public int HandSprite;

        public Rgba32 SkinTint;
        public Rgba32 TrousersTint;
        public Rgba32 TunicTint;
        public Rgba32 ArmourTint;
        public Rgba32 HairTint;
        public Rgba32 HelmTint;
        public Rgba32 HandTint;

        public float Width;
        public float Height;
        public float PivotX;
        public float PivotY;
        public bool FlipX;
    }

    /// <summary>
    /// Pre-resolved <see cref="SpriteSheets.World"/> sprite indices and animation tag ranges for the 11 baked
    /// Tactics Ogre 32x48 modular crawler layers and baked Forge prop (Epic ART Plan 3, ART-3A).
    /// Built once at startup; <see cref="Resolve"/> allocates zero bytes per frame.
    /// </summary>
    public static class ModularCrawlerArt
    {
        private readonly struct PoseRange
        {
            public readonly int From;
            public readonly int Count;
            public readonly float Fps;

            public PoseRange(int from, int count, float fps)
            {
                From = from;
                Count = count;
                Fps = fps;
            }
        }

        private static readonly Rgba32 White = new Rgba32(255, 255, 255);
        private static readonly Rgba32[] FallbackSkins =
        {
            new Rgba32(236, 198, 168), new Rgba32(208, 157, 116), new Rgba32(163, 111, 74), new Rgba32(138, 90, 60),
        };
        private static readonly Rgba32[] FallbackTunics =
        {
            new Rgba32(166, 76, 42), new Rgba32(76, 116, 148), new Rgba32(98, 122, 60), new Rgba32(128, 38, 56), new Rgba32(196, 148, 52),
        };
        private static readonly Rgba32[] FallbackTrousers =
        {
            new Rgba32(92, 84, 72), new Rgba32(62, 62, 70), new Rgba32(112, 82, 56), new Rgba32(54, 80, 112),
        };
        private static readonly Rgba32[] FallbackHair =
        {
            new Rgba32(70, 46, 32), new Rgba32(152, 110, 70), new Rgba32(40, 34, 36), new Rgba32(190, 80, 40),
        };

        // World sheet sprite indices per frame [0..27]
        private static readonly int[] _shadow;
        private static readonly int[] _body;
        private static readonly int[] _trousers;
        private static readonly int[] _tunic;
        private static readonly int[] _hairShort;
        private static readonly int[] _hairLong;
        private static readonly int[] _tabard;
        private static readonly int[] _armour;
        private static readonly int[] _helm;
        private static readonly int[] _pickaxe;
        private static readonly int[] _blade;
        private static readonly int[] _bow;

        // Pose ranges [0..5] SE, [6..11] NE: idle, walk, work, seated, sleep, collapsed
        private static readonly PoseRange[] _poses = new PoseRange[12];

        // Baked 64x56 Forge indices (unlit=0, lit=1..2)
        private static readonly int[] _forgeShadow;
        private static readonly int[] _forgeBody;
        private static readonly int[] _forgeEmissive;

        public static bool IsReady { get; }
        public static bool HasBakedForge { get; }
        public static float CrawlerWidth { get; }
        public static float CrawlerHeight { get; }
        public static float CrawlerPivotX { get; }
        public static float CrawlerPivotY { get; }

        public static float ForgeWidth { get; }
        public static float ForgeHeight { get; }
        public static float ForgePivotX { get; }
        public static float ForgePivotY { get; }

        static ModularCrawlerArt()
        {
            var pack = BakedSprites.Pack;
            if (pack.TryGet(BakedArtManifest.CrawlerBody, out var bodyAsset)
                && pack.TryGet(BakedArtManifest.CrawlerTrousers, out var trousersAsset)
                && pack.TryGet(BakedArtManifest.CrawlerTunic, out var tunicAsset)
                && pack.TryGet(BakedArtManifest.CrawlerHairShort, out var hairShortAsset)
                && pack.TryGet(BakedArtManifest.CrawlerHairLong, out var hairLongAsset)
                && pack.TryGet(BakedArtManifest.CrawlerTabard, out var tabardAsset)
                && pack.TryGet(BakedArtManifest.CrawlerArmourCoat, out var armourAsset)
                && pack.TryGet(BakedArtManifest.CrawlerHelmIron, out var helmAsset)
                && pack.TryGet(BakedArtManifest.CrawlerToolPickaxe, out var pickAsset)
                && pack.TryGet(BakedArtManifest.CrawlerWeaponBlade, out var bladeAsset)
                && pack.TryGet(BakedArtManifest.CrawlerWeaponBow, out var bowAsset))
            {
                _shadow = IndicesOf(bodyAsset.Layer("shadow"));
                _body = IndicesOf(bodyAsset.Layer("body"));
                _trousers = IndicesOf(trousersAsset.Layer("body"));
                _tunic = IndicesOf(tunicAsset.Layer("body"));
                _hairShort = IndicesOf(hairShortAsset.Layer("body"));
                _hairLong = IndicesOf(hairLongAsset.Layer("body"));
                _tabard = IndicesOf(tabardAsset.Layer("body"));
                _armour = IndicesOf(armourAsset.Layer("body"));
                _helm = IndicesOf(helmAsset.Layer("body"));
                _pickaxe = IndicesOf(pickAsset.Layer("body"));
                _blade = IndicesOf(bladeAsset.Layer("body"));
                _bow = IndicesOf(bowAsset.Layer("body"));

                var dur = bodyAsset.Layer("body").DurationsMs;
                string[] tagNames =
                {
                    "idle_se", "walk_se", "work_se", "seated_se", "sleep_se", "collapsed_se",
                    "idle_ne", "walk_ne", "work_ne", "seated_ne", "sleep_ne", "collapsed_ne",
                };
                for (int i = 0; i < tagNames.Length; i++)
                {
                    var t = bodyAsset.Tag(tagNames[i]);
                    _poses[i] = new PoseRange(t.FromFrame, t.FrameCount, t.AverageFps(dur));
                }

                CrawlerWidth = bodyAsset.Width;
                CrawlerHeight = bodyAsset.Height;
                CrawlerPivotX = bodyAsset.PivotX;
                CrawlerPivotY = bodyAsset.PivotY;
                IsReady = true;
            }

            if (pack.TryGet(BakedArtManifest.PilotForge, out var forgeAsset))
            {
                _forgeShadow = IndicesOf(forgeAsset.Layer("shadow"));
                _forgeBody = IndicesOf(forgeAsset.Layer("body"));
                _forgeEmissive = IndicesOf(forgeAsset.Layer("emissive"));
                ForgeWidth = forgeAsset.Width;
                ForgeHeight = forgeAsset.Height;
                ForgePivotX = forgeAsset.PivotX;
                ForgePivotY = forgeAsset.PivotY;
                HasBakedForge = true;
            }
        }

        private static int[] IndicesOf(BakedLayer layer)
        {
            var sheet = SpriteSheets.World;
            var indices = new int[layer.FrameCount];
            for (int i = 0; i < layer.FrameCount; i++)
                indices[i] = sheet.IndexOf(layer.Frames[i]);
            return indices;
        }

        /// <summary>True when <paramref name="spriteIndex"/> is a native prone collapsed crawler body sprite (SE or NE).</summary>
        public static bool IsCollapsedBodySprite(int spriteIndex)
            => IsReady && spriteIndex >= 0 && (spriteIndex == _body[_poses[5].From] || spriteIndex == _body[_poses[11].From]);

        /// <summary>True when <paramref name="spriteIndex"/> belongs to the baked 32x48 modular crawler body layer.</summary>
        public static bool IsModularBodySprite(int spriteIndex)
        {
            if (!IsReady || spriteIndex < 0) return false;
            for (int i = 0; i < _body.Length; i++)
                if (_body[i] == spriteIndex) return true;
            return false;
        }

        /// <summary>True when <paramref name="spriteIndex"/> belongs to the baked 32x48 modular armour/coat layer.</summary>
        public static bool IsModularArmourSprite(int spriteIndex)
        {
            if (!IsReady || spriteIndex < 0) return false;
            for (int i = 0; i < _armour.Length; i++)
                if (_armour[i] == spriteIndex) return true;
            return false;
        }

        /// <summary>Resolves the baked 64x56 Forge frame indices (<c>unlit=0</c>, animated <c>lit=1..2</c>) with zero allocations.</summary>
        public static void ResolveForge(bool lit, float viewSeconds, out int shadowSprite, out int bodySprite, out int emissiveSprite)
        {
            if (!HasBakedForge)
            {
                shadowSprite = bodySprite = emissiveSprite = -1;
                return;
            }
            int frame = lit ? (1 + ((int)(viewSeconds * 5.5f) & 1)) : 0;
            shadowSprite = _forgeShadow[frame];
            bodySprite = _forgeBody[frame];
            emissiveSprite = lit ? _forgeEmissive[frame] : -1;
        }

        /// <summary>
        /// Resolves all modular paper-doll sprites, tints, and horizontal flip for one isometric crawler frame with 0 allocations.
        /// </summary>
        public static void Resolve(
            in EntityView entity,
            AgentVisualState state,
            CrawlerFacing facing,
            float viewSeconds,
            out ModularCrawlerDraw draw)
        {
            bool ridden = (entity.Flags & CrawlerFlags.Carried) != 0;
            bool collapsed = ridden || (entity.Flags & CrawlerFlags.Collapsed) != 0;
            bool sleeping = !collapsed && state == AgentVisualState.Sleeping;
            bool seated = !collapsed && state == AgentVisualState.Seated;

            int poseSlot = collapsed ? 5
                : sleeping ? 4
                : seated ? 3
                : state == AgentVisualState.Harvesting ? 2
                : (state == AgentVisualState.Walking || state == AgentVisualState.Panicking || state == AgentVisualState.Rallying) ? 1
                : 0;

            bool back = CrawlerAppearance.IsBack(facing);
            var range = _poses[(back ? 6 : 0) + poseSlot];
            float fps = state == AgentVisualState.Panicking ? range.Fps * 1.6f : range.Fps;
            int frame = CrawlerAppearance.ModularFrame(range.From, range.Count, fps, viewSeconds, entity.Id);

            // Look colours (with deterministic Hearthlight fallbacks when a test entity has no CrawlerLook)
            Rgba32 skin, primary, secondary, hair;
            bool longHair;
            if (entity.Look.IsComplete)
            {
                skin = LiftTint(LookPalettes.SkinOf(entity.Look), 1.07f);
                primary = LiftTint(LookPalettes.PrimaryOf(entity.Look), 1.12f, 36);
                secondary = LiftTint(LookPalettes.SecondaryOf(entity.Look), 1.12f, 36);
                hair = LiftTint(LookPalettes.HairOf(entity.Look), 1.14f, 44);
                longHair = (entity.Look.HairStyle & 1) == 1;
            }
            else
            {
                uint h = (uint)entity.Id.GetHashCode();
                skin = FallbackSkins[h % (uint)FallbackSkins.Length];
                primary = FallbackTunics[(h / 3u) % (uint)FallbackTunics.Length];
                secondary = FallbackTrousers[(h / 5u) % (uint)FallbackTrousers.Length];
                hair = FallbackHair[(h / 7u) % (uint)FallbackHair.Length];
                longHair = (h & 1u) == 1u;
            }

            // Worn gear resolution (table-driven via WornLook.On + ItemArt; zero hardcoded item ids)
            var headItem = entity.Worn.On(Worn.Head);
            var torsoItem = entity.Worn.On(Worn.Torso);
            var handItem = entity.Worn.On(Worn.Hand);

            int helmSprite = -1;
            Rgba32 helmTint = White;
            int hairSprite = -1;
            if (headItem != ItemType.None)
            {
                helmSprite = _helm[frame];
                helmTint = ItemTint(headItem, isMetal: true);
            }
            else
            {
                hairSprite = longHair ? _hairLong[frame] : _hairShort[frame];
            }

            int armourSprite = -1;
            Rgba32 armourTint = White;
            if (torsoItem != ItemType.None)
            {
                armourSprite = _armour[frame];
                armourTint = ItemTint(torsoItem, isMetal: false);
            }

            int tabardSprite = entity.Standing == CrawlerStanding.GuildMember ? _tabard[frame] : -1;

            int handSprite = -1;
            Rgba32 handTint = White;
            if (!collapsed && !sleeping && !seated)
            {
                if (handItem != ItemType.None && ItemArt.TryGet(ItemCatalog.Get(handItem)?.ArtKey, out var handLook))
                {
                    if (handLook.Shape == ItemShapes.Sling || handLook.Shape == ItemShapes.Crossbow)
                    {
                        handSprite = _bow[frame];
                        handTint = White;
                    }
                    else
                    {
                        handSprite = _blade[frame];
                        handTint = LiftTint(handLook.Primary, 1.08f);
                    }
                }
                else if (state == AgentVisualState.Harvesting)
                {
                    handSprite = _pickaxe[frame];
                    handTint = White;
                }
            }

            draw = new ModularCrawlerDraw
            {
                ShadowSprite = ridden ? -1 : _shadow[frame],
                BodySprite = _body[frame],
                TrousersSprite = _trousers[frame],
                TunicSprite = _tunic[frame],
                ArmourSprite = armourSprite,
                TabardSprite = tabardSprite,
                HairSprite = hairSprite,
                HelmSprite = helmSprite,
                HandSprite = handSprite,
                SkinTint = skin,
                TrousersTint = secondary,
                TunicTint = primary,
                ArmourTint = armourTint,
                HairTint = hair,
                HelmTint = helmTint,
                HandTint = handTint,
                Width = CrawlerWidth,
                Height = CrawlerHeight,
                PivotX = CrawlerPivotX,
                PivotY = CrawlerPivotY,
                FlipX = CrawlerAppearance.FlipX(facing),
            };
        }

        private static Rgba32 ItemTint(ItemType item, bool isMetal)
        {
            if (ItemArt.TryGet(ItemCatalog.Get(item)?.ArtKey, out var look))
                return LiftTint(look.Primary, isMetal ? 1.15f : 1.08f);
            return White;
        }

        /// <summary>Gentle luminance lift compensating for the neutral ramp base so Hearthlight hues stay vivid and never crush into outlines.</summary>
        private static Rgba32 LiftTint(Rgba32 c, float factor, int minChannel = 0)
            => new Rgba32(
                (byte)Math.Min(255, Math.Max(minChannel, (int)(c.R * factor + 0.5f))),
                (byte)Math.Min(255, Math.Max(minChannel, (int)(c.G * factor + 0.5f))),
                (byte)Math.Min(255, Math.Max(minChannel, (int)(c.B * factor + 0.5f))),
                c.A);
    }
}
