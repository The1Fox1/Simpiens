using System;
using System.Linq;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Planning;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation.Spatial;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// "Why?" Agent Inspector over <see cref="DecisionSummary"/> (Epic UI-6, UI6-2; §3A #10b).
    /// </summary>
    public class DecisionInspectorTests
    {
        private const int Width = 1280, Height = 720;

        [Fact]
        public void EveryConcreteGoapGoalHasAPlayerFacingNameInPlanText()
        {
            var goalTypes = typeof(GoapGoal).Assembly
                .GetTypes()
                .Where(t => !t.IsAbstract && typeof(GoapGoal).IsAssignableFrom(t))
                .ToList();
            Assert.NotEmpty(goalTypes);

            foreach (var type in goalTypes)
            {
                Assert.True(PlanText.IsNamed(type), $"Missing PlanText.Names entry for {type.Name}.");
                string shortName = type.Name.EndsWith("Goal", StringComparison.Ordinal)
                    ? type.Name.Substring(0, type.Name.Length - 4)
                    : type.Name;
                string prose = PlanText.GoalName(shortName);
                Assert.False(string.IsNullOrWhiteSpace(prose));
            }
        }

        [Fact]
        public void MindTabAndInspectorCardDisplayRankedDecisionUtilities()
        {
            var ui = UiDriver.Start(new ClientOptions(), Width, Height);
            ui.Ticks(120);
            var game = ui.Game;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            var agent = crawler.Agent;

            // Populate LastDecision / LastRankedDecision as if the planner scored three goals and then stepped
            var ranked = new DecisionSummary("GOAP new plan", 100, "SatiateHunger", 72.5f, "Rest", 41.0f, "Socialize", 18.0f, base1: 55.8f, weight1: 1.3f);
            agent.ActiveGoal = new Simpiens.Cognition.Planning.Goals.SatiateHungerGoal();
            agent.LastRankedDecision = ranked;
            agent.LastDecision = new DecisionSummary("GOAP step", 120, null, 0f, null, 0f, null, 0f);

            game.Session.DashboardModel.SelectCrawler(crawler.Id);
            ui.Frame(2);

            // Map view InspectorCard shows concise "Why: ..." line for the crawler
            var inspector = game.Play.Dashboard.Inspector;
            Assert.True(inspector.Root.Visible);
            Assert.Contains("Why:", inspector.WhyShown);
            Assert.Contains("Satisfy hunger", inspector.WhyShown);
            Assert.Contains("72.5", inspector.WhyShown);

            // Switch to Ledger -> Mind tab -> shows WHY THIS GOAL headline + top 3 ranked utilities
            game.Play.Dashboard.TogglePanels();
            var panels = game.Play.Dashboard.Panels;
            panels.ShowTab(1);
            ui.Frame(2);

            Assert.Contains("Satisfy hunger", panels.MindWhyShown);
            var lines = panels.MindDecisionLinesShown.ToList();
            Assert.Equal(3, lines.Count);
            Assert.Contains("#1 Satisfy hunger", lines[0]);
            Assert.Contains("base 55.8", lines[0]);
            Assert.Contains("x1.3", lines[0]);
            Assert.Contains("#2 Rest", lines[1]);
            Assert.Contains("#3 Socialize", lines[2]);
        }
    }
}
