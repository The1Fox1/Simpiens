using System.Linq;
using Gum.Wireframe;
using Simpiens.Client.Ui;
using Simpiens.Simulation.Life;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The dossier's tabs (Epic LIFE-1, L1.7, D10; the epic's F4): Crawler, Mind and Today beside the state's badge, one open at a
    /// time and its button lit; Mind shows the mood with its reason and what weighs on it; Today the day's lines; and each tab
    /// ends inside the frame at 720 rows.
    /// </summary>
    public class DossierTabsTests
    {
        [Fact]
        public void TheTabsShowTheCrawlerItsMindAndItsDay()
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            var crawler = ui.Game.Session.Simulation.Host.CrawlerStates.First(c => !c.IsDrifter);
            long now = ui.Game.Session.Simulation.Clock.CurrentTick;
            var life = crawler.Life; // a thought & keepsake, so Mind and Today have live lines (a view test; live scenarios generate them)
            ThoughtRules.Think(ref life, Thought.SleptInABunk, default, (uint)now);
            var peer = ui.Game.Session.Simulation.Host.CrawlerStates.Last(c => !c.IsDrifter && c.AgentId != crawler.AgentId);
            KeepsakeRules.Record(ref life, peer.AgentId, Simpiens.Simulation.Economy.ItemType.CarvedCharm, Simpiens.Simulation.Items.Grades.Standard, (uint)now, isLoved: true, isPartner: false);
            crawler.Life = life;
            ui.Game.Session.DashboardModel.SelectCrawler(crawler.AgentId);
            ui.Game.Play.Dashboard.TogglePanels();
            ui.Frame(10);
            var panels = ui.Game.Play.Dashboard.Panels;
            Assert.Equal(0, panels.TabShown); // the Crawler tab first, as the dossier was

            panels.ShowTab(1);
            ui.Frame(5);
            Assert.Equal(1, panels.TabShown);
            Assert.Contains("(", panels.MindMoodShown); // "Good (+12): Slept in a bunk"
            Assert.Contains("Likes:", panels.MindTasteShown);
            Assert.Contains("Keepsakes: Carved Charm from ", panels.MindKeepsakesShown);
            Assert.Contains(panels.MindLinesShown, l => l.StartsWith("Slept in a bunk +3"));

            panels.ShowTab(2);
            ui.Frame(5);
            Assert.Equal(2, panels.TabShown);
            Assert.Contains(panels.TodayLinesShown, l => l.EndsWith("Slept in a bunk"));

            panels.ShowTab(3);
            ui.Frame(5);
            Assert.Equal(3, panels.TabShown);
            Assert.True(panels.BondsList.Visible);

            panels.ShowTab(0);
            ui.Frame(2);
            Assert.Equal(0, panels.TabShown);
            Assert.True(panels.RecruitButton.Visual.Visible || panels.RecruitButton.Visual.Parent != null);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void EachTabFitsAt720Rows(int tab)
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            var crawler = ui.Game.Session.Simulation.Host.CrawlerStates.First(c => !c.IsDrifter);
            var peers = ui.Game.Session.Simulation.Host.CrawlerStates.Where(c => !c.IsDrifter && c.AgentId != crawler.AgentId).Take(2).ToArray();
            var life = crawler.Life;
            KeepsakeRules.Record(ref life, peers[0].AgentId, Simpiens.Simulation.Economy.ItemType.CarvedCharm, Simpiens.Simulation.Items.Grades.Standard, 10u, isLoved: true, isPartner: false);
            KeepsakeRules.Record(ref life, peers[1].AgentId, Simpiens.Simulation.Economy.ItemType.SilverBand, Simpiens.Simulation.Items.Grades.Standard, 20u, isLoved: true, isPartner: false);
            crawler.Life = life;
            ui.Game.Session.DashboardModel.SelectCrawler(crawler.AgentId);
            ui.Game.Play.Dashboard.TogglePanels();
            ui.Frame(10);
            var panels = ui.Game.Play.Dashboard.Panels;
            panels.ShowTab(tab);
            ui.Frame(5);
            float frame = panels.Root.AbsoluteTop + panels.Root.AbsoluteHeight - DashboardPanels.Outer - DashboardPanels.Margin;
            var list = tab == 1 ? panels.MindList : tab == 2 ? panels.TodayList : panels.BondsList;
            Assert.True(Bottom(list) <= frame, $"Inside the frame: the tab's list ends at {Bottom(list)}, the frame at {frame}.");
        }

        private static float Bottom(GraphicalUiElement control) => control.AbsoluteTop + control.AbsoluteHeight;
    }
}
