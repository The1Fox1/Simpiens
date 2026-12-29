using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework.Input;
using Simpiens.Diagnostics;
using Simpiens.Presentation;
using ZLogger;
using static System.FormattableString;

namespace Simpiens.Client
{
    /// <summary>When rolling autosaves trigger (Epic SHELL, SHL-1, D6).</summary>
    public enum AutosaveCadence : byte
    {
        Off = 0,
        DailyDawn = 1,
        EveryTwoDays = 2,
        CaravanVisits = 3,
    }

    /// <summary>
    /// What the player chose that outlives a game: window, audio, display, camera, gameplay preferences, and keybind overrides.
    /// Kept as <c>key=value</c> lines in a small text file; a missing, unreadable or odd file is safe defaults, never an error.
    /// Legacy files without audio or shell customization keep their minimal output verbatim.
    /// </summary>
    public sealed class ClientSettings
    {
        public const string FileName = "settings.txt";
        public static readonly int[] UiScalePresets = { 100, 115, 125, 150 };

        /// <summary>The largest side a remembered window may have; a larger one is an odd file.</summary>
        private const int MaxSide = 16384;

        /// <summary>The window's size; 0 by 0 when the player hasn't picked one.</summary>
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }

        public bool HasWindowSize => WindowWidth > 0 && WindowHeight > 0;

        /// <summary>The game fills the screen; <see cref="WindowWidth"/> by <see cref="WindowHeight"/> is the window it leaves for.</summary>
        public bool FullScreen { get; set; }

        /// <summary>Saved audio mix in percent (0..100) and mute toggle (Epic AUDIO, AUD-3).</summary>
        public int AudioMaster { get; set; } = 75;
        public int AudioAmbient { get; set; } = 70;
        public int AudioSfx { get; set; } = 85;
        public int AudioUi { get; set; } = 80;
        public bool AudioMuted { get; set; }
        public bool AudioMuteWhenUnfocused { get; set; } = true;
        public bool HasAudioSettings { get; set; }

        /// <summary>Shell settings (Epic SHELL, SHL-1, D9–D11): written once customized so legacy settings files stay clean.</summary>
        public int UiScalePercent { get; set; } = 100;
        public bool SnapZoom { get; set; } = true;
        public bool UiMotion { get; set; } = true;
        public int CameraPanSpeedPercent { get; set; } = 100;
        public bool EdgeScroll { get; set; }
        public AutosaveCadence Autosave { get; set; } = AutosaveCadence.DailyDawn;
        public bool PauseOnCrisis { get; set; } = true;
        public bool ObjectivesGuide { get; set; } = true;
        public bool MorningCard { get; set; } = true;
        public bool HasShellSettings { get; set; }

        /// <summary>Per-action keybinding overrides (primary + optional secondary slot).</summary>
        public Dictionary<InputAction, Keys[]> KeyBindingOverrides { get; } = new Dictionary<InputAction, Keys[]>();

        public static int NormalizeUiScale(int percent)
        {
            int best = UiScalePresets[0];
            int bestDist = Math.Abs(percent - best);
            for (int i = 1; i < UiScalePresets.Length; i++)
            {
                int dist = Math.Abs(percent - UiScalePresets[i]);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = UiScalePresets[i];
                }
            }
            return best;
        }

        public Simpiens.Presentation.Audio.AudioSettings ToAudioSettings() => new Simpiens.Presentation.Audio.AudioSettings
        {
            Master = Math.Clamp(AudioMaster, 0, 100) / 100f,
            Ambient = Math.Clamp(AudioAmbient, 0, 100) / 100f,
            Sfx = Math.Clamp(AudioSfx, 0, 100) / 100f,
            Ui = Math.Clamp(AudioUi, 0, 100) / 100f,
            Muted = AudioMuted,
            MuteWhenUnfocused = AudioMuteWhenUnfocused,
        }.Clamp();

        public void ApplyAudioSettings(in Simpiens.Presentation.Audio.AudioSettings audio)
        {
            var c = audio.Clamp();
            AudioMaster = (int)MathF.Round(c.Master * 100f);
            AudioAmbient = (int)MathF.Round(c.Ambient * 100f);
            AudioSfx = (int)MathF.Round(c.Sfx * 100f);
            AudioUi = (int)MathF.Round(c.Ui * 100f);
            AudioMuted = c.Muted;
            AudioMuteWhenUnfocused = c.MuteWhenUnfocused;
            HasAudioSettings = true;
        }

        public void ApplyKeyBindings(KeyBindings bindings)
        {
            KeyBindingOverrides.Clear();
            if (bindings == null) return;
            foreach (var kvp in bindings.ToOverrides()) KeyBindingOverrides[kvp.Key] = kvp.Value;
        }

        /// <summary><c>Simpiens/settings.txt</c> under the user's local application data, beside the saves' folder.</summary>
        public static string DefaultPath()
            => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Simpiens", FileName);

        public static ClientSettings Load(string path)
        {
            var settings = new ClientSettings();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return settings;
            string[] lines;
            try
            {
                lines = File.ReadAllLines(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                SimLog.Bootstrap.ZLogWarning($"Can't read the settings in {path}: {e.Message}");
                return settings;
            }
            foreach (string line in lines)
            {
                int equals = line.IndexOf('=');
                if (equals < 0) continue;
                string key = line.Substring(0, equals).Trim();
                string value = line.Substring(equals + 1).Trim();
                if (key == "window" && TryParseSize(value, out int width, out int height))
                {
                    settings.WindowWidth = width;
                    settings.WindowHeight = height;
                }
                else if (key == "fullscreen" && bool.TryParse(value, out bool fullScreen))
                {
                    settings.FullScreen = fullScreen;
                }
                else if (key == "audio.master" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int master))
                {
                    settings.AudioMaster = Math.Clamp(master, 0, 100);
                    settings.HasAudioSettings = true;
                }
                else if (key == "audio.ambient" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ambient))
                {
                    settings.AudioAmbient = Math.Clamp(ambient, 0, 100);
                    settings.HasAudioSettings = true;
                }
                else if (key == "audio.sfx" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sfx))
                {
                    settings.AudioSfx = Math.Clamp(sfx, 0, 100);
                    settings.HasAudioSettings = true;
                }
                else if (key == "audio.ui" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ui))
                {
                    settings.AudioUi = Math.Clamp(ui, 0, 100);
                    settings.HasAudioSettings = true;
                }
                else if (key == "audio.muted" && bool.TryParse(value, out bool muted))
                {
                    settings.AudioMuted = muted;
                    settings.HasAudioSettings = true;
                }
                else if (key == "audio.mute_unfocused" && bool.TryParse(value, out bool muteUnfocused))
                {
                    settings.AudioMuteWhenUnfocused = muteUnfocused;
                    settings.HasShellSettings = true;
                }
                else if (key == "ui.scale" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int uiScale))
                {
                    settings.UiScalePercent = NormalizeUiScale(uiScale);
                    settings.HasShellSettings = true;
                }
                else if (key == "display.snap_zoom" && bool.TryParse(value, out bool snapZoom))
                {
                    settings.SnapZoom = snapZoom;
                    settings.HasShellSettings = true;
                }
                else if (key == "display.ui_motion" && bool.TryParse(value, out bool uiMotion))
                {
                    settings.UiMotion = uiMotion;
                    settings.HasShellSettings = true;
                }
                else if (key == "camera.pan_speed" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int panSpeed))
                {
                    settings.CameraPanSpeedPercent = Math.Clamp(panSpeed, 50, 200);
                    settings.HasShellSettings = true;
                }
                else if (key == "camera.edge_scroll" && bool.TryParse(value, out bool edgeScroll))
                {
                    settings.EdgeScroll = edgeScroll;
                    settings.HasShellSettings = true;
                }
                else if (key == "gameplay.autosave" && Enum.TryParse(value, ignoreCase: true, out AutosaveCadence autosave) && Enum.IsDefined(typeof(AutosaveCadence), autosave))
                {
                    settings.Autosave = autosave;
                    settings.HasShellSettings = true;
                }
                else if (key == "gameplay.pause_on_crisis" && bool.TryParse(value, out bool pauseOnCrisis))
                {
                    settings.PauseOnCrisis = pauseOnCrisis;
                    settings.HasShellSettings = true;
                }
                else if (key == "gameplay.objectives" && bool.TryParse(value, out bool objectives))
                {
                    settings.ObjectivesGuide = objectives;
                    settings.HasShellSettings = true;
                }
                else if (key == "gameplay.morning_card" && bool.TryParse(value, out bool morningCard))
                {
                    settings.MorningCard = morningCard;
                    settings.HasShellSettings = true;
                }
                else if (key.StartsWith("bind.", StringComparison.Ordinal))
                {
                    string actionName = key.Substring(5);
                    if (Enum.TryParse(actionName, ignoreCase: true, out InputAction action) && Enum.IsDefined(typeof(InputAction), action))
                    {
                        settings.KeyBindingOverrides[action] = ParseKeyList(value);
                    }
                }
            }
            return settings;
        }

        /// <summary>Writes the settings to <paramref name="path"/>; a failure is a warning, and the game goes on.</summary>
        public void Save(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var sb = new StringBuilder(256);
                if (HasWindowSize) sb.Append(Invariant($"window={WindowWidth}x{WindowHeight}\n"));
                sb.Append(FullScreen ? "fullscreen=true\n" : "fullscreen=false\n");
                if (HasAudioSettings)
                {
                    sb.Append(Invariant($"audio.master={Math.Clamp(AudioMaster, 0, 100)}\n"));
                    sb.Append(Invariant($"audio.ambient={Math.Clamp(AudioAmbient, 0, 100)}\n"));
                    sb.Append(Invariant($"audio.sfx={Math.Clamp(AudioSfx, 0, 100)}\n"));
                    sb.Append(Invariant($"audio.ui={Math.Clamp(AudioUi, 0, 100)}\n"));
                    sb.Append(AudioMuted ? "audio.muted=true\n" : "audio.muted=false\n");
                }
                if (HasAudioSettings || HasShellSettings)
                {
                    sb.Append(AudioMuteWhenUnfocused ? "audio.mute_unfocused=true\n" : "audio.mute_unfocused=false\n");
                }
                if (HasShellSettings)
                {
                    sb.Append(Invariant($"ui.scale={NormalizeUiScale(UiScalePercent)}\n"));
                    sb.Append(SnapZoom ? "display.snap_zoom=true\n" : "display.snap_zoom=false\n");
                    sb.Append(UiMotion ? "display.ui_motion=true\n" : "display.ui_motion=false\n");
                    sb.Append(Invariant($"camera.pan_speed={Math.Clamp(CameraPanSpeedPercent, 50, 200)}\n"));
                    sb.Append(EdgeScroll ? "camera.edge_scroll=true\n" : "camera.edge_scroll=false\n");
                    sb.Append(Invariant($"gameplay.autosave={Autosave}\n"));
                    sb.Append(PauseOnCrisis ? "gameplay.pause_on_crisis=true\n" : "gameplay.pause_on_crisis=false\n");
                    sb.Append(ObjectivesGuide ? "gameplay.objectives=true\n" : "gameplay.objectives=false\n");
                    sb.Append(MorningCard ? "gameplay.morning_card=true\n" : "gameplay.morning_card=false\n");
                }
                if (KeyBindingOverrides.Count > 0)
                {
                    var actions = new List<InputAction>(KeyBindingOverrides.Keys);
                    actions.Sort();
                    for (int i = 0; i < actions.Count; i++)
                    {
                        var action = actions[i];
                        var keys = KeyBindingOverrides[action] ?? Array.Empty<Keys>();
                        sb.Append("bind.").Append(action).Append('=');
                        int written = 0;
                        for (int k = 0; k < keys.Length && k < KeyBindings.SlotsPerAction; k++)
                        {
                            if (keys[k] == Keys.None) continue;
                            if (written > 0) sb.Append(',');
                            sb.Append(keys[k]);
                            written++;
                        }
                        sb.Append('\n');
                    }
                }
                File.WriteAllText(path, sb.ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                SimLog.Bootstrap.ZLogWarning($"Can't keep the settings in {path}: {e.Message}");
            }
        }

        private static Keys[] ParseKeyList(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return Array.Empty<Keys>();
            var parts = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var list = new List<Keys>(KeyBindings.SlotsPerAction);
            for (int i = 0; i < parts.Length && list.Count < KeyBindings.SlotsPerAction; i++)
            {
                if (Enum.TryParse(parts[i], ignoreCase: true, out Keys key) && Enum.IsDefined(typeof(Keys), key) && key != Keys.None)
                {
                    list.Add(key);
                }
            }
            return list.ToArray();
        }

        private static bool TryParseSize(string value, out int width, out int height)
        {
            width = height = 0;
            int x = value.IndexOf('x');
            if (x < 0) return false;
            if (!int.TryParse(value.AsSpan(0, x), NumberStyles.None, CultureInfo.InvariantCulture, out width)
                || !int.TryParse(value.AsSpan(x + 1), NumberStyles.None, CultureInfo.InvariantCulture, out height)) return false;
            return width > 0 && height > 0 && width <= MaxSide && height <= MaxSide;
        }
    }
}
