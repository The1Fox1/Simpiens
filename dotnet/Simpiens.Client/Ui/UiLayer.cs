using Gum;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Simpiens.Diagnostics;
using ZLogger;

namespace Simpiens.Client.Ui
{
    /// <summary>
    /// The dashboard's layer (Epic CLIENT M2): Gum, drawn over the map. Gum keeps its state in statics, so one game at a
    /// time owns it: the game that initialized it last (tests run many games in one process). A game that no longer
    /// owns it skips its UI.
    /// </summary>
    public sealed class UiLayer
    {
        public const float MinLogicalWidth = 1280f;
        public const float MinLogicalHeight = 720f;

        private static UiLayer _owner;
        private static bool _gumErrorsLogged;
        private readonly Game _game;

        public UiLayer(Game game) => _game = game;

        /// <summary>Gum's cursor, fed from the game's input frame (review U1): Gum never reads the mouse itself.</summary>
        public ClientCursor Cursor { get; } = new ClientCursor();

        /// <summary>True while this game's UI is the one Gum shows.</summary>
        public bool IsOwner => ReferenceEquals(_owner, this);

        /// <summary>The player's requested UI scale preset (100/115/125/150).</summary>
        public int RequestedScalePercent { get; private set; } = 100;

        /// <summary>The UI scale actually applied after clamping to keep at least 1280x720 logical units.</summary>
        public int AppliedScalePercent { get; private set; } = 100;

        /// <summary>Applied scale multiplier (e.g., 1.0f, 1.25f, 1.5f).</summary>
        public float Scale => AppliedScalePercent / 100f;

        /// <summary>The whole window. It lets clicks through: only the controls in it take them.</summary>
        public InteractiveGue Root => GumService.Default.Root;

        /// <summary>Returns the largest scale preset &lt;= requested that keeps at least 1280x720 logical canvas.</summary>
        public static int ClampUiScalePercent(int requestedPercent, int windowWidth, int windowHeight)
        {
            int normalized = ClientSettings.NormalizeUiScale(requestedPercent);
            if (windowWidth <= 0 || windowHeight <= 0) return 100;
            float maxZoom = System.MathF.Min(windowWidth / MinLogicalWidth, windowHeight / MinLogicalHeight);
            int best = ClientSettings.UiScalePresets[0];
            for (int i = 0; i < ClientSettings.UiScalePresets.Length; i++)
            {
                int preset = ClientSettings.UiScalePresets[i];
                if (preset <= normalized && preset / 100f <= maxZoom + 0.001f) best = preset;
            }
            return best;
        }

        /// <summary>
        /// Starts Gum for this game (taking it over from another game, if one had it), its controls drawn from
        /// <paramref name="kit"/> (the game's icon atlas; null keeps Gum's look).
        /// </summary>
        public void Initialize(IconAtlas kit = null, int uiScalePercent = 100)
        {
            if (GumService.Default.IsInitialized) GumService.Default.Uninitialize();
            GumService.Default.Initialize(_game, Gum.Forms.DefaultVisualsVersion.V3);
            _owner = this;
            var viewport = _game.GraphicsDevice?.Viewport ?? default;
            ApplyScale(uiScalePercent, viewport.Width, viewport.Height, force: true);
            Gum.Forms.FormsUtilities.SetCursor(Cursor);
            if (!_gumErrorsLogged)
            {
                // A font Gum can't find (or any property it can't apply) is a warning, never a silent fallback
                Gum.Wireframe.CustomSetPropertyOnRenderable.PropertyAssignmentError += message => SimLog.Bootstrap.ZLogWarning($"Gum: {message}");
                _gumErrorsLogged = true;
            }
            UiStyle.Apply(kit);
        }

        /// <summary>Applies Gum canvas zoom via <see cref="GumService.EnableExpandToWindow(float)"/>, clamped safely for the current window size.</summary>
        public void ApplyScale(int requestedPercent, int windowWidth, int windowHeight, bool force = false)
        {
            RequestedScalePercent = ClientSettings.NormalizeUiScale(requestedPercent);
            int applied = ClampUiScalePercent(RequestedScalePercent, windowWidth, windowHeight);
            if (!IsOwner || (!force && applied == AppliedScalePercent)) return;
            AppliedScalePercent = applied;
            GumService.Default.EnableExpandToWindow(applied / 100f);
        }

        /// <summary>
        /// Lays out the UI for the window and handles <paramref name="pointer"/>, the frame's, and the keyboard (Gum skips
        /// its whole update while the game hasn't focus).
        /// </summary>
        public void Update(GameTime gameTime, in Simpiens.Presentation.PointerInput pointer)
        {
            if (!IsOwner) return;
            Cursor.Feed(pointer);
            GumService.Default.Update(gameTime);
        }

        public void Draw()
        {
            if (IsOwner) GumService.Default.Draw();
        }

        /// <summary>The pointer is over a control or a panel that takes clicks: the map ignores it there.</summary>
        public bool PointerOverUi => IsOwner && (Cursor.WindowOver != null || Cursor.WindowPushed != null);

        /// <summary>A control has the keyboard: the camera ignores the keys.</summary>
        public bool HasKeyboardFocus => IsOwner && InteractiveGue.CurrentInputReceiver != null;

        public void Shutdown()
        {
            if (!IsOwner) return;
            GumService.Default.Uninitialize();
            _owner = null;
        }
    }
}
