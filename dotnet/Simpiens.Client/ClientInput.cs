using System;
using Microsoft.Xna.Framework.Input;
using Simpiens.Presentation;

namespace Simpiens.Client
{
    /// <summary>Optional raw keyboard edge detector used only while rebinding keys in Settings (Epic SHELL, SHL-3, D11).</summary>
    public interface IRawKeySource
    {
        KeyBindings Bindings { get; }
        void BeginKeyCapture();
        bool TryConsumeNewKey(out Keys key);
    }

    /// <summary>
    /// Reads the mouse and keyboard into the plain snapshots the view's controls work on (Epic CLIENT M1.4): wheel
    /// notches since the last frame, and the keys as actions through <see cref="KeyBindings"/> (review U1), held or
    /// pressed this frame. Read once per update: the presses are edges against the previous read.
    /// </summary>
    public sealed class ClientInput : IClientInputSource, IRawKeySource
    {
        private const int WheelNotch = 120;

        private static readonly int ActionCount = Enum.GetValues(typeof(InputAction)).Length;
        private static readonly Keys[] AllKeys = (Keys[])Enum.GetValues(typeof(Keys));

        private readonly bool[] _held = new bool[ActionCount];
        private readonly bool[] _pressed = new bool[ActionCount];
        private int _wheel;
        private bool _hasWheel;
        private KeyboardState _previousKeys;
        private KeyboardState _previousCaptureKeys;

        public ClientInput(KeyBindings bindings = null) => Bindings = bindings ?? KeyBindings.Default();

        /// <summary>Which keys ask for which actions; rebinding takes effect on the next read.</summary>
        public KeyBindings Bindings { get; }

        public void Read(out PointerInput pointer, out KeyInput keys) => Read(Mouse.GetState(), Keyboard.GetState(), out pointer, out keys);

        /// <summary>The same from given device states (tests: the offscreen window can't be typed into).</summary>
        public void Read(in MouseState mouse, in KeyboardState kb, out PointerInput pointer, out KeyInput keys)
        {
            if (!_hasWheel)
            {
                _wheel = mouse.ScrollWheelValue;
                _hasWheel = true;
            }
            int notches = (mouse.ScrollWheelValue - _wheel) / WheelNotch;
            _wheel += notches * WheelNotch;

            pointer = new PointerInput
            {
                Position = new Vec2(mouse.X, mouse.Y),
                Left = mouse.LeftButton == ButtonState.Pressed,
                Right = mouse.RightButton == ButtonState.Pressed,
                Middle = mouse.MiddleButton == ButtonState.Pressed,
                WheelNotches = notches,
            };

            Array.Clear(_held, 0, _held.Length);
            Array.Clear(_pressed, 0, _pressed.Length);
            var bindings = Bindings.All;
            for (int i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (!kb.IsKeyDown(binding.Key)) continue;
                int action = (int)binding.Action;
                _held[action] = true;
                if (!_previousKeys.IsKeyDown(binding.Key)) _pressed[action] = true;
            }
            keys = KeyInput.From(_held, _pressed);
            _previousKeys = kb;
        }

        public void BeginKeyCapture() => _previousCaptureKeys = Keyboard.GetState();

        public bool TryConsumeNewKey(out Keys key)
        {
            var kb = Keyboard.GetState();
            for (int i = 0; i < AllKeys.Length; i++)
            {
                var k = AllKeys[i];
                if (k == Keys.None) continue;
                if (kb.IsKeyDown(k) && !_previousCaptureKeys.IsKeyDown(k))
                {
                    _previousCaptureKeys = kb;
                    _previousKeys = kb; // prevent captured key from firing as a gameplay edge on the next frame
                    key = k;
                    return true;
                }
            }
            _previousCaptureKeys = kb;
            key = Keys.None;
            return false;
        }
    }
}
