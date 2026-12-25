/**
 * Central state store, global search index, and 1-hop / 2-hop dependency ripple analyzer.
 */

export const EDGE_COLORS = {
  "Motive/Mood": "#38bdf8",
  "Thought/Mood": "#38bdf8",
  "GOAP Fact": "#f59e0b",
  "Gold/Ledger": "#34d399",
  "Affinity": "#f472b6",
  "Loot/Craft": "#fb923c",
  "Skill/Legend": "#facc15",
  "Command": "#94a3b8",
  "Planned Hook": "#38bdf8"
};

export function createStore() {
  const listeners = new Set();
  const isMobileInit = typeof window !== "undefined" && window.innerWidth <= 820;
  const state = {
    data: null,
    lens: "map",
    selection: null, // { type, id, item } — starts null for true "Overview first"
    ui: {
      filtersOpenMobile: false,
      drawerOpenMobile: false,
      mapMode: isMobileInit ? "cards" : "graph"
    },
    filters: {
      status: "ALL",
      complexity: "ALL",
      edgeKind: "ALL",
      domain: "ALL",
      showPlanned: true,
      rippleDepth: 2,
      goapMotive: "ALL",
      tableId: "items",
      tableQuery: "",
      tableSortCol: null,
      tableSortAsc: true,
      roadmapTrack: "ALL"
    },
    index: null
  };

  function subscribe(fn) {
    listeners.add(fn);
    return () => listeners.delete(fn);
  }

  function emit() {
    for (const fn of listeners) fn(state);
  }

  function setData(data) {
    state.data = data;
    state.index = buildIndex(data);
    emit();
  }

  function setLens(lens) {
    state.lens = lens;
    state.ui.drawerOpenMobile = false;
    emit();
  }

  function select(selection) {
    state.selection = selection;
    if (!selection) state.ui.drawerOpenMobile = false;
    emit();
  }

  function updateUi(patch) {
    Object.assign(state.ui, patch);
    emit();
  }

  function updateFilter(patch) {
    Object.assign(state.filters, patch);
    emit();
  }

  return { state, subscribe, setData, setLens, select, updateUi, updateFilter };
}

function buildIndex(data) {
  const domainsById = new Map();
  for (const d of data.domains || []) domainsById.set(d.id, d);

  const goalsByName = new Map();
  for (const g of data.goap?.goals || []) goalsByName.set(g.name, g);

  const actionsByName = new Map();
  for (const a of data.goap?.actions || []) actionsByName.set(a.name, a);

  const factsByName = new Map();
  const factsByBit = new Map();
  for (const f of data.goap?.facts || []) {
    factsByName.set(f.name, f);
    factsByBit.set(f.bit, f);
  }

  const tablesById = new Map();
  for (const t of data.tables || []) tablesById.set(t.id, t);

  const contractsById = new Map();
  for (const c of data.contracts || []) contractsById.set(c.id, c);

  // Build search corpus across all core entities
  const searchEntries = [];
  for (const d of data.domains || []) {
    searchEntries.push({
      label: d.name,
      sub: `Domain · ${d.status} · ${d.subtitle}`,
      kind: "Domain",
      lens: "map",
      selection: { type: "domain", id: d.id, item: d },
      haystack: `${d.id} ${d.name} ${d.subtitle} ${d.summary} ${(d.keyTypes || []).join(" ")} ${(d.mechanics || []).join(" ")}`.toLowerCase()
    });
  }
  for (const h of data.plannedHooks || []) {
    searchEntries.push({
      label: h.title,
      sub: `Planned Hook · ${h.epic} · ${h.complexity}`,
      kind: "Planned",
      lens: "map",
      selection: { type: "hook", id: h.id, item: h },
      haystack: `${h.title} ${h.epic} ${h.summary} ${h.budgetImpact}`.toLowerCase()
    });
  }
  for (const g of data.goap?.goals || []) {
    searchEntries.push({
      label: g.name,
      sub: `GOAP Goal · Motive: ${g.motive} · Domain: ${g.domain}`,
      kind: "Goal",
      lens: "goap",
      selection: { type: "goal", id: g.name, item: g },
      haystack: `${g.name} ${g.typeName} ${g.motive} ${g.family} ${g.domain}`.toLowerCase()
    });
  }
  for (const f of data.goap?.facts || []) {
    searchEntries.push({
      label: f.name,
      sub: `StateFact bit ${f.bit}/63 · Domain: ${f.domain}`,
      kind: "Fact",
      lens: "goap",
      selection: { type: "fact", id: f.name, item: f },
      haystack: `${f.name} bit ${f.bit} ${f.note} ${f.domain} ${f.epic}`.toLowerCase()
    });
  }
  for (const a of data.goap?.actions || []) {
    searchEntries.push({
      label: a.name,
      sub: `GOAP Action · Cost ${a.baseCost} · Domain: ${a.domain}`,
      kind: "Action",
      lens: "goap",
      selection: { type: "action", id: a.name, item: a },
      haystack: `${a.name} ${a.typeName} ${a.domain}`.toLowerCase()
    });
  }
  for (const t of data.tables || []) {
    searchEntries.push({
      label: t.name,
      sub: `Table · ${t.rowCount} rows · Domain: ${t.domain}`,
      kind: "Table",
      lens: "tables",
      tableId: t.id,
      selection: { type: "table", id: t.id, item: t },
      haystack: `${t.name} ${t.id} ${t.domain} ${t.sourcePath}`.toLowerCase()
    });
  }
  for (const c of data.contracts || []) {
    for (const e of c.entries || []) {
      searchEntries.push({
        label: e.name,
        sub: `${c.kind} (${c.name}) #${e.value}`,
        kind: c.kind,
        lens: "tables",
        tableId: "contract:" + c.id,
        selection: { type: "contractEntry", id: `${c.id}:${e.name}`, item: { contract: c, entry: e } },
        haystack: `${e.name} ${e.note} ${c.name} ${e.domain}`.toLowerCase()
      });
    }
  }
  for (const ep of data.roadmap?.epics || []) {
    searchEntries.push({
      label: `${ep.id}: ${ep.name}`,
      sub: `${ep.track} · ${ep.status} · ${ep.complexity}`,
      kind: "Epic",
      lens: "roadmap",
      selection: { type: "epic", id: ep.id, item: ep },
      haystack: `${ep.id} ${ep.name} ${ep.summary} ${ep.status} ${ep.complexity}`.toLowerCase()
    });
  }
  for (const b of data.budgets || []) {
    searchEntries.push({
      label: b.name,
      sub: `Budget · ${b.used}/${b.max} ${b.unit} (${b.severity})`,
      kind: "Budget",
      lens: "roadmap",
      selection: { type: "budget", id: b.id, item: b },
      haystack: `${b.name} ${b.note} ${b.domain}`.toLowerCase()
    });
  }

  return { domainsById, goalsByName, actionsByName, factsByName, factsByBit, tablesById, contractsById, searchEntries };
}

/**
 * Computes 1-hop and 2-hop upstream (drivers) and downstream (consumers) for a domain on the causal graph.
 */
export function computeDomainRipple(edges, domainId, maxDepth = 2, includePlanned = true) {
  const activeEdges = includePlanned ? edges : edges.filter(e => !e.isPlanned);
  const upstream = new Map(); // id -> hop (1 or 2)
  const downstream = new Map(); // id -> hop (1 or 2)
  const litEdgeIds = new Set();

  // Upstream BFS (following edges where to === cur)
  let frontier = [domainId];
  for (let hop = 1; hop <= maxDepth; hop++) {
    const next = [];
    for (const cur of frontier) {
      for (const e of activeEdges) {
        if (e.to === cur && e.from !== domainId) {
          litEdgeIds.add(e.id);
          if (!upstream.has(e.from)) {
            upstream.set(e.from, hop);
            next.push(e.from);
          }
        }
      }
    }
    frontier = next;
  }

  // Downstream BFS (following edges where from === cur)
  frontier = [domainId];
  for (let hop = 1; hop <= maxDepth; hop++) {
    const next = [];
    for (const cur of frontier) {
      for (const e of activeEdges) {
        if (e.from === cur && e.to !== domainId) {
          litEdgeIds.add(e.id);
          if (!downstream.has(e.to)) {
            downstream.set(e.to, hop);
            next.push(e.to);
          }
        }
      }
    }
    frontier = next;
  }

  return { upstream, downstream, litEdgeIds };
}

/**
 * Computes GOAP ripple: connected motives, goals, facts, and actions for any GOAP selection.
 */
export function computeGoapRipple(goap, selection) {
  const motives = new Set();
  const goals = new Set();
  const facts = new Set();
  const actions = new Set();
  const upstreamFacts = new Set();
  const downstreamFacts = new Set();

  if (!selection) return { motives, goals, facts, actions, upstreamFacts, downstreamFacts };

  const goalsByName = new Map(goap.goals.map(g => [g.name, g]));
  const actionsByName = new Map(goap.actions.map(a => [a.name, a]));
  const factsByName = new Map(goap.facts.map(f => [f.name, f]));

  if (selection.type === "motive") {
    motives.add(selection.id);
    for (const g of goap.goals) {
      if (g.motive === selection.id) {
        goals.add(g.name);
        for (const df of g.desiredFacts) facts.add(df.name);
        for (const sa of g.satisfyingActions) actions.add(sa);
      }
    }
  } else if (selection.type === "goal") {
    const g = goalsByName.get(selection.id);
    if (g) {
      goals.add(g.name);
      motives.add(g.motive);
      // Trace backwards up to 2 hops of actions that satisfy preconditions
      const neededFacts = new Set();
      for (const df of g.desiredFacts) {
        facts.add(df.name);
        neededFacts.add(df.name);
      }
      for (let hop = 0; hop < 2; hop++) {
        const nextFacts = new Set();
        for (const fname of neededFacts) {
          const f = factsByName.get(fname);
          if (!f) continue;
          for (const aname of f.producedByActions) {
            actions.add(aname);
            const act = actionsByName.get(aname);
            if (!act) continue;
            for (const pre of act.preconditions) {
              facts.add(pre.name);
              upstreamFacts.add(pre.name);
              nextFacts.add(pre.name);
            }
          }
        }
        neededFacts.clear();
        for (const nf of nextFacts) neededFacts.add(nf);
      }
    }
  } else if (selection.type === "fact") {
    const f = factsByName.get(selection.id);
    if (f) {
      facts.add(f.name);
      for (const gn of f.desiredByGoals) {
        goals.add(gn);
        const g = goalsByName.get(gn);
        if (g) motives.add(g.motive);
      }
      for (const an of f.requiredByActions) actions.add(an);
      for (const an of f.producedByActions) actions.add(an);
    }
  } else if (selection.type === "action") {
    const a = actionsByName.get(selection.id);
    if (a) {
      actions.add(a.name);
      for (const pre of a.preconditions) {
        facts.add(pre.name);
        upstreamFacts.add(pre.name);
        const f = factsByName.get(pre.name);
        if (f) for (const prod of f.producedByActions) actions.add(prod);
      }
      for (const eff of a.effects) {
        facts.add(eff.name);
        downstreamFacts.add(eff.name);
        const f = factsByName.get(eff.name);
        if (f) {
          for (const gn of f.desiredByGoals) {
            goals.add(gn);
            const g = goalsByName.get(gn);
            if (g) motives.add(g.motive);
          }
          for (const req of f.requiredByActions) actions.add(req);
        }
      }
    }
  } else if (selection.type === "domain") {
    const domId = selection.id;
    for (const g of goap.goals) if (g.domain === domId) { goals.add(g.name); motives.add(g.motive); }
    for (const f of goap.facts) if (f.domain === domId) facts.add(f.name);
    for (const a of goap.actions) if (a.domain === domId) actions.add(a.name);
  }

  return { motives, goals, facts, actions, upstreamFacts, downstreamFacts };
}
