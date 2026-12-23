using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Simulation;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Items;
using Simpiens.Simulation.Life;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// A crawler's mind, as the dossier's Mind tab shows it (Epic LIFE-1, L1.5, D10): its mood and band, the need terms and
    /// the live thoughts that make it, each with its value (and a thought with the time it has left), the largest first; and
    /// the reason its mood reads as it does. Reads the crawler; writes nothing.
    /// </summary>
    public sealed class MindModel
    {
        /// <summary>One line of the mind: its words, its value to mood, and for a thought the time it has left.</summary>
        public readonly struct Line
        {
            public Line(string words, float value, string left, bool startsWithName = false, bool isWant = false)
            {
                Words = words;
                Value = value;
                Left = left;
                StartsWithName = startsWithName;
                IsWant = isWant;
            }

            /// <summary>Whether it is a want the crawler holds (Epic LIFE-1 plan 2, W.4), not a term or a thought: it has no value.</summary>
            public bool IsWant { get; }

            /// <summary>Whether its words open with a crawler's name ("Ama died"), which keeps its capital inside a line.</summary>
            public bool StartsWithName { get; }

            public string Words { get; }
            public float Value { get; }

            /// <summary>"2 days left"; empty for a need term.</summary>
            public string Left { get; }

            /// <summary>"Rescued by Bram +10 · 2 days left".</summary>
            public string Text => IsWant ? "Wants: " + Words + " · " + Left
                : Left.Length > 0 ? Words + " " + LifeTexts.Value(Value) + " · " + Left : Words + " " + LifeTexts.Value(Value);
        }

        private readonly List<Line> _lines = new List<Line>(24);
        private readonly List<DecisionTexts.DecisionRow> _decisions = new List<DecisionTexts.DecisionRow>(4);
        private readonly List<string> _keepsakes = new List<string>(CrawlerLife.KeepsakeCapacity);

        public bool HasCrawler { get; private set; }

        /// <summary>The mood, -100 to 100.</summary>
        public int Mood { get; private set; }

        public MoodBand Band { get; private set; }

        /// <summary>"Good (+12)".</summary>
        public string MoodText { get; private set; } = string.Empty;

        /// <summary>What weighs most in the mood's direction: "Rescued by Bram", "Ama died", "Hungry"; empty when nothing does.</summary>
        public string Reason { get; private set; } = string.Empty;

        /// <summary>The reason as it reads inside a line: "rescued by Bram", "Ama died", "hungry".</summary>
        public string ReasonInLine { get; private set; } = string.Empty;

        /// <summary>The Mind tab's first line: "Low (-15): Bram died", or the mood alone when nothing weighs.</summary>
        public string Headline { get; private set; } = string.Empty;

        /// <summary>Personal tastes (Epic LIFE-2, L5.6): "Likes: Crafted · Dislikes: Sweet"; empty when none.</summary>
        public string TasteLine { get; private set; } = string.Empty;

        /// <summary>Held keepsakes (Epic LIFE-2, L5.6): each as "Carved Charm from Mara".</summary>
        public IReadOnlyList<string> Keepsakes => _keepsakes;

        /// <summary>One-line summary of keepsakes: "Keepsakes: Carved Charm from Mara"; empty when none.</summary>
        public string KeepsakeLine { get; private set; } = string.Empty;

        /// <summary>Resident aspiration progress (Epic LIFE-3, L7.4): "Aspiration: Master a craft (4/6)" or "(Fulfilled)"; empty when none.</summary>
        public string AspirationLine { get; private set; } = string.Empty;

        /// <summary>True when the resident holds an open petition awaiting the patron's answer (Epic LIFE-3, L7.4).</summary>
        public bool HasOpenPetition { get; private set; }

        /// <summary>Short petition header for the compact button row: "Petition: Guild oath"; empty when none.</summary>
        public string PetitionTitle { get; private set; } = string.Empty;

        /// <summary>Full petition description: "Petition: Guild oath — asked to join the guild"; empty when none.</summary>
        public string PetitionLine { get; private set; } = string.Empty;

        /// <summary>True when the player may answer an open petition in the dossier.</summary>
        public bool CanAnswerPetition => HasOpenPetition;

        private AspirationKind _cachedAspKind;
        private AspirationStage _cachedAspStage;
        private uint _cachedAspProgress;
        private string _cachedAspLine = string.Empty;
        private PetitionKind _cachedPetKind;
        private PetitionState _cachedPetState;
        private string _cachedPetTitle = string.Empty;
        private string _cachedPetLine = string.Empty;

        /// <summary>The need terms, then the thoughts, each by size, the largest first.</summary>
        public IReadOnlyList<Line> Lines => _lines;

        /// <summary>One-line summary of the crawler's current decision (Epic UI-6, UI6-2; §3A #10b).</summary>
        public string DecisionHeadline { get; private set; } = string.Empty;

        /// <summary>Ranked goals / active override from <see cref="AgentState.LastDecision"/> and <see cref="AgentState.LastRankedDecision"/>.</summary>
        public IReadOnlyList<DecisionTexts.DecisionRow> Decisions => _decisions;

        /// <summary>Reads <paramref name="agent"/>'s mind at <paramref name="tick"/>, naming the crawlers its thoughts name by <paramref name="nameOf"/>.</summary>
        public void Refresh(AgentState agent, long tick, Func<EntityId, string> nameOf)
        {
            _lines.Clear();
            _decisions.Clear();
            _keepsakes.Clear();
            HasCrawler = agent != null;
            Mood = 0;
            Band = MoodBand.None;
            MoodText = Reason = ReasonInLine = Headline = TasteLine = KeepsakeLine = AspirationLine = PetitionTitle = PetitionLine = DecisionHeadline = string.Empty;
            HasOpenPetition = false;
            if (agent == null) return;

            var life = agent.Life;
            Mood = MoodRules.Of(agent.Needs, agent.Health, agent.IsDowned, life, tick);
            Band = MoodRules.BandOf(Mood);
            MoodText = LifeTexts.BandWord(Band) + " (" + LifeTexts.Value(Mood) + ")";

            UpdateAspirationAndPetition(in life);

            TasteLine = FormatTastes(life.TasteLike, life.TasteDislike);
            for (int i = 0; i < CrawlerLife.KeepsakeCapacity; i++)
            {
                var ks = life.KeepsakeAt(i);
                if (ks.IsEmpty) continue;
                var item = ks.ItemType;
                string itemName = ItemCatalog.Get(item)?.DisplayName ?? ItemCatalog.NameOf(item);
                string giver = ks.From != default ? nameOf?.Invoke(ks.From) : null;
                _keepsakes.Add(string.IsNullOrEmpty(giver) ? itemName : itemName + " from " + giver);
            }
            if (_keepsakes.Count > 0)
                KeepsakeLine = "Keepsakes: " + string.Join(", ", _keepsakes);

            Span<MoodTerm> terms = stackalloc MoodTerm[MoodRules.TermCapacity];
            int n = MoodRules.TermsOf(agent.Needs, agent.Health, agent.IsDowned, life.Fun, terms);
            int needLines = 0;
            for (int i = 0; i < n; i++)
            {
                _lines.Add(new Line(LifeTexts.Term(terms[i]), MoodRules.Term(terms[i]).Value, string.Empty));
                needLines++;
            }
            int firstThought = _lines.Count;
            for (int i = 0; i < CrawlerLife.ThoughtCapacity; i++)
            {
                var slot = life.ThoughtAt(i);
                if (!ThoughtRules.IsLive(slot, tick)) continue;
                var row = ThoughtTable.Get((Thought)slot.Thought);
                var subject = life.SubjectAt(slot.Subject);
                bool named = row != null && row.Words.StartsWith("{0}", StringComparison.Ordinal) && subject != default && !string.IsNullOrEmpty(nameOf?.Invoke(subject));
                _lines.Add(new Line(LifeTexts.Thought(slot, life, nameOf), ThoughtRules.Worth(slot, tick), LifeTexts.Left(ThoughtRules.EndsAt(slot) - tick), named));
            }
            _lines.Sort(0, needLines, BySize.Instance);
            _lines.Sort(firstThought, _lines.Count - firstThought, BySize.Instance);
            // Its wants, after its thoughts (Epic LIFE-1 plan 2, W.4): "Wants: a tavern supper · 9 h left"
            for (int i = 0; i < CrawlerLife.WantCapacity; i++)
            {
                var want = life.WantAt(i);
                var row = WantTable.Get((Want)want.Want);
                if (row == null || tick >= want.ExpiresAt) continue;
                string words = row.Words;
                if (words.Contains("{0}"))
                {
                    string name = want.Friend != default ? nameOf?.Invoke(want.Friend) : null;
                    words = words.Replace("{0}", string.IsNullOrEmpty(name) ? "someone" : name);
                }
                words = char.ToLowerInvariant(words[0]) + words.Substring(1);
                _lines.Add(new Line(words, 0f, LifeTexts.Left(want.ExpiresAt - tick), isWant: true));
            }
            int reason = ReasonIndex(_lines, Band);
            Reason = reason < 0 ? string.Empty : WithoutStacks(_lines[reason].Words);
            ReasonInLine = Reason.Length == 0 ? string.Empty
                : _lines[reason].StartsWithName ? Reason : char.ToLowerInvariant(Reason[0]) + Reason.Substring(1);
            Headline = Reason.Length > 0 ? MoodText + ": " + Reason : MoodText;
            DecisionTexts.Build(agent, _decisions, out var decisionHeadline);
            DecisionHeadline = decisionHeadline;
        }

        private void UpdateAspirationAndPetition(in CrawlerLife life)
        {
            var aspKind = life.AspirationKind;
            var aspStage = life.AspirationStage;
            uint aspProgress = life.AspirationProgress;
            if (aspKind != _cachedAspKind || aspStage != _cachedAspStage || aspProgress != _cachedAspProgress)
            {
                _cachedAspKind = aspKind;
                _cachedAspStage = aspStage;
                _cachedAspProgress = aspProgress;
                if (aspKind == AspirationKind.None || aspStage == AspirationStage.None)
                {
                    _cachedAspLine = string.Empty;
                }
                else
                {
                    string name = AspirationTable.DisplayNameOf(aspKind);
                    if (aspStage == AspirationStage.Fulfilled)
                        _cachedAspLine = "Aspiration: " + name + " (Fulfilled)";
                    else
                        _cachedAspLine = "Aspiration: " + name + " (" + aspProgress + "/" + AspirationTable.TargetOf(aspKind) + ")";
                }
            }
            AspirationLine = _cachedAspLine;

            var petKind = life.PetitionKind;
            var petState = life.PetitionState;
            if (petKind != _cachedPetKind || petState != _cachedPetState)
            {
                _cachedPetKind = petKind;
                _cachedPetState = petState;
                if (petKind == PetitionKind.None || petState != PetitionState.Open)
                {
                    _cachedPetTitle = string.Empty;
                    _cachedPetLine = string.Empty;
                }
                else
                {
                    string title = PetitionTable.TitleOf(petKind);
                    string verb = PetitionTable.VerbOf(petKind);
                    _cachedPetTitle = "Petition: " + title;
                    _cachedPetLine = verb.Length > 0 ? "Petition: " + title + " — " + verb : _cachedPetTitle;
                }
            }
            HasOpenPetition = petKind != PetitionKind.None && petState == PetitionState.Open;
            PetitionTitle = _cachedPetTitle;
            PetitionLine = _cachedPetLine;
        }

        private static string FormatTastes(TasteTag like, TasteTag dislike)
        {
            string l = TasteTable.DisplayNameOf(like);
            string d = TasteTable.DisplayNameOf(dislike);
            if (l.Length > 0 && d.Length > 0) return "Likes: " + l + " · Dislikes: " + d;
            if (l.Length > 0) return "Likes: " + l;
            if (d.Length > 0) return "Dislikes: " + d;
            return string.Empty;
        }

        private static string WithoutStacks(string words)
        {
            int stacks = words.IndexOf(" ×", StringComparison.Ordinal);
            return stacks >= 0 ? words.Substring(0, stacks) : words;
        }

        /// <summary>
        /// The line that weighs most in the mood's direction: the most negative for a low or breaking mood, the most positive for
        /// a good or happy one, the largest either way for a steady one. "Comfortable" is never a reason on its own.
        /// </summary>
        public static string ReasonOf(IReadOnlyList<Line> lines, MoodBand band)
        {
            int best = ReasonIndex(lines, band);
            return best < 0 ? string.Empty : WithoutStacks(lines[best].Words);
        }

        private static int ReasonIndex(IReadOnlyList<Line> lines, MoodBand band)
        {
            int best = -1;
            float bestScore = 0f;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Words == LifeTexts.Term(MoodTerm.Comfortable)) continue;
                float score = band <= MoodBand.Low && band != MoodBand.None ? -line.Value
                    : band >= MoodBand.Good ? line.Value
                    : Math.Abs(line.Value);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private sealed class BySize : IComparer<Line>
        {
            public static readonly BySize Instance = new BySize();
            public int Compare(Line a, Line b)
            {
                int bySize = Math.Abs(b.Value).CompareTo(Math.Abs(a.Value));
                return bySize != 0 ? bySize : string.CompareOrdinal(a.Words, b.Words); // ties by their words, so the order never depends on the slots
            }
        }
    }
}
