using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Simpiens.Hosting.Atlas
{
    /// <summary>
    /// Parses <c>docs/ROADMAP.md</c> and <c>docs/epics/*.md</c> into structured epic, remediation,
    /// and open-finding records for the Simulation Atlas. Never throws on missing optional prose.
    /// </summary>
    public static class RoadmapParser
    {
        private static readonly Regex BoldRegex = new Regex(@"\*\*([^*]+)\*\*", RegexOptions.Compiled);
        private static readonly Regex LinkRegex = new Regex(@"\[([^\]]+)\]\(([^)]+)\)", RegexOptions.Compiled);
        private static readonly Regex StrikeRegex = new Regex(@"~~([^~]+)~~", RegexOptions.Compiled);
        private static readonly Regex ReconciledRegex = new Regex(@"Last reconciled:\s*([0-9]{4}-[0-9]{2}-[0-9]{2})", RegexOptions.Compiled);
        private static readonly Regex ComplexityRegex = new Regex(@"\b(Very Complex|Possibly Complex|Basic)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex StatusVocabRegex = new Regex(@"\b(MECHANISM COMPLETE|COMPLETED|ACTIVE|PAUSED|QUEUED)\b", RegexOptions.Compiled);

        public static RoadmapData Parse(string repoRoot, Dictionary<string, List<string>> epicDomainHints = null)
        {
            var data = new RoadmapData();
            if (string.IsNullOrWhiteSpace(repoRoot)) return data;

            string roadmapPath = Path.Combine(repoRoot, "docs", "ROADMAP.md");
            if (!File.Exists(roadmapPath)) return data;

            string[] lines = File.ReadAllLines(roadmapPath);
            string currentSection = string.Empty;
            string currentTrack = string.Empty;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];

                if (data.LastReconciled == null)
                {
                    var recMatch = ReconciledRegex.Match(line);
                    if (recMatch.Success) data.LastReconciled = recMatch.Groups[1].Value;
                }

                if (line.StartsWith("## ", StringComparison.Ordinal))
                {
                    currentSection = line.Substring(3).Trim();
                    if (currentSection.StartsWith("Track A", StringComparison.OrdinalIgnoreCase)) currentTrack = "Track A";
                    else if (currentSection.StartsWith("Track B", StringComparison.OrdinalIgnoreCase)) currentTrack = "Track B";
                    else if (currentSection.StartsWith("Track C", StringComparison.OrdinalIgnoreCase)) currentTrack = "Track C";
                    else if (currentSection.StartsWith("Independent", StringComparison.OrdinalIgnoreCase)) currentTrack = "Independent";
                    else currentTrack = string.Empty;
                    continue;
                }

                if (line.StartsWith("### ", StringComparison.Ordinal))
                {
                    string sub = line.Substring(4).Trim();
                    if (currentSection.StartsWith("3B", StringComparison.OrdinalIgnoreCase))
                    {
                        currentSection = "3B:" + sub;
                    }
                    else if (currentTrack == "Independent" && sub.StartsWith("Epic ", StringComparison.OrdinalIgnoreCase))
                    {
                        var independent = ParseHeadingEpic(repoRoot, sub, currentTrack, epicDomainHints);
                        if (independent != null && (independent.Id == "Epic MAP" || independent.Id == "Epic CORE"))
                        {
                            data.Epics.Add(independent);
                        }
                    }
                    continue;
                }

                if (currentSection.StartsWith("3B:Ideas", StringComparison.OrdinalIgnoreCase) && line.StartsWith("- ", StringComparison.Ordinal))
                {
                    string clean = StripMarkdown(line.Substring(2));
                    int colonIdx = clean.IndexOf(':');
                    string title = colonIdx > 0 ? clean.Substring(0, colonIdx).Trim() : Truncate(clean, 64);
                    string detail = colonIdx > 0 ? clean.Substring(colonIdx + 1).Trim() : clean;
                    data.OpenFindings.Add(new FindingInfo
                    {
                        Kind = "Idea",
                        Title = title,
                        Detail = Truncate(detail, 320),
                        Source = "ROADMAP.md §3B Ideas",
                        Complexity = ExtractComplexity(clean) is string c && c.Length > 0 ? c : "Possibly Complex",
                        Domains = InferFindingDomains(clean)
                    });
                    continue;
                }

                if (!line.StartsWith("|", StringComparison.Ordinal)) continue;
                var cells = SplitTableRow(line);
                if (cells.Count < 4) continue;
                if (IsSeparatorRow(cells) || IsHeaderRow(cells)) continue;

                if (currentSection.StartsWith("3A.", StringComparison.OrdinalIgnoreCase))
                {
                    string rawStatus = StripMarkdown(cells[2]);
                    string rawDetail = StripMarkdown(cells[3]);
                    data.Remediation.Add(new RemediationInfo
                    {
                        Number = StripMarkdown(cells[0]),
                        Recommendation = StripMarkdown(cells[1]),
                        Status = rawStatus.Contains("Done", StringComparison.OrdinalIgnoreCase) ? "COMPLETED" : "QUEUED",
                        Complexity = ExtractComplexity(rawDetail),
                        Detail = Truncate(rawDetail, 320)
                    });
                }
                else if (currentSection.StartsWith("3B:Critical", StringComparison.OrdinalIgnoreCase))
                {
                    string title = StripMarkdown(cells[0]);
                    string detail = StripMarkdown(cells[1]);
                    string source = StripMarkdown(cells[2]);
                    string complexity = ExtractComplexity(cells[3]);
                    data.CriticalWork.Add(new FindingInfo
                    {
                        Kind = "Critical",
                        Title = title,
                        Detail = Truncate(detail, 360),
                        Source = source,
                        Complexity = complexity,
                        Domains = InferFindingDomains(title + " " + detail)
                    });
                }
                else if (currentSection.StartsWith("3B:Open findings", StringComparison.OrdinalIgnoreCase))
                {
                    string title = StripMarkdown(cells[0]);
                    string detail = StripMarkdown(cells[1]);
                    string source = StripMarkdown(cells[2]);
                    string complexity = ExtractComplexity(cells[3]);
                    data.OpenFindings.Add(new FindingInfo
                    {
                        Kind = "Finding",
                        Title = title,
                        Detail = Truncate(detail, 320),
                        Source = source,
                        Complexity = complexity,
                        Domains = InferFindingDomains(title + " " + detail)
                    });
                }
                else if (!string.IsNullOrEmpty(currentTrack))
                {
                    string id = StripMarkdown(cells[0]);
                    if (!id.StartsWith("Epic", StringComparison.OrdinalIgnoreCase)) continue;

                    string docPath = ExtractFirstDocLink(cells[1]);
                    string name = StripMarkdown(cells[1]);
                    string rawStatus = StripMarkdown(cells[2]);
                    string deliverables = StripMarkdown(cells[3]);

                    string status = ExtractStatus(rawStatus);
                    string complexity = ExtractComplexity(deliverables);
                    if (string.IsNullOrEmpty(complexity)) complexity = ExtractComplexity(rawStatus);

                    var epic = new EpicInfo
                    {
                        Id = id,
                        Name = Truncate(name, 96),
                        Track = currentTrack,
                        Status = status,
                        Complexity = string.IsNullOrEmpty(complexity) ? "Unspecified" : complexity,
                        Summary = Truncate(deliverables, 280),
                        DocPath = docPath,
                        Domains = ResolveEpicDomains(id, name + " " + deliverables, epicDomainHints)
                    };

                    EnrichFromEpicDoc(repoRoot, epic);
                    data.Epics.Add(epic);
                }
            }

            return data;
        }

        private static EpicInfo ParseHeadingEpic(string repoRoot, string heading, string track, Dictionary<string, List<string>> hints)
        {
            int colon = heading.IndexOf(':');
            if (colon <= 0) return null;
            string id = StripMarkdown(heading.Substring(0, colon));
            string rest = heading.Substring(colon + 1).Trim();
            string docPath = ExtractFirstDocLink(rest);
            string name = StripMarkdown(rest);
            string status = ExtractStatus(name);
            var epic = new EpicInfo
            {
                Id = id,
                Name = Truncate(name, 96),
                Track = track,
                Status = status == "UNKNOWN" ? "COMPLETED" : status,
                Complexity = "Possibly Complex",
                Summary = name,
                DocPath = docPath,
                Domains = ResolveEpicDomains(id, name, hints)
            };
            EnrichFromEpicDoc(repoRoot, epic);
            return epic;
        }

        private static void EnrichFromEpicDoc(string repoRoot, EpicInfo epic)
        {
            if (string.IsNullOrEmpty(epic.DocPath)) return;
            string full = Path.Combine(repoRoot, "docs", epic.DocPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) return;

            try
            {
                using var reader = new StreamReader(full);
                for (int lineNo = 0; lineNo < 35 && !reader.EndOfStream; lineNo++)
                {
                    string line = reader.ReadLine() ?? string.Empty;
                    if (line.IndexOf("Status", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string found = ExtractStatus(line);
                        if (!string.IsNullOrEmpty(found) && found != "UNKNOWN")
                        {
                            // Keep ROADMAP.md as authoritative if it already had a valid status
                            if (epic.Status == "UNKNOWN") epic.Status = found;
                        }
                    }
                    if (epic.Complexity == "Unspecified" && line.IndexOf("Complexity", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string c = ExtractComplexity(line);
                        if (!string.IsNullOrEmpty(c)) epic.Complexity = c;
                    }
                }
            }
            catch (IOException)
            {
                // Ignore transient file read errors on optional epic docs
            }
        }

        private static List<string> SplitTableRow(string line)
        {
            var result = new List<string>();
            string trimmed = line.Trim();
            if (trimmed.StartsWith("|", StringComparison.Ordinal)) trimmed = trimmed.Substring(1);
            if (trimmed.EndsWith("|", StringComparison.Ordinal)) trimmed = trimmed.Substring(0, trimmed.Length - 1);

            string[] parts = trimmed.Split('|');
            for (int i = 0; i < parts.Length; i++) result.Add(parts[i].Trim());
            return result;
        }

        private static bool IsSeparatorRow(List<string> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                string c = cells[i].Replace(":", string.Empty).Replace("-", string.Empty).Trim();
                if (c.Length > 0) return false;
            }
            return true;
        }

        private static bool IsHeaderRow(List<string> cells)
        {
            string first = StripMarkdown(cells[0]);
            return first.Equals("Epic", StringComparison.OrdinalIgnoreCase)
                || first.Equals("Review #", StringComparison.OrdinalIgnoreCase)
                || first.Equals("Item", StringComparison.OrdinalIgnoreCase)
                || first.Equals("Finding", StringComparison.OrdinalIgnoreCase);
        }

        private static string ExtractFirstDocLink(string cell)
        {
            var m = LinkRegex.Match(cell);
            if (!m.Success) return null;
            string href = m.Groups[2].Value.Trim();
            return href.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? href : null;
        }

        private static string ExtractStatus(string text)
        {
            var m = StatusVocabRegex.Match(text);
            return m.Success ? m.Groups[1].Value : "UNKNOWN";
        }

        private static string ExtractComplexity(string text)
        {
            var m = ComplexityRegex.Match(text);
            if (!m.Success) return string.Empty;
            string val = m.Groups[1].Value;
            if (val.Equals("very complex", StringComparison.OrdinalIgnoreCase)) return "Very Complex";
            if (val.Equals("possibly complex", StringComparison.OrdinalIgnoreCase)) return "Possibly Complex";
            return "Basic";
        }

        private static string StripMarkdown(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            string s = LinkRegex.Replace(input, "$1");
            s = BoldRegex.Replace(s, "$1");
            s = StrikeRegex.Replace(s, "$1");
            s = s.Replace("`", string.Empty);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, max - 1).TrimEnd() + "…";
        }

        private static List<string> ResolveEpicDomains(string epicId, string text, Dictionary<string, List<string>> hints)
        {
            if (hints != null && hints.TryGetValue(epicId, out var hinted) && hinted != null && hinted.Count > 0)
            {
                return new List<string>(hinted);
            }
            return InferFindingDomains(epicId + " " + text);
        }

        private static List<string> InferFindingDomains(string text)
        {
            var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string lower = text.ToLowerInvariant();
            if (lower.Contains("goap") || lower.Contains("cognition") || lower.Contains("pathfind") || lower.Contains("locomotion") || lower.Contains("jitter")) domains.Add("cognition");
            if (lower.Contains("mind") || lower.Contains("mood") || lower.Contains("thought") || lower.Contains("aspiration") || lower.Contains("rhythm") || lower.Contains("life")) domains.Add("life");
            if (lower.Contains("social") || lower.Contains("affinity") || lower.Contains("bond") || lower.Contains("gift") || lower.Contains("talk") || lower.Contains("gossip")) domains.Add("social");
            if (lower.Contains("economy") || lower.Contains("bounty") || lower.Contains("stall") || lower.Contains("price") || lower.Contains("debt") || lower.Contains("caravan") || lower.Contains("soak")) domains.Add("economy");
            if (lower.Contains("workshop") || lower.Contains("forge") || lower.Contains("craft") || lower.Contains("station") || lower.Contains("recipe")) domains.Add("workshops");
            if (lower.Contains("guild") || lower.Contains("expedition") || lower.Contains("group") || lower.Contains("directive") || lower.Contains("party")) domains.Add("guild");
            if (lower.Contains("combat") || lower.Contains("creature") || lower.Contains("lair") || lower.Contains("boss") || lower.Contains("gatekeeper") || lower.Contains("hunt")) domains.Add("combat");
            if (lower.Contains("skill") || lower.Contains("technique") || lower.Contains("calling") || lower.Contains("masterwork") || lower.Contains("legend") || lower.Contains("passion")) domains.Add("skills");
            if (lower.Contains("place") || lower.Contains("building") || lower.Contains("tavern") || lower.Contains("decor") || lower.Contains("furniture") || lower.Contains("map") || lower.Contains("floor") || lower.Contains("business")) domains.Add("places");
            if (lower.Contains("save") || lower.Contains("persistence") || lower.Contains("memorypack") || lower.Contains("command") || lower.Contains("deterministic")) domains.Add("persistence");

            if (domains.Count == 0) domains.Add("cognition");
            return new List<string>(domains);
        }
    }
}
