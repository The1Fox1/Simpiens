using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Simpiens.Cognition.Social;
using Simpiens.Simulation.Social;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Guards Epic LIFE-2 A2 for relationship stages: <see cref="BondStageTable"/> covers every non-None stage with
    /// Latin-1 labels, and production code names <see cref="BondStage"/> literals only in the owning social files.
    /// </summary>
    public class BondStageNamesTests
    {
        private static readonly Dictionary<string, string> Allowed = new Dictionary<string, string>
        {
            ["Simpiens.Core/Simulation/Social/BondStageTable.cs"] = "the table: bond stage rows and helpers",
            ["Simpiens.Core/Simulation/Social/BondRules.cs"] = "relationship stage evaluation and partner-loss transitions",
        };

        private static readonly string[] Projects = { "Simpiens.Core", "Simpiens.Presentation", "Simpiens.Client", "Simpiens.Hosting" };

        private static readonly Regex StageName = new Regex(
            @"\bBondStage\.(" + string.Join("|", Enum.GetNames(typeof(BondStage)).Where(n => n != "None")) + @")\b",
            RegexOptions.Compiled);

        [Fact]
        public void BondStageTableCoversEveryStage()
        {
            var all = BondStageTable.All;
            Assert.Equal(Enum.GetValues(typeof(BondStage)).Length - 1, all.Count);
            byte last = 0;
            foreach (var row in all)
            {
                Assert.True((byte)row.Id > last && (byte)row.Id < BondStageTable.Capacity, $"{row.Name}: ids rise under Capacity.");
                last = (byte)row.Id;
                Assert.Equal(row.Id.ToString(), row.Name);
                Assert.False(string.IsNullOrWhiteSpace(row.Label));
                foreach (char c in row.Label)
                    Assert.True(c <= 'ÿ', $"{row.Name}: Latin-1 label only ('{c}').");
            }
            Assert.Null(BondStageTable.Get(BondStage.None));
            Assert.Equal(string.Empty, BondStageTable.LabelOf(BondStage.None));
        }

        [Fact]
        public void BondStagesAreNamedOnlyWhereAllowed()
        {
            string dotnet = FindDotnetFolder();
            var naming = new Dictionary<string, List<string>>();
            foreach (var project in Projects)
                foreach (var file in Directory.EnumerateFiles(Path.Combine(dotnet, project), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(dotnet, file).Replace('\\', '/');
                    if (relative.Contains("/bin/") || relative.Contains("/obj/")) continue;
                    var names = StageName.Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Distinct().ToList();
                    if (names.Count > 0) naming[relative] = names;
                }

            var offenders = naming.Keys.Where(f => !Allowed.ContainsKey(f)).OrderBy(f => f).Select(f => $"{f} ({string.Join(", ", naming[f])})").ToList();
            var stale = Allowed.Keys.Where(f => !naming.ContainsKey(f)).OrderBy(f => f).ToList();
            Assert.True(offenders.Count == 0, "Use BondStageTable helpers instead of hardcoding BondStage literals: " + string.Join("; ", offenders));
            Assert.True(stale.Count == 0, "These files no longer name BondStage literals; remove them: " + string.Join("; ", stale));
        }

        private static string FindDotnetFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Simpiens.slnx"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }
    }
}
