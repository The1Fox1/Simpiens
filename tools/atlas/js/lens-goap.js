import { el, clear } from "./dom.js";
import { computeGoapRipple } from "./state.js";

export function renderGoapLens(container, store) {
  const { data, selection, filters } = store.state;
  const goap = data.goap;
  clear(container);

  const hasGoapFocus = selection && ["motive", "goal", "fact", "action", "domain"].includes(selection.type);
  const ripple = hasGoapFocus ? computeGoapRipple(goap, selection) : null;

  const domainFilter = filters.domain;
  const motiveFilter = filters.goapMotive;

  const layout = el("div", { class: "goap-layout" });

  // Column 1: Motives
  const colMotives = el("div", { class: "goap-col" },
    el("div", { class: "goap-col-head" },
      el("h3", null, "1. Motives"),
      el("span", { class: "badge" }, String(goap.motives.length))
    )
  );
  for (const m of goap.motives) {
    const mGoals = goap.goals.filter(g => g.motive === m);
    const isSel = selection?.type === "motive" && selection.id === m;
    const isLit = !ripple || ripple.motives.has(m);
    const goalNames = mGoals.map(g => g.name).slice(0, 3).join(", ") + (mGoals.length > 3 ? ` +${mGoals.length - 3}` : "");
    colMotives.appendChild(el("button", {
      class: `goap-card${isSel ? " is-selected" : (!isLit ? " is-dimmed" : (ripple ? " is-upstream" : ""))}`,
      type: "button",
      onClick: () => store.select({ type: "motive", id: m, item: { name: m, goals: mGoals } })
    },
      el("div", { class: "goap-card-title" }, el("span", null, m), el("span", { class: "badge" }, `${mGoals.length}g`)),
      el("div", { class: "goap-card-meta" }, goalNames || "No goals")
    ));
  }
  layout.appendChild(colMotives);

  // Column 2: Goals
  const filteredGoals = goap.goals.filter(g =>
    (domainFilter === "ALL" || g.domain === domainFilter) &&
    (motiveFilter === "ALL" || g.motive === motiveFilter)
  );
  const colGoals = el("div", { class: "goap-col" },
    el("div", { class: "goap-col-head" },
      el("h3", null, "2. GOAP Goals"),
      el("span", { class: "badge" }, `${filteredGoals.length}/${goap.goals.length}`)
    )
  );
  for (const g of filteredGoals) {
    const isSel = selection?.type === "goal" && selection.id === g.name;
    const isLit = !ripple || ripple.goals.has(g.name);
    const stateCls = isSel ? " is-selected" : (!isLit ? " is-dimmed" : (ripple ? " is-downstream" : ""));
    const desiredText = g.desiredFacts.map(f => `${f.value ? "+" : "!"}${f.name}`).join(", ");
    colGoals.appendChild(el("button", {
      class: `goap-card${stateCls}`,
      type: "button",
      onClick: () => store.select({ type: "goal", id: g.name, item: g })
    },
      el("div", { class: "goap-card-title" }, el("span", null, g.name), el("span", { class: "badge" }, g.motive)),
      el("div", { class: "goap-card-meta" }, `${g.domain} · ${g.family}`),
      el("div", { class: "goap-card-meta" }, desiredText || "(dynamic)")
    ));
  }
  layout.appendChild(colGoals);

  // Column 3: StateFacts (52/64)
  const filteredFacts = goap.facts.filter(f => domainFilter === "ALL" || f.domain === domainFilter);
  const colFacts = el("div", { class: "goap-col" },
    el("div", { class: "goap-col-head" },
      el("h3", null, "3. StateFacts (Bitmask)"),
      el("span", { class: "badge badge-possibly" }, `${goap.facts.length}/64`)
    )
  );
  for (const f of filteredFacts) {
    const isSel = selection?.type === "fact" && selection.id === f.name;
    const isLit = !ripple || ripple.facts.has(f.name);
    let cls = "";
    if (isSel) cls = " is-selected";
    else if (!isLit) cls = " is-dimmed";
    else if (ripple?.upstreamFacts.has(f.name)) cls = " is-upstream";
    else if (ripple?.downstreamFacts.has(f.name) || ripple) cls = " is-downstream";

    colFacts.appendChild(el("button", {
      class: `goap-card${cls}`,
      type: "button",
      onClick: () => store.select({ type: "fact", id: f.name, item: f })
    },
      el("div", { class: "goap-card-title" },
        el("span", null, f.name),
        el("span", { class: "badge" }, `b${f.bit}`)
      ),
      el("div", { class: "goap-card-meta" },
        `goals:${f.desiredByGoals.length} · req:${f.requiredByActions.length} · prod:${f.producedByActions.length}`
      )
    ));
  }
  layout.appendChild(colFacts);

  // Column 4: Actions
  const filteredActions = goap.actions.filter(a => domainFilter === "ALL" || a.domain === domainFilter);
  const colActions = el("div", { class: "goap-col" },
    el("div", { class: "goap-col-head" },
      el("h3", null, "4. GOAP Actions"),
      el("span", { class: "badge" }, `${filteredActions.length}/${goap.actions.length}`)
    )
  );
  for (const a of filteredActions) {
    const isSel = selection?.type === "action" && selection.id === a.name;
    const isLit = !ripple || ripple.actions.has(a.name);
    const stateCls = isSel ? " is-selected" : (!isLit ? " is-dimmed" : (ripple ? " is-upstream" : ""));
    const preStr = a.preconditions.map(p => `${p.value ? "" : "!"}${p.name}`).join(", ");
    const effStr = a.effects.map(e => `${e.value ? "+" : "-"}${e.name}`).join(", ");
    colActions.appendChild(el("button", {
      class: `goap-card${stateCls}`,
      type: "button",
      onClick: () => store.select({ type: "action", id: a.name, item: a })
    },
      el("div", { class: "goap-card-title" },
        el("span", null, a.name),
        el("span", { class: "badge" }, `c=${a.baseCost}`)
      ),
      el("div", { class: "goap-card-meta" }, preStr ? `IF: ${preStr}` : "IF: (none)"),
      el("div", { class: "goap-card-meta" }, effStr ? `DO: ${effStr}` : "DO: (none)")
    ));
  }
  layout.appendChild(colActions);

  container.appendChild(layout);
}
