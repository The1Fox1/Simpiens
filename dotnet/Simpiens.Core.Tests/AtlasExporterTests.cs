using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Planning.Domain;
using Simpiens.Cognition.Social;
using Simpiens.Hosting.Atlas;
using Simpiens.Intervention;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Skills;
using Xunit;

namespace Simpiens.Core.Tests
{
    public class AtlasExporterTests
    {
        [Fact]
        public void ExportCapturesLiveGoapDomainAndBudgets()
        {
            string root = AtlasExporter.FindRepoRoot();
            Assert.False(string.IsNullOrWhiteSpace(root));

            var snapshot = AtlasExporter.Export(root);

            // GOAP parity with OutpostGoapDomain and StateFact enum
            int expectedFacts = Enum.GetValues(typeof(StateFact)).Length;
            Assert.Equal(expectedFacts, snapshot.Goap.Facts.Count);
            Assert.Equal(expectedFacts, snapshot.Meta.StateFactUsed);
            Assert.Equal(WorldState.MaxFacts, snapshot.Meta.StateFactMax);
            Assert.Equal(OutpostGoapDomain.BuildGoals().Count, snapshot.Goap.Goals.Count);
            Assert.True(snapshot.Goap.Actions.Count >= 40);
            Assert.True(snapshot.Goap.Intents.Count >= 20);

            // Commands parity
            int expectedCommands = Enum.GetValues(typeof(InfluenceCommandType)).Length - 1;
            Assert.Equal(expectedCommands, snapshot.Meta.CommandCount);

            // Save format & live struct budgets
            Assert.Equal(SessionSaveHeader.CurrentFormatVersion, snapshot.SaveFormat.CurrentVersion);
            Assert.NotEmpty(snapshot.SaveFormat.Blocks);

            var lifeBudget = snapshot.Budgets.Single(b => b.Id == "crawler_life");
            Assert.Equal(Unsafe.SizeOf<CrawlerLife>(), lifeBudget.Max);
            Assert.Equal(CrawlerLife.Size - CrawlerLife.SpareBytes, lifeBudget.Used);

            var traitsBudget = snapshot.Budgets.Single(b => b.Id == "crawler_traits");
            Assert.Equal(Unsafe.SizeOf<CrawlerTraits>(), traitsBudget.Max);
            Assert.Equal(CrawlerTraits.Size - CrawlerTraits.SpareBytes, traitsBudget.Used);

            var affinityBudget = snapshot.Budgets.Single(b => b.Id == "affinity_record");
            Assert.Equal(Unsafe.SizeOf<AffinityRecord>(), affinityBudget.Max);

            var stallBudget = snapshot.Budgets.Single(b => b.Id == "stall_goods");
            Assert.Equal(TradeStallData.GoodsCapacity, stallBudget.Max);
            Assert.True(stallBudget.Used > 0 && stallBudget.Used <= stallBudget.Max);

            // Struct byte maps sum cleanly to total struct size
            foreach (var layout in snapshot.StructLayouts)
            {
                int sum = layout.Regions.Sum(r => r.Bytes);
                Assert.Equal(layout.TotalBytes, sum);
            }
        }

        [Fact]
        public void ExportLoadsOverlayAndParsesRoadmapCleanly()
        {
            string root = AtlasExporter.FindRepoRoot();
            var snapshot = AtlasExporter.Export(root);

            Assert.Equal(10, snapshot.Domains.Count);
            var domainIds = new HashSet<string>(snapshot.Domains.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);

            // Every causal edge and planned hook targets known domains
            Assert.NotEmpty(snapshot.Edges);
            foreach (var edge in snapshot.Edges)
            {
                Assert.Contains(edge.From, domainIds);
                Assert.Contains(edge.To, domainIds);
            }

            Assert.NotEmpty(snapshot.PlannedHooks);
            foreach (var hook in snapshot.PlannedHooks)
            {
                Assert.Contains(hook.PrimaryDomain, domainIds);
                foreach (var touched in hook.TouchesDomains)
                {
                    Assert.Contains(touched, domainIds);
                }
            }

            // Roadmap parser separates §3B Critical Work from §3B Open Findings/Ideas and loads Epics
            Assert.False(string.IsNullOrWhiteSpace(snapshot.Roadmap.LastReconciled));
            Assert.True(snapshot.Roadmap.Epics.Count >= 20);
            Assert.Contains(snapshot.Roadmap.Epics, e => e.Id == "Epic LIFE-3");
            Assert.Contains(snapshot.Roadmap.Epics, e => e.Id == "Epic CORE");
            Assert.NotEmpty(snapshot.Roadmap.Remediation);
            Assert.Single(snapshot.Roadmap.CriticalWork);
            Assert.True(snapshot.Roadmap.OpenFindings.Count >= 3);

            // Serializes to valid JSON
            string json = AtlasExporter.ExportJson(root);
            using var doc = JsonDocument.Parse(json);
            Assert.Equal(snapshot.Meta.GoalCount, doc.RootElement.GetProperty("meta").GetProperty("goalCount").GetInt32());
        }
    }
}
