using System.Linq;
using Gum.Forms.Controls;
using Simpiens.Presentation;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.Economy;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>The merchant terminal (Epic CLIENT M2.4): opened from the header, driven with the scripted pointer.</summary>
    public class MerchantWindowTests
    {
        private const int Width = 1280, Height = 720;

        private static Vec2 Centre(FrameworkElement control)
            => new Vec2(control.AbsoluteLeft + control.ActualWidth * 0.5f, control.AbsoluteTop + control.ActualHeight * 0.5f);

        private static UiDriver OpenMerchant()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            ui.Game.Play.Dashboard.TogglePanels(); // to the map, as a player would to see the outpost
            ui.Frame();
            ui.Click(Centre(ui.Game.Play.Dashboard.Header.MerchantButton));
            Assert.True(ui.Game.Play.Dashboard.Merchant.Window.IsShown);
            return ui;
        }

        [Fact]
        public void TheWindowShowsTheStallAndItsPrices()
        {
            var ui = OpenMerchant();
            var window = ui.Game.Play.Dashboard.Merchant;
            Assert.True(ui.Game.Session.DashboardModel.Context.TryGetStall(out var stall));
            Assert.Equal("The stall in Outpost Square", window.StatusText);
            Assert.Equal($"Treasury: {stall.TreasuryGold} Gold", window.TreasuryText);
            Assert.Equal((double)stall.RationSellPrice, window.RationSlider.Value);
            Assert.Equal((double)stall.OreBuyPrice, window.OreSlider.Value);
            Assert.Equal($"{stall.HerbBuyPrice} Gold", window.HerbValue.Text);
        }

        /// <summary>
        /// Each good shows its stock in its own row, and the line ends before its slider, even with every stock at its most:
        /// a single stock line in the status bar ran into the treasury once Epic 10 G2, G3 and the forge's pickaxe had
        /// lengthened it.
        /// </summary>
        [Fact]
        public void EachGoodShowsItsStockInItsRowAndTheLineFitsBeforeTheSlider()
        {
            var ui = OpenMerchant();
            var sim = (Simpiens.Simulation.SimulationManager)ui.Game.Session.Simulation.Simulation;
            var stall = sim.ActiveStalls[0];
            sim.UpdateStall(stall.WithTreasury(9999).WithStock(50, 20, 20).WithGlowstoneStock(20).WithHazardGearStock(99)
                // The longest lines W4 gives: made goods on the shelf at their best grade, with worn pieces waiting
                .WithStocked(ItemType.Respirator, 12, Simpiens.Simulation.Items.Grades.Masterwork).WithWorn(ItemType.Respirator, 12)
                .WithStocked(ItemType.ToolPickaxe, 12, Simpiens.Simulation.Items.Grades.Masterwork).WithWorn(ItemType.ToolPickaxe, 12)
                .WithStocked(ItemType.HardHat, 12, Simpiens.Simulation.Items.Grades.Masterwork).WithWorn(ItemType.HardHat, 12));
            ui.Frame();
            var window = ui.Game.Play.Dashboard.Merchant;
            Assert.Equal("Treasury: 9999 Gold", window.TreasuryText);
            foreach (var item in window.Items)
            {
                var hint = window.HintText(item);
                Assert.Contains(" in stock", hint.Text);
                float right = hint.AbsoluteLeft + hint.AbsoluteWidth;
                Assert.True(right + 8f <= window.PriceSlider(item).Visual.AbsoluteLeft, $"{item}'s line ends at {right}, its slider starts at {window.PriceSlider(item).Visual.AbsoluteLeft}.");
            }
            Assert.EndsWith("99 in stock", window.HintText(ItemType.HazardGear).Text);
            Assert.EndsWith("12 in stock, best Masterwork, 12 worn", window.HintText(ItemType.Respirator).Text);
        }

        [Fact]
        public void DraggingASliderAndPressingApplyChangesTheStallOnTheNextTick()
        {
            var ui = OpenMerchant();
            var game = ui.Game;
            var window = game.Play.Dashboard.Merchant;
            Assert.True(game.Session.DashboardModel.Context.TryGetStall(out var before));

            // Drag the ration slider's thumb to the right end of its track
            var slider = window.RationSlider;
            var track = slider.Visual;
            var thumb = Centre(slider);
            float startX = track.AbsoluteLeft + track.AbsoluteWidth * (float)((slider.Value - slider.Minimum) / (slider.Maximum - slider.Minimum));
            var grab = new Vec2(startX, thumb.Y);
            ui.MoveTo(grab);
            ui.Script.Left = true;
            ui.Frame();
            ui.MoveTo(new Vec2(track.AbsoluteLeft + track.AbsoluteWidth + 40f, thumb.Y));
            ui.Script.Left = false;
            ui.Frame();
            int top = game.Session.DashboardModel.Merchant.Row(ItemType.Ration).MaxPrice; // the slider's range for rations: four times 15g
            Assert.Equal(60, top);
            Assert.Equal(top, (int)slider.Value);
            Assert.Equal($"{top} Gold", window.RationValue.Text);
            Assert.Equal(top, game.Session.DashboardModel.Merchant.RationPrice);

            ui.Click(Centre(window.ApplyButton));
            Assert.StartsWith($"Rates updated: Ration {top}g", window.FeedbackText);
            Assert.True(game.Session.Simulation.Simulation.ActiveStalls[0].RationSellPrice == before.RationSellPrice, "Nothing changes before the tick.");
            ui.Ticks(1);
            Assert.Equal(top, (int)game.Session.Simulation.Simulation.ActiveStalls[0].RationSellPrice);
        }


        [Fact]
        public void AnOpenWindowTakesTheClicksAndItsCloseButtonClosesIt()
        {
            var ui = OpenMerchant();
            var game = ui.Game;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            ui.Click(game.World.View.WorldToScreen(crawler.Position));
            Assert.Equal(default, game.Session.Selection.SelectedCrawler); // the veil is over the map

            ui.Click(Centre(game.Play.Dashboard.Merchant.Window.CloseButton));
            Assert.False(game.Play.Dashboard.Merchant.Window.IsShown);
            Assert.False(game.Session.DashboardModel.Merchant.IsOpen);
            ui.Click(game.World.View.WorldToScreen(crawler.Position));
            Assert.Equal(crawler.Id, game.Session.Selection.SelectedCrawler);
        }

        [Fact]
        public void TheMerchantTerminalLooksAsRecorded()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.TopDown, TicksPerUpdate = 100 }, frames: 3, Width, Height);
            game.Play.Dashboard.TogglePanels();
            game.Session.Simulation.Clock.SetTimeMultiplier(1f);
            game.Session.DashboardModel.OpenMerchant();
            game.Play.Dashboard.Refresh();
            game.RunOneFrame();
            RenderTests.CompareWithReference("render-outpost-merchant-t300", FrameCapture.Capture(game, Width, Height), Width, Height);
        }
    }
}
