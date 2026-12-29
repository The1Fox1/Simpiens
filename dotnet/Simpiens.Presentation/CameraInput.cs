namespace Simpiens.Presentation
{
    /// <summary>The pointer this frame: screen pixels from the top-left, buttons held, wheel notches since the last frame.</summary>
    public struct PointerInput
    {
        public Vec2 Position;
        public bool Left;
        public bool Right;
        public bool Middle;
        /// <summary>Positive: scrolled up (zoom in).</summary>
        public int WheelNotches;
        /// <summary>The pointer is over a UI panel: the map ignores it.</summary>
        public bool OverUi;
    }

    /// <summary>
    /// The frame's actions (<see cref="InputAction"/>), from whatever the player pressed: held (the pans) or pressed this
    /// frame (everything else). The client's key bindings fill it from the keyboard; tests set it directly.
    /// </summary>
    public struct KeyInput
    {
        /// <summary>The actions held and newly pressed this frame, each array indexed by <see cref="InputAction"/>.</summary>
        public static KeyInput From(bool[] held, bool[] pressed) => new KeyInput
        {
            Left = held[(int)InputAction.PanLeft],
            Right = held[(int)InputAction.PanRight],
            Up = held[(int)InputAction.PanUp],
            Down = held[(int)InputAction.PanDown],
            HomePressed = pressed[(int)InputAction.Reframe],
            EscapePressed = pressed[(int)InputAction.Close],
            TabPressed = pressed[(int)InputAction.TogglePanels],
            WallStylePressed = pressed[(int)InputAction.WallStyle],
            ViewTogglePressed = pressed[(int)InputAction.ToggleView],
            AdvancePressed = pressed[(int)InputAction.Advance],
            DemoCutscenePressed = pressed[(int)InputAction.DemoCutscene],
            TimingsPressed = pressed[(int)InputAction.Timings],
            PausePressed = pressed[(int)InputAction.Pause],
            SpeedKey = pressed[(int)InputAction.Speed1] ? 1 : pressed[(int)InputAction.Speed2] ? 2 : pressed[(int)InputAction.Speed3] ? 3 : pressed[(int)InputAction.Speed4] ? 4 : 0,
            HelpPressed = pressed[(int)InputAction.Help],
            OpenMerchantPressed = pressed[(int)InputAction.OpenMerchant],
            OpenBountiesPressed = pressed[(int)InputAction.OpenBounties],
            OpenGuildPressed = pressed[(int)InputAction.OpenGuild],
            OpenWorkshopPressed = pressed[(int)InputAction.OpenWorkshop],
            OpenBuildingsPressed = pressed[(int)InputAction.OpenBuildings],
            FollowSelectedPressed = pressed[(int)InputAction.FollowSelected],
            ToggleMutePressed = pressed[(int)InputAction.ToggleMute],
            QuickSavePressed = pressed[(int)InputAction.QuickSave],
            QuickLoadPressed = pressed[(int)InputAction.QuickLoad],
        };

        public bool Left;
        public bool Right;
        public bool Up;
        public bool Down;
        public bool HomePressed;
        public bool EscapePressed;
        /// <summary>Tab this frame: the dashboard's panels (the camera ignores it).</summary>
        public bool TabPressed;
        /// <summary>C this frame: the next wall style (cutaway, full, low; M3 design D7).</summary>
        public bool WallStylePressed;
        /// <summary>V this frame: isometric to top-down and back (M3 design D8).</summary>
        public bool ViewTogglePressed;
        /// <summary>Space or Enter this frame: a cutscene's next line (M3 design D9).</summary>
        public bool AdvancePressed;
        /// <summary>F9 this frame: development builds play the demonstration hard cutscene.</summary>
        public bool DemoCutscenePressed;
        /// <summary>F3 this frame: development builds show or hide the frame's timings.</summary>
        public bool TimingsPressed;
        /// <summary>P this frame: pause or resume the world.</summary>
        public bool PausePressed;
        /// <summary>1 to 4 this frame: the world's speed, the n-th of the header's speeds; 0 when none was pressed.</summary>
        public int SpeedKey;
        /// <summary>F1 this frame: show or hide the key help (Epic UI-Beta B5).</summary>
        public bool HelpPressed;

        public bool OpenMerchantPressed;
        public bool OpenBountiesPressed;
        public bool OpenGuildPressed;
        public bool OpenWorkshopPressed;
        public bool OpenBuildingsPressed;
        public bool FollowSelectedPressed;
        public bool ToggleMutePressed;
        public bool QuickSavePressed;
        public bool QuickLoadPressed;
    }

    /// <summary>
    /// The frame's input, read once per update (review U1): the UI's cursor, the map's controls and the screens all see
    /// the same pointer and actions.
    /// </summary>
    public readonly struct InputFrame
    {
        public InputFrame(in PointerInput pointer, in KeyInput keys)
        {
            Pointer = pointer;
            Keys = keys;
        }

        public PointerInput Pointer { get; }
        public KeyInput Keys { get; }
    }

    /// <summary>What the frame's input asks of the rest of the view.</summary>
    public struct CameraInputResult
    {
        /// <summary>A left click on the map (pressed and released without dragging) at <see cref="ClickScreen"/>, over the floor at <see cref="ClickWorld"/>.</summary>
        public bool Clicked;
        public Vec2 ClickScreen;
        public Vec2 ClickWorld;
        /// <summary>A right click on the map without dragging (opens contextual quick actions, Epic UI-6, UI6-2).</summary>
        public bool RightClicked;
        public Vec2 RightClickScreen;
        public Vec2 RightClickWorld;
        /// <summary>The player moved the camera: stop following the selected crawler.</summary>
        public bool StopFollowing;
    }

    /// <summary>
    /// The player's camera controls (Epic CLIENT M1.4), Unity's <c>CameraController</c> rule for rule, on plain input
    /// snapshots so they're tested without devices:
    /// <list type="bullet">
    /// <item><description>scroll zooms toward the cursor;</description></item>
    /// <item><description>right or middle drag pans;</description></item>
    /// <item><description>WASD or the arrows pan;</description></item>
    /// <item><description>Home reframes the whole map;</description></item>
    /// <item><description>Esc or any pan stops following;</description></item>
    /// <item><description>a left click that doesn't drag selects.</description></item>
    /// </list>
    /// Pointer input over a UI panel is ignored. View only: no simulation state.
    /// </summary>
    public sealed class CameraInput
    {
        /// <summary>One scroll notch zooms in to this fraction of the view (out by its inverse).</summary>
        public const float ZoomStep = 0.85f;
        /// <summary>Keyboard pan speed in view heights per second (so it feels the same at any zoom).</summary>
        public const float KeyPanViewsPerSecond = 0.6f;
        /// <summary>Edge-scroll border thickness in screen pixels when <see cref="EdgeScroll"/> is enabled.</summary>
        public const float EdgeScrollMarginPixels = 16f;
        /// <summary>A press that moves further than this (pixels) before release is a drag, not a click.</summary>
        public const float ClickSlopPixels = 6f;

        private PointerInput _previous;
        private bool _clickArmed, _rightClickArmed;
        private Vec2 _pressPosition, _rightPressPosition;
        private bool _dragArmed, _dragging;
        private Vec2 _dragStart;
        private float _panSpeedScale = 1f;

        /// <summary>Camera pan speed multiplier (0.5x to 2.0x; Epic SHELL, SHL-3, D10).</summary>
        public float PanSpeedScale
        {
            get => _panSpeedScale;
            set => _panSpeedScale = value < 0.5f ? 0.5f : value > 2.0f ? 2.0f : value;
        }

        /// <summary>When true, holding the cursor near the viewport border pans the map (default off; D10).</summary>
        public bool EdgeScroll { get; set; }

        /// <summary>True while right/middle drag panning is active.</summary>
        public bool IsDragging => _dragging;

        public CameraInputResult Update(in PointerInput pointer, in KeyInput keys, float deltaSeconds, CameraRig rig, in View view)
        {
            var result = new CameraInputResult();
            float slopSq = ClickSlopPixels * ClickSlopPixels;

            if (!pointer.OverUi && pointer.WheelNotches != 0)
            {
                var zoomView = view.ViewportWidth > 0 && view.ViewportHeight > 0
                    ? rig.ToUnshakenView(view.ViewportWidth, view.ViewportHeight)
                    : view;
                rig.ZoomStepped(zoomView.ScreenToFloor(pointer.Position), pointer.WheelNotches);
            }

            // A left click (press and release without dragging, starting on the map) selects
            bool leftPressed = pointer.Left && !_previous.Left;
            bool leftReleased = !pointer.Left && _previous.Left;
            if (leftPressed)
            {
                _clickArmed = !pointer.OverUi;
                _pressPosition = pointer.Position;
            }
            else if (_clickArmed && (pointer.Position - _pressPosition).SqrMagnitude > slopSq)
            {
                _clickArmed = false;
            }
            if (leftReleased && _clickArmed)
            {
                _clickArmed = false;
                if (!pointer.OverUi)
                {
                    result.Clicked = true;
                    result.ClickScreen = pointer.Position;
                    result.ClickWorld = view.ScreenToFloor(pointer.Position);
                }
            }

            // A right click without dragging opens the map context menu
            bool rightPressed = pointer.Right && !_previous.Right;
            bool rightReleased = !pointer.Right && _previous.Right;
            if (rightPressed)
            {
                _rightClickArmed = !pointer.OverUi;
                _rightPressPosition = pointer.Position;
            }
            else if (_rightClickArmed && (pointer.Position - _rightPressPosition).SqrMagnitude > slopSq)
            {
                _rightClickArmed = false;
            }
            if (rightReleased && _rightClickArmed)
            {
                _rightClickArmed = false;
                if (!pointer.OverUi)
                {
                    result.RightClicked = true;
                    result.RightClickScreen = pointer.Position;
                    result.RightClickWorld = view.ScreenToFloor(pointer.Position);
                }
            }

            bool panHeld = pointer.Right || pointer.Middle;
            bool middlePressed = pointer.Middle && !_previous.Middle;
            if (!panHeld)
            {
                _dragArmed = false;
                _dragging = false;
            }
            else if (!_dragging)
            {
                if (!pointer.OverUi && (rightPressed || middlePressed))
                {
                    _dragArmed = true;
                    _dragStart = pointer.Position;
                }
                if (_dragArmed && (pointer.Middle || (pointer.Position - _dragStart).SqrMagnitude > slopSq))
                {
                    _dragging = true;
                    _dragArmed = false;
                    float unitsPerPixel = ViewUnitsPerPixel(rig, view);
                    var delta = new Vec2((_dragStart.X - pointer.Position.X) * unitsPerPixel, (pointer.Position.Y - _dragStart.Y) * unitsPerPixel);
                    if (delta.X != 0f || delta.Y != 0f)
                    {
                        result.StopFollowing = true;
                        rig.PanOnScreen(delta);
                    }
                }
            }
            else
            {
                // Grab the map: it moves with the pointer (screen y points down, the view plane's y up)
                float unitsPerPixel = ViewUnitsPerPixel(rig, view);
                var delta = new Vec2((_previous.Position.X - pointer.Position.X) * unitsPerPixel, (pointer.Position.Y - _previous.Position.Y) * unitsPerPixel);
                if (delta.X != 0f || delta.Y != 0f)
                {
                    result.StopFollowing = true;
                    rig.PanOnScreen(delta);
                }
            }

            float dx = (keys.Right ? 1f : 0f) - (keys.Left ? 1f : 0f);
            float dy = (keys.Up ? 1f : 0f) - (keys.Down ? 1f : 0f);
            if (EdgeScroll && !pointer.OverUi && !_dragging && view.ViewportWidth > 0 && view.ViewportHeight > 0
                && pointer.Position.X >= 0f && pointer.Position.Y >= 0f
                && pointer.Position.X < view.ViewportWidth && pointer.Position.Y < view.ViewportHeight)
            {
                if (pointer.Position.X < EdgeScrollMarginPixels) dx -= 1f;
                else if (pointer.Position.X >= view.ViewportWidth - EdgeScrollMarginPixels) dx += 1f;
                if (pointer.Position.Y < EdgeScrollMarginPixels) dy += 1f;
                else if (pointer.Position.Y >= view.ViewportHeight - EdgeScrollMarginPixels) dy -= 1f;
            }
            if (dx != 0f || dy != 0f)
            {
                result.StopFollowing = true;
                var direction = new Vec2(dx, dy).Normalized;
                rig.PanOnScreen(direction * (KeyPanViewsPerSecond * _panSpeedScale * 2f * rig.Size * deltaSeconds));
            }
            if (keys.HomePressed)
            {
                result.StopFollowing = true;
                rig.Reframe();
            }
            if (keys.EscapePressed) result.StopFollowing = true;

            _previous = pointer;
            return result;
        }

        private static float ViewUnitsPerPixel(CameraRig rig, in View view)
            => view.ViewportHeight > 0 ? 2f * rig.Size / view.ViewportHeight : 0f;
    }
}
