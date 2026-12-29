using System;
using System.IO;
using System.Linq;
using Simpiens.Cognition;
using Simpiens.Cognition.Social;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Hosting;
using Simpiens.Intervention;
using Simpiens.Presentation;
using Simpiens.Presentation.Cutscenes;
using Simpiens.Presentation.Dashboard;
using Simpiens.Presentation.Dressing;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Descent;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Workshops;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Epic 12 Plan 3 (D3.5) verification suite covering Floor-aware Header/Scout UI, Gate picking,
    /// Descent packing modal &amp; live relocation, 5-tab Hall of Legends, Run Victory modal &amp; save suppression,
    /// Floor 2 biome tinting, Descent/Victory cutscenes, and 720p visual capture output.
    /// </summary>
    public class DescentUiAndLegendsTests
    {
        private const int Width = 1280, Height = 720;

        private static string OutputDir
        {
            get
            {
                string dir = Path.Combine(AppContext.BaseDirectory, "render-output");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static void SaveCapture(string fileName, SimpiensGame game)
            => Png.Write(Path.Combine(OutputDir, fileName), Width, Height, FrameCapture.Capture(game, Width, Height));

        private static IPlayerInterventionService Commands(LocalSimulation sim)
            => (IPlayerInterventionService)sim.Services.GetService(typeof(IPlayerInterventionService));

        private static void BreachFloor1Gate(LocalSimulation sim)
        {
            var service = sim.Simulation.Creatures;
            var web = service.Lairs.First(l => l.Definition.Key == Floor1Layout.SpinnerWeb);
            for (int slot = 0; slot < web.Pack; slot++)
            {
                if (web.MemberIn(slot) != default)
                    Assert.True(service.Slay((ICreatureWorld)sim.Simulation, web.MemberIn(slot), (uint)sim.Clock.CurrentTick));
            }
            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var keeper) && keeper.Kind == CreatureKind.Gatekeeper);
            keeper.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.GateBreached) == 0; t++)
            {
                hero.Position = keeper.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, keeper.Id);
                sim.Step(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.GateBreached) != 0, "Floor 1 gate must be breached.");
        }

        private static void TriggerFloor2Victory(LocalSimulation sim)
        {
            var service = sim.Simulation.Creatures;
            // Clear any non-gate guard lair if present
            foreach (var lair in service.Lairs.Where(l => l.Definition.Key == Floor2Layout.SanctumGuard))
            {
                for (int slot = 0; slot < lair.Pack; slot++)
                {
                    if (lair.MemberIn(slot) != default)
                        service.Slay((ICreatureWorld)sim.Simulation, lair.MemberIn(slot), (uint)sim.Clock.CurrentTick);
                }
            }
            var gate = service.Lairs.First(l => l.Definition.GuardsGate);
            Assert.True(service.TryGet(gate.MemberIn(0), out var warden) && warden.Kind == CreatureKind.WardenOfTheDeep);
            warden.Health = 1f;
            var hero = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            var heroEntity = sim.Registry.GetEntity(hero.AgentId);
            for (int t = 0; t < 200 && (sim.Simulation.WorldFlags & WorldFlags.RunVictory) == 0; t++)
            {
                hero.Position = warden.Position + new Vec2(1.3f, 0f);
                hero.NextSwingAt = 0;
                service.AskSwing(heroEntity, warden.Id);
                sim.Step(1);
            }
            Assert.True((sim.Simulation.WorldFlags & WorldFlags.RunVictory) != 0, "Floor 2 RunVictory must trigger when Warden falls.");
        }

        private static void PrepareBreachedFloor1(LocalSimulation sim)
        {
            BreachFloor1Gate(sim);

            var sm = (SimulationManager)sim.Simulation;
            var guild = sim.Simulation.Guild;
            var host = (IGuildHost)sim.Simulation;
            var residents = sim.Host.CrawlerStates.Where(s => !s.IsDrifter).ToArray();
            // Recruit 2 guild members so the descent roster includes Guild + Partner + Story followers
            for (int i = 0; i < 2 && i < residents.Length; i++)
            {
                var r = residents[i];
                r.Memory.SetAffinity(WorldRegistry.PlayerEntityId, new AffinityRecord(65, 85, 0, 0, 1, 0));
                Assert.Equal(GuildRules.Check.Ok, guild.Recruit(host, r.AgentId, sim.Simulation.Economy.Guild.MaxWage, (uint)sim.Clock.CurrentTick));
            }
            if (residents.Length >= 3)
            {
                uint nowTick = (uint)sim.Clock.CurrentTick;
                var life2 = residents[2].Life;
                life2.SetPartner(residents[0].AgentId, nowTick);
                residents[2].Life = life2;
                var life0 = residents[0].Life;
                life0.SetPartner(residents[2].AgentId, nowTick);
                residents[0].Life = life0;
            }

            // Build a non-business Forge so 50% salvage refund is non-zero
            var map = sim.Host.ActiveMap;
            for (int i = 0; i < map.Stations.Count; i++)
            {
                if (map.Stations[i].Kind == StationKind.Forge && !sm.Workshops.IsBusinessStation(i))
                {
                    if (sm.Workshops.CanBuild(sm, i) == WorkshopRules.Check.Ok)
                        sm.Workshops.Build(sm, i, (uint)sim.Clock.CurrentTick);
                    break;
                }
            }
            sm.UpdateStall(sm.ActiveStalls[0]
                .WithStock(ItemType.IronOre, 6)
                .WithStock(ItemType.MedicinalHerb, 4));
        }

        [Fact]
        public void HeaderIsFloorAwareCapsStaplesAndFitsAt720pOnFloor2()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var sim = ui.Game.Session.Simulation;

            var model = ui.Game.Session.DashboardModel;
            model.Refresh();
            Assert.Equal("Floor 1 · The Outpost", model.Header.Place);
            Assert.True(model.Header.Stock.Count <= 3, $"Header stock must be <= 3 icons, got {model.Header.Stock.Count}.");
            Assert.False(model.Header.CanDescend);

            // Breach Floor 1 gate and verify Descent banner state
            BreachFloor1Gate(sim);
            ui.Ticks(1);
            model.Refresh();
            Assert.True(model.Header.CanDescend);
            Assert.Contains("Floor 2", model.Header.DescentBannerText);

            // Descend live to Floor 2 and verify HeaderPlace, staples (<=3), and non-overlapping layout at 1280x720
            Commands(sim).QueueInfluence(InfluenceEvent.CreateDescend("Player"));
            ui.Ticks(2);
            Assert.Equal(2, sim.Simulation.FloorIndex);
            ui.Frame();
            model.Refresh();

            Assert.Equal("Floor 2 · The Sunken Galleries", model.Header.Place);
            Assert.True(model.Header.Stock.Count <= 3, $"Floor 2 header stock must be <= 3 icons, got {model.Header.Stock.Count}.");
            Assert.False(model.Header.CanDescend);

            var header = ui.Game.Play.Dashboard.Header;
            float leftEdge = header.Left.AbsoluteRight;
            float rightEdge = header.Right.AbsoluteLeft;
            Assert.True(leftEdge < rightEdge, $"Floor 2 HeaderBar overlaps at 1280x720: leftRight={leftEdge:F1} >= rightLeft={rightEdge:F1}");
        }

        [Fact]
        public void ExpeditionBuilderOffersScoutTargetsWithOneToTwoMemberCap()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(20);

            var host = (IGuildHost)sim.Simulation;
            var guild = sim.Simulation.Guild;
            var members = sim.Host.CrawlerStates.Where(s => !s.IsDrifter).Take(3).ToArray();
            foreach (var m in members)
            {
                m.Memory.SetAffinity(WorldRegistry.PlayerEntityId, new AffinityRecord(65, 85, 0, 0, 1, 0));
                Assert.Equal(GuildRules.Check.Ok, guild.Recruit(host, m.AgentId, sim.Simulation.Economy.Guild.MaxWage, (uint)sim.Clock.CurrentTick));
            }
            Assert.Equal(GuildRules.Check.Ok, guild.FormParty(host, new FormPartyCommand(1, members.Take(2).Select(m => m.AgentId).ToArray()), (uint)sim.Clock.CurrentTick));
            members[0].Skills.Practise(Skill.Scouting, 120, out _);

            var model = new DashboardModel(DashboardContext.From(sim.Services));
            model.OpenGuild();
            var exp = model.Guild.Expedition;
            exp.Refresh();

            // Default Floor 1 first target remains unchanged (not Scout)
            Assert.False(exp.IsScout);
            Assert.Contains(exp.Targets, t => t.Kind == ExpeditionKind.Scout);

            for (int i = 0; i < exp.Targets.Count && !exp.IsScout; i++) exp.NextTarget();
            Assert.True(exp.IsScout);
            Assert.True(exp.CanDispatch, exp.DispatchText);
            Assert.Contains("scout", exp.DispatchText, StringComparison.OrdinalIgnoreCase);

            // Adding a 3rd member blocks Scout dispatch (1-2 member cap)
            Assert.Equal(GuildRules.Check.Ok, guild.FormParty(host, new FormPartyCommand(1, members.Select(m => m.AgentId).ToArray()), (uint)sim.Clock.CurrentTick));
            exp.Refresh();
            Assert.False(exp.CanDispatch);
            Assert.Contains("1-2", exp.ReadinessText);

            // Drop back to 2 members and dispatch Scout expedition
            Assert.Equal(GuildRules.Check.Ok, guild.FormParty(host, new FormPartyCommand(1, members.Take(2).Select(m => m.AgentId).ToArray()), (uint)sim.Clock.CurrentTick));
            exp.Refresh();
            Assert.True(exp.CanDispatch);
            exp.Dispatch();
            sim.Step(1);
            Assert.True(guild.Parties[0].IsOut && guild.Parties[0].Expedition.Kind == ExpeditionKind.Scout);
        }

        [Fact]
        public void GatePickHoverContextMenuAndClickRouteDescentModal()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var sim = ui.Game.Session.Simulation;
            var map = sim.Host.Current.Map;
            int gatePoi = -1;
            for (int i = 0; i < map.Pois.Count; i++)
                if (map.Pois[i].Kind == PoiKind.DescentGate) { gatePoi = i; break; }
            Assert.True(gatePoi >= 0, "Floor 1 must contain a DescentGate POI.");

            var gateId = GatePick.Of(gatePoi);
            Assert.True(GatePick.TryIndex(gateId, map, out int found));
            Assert.Equal(gatePoi, found);

            var ctx = DashboardContext.From(sim.Services);
            var frame = ui.Game.Session.Frames.Current;

            // Sealed hover & context menu
            string sealedHover = MapHoverTexts.Describe(ctx, frame, gateId);
            Assert.Contains("sealed", sealedHover, StringComparison.OrdinalIgnoreCase);

            var model = ui.Game.Session.DashboardModel;
            model.PanelsVisible = false;
            model.ContextMenu.OpenAt(new Vec2(100f, 100f), map.Pois[gatePoi].Position, gateId, frame);
            Assert.True(model.ContextMenu.IsOpen);
            Assert.Contains(model.ContextMenu.Actions, a => a.Kind == ContextActionKind.PrepareDescent && !a.Enabled);

            // Breach gate -> open hover, enabled context menu, and click opens DescentModal
            BreachFloor1Gate(sim);
            ui.Ticks(1);
            frame = ui.Game.Session.Frames.Current;
            string openHover = MapHoverTexts.Describe(ctx, frame, gateId);
            Assert.Contains("open", openHover, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Floor 2", openHover);

            model.ContextMenu.OpenAt(new Vec2(100f, 100f), map.Pois[gatePoi].Position, gateId, frame);
            Assert.Contains(model.ContextMenu.Actions, a => a.Kind == ContextActionKind.PrepareDescent && a.Enabled);

            bool requested = false;
            model.DescentModalRequested += () => requested = true;
            sim.Sectors.SetExplored(Floor1Layout.OldStairSectorId, true);
            // FogOfWar starts FadeStart on the first frame seeing the ChartedMask change, then clears after FadeSeconds (1.5s)
            ui.Ticks(1);
            ui.Ticks(20);
            var gatePos = map.Pois[gatePoi].Position;
            ui.Game.World.ReleaseCamera();
            ui.Game.World.Rig.Pan(gatePos - ui.Game.World.Rig.Position);
            ui.Frame();

            // Probe around the gate's projected position so we click an actual drawn gate pixel
            var centre = ui.Game.World.View.WorldToScreen(gatePos);
            Vec2 clickPt = centre;
            bool pickedGate = false;
            for (int dy = -80; dy <= 40 && !pickedGate; dy += 4)
            {
                for (int dx = -60; dx <= 60 && !pickedGate; dx += 4)
                {
                    var pt = new Vec2(centre.X + dx, centre.Y + dy);
                    if (WorldPicker.TryPick(ui.Game.World.Scene.Items, ui.Game.World.View, pt, out var p) && p == gateId)
                    {
                        clickPt = pt;
                        pickedGate = true;
                    }
                }
            }
            Assert.True(pickedGate, $"Drawn breached gate should be pickable via WorldPicker (gate={gateId}, centre={centre}, items={ui.Game.World.Scene.Items.Count}).");
            ui.Game.World.ClickMap(clickPt);
            Assert.True(requested);
        }

        [Fact]
        public void DescentModalPreviewsConfirmsUnpausesAndRelocatesLive()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var sim = ui.Game.Session.Simulation;
            PrepareBreachedFloor1(sim);
            ui.Ticks(2);

            // Pause first to prove ConfirmDescent resumes automatically so descent executes on next tick
            ui.Game.Session.HostCommands.Enqueue(HostCommand.Pause);
            ui.Frame();
            Assert.True(ui.Game.Session.Paused);

            ui.Game.OpenDescentModal();
            ui.Frame();
            var modal = ui.Game.DescentModal;
            Assert.True(modal.IsOpen);
            Assert.True(modal.Model.CanDescend, modal.Model.Refusal);
            Assert.Equal(1, modal.Model.FromFloorIndex);
            Assert.Equal(2, modal.Model.ToFloorIndex);
            Assert.True(modal.Model.GuildCount >= 2);
            Assert.True(modal.Model.PartnerCount >= 1);
            Assert.All(modal.Model.Descending, c => Assert.False(string.IsNullOrWhiteSpace(c.Reason)));
            Assert.True(modal.Model.SalvageRefundGold > 0u || modal.Model.TotalArrivingTreasury > 0u);

            // Capture 720p Descent Packing modal
            SaveCapture("d3-descent-modal.png", ui.Game);

            // Confirm via model (same command path as clicking ConfirmButton)
            var ctx = ui.Game.Session.DashboardModel.Context;
            Assert.True(modal.Model.ConfirmDescent(ctx));
            modal.Close();
            ui.Frame();
            Assert.False(ui.Game.Session.Paused, "ConfirmDescent should resume the clock if paused.");

            ui.Ticks(2);
            Assert.Equal(2, sim.Simulation.FloorIndex);
            Assert.Equal("Floor2", sim.Host.ActiveMap.Name);
            Assert.Equal(FloorBiome.SunkenGalleries, FloorBiome.For(sim.Host.ActiveMap));
            Assert.Equal(FloorBiome.Default, FloorBiome.For(Floor1Layout.Definition));
            Assert.NotEqual(FloorBiome.ChillLean, DressingLayer.DangerLean);

            // Capture Floor 2 Sunken Plaza & Frost Cistern at 720p
            ui.Game.Play.Dashboard.Model.PanelsVisible = false;
            var plaza = Floor2Layout.Definition.Labels.First(l => l.Text == "Sunken Plaza").Position;
            ui.Game.World.ReleaseCamera();
            ui.Game.World.Rig.Pan(plaza - ui.Game.World.Rig.Position);
            ui.Game.World.Rig.ZoomAt(plaza, 0.35f);
            ui.Frame();
            SaveCapture("d3-floor2-sunken-plaza.png", ui.Game);

            // Reveal Frost Cistern to inspect cool slate + icy chill hazard visuals
            sim.Sectors.SetExplored(Floor2Layout.FrostCisternSectorId, true);
            sim.Sectors.SetExplored(Floor2Layout.CryptCatacombsSectorId, true);
            ui.Ticks(1);
            var cistern = Floor2Layout.Definition.Labels.First(l => l.Text == "Frost Cistern").Position;
            ui.Game.World.Rig.Pan(cistern - ui.Game.World.Rig.Position);
            ui.Frame();
            SaveCapture("d3-floor2-frost-cistern.png", ui.Game);
        }

        [Fact]
        public void HallOfLegendsPopulatesAllFiveTabsAndRendersAt720p()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var sim = ui.Game.Session.Simulation;
            var sm = (SimulationManager)sim.Simulation;

            // Seed legend data across all 5 tabs via real services
            var residents = sim.Host.CrawlerStates.Where(s => !s.IsDrifter).ToArray();
            residents[0].Skills.Practise(Skill.Melee, 250, out _);
            residents[0].Traits.Add(Deed.CreatureSlain);
            sm.RunStats.RecordSlainLegend("The Gatekeeper", CreatureKind.Gatekeeper, rank: 0, isBoss: true, residents[0].AgentId, residents[0].GivenName, floorIndex: 1, tick: 1200u);
            sm.RunStats.RecordGateBreached(floorIndex: 1, tick: 1200u, "Floor 1 gate opened.");
            sm.Workshops.Masterpieces.Add(new MasterpieceRecord
            {
                Item = ItemType.IronBlade,
                Station = StationKind.Forge,
                StationIndex = 0,
                Place = MasterpiecePlace.Shelf,
                Form = MasterpieceForm.Plain,
                Maker = residents[0].AgentId,
                MadeAt = 1200u,
            });
            var fallenNode = sim.Registry.GetEntity(residents[1].AgentId);
            sm.Die(fallenNode, DeathCause.Creature, (byte)CreatureKind.StoneBeetle);

            ui.Ticks(1);
            ui.Game.OpenHallOfLegends(LegendsTab.Veterans);
            ui.Frame();

            var modal = ui.Game.HallOfLegendsModal;
            Assert.True(modal.IsOpen);
            Assert.NotEmpty(modal.Model.Veterans);
            Assert.NotEmpty(modal.Model.Masterpieces);
            Assert.NotEmpty(modal.Model.SlainFoes);
            Assert.NotEmpty(modal.Model.Fallen);
            Assert.True(modal.Model.Milestones.Count >= 2);

            foreach (LegendsTab tab in Enum.GetValues<LegendsTab>())
            {
                modal.SelectTab(tab);
                Assert.True(modal.ShownRows > 0, $"Tab {tab} should show at least one row.");
            }
            modal.SelectTab(LegendsTab.SlainFoes);
            ui.Frame();
            SaveCapture("d3-hall-of-legends.png", ui.Game);
        }

        [Fact]
        public void VictoryModalOpensOnceAndDoesNotReplayAfterReload()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            var sim = ui.Game.Session.Simulation;

            // Breach Floor 1, descend live to Floor 2, and defeat the Warden of the Deep
            BreachFloor1Gate(sim);
            Commands(sim).QueueInfluence(InfluenceEvent.CreateDescend("Player"));
            ui.Ticks(2);
            Assert.Equal(2, sim.Simulation.FloorIndex);

            TriggerFloor2Victory(sim);
            ui.Ticks(1);
            ui.Frame();

            Assert.True(ui.Game.VictoryModal.IsOpen, "VictoryModal should open once when RunVictory flips live.");
            SaveCapture("d3-victory-modal.png", ui.Game);

            // Continue Playing closes modal and does not re-open on subsequent frames
            ui.Game.VictoryModal.Close();
            ui.Ticks(2);
            ui.Frame();
            Assert.False(ui.Game.VictoryModal.IsOpen, "VictoryModal must not re-open after being dismissed.");

            // QuickSave post-victory state and reload via RequestLoadSaveFile -> SyncStoryState must suppress modal & cutscenes
            Assert.True(ui.Game.Session.SaveGame.QuickSave().Succeeded);
            ui.Game.RequestLoadSaveFile(ui.Game.Session.SaveGame.QuickSavePath);
            ui.Frame();
            ui.Ticks(2);
            ui.Frame();
            Assert.False(ui.Game.VictoryModal.IsOpen, "Reloading a post-victory save must NOT re-trigger VictoryModal.");
        }

        [Fact]
        public void DescentAndVictoryCutscenesRenderCleanlyAt720p()
        {
            var ui = UiDriver.Start(width: Width, height: Height);
            Assert.True(CutsceneArt.TryGetBackdrop(CutsceneArt.Descent, out var descentBg));
            Assert.True(CutsceneArt.TryGetBackdrop(CutsceneArt.Victory, out var victoryBg));
            Assert.Equal(320, descentBg.Width);
            Assert.Equal(180, descentBg.Height);
            Assert.Equal(320, victoryBg.Width);
            Assert.Equal(180, victoryBg.Height);

            ui.Game.PlayCutscene(StoryScenes.Descent);
            ui.Game.RunOneFrame();
            SaveCapture("d3-cutscene-descent.png", ui.Game);
            ui.Game.Screens.Remove(ui.Game.Screens.Top);

            ui.Game.PlayCutscene(StoryScenes.Victory);
            ui.Game.RunOneFrame();
            SaveCapture("d3-cutscene-victory.png", ui.Game);
            ui.Game.Screens.Remove(ui.Game.Screens.Top);
        }
    }
}
