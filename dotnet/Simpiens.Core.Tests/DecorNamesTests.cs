using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Decor kinds are a table (Epic PLACES plan 4, E.1, D2): production code names a decor kind (DecorKind.X, other than
    /// None) only in the table and the layouts that place decor on the map, listed below with their reason. Everything else
    /// asks a piece's row. A file that starts naming kinds fails, and so does an entry whose file no longer names any.
    /// </summary>
    public class DecorNamesTests
    {
        private static readonly Dictionary<string, string> Allowed = new Dictionary<string, string>
        {
            ["Simpiens.Core/Simulation/Places/DecorTable.cs"] = "the table: the kinds' rows",
            ["Simpiens.Core/Session/Layouts/Floor1Layout.cs"] = "a layout: Floor 1's first pieces (E.2)",
            ["Simpiens.Core/Session/Layouts/Floor2Layout.cs"] = "a layout: Floor 2's first pieces (Epic 12, D2.4)",
            ["Simpiens.Core/Simulation/Economy/DecorTuning.cs"] = "the economy's prices by kind (E.5), as the items' terms",
        };

        private static readonly string[] Projects = { "Simpiens.Core", "Simpiens.Presentation", "Simpiens.Client", "Simpiens.Hosting" };

        private static readonly Regex KindName = new Regex(@"\bDecorKind\.(" + string.Join("|", Enum.GetNames(typeof(Simpiens.Simulation.Places.DecorKind)).Where(n => n != "None")) + @")\b",
            RegexOptions.Compiled);

        [Fact]
        public void DecorKindsAreNamedOnlyInTheirTableAndTheLayouts()
        {
            string dotnet = FindDotnetFolder();
            var naming = new Dictionary<string, List<string>>();
            foreach (var project in Projects)
            {
                foreach (var file in Directory.EnumerateFiles(Path.Combine(dotnet, project), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(dotnet, file).Replace('\\', '/');
                    if (relative.Contains("/bin/") || relative.Contains("/obj/")) continue;
                    var names = KindName.Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Distinct().ToList();
                    if (names.Count > 0) naming[relative] = names;
                }
            }
            var offenders = naming.Keys.Where(f => !Allowed.ContainsKey(f)).OrderBy(f => f).Select(f => $"{f} ({string.Join(", ", naming[f])})").ToList();
            var stale = Allowed.Keys.Where(f => !naming.ContainsKey(f)).OrderBy(f => f).ToList();
            Assert.True(offenders.Count == 0, "Ask a piece's row, not its kind, or list the file here with its reason: " + string.Join("; ", offenders));
            Assert.True(stale.Count == 0, "These files no longer name decor kinds; take them off the list: " + string.Join("; ", stale));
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
