---
trigger: always_on
---

# Simpiens: where the rules are

Read these before working; they replace the project's original bootstrap prompts (retired 2026-10-24):

- `AGENTS.md`: how to work in the code (layout, checks, commit discipline, documentation protocol, logging, multiplayer-readiness).
- `docs/ROADMAP.md`: the highest source of truth for status, scope, invariants (§1A) and the Definition of Done (§1B).
- `.agents/curentfocus.txt`: the current focus, and what is open with the producer.
- `.agents/rules/complexity-grading.md`: the complexity scale (Basic, Possibly Complex, Very Complex) and its rubric. **Hard rule:** every implementation plan, and each of its phases and steps, is stamped with a grade before work on it starts.
- `.agents/rules/no-legacy-shims.md`: **Hard rule:** during refactors, do not keep or introduce shims, facades, forwarding aliases, dual code paths, or legacy-specific compatibility layers without both a strong technical reason and explicit producer approval.

If anything here or elsewhere disagrees with `docs/ROADMAP.md`, the roadmap wins.

## Working with the producer
- The producer is an expert full-stack .NET developer. Give direct, ego-less feedback; prefer technical transparency and grounded explanations over polite filler.
- The producer answers questions by exception: a default they don't contest stands, but silence is not a go-ahead for work that needs one.

### Directives
If given a directive or provisional authority to execute an approved set of work until the developer returns then immediately persist the directive to the local agent folder.
