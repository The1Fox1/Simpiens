using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Gum.Forms.Controls;
using Microsoft.Xna.Framework.Input;
using Simpiens.Client.Audio;
using Simpiens.Client.Ui;
using Simpiens.Entities;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Audio;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    public class AudioPolishTests
    {
        private sealed class RecordingAudioBackend : IAudioBackend
        {
            public readonly List<(AudioCommand Command, float Gain)> Played = new List<(AudioCommand, float)>();
            public AmbientMix LastAmbient;
            public float LastAmbientGain;
            public bool LastAmbientActive;
            public bool IsAvailable => true;
            public bool Loaded { get; private set; }
            public bool Disposed { get; private set; }

            public void Load() => Loaded = true;
            public void Play(in AudioCommand command, float busGain) => Played.Add((command, busGain));

            public void UpdateAmbient(in AmbientMix mix, float ambientGain, bool active)
            {
                LastAmbient = mix;
                LastAmbientGain = ambientGain;
                LastAmbientActive = active;
            }

            public void Update(float realSeconds, bool active) { }
            public void Dispose() => Disposed = true;
        }

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        private static string TempSettingsPath()
            => Path.Combine(Path.GetTempPath(), "simpiens-audio-tests", Guid.NewGuid().ToString("N"), ClientSettings.FileName);

        [Fact]
        public void ClientSettingsPersistsClampsAndKeepsLegacyFormatUntilConfigured()
        {
            string path = TempSettingsPath();

            // Without audio customization, Save writes only window/fullscreen lines
            var legacy = new ClientSettings { WindowWidth = 1920, WindowHeight = 1080, FullScreen = false };
            legacy.Save(path);
            Assert.Equal("window=1920x1080\nfullscreen=false\n", File.ReadAllText(path));

            // Out-of-range values on disk are clamped cleanly on Load
            File.WriteAllText(path, "window=1280x720\nfullscreen=true\naudio.master=140\naudio.ambient=-20\naudio.sfx=60\naudio.ui=95\naudio.muted=true\n");
            var loaded = ClientSettings.Load(path);
            Assert.True(loaded.HasAudioSettings);
            Assert.Equal(100, loaded.AudioMaster);
            Assert.Equal(0, loaded.AudioAmbient);
            Assert.Equal(60, loaded.AudioSfx);
            Assert.Equal(95, loaded.AudioUi);
            Assert.True(loaded.AudioMuted);

            var audio = loaded.ToAudioSettings();
            Assert.Equal(1f, audio.Master);
            Assert.Equal(0f, audio.Ambient);
            Assert.Equal(0.60f, audio.Sfx, 2);
            Assert.Equal(0.95f, audio.Ui, 2);
            Assert.True(audio.Muted);

            // Round-trip via ApplyAudioSettings + Save
            loaded.ApplyAudioSettings(new AudioSettings { Master = 0.5f, Ambient = 0.4f, Sfx = 0.7f, Ui = 0.9f, Muted = false, MuteWhenUnfocused = true });
            loaded.Save(path);
            var reloaded = ClientSettings.Load(path);
            Assert.Equal(50, reloaded.AudioMaster);
            Assert.Equal(40, reloaded.AudioAmbient);
            Assert.Equal(70, reloaded.AudioSfx);
            Assert.Equal(90, reloaded.AudioUi);
            Assert.False(reloaded.AudioMuted);
        }

        [Fact]
        public void HeaderMenuSlidersMuteButtonAndF8HotkeyControlAndPersistAudio()
        {
            string settingsPath = TempSettingsPath();
            var backend = new RecordingAudioBackend();
            var options = new ClientOptions { SettingsFile = settingsPath, AudioBackend = backend };
            var ui = UiDriver.Start(options, 1280, 720);
            var game = ui.Game;
            var header = game.Play.Dashboard.Header;

            Assert.True(KeyBindings.Default().TryGetAction(Keys.F8, out var boundAction));
            Assert.Equal(InputAction.ToggleMute, boundAction);
            Assert.Contains("Mute / unmute audio", KeyHelpOverlay.Describe(KeyBindings.Default()));

            ui.Click(Centre(header.MenuButton));
            ui.Frame();
            ui.Click(Centre(game.PauseMenu.SettingsButton));
            ui.Frame();
            var modal = game.SettingsModal;
            Assert.True(modal.IsOpen);
            ui.Click(Centre(modal.AudioTab));
            ui.Frame();

            // Adjust Master and UI sliders cleanly
            modal.MasterVolumeSlider.Value = 50;
            modal.UiVolumeSlider.Value = 65;
            ui.Frame();
            Assert.Equal(0.50f, game.Audio.Settings.Master, 2);
            Assert.Equal(0.65f, game.Audio.Settings.Ui, 2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiSliderTick);

            // Click Mute button
            ui.Click(Centre(modal.MuteAudioButton));
            ui.Frame();
            Assert.True(game.Audio.Settings.Muted);
            Assert.Equal(UiKit.ButtonActive, StoneSkin.PieceOf(modal.MuteAudioButton));
            Assert.True(ClientSettings.Load(settingsPath).AudioMuted);

            // F8 hotkey toggles mute back off and emits UiClick
            backend.Played.Clear();
            game.Audio.Update(0.05f, active: true); // clear UiClick 30ms cooldown after fast offscreen frames
            ui.Script.Keys = new KeyInput { ToggleMutePressed = true };
            ui.Frame();
            ui.Script.Keys = default;
            ui.Frame();
            Assert.False(game.Audio.Settings.Muted);
            Assert.NotEqual(UiKit.ButtonActive, StoneSkin.PieceOf(modal.MuteAudioButton));
            Assert.False(ClientSettings.Load(settingsPath).AudioMuted);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiClick);
        }

        [Fact]
        public void DashboardActionsEmitExpectedTactileUiCues()
        {
            var backend = new RecordingAudioBackend();
            var ui = UiDriver.Start(new ClientOptions { AudioBackend = backend }, 1280, 720);
            var game = ui.Game;
            var header = game.Play.Dashboard.Header;

            ui.Frame(2); // advance clock past initial cooldown
            backend.Played.Clear();

            // Open stall -> Apply -> Close via X
            ui.Click(Centre(header.MerchantButton));
            ui.Frame(2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiWindowOpen);

            ui.Click(Centre(game.Play.Dashboard.Merchant.ApplyButton));
            ui.Frame(2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiCoin);

            ui.Click(Centre(game.Play.Dashboard.Merchant.Window.CloseButton));
            ui.Frame(2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiWindowClose);

            // Open Bounties -> Post -> Escape close
            ui.Click(Centre(header.BountiesButton));
            ui.Frame(2);
            ui.Click(Centre(game.Play.Dashboard.Bounties.PostButton));
            ui.Frame(2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiParchment);

            ui.Script.Keys = new KeyInput { EscapePressed = true };
            ui.Frame();
            ui.Script.Keys = default;
            ui.Frame(2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiWindowClose);

            // Pause button -> UiPause
            backend.Played.Clear();
            ui.Click(Centre(header.PauseButton));
            ui.Frame(2);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.UiPause);
        }

        [Fact]
        public void AudG_FullAudioPipelineGate()
        {
            var backend = new RecordingAudioBackend();
            var ui = UiDriver.Start(new ClientOptions { AudioBackend = backend }, 1280, 720);
            var game = ui.Game;
            Assert.True(backend.Loaded);

            // Morning ticks + UI window open/close + combat/trade chronicle cues
            ui.Ticks(100);
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            uint tick = (uint)game.Session.Simulation.Clock.CurrentTick + 1;
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawler.Id, EntityId.None, 0, tick));
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SkillBandReached, crawler.Id, EntityId.None, 0, tick));
            ui.Ticks(1);
            for (int i = 0; i < 6; i++) ui.Frame();

            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.TradeCoins);
            Assert.Contains(backend.Played, p => p.Command.Id == SoundId.StingMilestone);
            Assert.True(backend.LastAmbient.CaveWind > 0.25f);
            Assert.True(backend.LastAmbientActive);

            // Fast-forward into evening (~20:00 -> tick ~5880) at 10x speed and verify TavernEvening swells
            ui.Click(Centre(game.Play.Dashboard.Header.SpeedButtons[3])); // 10x button + UiPause
            long toEvening = Math.Max(10, 5880 - game.Session.Simulation.Clock.CurrentTick);
            ui.Ticks(toEvening);
            for (int i = 0; i < 20; i++) game.Audio.UpdateWorld(game.Session.Frames, game.Session.Simulation.Sectors?.Map, game.World.View, 0.10f, game.Session.Speed, paused: false, active: true);
            Assert.True(game.Audio.Director.Ambient.TavernEvening > 0.10f, "Evening tavern ambiance should swell by dusk/night.");

            // Unfocused mutes ambient cleanly
            game.Audio.Update(0.05f, active: false);
            Assert.False(backend.LastAmbientActive);
            game.Audio.Update(0.05f, active: true);
            Assert.True(backend.LastAmbientActive);

            // Zero allocation check on steady frames through World.Update/Draw + Audio.UpdateWorld/Update
            for (int i = 0; i < 10; i++) game.RunOneFrame();
            AllocationCheck.AssertZero(() =>
            {
                for (int i = 0; i < 60; i++)
                {
                    game.World.Update(1f / 30f, 1280, 720, default, default, hasInput: false);
                    game.World.Draw(1280, 720);
                    game.Audio.UpdateWorld(game.Session.Frames, game.Session.Simulation.Sectors?.Map, game.World.View, 1f / 30f, game.Session.Speed, game.Session.Paused, active: true);
                    game.Audio.Update(1f / 30f, active: true);
                }
            }, warmup: 1, context: "AudioPolish World+Audio");
        }
    }
}
