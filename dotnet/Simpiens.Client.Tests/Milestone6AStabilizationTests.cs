using System;
using System.Collections.Generic;
using System.Linq;
using Simpiens.Client.Audio;
using Simpiens.Client.Ui;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using Simpiens.Core.Session;
using Simpiens.Core.Session.Layouts;
using Simpiens.Entities;
using Simpiens.Hosting;
using Simpiens.Narrative;
using Simpiens.Presentation;
using Simpiens.Presentation.Art;
using Simpiens.Presentation.Audio;
using Simpiens.Presentation.Dashboard;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Guild;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Regression coverage for the Milestone 6A stabilization pass across Epics UI-6, ATMOSPHERE, and AUDIO:
    /// fog-of-war integrity, multi-tick capture, dictionary pruning, audio eviction/DSP/backend ownership,
    /// camera zoom/shake/deadzone, per-hit flash, accounting accuracy, and UI diagnostics.
    /// </summary>
    public class Milestone6AStabilizationTests
    {
        private sealed class SpyAudioBackend : IAudioBackend
        {
            public readonly List<(AudioCommand Command, float Gain)> Played = new List<(AudioCommand, float)>();
            public int StopOneShotsCount { get; private set; }
            public bool IsAvailable => true;
            public bool Disposed { get; private set; }

            public void Load() { }
            public void Play(in AudioCommand command, float busGain) => Played.Add((command, busGain));
            public void UpdateAmbient(in AmbientMix mix, float ambientGain, bool active) { }
            public void Update(float realSeconds, bool active) { }
            public void StopOneShots() => StopOneShotsCount++;
            public void Dispose() => Disposed = true;
        }

        private static View MakeView(Vec2 centre, float zoom = 1f, int w = 1280, int h = 720)
        {
            var proj = TopDownProjection.Instance;
            var cam = new ViewCamera(centre, proj.ArtPixelsPerUnit * zoom, w, h);
            return new View(proj, cam);
        }

        [Fact]
        public void AudioDirectorSuppressesUnchartedWorldCuesAndEnforcesPriorityAndClosestWins()
        {
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(10);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var director = new WorldAudioDirector();
            var unchartedSector = sim.Sectors.All.First(s => !sim.Sectors.IsExplored(s.Id) && s.Id != 0);
            var hiddenPos = unchartedSector.Part(0).Center;
            var hiddenView = MakeView(hiddenPos);

            sim.Step(1);
            director.Advance(frames.Current, frames, map, hiddenView, 0.05f, 1f, paused: false);

            // Uncharted crawler hurt + shot inside hidden sector must emit zero World cues
            var crawlers = sim.Host.CrawlerStates.Where(c => !c.IsDrifter).Take(2).ToArray();
            crawlers[0].Position = hiddenPos;
            crawlers[0].Health = MathF.Max(1f, crawlers[0].Health - 20f);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, hiddenView, 0.50f, 1f, paused: false);
            Assert.DoesNotContain(director.Commands.ToArray(), c => c.Id == SoundId.MeleeHit);

            // Closest-entity wins within one tick: crawlers[0] is far off-center, crawlers[1] is dead-center
            var centerView = MakeView(Vec2.Zero);
            crawlers[0].Position = new Vec2(-25f, 0f);
            crawlers[1].Position = new Vec2(0f, 0f);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, centerView, 0.50f, 1f, paused: false); // sync positions

            crawlers[0].Health = MathF.Max(1f, crawlers[0].Health - 15f);
            crawlers[1].Health = MathF.Max(1f, crawlers[1].Health - 15f);
            sim.Step(1);
            director.Advance(frames.Current, frames, map, centerView, 0.50f, 1f, paused: false);
            var hit = Assert.Single(director.Commands.ToArray(), c => c.Id == SoundId.MeleeHit);
            Assert.True(MathF.Abs(hit.Pan) < 0.15f, $"Center crawler should win over far-left crawler, got pan {hit.Pan}");

            // Priority eviction (>12 distinct sounds) must NOT lock out an evicted low-priority cue on the next tick
            var capDir = new WorldAudioDirector();
            var zoomedView = MakeView(Vec2.Zero, zoom: 2f);
            sim.Step(1);
            capDir.Advance(frames.Current, frames, map, zoomedView, 0.05f, 1f, paused: false);

            // Build Forge & Still and light them, trigger archer shot, melee hit, boss slam, and 8 chronicle sounds (>12 total!)
            var forgeIdx = Enumerable.Range(0, sim.Simulation.Workshops.Count).First(i => sim.Simulation.Workshops[i].Kind == StationKind.Forge);
            var stillIdx = Enumerable.Range(0, sim.Simulation.Workshops.Count).First(i => sim.Simulation.Workshops[i].Kind == StationKind.Still);
            var boss = sim.Simulation.Creatures.Creatures.First(c => c.IsAlive && c.Definition.IsBoss);
            int bossSec = sim.Sectors.GetSectorAt(boss.Home).Id;
            sim.Sectors.SetExplored(bossSec, true);
            crawlers[0].Position = new Vec2(0f, 0f);
            crawlers[0].Health = MathF.Max(1f, crawlers[0].Health - 20f);
            crawlers[1].Position = new Vec2(1f, 0f);
            crawlers[1].Health = MathF.Min(100f, crawlers[1].Health + 25f);
            crawlers[1].Health = 40f;
            sim.Step(1);
            capDir.Advance(frames.Current, frames, map, zoomedView, 0.50f, 1f, paused: false);

            uint t = (uint)sim.Clock.CurrentTick + 1;
            crawlers[0].Health = MathF.Max(1f, crawlers[0].Health - 15f); // MeleeHit (70)
            crawlers[1].Health = 70f; // HealChime (60)
            boss.Position = boss.Home;
            boss.Mode = CreatureMode.Chase;
            boss.Target = crawlers[0].AgentId;
            boss.NextSwingAt = 0;
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.TradeTransaction, crawlers[0].AgentId, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.StationBuilt, EntityId.None, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SupplyCaravanArrived, EntityId.None, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CreatureSlain, crawlers[0].AgentId, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SkillBandReached, crawlers[0].AgentId, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CrawlerDowned, crawlers[0].AgentId, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CreatureNamed, boss.Id, crawlers[0].AgentId, bossSec, t));
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.MasterpieceMade, crawlers[0].AgentId, EntityId.None, Floor1Layout.RoadGateSectorId, t));
            sim.Step(1);
            capDir.Advance(frames.Current, frames, map, zoomedView, 0.50f, 1f, paused: false);
            Assert.True(capDir.Commands.Length <= WorldAudioDirector.MaxCommandsPerFrame);
            Assert.Contains(capDir.Commands.ToArray(), c => c.Id == SoundId.StingMasterpiece);
            _ = forgeIdx;
            _ = stillIdx;
        }

        [Fact]
        public void SoundBankOneShotsTerminateCleanlyAndHaveNoStepDiscontinuities()
        {
            for (int i = 0; i < AudioSpecs.Count; i++)
            {
                var id = (SoundId)i;
                byte[] pcm = SoundBankGenerator.GeneratePcm(id);
                int samples = pcm.Length / 2;
                Assert.True(samples > 0);
                if (AudioSpecs.Get(id).IsLoop) continue;

                short last = (short)(pcm[(samples - 1) * 2] | (pcm[(samples - 1) * 2 + 1] << 8));
                float lastNorm = MathF.Abs(last / 32767f);
                Assert.True(lastNorm <= 0.01f, $"{id} should fade cleanly to zero at buffer end, got {lastNorm:F4}");

                if (id is SoundId.UiAlert or SoundId.DoorWood or SoundId.StationBuild)
                {
                    // StationBuild includes an intentional 0..25ms white-noise hammer snap transient; check the tonal body after 30ms.
                    int startSample = id == SoundId.StationBuild ? (SoundBankGenerator.SampleRate * 30) / 1000 : 1;
                    float maxStep = 0f;
                    float prev = (short)(pcm[(startSample - 1) * 2] | (pcm[(startSample - 1) * 2 + 1] << 8)) / 32767f;
                    for (int s = startSample; s < samples; s++)
                    {
                        float cur = (short)(pcm[s * 2] | (pcm[s * 2 + 1] << 8)) / 32767f;
                        float step = MathF.Abs(cur - prev);
                        if (step > maxStep) maxStep = step;
                        prev = cur;
                    }
                    Assert.True(maxStep < 0.35f, $"{id} has a synthesis click discontinuity: max step {maxStep:F3}");
                }
            }
        }

        [Fact]
        public void ClientAudioStopsOneShotsOnMuteAndUnfocusAndMultiTickObserveNeverDropsEvents()
        {
            var spy = new SpyAudioBackend();
            using var audio = new ClientAudio(new ClientOptions { Audio = false }, spy);
            audio.Load();
            audio.PlayUi(SoundId.UiClick);
            Assert.Single(spy.Played);

            audio.ToggleMute();
            Assert.Equal(1, spy.StopOneShotsCount);

            audio.ToggleMute();
            audio.Update(0.016f, active: false);
            Assert.Equal(2, spy.StopOneShotsCount);

            // Multi-tick capture: MasterpieceMade on tick N, quiet tick N+1, quiet tick N+2 -> sting still plays!
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(5);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var view = MakeView(Vec2.Zero);
            audio.Update(0.05f, active: true);
            audio.UpdateWorld(frames, map, view, 0.05f, 1f, paused: false, active: true);
            spy.Played.Clear();

            frames.Captured += f => audio.ObserveTick(f, map, view, speed: 10f, paused: false);
            audio.BeginFrame(0.05f);
            var crawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            sim.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.MasterpieceMade, crawler.AgentId, EntityId.None, Floor1Layout.RoadGateSectorId, (uint)sim.Clock.CurrentTick + 1, ChronicleIntensity.Dramatic));
            sim.Step(3); // tick +1 has MasterpieceMade; ticks +2 and +3 overwrite Frames.Current!

            audio.UpdateWorld(frames, map, view, 0.05f, 10f, paused: false, active: true);
            Assert.Contains(spy.Played, p => p.Command.Id == SoundId.StingMasterpiece);
        }

        [Fact]
        public void CameraRigZoomSteppedStepsThroughWholePixelsPast4xAndIgnoresShake()
        {
            var rig = new CameraRig { SnapZoom = true };
            rig.Configure(Floor1Layout.Definition.CameraFrame, 16f / 9f, 1080);

            // Step in repeatedly and verify consecutive whole-pixel scales (4x -> 5x -> 6x, never leaping 4x -> 11.25x)
            float prevScale = 1080f / (2f * rig.Size * rig.Projection.ArtPixelsPerUnit);
            bool saw5x = false;
            for (int i = 0; i < 12; i++)
            {
                rig.ZoomStepped(rig.Frame.Center, +1);
                float nextScale = 1080f / (2f * rig.Size * rig.Projection.ArtPixelsPerUnit);
                Assert.True(nextScale - prevScale <= 1.6f, $"Zoom jumped too far: {prevScale:F2}x -> {nextScale:F2}x");
                if (MathF.Abs(nextScale - 5f) < 0.05f) saw5x = true;
                prevScale = nextScale;
            }
            Assert.True(saw5x, "1080p SnapZoom must include a 5x whole-pixel tier instead of capping at 4x.");

            // Zooming through CameraInput during active shake must anchor to the unshaken view (zero drift)
            rig.Reframe();
            rig.ZoomAt(rig.Frame.Center, 0.4f);
            rig.AddShake(0.25f);
            rig.AdvanceShake(0.02f);
            var before = rig.Position;
            var input = new CameraInput();
            var centerScreen = new Vec2(960f, 540f);
            input.Update(new PointerInput { Position = centerScreen, WheelNotches = 1 }, default, 1f / 60f, rig, rig.ToView(1920, 1080));
            Assert.True(Vec2.Distance(before, rig.Position) < 0.05f, $"Center zoom during shake drifted position from {before} to {rig.Position}");
        }

        [Fact]
        public void IsometricShotsUseCenteredPivotElevatedZAndFreshSingleTickHitFlashesAtPeak()
        {
            Assert.Equal(0.5f, IsometricArtTable.ShotPivot);

            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(10);
            var map = sim.Host.Current.Map;
            using var frames = new WorldViewFrames();
            frames.Follow(sim.Host, sim.Registry, sim.Sectors, sim.Clock, sim.Chronicle, sim.Simulation);

            var scene = new WorldScene { Mode = ViewMode.Isometric };
            scene.Advance(map, frames, 0.30f); // seed epoch

            // Even at t = 0.40s (global HurtCoat off-phase where HurtCoat.Strength(0.40f) == 0f), a freshly hurt crawler MUST flash!
            Assert.Equal(0f, HurtCoat.Strength(0.40f));
            var crawler = sim.Host.CrawlerStates.First(c => !c.IsDrifter);
            crawler.Position = new Vec2(0f, 0f);
            crawler.HurtThisTick = 12f;
            frames.Capture(sim.Registry.ActiveEntities, sim.Sectors, sim.Clock.CurrentTick + 1, sim.Simulation.ActiveStalls, sim.Simulation.Workshops);

            scene.Advance(map, frames, 0.40f);
            scene.Present(map, frames, 0.40f);
            int silhouettes = Enumerable.Range(0, scene.Items.Count).Count(i => scene.Items[i].Silhouette);
            Assert.True(silhouettes >= 1, "Freshly hurt crawler must flash its red silhouette coat at peak even on off-phase.");
            for (int i = 0; i < scene.Items.Count; i++)
                if (scene.Items[i].Silhouette)
                    Assert.Equal(crawler.AgentId, scene.Items.PickedEntity(scene.Items[i].Pick));
        }

        [Fact]
        public void RightClickMicroJitterKeepsFollowAndSingleFrameDragReleaseDoesNotClick()
        {
            var rig = new CameraRig();
            rig.Configure(Floor1Layout.Definition.CameraFrame, 16f / 9f, 720);
            rig.ZoomAt(rig.Frame.Center, 0.3f);
            var input = new CameraInput();
            var view = rig.ToView(1280, 720);

            // 2px right-click micro-jitter must NOT start dragging or cancel Follow
            var p = new Vec2(500f, 360f);
            var down = input.Update(new PointerInput { Position = p, Right = true }, default, 0.016f, rig, view);
            var jitter = input.Update(new PointerInput { Position = p + new Vec2(2f, 1f), Right = true }, default, 0.016f, rig, view);
            var up = input.Update(new PointerInput { Position = p + new Vec2(2f, 1f), Right = false }, default, 0.016f, rig, view);
            Assert.False(down.StopFollowing);
            Assert.False(jitter.StopFollowing);
            Assert.False(input.IsDragging);
            Assert.True(up.RightClicked);

            // Single-frame left-press then distant release (>6px) must NOT fire a click
            input.Update(new PointerInput { Position = p, Left = true }, default, 0.016f, rig, view);
            var distantRelease = input.Update(new PointerInput { Position = p + new Vec2(40f, 0f), Left = false }, default, 0.016f, rig, view);
            Assert.False(distantRelease.Clicked);
        }

        [Fact]
        public void EconomyLedgerExcludesBusinessTillIncludesDecorAndChecksWorkingCapital()
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            var game = ui.Game;
            var sim = (SimulationManager)game.Session.Simulation.Simulation;
            var model = game.Session.DashboardModel;
            var ledger = sim.EconomyLedger;
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            crawler.Agent.Inventory.AddGold(200);

            model.Cashflow.Refresh();
            long salesBefore = model.Cashflow.StallSalesGold;
            long wagesBefore = model.Cashflow.WagesAndSharesGold;
            long sinksBefore = model.Cashflow.CaravanAndUpkeepGold;

            // Private tavern business flows must NOT pollute player stall P&L
            var bizId = BusinessService.AccountId(0);
            var bizAccount = sim.ActiveStalls[0].WithTreasury(200u);
            Assert.True(ledger.TryExecuteStallPurchase(bizId, ref bizAccount, crawler.Agent.Inventory, 15u));
            Assert.True(ledger.TryPayFromStall(bizId, ref bizAccount, crawler.Agent.Inventory, 10u, StallPayment.ArtisanWage));
            ledger.RecordSink(25u, SupplyService.TavernSinkName);

            // Player Decor spend MUST appear in player sinks
            ledger.RecordSink(30u, DecorService.SinkName);

            // Set player treasury to 100g: above 50g upkeep, but below 50g + 80g WorkingCapital -> ShortfallWarning MUST trigger!
            var stall = sim.ActiveStalls[0];
            sim.UpdateStall(stall.WithTreasury(100u));
            model.Cashflow.Refresh();

            Assert.Equal(salesBefore, model.Cashflow.StallSalesGold);
            Assert.Equal(wagesBefore, model.Cashflow.WagesAndSharesGold);
            Assert.Equal(sinksBefore + 30, model.Cashflow.CaravanAndUpkeepGold);
            Assert.True(model.Cashflow.ShortfallWarning, "100g treasury is below 50g upkeep + 80g WorkingCapital and will trigger arrears.");
        }

        [Fact]
        public void Ui6DiagnosticsDecisionTextsAlertRoutingAndFogGuardsHold()
        {
            var ui = UiDriver.Start(new ClientOptions(), 1280, 720);
            ui.Ticks(20);
            var game = ui.Game;
            var sim = (SimulationManager)game.Session.Simulation.Simulation;
            var model = game.Session.DashboardModel;

            // 1. Bounty hazard diagnostic matches Vitality.LoneDanger: Drowned Gallery (1.5 dps) warns on Day 1
            var gallery = game.Session.Simulation.Sectors.All.First(s => s.Hazard.DamagePerSecond > Vitality.LoneHazardLimit);
            game.Session.Simulation.Sectors.SetExplored(gallery.Id, true);
            var hazardBounty = new BountyContract(990, BountyType.GatherResource, gallery.Id, ItemType.IronOre, 1, 200, 0, 5000);
            string hazardDiag = model.Bounties.DiagnoseBounty(in hazardBounty, 0, -1);
            Assert.Contains("hazard", hazardDiag, StringComparison.OrdinalIgnoreCase);

            // 2. Merchant arrears still buys exportable salvage when shelf has room; full shelf shows "Shelf full"
            var stall = sim.ActiveStalls[0];
            sim.UpdateStall(stall.WithArrears(true));
            string exportVerdict = model.Merchant.EvaluatePriceSignal(ItemType.IronOre, StallRole.Buys, 20, out _);
            Assert.DoesNotContain("not buying", exportVerdict, StringComparison.OrdinalIgnoreCase);

            // 3. DecisionTexts on GOAP fallback matches ActiveGoal (Goal2), not Goal1; Tier-3 idle is not an override
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            var agent = crawler.Agent;
            agent.ActiveGoal = new Simpiens.Cognition.Planning.Goals.RestGoal();
            agent.LastRankedDecision = new DecisionSummary("GOAP new plan", 10, "SatiateHunger", 88.5f, "Rest", 41.0f, "Socialize", 12.0f, base1: 70f, weight1: 1.26f);
            agent.LastDecision = new DecisionSummary("GOAP fallback", 12, null, 0f, null, 0f, null, 0f);
            string fbHeadline = DecisionTexts.HeadlineOf(agent);
            Assert.Contains("41", fbHeadline);
            Assert.DoesNotContain("88.5", fbHeadline);

            agent.LastDecision = new DecisionSummary("Tier-3 idle", 15, null, 0f, null, 0f, null, 0f);
            var rows = new List<DecisionTexts.DecisionRow>();
            DecisionTexts.Build(agent, rows, out _);
            Assert.DoesNotContain(rows, r => r.Text.StartsWith("Active override:", StringComparison.Ordinal));
            Assert.Contains(rows, r => r.Text.StartsWith("Current state:", StringComparison.Ordinal));

            // 4. Crawler hover tooltip contains "Health" exactly once
            string hover = MapHoverTexts.Describe(model.Context, game.Session.Frames.Current, crawler.Id);
            int firstIdx = hover.IndexOf("Health", StringComparison.Ordinal);
            int lastIdx = hover.LastIndexOf("Health", StringComparison.Ordinal);
            Assert.True(firstIdx >= 0 && firstIdx == lastIdx, $"Duplicate Health in hover tooltip: '{hover}'");

            // 5. AlertModel does NOT select/follow an uncharted creature when clicking its Nemesis alert
            var unchartedBoss = sim.Creatures.Creatures.First(c => c.IsAlive && !game.Session.Simulation.Sectors.IsExplored(game.Session.Simulation.Sectors.GetSectorAt(c.Position).Id));
            uint tick = (uint)game.Session.Simulation.Clock.CurrentTick + 1;
            int bossSector = game.Session.Simulation.Sectors.GetSectorAt(unchartedBoss.Position).Id;
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.CreatureNamed, unchartedBoss.Id, crawler.Id, bossSector, tick, ChronicleIntensity.Dramatic));
            model.Alerts.Refresh();
            int nemIdx = Enumerable.Range(0, model.Alerts.Items.Count).First(i => model.Alerts.Items[i].FocusEntity == unchartedBoss.Id);
            model.Alerts.Activate(nemIdx);
            Assert.Equal(default, game.Session.Selection.SelectedCreature);
            Assert.False(game.Session.Selection.Following);

            // 6. SkillBand.Master titles "Master reached"
            game.Session.Simulation.Chronicle.RecordEvent(new ChronicleEvent(ChronicleEventType.SkillBandReached, crawler.Id, EntityId.None, Floor1Layout.RoadGateSectorId, tick + 1, ChronicleIntensity.Notable, (float)SkillBand.Master));
            model.Alerts.Refresh();
            Assert.Contains(model.Alerts.Items, a => a.Title == "Master reached");

            // 7. Minimap aspect ratio preserves 1:1 square proportions on 192x112 canvas
            var a = model.Minimap.WorldToNormalized(new Vec2(0f, 0f));
            var b = model.Minimap.WorldToNormalized(new Vec2(10f, 0f));
            var c = model.Minimap.WorldToNormalized(new Vec2(0f, 10f));
            float pxDx = MathF.Abs(b.X - a.X) * MinimapView.CanvasWidth;
            float pxDy = MathF.Abs(c.Y - a.Y) * MinimapView.CanvasHeight;
            Assert.True(MathF.Abs(pxDx - pxDy) < 0.25f, $"Minimap distorted square 10x10 world region to {pxDx:F2}px x {pxDy:F2}px");
        }

        [Fact]
        public void RestartClearsInjectedAudioBackendAndContextMenuOutsideClickDoesNotClickThrough()
        {
            var spy = new SpyAudioBackend();
            var ui = UiDriver.Start(new ClientOptions { AudioBackend = spy }, 1280, 720);
            var game = ui.Game;
            Assert.Same(spy, game.Audio.Backend);

            // Open context menu over a crawler, then left-click empty map -> closes menu without changing selection
            ui.Ticks(10);
            var crawler = game.Session.Simulation.Registry.ActiveEntities.First(e => e.Type == EntityType.Pawn);
            var screen = game.World.View.WorldToScreen(crawler.Position);
            ui.RightClick(screen);
            Assert.True(game.Play.Dashboard.ContextMenu.IsShown);
            Assert.Equal(default, game.Session.Selection.SelectedCrawler);

            ui.Click(screen); // clicking on the crawler while menu is open closes menu ONLY, does NOT select the crawler!
            Assert.False(game.Play.Dashboard.ContextMenu.IsShown);
            Assert.Equal(default, game.Session.Selection.SelectedCrawler);

            // Restart with AudioBackend = null must NOT retain spy!
            game.Restart(new ClientOptions { Width = 1280, Height = 720, Audio = false, AudioBackend = null });
            Assert.True(spy.Disposed);
            Assert.Same(NullAudioBackend.Instance, game.Audio.Backend);
        }

        [Fact]
        public void WorldEffectsAndAudioDirectorPruneAbsentEntitiesAndUnchartedBossNeverShakesCamera()
        {
            // 1. Dictionary pruning on departed entities
            using var sim = LocalSimulation.Create(SimulationSettings.DefaultSeed);
            sim.Respawn(OutpostSession.SessionId);
            sim.Step(5);
            var map = sim.Host.Current.Map;
            var full = new WorldViewFrame();
            var empty = new WorldViewFrame();
            full.Capture(sim.Registry.ActiveEntities, sim.Sectors, 10, epoch: 1);
            empty.Capture(Array.Empty<WorldEntity>(), sim.Sectors, 11, epoch: 1);

            var effects = new WorldEffects();
            effects.Advance(full, null, ViewMode.Isometric.Projection, 1f);
            Assert.True(effects.TrackedCrawlerCount > 0);
            Assert.True(effects.TrackedCreatureCount > 0);
            effects.Advance(empty, null, ViewMode.Isometric.Projection, 2f);
            Assert.Equal(0, effects.TrackedCrawlerCount);
            Assert.Equal(0, effects.TrackedCreatureCount);

            var director = new WorldAudioDirector();
            var view = MakeView(Vec2.Zero);
            director.Advance(full, null, map, view, 0.05f, 1f, paused: false);
            Assert.True(director.TrackedCrawlerCount > 0);
            Assert.True(director.TrackedCreatureCount > 0);
            director.Advance(empty, null, map, view, 0.05f, 1f, paused: false);
            Assert.Equal(0, director.TrackedCrawlerCount);
            Assert.Equal(0, director.TrackedCreatureCount);

            // 2. Uncharted boss strike must NOT shake camera even when UiMotion = true
            var ui = UiDriver.Start(new ClientOptions { UiMotion = true, View = ViewMode.Isometric }, 1280, 720);
            var game = ui.Game;
            var boss = game.Session.Simulation.Simulation.Creatures.Creatures.First(c => c.IsAlive && c.Definition.IsBoss);
            var victim = game.Session.Simulation.Host.CrawlerStates.Last(c => !c.IsDrifter);
            int bossSec = game.Session.Simulation.Sectors.GetSectorAt(boss.Home).Id;
            Assert.False(game.Session.Simulation.Sectors.IsExplored(bossSec));

            boss.Position = boss.Home;
            victim.Position = boss.Home + new Vec2(0.4f, 0f);
            boss.Mode = CreatureMode.Chase;
            boss.Target = victim.AgentId;
            boss.NextSwingAt = 0;
            ui.Ticks(1);
            ui.Frame();
            Assert.Equal(0f, game.World.Rig.ShakeIntensity);

            // 3. Doorway touching ONLY uncharted sectors is hidden from IsPositionCharted
            var uncharted = game.Session.Simulation.Sectors.All.Where(s => !game.Session.Simulation.Sectors.IsExplored(s.Id) && s.Id != 0).ToArray();
            Assert.True(uncharted.Length > 0);
            Assert.False(game.Session.Frames.Current.IsPositionCharted(game.Session.Simulation.Host.Current.Map, uncharted[0].Id, uncharted[0].Part(0).Center));
        }
    }
}
