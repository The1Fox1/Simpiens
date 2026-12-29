using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using Simpiens.Presentation;

namespace Simpiens.Client
{
    /// <summary>One key and the action it asks for.</summary>
    public readonly struct KeyBinding
    {
        public KeyBinding(Keys key, InputAction action)
        {
            Key = key;
            Action = action;
        }

        public Keys Key { get; }
        public InputAction Action { get; }
    }

    /// <summary>
    /// Which keys ask for which <see cref="InputAction"/> (review U1): data, not code, so a key can be rebound. A key asks
    /// for one action; an action can have several keys (primary + secondary slots, e.g. WASD and the arrows).
    /// </summary>
    public sealed class KeyBindings
    {
        public const int SlotsPerAction = 2;
        private readonly List<KeyBinding> _bindings;

        public KeyBindings(IEnumerable<KeyBinding> bindings)
        {
            _bindings = new List<KeyBinding>();
            foreach (var binding in bindings ?? throw new ArgumentNullException(nameof(bindings))) Bind(binding.Key, binding.Action);
        }

        /// <summary>The game's default keys (Epic SHELL, SHL-1, D11: F5/F9 quick save/load; Debug DemoCutscene moved to F10).</summary>
        public static KeyBindings Default() => new KeyBindings(new[]
        {
            new KeyBinding(Keys.A, InputAction.PanLeft), new KeyBinding(Keys.Left, InputAction.PanLeft),
            new KeyBinding(Keys.D, InputAction.PanRight), new KeyBinding(Keys.Right, InputAction.PanRight),
            new KeyBinding(Keys.W, InputAction.PanUp), new KeyBinding(Keys.Up, InputAction.PanUp),
            new KeyBinding(Keys.S, InputAction.PanDown), new KeyBinding(Keys.Down, InputAction.PanDown),
            new KeyBinding(Keys.Home, InputAction.Reframe),
            new KeyBinding(Keys.Escape, InputAction.Close),
            new KeyBinding(Keys.Tab, InputAction.TogglePanels), new KeyBinding(Keys.L, InputAction.TogglePanels),
            new KeyBinding(Keys.C, InputAction.WallStyle),
            new KeyBinding(Keys.V, InputAction.ToggleView),
            new KeyBinding(Keys.Enter, InputAction.Advance),
            new KeyBinding(Keys.F10, InputAction.DemoCutscene),
            new KeyBinding(Keys.F3, InputAction.Timings),
            new KeyBinding(Keys.Space, InputAction.Pause), new KeyBinding(Keys.P, InputAction.Pause),
            new KeyBinding(Keys.D1, InputAction.Speed1), new KeyBinding(Keys.D2, InputAction.Speed2),
            new KeyBinding(Keys.D3, InputAction.Speed3), new KeyBinding(Keys.D4, InputAction.Speed4),
            new KeyBinding(Keys.F1, InputAction.Help),
            new KeyBinding(Keys.M, InputAction.OpenMerchant),
            new KeyBinding(Keys.B, InputAction.OpenBounties),
            new KeyBinding(Keys.G, InputAction.OpenGuild),
            new KeyBinding(Keys.R, InputAction.OpenWorkshop),
            new KeyBinding(Keys.H, InputAction.OpenBuildings),
            new KeyBinding(Keys.F, InputAction.FollowSelected),
            new KeyBinding(Keys.F8, InputAction.ToggleMute),
            new KeyBinding(Keys.F5, InputAction.QuickSave),
            new KeyBinding(Keys.F9, InputAction.QuickLoad),
        });

        public IReadOnlyList<KeyBinding> All => _bindings;

        /// <summary>Makes <paramref name="key"/> ask for <paramref name="action"/>, instead of whatever it asked for before.</summary>
        public void Bind(Keys key, InputAction action)
        {
            Unbind(key);
            _bindings.Add(new KeyBinding(key, action));
        }

        /// <summary>Frees <paramref name="key"/>; false when it wasn't bound.</summary>
        public bool Unbind(Keys key) => _bindings.RemoveAll(b => b.Key == key) > 0;

        /// <summary>The keys bound to <paramref name="action"/>, primary first.</summary>
        public Keys[] GetKeysFor(InputAction action)
        {
            var keys = new List<Keys>(SlotsPerAction);
            for (int i = 0; i < _bindings.Count; i++)
            {
                if (_bindings[i].Action == action) keys.Add(_bindings[i].Key);
            }
            return keys.ToArray();
        }

        /// <summary>
        /// Sets slot <paramref name="slot"/> (0 = primary, 1 = secondary) for <paramref name="action"/> to <paramref name="key"/>.
        /// Removes <paramref name="key"/> from any other action and reports that displaced action.
        /// Pass <see cref="Keys.None"/> to clear the slot in-place without shifting the other slot.
        /// </summary>
        public void BindSlot(InputAction action, int slot, Keys key, out InputAction? displaced)
        {
            if (slot < 0 || slot >= SlotsPerAction) throw new ArgumentOutOfRangeException(nameof(slot));
            displaced = null;
            var current = new List<Keys>(GetKeysFor(action));

            if (key != Keys.None)
            {
                for (int i = 0; i < _bindings.Count; i++)
                {
                    if (_bindings[i].Key == key && _bindings[i].Action != action)
                    {
                        displaced = _bindings[i].Action;
                        break;
                    }
                }
                Unbind(key);
                // Remove duplicate of the same key from another slot on this action
                for (int i = 0; i < current.Count; i++)
                {
                    if (i != slot && current[i] == key) current[i] = Keys.None;
                }
            }

            // Replace only the matching slot while preserving the other slot
            _bindings.RemoveAll(b => b.Action == action);
            while (current.Count <= slot) current.Add(Keys.None);
            current[slot] = key;
            for (int i = 0; i < current.Count && i < SlotsPerAction; i++)
            {
                if (current[i] != Keys.None) _bindings.Add(new KeyBinding(current[i], action));
            }
        }

        /// <summary>Restores every binding to <see cref="Default"/>.</summary>
        public void ResetToDefaults()
        {
            _bindings.Clear();
            _bindings.AddRange(Default().All);
        }

        /// <summary>Applies per-action key overrides loaded from <see cref="ClientSettings"/>.</summary>
        public void ApplyOverrides(IReadOnlyDictionary<InputAction, Keys[]> overrides)
        {
            if (overrides == null || overrides.Count == 0) return;
            foreach (var kvp in overrides)
            {
                // First unbind any conflicting keys held by other actions
                var keys = kvp.Value ?? Array.Empty<Keys>();
                for (int i = 0; i < keys.Length && i < SlotsPerAction; i++)
                {
                    if (keys[i] != Keys.None) Unbind(keys[i]);
                }
                _bindings.RemoveAll(b => b.Action == kvp.Key);
                for (int i = 0; i < keys.Length && i < SlotsPerAction; i++)
                {
                    var key = keys[i];
                    if (key == Keys.None) continue;
                    bool duplicate = false;
                    for (int j = 0; j < i; j++)
                    {
                        if (keys[j] == key) { duplicate = true; break; }
                    }
                    if (!duplicate) _bindings.Add(new KeyBinding(key, kvp.Key));
                }
            }
        }

        /// <summary>Exports only actions whose bound keys differ from <see cref="Default"/>.</summary>
        public Dictionary<InputAction, Keys[]> ToOverrides()
        {
            var defaults = Default();
            var result = new Dictionary<InputAction, Keys[]>();
            foreach (InputAction action in Enum.GetValues(typeof(InputAction)))
            {
                var current = GetKeysFor(action);
                var def = defaults.GetKeysFor(action);
                if (!SameKeys(current, def)) result[action] = current;
            }
            return result;
        }

        private static bool SameKeys(Keys[] a, Keys[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        /// <summary>The action <paramref name="key"/> asks for, if it is bound.</summary>
        public bool TryGetAction(Keys key, out InputAction action)
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                if (_bindings[i].Key != key) continue;
                action = _bindings[i].Action;
                return true;
            }
            action = default;
            return false;
        }
    }
}
