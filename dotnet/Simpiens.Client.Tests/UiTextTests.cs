using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Gum.Forms.Controls;
using Gum.Wireframe;
using Gum.GueDeriving;
using Simpiens.Core.Session;
using Simpiens.Presentation;
using Simpiens.Simulation.Spatial;
using Simpiens.Testing.Sessions;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>The UI's text on the baked fonts (Epic CLIENT text cleanup T2): drawn 1:1, every face found.</summary>
    public class UiTextTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        [Fact]
        public void EveryTextInTheUiIsABakedFaceDrawnOneToOne()
        {
            var errors = new List<string>();
            void Collect(string message) => errors.Add(message);
            CustomSetPropertyOnRenderable.PropertyAssignmentError += Collect;
            var seen = new HashSet<TextRuntime>();
            try
            {
                var options = new ClientOptions { ConfigureServices = services => Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<ISessionDefinition>(services, new CanaryPenSession()) };
                var ui = UiDriver.Start(options, Width, Height);
                var game = ui.Game;

                // The panels with a dossier
                game.Play.Dashboard.TogglePanels();
                var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
                game.Session.DashboardModel.SelectCrawler(crawler.Id);
                ui.Ticks(300);
                Texts(game, seen);

                // The map with the merchant, then the bounty board with its drop-downs opened
                game.Play.Dashboard.TogglePanels();
                ui.Click(Centre(game.Play.Dashboard.Header.MerchantButton));
                Texts(game, seen);
                ui.Click(Centre(game.Play.Dashboard.Header.BountiesButton));
                foreach (var box in new[] { game.Play.Dashboard.Bounties.TypeBox, game.Play.Dashboard.Bounties.SectorBox })
                {
                    ui.Click(Centre(box));
                    Texts(game, seen);
                    ui.Click(Centre(box));
                }
                game.Session.DashboardModel.CloseWindow();

                // Pause menu, Save/Load modal (Save & Load), Settings modal (Display & Audio), Title screen & New Game modal
                ui.Click(Centre(game.Play.Dashboard.Header.MenuButton));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.PauseMenu.SaveGameButton));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.SaveLoadModal.QuickSaveButton));
                ui.Frame();
                for (int i = 0; i < 100 && game.Session.DashboardModel.Saves.IsSaving; i++) ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.SaveLoadModal.Window.CloseButton));
                ui.Click(Centre(game.PauseMenu.SettingsButton));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.SettingsModal.AudioTab));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.SettingsModal.GameplayTab));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.SettingsModal.ControlsTab));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.SettingsModal.DoneButton));
                ui.Click(Centre(game.PauseMenu.KeyHelpButton));
                ui.Frame();
                Texts(game, seen);
                ui.Click(Centre(game.PauseMenu.Help.CloseButton));
                ui.Frame();
                ui.Click(Centre(game.PauseMenu.ResumeButton));
                ui.Frame();

                // Welcome card, Objectives card, and Merchant Loan banner sweep
                game.Session.DashboardModel.Objectives.RestoreCard();
                game.Play.Dashboard.Refresh();
                ui.Frame();
                Texts(game, seen);
                var simMgr = (Simpiens.Simulation.SimulationManager)game.Session.Simulation.Simulation;
                var stall = simMgr.ActiveStalls[0];
                simMgr.UpdateStall(stall.WithTreasury(40).WithArrears(true));
                game.Session.DashboardModel.OpenMerchant();
                game.Play.Dashboard.Refresh();
                ui.Frame();
                Texts(game, seen);
                game.Play.Dashboard.CloseWindow();
                game.Session.DashboardModel.Objectives.HideGuide();
                game.Play.Dashboard.Refresh();
                ui.Frame();

                ui.Click(Centre(game.Play.Dashboard.Sessions.Button));
                ui.Frame();
                Assert.True(game.Play.Dashboard.Sessions.BannerShown, "the switch reached the Dev Map");
                Texts(game, seen);

                // Title Screen + New Game modal text sweep
                game.RequestReturnToTitle();
                ui.Frame();
                Texts(game, seen);
                game.OpenNewGameModal();
                ui.Frame();
                Texts(game, seen);
                game.NewGameModal.Close();
            }
            finally
            {
                CustomSetPropertyOnRenderable.PropertyAssignmentError -= Collect;
            }

            Assert.Empty(errors);
            Assert.True(seen.Count > 100, $"Only {seen.Count} texts were looked at.");
            var faces = new HashSet<FontFace>(FontSet.All);
            foreach (var text in seen)
            {
                string what = $"'{text.Text}' ({text.Font} {text.FontSize}{(text.IsBold ? " bold" : "")}, scale {text.FontScale})";
                Assert.True(text.FontScale == 1f, $"{what} is scaled.");
                var face = new FontFace(text.Font, (int)text.FontSize, text.IsBold);
                Assert.True(faces.Contains(face) && text.FontSize == face.Size, $"{what} is not a baked face.");
                Assert.Equal(LineHeight(face), text.Typeface?.LineHeightInPixels);
                foreach (char c in text.Text)
                {
                    if (char.IsWhiteSpace(c)) continue;
                    bool baked = (c >= 32 && c <= 126) || (c >= 160 && c <= 255);
                    Assert.True(baked, $"Character U+{(int)c:X4} ('{c}') in {what} is outside baked font ranges (32-126, 160-255).");
                }
            }
        }

        private static void Texts(SimpiensGame game, HashSet<TextRuntime> seen)
        {
            Walk(game.Ui.Root, seen);
            Walk(Gum.Forms.Controls.FrameworkElement.PopupRoot, seen);
            Walk(Gum.Forms.Controls.FrameworkElement.ModalRoot, seen);
        }

        private static void Walk(GraphicalUiElement element, HashSet<TextRuntime> seen)
        {
            if (element == null) return;
            if (element is TextRuntime text && text.AbsoluteVisible && !string.IsNullOrEmpty(text.Text)) seen.Add(text);
            foreach (var child in element.Children)
            {
                if (child is GraphicalUiElement gue) Walk(gue, seen);
            }
        }

        private static readonly Dictionary<FontFace, int> LineHeights = new Dictionary<FontFace, int>();

        private static int LineHeight(FontFace face)
        {
            if (LineHeights.TryGetValue(face, out int height)) return height;
            string fnt = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, FontSet.ContentFolder, face.CacheFileName));
            return LineHeights[face] = int.Parse(Regex.Match(fnt, "lineHeight=(\\d+)").Groups[1].Value);
        }
    }
}
