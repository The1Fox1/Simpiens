using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Narrative;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Life;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The dossier's Mind and Today, as models (Epic LIFE-1, L1.5, D10): a crawler's mood, band and reason, its terms and
    /// thoughts by size with their time left, and its day since midnight told from its thoughts and the chronicle's dramatic
    /// lines, newest first, nothing told twice.
    /// </summary>
    public sealed class LifeModelsTests
    {
        private static readonly EntityId Ama = new EntityId(1u, 0u, 0u, 1u), Bram = new EntityId(2u, 0u, 0u, 2u);
        private static string Names(EntityId id) => id == Bram ? "Bram" : id == Ama ? "Ama" : null;

        // Day 2's midnight: day 1 runs from 06:00 (tick 0) for 18 hours
        private static readonly long Midnight = 18L * DayClock.TicksPerHour;

        private static AgentState Crawler(in AgentNeeds needs, params (Thought Thought, EntityId Subject, uint Tick)[] thoughts)
        {
            var state = new AgentState(Ama) { Needs = needs };
            var life = default(CrawlerLife);
            foreach (var t in thoughts) ThoughtRules.Think(ref life, t.Thought, t.Subject, t.Tick);
            state.Life = life;
            return state;
        }

        [Fact]
        public void TheMindReadsMoodAndItsReasons()
        {
            long now = Midnight + 8 * DayClock.TicksPerHour;
            var state = Crawler(new AgentNeeds(30f, 80f, 60f),
                (Thought.SleptInABunk, default, (uint)(now - 60)), (Thought.FriendDied, Bram, (uint)(now - 30)), (Thought.AGoodTalk, default, (uint)(now - 20)), (Thought.AGoodTalk, default, (uint)(now - 10)));
            var mind = new MindModel();
            mind.Refresh(state, now, Names);
            Assert.True(mind.HasCrawler);
            Assert.Equal(-15, mind.Mood); // comfortable 4, a bunk 3, two talks 3, Bram's death -25
            Assert.Equal(MoodBand.Low, mind.Band);
            Assert.Equal("Low (-15)", mind.MoodText);
            Assert.Equal("Bram died", mind.Reason);
            Assert.Equal("Bram died", mind.ReasonInLine); // a name keeps its capital
            Assert.Equal("Low: Bram died. Health 100%.", DossierModel.MoodText(Simpiens.Presentation.Art.People.Mood.Low, 100f, false, mind.ReasonInLine));
            Assert.Equal("Comfortable +4", mind.Lines[0].Text); // the need terms first
            Assert.Equal("Bram died -25 · 4 days left", mind.Lines[1].Text);
            Assert.Equal("A good talk ×2 +3 · 5 h left", mind.Lines[2].Text);
            Assert.Equal("Slept in a bunk +3 · 13 h left", mind.Lines[3].Text);
            Assert.Equal(4, mind.Lines.Count);

            var good = new MindModel();
            good.Refresh(Crawler(new AgentNeeds(30f, 80f, 60f), (Thought.RescuedBy, Bram, (uint)now), (Thought.AGoodMeal, default, (uint)now)), now, Names);
            Assert.Equal(MoodBand.Good, good.Band);
            Assert.Equal("Rescued by Bram", good.Reason);
            Assert.Equal("rescued by Bram", good.ReasonInLine);
            Assert.Equal("Happy: rescued by Bram. Health 100%.", DossierModel.MoodText(Simpiens.Presentation.Art.People.Mood.Happy, 100f, false, good.ReasonInLine));
            Assert.Equal("Hungry. Health 80%.", DossierModel.MoodText(Simpiens.Presentation.Art.People.Mood.Hungry, 80f, false, "hungry")); // the body's moods keep their words

            var hungry = new MindModel();
            hungry.Refresh(Crawler(new AgentNeeds(90f, 80f, 60f)), now, Names);
            Assert.Equal("Starving", hungry.Reason);
            Assert.Equal(MoodBand.Low, hungry.Band);

            // A want (Epic LIFE-1 plan 2, W.4): listed after the thoughts, with its time left, never the reason
            var wanting = Crawler(new AgentNeeds(30f, 80f, 60f));
            var life = wanting.Life;
            WantRules.Add(ref life, new WantSlot { Want = (ushort)Want.SeeAFriend, ExpiresAt = (uint)(now + 9 * DayClock.TicksPerHour), Friend = Bram });
            wanting.Life = life;
            var wants = new MindModel();
            wants.Refresh(wanting, now, Names);
            Assert.Equal("Wants: to see Bram · 9 h left", wants.Lines[wants.Lines.Count - 1].Text);
            Assert.NotEqual("to see Bram", wants.Reason);

            var none = new MindModel();
            none.Refresh(null, now, Names);
            Assert.False(none.HasCrawler);
            Assert.Empty(none.Lines);
        }

        [Fact]
        public void AThoughtNamesItsSubjectOrSomeone()
        {
            var life = default(CrawlerLife);
            ThoughtRules.Think(ref life, Thought.FriendDied, Bram, 10u);
            ThoughtRules.Think(ref life, Thought.RescuedBy, new EntityId(9u, 0u, 0u, 9u), 10u);
            Assert.Equal("Bram died", LifeTexts.Thought(life.ThoughtAt(0), life, Names));
            Assert.Equal("Rescued by someone", LifeTexts.Thought(life.ThoughtAt(1), life, Names));
            Assert.Equal("Someone died", LifeTexts.Thought(life.ThoughtAt(0), life, null));
            Assert.Equal("2 days left", LifeTexts.Left(50L * DayClock.TicksPerHour));
            Assert.Equal("5 h left", LifeTexts.Left(5L * DayClock.TicksPerHour + 10));
            Assert.Equal("40 min left", LifeTexts.Left(40L * DayClock.TicksPerMinute));
            Assert.Equal("07:40", LifeTexts.Clock(100L * DayClock.TicksPerMinute));
            Assert.Equal(0L, LifeTexts.DayStart(5L * DayClock.TicksPerHour));
            Assert.Equal(Midnight, LifeTexts.DayStart(Midnight + 3L * DayClock.TicksPerHour));
        }

        [Fact]
        public void TodayTellsTheDayNewestFirst()
        {
            long now = Midnight + 12 * DayClock.TicksPerHour; // 12:00 on day 2
            uint woke = (uint)(Midnight + 7 * DayClock.TicksPerHour), ate = (uint)(Midnight + 8 * DayClock.TicksPerHour), rescued = (uint)(Midnight + 10 * DayClock.TicksPerHour);
            var state = Crawler(new AgentNeeds(30f, 80f, 60f),
                (Thought.AGoodTalk, default, (uint)(Midnight - 60)), // yesterday evening: not today
                (Thought.SleptInABunk, default, woke), (Thought.AGoodMeal, default, ate), (Thought.RescuedBy, Bram, rescued));
            var chronicle = new NarrativeChronicleService();
            uint tantrum = (uint)(Midnight + 9 * DayClock.TicksPerHour);
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TantrumStarted, Ama, default, 0, tantrum, ChronicleIntensity.Dramatic));
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerRescued, Bram, Ama, 0, rescued, ChronicleIntensity.Dramatic, 1f)); // the thought tells it
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireGossip, Ama, Bram, 0, tantrum + 5, ChronicleIntensity.Notable)); // routine: not told
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TantrumStarted, Ama, default, 0, (uint)(Midnight - 100), ChronicleIntensity.Dramatic)); // yesterday
            var today = new DayLogModel();
            today.Refresh(state, now, chronicle, new Words(), Names);
            Assert.True(today.HasCrawler);
            Assert.Equal(new[] { "10:00  Rescued by Bram", "09:00  TantrumStarted", "08:00  A good meal", "07:00  Slept in a bunk" }, Shown(today));
        }

        /// <summary>
        /// The day's intention in the dossier and the day log (Epic LIFE-1 plan 3, V.1, D38): on a day off, "Today: a day off."
        /// beside the mood and the day opening with its waking, "Woke, meaning to rest"; nothing of the sort on a working day or
        /// before one is drawn.
        /// </summary>
        [Fact]
        public void TheDayOffIsToldInTheDossierAndTheDay()
        {
            Assert.Equal("Today: a day off.", LifeTexts.TodayLine(DayIntention.Rest));
            Assert.Equal(string.Empty, LifeTexts.TodayLine(DayIntention.Work));
            var state = Crawler(new AgentNeeds(30f, 80f, 60f));
            long now = Midnight + 12 * DayClock.TicksPerHour; // 12:00 on day 2
            var routine = state.RoutineAt((uint)now);
            var today = new DayLogModel();
            today.Refresh(state, now, null, null, Names);
            Assert.Empty(today.Lines); // no intention drawn: no waking line
            var life = state.Life;
            life.SetIntention(DayIntention.Rest, routine.Day);
            state.Life = life;
            today.Refresh(state, now, null, null, Names);
            Assert.Equal(new[] { LifeTexts.Clock(routine.WakesAt) + "  Woke, meaning to rest" }, Shown(today)); // a record that doesn't know when it woke
            Assert.Equal(DayIntention.Rest, state.IntentionAt((uint)now));
            life.Woke((uint)(routine.WakesAt + 30 * DayClock.TicksPerMinute)); // up half an hour after its waking hour (Epic PLACES plan 1, G.3)
            state.Life = life;
            today.Refresh(state, now, null, null, Names);
            Assert.Equal(new[] { LifeTexts.Clock(routine.WakesAt + 30 * DayClock.TicksPerMinute) + "  Woke, meaning to rest" }, Shown(today));
        }

        /// <summary>
        /// The outpost's pulse (Epic LIFE-1 plan 3, V.2, D38), on the real outpost: at 08:00 most residents are at work and none
        /// asleep; at 03:00 most are asleep; its words count them. (At 09:00 until Epic PLACES plan 2's M.4: on the re-laid floor
        /// the first sales of the day fall at 09:00 on this seed, half at work, and from 06:30 to 08:30 nine to twelve of twelve.)
        /// </summary>
        [Fact]
        public void TheOutpostsPulseTurnsWithTheDay()
        {
            using var sim = Simpiens.Hosting.LocalSimulation.Create(Simpiens.Simulation.SimulationSettings.DefaultSeed);
            sim.Respawn(Simpiens.Core.Session.OutpostSession.SessionId);
            for (int t = 0; t < 2 * DayClock.TicksPerHour; t++) sim.Step(1); // 08:00 on day 1, a tick at a time as cognition lands
            var morning = OutpostPulse.Of(sim.Registry.ActiveEntities);
            Assert.True(morning.Residents >= 10 && morning.Asleep == 0 && morning.Working * 2 > morning.Residents, $"08:00: {morning.Words} of {morning.Residents}");
            for (int t = 0; t < 19 * DayClock.TicksPerHour; t++) sim.Step(1); // 03:00 on day 2
            var night = OutpostPulse.Of(sim.Registry.ActiveEntities);
            Assert.True(night.Asleep * 2 > night.Residents, $"03:00: {night.Words}");
            Assert.Equal($"{night.Asleep} asleep · {night.Working} at work · {night.Leisure} at leisure", night.Words);
        }

        /// <summary>
        /// What the frames say a crawler is doing (Epic LIFE-1 plan 3, V.4, D38): a begun spell's activity, nothing on its way there,
        /// so the scene hangs the spell's icon over it once it sits down to it.
        /// </summary>
        [Fact]
        public void TheFramesCarryWhatACrawlerIsDoing()
        {
            var state = new AgentState(Ama);
            Assert.Equal(Activity.None, Simpiens.Presentation.WorldViewFrame.ActivityOf(state));
            var spell = new Simpiens.Cognition.Contracts.RecreateIntent(Ama, 0, Activity.Ale, 0, null);
            state.CurrentIntent = spell;
            Assert.Equal(Activity.None, Simpiens.Presentation.WorldViewFrame.ActivityOf(state)); // still walking there
            spell.Begun = true;
            Assert.Equal(Activity.Ale, Simpiens.Presentation.WorldViewFrame.ActivityOf(state));
            Assert.Equal("activity/ale", Simpiens.Presentation.Art.ArtKeys.Activity(Activity.Ale));
        }

        /// <summary>
        /// Epic LIFE-2 Plan 1 (L4.6): Dossier affinity rows surface chemistry ("clicks" / "prickly") only once felt
        /// (<see cref="Simpiens.Cognition.Social.KnownFact.ChemistryFelt"/>), build concise tooltips with learned social facts
        /// and last talk topic, and allocate zero bytes when refreshed with unchanged affinity state.
        /// </summary>
        [Fact]
        public void DossierSurfacesChemistryAndKnownFactsOnlyOnceFelt()
        {
            using var sim = Simpiens.Hosting.LocalSimulation.Create(424242);
            sim.Respawn(Simpiens.Core.Session.OutpostSession.SessionId);
            var pawns = new List<Simpiens.Simulation.WorldEntity>();
            foreach (var e in sim.Registry.ActiveEntities)
                if (e.Type == Simpiens.Simulation.Spatial.EntityType.Pawn && e.Agent != null && !e.Agent.IsDrifter)
                    pawns.Add(e);
            Assert.True(pawns.Count >= 2);
            var a = pawns[0];
            var b = pawns[1];

            var context = DashboardContext.From(sim.Services);
            var dossier = new DashboardModel(context).Dossier;

            // 1. Before talking: record exists without ChemistryFelt — no chemistry cue or tip leaked.
            a.Agent.Memory.RecordInteraction(b.Id, deltaWarmth: 12, deltaTrust: 8, deltaFear: 0, deltaRespect: 4, 100);
            dossier.Refresh(a.Id);
            var before = dossier.AffinityRows[0];
            Assert.Equal(b.Id, before.PeerId);
            Assert.DoesNotContain("clicks", before.Line);
            Assert.DoesNotContain("prickly", before.Line);
            Assert.Equal(string.Empty, before.Tip);

            // 2. After learning ChemistryFelt + social facts + last talk flags: tooltip populated and chemistry surfaced.
            byte talkFlags = Simpiens.Simulation.Social.ConversationTable.UpdateTalkFlags(0,
                Simpiens.Simulation.Social.ConversationTopic.WorkAndCraft,
                Simpiens.Simulation.Social.ConversationOutcome.Warm);
            a.Agent.Memory.RecordSocialState(b.Id,
                Simpiens.Cognition.Social.BondStage.None,
                Simpiens.Cognition.Social.KnownFact.ChemistryFelt | Simpiens.Cognition.Social.KnownFact.Passion | Simpiens.Cognition.Social.KnownFact.Taste,
                talkFlags, 100);
            dossier.Refresh(a.Id);
            var after = dossier.AffinityRows[0];
            Assert.Contains("Chemistry:", after.Tip);
            Assert.Contains("Knows their: craft, tastes", after.Tip);
            Assert.Contains("Last talk:", after.Tip);

            // Verify explicit inline cue formatting for strong chemistry labels
            string clicksTip = DossierModel.FormatAffinityTip("Bram",
                new Simpiens.Cognition.Social.AffinityRecord(25, 20, 0, 10, 4, 100,
                    Simpiens.Cognition.Social.BondStage.None,
                    Simpiens.Cognition.Social.KnownFact.ChemistryFelt | Simpiens.Cognition.Social.KnownFact.Want,
                    talkFlags),
                "clicks", hasPeerAgent: true);
            Assert.Contains("Chemistry: clicks — easy rapport", clicksTip);
            Assert.Contains("Knows their: wants", clicksTip);
            Assert.Contains("Last talk: talked craft warmly with Bram.", clicksTip);

            string pricklyTip = DossierModel.FormatAffinityTip("Bram",
                new Simpiens.Cognition.Social.AffinityRecord(-5, 0, 0, 0, 2, 100,
                    Simpiens.Cognition.Social.BondStage.None,
                    Simpiens.Cognition.Social.KnownFact.ChemistryFelt, 0),
                "prickly", hasPeerAgent: true);
            Assert.Contains("Chemistry: prickly — rubs the wrong way", pricklyTip);

            // 3. Steady-state cached refresh: formatting cache reuses identical Line/Tip string references (0 new strings).
            string cachedLine = after.Line;
            string cachedTip = after.Tip;
            dossier.Refresh(a.Id);
            Assert.Same(cachedLine, dossier.AffinityRows[0].Line);
            Assert.Same(cachedTip, dossier.AffinityRows[0].Tip);
        }

        /// <summary>
        /// Epic LIFE-2 Plan 1 (L4.6): L4 conversation thoughts render cleanly in the dossier's Today tab without chronicle flooding.
        /// </summary>
        [Fact]
        public void DayLogShowsNewConversationThoughtsWithoutFlooding()
        {
            long now = Midnight + 12 * DayClock.TicksPerHour;
            uint t1 = (uint)(Midnight + 8 * DayClock.TicksPerHour);
            uint t2 = (uint)(Midnight + 9 * DayClock.TicksPerHour);
            uint t3 = (uint)(Midnight + 10 * DayClock.TicksPerHour);
            var state = Crawler(new AgentNeeds(30f, 80f, 60f),
                (Thought.AwkwardTalk, Bram, t1),
                (Thought.ComfortedBy, Bram, t2),
                (Thought.HeardGoodNews, default, t3));

            var chronicle = new NarrativeChronicleService();
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireGossip, Ama, Bram, 0, t1, ChronicleIntensity.Notable,
                Simpiens.Simulation.Social.ConversationTable.PackExtra(Simpiens.Simulation.Social.ConversationTopic.WorkAndCraft, Simpiens.Simulation.Social.ConversationOutcome.Awkward)));
            chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CampfireGossip, Ama, Bram, 0, t2, ChronicleIntensity.Notable,
                Simpiens.Simulation.Social.ConversationTable.PackExtra(Simpiens.Simulation.Social.ConversationTopic.VentAndComfort, Simpiens.Simulation.Social.ConversationOutcome.Warm)));

            var today = new DayLogModel();
            today.Refresh(state, now, chronicle, new Words(), Names);
            Assert.Equal(new[] { "10:00  Heard good news", "09:00  Comforted by Bram", "08:00  Awkward talk with Bram" }, Shown(today));
        }

        /// <summary>
        /// Epic LIFE-2 Plan 2 (L5.6): MindModel surfaces tastes and keepsakes, MerchantModel exposes all 6 personal goods,
        /// and StationModel exposes Forge recipes for CarvedCharm and SilverBand.
        /// </summary>
        [Fact]
        public void MindShowsTastesAndKeepsakesAndMerchantAndForgeExposePersonalGoods()
        {
            long now = Midnight + 10 * DayClock.TicksPerHour;
            var state = Crawler(new AgentNeeds(30f, 80f, 60f));
            var life = state.Life;
            life.SetTastes(TasteTag.Crafted, TasteTag.Sweet);
            KeepsakeRules.Record(ref life, Bram, Simpiens.Simulation.Economy.ItemType.CarvedCharm, Simpiens.Simulation.Items.Grades.Standard, (uint)now, isLoved: true, isPartner: false);
            state.Life = life;

            var mind = new MindModel();
            mind.Refresh(state, now, Names);
            Assert.Equal("Likes: Crafted · Dislikes: Sweet", mind.TasteLine);
            Assert.Single(mind.Keepsakes);
            Assert.Equal("Carved Charm from Bram", mind.Keepsakes[0]);
            Assert.Equal("Keepsakes: Carved Charm from Bram", mind.KeepsakeLine);

            using var sim = Simpiens.Hosting.LocalSimulation.Create(Simpiens.Simulation.SimulationSettings.DefaultSeed);
            sim.Respawn(Simpiens.Core.Session.OutpostSession.SessionId);
            var model = new DashboardModel(DashboardContext.From(sim.Services));
            model.OpenMerchant();
            model.Refresh();
            var personal = Simpiens.Simulation.Items.ItemCatalog.InCategory(Simpiens.Simulation.Items.ItemCategory.Personal);
            Assert.Equal(6, personal.Count);
            foreach (var good in personal)
            {
                Assert.NotNull(model.Merchant.Row(good));
            }

            int forge = sim.Simulation.Workshops.IndexOf(Simpiens.Simulation.Items.StationKind.Forge);
            Assert.True(forge >= 0);
            Assert.Equal(Simpiens.Simulation.Items.StationKind.Forge, Simpiens.Simulation.Items.RecipeBook.For(Simpiens.Simulation.Economy.ItemType.CarvedCharm)?.Station);
            Assert.Equal(Simpiens.Simulation.Items.StationKind.Forge, Simpiens.Simulation.Items.RecipeBook.For(Simpiens.Simulation.Economy.ItemType.SilverBand)?.Station);
            model.OpenStation(forge);
            model.Refresh();
            Assert.Contains(model.Stations.Recipes, m => m.Item == Simpiens.Simulation.Economy.ItemType.CarvedCharm);
            Assert.Contains(model.Stations.Recipes, m => m.Item == Simpiens.Simulation.Economy.ItemType.SilverBand);
        }

        private static List<string> Shown(DayLogModel today)
        {
            var shown = new List<string>();
            foreach (var line in today.Lines) shown.Add(line.Shown);
            return shown;
        }

        /// <summary>The chronicle's words, by event type: enough to tell which lines are told.</summary>
        private sealed class Words : INarrativeFormatter
        {
            public string FormatEvent(in ChronicleEvent evt) => evt.EventType.ToString();
        }
    }
}
