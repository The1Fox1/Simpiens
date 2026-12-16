using System.Linq;
using Simpiens.Intervention;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Expedition readiness summary before dispatch in <see cref="ExpeditionModel"/> and <see cref="GuildWindow"/> (Epic UI-6, UI6-3).
    /// </summary>
    public class ExpeditionReadinessTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void ReadinessReportsHazardProtectionAndArmedCoverageFromPartyAndStallPreview()
        {
            var ui = UiDriver.Start(new ClientOptions { PlaytestTools = true }, Width, Height);
            ui.Ticks(20);
            var game = ui.Game;
            var sim = (SimulationManager)game.Session.Simulation.Simulation;
            var guildModel = game.Session.DashboardModel.Guild;
            var expedition = guildModel.Expedition;

            // Sign 2 residents into Party 1 cleanly via AffinityRecord + GuildModel.Recruit + CycleParty
            var candidates = game.Session.Simulation.Registry.ActiveEntities
                .Where(e => e.Agent != null && !e.Agent.IsDrifter)
                .Take(2)
                .ToList();
            foreach (var c in candidates)
            {
                c.Agent.Memory.SetAffinity(WorldRegistry.PlayerEntityId,
                    new Simpiens.Cognition.Social.AffinityRecord(warmth: 60, trust: 80, fear: 0, respect: 40, interactionCount: 1, lastInteractionTick: 0));
            }
            ui.Ticks(1);
            foreach (var c in candidates) guildModel.Recruit(c.Id);
            ui.Ticks(2);
            Assert.Equal(2, sim.Guild.Members.Count);

            guildModel.Open();
            guildModel.ShowExpeditions();
            foreach (var c in candidates)
            {
                guildModel.CycleParty(c.Id);
                ui.Ticks(1);
            }

            // Empty stall hazard gear -> reports unprotected warning
            var stall = sim.ActiveStalls[0];
            sim.UpdateStall(stall.WithHazardGearStock(0));
            expedition.Refresh();
            Assert.Contains("0/2 protected", expedition.ReadinessText);
            Assert.Equal(FeedbackTone.Error, expedition.ReadinessTone);

            // Stock stall with hazard gear and Outfit enabled -> preview raises coverage to 2/2 protected without mutating stall
            sim.UpdateStall(stall.WithHazardGearStock(4));
            expedition.Refresh();
            Assert.Contains("2/2 protected", expedition.ReadinessText);
            Assert.Equal(FeedbackTone.Ok, expedition.ReadinessTone);
            Assert.Equal(4, sim.ActiveStalls[0].SellStockOf(ItemType.HazardGear));

            // GuildWindow exposes the same ReadinessText
            game.Play.Dashboard.Refresh();
            Assert.Equal(expedition.ReadinessText, game.Play.Dashboard.Guild.ReadinessText);
        }
    }
}
