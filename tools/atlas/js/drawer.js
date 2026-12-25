import { el, clear, statusBadge, complexityBadge, copyToClipboard } from "./dom.js";
import { computeDomainRipple } from "./state.js";

export function renderDrawer(store) {
  const { data, selection, filters } = store.state;
  const kicker = document.getElementById("drawer-kicker");
  const title = document.getElementById("drawer-title");
  const body = document.getElementById("drawer-body");
  clear(body);

  if (!data || !selection) {
    kicker.textContent = "Details on Demand";
    title.textContent = "Overview Summary";
    body.appendChild(renderOverviewHelp(data, store));
    return;
  }

  switch (selection.type) {
    case "domain":
      renderDomainDetails(selection.item, data, filters, store, kicker, title, body);
      break;
    case "edge":
      renderEdgeDetails(selection.item, data, store, kicker, title, body);
      break;
    case "hook":
      renderHookDetails(selection.item, data, store, kicker, title, body);
      break;
    case "motive":
      renderMotiveDetails(selection.item, store, kicker, title, body);
      break;
    case "goal":
      renderGoalDetails(selection.item, data, store, kicker, title, body);
      break;
    case "fact":
      renderFactDetails(selection.item, data, store, kicker, title, body);
      break;
    case "action":
      renderActionDetails(selection.item, data, store, kicker, title, body);
      break;
    case "table":
      renderTableDetails(selection.item, store, kicker, title, body);
      break;
    case "tableRow":
      renderTableRowDetails(selection.item, store, kicker, title, body);
      break;
    case "contract":
      renderContractDetails(selection.item, kicker, title, body);
      break;
    case "contractEntry":
      renderContractEntryDetails(selection.item, store, kicker, title, body);
      break;
    case "budget":
      renderBudgetDetails(selection.item, store, kicker, title, body);
      break;
    case "byteRegion":
      renderByteRegionDetails(selection.item, kicker, title, body);
      break;
    case "epic":
      renderEpicDetails(selection.item, data, store, kicker, title, body);
      break;
    case "finding":
      renderFindingDetails(selection.item, data, store, kicker, title, body);
      break;
    case "remediation":
      renderRemediationDetails(selection.item, kicker, title, body);
      break;
    default:
      kicker.textContent = selection.type;
      title.textContent = String(selection.id || "");
      break;
  }
}

function renderOverviewHelp(data, store) {
  const m = data?.meta || {};
  return el("div", { class: "drawer-section" },
    el("p", { class: "drawer-prose" },
      "Follow Shneiderman's mantra: scan the 10 core domains and causal loops on the left, filter by status/complexity or ripple depth, and click any domain, edge, GOAP node, table row, or budget bar for full details."
    ),
    el("div", { class: "kv-grid" },
      el("span", { class: "kv-k" }, "GOAP Goals"), el("span", { class: "kv-v" }, String(m.goalCount ?? 0)),
      el("span", { class: "kv-k" }, "GOAP Actions"), el("span", { class: "kv-v" }, String(m.actionCount ?? 0)),
      el("span", { class: "kv-k" }, "StateFacts"), el("span", { class: "kv-v" }, `${m.stateFactUsed ?? 0} / ${m.stateFactMax ?? 64}`),
      el("span", { class: "kv-k" }, "Core Tables"), el("span", { class: "kv-v" }, String(m.tableCount ?? 0)),
      el("span", { class: "kv-k" }, "Player Commands"), el("span", { class: "kv-v" }, String(m.commandCount ?? 0)),
      el("span", { class: "kv-k" }, "Save Format"), el("span", { class: "kv-v" }, `v${m.saveFormatVersion ?? "?"}`)
    ),
    el("h3", { style: { marginTop: "10px" } }, "Watch Items (Near Capacity)"),
    el("div", { class: "link-list" },
      ...(data?.budgets || []).filter(b => b.severity !== "ok").map(b =>
        el("button", {
          class: "link-card is-downstream",
          type: "button",
          onClick: () => { store.setLens("roadmap"); store.select({ type: "budget", id: b.id, item: b }); }
        },
          el("div", { class: "link-card-head" }, el("span", null, b.name), el("span", { class: "badge badge-very" }, `${b.used}/${b.max} ${b.unit}`)),
          el("div", { class: "link-card-sub" }, b.note)
        )
      )
    )
  );
}

function renderDomainDetails(dom, data, filters, store, kicker, title, body) {
  kicker.textContent = "Core Simulation Domain";
  title.textContent = dom.name;

  body.appendChild(el("div", { class: "badge-row" },
    statusBadge(dom.status),
    complexityBadge(dom.complexity),
    ...(dom.epics || []).map(ep => el("span", { class: "badge" }, ep))
  ));

  body.appendChild(el("p", { class: "drawer-prose" }, dom.summary || dom.subtitle));

  // Cross-lens zoom actions
  body.appendChild(el("div", { class: "badge-row" },
    el("button", {
      class: "btn-stone is-primary",
      type: "button",
      onClick: () => { store.updateFilter({ domain: dom.id }); store.setLens("goap"); }
    }, `Zoom GOAP (${dom.metrics.goalCount}g / ${dom.metrics.actionCount}a)`),
    el("button", {
      class: "btn-stone",
      type: "button",
      onClick: () => {
        const firstTable = data.tables.find(t => t.domain === dom.id);
        store.updateFilter({ domain: dom.id, ...(firstTable ? { tableId: firstTable.id } : {}) });
        store.setLens("tables");
      }
    }, `Tables (${dom.metrics.tableCount})`),
    el("button", {
      class: "btn-stone",
      type: "button",
      onClick: () => { store.updateFilter({ domain: dom.id }); store.setLens("roadmap"); }
    }, "Epics & Budgets")
  ));

  // Mechanics list
  if (dom.mechanics?.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, "Key Mechanics"),
      el("ul", { style: { margin: 0, paddingLeft: "18px", color: "var(--text-secondary)", fontSize: "12.5px" } },
        ...dom.mechanics.map(m => el("li", null, m))
      )
    ));
  }

  // Upstream & Downstream causal edges
  const ripple = computeDomainRipple(data.edges, dom.id, filters.rippleDepth, filters.showPlanned);
  const domainsById = new Map(data.domains.map(d => [d.id, d]));

  const inEdges = data.edges.filter(e => e.to === dom.id && (filters.showPlanned || !e.isPlanned));
  const outEdges = data.edges.filter(e => e.from === dom.id && (filters.showPlanned || !e.isPlanned));

  if (inEdges.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, `Upstream Drivers (${inEdges.length} direct · ${ripple.upstream.size} within ${filters.rippleDepth} hops)`),
      el("div", { class: "link-list" },
        ...inEdges.map(e => {
          const src = domainsById.get(e.from);
          return el("button", {
            class: "link-card is-upstream",
            type: "button",
            onClick: () => src && store.select({ type: "domain", id: src.id, item: src })
          },
            el("div", { class: "link-card-head" }, el("span", null, `← ${src?.name || e.from}`), el("span", { class: "badge" }, e.kind)),
            el("div", { class: "link-card-sub" }, e.label)
          );
        })
      )
    ));
  }

  if (outEdges.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, `Downstream Consumers (${outEdges.length} direct · ${ripple.downstream.size} within ${filters.rippleDepth} hops)`),
      el("div", { class: "link-list" },
        ...outEdges.map(e => {
          const dst = domainsById.get(e.to);
          return el("button", {
            class: "link-card is-downstream",
            type: "button",
            onClick: () => dst && store.select({ type: "domain", id: dst.id, item: dst })
          },
            el("div", { class: "link-card-head" }, el("span", null, `→ ${dst?.name || e.to}`), el("span", { class: "badge" }, e.kind)),
            el("div", { class: "link-card-sub" }, e.label)
          );
        })
      )
    ));
  }

  // Key types & directories
  if (dom.keyTypes?.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, "Authoritative Core Types"),
      el("div", { class: "badge-row" }, ...dom.keyTypes.map(t => el("span", { class: "badge" }, t)))
    ));
  }
  if (dom.directories?.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, "Source Paths"),
      ...dom.directories.map(p => sourceBlock(p))
    ));
  }
}

function renderEdgeDetails(edge, data, store, kicker, title, body) {
  kicker.textContent = edge.isPlanned ? "Planned Causal Hook" : `Causal Loop · ${edge.kind}`;
  title.textContent = edge.label;

  const src = data.domains.find(d => d.id === edge.from);
  const dst = data.domains.find(d => d.id === edge.to);

  body.appendChild(el("div", { class: "badge-row" },
    statusBadge(edge.status),
    el("span", { class: "badge" }, edge.kind),
    edge.epic ? el("span", { class: "badge" }, edge.epic) : null
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, edge.detail));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, "Flow Direction"),
    el("div", { class: "link-list" },
      src ? el("button", { class: "link-card is-upstream", type: "button", onClick: () => store.select({ type: "domain", id: src.id, item: src }) },
        el("div", { class: "link-card-head" }, el("span", null, `From: ${src.name}`), el("span", { class: "badge badge-upstream" }, "Source")),
        el("div", { class: "link-card-sub" }, src.subtitle)
      ) : null,
      dst ? el("button", { class: "link-card is-downstream", type: "button", onClick: () => store.select({ type: "domain", id: dst.id, item: dst }) },
        el("div", { class: "link-card-head" }, el("span", null, `To: ${dst.name}`), el("span", { class: "badge badge-downstream" }, "Target")),
        el("div", { class: "link-card-sub" }, dst.subtitle)
      ) : null
    )
  ));
}

function renderHookDetails(hook, data, store, kicker, title, body) {
  kicker.textContent = `Planned Future Work · ${hook.epic}`;
  title.textContent = hook.title;

  body.appendChild(el("div", { class: "badge-row" },
    statusBadge(hook.status),
    complexityBadge(hook.complexity)
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, hook.summary));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, "Architectural & Budget Impact"),
    el("p", { class: "drawer-prose" }, hook.budgetImpact)
  ));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, "Touched Domains"),
    el("div", { class: "link-list" },
      ...(hook.touchesDomains || []).map(domId => {
        const d = data.domains.find(x => x.id === domId);
        if (!d) return null;
        return el("button", {
          class: `link-card ${domId === hook.primaryDomain ? "is-downstream" : "is-upstream"}`,
          type: "button",
          onClick: () => store.select({ type: "domain", id: d.id, item: d })
        },
          el("div", { class: "link-card-head" }, el("span", null, d.name), el("span", { class: "badge" }, domId === hook.primaryDomain ? "Primary" : "Touched")),
          el("div", { class: "link-card-sub" }, d.subtitle)
        );
      })
    )
  ));

  if (hook.source) body.appendChild(sourceBlock(hook.source));
}

function renderMotiveDetails(motive, store, kicker, title, body) {
  kicker.textContent = "MotiveModel Category";
  title.textContent = motive.name;

  body.appendChild(el("p", { class: "drawer-prose" },
    `Every GOAP goal declares a Motive. MotiveModel scales goal urgency by mood, rhythm, routine, wants, and aspirations.`
  ));
  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, `Goals in ${motive.name} (${motive.goals.length})`),
    el("div", { class: "link-list" },
      ...motive.goals.map(g => el("button", {
        class: "link-card is-downstream",
        type: "button",
        onClick: () => store.select({ type: "goal", id: g.name, item: g })
      },
        el("div", { class: "link-card-head" }, el("span", null, g.name), el("span", { class: "badge" }, g.domain)),
        el("div", { class: "link-card-sub" }, `Family: ${g.family}`)
      ))
    )
  ));
}

function renderGoalDetails(goal, data, store, kicker, title, body) {
  kicker.textContent = `GOAP Goal · ${goal.domain}`;
  title.textContent = goal.name;

  body.appendChild(el("div", { class: "badge-row" },
    el("span", { class: "badge badge-active" }, `Motive: ${goal.motive}`),
    el("span", { class: "badge" }, `Family: ${goal.family}`),
    el("span", { class: "badge" }, goal.typeName)
  ));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, "Desired StateFacts"),
    el("div", { class: "link-list" },
      ...goal.desiredFacts.map(df => {
        const fact = data.goap.facts.find(f => f.bit === df.bit);
        return el("button", {
          class: "link-card is-upstream",
          type: "button",
          onClick: () => fact && store.select({ type: "fact", id: fact.name, item: fact })
        },
          el("div", { class: "link-card-head" },
            el("span", null, `${df.value ? "TRUE" : "FALSE"} · ${df.name}`),
            el("span", { class: "badge" }, `bit ${df.bit}`)
          ),
          el("div", { class: "link-card-sub" }, fact?.note || "StateFact bitmask requirement")
        );
      })
    )
  ));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, `Directly Satisfying Actions (${goal.satisfyingActions.length})`),
    el("div", { class: "link-list" },
      ...goal.satisfyingActions.map(aname => {
        const act = data.goap.actions.find(a => a.name === aname);
        return el("button", {
          class: "link-card is-downstream",
          type: "button",
          onClick: () => act && store.select({ type: "action", id: act.name, item: act })
        },
          el("div", { class: "link-card-head" }, el("span", null, aname), act ? el("span", { class: "badge" }, `cost ${act.baseCost}`) : null),
          el("div", { class: "link-card-sub" }, act ? `${act.preconditions.length} preconditions → ${act.effects.length} effects` : "")
        );
      })
    )
  ));

  body.appendChild(sourceBlock(goal.sourcePath));
}

function renderFactDetails(fact, data, store, kicker, title, body) {
  kicker.textContent = `StateFact Bit ${fact.bit} / 63 · ${fact.domain}`;
  title.textContent = fact.name;

  body.appendChild(el("div", { class: "badge-row" },
    el("span", { class: "badge badge-possibly" }, `bit ${fact.bit}`),
    el("span", { class: "badge" }, fact.domain),
    fact.epic ? el("span", { class: "badge" }, fact.epic) : null
  ));
  if (fact.note) body.appendChild(el("p", { class: "drawer-prose" }, fact.note));

  body.appendChild(el("button", {
    class: "btn-stone is-primary",
    type: "button",
    onClick: () => { store.setLens("goap"); store.select({ type: "fact", id: fact.name, item: fact }); }
  }, "Trace in GOAP Flow"));

  if (fact.producedByActions.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, `Produced By Actions (${fact.producedByActions.length})`),
      el("div", { class: "link-list" },
        ...fact.producedByActions.map(an => {
          const a = data.goap.actions.find(x => x.name === an);
          return el("button", { class: "link-card is-upstream", type: "button", onClick: () => a && store.select({ type: "action", id: a.name, item: a }) },
            el("div", { class: "link-card-head" }, el("span", null, an), a ? el("span", { class: "badge" }, `c=${a.baseCost}`) : null)
          );
        })
      )
    ));
  }

  if (fact.requiredByActions.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, `Required By Actions (${fact.requiredByActions.length})`),
      el("div", { class: "link-list" },
        ...fact.requiredByActions.map(an => {
          const a = data.goap.actions.find(x => x.name === an);
          return el("button", { class: "link-card is-downstream", type: "button", onClick: () => a && store.select({ type: "action", id: a.name, item: a }) },
            el("div", { class: "link-card-head" }, el("span", null, an), a ? el("span", { class: "badge" }, `c=${a.baseCost}`) : null)
          );
        })
      )
    ));
  }

  if (fact.desiredByGoals.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, `Desired By Goals (${fact.desiredByGoals.length})`),
      el("div", { class: "link-list" },
        ...fact.desiredByGoals.map(gn => {
          const g = data.goap.goals.find(x => x.name === gn);
          return el("button", { class: "link-card is-downstream", type: "button", onClick: () => g && store.select({ type: "goal", id: g.name, item: g }) },
            el("div", { class: "link-card-head" }, el("span", null, gn), g ? el("span", { class: "badge" }, g.motive) : null)
          );
        })
      )
    ));
  }

  body.appendChild(sourceBlock("dotnet/Simpiens.Core/Cognition/Planning/StateFact.cs"));
}

function renderActionDetails(action, data, store, kicker, title, body) {
  kicker.textContent = `GOAP Action · ${action.domain}`;
  title.textContent = action.name;

  body.appendChild(el("div", { class: "badge-row" },
    el("span", { class: "badge badge-active" }, `BaseCost: ${action.baseCost}`),
    el("span", { class: "badge" }, action.typeName),
    el("span", { class: "badge" }, action.domain)
  ));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, `Preconditions (${action.preconditions.length})`),
    action.preconditions.length === 0
      ? el("p", { class: "drawer-prose" }, "None (always applicable if IsValid passes).")
      : el("div", { class: "link-list" },
          ...action.preconditions.map(p => {
            const f = data.goap.facts.find(x => x.bit === p.bit);
            return el("button", { class: "link-card is-upstream", type: "button", onClick: () => f && store.select({ type: "fact", id: f.name, item: f }) },
              el("div", { class: "link-card-head" }, el("span", null, `${p.value ? "TRUE" : "FALSE"} · ${p.name}`), el("span", { class: "badge" }, `b${p.bit}`))
            );
          })
        )
  ));

  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, `Effects (${action.effects.length})`),
    el("div", { class: "link-list" },
      ...action.effects.map(ef => {
        const f = data.goap.facts.find(x => x.bit === ef.bit);
        return el("button", { class: "link-card is-downstream", type: "button", onClick: () => f && store.select({ type: "fact", id: f.name, item: f }) },
          el("div", { class: "link-card-head" }, el("span", null, `${ef.value ? "SET TRUE" : "SET FALSE"} · ${ef.name}`), el("span", { class: "badge" }, `b${ef.bit}`))
        );
      })
    )
  ));

  body.appendChild(sourceBlock(action.sourcePath));
}

function renderTableDetails(table, store, kicker, title, body) {
  kicker.textContent = `Core Data Table · ${table.domain}`;
  title.textContent = table.name;
  body.appendChild(el("div", { class: "badge-row" },
    el("span", { class: "badge" }, `${table.rowCount} rows`),
    table.capacity ? el("span", { class: "badge badge-possibly" }, `Capacity: ${table.capacity}`) : null
  ));
  body.appendChild(el("div", { class: "drawer-section" },
    el("h3", null, "Columns"),
    el("div", { class: "badge-row" }, ...table.columns.map(c => el("span", { class: "badge" }, c)))
  ));
  body.appendChild(sourceBlock(table.sourcePath));
}

function renderTableRowDetails(payload, store, kicker, title, body) {
  const { table, row } = payload;
  kicker.textContent = `${table.name} Row`;
  title.textContent = row.DisplayName || row.Name || row.Title || row.Words || row[table.columns[0]] || "Row";

  const grid = el("div", { class: "kv-grid" });
  for (const col of table.columns) {
    grid.appendChild(el("span", { class: "kv-k" }, col));
    grid.appendChild(el("span", { class: "kv-v" }, String(row[col] ?? "")));
  }
  body.appendChild(grid);
  body.appendChild(sourceBlock(table.sourcePath));
}

function renderContractDetails(contract, kicker, title, body) {
  kicker.textContent = `Core ${contract.kind} Contract`;
  title.textContent = contract.name;
  body.appendChild(el("div", { class: "badge-row" },
    el("span", { class: "badge" }, `${contract.entries.length} entries`),
    el("span", { class: "badge" }, contract.domain)
  ));
  body.appendChild(sourceBlock(contract.sourcePath));
}

function renderContractEntryDetails(payload, store, kicker, title, body) {
  const { contract, entry } = payload;
  kicker.textContent = `${contract.kind} · ${contract.name}`;
  title.textContent = entry.name;
  body.appendChild(el("div", { class: "kv-grid" },
    el("span", { class: "kv-k" }, "Id / Value"), el("span", { class: "kv-v" }, String(entry.value)),
    el("span", { class: "kv-k" }, "Domain"), el("span", { class: "kv-v" }, entry.domain),
    el("span", { class: "kv-k" }, "Note"), el("span", { class: "kv-v" }, entry.note || "—")
  ));
  body.appendChild(sourceBlock(contract.sourcePath));
}

function renderBudgetDetails(budget, store, kicker, title, body) {
  kicker.textContent = `Architectural Budget · ${budget.severity.toUpperCase()}`;
  title.textContent = budget.name;

  const pct = Math.round((budget.used / Math.max(1, budget.max)) * 100);
  body.appendChild(el("div", { class: "kv-grid" },
    el("span", { class: "kv-k" }, "Used"), el("span", { class: "kv-v" }, `${budget.used} ${budget.unit}`),
    el("span", { class: "kv-k" }, "Ceiling"), el("span", { class: "kv-v" }, `${budget.max} ${budget.unit}`),
    el("span", { class: "kv-k" }, "Remaining"), el("span", { class: "kv-v" }, `${budget.max - budget.used} ${budget.unit} (${100 - pct}% free)`),
    el("span", { class: "kv-k" }, "Warn At"), el("span", { class: "kv-v" }, `${budget.warnAt} ${budget.unit}`),
    el("span", { class: "kv-k" }, "Domain"), el("span", { class: "kv-v" }, budget.domain)
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, budget.note));
  body.appendChild(sourceBlock(budget.sourcePath));
}

function renderByteRegionDetails(payload, kicker, title, body) {
  const { struct, region } = payload;
  kicker.textContent = `${struct.name} · Memory Region`;
  title.textContent = region.Name || region.name;
  body.appendChild(el("div", { class: "kv-grid" },
    el("span", { class: "kv-k" }, "Byte Range"), el("span", { class: "kv-v" }, `${region.offset} .. ${region.offset + region.bytes - 1}`),
    el("span", { class: "kv-k" }, "Size"), el("span", { class: "kv-v" }, `${region.bytes} B of ${struct.totalBytes} B`),
    el("span", { class: "kv-k" }, "Introduced"), el("span", { class: "kv-v" }, region.epic),
    el("span", { class: "kv-k" }, "Domain"), el("span", { class: "kv-v" }, region.domain),
    el("span", { class: "kv-k" }, "Spare?"), el("span", { class: "kv-v" }, region.isSpare ? "Yes (safe additive room)" : "Allocated")
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, region.note));
  body.appendChild(sourceBlock(struct.sourcePath));
}

function renderEpicDetails(epic, data, store, kicker, title, body) {
  kicker.textContent = `${epic.track} Epic`;
  title.textContent = `${epic.id}: ${epic.name}`;

  body.appendChild(el("div", { class: "badge-row" },
    statusBadge(epic.status),
    complexityBadge(epic.complexity)
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, epic.summary));

  if (epic.domains?.length) {
    body.appendChild(el("div", { class: "drawer-section" },
      el("h3", null, "Owning Domains"),
      el("div", { class: "link-list" },
        ...epic.domains.map(id => {
          const d = data.domains.find(x => x.id === id);
          if (!d) return null;
          return el("button", {
            class: "link-card is-upstream",
            type: "button",
            onClick: () => { store.setLens("map"); store.select({ type: "domain", id: d.id, item: d }); }
          },
            el("div", { class: "link-card-head" }, el("span", null, d.name), el("span", { class: "badge" }, d.status)),
            el("div", { class: "link-card-sub" }, d.subtitle)
          );
        })
      )
    ));
  }

  if (epic.docPath) body.appendChild(sourceBlock("docs/" + epic.docPath));
}

function renderFindingDetails(finding, data, store, kicker, title, body) {
  kicker.textContent = `ROADMAP §3B · ${finding.kind}`;
  title.textContent = finding.title;
  body.appendChild(el("div", { class: "badge-row" },
    el("span", { class: finding.kind === "Critical" ? "badge badge-very" : "badge badge-queued" }, finding.kind),
    complexityBadge(finding.complexity)
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, finding.detail));
  body.appendChild(el("div", { class: "kv-grid" },
    el("span", { class: "kv-k" }, "Source"), el("span", { class: "kv-v" }, finding.source),
    el("span", { class: "kv-k" }, "Domains"), el("span", { class: "kv-v" }, (finding.domains || []).join(", "))
  ));
}

function renderRemediationDetails(rem, kicker, title, body) {
  kicker.textContent = `ROADMAP §3A Remediation #${rem.number}`;
  title.textContent = rem.recommendation;
  body.appendChild(el("div", { class: "badge-row" },
    statusBadge(rem.status),
    complexityBadge(rem.complexity)
  ));
  body.appendChild(el("p", { class: "drawer-prose" }, rem.detail));
}

function sourceBlock(path) {
  const copyBtn = el("button", {
    class: "btn-stone",
    type: "button",
    style: { padding: "2px 7px", fontSize: "10.5px" },
    onClick: () => copyToClipboard(path, copyBtn)
  }, "Copy");
  return el("div", { class: "source-pill" }, el("span", null, path), copyBtn);
}
