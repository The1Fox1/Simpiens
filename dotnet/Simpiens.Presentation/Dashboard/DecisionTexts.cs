using System;
using System.Collections.Generic;
using Simpiens.Cognition;
using Simpiens.Cognition.Contracts;
using static System.FormattableString;

namespace Simpiens.Presentation.Dashboard
{
    /// <summary>
    /// Translates <see cref="AgentState.LastDecision"/> and <see cref="AgentState.LastRankedDecision"/> into
    /// player-facing prose for the Mind tab ("WHY THIS GOAL") and the Map Inspector (Epic UI-6, UI6-2; §3A #10b).
    /// Reads simulation state; writes nothing.
    /// </summary>
    public static class DecisionTexts
    {
        public readonly struct DecisionRow
        {
            public readonly string Text;
            public readonly bool IsTop;

            public DecisionRow(string text, bool isTop)
            {
                Text = text ?? string.Empty;
                IsTop = isTop;
            }
        }

        private static bool IsGoapSource(string source) => source is "GOAP new plan" or "GOAP step" or "GOAP fallback" or "GoapCognitiveEvaluator";

        private static bool IsFallbackIdleSource(string source) => source is "Tier-3 fallback" or "Tier-3 idle";

        private static string ShortGoalName(Simpiens.Cognition.Planning.GoapGoal goal)
        {
            if (goal == null) return null;
            string name = goal.GetType().Name;
            return name.EndsWith("Goal", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name;
        }

        private static bool TryMatchGoalScore(in DecisionSummary ranked, string activeShort, out float score, out float weight)
        {
            score = 0f;
            weight = 1f;
            if (ranked.IsEmpty || string.IsNullOrEmpty(ranked.Goal1)) return false;
            if (string.IsNullOrEmpty(activeShort) || string.Equals(ranked.Goal1, activeShort, StringComparison.Ordinal))
            {
                score = ranked.Priority1;
                weight = ranked.Weight1;
                return true;
            }
            if (!string.IsNullOrEmpty(ranked.Goal2) && string.Equals(ranked.Goal2, activeShort, StringComparison.Ordinal))
            {
                score = ranked.Priority2;
                return true;
            }
            if (!string.IsNullOrEmpty(ranked.Goal3) && string.Equals(ranked.Goal3, activeShort, StringComparison.Ordinal))
            {
                score = ranked.Priority3;
                return true;
            }
            return false;
        }

        public static string HeadlineOf(AgentState agent)
        {
            if (agent == null) return string.Empty;
            var live = agent.LastDecision;
            var ranked = !live.IsEmpty && !string.IsNullOrEmpty(live.Goal1) ? live : agent.LastRankedDecision;

            if (!live.IsEmpty)
            {
                if (IsGoapSource(live.Source))
                {
                    string goalWord = agent.ActiveGoal != null
                        ? PlanText.Goal(agent.ActiveGoal)
                        : !string.IsNullOrEmpty(ranked.Goal1) ? PlanText.GoalName(ranked.Goal1) : "Free time";
                    string sourceWord = PlanText.DecisionSource(live.Source);
                    string activeShort = ShortGoalName(agent.ActiveGoal);
                    if (TryMatchGoalScore(in ranked, activeShort, out float score, out float weight))
                    {
                        return Math.Abs(weight - 1f) >= 0.05f
                            ? Invariant($"Why: {goalWord} ({sourceWord}, score {score:0.#}, x{weight:0.##})")
                            : Invariant($"Why: {goalWord} ({sourceWord}, score {score:0.#})");
                    }
                    return $"Why: {goalWord} ({sourceWord})";
                }
                return $"Why: {PlanText.DecisionSource(live.Source)}";
            }

            return agent.ActiveGoal != null ? $"Why: {PlanText.Goal(agent.ActiveGoal)}" : string.Empty;
        }

        public static void Build(AgentState agent, List<DecisionRow> rows, out string headline)
        {
            rows.Clear();
            headline = HeadlineOf(agent);
            if (agent == null) return;

            var live = agent.LastDecision;
            var ranked = !live.IsEmpty && !string.IsNullOrEmpty(live.Goal1) ? live : agent.LastRankedDecision;

            bool isOverride = !live.IsEmpty && !IsGoapSource(live.Source);
            if (isOverride)
            {
                string prefix = IsFallbackIdleSource(live.Source) ? "Current state" : "Active override";
                rows.Add(new DecisionRow($"{prefix}: {PlanText.DecisionSource(live.Source)}", isTop: true));
            }

            if (ranked.IsEmpty || string.IsNullOrEmpty(ranked.Goal1)) return;

            bool stale = isOverride && ranked.Tick < live.Tick;
            string staleTag = stale ? "Last ranked · " : string.Empty;
            string first = Math.Abs(ranked.Weight1 - 1f) >= 0.05f && ranked.Base1 > 0f
                ? Invariant($"{staleTag}#1 {PlanText.GoalName(ranked.Goal1)} — {ranked.Priority1:0.#} (base {ranked.Base1:0.#} x{ranked.Weight1:0.##})")
                : Invariant($"{staleTag}#1 {PlanText.GoalName(ranked.Goal1)} — {ranked.Priority1:0.#}");
            rows.Add(new DecisionRow(first, isTop: !isOverride));

            if (!string.IsNullOrEmpty(ranked.Goal2))
            {
                rows.Add(new DecisionRow(Invariant($"#2 {PlanText.GoalName(ranked.Goal2)} — {ranked.Priority2:0.#}"), isTop: false));
            }
            if (!string.IsNullOrEmpty(ranked.Goal3))
            {
                rows.Add(new DecisionRow(Invariant($"#3 {PlanText.GoalName(ranked.Goal3)} — {ranked.Priority3:0.#}"), isTop: false));
            }
        }
    }
}
