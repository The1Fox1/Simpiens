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
    /// Guards Epic LIFE-3 A2 for aspirations and petitions: tables cover every non-None value with Latin-1 labels,
    /// and production code names enum literals only in their owning life/command files.
    /// </summary>
    public class AspirationNamesTests
    {
        private static readonly Dictionary<string, string> AllowedAspiration = new Dictionary<string, string>
        {
            ["Simpiens.Core/Simulation/Life/AspirationTable.cs"] = "the table: aspiration rows and helpers",
            ["Simpiens.Core/Simulation/Life/AspirationRules.cs"] = "aspiration draw, progression, and fulfilment rules",
        };

        private static readonly Dictionary<string, string> AllowedPetition = new Dictionary<string, string>
        {
            ["Simpiens.Core/Simulation/Life/AspirationTable.cs"] = "aspiration rows naming their preferred petition kind",
            ["Simpiens.Core/Simulation/Life/PetitionTable.cs"] = "the table: petition rows and helpers",
            ["Simpiens.Core/Simulation/Life/AspirationRules.cs"] = "petition raising and AnswerPetition dispatch",
        };

        private static readonly string[] Projects = { "Simpiens.Core", "Simpiens.Presentation", "Simpiens.Client", "Simpiens.Hosting" };

        private static readonly Regex AspirationName = new Regex(
            @"\bAspirationKind\.(" + string.Join("|", Enum.GetNames(typeof(AspirationKind)).Where(n => n != "None")) + @")\b",
            RegexOptions.Compiled);

        private static readonly Regex PetitionName = new Regex(
            @"\bPetitionKind\.(" + string.Join("|", Enum.GetNames(typeof(PetitionKind)).Where(n => n != "None")) + @")\b",
            RegexOptions.Compiled);

        [Fact]
        public void AspirationTableCoversEveryKind()
        {
            var all = AspirationTable.All;
            Assert.Equal(Enum.GetValues(typeof(AspirationKind)).Length - 1, all.Count);
            byte last = 0;
            foreach (var row in all)
            {
                Assert.True((byte)row.Id > last && (byte)row.Id < AspirationTable.Capacity, $"{row.Name}: ids rise under Capacity.");
                last = (byte)row.Id;
                Assert.Equal(row.Id.ToString(), row.Name);
                Assert.False(string.IsNullOrWhiteSpace(row.DisplayName));
                Assert.True(row.TargetValue > 0u, $"{row.Name}: positive target value.");
                Assert.True(row.MotiveWeight >= 1.0f && row.MotiveWeight <= 1.25f, $"{row.Name}: gentle motive bias.");
                foreach (char c in row.DisplayName)
                    Assert.True(c <= 'ÿ', $"{row.Name}: Latin-1 display name only ('{c}').");
            }
            Assert.Null(AspirationTable.Get(AspirationKind.None));
            Assert.Equal(string.Empty, AspirationTable.DisplayNameOf(AspirationKind.None));
        }

        [Fact]
        public void PetitionTableCoversEveryKind()
        {
            var all = PetitionTable.All;
            Assert.Equal(Enum.GetValues(typeof(PetitionKind)).Length - 1, all.Count);
            byte last = 0;
            foreach (var row in all)
            {
                Assert.True((byte)row.Id > last && (byte)row.Id < PetitionTable.Capacity, $"{row.Name}: ids rise under Capacity.");
                last = (byte)row.Id;
                Assert.Equal(row.Id.ToString(), row.Name);
                Assert.False(string.IsNullOrWhiteSpace(row.Title));
                Assert.False(string.IsNullOrWhiteSpace(row.Verb));
                Assert.True(row.ExpiryTicks > 0u && row.CooldownTicks > 0u, $"{row.Name}: positive expiry & cooldown.");
                foreach (char c in row.Title + row.Verb)
                    Assert.True(c <= 'ÿ', $"{row.Name}: Latin-1 text only ('{c}').");
            }
            Assert.Null(PetitionTable.Get(PetitionKind.None));
            Assert.Equal(string.Empty, PetitionTable.TitleOf(PetitionKind.None));
        }

        [Fact]
        public void AspirationAndPetitionKindsAreNamedOnlyWhereAllowed()
        {
            string dotnet = FindDotnetFolder();
            CheckAllowed(dotnet, AspirationName, AllowedAspiration, "AspirationKind", requireAllPresent: true);
            CheckAllowed(dotnet, PetitionName, AllowedPetition, "PetitionKind", requireAllPresent: false);
        }

        private static void CheckAllowed(string dotnet, Regex regex, Dictionary<string, string> allowed, string label, bool requireAllPresent)
        {
            var naming = new Dictionary<string, List<string>>();
            foreach (var project in Projects)
                foreach (var file in Directory.EnumerateFiles(Path.Combine(dotnet, project), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(dotnet, file).Replace('\\', '/');
                    if (relative.Contains("/bin/") || relative.Contains("/obj/")) continue;
                    var names = regex.Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Distinct().ToList();
                    if (names.Count > 0) naming[relative] = names;
                }

            var offenders = naming.Keys.Where(f => !allowed.ContainsKey(f)).OrderBy(f => f).Select(f => $"{f} ({string.Join(", ", naming[f])})").ToList();
            Assert.True(offenders.Count == 0, $"Use {label} table helpers instead of hardcoding literals: " + string.Join("; ", offenders));
            if (requireAllPresent)
            {
                var stale = allowed.Keys.Where(f => !naming.ContainsKey(f)).OrderBy(f => f).ToList();
                Assert.True(stale.Count == 0, $"These files no longer name {label} literals; remove them: " + string.Join("; ", stale));
            }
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
