import { el, clear, statusBadge, complexityBadge } from "./dom.js";

const DOMAIN_COLORS = {
  life: "#38bdf8",
  cognition: "#f59e0b",
  economy: "#34d399",
  social: "#f472b6",
  guild: "#a78bfa",
  workshops: "#fb923c",
  skills: "#facc15",
  combat: "#f87171",
  places: "#2dd4bf",
  persistence: "#94a3b8"
};

export function renderRoadmapLens(container, store) {
  const { data, filters, selection } = store.state;
  clear(container);

  const wrap = el("div", { class: "roadmap-layout" });

  // 1. Hard Architectural Budgets
  const budgetPanel = el("section", { class: "panel-card" },
    el("div", { class: "panel-head" },
      el("h2", null, "Hard Architectural Budgets & Capacities"),
      el("span", { class: "badge" }, `Save Format v${data.saveFormat.currentVersion} · ${data.saveFormat.blocks.length} blocks`)
    )
  );
  const bGrid = el("div", { class: "budget-cards-grid" });
  for (const b of data.budgets) {
    const pct = Math.min(100, Math.round((b.used / Math.max(1, b.max)) * 100));
    bGrid.appendChild(el("button", {
      class: `budget-card sev-${b.severity}`,
      type: "button",
      onClick: () => store.select({ type: "budget", id: b.id, item: b })
    },
      el("div", { class: "budget-card-head" },
        el("span", { class: "budget-card-name" }, b.name),
        el("span", { class: "budget-val" }, `${b.used}/${b.max} ${b.unit}`)
      ),
      el("div", { class: "progress-track" },
        el("div", { class: "progress-fill", style: { width: `${pct}%` } })
      ),
      el("div", { class: "goap-card-meta" }, `${pct}% used · ${b.max - b.used} ${b.unit} free`)
    ));
  }
  budgetPanel.appendChild(bGrid);
  wrap.appendChild(budgetPanel);

  // 2. Unmanaged Struct Byte-Layout Maps (CrawlerLife 512B, CrawlerTraits 256B, AffinityRecord 12B)
  const layoutPanel = el("section", { class: "panel-card" },
    el("div", { class: "panel-head" },
      el("h2", null, "Unmanaged Record Byte Maps (Save-Pinned Memory)"),
      el("span", { class: "goap-card-meta" }, "Click any region for byte offset & epic owner")
    )
  );
  const mapsWrap = el("div", { class: "byte-map-wrap" });
  for (const s of data.structLayouts) {
    const block = el("div", { class: "byte-struct-block" },
      el("div", { class: "budget-card-head", style: { marginBottom: "6px" } },
        el("span", { class: "budget-card-name" }, s.name),
        el("span", { class: "badge" }, `${s.usedBytes}B used · ${s.spareBytes}B spare`)
      )
    );
    const bar = el("div", { class: "byte-bar" });
    const legendRow = el("div", { class: "byte-legend" });

    for (const r of s.regions) {
      const pct = (r.bytes / s.totalBytes) * 100;
      const bg = r.isSpare ? null : (DOMAIN_COLORS[r.domain] || "#94a3b8");
      const cleanName = r.name.replace(/\s*\(\d+B\)\s*$/i, "");
      const segLabel = pct >= 14 ? `${cleanName} · ${r.bytes}B` : pct >= 7 ? `${r.bytes}B` : "";

      bar.appendChild(el("button", {
        class: `byte-seg${r.isSpare ? " is-spare" : ""}`,
        type: "button",
        style: { width: `${pct}%`, background: bg || undefined },
        title: `${cleanName} — offset ${r.offset}..${r.offset + r.bytes - 1} (${r.bytes}B) · ${r.epic}`,
        onClick: () => store.select({ type: "byteRegion", id: `${s.id}:${r.offset}`, item: { struct: s, region: r } })
      }, segLabel));

      legendRow.appendChild(el("button", {
        class: "byte-legend-chip",
        type: "button",
        onClick: () => store.select({ type: "byteRegion", id: `${s.id}:${r.offset}`, item: { struct: s, region: r } })
      },
        el("span", { class: `byte-swatch${r.isSpare ? " is-spare" : ""}`, style: { background: bg || undefined } }),
        el("span", null, cleanName),
        el("span", { class: "byte-legend-size" }, `${r.bytes}B`)
      ));
    }
    block.appendChild(bar);
    block.appendChild(legendRow);
    mapsWrap.appendChild(block);
  }
  layoutPanel.appendChild(mapsWrap);
  wrap.appendChild(layoutPanel);

  // 3. 64-Bit WorldState StateFact Occupancy Grid (8x8)
  const factByBit = new Map(data.goap.facts.map(f => [f.bit, f]));
  const bitPanel = el("section", { class: "panel-card" },
    el("div", { class: "panel-head" },
      el("h2", null, "WorldState 64-Bit StateFact Occupancy Grid"),
      el("span", { class: "badge badge-possibly" }, `${data.goap.facts.length}/64 bits · Guard at bit 61`)
    )
  );
  const bitGrid = el("div", { class: "bit-grid" });
  for (let bit = 0; bit < 64; bit++) {
    const fact = factByBit.get(bit);
    if (fact) {
      const accent = DOMAIN_COLORS[fact.domain] || "#94a3b8";
      bitGrid.appendChild(el("button", {
        class: "bit-cell",
        type: "button",
        style: { borderLeft: `3px solid ${accent}` },
        title: `Bit ${bit}: ${fact.name} (${fact.domain})`,
        onClick: () => store.select({ type: "fact", id: fact.name, item: fact })
      },
        el("span", { class: "bit-idx" }, `b${bit}`),
        el("span", { class: "bit-name" }, fact.name)
      ));
    } else if (bit >= 61) {
      bitGrid.appendChild(el("div", { class: "bit-cell is-guard", title: "R1 Guard threshold: widening WorldState required" },
        el("span", { class: "bit-idx" }, `b${bit}`),
        el("span", { class: "bit-name" }, "GUARD")
      ));
    } else {
      bitGrid.appendChild(el("div", { class: "bit-cell is-free", title: `Free StateFact bit ${bit}` },
        el("span", { class: "bit-idx" }, `b${bit}`),
        el("span", { class: "bit-name" }, "free")
      ));
    }
  }
  bitPanel.appendChild(bitGrid);
  wrap.appendChild(bitPanel);

  // 4. §3B Critical Future Work & Open Findings
  const allFindings = [
    ...(data.roadmap.criticalWork || []),
    ...(data.roadmap.openFindings || [])
  ].filter(f =>
    (filters.complexity === "ALL" || f.complexity === filters.complexity) &&
    (filters.domain === "ALL" || (f.domains || []).includes(filters.domain))
  );

  const findingsPanel = el("section", { class: "panel-card" },
    el("div", { class: "panel-head" },
      el("h2", null, "§3B Critical Future Work & Open Findings"),
      el("span", { class: "badge" }, `${allFindings.length} items`)
    )
  );
  const fGrid = el("div", { class: "cards-grid" });
  for (const f of allFindings) {
    const isSel = selection?.type === "finding" && selection.id === f.title;
    fGrid.appendChild(el("button", {
      class: `epic-card${isSel ? " is-selected" : ""}`,
      type: "button",
      onClick: () => store.select({ type: "finding", id: f.title, item: f })
    },
      el("div", { class: "badge-row" },
        el("span", { class: f.kind === "Critical" ? "badge badge-very" : "badge badge-queued" }, f.kind),
        complexityBadge(f.complexity)
      ),
      el("strong", null, f.title),
      el("div", { class: "drawer-prose" }, f.detail),
      el("div", { class: "goap-card-meta" }, `Source: ${f.source}`)
    ));
  }
  findingsPanel.appendChild(fGrid);
  wrap.appendChild(findingsPanel);

  // 5. Roadmap Epics (filtered by Status, Complexity, Domain)
  const epics = (data.roadmap.epics || []).filter(e => {
    if (filters.status !== "ALL" && e.status !== filters.status) return false;
    if (filters.complexity !== "ALL" && e.complexity !== filters.complexity) return false;
    if (filters.domain !== "ALL" && !(e.domains || []).includes(filters.domain)) return false;
    return true;
  });

  const epicPanel = el("section", { class: "panel-card" },
    el("div", { class: "panel-head" },
      el("h2", null, `Roadmap Epics (Reconciled ${data.roadmap.lastReconciled || "live"})`),
      el("span", { class: "badge" }, `${epics.length}/${data.roadmap.epics.length} shown`)
    )
  );
  const eGrid = el("div", { class: "cards-grid" });
  for (const ep of epics) {
    const isSel = selection?.type === "epic" && selection.id === ep.id;
    eGrid.appendChild(el("button", {
      class: `epic-card${isSel ? " is-selected" : ""}`,
      type: "button",
      onClick: () => store.select({ type: "epic", id: ep.id, item: ep })
    },
      el("div", { class: "badge-row" },
        statusBadge(ep.status),
        complexityBadge(ep.complexity),
        el("span", { class: "badge" }, ep.track)
      ),
      el("strong", null, `${ep.id} — ${ep.name}`),
      el("div", { class: "drawer-prose" }, ep.summary)
    ));
  }
  epicPanel.appendChild(eGrid);
  wrap.appendChild(epicPanel);

  // 6. §3A Architecture Remediation Tracker (open items highlighted first)
  const rem = data.roadmap.remediation || [];
  if (rem.length > 0) {
    const remPanel = el("section", { class: "panel-card" },
      el("div", { class: "panel-head" },
        el("h2", null, "§3A Architecture Remediation Tracker"),
        el("span", { class: "badge" }, `${rem.filter(r => r.status === "COMPLETED").length}/${rem.length} resolved`)
      )
    );
    const rGrid = el("div", { class: "cards-grid" });
    const sortedRem = [...rem].sort((a, b) => (a.status === "COMPLETED" ? 1 : 0) - (b.status === "COMPLETED" ? 1 : 0));
    for (const r of sortedRem) {
      rGrid.appendChild(el("button", {
        class: "epic-card",
        type: "button",
        onClick: () => store.select({ type: "remediation", id: r.number, item: r })
      },
        el("div", { class: "badge-row" },
          el("span", { class: "badge" }, `#${r.number}`),
          statusBadge(r.status),
          complexityBadge(r.complexity)
        ),
        el("strong", null, r.recommendation),
        el("div", { class: "drawer-prose" }, r.detail)
      ));
    }
    remPanel.appendChild(rGrid);
    wrap.appendChild(remPanel);
  }

  container.appendChild(wrap);
}
