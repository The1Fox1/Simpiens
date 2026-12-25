using System.Collections.Generic;

namespace Simpiens.Hosting.Atlas
{
    /// <summary>
    /// Root JSON snapshot consumed by the Simpiens Simulation Atlas web workbench.
    /// Combines compile-time introspection of <c>Simpiens.Core</c>, parsed <c>docs/ROADMAP.md</c>
    /// metadata, and the curated domain/causal overlay from <c>tools/atlas/overlay.json</c>.
    /// </summary>
    public sealed class AtlasSnapshot
    {
        public AtlasMeta Meta { get; set; } = new AtlasMeta();
        public List<AtlasDomain> Domains { get; set; } = new List<AtlasDomain>();
        public List<CausalEdge> Edges { get; set; } = new List<CausalEdge>();
        public List<PlannedHook> PlannedHooks { get; set; } = new List<PlannedHook>();
        public GoapData Goap { get; set; } = new GoapData();
        public List<CoreTableInfo> Tables { get; set; } = new List<CoreTableInfo>();
        public List<EnumContractInfo> Contracts { get; set; } = new List<EnumContractInfo>();
        public List<BudgetGauge> Budgets { get; set; } = new List<BudgetGauge>();
        public List<StructLayoutMap> StructLayouts { get; set; } = new List<StructLayoutMap>();
        public SaveFormatInfo SaveFormat { get; set; } = new SaveFormatInfo();
        public RoadmapData Roadmap { get; set; } = new RoadmapData();
    }

    public sealed class AtlasMeta
    {
        public string SchemaVersion { get; set; } = "1.0";
        public string GeneratedUtc { get; set; }
        public string RepoRoot { get; set; }
        public int SaveFormatVersion { get; set; }
        public int GoalCount { get; set; }
        public int ActionCount { get; set; }
        public int StateFactUsed { get; set; }
        public int StateFactMax { get; set; }
        public int TableCount { get; set; }
        public int CommandCount { get; set; }
        public int IntentCount { get; set; }
        public int EpicCount { get; set; }
    }

    public sealed class AtlasDomain
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Subtitle { get; set; }
        public string Summary { get; set; }
        public string Accent { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public string Status { get; set; }
        public string Complexity { get; set; }
        public List<string> Epics { get; set; } = new List<string>();
        public List<string> Directories { get; set; } = new List<string>();
        public List<string> KeyTypes { get; set; } = new List<string>();
        public List<string> Mechanics { get; set; } = new List<string>();
        public DomainMetrics Metrics { get; set; } = new DomainMetrics();
    }

    public sealed class DomainMetrics
    {
        public int GoalCount { get; set; }
        public int ActionCount { get; set; }
        public int FactCount { get; set; }
        public int TableCount { get; set; }
        public int RowCount { get; set; }
        public int CommandCount { get; set; }
        public int PlannedCount { get; set; }
    }

    public sealed class CausalEdge
    {
        public string Id { get; set; }
        public string From { get; set; }
        public string To { get; set; }
        public string Kind { get; set; }
        public string Label { get; set; }
        public string Detail { get; set; }
        public string Epic { get; set; }
        public string Status { get; set; }
        public bool IsPlanned { get; set; }
    }

    public sealed class PlannedHook
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Epic { get; set; }
        public string Status { get; set; }
        public string Complexity { get; set; }
        public string PrimaryDomain { get; set; }
        public List<string> TouchesDomains { get; set; } = new List<string>();
        public string BudgetImpact { get; set; }
        public string Summary { get; set; }
        public string Source { get; set; }
    }

    public sealed class GoapData
    {
        public List<string> Motives { get; set; } = new List<string>();
        public List<string> ActivityFamilies { get; set; } = new List<string>();
        public List<StateFactInfo> Facts { get; set; } = new List<StateFactInfo>();
        public List<GoapGoalInfo> Goals { get; set; } = new List<GoapGoalInfo>();
        public List<GoapActionInfo> Actions { get; set; } = new List<GoapActionInfo>();
        public List<string> Intents { get; set; } = new List<string>();
    }

    public sealed class StateFactInfo
    {
        public int Bit { get; set; }
        public string Name { get; set; }
        public string Domain { get; set; }
        public string Note { get; set; }
        public string Epic { get; set; }
        public List<string> DesiredByGoals { get; set; } = new List<string>();
        public List<string> RequiredByActions { get; set; } = new List<string>();
        public List<string> ProducedByActions { get; set; } = new List<string>();
    }

    public sealed class FactRequirement
    {
        public int Bit { get; set; }
        public string Name { get; set; }
        public bool Value { get; set; }
    }

    public sealed class GoapGoalInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string TypeName { get; set; }
        public string Domain { get; set; }
        public string Motive { get; set; }
        public string Family { get; set; }
        public List<FactRequirement> DesiredFacts { get; set; } = new List<FactRequirement>();
        public List<string> SatisfyingActions { get; set; } = new List<string>();
        public string SourcePath { get; set; }
    }

    public sealed class GoapActionInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string TypeName { get; set; }
        public string Domain { get; set; }
        public float BaseCost { get; set; }
        public List<FactRequirement> Preconditions { get; set; } = new List<FactRequirement>();
        public List<FactRequirement> Effects { get; set; } = new List<FactRequirement>();
        public string SourcePath { get; set; }
    }

    public sealed class CoreTableInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Domain { get; set; }
        public string SourcePath { get; set; }
        public int RowCount { get; set; }
        public int? Capacity { get; set; }
        public List<string> Columns { get; set; } = new List<string>();
        public List<Dictionary<string, string>> Rows { get; set; } = new List<Dictionary<string, string>>();
    }

    public sealed class EnumContractInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Domain { get; set; }
        public string SourcePath { get; set; }
        public List<EnumEntryInfo> Entries { get; set; } = new List<EnumEntryInfo>();
    }

    public sealed class EnumEntryInfo
    {
        public string Name { get; set; }
        public long Value { get; set; }
        public string Domain { get; set; }
        public string Note { get; set; }
    }

    public sealed class BudgetGauge
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Unit { get; set; }
        public int Used { get; set; }
        public int Max { get; set; }
        public int WarnAt { get; set; }
        public string Severity { get; set; }
        public string Domain { get; set; }
        public string Note { get; set; }
        public string SourcePath { get; set; }
    }

    public sealed class StructLayoutMap
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public int TotalBytes { get; set; }
        public int UsedBytes { get; set; }
        public int SpareBytes { get; set; }
        public string SourcePath { get; set; }
        public string Note { get; set; }
        public List<ByteRegion> Regions { get; set; } = new List<ByteRegion>();
    }

    public sealed class ByteRegion
    {
        public string Name { get; set; }
        public int Offset { get; set; }
        public int Bytes { get; set; }
        public string Epic { get; set; }
        public string Domain { get; set; }
        public bool IsSpare { get; set; }
        public string Note { get; set; }
    }

    public sealed class SaveFormatInfo
    {
        public int CurrentVersion { get; set; }
        public string SourcePath { get; set; }
        public List<SaveBlockInfo> Blocks { get; set; } = new List<SaveBlockInfo>();
    }

    public sealed class SaveBlockInfo
    {
        public string Name { get; set; }
        public string TypeName { get; set; }
        public string Domain { get; set; }
    }

    public sealed class RoadmapData
    {
        public string SourcePath { get; set; } = "docs/ROADMAP.md";
        public string LastReconciled { get; set; }
        public List<EpicInfo> Epics { get; set; } = new List<EpicInfo>();
        public List<RemediationInfo> Remediation { get; set; } = new List<RemediationInfo>();
        public List<FindingInfo> CriticalWork { get; set; } = new List<FindingInfo>();
        public List<FindingInfo> OpenFindings { get; set; } = new List<FindingInfo>();
    }

    public sealed class EpicInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Track { get; set; }
        public string Status { get; set; }
        public string Complexity { get; set; }
        public string Summary { get; set; }
        public string DocPath { get; set; }
        public List<string> Domains { get; set; } = new List<string>();
    }

    public sealed class RemediationInfo
    {
        public string Number { get; set; }
        public string Recommendation { get; set; }
        public string Status { get; set; }
        public string Complexity { get; set; }
        public string Detail { get; set; }
    }

    public sealed class FindingInfo
    {
        public string Kind { get; set; }
        public string Title { get; set; }
        public string Detail { get; set; }
        public string Source { get; set; }
        public string Complexity { get; set; }
        public List<string> Domains { get; set; } = new List<string>();
    }

    public sealed class OverlayFile
    {
        public List<AtlasDomain> Domains { get; set; } = new List<AtlasDomain>();
        public List<CausalEdge> Edges { get; set; } = new List<CausalEdge>();
        public List<PlannedHook> PlannedHooks { get; set; } = new List<PlannedHook>();
        public Dictionary<string, List<string>> EpicDomainHints { get; set; } = new Dictionary<string, List<string>>();
    }
}
