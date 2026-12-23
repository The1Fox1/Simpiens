using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Simpiens.Simulation.Social;
using Xunit;

namespace Simpiens.Core.Tests
{
    /// <summary>
    /// Guards Epic LIFE-2 A2: production code names a <see cref="ConversationTopic"/> value (other than None)
    /// only in the table and the listed social/narrative/presentation files.
    /// </summary>
    public class ConversationNamesTests
    {
        private static readonly Dictionary<string, string> Allowed = new Dictionary<string, string>
        {
            ["Simpiens.Core/Simulation/Social/ConversationTable.cs"] = "the table: the conversation topics' rows",
            ["Simpiens.Core/Simulation/Social/ConversationRules.cs"] = "topic eligibility, bounded MapShare, third-party rumours and topic thoughts",
        };

        private static readonly string[] Projects = { "Simpiens.Core", "Simpiens.Presentation", "Simpiens.Client", "Simpiens.Hosting" };

        private static readonly Regex TopicName = new Regex(
            @"\bConversationTopic\.(" + string.Join("|", Enum.GetNames(typeof(ConversationTopic)).Where(n => n != "None")) + @")\b",
            RegexOptions.Compiled);

        [Fact]
        public void ConversationTopicsAreNamedOnlyWhereAllowed()
        {
            string dotnet = FindDotnetFolder();
            var naming = new Dictionary<string, List<string>>();
            foreach (var project in Projects)
                foreach (var file in Directory.EnumerateFiles(Path.Combine(dotnet, project), "*.cs", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(dotnet, file).Replace('\\', '/');
                    if (relative.Contains("/bin/") || relative.Contains("/obj/")) continue;
                    var names = TopicName.Matches(File.ReadAllText(file)).Select(m => m.Groups[1].Value).Distinct().ToList();
                    if (names.Count > 0) naming[relative] = names;
                }

            var offenders = naming.Keys.Where(f => !Allowed.ContainsKey(f)).OrderBy(f => f).Select(f => $"{f} ({string.Join(", ", naming[f])})").ToList();
            var stale = Allowed.Keys.Where(f => !naming.ContainsKey(f)).OrderBy(f => f).ToList();
            Assert.True(offenders.Count == 0, "Read ConversationTable instead of hardcoding topics: " + string.Join("; ", offenders));
            Assert.True(stale.Count == 0, "These files no longer name conversation topics; remove them: " + string.Join("; ", stale));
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
