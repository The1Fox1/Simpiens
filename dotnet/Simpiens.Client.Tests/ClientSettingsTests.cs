using System;
using System.IO;
using Microsoft.Xna.Framework.Input;
using Simpiens.Presentation;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class ClientSettingsTests
    {
        private static string TempSettingsPath()
            => Path.Combine(Path.GetTempPath(), "simpiens-shell-tests", Guid.NewGuid().ToString("N"), ClientSettings.FileName);

        [Fact]
        public void ShellSettingsRoundTripClampAndPreserveLegacyFormat()
        {
            string path = TempSettingsPath();

            // Unconfigured legacy settings write only window/fullscreen lines
            var legacy = new ClientSettings { WindowWidth = 1920, WindowHeight = 1080, FullScreen = false };
            legacy.Save(path);
            Assert.Equal("window=1920x1080\nfullscreen=false\n", File.ReadAllText(path));

            // Full shell settings round-trip cleanly
            var s = new ClientSettings
            {
                WindowWidth = 1280,
                WindowHeight = 720,
                FullScreen = true,
                HasShellSettings = true,
                UiScalePercent = 125,
                SnapZoom = false,
                UiMotion = false,
                AudioMuteWhenUnfocused = false,
                CameraPanSpeedPercent = 160,
                EdgeScroll = true,
                Autosave = AutosaveCadence.CaravanVisits,
                PauseOnCrisis = false,
                ObjectivesGuide = false,
                MorningCard = false,
            };
            s.ApplyAudioSettings(s.ToAudioSettings());
            s.Save(path);

            var loaded = ClientSettings.Load(path);
            Assert.True(loaded.HasShellSettings);
            Assert.Equal(125, loaded.UiScalePercent);
            Assert.False(loaded.SnapZoom);
            Assert.False(loaded.UiMotion);
            Assert.False(loaded.AudioMuteWhenUnfocused);
            Assert.False(loaded.ToAudioSettings().MuteWhenUnfocused);
            Assert.Equal(160, loaded.CameraPanSpeedPercent);
            Assert.True(loaded.EdgeScroll);
            Assert.Equal(AutosaveCadence.CaravanVisits, loaded.Autosave);
            Assert.False(loaded.PauseOnCrisis);
            Assert.False(loaded.ObjectivesGuide);
            Assert.False(loaded.MorningCard);

            // Out-of-range & malformed values fall back safely
            File.WriteAllText(path, "ui.scale=140\ncamera.pan_speed=999\ngameplay.autosave=Bogus\nunknown.future=42\n");
            var clamped = ClientSettings.Load(path);
            Assert.Equal(150, clamped.UiScalePercent);
            Assert.Equal(200, clamped.CameraPanSpeedPercent);
            Assert.Equal(AutosaveCadence.DailyDawn, clamped.Autosave);
        }

        [Fact]
        public void KeyBindingsSupportDualSlotsConflictDisplacementPersistenceAndDefaults()
        {
            var bindings = KeyBindings.Default();
            Assert.True(bindings.TryGetAction(Keys.F5, out var f5) && f5 == InputAction.QuickSave);
            Assert.True(bindings.TryGetAction(Keys.F9, out var f9) && f9 == InputAction.QuickLoad);
            Assert.True(bindings.TryGetAction(Keys.F10, out var f10) && f10 == InputAction.DemoCutscene);

            // Rebinding slot 0 of OpenMerchant to G displaces OpenGuild cleanly
            bindings.BindSlot(InputAction.OpenMerchant, 0, Keys.G, out var displaced);
            Assert.Equal(InputAction.OpenGuild, displaced);
            Assert.True(bindings.TryGetAction(Keys.G, out var gAction) && gAction == InputAction.OpenMerchant);
            Assert.Empty(bindings.GetKeysFor(InputAction.OpenGuild));

            // Persist overrides to ClientSettings and reload into a fresh KeyBindings
            string path = TempSettingsPath();
            var settings = new ClientSettings();
            settings.ApplyKeyBindings(bindings);
            settings.Save(path);

            var reloadedSettings = ClientSettings.Load(path);
            var restored = KeyBindings.Default();
            restored.ApplyOverrides(reloadedSettings.KeyBindingOverrides);
            Assert.True(restored.TryGetAction(Keys.G, out var gRestored) && gRestored == InputAction.OpenMerchant);
            Assert.Empty(restored.GetKeysFor(InputAction.OpenGuild));

            // Reset to defaults restores M and G
            restored.ResetToDefaults();
            Assert.True(restored.TryGetAction(Keys.M, out var mRestored) && mRestored == InputAction.OpenMerchant);
            Assert.True(restored.TryGetAction(Keys.G, out var gBack) && gBack == InputAction.OpenGuild);
        }
    }
}
