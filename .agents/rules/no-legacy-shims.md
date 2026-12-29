# No legacy shims or compatibility facades (binding)

During refactors, shims, wrapper facades, forwarding aliases, dual code paths, and other legacy-specific compatibility layers are **not** tolerated without both a very good reason **and** explicit producer approval. The producer set this rule on 2026-12-28.

## The rule
1. **Refactor cleanly in place.** When replacing or reshaping an API, type, data format, or call site, migrate all callers, tests, and data to the new design and delete the superseded path in the same change.
2. **Do not keep compatibility paths.** Do not leave behind or introduce shims, pass-through facades, obsolete overloads, forwarding aliases, fallback branches, or dual code paths purely to keep legacy callers or old behaviour compiling.
3. **Both conditions are required for any exception:**
   - **Strong technical reason:** a concrete, defensible justification (for example, an external contract or phased migration that genuinely cannot be updated atomically); **and**
   - **Explicit producer approval:** direct sign-off from the producer **before** writing the shim. Silence or "by exception" defaults do **not** grant permission.
4. **Document approved exceptions.** Any approved shim or compatibility path must carry a short comment naming the producer's approval, why it exists, and the specific milestone or condition for removing it.
5. **Scope note.** This rule targets refactor-time compatibility debt; it does not forbid deliberate, documented player-facing backward compatibility (such as save-file migration loaders when explicitly planned and approved).
