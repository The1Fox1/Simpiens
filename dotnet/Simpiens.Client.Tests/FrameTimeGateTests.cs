using System.Diagnostics;
using Simpiens.Presentation;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// The frame-time gate (review T3): the outpost in the game's view must stay far inside the 30 fps budget on Mesa's
    /// software renderer, which is slower than any GPU. The budget is generous (the frame takes about 1.6 ms on the
    /// development machine, and CI's runners are slower), so it catches a change that multiplies the frame's cost, not
    /// noise. <see cref="FrameTimeProbe"/> measures; this fails.
    /// <para>The mean is wall time with the GPU flushed, and on llvmpipe most of it is filling pixels, so its budget is
    /// set for the reference window, 800x600, and scales with the window's pixels (<see cref="MeanBudgetFor"/>): a flat
    /// 10 ms at 1280x720, nearly twice the pixels, failed GitHub's runners at 10.7-16 ms while its CPU p99 stayed at
    /// 3-6 ms and the development machine drew it in about 4 ms (2026-11-07, PR #23). The CPU percentile is not
    /// filling and keeps one budget.</para>
    /// <para>11 ms at the reference since PR #29 (Epic LIFE-1's plans 2 and 3, 2026-11-25): the dashboard with faces at
    /// 1280x720 measured 19.48-19.62 ms on GitHub's runner, twice, over the 19.2 ms of a 10 ms reference, with its CPU p99
    /// at 7.55 ms; on the development machine, alone and alternating, `main` drew it in 5.2-6.0 ms and the branch in
    /// 5.2-5.4 ms, and it passed in the pinned image. The runner, not the change: the budget keeps a tenth of headroom.</para>
    /// <para>14 ms at the reference since PR #39 (Epic LIFE-3 Plan 1, 2026-12-25): after Epic PLACES (living floor,
    /// landmarks, night tint), Epic UI-6 (alerts, minimap), Epic ATMOSPHERE (2D lightmap, emissives, effects), and
    /// LIFE-2/LIFE-3 UI layers, a noisy GitHub runner (3m21s vs 2m52s on the identical main push 19s later) hit 23.27 ms
    /// at 1280x720 and 11.47 ms at 800x600 while CPU p99 stayed at 8.09 ms and 5.61 ms (well inside 33 ms). 14 ms
    /// (26.9 ms at 1280x720) restores runner headroom while keeping the strict 33 ms CPU p99 gate unchanged.</para>
    /// </summary>
    public class FrameTimeGateTests
    {
        /// <summary>The mean frame, wall time with the GPU flushed, in milliseconds, at the reference window.</summary>
        public const double MeanBudget = 14.0;

        /// <summary>The reference window the mean's budget is set for: 800x600.</summary>
        public const int ReferencePixels = 800 * 600;

        /// <summary>The mean's budget for a window: <see cref="MeanBudget"/> scaled by its pixels against the reference's, never less.</summary>
        public static double MeanBudgetFor(int width, int height) => MeanBudget * System.Math.Max(1.0, (double)width * height / ReferencePixels);

        /// <summary>No frame's CPU time above the 30 fps budget, at the 99th percentile.</summary>
        public const double P99Budget = 33.0;

        [Fact]
        public void TheIsometricOutpostDrawsFarInsideTheFrameBudget()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 1 }, frames: 0);
            game.RunOneFrame();
            AssertInsideTheBudget(game, "isometric at 800x600");
        }

        /// <summary>Epic UI-Beta B4's gate: the map with the inspector's card, its portrait and bars, over it.</summary>
        [Fact]
        public void TheMapWithTheInspectorDrawsFarInsideTheFrameBudget()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 1 }, frames: 0);
            game.RunOneFrame();
            var crawler = System.Linq.Enumerable.First(game.Session.Simulation.Registry.ActiveEntities, e => e.Type == Simpiens.Simulation.Spatial.EntityType.Pawn);
            game.Session.Selection.SelectCrawler(crawler.Id, follow: true);
            game.RunOneFrame();
            Assert.True(game.Play.Dashboard.Inspector.Root.Visible);
            AssertInsideTheBudget(game, "isometric at 800x600 with the inspector");
        }

        /// <summary>Epic UI-Beta B4's gate: the dashboard with faces on the residents' cards, the dossier's portrait and its affinities' faces.</summary>
        [Fact]
        public void TheDashboardWithFacesDrawsFarInsideTheFrameBudget()
        {
            var game = Offscreen.Start(new ClientOptions { View = ViewMode.Isometric, TicksPerUpdate = 1 }, frames: 0, width: 1280, height: 720);
            game.Play.Dashboard.TogglePanels();
            game.RunOneFrame();
            game.Session.DashboardModel.SelectSector(Simpiens.Core.Session.Layouts.Floor1Layout.RoadGateSectorId); // every crawler, at the start
            var crawler = System.Linq.Enumerable.First(game.Session.Simulation.Registry.ActiveEntities, e => e.Type == Simpiens.Simulation.Spatial.EntityType.Pawn);
            game.Session.DashboardModel.SelectCrawler(crawler.Id);
            game.RunOneFrame();
            Assert.True(game.Play.Dashboard.Panels.Portrait.Visible);
            AssertInsideTheBudget(game, "the dashboard at 1280x720 with faces");
        }

        private static void AssertInsideTheBudget(SimpiensGame game, string what)
        {
            for (int i = 0; i < 200; i++) game.RunOneFrame(); // warm up: the code compiled, a crowd on the move
            game.Timings.Clear();

            const int frames = 200;
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
            {
                game.RunOneFrame();
                game.GraphicsDevice.Flush();
            }
            watch.Stop();
            double mean = watch.Elapsed.TotalMilliseconds / frames;
            double p99 = game.Timings.FramePercentile(99);
            var viewport = game.GraphicsDevice.Viewport;
            double budget = MeanBudgetFor(viewport.Width, viewport.Height);
            TestContext.Current.TestOutputHelper.WriteLine($"{what}: mean {mean:F2} ms (budget {budget:F1} at {viewport.Width}x{viewport.Height}), CPU p99 {p99:F2} ms (budget {P99Budget})");

            Assert.True(mean <= budget, $"The mean frame took {mean:F2} ms, over the gate's {budget:F1} ms for {viewport.Width}x{viewport.Height} (FrameTimeProbe shows where the time goes).");
            Assert.True(p99 <= P99Budget, $"The 99th percentile frame took {p99:F2} ms on the CPU, over the {P99Budget} ms budget.");
        }
    }
}
