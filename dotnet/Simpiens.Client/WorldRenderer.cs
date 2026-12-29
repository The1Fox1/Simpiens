using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;

namespace Simpiens.Client
{
    /// <summary>
    /// Draws a sorted <see cref="DrawList"/> through a <see cref="View"/> (Epic CLIENT). The list is already in draw order,
    /// so each batch draws in submission order (<see cref="SpriteSortMode.Deferred"/>) and never sorts by depth itself;
    /// a new batch starts only when the sheet changes, with that sheet's sampling (point for pixel art, linear for the
    /// fog). Colours are not premultiplied. Sprites turn about their pivot.
    /// <para>
    /// A silhouette (<see cref="DrawItem.Silhouette"/>: the red coat over a hurt crawler, Epic 10 Part 2, S3, D71) is drawn
    /// through the stock <see cref="BasicEffect"/> with its fog forced to 100% (<c>FogStart == FogEnd</c>): the fog
    /// replaces each texel's colour with the fog's and keeps its alpha, so the sprite's shape is filled flat with the item's
    /// colour, with no shader of our own, in KNI and MonoGame alike. The effect writes premultiplied colour, so its batch
    /// blends premultiplied. A silhouette starts a batch of its own, as a change of sheet does.
    /// </para>
    /// </summary>
    public sealed class WorldRenderer : System.IDisposable
    {
        /// <summary>
        /// Screen pixels every point-sampled quad is shifted by, right and down (graphics V3.1, epic F12). At an in-between
        /// scale a pixel's centre can land exactly on a texel's edge, and then float rounding, down to the atlas's width,
        /// picks the texel: the picture changed when the atlas did. Shifted, the centre is decided by geometry. At a whole
        /// scale it changes nothing (a centre is half a texel from any edge). Not a binary fraction, so a zoom step can't
        /// line an edge up with it; large enough to survive a GPU's 8-bit sub-pixel rasterizer at the closest zoom.
        /// </summary>
        public const float SampleBias = 0.13f;

        private readonly SpriteBatch _batch;
        private readonly SpriteAtlas[] _sheets;
        private readonly BasicEffect _silhouette;
        private readonly BlendState _multiplyBlend;
        private readonly BlendState _lightAddBlend;
        private readonly RasterizerState _scissorRasterizer;
        private RenderTarget2D _lightmap;

        /// <param name="sheets">One atlas per <see cref="DrawSheet"/>, by its value.</param>
        public WorldRenderer(SpriteBatch batch, SpriteAtlas[] sheets)
        {
            _batch = batch;
            _sheets = sheets;
            _silhouette = new BasicEffect(batch.GraphicsDevice)
            {
                TextureEnabled = true,
                VertexColorEnabled = true,
                LightingEnabled = false,
                FogEnabled = true,
                FogStart = 0f,
                FogEnd = 0f, // start and end alike: everything is wholly fogged
            };
            _multiplyBlend = new BlendState
            {
                ColorSourceBlend = Blend.DestinationColor,
                ColorDestinationBlend = Blend.Zero,
                ColorBlendFunction = BlendFunction.Add,
                AlphaSourceBlend = Blend.Zero,
                AlphaDestinationBlend = Blend.One,
                AlphaBlendFunction = BlendFunction.Add,
            };
            _lightAddBlend = new BlendState
            {
                ColorSourceBlend = Blend.SourceAlpha,
                ColorDestinationBlend = Blend.One,
                ColorBlendFunction = BlendFunction.Add,
                AlphaSourceBlend = Blend.Zero,
                AlphaDestinationBlend = Blend.One,
                AlphaBlendFunction = BlendFunction.Add,
            };
            _scissorRasterizer = new RasterizerState
            {
                CullMode = CullMode.None,
                ScissorTestEnable = true,
            };
        }

        /// <summary>
        /// Renders all <see cref="DrawRole.Light"/> items additively over <paramref name="ambient"/> into a half-resolution 2D
        /// lightmap target, then restores <paramref name="destination"/> (Epic ATMOSPHERE, ATM-1).
        /// </summary>
        public void PrepareLightmap(DrawList items, in View camera, Rgba32 ambient, int width, int height, RenderTarget2D destination)
        {
            if (width <= 0 || height <= 0) return;
            var device = _batch.GraphicsDevice;
            int mapW = System.Math.Max(1, width / 2);
            int mapH = System.Math.Max(1, height / 2);
            if (_lightmap == null || _lightmap.IsDisposed || _lightmap.Width != mapW || _lightmap.Height != mapH)
            {
                _lightmap?.Dispose();
                _lightmap = new RenderTarget2D(device, mapW, mapH, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);
            }

            device.SetRenderTarget(_lightmap);
            try
            {
                device.Clear(new Color(ambient.R, ambient.G, ambient.B, (byte)255));

                var scale = Matrix.CreateScale((float)mapW / width, (float)mapH / height, 1f);
                var transform = ToMatrix(camera.FloorToScreen()) * scale;
                bool opened = false;
                for (int i = 0; i < items.Count; i++)
                {
                    ref readonly var item = ref items[i];
                    if (DrawSortKey.Role(item.SortKey) != DrawRole.Light) continue;
                    if (!opened)
                    {
                        _batch.Begin(SpriteSortMode.Deferred, _lightAddBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, transform);
                        opened = true;
                    }
                    var atlas = _sheets[(int)item.Sheet];
                    var source = atlas.Source(item.SpriteIndex);
                    var size = new Vector2(item.Width / source.Width, item.Height / source.Height);
                    byte a = (byte)System.Math.Clamp((int)(item.Tint.A * 1.9f), 0, 255);
                    _batch.Draw(atlas.Texture, new Vector2(item.X - item.Width * 0.5f, item.Y - item.Height * 0.5f), source,
                        new Color(item.Tint.R, item.Tint.G, item.Tint.B, a), 0f, Vector2.Zero, size, SpriteEffects.FlipVertically, 0f);
                }
                if (opened) _batch.End();
            }
            finally
            {
                device.SetRenderTarget(destination);
            }
        }

        public void Draw(DrawList items, in View camera, bool hasLightmap = false, Rectangle? scissor = null)
        {
            var device = _batch.GraphicsDevice;
            var prevScissor = device.ScissorRectangle;
            var rasterizer = scissor.HasValue ? _scissorRasterizer : RasterizerState.CullNone;
            if (scissor.HasValue) device.ScissorRectangle = scissor.Value;
            try
            {
                int open = -1;
                bool openOnFloor = false, openSilhouette = false, openAdditive = false;
                Rgba32 openFill = default;
                var floorToScreen = ToMatrix(camera.FloorToScreen());
                for (int i = 0; i < items.Count; i++)
                {
                    ref readonly var item = ref items[i];
                    var role = hasLightmap ? DrawSortKey.Role(item.SortKey) : DrawRole.Floor;
                    if (hasLightmap && role == DrawRole.Night && _lightmap != null && !_lightmap.IsDisposed)
                    {
                        if (open >= 0) { _batch.End(); open = -1; }
                        _batch.Begin(SpriteSortMode.Deferred, _multiplyBlend, SamplerState.LinearClamp, DepthStencilState.None, rasterizer, null, Matrix.Identity);
                        _batch.Draw(_lightmap, new Rectangle(0, 0, camera.ViewportWidth, camera.ViewportHeight), Color.White);
                        _batch.End();
                        continue;
                    }

                    bool additive = hasLightmap && (role == DrawRole.Light || role == DrawRole.Emissive);
                    byte alpha = item.Tint.A;
                    if (hasLightmap && role == DrawRole.Light)
                    {
                        alpha = (byte)System.Math.Clamp((int)(item.Tint.A * 0.22f), 0, 255);
                        if (alpha == 0) continue;
                    }

                    int sheet = (int)item.Sheet;
                    bool fill = item.Silhouette;
                    if (sheet != open || item.OnFloor != openOnFloor || fill != openSilhouette || additive != openAdditive || (fill && !SameColour(item.Tint, openFill)))
                    {
                        if (open >= 0) _batch.End();
                        // What lies on the floor is drawn in floor units under the view's transform (M3 design D6)
                        var transform = item.OnFloor ? floorToScreen : Matrix.Identity;
                        if (fill)
                        {
                            Silhouette(transform, item.Tint);
                            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, _sheets[sheet].Sampling, DepthStencilState.None, rasterizer, _silhouette, transform);
                        }
                        else
                        {
                            var blend = additive ? _lightAddBlend : BlendState.NonPremultiplied;
                            _batch.Begin(SpriteSortMode.Deferred, blend, _sheets[sheet].Sampling, DepthStencilState.None, rasterizer, null, transform);
                        }
                        open = sheet;
                        openOnFloor = item.OnFloor;
                        openSilhouette = fill;
                        openAdditive = additive;
                        openFill = item.Tint;
                    }

                    var atlas = _sheets[sheet];
                    var source = atlas.Source(item.SpriteIndex);
                    if (item.OnFloor)
                    {
                        // From the rectangle's near corner up its height; flipped so the texture's top row lies along its far edge
                        var size = new Vector2(item.Width / source.Width, item.Height / source.Height);
                        _batch.Draw(atlas.Texture, new Vector2(item.X - item.Width * 0.5f, item.Y - item.Height * 0.5f), source,
                            new Color(item.Tint.R, item.Tint.G, item.Tint.B, alpha), 0f, Vector2.Zero, size, SpriteEffects.FlipVertically, 0f);
                        continue;
                    }
                    var quad = ScreenQuad.Of(item, camera);
                    var scale = new Vector2(quad.Width / source.Width, quad.Height / source.Height);
                    var origin = new Vector2(source.Width * item.PivotX, source.Height * item.PivotY);
                    var tint = new Color(item.Tint.R, item.Tint.G, item.Tint.B, alpha);
                    // World rotation is counter-clockwise with y up; on screen (y down) that is a negative angle
                    _batch.Draw(atlas.Texture, new Vector2(quad.Anchor.X + SampleBias, quad.Anchor.Y + SampleBias), source, tint, -item.Rotation, origin, scale, item.FlipX ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
                }
                if (open >= 0) _batch.End();
            }
            finally
            {
                if (scissor.HasValue) device.ScissorRectangle = prevScissor;
            }
        }

        /// <summary>
        /// Readies the silhouette effect for a batch in <paramref name="colour"/>, under <paramref name="transform"/>. A custom
        /// effect takes the place of the batch's own vertex shader, so it is given the batch's projection: the viewport's
        /// pixels, y down, as <c>SpriteBatch</c> sets for its own.
        /// </summary>
        private void Silhouette(in Matrix transform, Rgba32 colour)
        {
            var viewport = _batch.GraphicsDevice.Viewport;
            _silhouette.World = Matrix.Identity;
            _silhouette.View = transform;
            _silhouette.Projection = Matrix.CreateOrthographicOffCenter(0f, viewport.Width, viewport.Height, 0f, 0f, -1f);
            _silhouette.FogColor = new Vector3(colour.R / 255f, colour.G / 255f, colour.B / 255f);
        }

        public void Dispose()
        {
            _silhouette.Dispose();
            _multiplyBlend.Dispose();
            _lightAddBlend.Dispose();
            _scissorRasterizer.Dispose();
            _lightmap?.Dispose();
        }

        private static bool SameColour(Rgba32 a, Rgba32 b) => a.R == b.R && a.G == b.G && a.B == b.B;

        /// <summary>The engine-free affine as XNA's row-vector matrix: <c>[x y 0 1] M</c>.</summary>
        private static Matrix ToMatrix(in Affine2 a)
            => new Matrix(a.XX, a.YX, 0f, 0f, a.XY, a.YY, 0f, 0f, 0f, 0f, 1f, 0f, a.OffsetX, a.OffsetY, 0f, 1f);

        private static readonly int LabelPillSprite = SpriteSheets.Night.IndexOf(NightSprites.Shade);
        private static readonly Color HazardPillBack = new Color(14, 12, 18, 175);

        /// <summary>Draws compact dark translucent backing pills behind visible hazard labels (Epic ATMOSPHERE, ATM-3).</summary>
        public void DrawLabelPills(List<MapLabelLayout.PlacedLabel> placed)
        {
            if (placed == null || placed.Count == 0) return;
            bool opened = false;
            var atlas = _sheets[(int)DrawSheet.Night];
            var source = atlas.Source(LabelPillSprite);
            for (int i = 0; i < placed.Count; i++)
            {
                var p = placed[i];
                if (!p.Shown || p.Kind != LabelKind.Hazard) continue;
                if (!opened)
                {
                    _batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
                    opened = true;
                }
                byte pillAlpha = (byte)(HazardPillBack.A * p.Alpha / 255);
                if (pillAlpha == 0) continue;
                _batch.Draw(atlas.Texture, new Rectangle(p.X - 4, p.Y - 2, p.Width + 8, p.Height + 4), source,
                    new Color(HazardPillBack.R, HazardPillBack.G, HazardPillBack.B, pillAlpha));
            }
            if (opened) _batch.End();
        }

        /// <summary>
        /// Draws the map's text over it, in screen space: every glyph 1:1 at its whole-pixel place, point-sampled, a batch
        /// per page in the order given (shadows were written before their text).
        /// </summary>
        public void DrawGlyphs(List<ScreenGlyph> glyphs, FontAtlases atlases)
        {
            Texture2D open = null;
            for (int i = 0; i < glyphs.Count; i++)
            {
                var glyph = glyphs[i];
                var page = atlases.Page(glyph.Page);
                if (!ReferenceEquals(page, open))
                {
                    if (open != null) _batch.End();
                    _batch.Begin(SpriteSortMode.Deferred, BlendState.NonPremultiplied, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
                    open = page;
                }
                _batch.Draw(page, new Rectangle(glyph.X, glyph.Y, glyph.Width, glyph.Height), new Rectangle(glyph.SourceX, glyph.SourceY, glyph.Width, glyph.Height),
                    new Color(glyph.Color.R, glyph.Color.G, glyph.Color.B, glyph.Color.A));
            }
            if (open != null) _batch.End();
        }
    }
}
