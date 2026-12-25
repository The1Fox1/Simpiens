using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Simpiens.Simulation.Life;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Guards Epic LIFE-3 L8 drifter archetypes: every enum value has a Latin-1 row in <see cref="DrifterArchetypeTable"/>,
    /// and production code names <see cref="DrifterArchetype"/> literals only in its owning life files.
    /// </summary>
    public class DrifterArchetypeNamesTests
    {
        private static readonly Dictionary<string, string> Allowed = new Dictionary<string, string>
        {
            ["Simpiens.Core/Simulation/Life/DrifterArchetypeTable.cs"] = "the table: drifter archetype rows and helpers",
            ["Simpiens.Core/Simulation/Life/DrifterArchetypeRules.cs"] = "drifter archetype draw, purse clamping, and visit helpers",
        };

        private static readonly string[] Projects = { "Simpiens.Core", "Simpiens.Presentation", "Simpiens.Client", "Simpiens.Hosting" };

        private static readonly Regex ArchetypeName = new Regex(
            @"\bDrifterArchetype\.(" + string.Join("|", Enum.GetNames(typeof(DrifterArchetype))) + @")\b",
            RegexOptions.Compiled);

        [Fact]
        public void DrifterArchetypeTableCoversEveryKind()
        {
            var all = DrifterArchetypeTable.All;
            Assert.Equal(Enum.GetValues(typeof(DrifterArchetype)).Length, all.Count);
            foreach (var row in all)
            {
                Assert.Equal(row.Id.ToString(), row.Name);
                Assert.False(string.IsNullOrWhiteSpace(row.DisplayName));
                Assert.True(row.DrawWeight > 0f, $"{row.Name}: positive draw weight.");
                Assert.True(row.StayFactor >= 0.5f && row.StayFactor <= 2.0f, $"{row.Name}: reasonable stay factor.");
                Assert.True(row.PurseDeltaMin <= row.PurseDeltaMax, $"{row.Name}: valid purse delta range.");
                foreach (char c in row.DisplayName)
                    Assert.True(c <= 'ÿ', $"{row.Name}: Latin-1 display name only ('{c}').");
            }
        }

        [Fact]
        public void DrifterArchetypesAreNamedOnlyWhereAllowed()
        {
            string dotnet = FindDotnetFolder();
            var naming = new Dictionary<string, List<string>>();
            foreach (var project in Projects)
                foreach (var file in Directory.EnumerateFiles(Path.Combine(dotnet, project), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(dotnet, file).Replace('\\', '/');
                    if (relative.Contains("/bin/") || relative.Contains("/obj/")) continue;
                    var names = ArchetypeName.Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Distinct().ToList();
                    if (names.Count > 0) naming[relative] = names;
                }

            var offenders = naming.Keys.Where(f => !Allowed.ContainsKey(f)).OrderBy(f => f).Select(f => $"{f} ({string.Join(", ", naming[f])})").ToList();
            var stale = Allowed.Keys.Where(f => !naming.ContainsKey(f)).OrderBy(f => f).ToList();
            Assert.True(offenders.Count == 0, "Use DrifterArchetypeTable / DrifterArchetypeRules helpers instead of hardcoding literals: " + string.Join("; ", offenders));
            Assert.True(stale.Count == 0, "These files no longer name DrifterArchetype literals; remove them: " + string.Join("; ", stale));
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
