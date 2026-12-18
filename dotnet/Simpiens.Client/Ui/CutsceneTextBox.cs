using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Gum.GueDeriving;
using Simpiens.Presentation;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// A cutscene's text box (M3 design D9), Fire Emblem style: a dark panel with the speaker's name on top and the line
    /// below it, appearing letter by letter. It sits wherever its screen puts it each frame (the letterbox's bottom for a
    /// hard cutscene, the window's bottom for a dynamic one), in baked Inter 16, drawn 1:1. A speaker with a face shows
    /// its portrait on the left (Epic UI-Beta B3, D9), at the size of the atlas's cell it is given.
    /// </summary>
    public sealed class CutsceneTextBox
    {
        public CutsceneTextBox(string name)
        {
            Root = new ContainerRuntime { Name = name, Visible = false };
            UiParts.AddFrame(Root);
            Face = new SpriteRuntime
            {
                TextureAddress = TextureAddress.Custom,
                WidthUnits = DimensionUnitType.Absolute,
                HeightUnits = DimensionUnitType.Absolute,
                X = FaceMargin,
                Y = FaceMargin,
                Visible = false,
            };
            Root.Children.Add(Face);
            var column = UiParts.Column(6f);
            _column = column;
            column.HasEvents = false; // a click lands on the box itself
            column.X = 14f;
            column.Y = 10f;
            column.WidthUnits = DimensionUnitType.RelativeToParent;
            column.Width = -28f;
            Speaker = UiParts.Text(string.Empty, UiStyle.Accent, UiText.Speaker);
            column.Children.Add(Speaker);
            Line = UiParts.Text(string.Empty, UiStyle.Text, UiText.Dialogue);
            Line.WidthUnits = DimensionUnitType.RelativeToParent;
            Line.Width = 0f;
            column.Children.Add(Line);
            Root.Children.Add(column);
        }

        private const float FaceMargin = 11f;
        private readonly ContainerRuntime _column;
        private Rectangle _faceShown;
        private float _fitWidth, _fitMinHeight, _fitFaceHeight, _fitColumnX, _fitCachedHeight;
        private bool _fitFaceVisible;
        private string _fitSpeaker, _fitLine;

        public ContainerRuntime Root { get; }
        public TextRuntime Speaker { get; }
        public TextRuntime Line { get; }

        /// <summary>The speaker's portrait, drawn 1:1 from its cell; hidden for a speaker with no face.</summary>
        public SpriteRuntime Face { get; }

        /// <summary>Shows <paramref name="source"/> of <paramref name="texture"/> as the speaker's face, 1:1, the text beside it; null hides it.</summary>
        public void ShowFace(Microsoft.Xna.Framework.Graphics.Texture2D texture, Rectangle source)
        {
            bool shown = texture != null;
            float columnX = shown ? FaceMargin + source.Width + 10f : 14f;
            if (Face.Visible != shown) Face.Visible = shown;
            if (_column.X != columnX)
            {
                _column.X = columnX;
                _column.Width = -(columnX + 14f);
            }
            if (!shown) return;
            if (Face.Width != source.Width)
            {
                Face.Width = source.Width;
                Face.Height = source.Height;
            }
            if (!ReferenceEquals(Face.Texture, texture)) Face.Texture = texture;
            if (source != _faceShown) Face.SourceRectangle = _faceShown = source;
        }

        /// <summary>Measures the box height needed to show <paramref name="line"/> under <paramref name="speaker"/> without clipping (Epic UI-6, UI6-1).</summary>
        public float FitHeight(float width, float minHeight, string speaker, string line)
        {
            speaker ??= string.Empty;
            line ??= string.Empty;
            float faceHeight = Face.Visible ? FaceMargin * 2f + Face.Height : 0f;
            float columnX = _column.X;
            if (_fitCachedHeight > 0f && width == _fitWidth && minHeight == _fitMinHeight
                && Face.Visible == _fitFaceVisible && faceHeight == _fitFaceHeight && columnX == _fitColumnX
                && string.Equals(speaker, _fitSpeaker, System.StringComparison.Ordinal)
                && string.Equals(line, _fitLine, System.StringComparison.Ordinal))
            {
                return _fitCachedHeight;
            }
            bool wasVisible = Root.Visible;
            int? prevMaxLetters = Line.MaxLettersToShow;
            if (!wasVisible) Root.Visible = true;
            Line.MaxLettersToShow = null;
            Root.Width = width;
            UiParts.SetText(Speaker, speaker);
            UiParts.SetText(Line, line);
            Root.UpdateLayout();
            float textHeight = _column.Y + Speaker.AbsoluteHeight + 6f + Line.AbsoluteHeight + 12f;
            Line.MaxLettersToShow = prevMaxLetters;
            if (!wasVisible) Root.Visible = false;
            _fitWidth = width;
            _fitMinHeight = minHeight;
            _fitFaceVisible = Face.Visible;
            _fitFaceHeight = faceHeight;
            _fitColumnX = columnX;
            _fitSpeaker = speaker;
            _fitLine = line;
            _fitCachedHeight = System.MathF.Max(minHeight, System.MathF.Max(textHeight, faceHeight));
            return _fitCachedHeight;
        }

        /// <summary>Places the box (screen pixels) and shows <paramref name="lettersShown"/> letters of <paramref name="line"/> under <paramref name="speaker"/>.</summary>
        public void Show(float x, float y, float width, float height, string speaker, string line, int lettersShown)
        {
            Root.Visible = true;
            Root.X = x;
            Root.Y = y;
            Root.Width = width;
            Root.Height = height;
            UiParts.SetText(Speaker, speaker ?? string.Empty);
            UiParts.SetText(Line, line ?? string.Empty);
            Line.MaxLettersToShow = lettersShown;
        }

        public void Hide() => Root.Visible = false;

        public bool Shown => Root.Visible;
    }
}
