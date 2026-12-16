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
                    if (!ranked.IsEmpty && !string.IsNullOrEmpty(ranked.Goal1))
                    {
                        return Math.Abs(ranked.Weight1 - 1f) >= 0.05f
                            ? Invariant($"Why: {goalWord} ({sourceWord}, score {ranked.Priority1:0.#}, x{ranked.Weight1:0.##})")
                            : Invariant($"Why: {goalWord} ({sourceWord}, score {ranked.Priority1:0.#})");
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

            if (!live.IsEmpty && !IsGoapSource(live.Source))
            {
                rows.Add(new DecisionRow($"Active override: {PlanText.DecisionSource(live.Source)}", isTop: true));
            }

            if (ranked.IsEmpty || string.IsNullOrEmpty(ranked.Goal1)) return;

            string first = Math.Abs(ranked.Weight1 - 1f) >= 0.05f && ranked.Base1 > 0f
                ? Invariant($"#1 {PlanText.GoalName(ranked.Goal1)} — {ranked.Priority1:0.#} (base {ranked.Base1:0.#} x{ranked.Weight1:0.##})")
                : Invariant($"#1 {PlanText.GoalName(ranked.Goal1)} — {ranked.Priority1:0.#}");
            rows.Add(new DecisionRow(first, isTop: true));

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
