using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The living floor's review sheet (Epic PLACES plan 4, phase L): a row per ground kind, its tile's variants magnified, then a walled room
    /// of it dressed by <see cref="DressingLayer"/> itself and laid in isometric, as the client draws it. Written on every run to
    /// render-output/dressing-sheet.png (container-output/render-output/ from the pinned image), for a look before the dressing's art is
    /// pinned, and for the producer's look (L.0).
    /// </summary>
    public class DressingReviewTests
    {
        private const int Room = 10, Gap = 4, Margin = 16, VariantScale = 3, RoomScale = 2;
        private static readonly Rgba32 Background = new Rgba32(22, 24, 30), TitleColour = new Rgba32(250, 204, 21), NameColour = new Rgba32(226, 232, 240);

        /// <summary>A map of one walled room a ground kind, side by side, each its own zone; the swatch every row is dressed from.</summary>
        internal static MapDefinition SwatchMap()
        {
            var kinds = GroundSprites.Kinds;
            float width = kinds.Count * (Room + Gap);
            var b = new MapDefinitionBuilder("Dressing Swatches", new RectF(-1f, -1f, width + 2f, Room + 2f));
            for (int k = 0; k < kinds.Count; k++)
            {
                float x0 = k * (Room + Gap);
                b.WallRun(new Vec2(x0, 0f), new Vec2(x0 + Room, 0f))
                 .WallRun(new Vec2(x0, Room), new Vec2(x0 + Room, Room))
                 .WallRun(new Vec2(x0, 0f), new Vec2(x0, Room))
                 .WallRun(new Vec2(x0 + Room, 0f), new Vec2(x0 + Room, Room));
                b.Sector((byte)(k + 1), kinds[k].ToString(), "A swatch.", new RectF(x0, 0f, Room, Room));
                b.Ground((byte)(k + 1), kinds[k]);
            }
            return b.Build();
        }

        [Fact]
        public void WriteTheDressingSheet()
        {
            var fonts = FontLibrary.LoadFrom(AppContext.BaseDirectory);
            var names = fonts[FontSet.Regular(10)];
            var titles = fonts[FontSet.Bold(12)];
            var catalog = IsometricArtTable.Catalog;
            var map = SwatchMap();
            var dressing = DressingLayer.Build(MapTileLayer.Build(map), everyKind: true); // every ground's scatter, live or under review
            dressing.Resolve(catalog);
            var tiles = dressing.Tiles;

            const int tileW = IsometricSprites.TileWidth, tileH = IsometricSprites.TileHeight;
            int roomWidth = (Room + 1) * tileW * RoomScale, roomHeight = (Room + 1) * tileH * RoomScale + IsometricSprites.WallRise * RoomScale;
            int variantsWidth = GroundSprites.Variants * (tileW * VariantScale + 8);
            int rowHeight = titles.LineHeight + 6 + Math.Max(roomHeight, tileH * VariantScale + names.LineHeight + 8) + Margin;
            var canvas = new ReviewCanvas(Margin * 3 + variantsWidth + roomWidth, Margin + rowHeight * GroundSprites.Kinds.Count, Background);

            for (int k = 0; k < GroundSprites.Kinds.Count; k++)
            {
                var kind = GroundSprites.Kinds[k];
                int top = Margin + k * rowHeight;
                canvas.Write(titles, kind.ToString(), Margin, top, TitleColour);
                int y = top + titles.LineHeight + 6;
                for (int v = 0; v < GroundSprites.Variants; v++)
                {
                    var sprite = Sprite(catalog, catalog.Id(ArtKeys.Ground(kind, v)));
                    int x = Margin + v * (tileW * VariantScale + 8);
                    canvas.Blit(sprite, x, y, VariantScale);
                    canvas.Write(names, v < GroundSprites.PlainVariants ? $"plain {v}" : $"featured {v}", x, y + tileH * VariantScale + 4, NameColour);
                }

                // The room, as the client lays it: each floor cell's diamond, back to front
                int left = Margin * 2 + variantsWidth + Room * tileW / 2 * RoomScale, roomTop = y + IsometricSprites.WallRise * RoomScale;
                float x0 = k * (Room + Gap);
                var cells = new List<(int Index, int Cx, int Cy)>();
                for (int i = 0; i < tiles.Tiles.Count; i++)
                {
                    var tile = tiles.Tiles[i];
                    var centre = tiles.CellCentre(tile.X, tile.Y);
                    if (dressing.GroundOf(i) != kind || centre.X < x0 || centre.X > x0 + Room) continue; // the room's own floor
                    cells.Add((i, (int)SimMath.Round(centre.X - x0), (int)SimMath.Round(centre.Y)));
                }
                var at = cells.ToDictionary(c => c.Index, c => (c.Cx, c.Cy));
                void Lay(int index, PixelSprite sprite, Rgba32 tint, bool flip)
                {
                    var (cx, cy) = at[index];
                    int sx = left + ((cx - cy) * tileW / 2 - tileW / 2) * RoomScale, sy = roomTop + ((cx + cy) * tileH / 2 - tileH / 2) * RoomScale; // world +x and +y both run down the screen
                    canvas.Blit(Tinted(sprite, tint, flip), sprite.Width, sprite.Height, sx, sy, RoomScale);
                }
                foreach (var (index, _, _) in cells.OrderBy(c => c.Cx + c.Cy).ThenBy(c => c.Cx)) Lay(index, Sprite(catalog, dressing.Art(index)), dressing.Tint(index), dressing.Flip(index));

                // The room's walls (L.5), as the cutaway draws them: those behind the floor standing, those in front of it cut to stubs
                var walls = new List<(int Index, int Cx, int Cy)>();
                for (int i = 0; i < tiles.Tiles.Count; i++)
                {
                    var tile = tiles.Tiles[i];
                    var centre = tiles.CellCentre(tile.X, tile.Y);
                    if (tile.Kind != TileKind.Wall || centre.X < x0 - 0.1f || centre.X > x0 + Room + 0.1f || centre.Y < -0.1f || centre.Y > Room + 0.1f) continue;
                    walls.Add((i, (int)SimMath.Round(centre.X - x0), (int)SimMath.Round(centre.Y)));
                }
                foreach (var (index, cx, cy) in walls.OrderBy(w => w.Cx + w.Cy).ThenBy(w => w.Cx))
                {
                    bool stands = cx == 0 || cy == 0; // behind the room: world -x and -y lie up the screen
                    var sprite = Sprite(catalog, stands ? dressing.Art(index) : dressing.Low(index));
                    int rise = stands ? IsometricSprites.WallRise : IsometricSprites.LowWallRise;
                    int sx = left + ((cx - cy) * tileW / 2 - tileW / 2) * RoomScale, sy = roomTop + ((cx + cy) * tileH / 2 - tileH / 2 - rise) * RoomScale;
                    canvas.Blit(sprite, sx, sy, RoomScale);
                }
                foreach (var foot in dressing.Shadows) // the walls' foot shadows (L.2)
                    if (at.ContainsKey(foot.Tile)) Lay(foot.Tile, Sprite(catalog, catalog.Id(ArtKeys.WallFoot(foot.Side))), new Rgba32(255, 255, 255, 255), false);

                // The scatter (L.4): what lies first, then what stands, back to front, each where the client puts it
                void Put(ScatterPiece piece)
                {
                    var sprite = ScatterSprites.Get(piece.Kind, piece.Class, piece.Variant);
                    bool stands = ScatterSprites.LookOf(piece.Kind, piece.Class).Value.Stands;
                    float wx = piece.At.X - x0, wy = piece.At.Y;
                    int px = left + (int)SimMath.Round((wx - wy) * tileW / 2 * RoomScale), py = roomTop + (int)SimMath.Round((wx + wy) * tileH / 2 * RoomScale);
                    int top = py - (int)((stands ? sprite.Height - 0.5f : sprite.Height * 0.5f) * RoomScale), leftEdge = px - sprite.Width * RoomScale / 2;
                    canvas.Blit(Tinted(sprite, new Rgba32(255, 255, 255, 255), piece.Flip), sprite.Width, sprite.Height, leftEdge, top, RoomScale);
                }
                var mine = dressing.Pieces.Where(p => p.Kind == kind && p.At.X > x0 && p.At.X < x0 + Room).ToList();
                foreach (var piece in mine.Where(p => !ScatterSprites.LookOf(p.Kind, p.Class).Value.Stands)) Put(piece);
                foreach (var piece in mine.Where(p => ScatterSprites.LookOf(p.Kind, p.Class).Value.Stands).OrderBy(p => p.At.X + p.At.Y)) Put(piece);
            }
            canvas.Save("dressing-sheet.png");
        }

        /// <summary>
        /// Floor 1's clear mask (L.3), top-down, 8 pixels a cell: the zones' free ground in its ground's colour, clear cells darkened, the walk
        /// lines in amber, doorways in white. Written as render-output/clear-mask.png, to see where the scatter may lie.
        /// </summary>
        [Fact]
        public void WriteTheClearMask()
        {
            const int cell = 8;
            var dressing = DressingLayer.Build(MapTileLayer.Build(Simpiens.Core.Session.Layouts.Floor1Layout.Definition));
            var tiles = dressing.Tiles;
            var mask = dressing.Clear;
            int minX = tiles.Tiles.Min(t => t.X), maxX = tiles.Tiles.Max(t => t.X), minY = tiles.Tiles.Min(t => t.Y), maxY = tiles.Tiles.Max(t => t.Y);
            var canvas = new ReviewCanvas((maxX - minX + 1) * cell, (maxY - minY + 1) * cell, Background);
            var doorways = mask.Doorways.ToHashSet();
            for (int i = 0; i < tiles.Tiles.Count; i++)
            {
                var tile = tiles.Tiles[i];
                Rgba32 colour;
                if (tile.Kind != TileKind.Floor) colour = new Rgba32(70, 74, 84);
                else if (doorways.Contains((tile.X, tile.Y))) colour = new Rgba32(240, 240, 240);
                else if (mask.Wear(tile.X, tile.Y) == 2) colour = new Rgba32(240, 170, 40);
                else
                {
                    var ground = dressing.GroundOf(i);
                    colour = ground == GroundKind.None ? new Rgba32(60, 50, 50) : GroundSprites.LookOf(ground).Base;
                    if (mask.IsClear(tile.X, tile.Y)) colour = DressingKit.Scale(colour, 45);
                }
                var block = Enumerable.Repeat(colour, cell * cell).ToArray();
                canvas.Blit(block, cell, cell, (tile.X - minX) * cell, (maxY - tile.Y) * cell, 1); // north up
            }
            canvas.Save("clear-mask.png");
        }

        /// <summary>The pixels of the sprite <paramref name="id"/> is drawn with in <paramref name="catalog"/>.</summary>
        internal static PixelSprite Sprite(ArtCatalog catalog, ArtId id)
        {
            var piece = catalog.Piece(id, 0f);
            return SpriteSheets.Contents(piece.Sheet)[piece.Sprite];
        }

        /// <summary><paramref name="sprite"/>'s pixels times <paramref name="tint"/>, as the renderer tints them, mirrored when <paramref name="flip"/>.</summary>
        internal static Rgba32[] Tinted(PixelSprite sprite, Rgba32 tint, bool flip)
        {
            var pixels = new Rgba32[sprite.Pixels.Length];
            for (int y = 0; y < sprite.Height; y++)
                for (int x = 0; x < sprite.Width; x++)
                {
                    var p = sprite.Pixels[y * sprite.Width + (flip ? sprite.Width - 1 - x : x)];
                    pixels[y * sprite.Width + x] = new Rgba32((byte)(p.R * tint.R / 255), (byte)(p.G * tint.G / 255), (byte)(p.B * tint.B / 255), (byte)(p.A * tint.A / 255));
                }
            return pixels;
        }
    }
}
