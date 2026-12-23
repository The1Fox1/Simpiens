using System.Linq;
using Gum.Wireframe;
using Simpiens.Client.Ui;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Client UI tests for Epic LIFE-3 Plan 1 (L7.4): Mind tab aspiration & petition display,
    /// Grant/Decline command queueing, Alert Rail PetitionRaised auto-clearing, and 1280x720 fit.
    /// </summary>
    public class AspirationUiTests
    {
        [Fact]
        public void MindTabShowsAspirationAndPetitionAndQueuesTypedCommands()
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            var session = ui.Game.Session;
            var crawler = session.Simulation.Host.CrawlerStates.First(c => !c.IsDrifter);
            var peers = session.Simulation.Host.CrawlerStates.Where(c => !c.IsDrifter && c.AgentId != crawler.AgentId).Take(2).ToArray();
            long now = session.Simulation.Clock.CurrentTick;

            var life = crawler.Life;
            life.SetAspiration(AspirationKind.MasterACraft, (uint)now);
            life.SetAspirationProgress(4u);
            life.OpenPetition(PetitionKind.RestockPersonalGood, (uint)(byte)ItemType.CarvedCharm, (uint)now);
            KeepsakeRules.Record(ref life, peers[0].AgentId, ItemType.CarvedCharm, Grades.Standard, (uint)now, isLoved: true, isPartner: false);
            KeepsakeRules.Record(ref life, peers[1].AgentId, ItemType.SilverBand, Grades.Standard, (uint)now, isLoved: true, isPartner: false);
            crawler.Life = life;

            session.DashboardModel.SelectCrawler(crawler.AgentId);
            ui.Game.Play.Dashboard.TogglePanels();
            var panels = ui.Game.Play.Dashboard.Panels;
            panels.ShowTab(1);
            ui.Frame(5);

            Assert.Equal("Aspiration: Master a craft (4/6)", panels.MindAspirationShown);
            Assert.Equal("Petition: Stall restock", panels.MindPetitionShown);
            Assert.Contains("asked the stall to restock a keepsake", session.DashboardModel.Dossier.Mind.PetitionLine);
            Assert.True(panels.GrantPetitionButton.Visual.Visible);
            Assert.True(panels.DeclinePetitionButton.Visual.Visible);

            // Verify 720p layout fits with keepsakes + aspiration + open petition simultaneously shown
            float frame = panels.Root.AbsoluteTop + panels.Root.AbsoluteHeight - DashboardPanels.Outer - DashboardPanels.Margin;
            float bottom = panels.MindList.AbsoluteTop + panels.MindList.AbsoluteHeight;
            Assert.True(bottom <= frame, $"MindList ends at {bottom}, frame ends at {frame}.");

            // Grant queues typed AnswerPetition command
            Assert.True(session.DashboardModel.Dossier.CanAnswerPetition);
            session.DashboardModel.Dossier.AnswerPetition(grant: true);
            var intervention = (IPlayerInterventionService)session.Simulation.Services.GetService(typeof(IPlayerInterventionService));
            Assert.True(intervention.TryDequeueInfluence(out var cmd));
            Assert.Equal(InfluenceCommandType.AnswerPetition, cmd.CommandType);
            Assert.Equal(crawler.AgentId, cmd.AnswerPetition.CrawlerId);
            Assert.True(cmd.AnswerPetition.Grant);

            // Decline queues typed AnswerPetition command with Grant == false
            session.DashboardModel.Dossier.AnswerPetition(grant: false);
            Assert.True(intervention.TryDequeueInfluence(out var declineCmd));
            Assert.Equal(InfluenceCommandType.AnswerPetition, declineCmd.CommandType);
            Assert.False(declineCmd.AnswerPetition.Grant);
        }

        [Fact]
        public void AlertModelSurfacesOpenPetitionAndAutoClearsWhenResolved()
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            var session = ui.Game.Session;
            var crawler = session.Simulation.Host.CrawlerStates.First(c => !c.IsDrifter);
            uint now = (uint)session.Simulation.Clock.CurrentTick;

            var life = crawler.Life;
            life.OpenPetition(PetitionKind.RecruitToGuild, 5u, now);
            crawler.Life = life;

            session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(
                ChronicleEventType.PetitionRaised,
                crawler.AgentId,
                SimulationManager.PlayerEntityId,
                0,
                now,
                ChronicleIntensity.Notable,
                (byte)PetitionKind.RecruitToGuild));

            var alerts = session.DashboardModel.Alerts;
            alerts.Refresh();
            Assert.Contains(alerts.Items, a => a.Title == "Petition" && a.FocusEntity == crawler.AgentId);

            // Resolving the petition auto-clears it on the next Refresh
            life.ResolvePetition(PetitionState.Declined, now + 1u);
            crawler.Life = life;
            alerts.Refresh();
            Assert.DoesNotContain(alerts.Items, a => a.Title == "Petition" && a.FocusEntity == crawler.AgentId);

            // Fulfilled aspiration shows as Milestone
            session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(
                ChronicleEventType.AspirationFulfilled,
                crawler.AgentId,
                default,
                0,
                now + 2u,
                ChronicleIntensity.Dramatic,
                (byte)AspirationKind.MasterACraft));
            alerts.Refresh();
            Assert.Contains(alerts.Items, a => a.Title == "Dream fulfilled" && a.Severity == AlertSeverity.Milestone);
        }
    }
}
