using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Simpiens.Cognition.Contracts;
using Simpiens.Cognition.Pathfinding;
using Simpiens.Cognition.Planning;
using Simpiens.Cognition.Planning.Domain;
using Simpiens.Cognition.Social;
using Simpiens.Intervention;
using Simpiens.Narrative;
using Simpiens.Simulation;
using Simpiens.Simulation.Creatures;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;
using Simpiens.Simulation.Persistence;
using Simpiens.Simulation.Places;
using Simpiens.Simulation.Skills;
using Simpiens.Simulation.Social;
using Simpiens.Simulation.Spatial;
using Simpiens.Simulation.World;

namespace Simpiens.Hosting.Atlas
{
    /// <summary>
    /// Builds a live <see cref="AtlasSnapshot"/> by introspecting compiled <c>Simpiens.Core</c> types
    /// (GOAP domain, 26+ data tables, commands, events, RNG salts, struct/capacity budgets) and merging
    /// <c>docs/ROADMAP.md</c> + <c>tools/atlas/overlay.json</c>.
    /// </summary>
    public static class AtlasExporter
    {
        public static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        private static readonly Regex EnumLineCommentRegex = new Regex(
            @"^\s*(?:public\s+const\s+\w+\s+)?(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*(?<val>\d+)\s*[,;]\s*(?://\s*(?<note>.+))?$",
            RegexOptions.Compiled);

        private sealed class NullPathfinder : IAsyncPathfinder
        {
            public ValueTask<PathResponse> CalculatePathAsync(PathRequest request, SharedWorldSnapshot snapshot)
                => new ValueTask<PathResponse>((PathResponse)null);
        }

        public static string FindRepoRoot(string startDir = null)
        {
            string[] candidates =
            {
                startDir,
                Environment.CurrentDirectory,
                AppContext.BaseDirectory
            };

            for (int c = 0; c < candidates.Length; c++)
            {
                if (string.IsNullOrWhiteSpace(candidates[c])) continue;
                var dir = new DirectoryInfo(candidates[c]);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "docs", "ROADMAP.md")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }
            return null;
        }

        public static AtlasSnapshot Export(string repoRoot = null)
        {
            string root = repoRoot ?? FindRepoRoot();
            var overlay = LoadOverlay(root);
            var snapshot = new AtlasSnapshot
            {
                Meta = new AtlasMeta
                {
                    GeneratedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                    RepoRoot = root != null ? Path.GetFileName(root) : "Simpiens",
                    SaveFormatVersion = SessionSaveHeader.CurrentFormatVersion
                }
            };

            snapshot.Domains = overlay.Domains.Count > 0 ? overlay.Domains : BuildFallbackDomains();
            snapshot.Edges = overlay.Edges;
            snapshot.PlannedHooks = overlay.PlannedHooks;

            // 1. GOAP Domain
            snapshot.Goap = ExtractGoap(root);

            // 2. Core Data Tables
            snapshot.Tables = ExtractTables();

            // 3. Commands, Events, RNG Salts, Social Contracts
            snapshot.Contracts = ExtractContracts(root);

            // 4. Hard Architectural Budgets & Byte Layout Maps
            snapshot.Budgets = ExtractBudgets(snapshot.Goap.Facts.Count);
            snapshot.StructLayouts = ExtractStructLayouts();
            snapshot.SaveFormat = ExtractSaveFormat();

            // 5. Roadmap & Open Findings
            snapshot.Roadmap = RoadmapParser.Parse(root, overlay.EpicDomainHints);

            // 6. Compute per-domain live counts & top-level meta counters
            PopulateDomainMetrics(snapshot);
            snapshot.Meta.GoalCount = snapshot.Goap.Goals.Count;
            snapshot.Meta.ActionCount = snapshot.Goap.Actions.Count;
            snapshot.Meta.StateFactUsed = snapshot.Goap.Facts.Count;
            snapshot.Meta.StateFactMax = WorldState.MaxFacts;
            snapshot.Meta.TableCount = snapshot.Tables.Count;
            snapshot.Meta.CommandCount = Enum.GetValues(typeof(InfluenceCommandType)).Length - 1; // excluding None
            snapshot.Meta.IntentCount = snapshot.Goap.Intents.Count;
            snapshot.Meta.EpicCount = snapshot.Roadmap.Epics.Count;

            return snapshot;
        }

        public static string ExportJson(string repoRoot = null)
        {
            var snapshot = Export(repoRoot);
            return JsonSerializer.Serialize(snapshot, JsonOptions);
        }

        private static OverlayFile LoadOverlay(string repoRoot)
        {
            if (string.IsNullOrWhiteSpace(repoRoot)) return new OverlayFile();
            string path = Path.Combine(repoRoot, "tools", "atlas", "overlay.json");
            if (!File.Exists(path)) return new OverlayFile();

            string json = File.ReadAllText(path);
            var readOptions = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };
            return JsonSerializer.Deserialize<OverlayFile>(json, readOptions) ?? new OverlayFile();
        }

        private static GoapData ExtractGoap(string repoRoot)
        {
            var goap = new GoapData();
            foreach (Motive m in Enum.GetValues(typeof(Motive)))
            {
                if (m != Motive.None) goap.Motives.Add(m.ToString());
            }
            foreach (ActivityFamily f in Enum.GetValues(typeof(ActivityFamily)))
            {
                goap.ActivityFamilies.Add(f.ToString());
            }

            var factComments = ReadInlineComments(repoRoot, "dotnet/Simpiens.Core/Cognition/Planning/StateFact.cs");
            var factMap = new Dictionary<StateFact, StateFactInfo>();

            foreach (StateFact fact in Enum.GetValues(typeof(StateFact)))
            {
                string name = fact.ToString();
                factComments.TryGetValue(name, out string note);
                var info = new StateFactInfo
                {
                    Bit = (int)fact,
                    Name = name,
                    Domain = ClassifyFactDomain(name),
                    Note = note ?? string.Empty,
                    Epic = ExtractEpicTag(note)
                };
                factMap[fact] = info;
                goap.Facts.Add(info);
            }
            goap.Facts.Sort((a, b) => a.Bit.CompareTo(b.Bit));

            var pathfinder = new NullPathfinder();
            var graph = OutpostGoapDomain.BuildActionGraph(pathfinder);
            var goals = OutpostGoapDomain.BuildGoals();

            // Extract actions
            for (int i = 0; i < graph.Actions.Count; i++)
            {
                var action = graph.Actions[i];
                var pre = DecodeWorldState(action.Preconditions);
                var eff = DecodeWorldState(action.Effects);
                string typeName = action.GetType().Name;
                var info = new GoapActionInfo
                {
                    Id = "action:" + typeName,
                    Name = action.Name,
                    TypeName = typeName,
                    Domain = ClassifyGoapDomain(typeName + " " + action.Name),
                    BaseCost = action.BaseCost,
                    Preconditions = pre,
                    Effects = eff,
                    SourcePath = "dotnet/Simpiens.Core/Cognition/Planning/Actions/" + typeName + ".cs"
                };
                goap.Actions.Add(info);

                for (int p = 0; p < pre.Count; p++)
                {
                    var f = (StateFact)pre[p].Bit;
                    if (factMap.TryGetValue(f, out var fi) && !fi.RequiredByActions.Contains(action.Name))
                    {
                        fi.RequiredByActions.Add(action.Name);
                    }
                }
                for (int e = 0; e < eff.Count; e++)
                {
                    var f = (StateFact)eff[e].Bit;
                    if (factMap.TryGetValue(f, out var fi) && !fi.ProducedByActions.Contains(action.Name))
                    {
                        fi.ProducedByActions.Add(action.Name);
                    }
                }
            }

            // Extract goals
            var satisfyingBuffer = new List<GoapAction>();
            for (int i = 0; i < goals.Count; i++)
            {
                var goal = goals[i];
                var desired = DecodeWorldState(goal.DesiredState);
                satisfyingBuffer.Clear();
                graph.GetActionsSatisfying(goal.DesiredState, satisfyingBuffer);
                string typeName = goal.GetType().Name;

                var info = new GoapGoalInfo
                {
                    Id = "goal:" + typeName,
                    Name = goal.Name,
                    TypeName = typeName,
                    Domain = ClassifyGoapDomain(typeName + " " + goal.Name + " " + goal.Motive),
                    Motive = goal.Motive.ToString(),
                    Family = goal.Family.ToString(),
                    DesiredFacts = desired,
                    SourcePath = "dotnet/Simpiens.Core/Cognition/Planning/Goals/" + typeName + ".cs"
                };
                for (int s = 0; s < satisfyingBuffer.Count; s++)
                {
                    if (!info.SatisfyingActions.Contains(satisfyingBuffer[s].Name))
                    {
                        info.SatisfyingActions.Add(satisfyingBuffer[s].Name);
                    }
                }
                goap.Goals.Add(info);

                for (int d = 0; d < desired.Count; d++)
                {
                    var f = (StateFact)desired[d].Bit;
                    if (factMap.TryGetValue(f, out var fi) && !fi.DesiredByGoals.Contains(goal.Name))
                    {
                        fi.DesiredByGoals.Add(goal.Name);
                    }
                }
            }

            // Extract AgentIntent subclasses
            var intentBase = typeof(AgentIntent);
            var intents = intentBase.Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && intentBase.IsAssignableFrom(t))
                .Select(t => t.Name)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();
            goap.Intents = intents;

            return goap;
        }

        private static List<FactRequirement> DecodeWorldState(in WorldState state)
        {
            var list = new List<FactRequirement>();
            if (state.Mask == 0) return list;
            foreach (StateFact fact in Enum.GetValues(typeof(StateFact)))
            {
                if (state.IsSet(fact))
                {
                    list.Add(new FactRequirement
                    {
                        Bit = (int)fact,
                        Name = fact.ToString(),
                        Value = state.Get(fact)
                    });
                }
            }
            return list;
        }

        private static List<CoreTableInfo> ExtractTables()
        {
            var tables = new List<CoreTableInfo>
            {
                BuildTable("items", "Item Catalog", "economy", "dotnet/Simpiens.Core/Simulation/Items/ItemCatalog.cs", ItemCatalog.All, ItemCatalog.Capacity),
                BuildTable("equipment_slots", "Equipment Slots", "combat", "dotnet/Simpiens.Core/Simulation/Items/EquipmentSlots.cs", EquipmentSlots.All, EquipmentSlots.Capacity),
                BuildTable("recipes", "Crafting Recipes", "workshops", "dotnet/Simpiens.Core/Simulation/Items/RecipeBook.cs", RecipeBook.All, null),
                BuildTable("stations", "Station Kinds", "workshops", "dotnet/Simpiens.Core/Simulation/Items/StationTable.cs", StationTable.All, null),
                BuildTable("skills", "Skills", "skills", "dotnet/Simpiens.Core/Simulation/Skills/SkillTable.cs", SkillTable.All, SkillTable.Capacity),
                BuildTable("passions", "Passions", "skills", "dotnet/Simpiens.Core/Simulation/Skills/PassionTable.cs", PassionTable.All, null),
                BuildTable("techniques", "Techniques", "skills", "dotnet/Simpiens.Core/Simulation/Skills/TechniqueTable.cs", TechniqueTable.All, null),
                BuildTable("callings", "Callings", "skills", "dotnet/Simpiens.Core/Simulation/Skills/CallingTable.cs", CallingTable.All, null),
                BuildTable("deeds", "Deeds", "skills", "dotnet/Simpiens.Core/Simulation/Skills/DeedTable.cs", DeedTable.All, DeedTable.Capacity),
                BuildTable("epithets", "Epithets", "skills", "dotnet/Simpiens.Core/Simulation/Skills/EpithetTable.cs", EpithetTable.All, null),
                BuildTable("scars", "Scars", "skills", "dotnet/Simpiens.Core/Simulation/Skills/ScarTable.cs", ScarTable.All, null),
                BuildTable("earned_traits", "Earned Traits", "skills", "dotnet/Simpiens.Core/Simulation/Skills/EarnedTraitTable.cs", EarnedTraitTable.All, null),
                BuildTable("thoughts", "Thoughts", "life", "dotnet/Simpiens.Core/Simulation/Life/ThoughtTable.cs", ThoughtTable.All, ThoughtTable.Capacity),
                BuildTable("mood_terms", "Mood Terms", "life", "dotnet/Simpiens.Core/Simulation/Life/MoodRules.cs", MoodRules.AllTerms.ToArray(), null),
                BuildTable("wants", "Wants", "life", "dotnet/Simpiens.Core/Simulation/Life/WantTable.cs", WantTable.All, WantTable.Capacity),
                BuildTable("activities", "Leisure Activities", "life", "dotnet/Simpiens.Core/Simulation/Life/ActivityTable.cs", ActivityTable.All, ActivityTable.Capacity),
                BuildTable("tastes", "Personal Tastes", "life", "dotnet/Simpiens.Core/Simulation/Life/TasteTable.cs", TasteTable.All, TasteTable.Capacity),
                BuildTable("aspirations", "Life Aspirations", "life", "dotnet/Simpiens.Core/Simulation/Life/AspirationTable.cs", AspirationTable.All, AspirationTable.Capacity),
                BuildTable("petitions", "Player Petitions", "life", "dotnet/Simpiens.Core/Simulation/Life/PetitionTable.cs", PetitionTable.All, PetitionTable.Capacity),
                BuildTable("drifter_archetypes", "Drifter Archetypes", "life", "dotnet/Simpiens.Core/Simulation/Life/DrifterArchetypeTable.cs", DrifterArchetypeTable.All, DrifterArchetypeTable.Capacity),
                BuildTable("bond_stages", "Bond Stages", "social", "dotnet/Simpiens.Core/Simulation/Social/BondStageTable.cs", BondStageTable.All, BondStageTable.Capacity),
                BuildTable("conversations", "Conversation Topics", "social", "dotnet/Simpiens.Core/Simulation/Social/ConversationTable.cs", ConversationTable.All, ConversationTable.Capacity),
                BuildTable("creatures", "Creature Catalog", "combat", "dotnet/Simpiens.Core/Simulation/Creatures/CreatureCatalog.cs", CreatureCatalog.All, CreatureCatalog.Capacity),
                BuildTable("creature_titles", "Named Creature Ranks", "combat", "dotnet/Simpiens.Core/Simulation/Creatures/CreatureTitleTable.cs", CreatureTitleTable.All, null),
                BuildTable("buildings", "Building Kinds", "places", "dotnet/Simpiens.Core/Simulation/Places/BuildingTable.cs", BuildingTable.All, null),
                BuildTable("furniture", "Furniture Kinds", "places", "dotnet/Simpiens.Core/Simulation/Places/FurnitureTable.cs", FurnitureTable.All, null),
                BuildTable("decor", "Decor Pieces", "places", "dotnet/Simpiens.Core/Simulation/Places/DecorTable.cs", DecorTable.All, DecorTuning.Capacity),
                BuildTable("landmarks", "Floor Landmarks", "places", "dotnet/Simpiens.Core/Simulation/World/LandmarkTable.cs", LandmarkTable.All, null)
            };
            return tables;
        }

        private static CoreTableInfo BuildTable<T>(string id, string name, string domain, string sourcePath, IEnumerable<T> items, int? capacity)
        {
            var table = new CoreTableInfo
            {
                Id = id,
                Name = name,
                Domain = domain,
                SourcePath = sourcePath,
                Capacity = capacity
            };

            var rowList = new List<T>();
            if (items != null)
            {
                foreach (var item in items)
                {
                    if (item != null) rowList.Add(item);
                }
            }
            table.RowCount = rowList.Count;

            var itemType = typeof(T);
            var members = new List<MemberInfo>();
            foreach (var p in itemType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.CanRead && p.GetIndexParameters().Length == 0 && IsScalarOrSummaryType(p.PropertyType))
                {
                    members.Add(p);
                }
            }
            foreach (var f in itemType.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (IsScalarOrSummaryType(f.FieldType))
                {
                    members.Add(f);
                }
            }

            // Cap columns for clean tabular readability while preserving identifiers & stats
            int maxCols = Math.Min(members.Count, 12);
            for (int i = 0; i < maxCols; i++) table.Columns.Add(members[i].Name);

            for (int r = 0; r < rowList.Count; r++)
            {
                var row = new Dictionary<string, string>(StringComparer.Ordinal);
                object instance = rowList[r];
                for (int c = 0; c < maxCols; c++)
                {
                    object val = members[c] is PropertyInfo pi
                        ? pi.GetValue(instance)
                        : ((FieldInfo)members[c]).GetValue(instance);
                    row[members[c].Name] = FormatCell(val);
                }
                table.Rows.Add(row);
            }

            return table;
        }

        private static bool IsScalarOrSummaryType(Type t)
        {
            var u = Nullable.GetUnderlyingType(t) ?? t;
            if (u.IsPrimitive || u.IsEnum || u == typeof(string) || u == typeof(decimal)) return true;
            if (u.IsArray && (u.GetElementType().IsPrimitive || u.GetElementType().IsEnum || u.GetElementType() == typeof(string))) return true;
            if (u.IsValueType && !u.IsGenericType) return true;
            return false;
        }

        private static string FormatCell(object val)
        {
            if (val == null) return string.Empty;
            if (val is string s) return s;
            if (val is bool b) return b ? "yes" : "no";
            if (val is float f) return f.ToString("0.##", CultureInfo.InvariantCulture);
            if (val is double d) return d.ToString("0.##", CultureInfo.InvariantCulture);
            if (val is Array arr)
            {
                var parts = new List<string>(arr.Length);
                foreach (var elem in arr) parts.Add(FormatCell(elem));
                return string.Join(", ", parts);
            }
            if (val is IFormattable fmt) return fmt.ToString(null, CultureInfo.InvariantCulture);
            return val.ToString() ?? string.Empty;
        }

        private static List<EnumContractInfo> ExtractContracts(string repoRoot)
        {
            var contracts = new List<EnumContractInfo>();

            // 1. InfluenceCommandType
            var cmdNotes = ReadInlineComments(repoRoot, "dotnet/Simpiens.Core/Intervention/InfluenceEvent.cs");
            var cmdContract = new EnumContractInfo
            {
                Id = "commands",
                Name = "Player Commands (InfluenceCommandType)",
                Kind = "Command",
                Domain = "persistence",
                SourcePath = "dotnet/Simpiens.Core/Intervention/InfluenceEvent.cs"
            };
            foreach (InfluenceCommandType cmd in Enum.GetValues(typeof(InfluenceCommandType)))
            {
                if (cmd == InfluenceCommandType.None) continue;
                string name = cmd.ToString();
                cmdNotes.TryGetValue(name, out string note);
                cmdContract.Entries.Add(new EnumEntryInfo
                {
                    Name = name,
                    Value = (byte)cmd,
                    Domain = ClassifyCommandDomain(name),
                    Note = note ?? string.Empty
                });
            }
            contracts.Add(cmdContract);

            // 2. ChronicleEventType
            var chronNotes = ReadInlineComments(repoRoot, "dotnet/Simpiens.Core/Narrative/ChronicleEvent.cs");
            var chronContract = new EnumContractInfo
            {
                Id = "chronicle",
                Name = "Chronicle Events (ChronicleEventType)",
                Kind = "Event",
                Domain = "life",
                SourcePath = "dotnet/Simpiens.Core/Narrative/ChronicleEvent.cs"
            };
            foreach (ChronicleEventType ev in Enum.GetValues(typeof(ChronicleEventType)))
            {
                string name = ev.ToString();
                chronNotes.TryGetValue(name, out string note);
                chronContract.Entries.Add(new EnumEntryInfo
                {
                    Name = name,
                    Value = (byte)ev,
                    Domain = ClassifyGoapDomain(name),
                    Note = note ?? string.Empty
                });
            }
            contracts.Add(chronContract);

            // 3. SimRandomSalt
            var saltNotes = ReadInlineComments(repoRoot, "dotnet/Simpiens.Core/Simulation/SimRandom.cs");
            var saltContract = new EnumContractInfo
            {
                Id = "rng_salts",
                Name = "Seeded RNG Streams (SimRandomSalt)",
                Kind = "Determinism",
                Domain = "persistence",
                SourcePath = "dotnet/Simpiens.Core/Simulation/SimRandom.cs"
            };
            var saltFields = typeof(SimRandomSalt).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(uint))
                .Select(f => (Name: f.Name, Value: Convert.ToInt64(f.GetRawConstantValue(), CultureInfo.InvariantCulture)))
                .OrderBy(x => x.Value);
            foreach (var salt in saltFields)
            {
                saltNotes.TryGetValue(salt.Name, out string note);
                saltContract.Entries.Add(new EnumEntryInfo
                {
                    Name = salt.Name,
                    Value = salt.Value,
                    Domain = ClassifyGoapDomain(salt.Name),
                    Note = note ?? string.Empty
                });
            }
            contracts.Add(saltContract);

            // 4. KnownFact flags
            var knownContract = new EnumContractInfo
            {
                Id = "known_facts",
                Name = "Per-Peer Social Facts (KnownFact bitmask)",
                Kind = "Bitmask",
                Domain = "social",
                SourcePath = "dotnet/Simpiens.Core/Cognition/Social/AffinityRecord.cs"
            };
            foreach (KnownFact kf in Enum.GetValues(typeof(KnownFact)))
            {
                if (kf == KnownFact.None) continue;
                knownContract.Entries.Add(new EnumEntryInfo
                {
                    Name = kf.ToString(),
                    Value = (byte)kf,
                    Domain = "social",
                    Note = "Stored in AffinityRecord byte 6 (8-bit flags)"
                });
            }
            contracts.Add(knownContract);

            return contracts;
        }

        private static List<BudgetGauge> ExtractBudgets(int factCount)
        {
            var defaultGoods = new List<StallGood>(TradeStallData.GoodsCapacity);
            EconomyTuning.Default.StallGoods(defaultGoods);

            int lifeTotal = Unsafe.SizeOf<CrawlerLife>();
            int lifeUsed = lifeTotal - CrawlerLife.SpareBytes;
            int traitsTotal = Unsafe.SizeOf<CrawlerTraits>();
            int traitsUsed = traitsTotal - CrawlerTraits.SpareBytes;
            int affinityTotal = Unsafe.SizeOf<AffinityRecord>();

            return new List<BudgetGauge>
            {
                MakeGauge("state_facts", "GOAP StateFact Bits", "bits", factCount, WorldState.MaxFacts, 56, "cognition",
                    "64-bit WorldState bitmask. Guard fires at 61; widening requires changing WorldState.",
                    "dotnet/Simpiens.Core/Cognition/Planning/StateFact.cs"),
                MakeGauge("crawler_life", "CrawlerLife Record", "B", lifeUsed, lifeTotal, 460, "life",
                    $"Fixed {lifeTotal}B unmanaged record ({CrawlerLife.SpareBytes}B spare at 401..511 for future life fields without format bump).",
                    "dotnet/Simpiens.Core/Simulation/Life/CrawlerLife.cs"),
                MakeGauge("crawler_traits", "CrawlerTraits Record", "B", traitsUsed, traitsTotal, 232, "skills",
                    $"Fixed {traitsTotal}B unmanaged record ({CrawlerTraits.SpareBytes}B spare at 224..255).",
                    "dotnet/Simpiens.Core/Simulation/Skills/CrawlerTraits.cs"),
                MakeGauge("affinity_record", "AffinityRecord Struct", "B", affinityTotal, affinityTotal, 12, "social",
                    "12B unmanaged dyadic record; all padding bytes reclaimed by LIFE-2 (Stage, KnownFacts, TalkFlags). 0B spare.",
                    "dotnet/Simpiens.Core/Cognition/Social/AffinityRecord.cs"),
                MakeGauge("stall_goods", "TradeStall Goods Capacity", "goods", defaultGoods.Count, TradeStallData.GoodsCapacity, 42, "economy",
                    $"Default outpost stall trades {defaultGoods.Count}/{TradeStallData.GoodsCapacity} items; raising capacity bumps save format.",
                    "dotnet/Simpiens.Core/Simulation/Economy/TradeStallData.cs"),
                MakeGauge("thoughts", "ThoughtTable Capacity", "rows", ThoughtTable.All.Count, ThoughtTable.Capacity, 58, "life",
                    "Static table backed by fixed-size lookup array.",
                    "dotnet/Simpiens.Core/Simulation/Life/ThoughtTable.cs"),
                MakeGauge("skills_cap", "SkillTable Capacity", "skills", SkillTable.All.Count, SkillTable.Capacity, 14, "skills",
                    "CrawlerTraits reserves 16 skill slots for passions and 48 technique slots.",
                    "dotnet/Simpiens.Core/Simulation/Skills/SkillTable.cs"),
                MakeGauge("equip_slots", "EquipmentSlots Capacity", "slots", EquipmentSlots.All.Count, EquipmentSlots.Capacity, 14, "combat",
                    "Save format 11 allocated 16 fixed equipment slot indices per crawler.",
                    "dotnet/Simpiens.Core/Simulation/Items/EquipmentSlots.cs")
            };
        }

        private static BudgetGauge MakeGauge(string id, string name, string unit, int used, int max, int warnAt, string domain, string note, string sourcePath)
        {
            double ratio = max > 0 ? (double)used / max : 0;
            string severity = ratio >= 0.95 ? "critical" : (used >= warnAt || ratio >= 0.80 ? "warn" : "ok");
            return new BudgetGauge
            {
                Id = id,
                Name = name,
                Unit = unit,
                Used = used,
                Max = max,
                WarnAt = warnAt,
                Severity = severity,
                Domain = domain,
                Note = note,
                SourcePath = sourcePath
            };
        }

        private static List<StructLayoutMap> ExtractStructLayouts()
        {
            int lifeSize = Unsafe.SizeOf<CrawlerLife>();
            int traitsSize = Unsafe.SizeOf<CrawlerTraits>();
            int affinitySize = Unsafe.SizeOf<AffinityRecord>();

            return new List<StructLayoutMap>
            {
                new StructLayoutMap
                {
                    Id = "crawler_life",
                    Name = "CrawlerLife (512B Unmanaged Life Record)",
                    TotalBytes = lifeSize,
                    UsedBytes = lifeSize - CrawlerLife.SpareBytes,
                    SpareBytes = CrawlerLife.SpareBytes,
                    SourcePath = "dotnet/Simpiens.Core/Simulation/Life/CrawlerLife.cs",
                    Note = "Saved raw in format 15+; spare bytes allow additive fields that treat 0 as none with zero format bump.",
                    Regions = new List<ByteRegion>
                    {
                        new ByteRegion { Name = "Thoughts (16×8B)", Offset = 0, Bytes = 128, Epic = "Epic LIFE-1", Domain = "life", Note = "Active mood thoughts, stacks, subject slot, start tick" },
                        new ByteRegion { Name = "Subjects (4×16B)", Offset = 128, Bytes = 64, Epic = "Epic LIFE-1", Domain = "life", Note = "EntityIds referenced by thoughts" },
                        new ByteRegion { Name = "Wants (3×24B)", Offset = 192, Bytes = 72, Epic = "Epic LIFE-1", Domain = "life", Note = "Daily wants: activity, venue, expiry, friend" },
                        new ByteRegion { Name = "Boredom, Rhythm & Variety", Offset = 264, Bytes = 32, Epic = "Epic LIFE-1", Domain = "life", Note = "Boredom, weariness, windfall, intention, curiosity, chronotype, 8B variety, wokeAt" },
                        new ByteRegion { Name = "Taste & Romance Flags", Offset = 296, Bytes = 4, Epic = "Epic LIFE-2", Domain = "social", Note = "Like, dislike, secondary taste, romance flags" },
                        new ByteRegion { Name = "Keepsakes (2×24B)", Offset = 300, Bytes = 48, Epic = "Epic LIFE-2", Domain = "social", Note = "Treasured gifts with giver, grade, loved/partner flags" },
                        new ByteRegion { Name = "Partner / Courtship", Offset = 348, Bytes = 28, Epic = "Epic LIFE-2", Domain = "social", Note = "Partner EntityId, bondSince, lastBondAction, PartnerKind, giftsGiven" },
                        new ByteRegion { Name = "Aspiration & Petition", Offset = 376, Bytes = 24, Epic = "Epic LIFE-3", Domain = "life", Note = "Aspiration kind/stage/progress + active player petition state & target" },
                        new ByteRegion { Name = "Drifter Archetype", Offset = 400, Bytes = CrawlerLife.DrifterArchetypeBytes, Epic = "Epic LIFE-3", Domain = "life", Note = "Passing drifter archetype byte (Traveller, ProspectingMiner, WanderingBard, RelicPeddler; L8)" },
                        new ByteRegion { Name = "Spare (future headroom)", Offset = 401, Bytes = CrawlerLife.SpareBytes, Epic = "Future", Domain = "life", IsSpare = true, Note = "Remaining additive headroom for future life features without format bump" }
                    }
                },
                new StructLayoutMap
                {
                    Id = "crawler_traits",
                    Name = "CrawlerTraits (256B Unmanaged Skills & Legend Record)",
                    TotalBytes = traitsSize,
                    UsedBytes = traitsSize - CrawlerTraits.SpareBytes,
                    SpareBytes = CrawlerTraits.SpareBytes,
                    SourcePath = "dotnet/Simpiens.Core/Simulation/Skills/CrawlerTraits.cs",
                    Note = "Introduced in Epic 11 (save format 12); fixed 256B unmanaged block.",
                    Regions = new List<ByteRegion>
                    {
                        new ByteRegion { Name = "Passions (16B)", Offset = 0, Bytes = 16, Epic = "Epic 11", Domain = "skills", Note = "One passion byte per skill capacity slot" },
                        new ByteRegion { Name = "Techniques (48B)", Offset = 16, Bytes = 48, Epic = "Epic 11", Domain = "skills", Note = "3 bands × 16 skills" },
                        new ByteRegion { Name = "Teachers (4×20B)", Offset = 64, Bytes = 80, Epic = "Epic 11", Domain = "skills", Note = "First mentors remembered per skill" },
                        new ByteRegion { Name = "Deed Counts (32B)", Offset = 144, Bytes = 32, Epic = "Epic 11", Domain = "skills", Note = "16×ushort deed counters" },
                        new ByteRegion { Name = "Calling, Epithet, Traits & Scars", Offset = 176, Bytes = 32, Epic = "Epic 11", Domain = "skills", Note = "Calling, epithet + subject EntityId, 4 earned traits, 4 scars, grudge lair" },
                        new ByteRegion { Name = "Grudge Target (16B)", Offset = 208, Bytes = 16, Epic = "Epic 11", Domain = "combat", Note = "EntityId of named creature nemesis" },
                        new ByteRegion { Name = "Spare (32B)", Offset = 224, Bytes = CrawlerTraits.SpareBytes, Epic = "Future", Domain = "skills", IsSpare = true, Note = "Remaining headroom for Doctrine/careers in Epic 12" }
                    }
                },
                new StructLayoutMap
                {
                    Id = "affinity_record",
                    Name = "AffinityRecord (12B Dyadic Opinion Record)",
                    TotalBytes = affinitySize,
                    UsedBytes = affinitySize,
                    SpareBytes = 0,
                    SourcePath = "dotnet/Simpiens.Core/Cognition/Social/AffinityRecord.cs",
                    Note = "Stored per crawler pair in AgentMemory; 0 bytes spare after LIFE-2 reclaimed all 3 padding bytes.",
                    Regions = new List<ByteRegion>
                    {
                        new ByteRegion { Name = "4 Axes (W/T/F/R)", Offset = 0, Bytes = 4, Epic = "Epic 7", Domain = "social", Note = "Warmth, Trust, Fear, Respect (sbyte each)" },
                        new ByteRegion { Name = "InteractionCount", Offset = 4, Bytes = 1, Epic = "Epic 7", Domain = "social", Note = "Total dyadic interactions" },
                        new ByteRegion { Name = "BondStage", Offset = 5, Bytes = 1, Epic = "Epic LIFE-2", Domain = "social", Note = "Acquaintance -> Partner/Rival/Bereaved" },
                        new ByteRegion { Name = "KnownFacts (8 flags)", Offset = 6, Bytes = 1, Epic = "Epic LIFE-2", Domain = "social", Note = "Taste, Passion, Want, Mood, PartnerStatus, Deed, Gifted, ChemistryFelt" },
                        new ByteRegion { Name = "TalkFlags", Offset = 7, Bytes = 1, Epic = "Epic LIFE-2", Domain = "social", Note = "Per-pair conversation cooldown/flags" },
                        new ByteRegion { Name = "LastInteractionTick", Offset = 8, Bytes = 4, Epic = "Epic 7", Domain = "social", Note = "uint tick stamp for temporal decay" }
                    }
                }
            };
        }

        private static SaveFormatInfo ExtractSaveFormat()
        {
            var info = new SaveFormatInfo
            {
                CurrentVersion = SessionSaveHeader.CurrentFormatVersion,
                SourcePath = "dotnet/Simpiens.Core/Simulation/Persistence/SessionSave.cs"
            };

            foreach (var prop in typeof(SessionSave).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                info.Blocks.Add(new SaveBlockInfo
                {
                    Name = prop.Name,
                    TypeName = prop.PropertyType.Name,
                    Domain = ClassifySaveBlockDomain(prop.Name)
                });
            }
            return info;
        }

        private static void PopulateDomainMetrics(AtlasSnapshot snapshot)
        {
            var byId = snapshot.Domains.ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase);

            foreach (var g in snapshot.Goap.Goals)
            {
                if (byId.TryGetValue(g.Domain, out var d)) d.Metrics.GoalCount++;
            }
            foreach (var a in snapshot.Goap.Actions)
            {
                if (byId.TryGetValue(a.Domain, out var d)) d.Metrics.ActionCount++;
            }
            foreach (var f in snapshot.Goap.Facts)
            {
                if (byId.TryGetValue(f.Domain, out var d)) d.Metrics.FactCount++;
            }
            foreach (var t in snapshot.Tables)
            {
                if (byId.TryGetValue(t.Domain, out var d))
                {
                    d.Metrics.TableCount++;
                    d.Metrics.RowCount += t.RowCount;
                }
            }
            var cmdContract = snapshot.Contracts.FirstOrDefault(c => c.Id == "commands");
            if (cmdContract != null)
            {
                foreach (var entry in cmdContract.Entries)
                {
                    if (byId.TryGetValue(entry.Domain, out var d)) d.Metrics.CommandCount++;
                }
            }
            foreach (var hook in snapshot.PlannedHooks)
            {
                if (byId.TryGetValue(hook.PrimaryDomain, out var d)) d.Metrics.PlannedCount++;
            }
        }

        private static Dictionary<string, string> ReadInlineComments(string repoRoot, string relativePath)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(repoRoot)) return map;
            string full = Path.Combine(repoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) return map;

            string[] lines = File.ReadAllLines(full);
            string pendingSummary = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("/// <summary>", StringComparison.Ordinal))
                {
                    pendingSummary = trimmed.Replace("/// <summary>", string.Empty).Replace("</summary>", string.Empty).Trim();
                    continue;
                }

                var m = EnumLineCommentRegex.Match(lines[i]);
                if (m.Success)
                {
                    string name = m.Groups["name"].Value;
                    string inlineNote = m.Groups["note"].Success ? m.Groups["note"].Value.Trim() : null;
                    string note = !string.IsNullOrEmpty(inlineNote) ? inlineNote : pendingSummary;
                    if (!string.IsNullOrEmpty(note)) map[name] = note;
                    pendingSummary = null;
                }
                else if (!trimmed.StartsWith("///", StringComparison.Ordinal) && trimmed.Length > 0)
                {
                    pendingSummary = null;
                }
            }
            return map;
        }

        private static string ExtractEpicTag(string note)
        {
            if (string.IsNullOrEmpty(note)) return string.Empty;
            var m = Regex.Match(note, @"Epic\s+(?:LIFE-\d|PLACES|\d+(?:\s+Part\s+\d)?|UI-\w+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Value : string.Empty;
        }

        private static string ClassifyFactDomain(string name)
        {
            string l = name.ToLowerInvariant();
            if (l.Contains("gift") || l.Contains("peer") || l.Contains("gossip") || l.Contains("warm") || l.Contains("trust") || l.Contains("respect") || l.Contains("aid")) return "social";
            if (l.Contains("want") || l.Contains("recreate") || l.Contains("rest") || l.Contains("bunk") || l.Contains("stress") || l.Contains("hung") || l.Contains("food") || l.Contains("leftoutpost")) return "life";
            if (l.Contains("manual") || l.Contains("drill")) return "skills";
            if (l.Contains("weapon") || l.Contains("hunt") || l.Contains("lair") || l.Contains("loot") || l.Contains("fallen") || l.Contains("threat") || l.Contains("fear") || l.Contains("hazard") || l.Contains("medicine")) return "combat";
            if (l.Contains("directive") || l.Contains("group") || l.Contains("anchor")) return "guild";
            if (l.Contains("stall") || l.Contains("bounty") || l.Contains("provision") || l.Contains("salvage") || l.Contains("scout") || l.Contains("tool") || l.Contains("resource")) return "economy";
            return "cognition";
        }

        private static string ClassifyGoapDomain(string name)
        {
            string l = name.ToLowerInvariant();
            if (l.Contains("station") || l.Contains("craft") || l.Contains("forge") || l.Contains("work")) return "workshops";
            if (l.Contains("gift") || l.Contains("social") || l.Contains("peer") || l.Contains("talk") || l.Contains("bond") || l.Contains("romance") || l.Contains("chemistry") || l.Contains("aid") || l.Contains("share")) return "social";
            if (l.Contains("recreate") || l.Contains("want") || l.Contains("taste") || l.Contains("mood") || l.Contains("aspiration") || l.Contains("petition") || l.Contains("rest") || l.Contains("sleep") || l.Contains("bunk") || l.Contains("hung") || l.Contains("eat") || l.Contains("curiosity") || l.Contains("chrono") || l.Contains("intention") || l.Contains("wager") || l.Contains("leaveoutpost") || l.Contains("drifter")) return "life";
            if (l.Contains("manual") || l.Contains("study") || l.Contains("drill") || l.Contains("skill") || l.Contains("passion") || l.Contains("technique") || l.Contains("calling") || l.Contains("inspiration") || l.Contains("masterpiece") || l.Contains("epithet") || l.Contains("scar")) return "skills";
            if (l.Contains("hunt") || l.Contains("fight") || l.Contains("weapon") || l.Contains("arm") || l.Contains("rescue") || l.Contains("loot") || l.Contains("combat") || l.Contains("creature") || l.Contains("lair") || l.Contains("hazard") || l.Contains("medicine") || l.Contains("draught") || l.Contains("pile") || l.Contains("death")) return "combat";
            if (l.Contains("directive") || l.Contains("expedition") || l.Contains("guild") || l.Contains("party") || l.Contains("anchor") || l.Contains("group")) return "guild";
            if (l.Contains("tavern") || l.Contains("building") || l.Contains("decor") || l.Contains("business") || l.Contains("owner") || l.Contains("serve")) return "places";
            if (l.Contains("bounty") || l.Contains("stall") || l.Contains("provision") || l.Contains("salvage") || l.Contains("scout") || l.Contains("income") || l.Contains("trade") || l.Contains("tool") || l.Contains("harvest") || l.Contains("resource")) return "economy";
            return "cognition";
        }

        private static string ClassifyCommandDomain(string name)
        {
            switch (name)
            {
                case "PostBounty":
                case "CancelBounty":
                case "UpdateStallPrices":
                    return "economy";
                case "Recruit":
                case "Dismiss":
                case "SetWage":
                case "DispatchExpedition":
                case "RecallExpedition":
                case "GiveGear":
                case "FormParty":
                    return "guild";
                case "BuildStation":
                case "HireArtisan":
                case "OrderStation":
                case "SetShifts":
                    return "workshops";
                case "SponsorTechnique":
                    return "skills";
                case "PlaceDecor":
                case "TakeOutDecor":
                    return "places";
                case "CalmCrawler":
                case "AnswerPetition":
                    return "life";
                default:
                    return "persistence";
            }
        }

        private static string ClassifySaveBlockDomain(string name)
        {
            switch (name)
            {
                case "Economy": return "economy";
                case "Guild":
                case "Groups": return "guild";
                case "Workshops": return "workshops";
                case "Businesses":
                case "Decor":
                case "World": return "places";
                case "Crawlers":
                case "Population":
                case "Chronicle": return "life";
                default: return "persistence";
            }
        }

        private static List<AtlasDomain> BuildFallbackDomains()
        {
            return new List<AtlasDomain>
            {
                new AtlasDomain { Id = "cognition", Name = "Cognition & GOAP", Subtitle = "Async planning & motor execution", Accent = "#f59e0b", X = 420, Y = 110, Status = "COMPLETED", Complexity = "Very Complex" },
                new AtlasDomain { Id = "life", Name = "Mind & Life", Subtitle = "Motives, mood, rhythm & aspirations", Accent = "#38bdf8", X = 140, Y = 110, Status = "ACTIVE", Complexity = "Very Complex" },
                new AtlasDomain { Id = "social", Name = "Social & Bonds", Subtitle = "Affinity, talk, gifts & romance", Accent = "#f472b6", X = 140, Y = 310, Status = "COMPLETED", Complexity = "Possibly Complex" },
                new AtlasDomain { Id = "economy", Name = "Economy & Trade", Subtitle = "Ledger, stall, bounties & caravan", Accent = "#34d399", X = 700, Y = 110, Status = "COMPLETED", Complexity = "Possibly Complex" },
                new AtlasDomain { Id = "workshops", Name = "Workshops & Crafting", Subtitle = "Stations, shifts, recipes & repair", Accent = "#fb923c", X = 700, Y = 310, Status = "COMPLETED", Complexity = "Possibly Complex" },
                new AtlasDomain { Id = "guild", Name = "Guild & Expeditions", Subtitle = "Roster, parties, directives & barracks", Accent = "#a78bfa", X = 420, Y = 310, Status = "COMPLETED", Complexity = "Possibly Complex" },
                new AtlasDomain { Id = "combat", Name = "Combat & Creatures", Subtitle = "Lairs, melee/ranged, bosses & loot", Accent = "#f87171", X = 420, Y = 510, Status = "COMPLETED", Complexity = "Very Complex" },
                new AtlasDomain { Id = "skills", Name = "Skills & Legend", Subtitle = "Passions, techniques, callings & masterworks", Accent = "#facc15", X = 140, Y = 510, Status = "COMPLETED", Complexity = "Very Complex" },
                new AtlasDomain { Id = "places", Name = "Places & World", Subtitle = "Buildings, businesses, beauty & floor layout", Accent = "#2dd4bf", X = 700, Y = 510, Status = "COMPLETED", Complexity = "Possibly Complex" },
                new AtlasDomain { Id = "persistence", Name = "Persistence & Contracts", Subtitle = "Fixed ticks, commands, RNG & saves", Accent = "#94a3b8", X = 420, Y = 690, Status = "COMPLETED", Complexity = "Possibly Complex" }
            };
        }
    }
}
