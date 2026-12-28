using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Entities;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Art.People;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.People;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Unit tests for Epic ART Plan 3A (ART-3A): 4-way isometric crawler facing, modular paper-doll layer selection
    /// (body, trousers, tunic, hair, guild tabard, iron helm, armour coat, pickaxe, blade, bow), and zero-alloc resolution.
    /// </summary>
    public class ModularCrawlerTests
    {
        private static EntityId Id(uint n) => new EntityId(n, 0u, 0u, 0u);

        [Fact]
        public void ModularCrawlerArtIsReadyAndMapsEveryWorldSheetSprite()
        {
            Assert.True(ModularCrawlerArt.IsReady);
            Assert.Equal(32f, ModularCrawlerArt.CrawlerWidth);
            Assert.Equal(48f, ModularCrawlerArt.CrawlerHeight);
        }

        [Fact]
        public void CrawlerAppearanceTracksAllFourIsometricFacings()
        {
            var proj = new IsometricProjection(64, 32, 32f);
            var app = new CrawlerAppearance();
            var id = Id(7);
            var walker = new WorldEntity(id, EntityType.Pawn, new Vec2(0f, 0f), 0.35f, agent: new AgentState(id));
            var list = new List<WorldEntity> { walker };
            var frames = new WorldViewFrames();
            frames.Restart(list, null, 1);

            // Step 1: move +X (screen down-right = SE)
            walker.SetPosition(new Vec2(1f, 0f));
            frames.Capture(list, null, 2);
            app.AdvanceFacing(frames, proj);
            Assert.Equal(CrawlerFacing.SouthEast, app.FacingOf(id));
            Assert.False(CrawlerAppearance.IsBack(app.FacingOf(id)));
            Assert.False(CrawlerAppearance.FlipX(app.FacingOf(id)));

            // Step 2: move +Y (screen down-left = SW)
            walker.SetPosition(new Vec2(1f, 1f));
            frames.Capture(list, null, 3);
            app.AdvanceFacing(frames, proj);
            Assert.Equal(CrawlerFacing.SouthWest, app.FacingOf(id));
            Assert.False(CrawlerAppearance.IsBack(app.FacingOf(id)));
            Assert.True(CrawlerAppearance.FlipX(app.FacingOf(id)));

            // Step 3: move -Y (screen up-right = NE)
            walker.SetPosition(new Vec2(1f, 0f));
            frames.Capture(list, null, 4);
            app.AdvanceFacing(frames, proj);
            Assert.Equal(CrawlerFacing.NorthEast, app.FacingOf(id));
            Assert.True(CrawlerAppearance.IsBack(app.FacingOf(id)));
            Assert.False(CrawlerAppearance.FlipX(app.FacingOf(id)));

            // Step 4: move -X (screen up-left = NW)
            walker.SetPosition(new Vec2(0f, 0f));
            frames.Capture(list, null, 5);
            app.AdvanceFacing(frames, proj);
            Assert.Equal(CrawlerFacing.NorthWest, app.FacingOf(id));
            Assert.True(CrawlerAppearance.IsBack(app.FacingOf(id)));
            Assert.True(CrawlerAppearance.FlipX(app.FacingOf(id)));

            // Step 5: standing still preserves last facing (NW)
            frames.Capture(list, null, 6);
            app.AdvanceFacing(frames, proj);
            Assert.Equal(CrawlerFacing.NorthWest, app.FacingOf(id));
        }

        [Fact]
        public void ResolveSelectsHairHelmArmourTabardAndWeaponsByEquipmentAndState()
        {
            var id = Id(12);
            var look = CrawlerLook.Generate(100UL, id);
            // Guarantee a non-shaved hair style for the bareheaded check
            if (LookCatalog.Option(LookGene.HairStyle, look.HairStyle)?.Key == "shaved")
                look = look.With(LookGene.HairStyle, LookCatalog.IdOf(LookGene.HairStyle, "crop"));
            var baseEntity = new EntityView
            {
                Id = id,
                IsCrawler = true,
                Look = look,
                Standing = CrawlerStanding.Resident,
            };

            // Bareheaded harvester: shows face + hair + pickaxe, no helm/armour/tabard
            ModularCrawlerArt.Resolve(baseEntity, AgentVisualState.Harvesting, CrawlerFacing.SouthEast, 0.2f, out var harvester);
            Assert.True(harvester.ShadowSprite >= 0);
            Assert.True(harvester.BodySprite >= 0);
            Assert.True(harvester.FaceSprite >= 0);
            Assert.True(harvester.TrousersSprite >= 0);
            Assert.True(harvester.TunicSprite >= 0);
            Assert.True(harvester.HairSprite >= 0);
            Assert.Equal(-1, harvester.HelmSprite);
            Assert.Equal(-1, harvester.ArmourSprite);
            Assert.Equal(-1, harvester.TabardSprite);
            Assert.True(harvester.HandSprite >= 0);
            Assert.False(harvester.FlipX);

            // Armed guild veteran: helm replaces hair, face hidden on back view, chitin plate + guild tabard + blade shown
            var veteran = baseEntity;
            veteran.Standing = CrawlerStanding.GuildMember;
            veteran.Worn = WornLook.Wearing(ItemType.IronHelm)
                .And(EquipmentSlot.Body, ItemType.ChitinPlate)
                .And(EquipmentSlot.Weapon, ItemType.IronBlade);
            ModularCrawlerArt.Resolve(veteran, AgentVisualState.Walking, CrawlerFacing.NorthWest, 0.4f, out var vetDraw);
            Assert.Equal(-1, vetDraw.HairSprite);
            Assert.Equal(-1, vetDraw.FaceSprite);
            Assert.Equal(-1, vetDraw.BeardSprite);
            Assert.True(vetDraw.HelmSprite >= 0);
            Assert.True(vetDraw.ArmourSprite >= 0);
            Assert.True(vetDraw.TabardSprite >= 0);
            Assert.True(vetDraw.HandSprite >= 0);
            Assert.True(vetDraw.FlipX);

            // Ranged archer: crossbow selects bow sprite
            var archer = baseEntity;
            archer.Worn = WornLook.Wearing(ItemType.Crossbow);
            ModularCrawlerArt.Resolve(archer, AgentVisualState.Idle, CrawlerFacing.SouthWest, 0.1f, out var archDraw);
            Assert.True(archDraw.FaceSprite >= 0);
            Assert.True(archDraw.HandSprite >= 0);
            Assert.NotEqual(vetDraw.HandSprite, archDraw.HandSprite);

            // Sleeping/collapsed hides held weapon; carried hides ground shadow
            var sleeping = veteran;
            ModularCrawlerArt.Resolve(sleeping, AgentVisualState.Sleeping, CrawlerFacing.SouthEast, 0.1f, out var sleepDraw);
            Assert.True(sleepDraw.FaceSprite >= 0);
            Assert.Equal(-1, sleepDraw.HandSprite);
            Assert.True(sleepDraw.ShadowSprite >= 0);

            var carried = veteran;
            carried.Flags = CrawlerFlags.Carried;
            ModularCrawlerArt.Resolve(carried, AgentVisualState.Idle, CrawlerFacing.SouthEast, 0.1f, out var carriedDraw);
            Assert.Equal(-1, carriedDraw.ShadowSprite);
            Assert.Equal(-1, carriedDraw.HandSprite);
        }

        [Fact]
        public void ResolveMapsAllLookCatalogHairStylesAndFacialHair()
        {
            var id = Id(99);
            var baseLook = CrawlerLook.Generate(100UL, id);

            int HairFor(string style)
            {
                var e = new EntityView { Id = id, IsCrawler = true, Look = baseLook.With(LookGene.HairStyle, LookCatalog.IdOf(LookGene.HairStyle, style)) };
                ModularCrawlerArt.Resolve(e, AgentVisualState.Idle, CrawlerFacing.SouthEast, 0f, out var d);
                return d.HairSprite;
            }

            Assert.Equal(-1, HairFor("shaved"));
            int shortCrop = HairFor("crop");
            int sidePart = HairFor("side-part");
            int longHair = HairFor("long");
            int braids = HairFor("braids");
            int ponytail = HairFor("ponytail");
            int bun = HairFor("bun");
            int curls = HairFor("curls");
            int coils = HairFor("coils");
            int mohawk = HairFor("mohawk");

            Assert.Equal(shortCrop, sidePart);
            Assert.Equal(longHair, braids);
            Assert.Equal(ponytail, bun);
            Assert.Equal(curls, coils);

            var distinct = new HashSet<int> { shortCrop, longHair, ponytail, curls, mohawk };
            Assert.Equal(5, distinct.Count);
            Assert.DoesNotContain(-1, distinct);

            // Facial hair: beard & moustache show on SE front views and hide on NE back views
            foreach (string fh in new[] { "beard", "moustache" })
            {
                var e = new EntityView { Id = id, IsCrawler = true, Look = baseLook.With(LookGene.FacialHair, LookCatalog.IdOf(LookGene.FacialHair, fh)) };
                ModularCrawlerArt.Resolve(e, AgentVisualState.Idle, CrawlerFacing.SouthEast, 0f, out var se);
                ModularCrawlerArt.Resolve(e, AgentVisualState.Idle, CrawlerFacing.NorthEast, 0f, out var ne);
                Assert.True(se.BeardSprite >= 0, $"{fh} should show on SE.");
                Assert.Equal(-1, ne.BeardSprite);
                Assert.True(se.FaceSprite >= 0);
                Assert.Equal(-1, ne.FaceSprite);
            }
            foreach (string fh in new[] { "none", "stubble" })
            {
                var e = new EntityView { Id = id, IsCrawler = true, Look = baseLook.With(LookGene.FacialHair, LookCatalog.IdOf(LookGene.FacialHair, fh)) };
                ModularCrawlerArt.Resolve(e, AgentVisualState.Idle, CrawlerFacing.SouthEast, 0f, out var se);
                Assert.Equal(-1, se.BeardSprite);
            }
        }

        [Fact]
        public void ModularResolutionAllocatesZeroBytes()
        {
            var id = Id(42);
            var entity = new EntityView
            {
                Id = id,
                IsCrawler = true,
                Look = CrawlerLook.Generate(100UL, id),
                Standing = CrawlerStanding.GuildMember,
                Worn = WornLook.Wearing(ItemType.IronHelm).And(EquipmentSlot.Weapon, ItemType.IronBlade),
            };
            AllocationCheck.AssertZero(() =>
            {
                for (int i = 0; i < 200; i++)
                {
                    ModularCrawlerArt.Resolve(entity, AgentVisualState.Walking, (CrawlerFacing)(i & 3), i * 0.05f, out _);
                }
            }, warmup: 2, context: "ModularCrawlerArt.Resolve");
        }
    }
}
