import { el, svgEl, clear, statusBadge, complexityBadge } from "./dom.js";
import { EDGE_COLORS, computeDomainRipple } from "./state.js";

const CARD_W = 290;
const CARD_H = 148;
const DEFAULT_VIEWBOX = { x: 40, y: 50, w: 1120, h: 860 };

let viewBoxState = { ...DEFAULT_VIEWBOX };

export function renderMapLens(container, store) {
  const { data, selection, filters, ui } = store.state;
  clear(container);

  const wrap = el("div", { class: "map-container" });

  // Non-overlapping slim map sub-bar: Legend + Mode switch (Graph / Cards) + Zoom controls
  const subbar = el("div", { class: "map-subbar" });
  const legend = el("div", { class: "map-legend-inline" },
    el("span", { class: "legend-item" }, el("span", { class: "legend-swatch", style: { background: "#2dd4bf" } }), "Upstream"),
    el("span", { class: "legend-item" }, el("span", { class: "legend-swatch", style: { background: "#f59e0b" } }), "Downstream"),
    el("span", { class: "legend-item" }, el("span", { class: "legend-swatch is-dashed" }), "Planned")
  );
  subbar.appendChild(legend);

  const modeGroup = el("div", { class: "map-toolbar-right" },
    el("div", { class: "seg-toggle", role: "group", "aria-label": "Map presentation mode" },
      el("button", {
        class: `seg-btn${ui.mapMode === "graph" ? " is-active" : ""}`,
        type: "button",
        onClick: () => store.updateUi({ mapMode: "graph" })
      }, "Graph"),
      el("button", {
        class: `seg-btn${ui.mapMode === "cards" ? " is-active" : ""}`,
        type: "button",
        onClick: () => store.updateUi({ mapMode: "cards" })
      }, "Cards")
    )
  );
  subbar.appendChild(modeGroup);
  wrap.appendChild(subbar);

  // Compute active highlight sets
  let activeDomainId = null;
  let ripple = null;
  let activeHook = null;
  let activeEdgeId = null;

  if (selection?.type === "domain") {
    activeDomainId = selection.id;
    ripple = computeDomainRipple(data.edges, activeDomainId, filters.rippleDepth, filters.showPlanned);
  } else if (selection?.type === "hook") {
    activeHook = selection.item;
  } else if (selection?.type === "edge") {
    activeEdgeId = selection.id;
  }

  if (ui.mapMode === "cards") {
    wrap.appendChild(renderDomainCardsView(data, filters, store, activeDomainId, ripple, activeHook, activeEdgeId));
  } else {
    const { viewport, svg } = renderSvgGraph(data, filters, store, activeDomainId, ripple, activeHook, activeEdgeId);
    const controls = el("div", { class: "map-controls" },
      el("button", { class: "btn-stone", type: "button", title: "Zoom in", onClick: () => zoomBy(svg, 0.85) }, "+"),
      el("button", { class: "btn-stone", type: "button", title: "Zoom out", onClick: () => zoomBy(svg, 1.18) }, "−"),
      el("button", { class: "btn-stone", type: "button", title: "Reset view", onClick: () => resetView(svg) }, "Fit")
    );
    modeGroup.appendChild(controls);
    wrap.appendChild(viewport);
  }

  // Planned future hooks bottom rail
  const rail = el("div", { class: "planned-rail" },
    el("span", { class: "planned-rail-label" }, "Future Hooks:")
  );
  for (const hook of data.plannedHooks || []) {
    const isActive = selection?.type === "hook" && selection.id === hook.id;
    rail.appendChild(el("button", {
      class: `hook-chip${isActive ? " is-active" : ""}`,
      type: "button",
      onClick: () => store.select({ type: "hook", id: hook.id, item: hook })
    }, `${hook.epic} · ${truncate(hook.title, 34)}`));
  }
  wrap.appendChild(rail);
  container.appendChild(wrap);
}

function renderDomainCardsView(data, filters, store, activeDomainId, ripple, activeHook, activeEdgeId) {
  const scroller = el("div", { class: "mobile-domain-list" });

  for (const dom of data.domains) {
    const matchesStatus = filters.status === "ALL" || dom.status === filters.status;
    const matchesComplex = filters.complexity === "ALL" || dom.complexity === filters.complexity;
    if (!(matchesStatus && matchesComplex)) continue;

    let relation = null;
    let dimmed = false;
    if (activeDomainId && ripple) {
      if (dom.id === activeDomainId) relation = "selected";
      else if (ripple.upstream.has(dom.id)) relation = `upstream-${ripple.upstream.get(dom.id)}`;
      else if (ripple.downstream.has(dom.id)) relation = `downstream-${ripple.downstream.get(dom.id)}`;
      else dimmed = true;
    } else if (activeHook) {
      const touches = new Set(activeHook.touchesDomains || [activeHook.primaryDomain]);
      if (touches.has(dom.id)) relation = dom.id === activeHook.primaryDomain ? "selected" : "hook";
      else dimmed = true;
    } else if (activeEdgeId) {
      const edge = data.edges.find(e => e.id === activeEdgeId);
      if (edge && (edge.from === dom.id || edge.to === dom.id)) {
        relation = edge.from === dom.id ? "upstream-1" : "downstream-1";
      } else dimmed = true;
    }

    const m = dom.metrics || {};
    const relTag = relation && relation !== "selected"
      ? el("span", { class: `badge ${relation.startsWith("upstream") ? "badge-upstream" : relation === "hook" ? "badge-queued" : "badge-downstream"}` },
          relation === "upstream-1" ? "↑ 1-hop driver" :
          relation === "upstream-2" ? "↑ 2-hop driver" :
          relation === "downstream-1" ? "↓ 1-hop consumer" :
          relation === "downstream-2" ? "↓ 2-hop consumer" : "✦ Hook target")
      : null;

    scroller.appendChild(el("button", {
      class: `domain-mobile-card${relation === "selected" ? " is-selected" : ""}${dimmed ? " is-dimmed" : ""}`,
      type: "button",
      style: { borderLeftColor: dom.accent || "#f59e0b" },
      onClick: () => store.select({ type: "domain", id: dom.id, item: dom })
    },
      el("div", { class: "domain-mobile-head" },
        el("strong", null, dom.name),
        statusBadge(dom.status)
      ),
      el("div", { class: "domain-mobile-sub" }, dom.subtitle),
      el("div", { class: "badge-row" },
        relTag,
        complexityBadge(dom.complexity),
        (m.plannedCount ?? 0) > 0 ? el("span", { class: "badge badge-queued" }, `+${m.plannedCount} planned`) : null
      ),
      el("div", { class: "domain-mobile-metrics" },
        el("span", null, `Goals `, el("strong", null, String(m.goalCount ?? 0))),
        el("span", null, `Actions `, el("strong", null, String(m.actionCount ?? 0))),
        el("span", null, `Facts `, el("strong", null, String(m.factCount ?? 0))),
        el("span", null, `Tables `, el("strong", null, String(m.tableCount ?? 0))),
        el("span", null, `Cmds `, el("strong", null, String(m.commandCount ?? 0)))
      )
    ));
  }

  return scroller;
}

function renderSvgGraph(data, filters, store, activeDomainId, ripple, activeHook, activeEdgeId) {
  const viewport = el("div", { class: "map-viewport" });
  const domainsById = new Map(data.domains.map(d => [d.id, d]));

  const svg = svgEl("svg", {
    class: "map-svg",
    viewBox: `${viewBoxState.x} ${viewBoxState.y} ${viewBoxState.w} ${viewBoxState.h}`,
    preserveAspectRatio: "xMidYMid meet",
    role: "img",
    "aria-label": "Simpiens core simulation domain and causal loop map"
  });

  const defs = svgEl("defs");
  const markerPalette = {
    default: "#64748b",
    upstream: "#2dd4bf",
    downstream: "#f59e0b",
    planned: "#38bdf8",
    ...EDGE_COLORS
  };
  for (const [key, color] of Object.entries(markerPalette)) {
    const id = `arrow-${key.replace(/[^a-z0-9]/gi, "_").toLowerCase()}`;
    const marker = svgEl("marker", {
      id,
      viewBox: "0 0 10 10",
      refX: "8.5",
      refY: "5",
      markerWidth: "6",
      markerHeight: "6",
      orient: "auto-start-reverse"
    });
    marker.appendChild(svgEl("path", { d: "M 0 1.5 L 9 5 L 0 8.5 z", fill: color }));
    defs.appendChild(marker);
  }
  svg.appendChild(defs);

  // Subtle architectural grid
  const gridGroup = svgEl("g", { opacity: "0.22" });
  for (let x = 0; x <= 1300; x += 60) {
    gridGroup.appendChild(svgEl("line", { x1: x, y1: 0, x2: x, y2: 1000, stroke: "#1f2633", "stroke-width": 1 }));
  }
  for (let y = 0; y <= 1000; y += 60) {
    gridGroup.appendChild(svgEl("line", { x1: 0, y1: y, x2: 1300, y2: y, stroke: "#1f2633", "stroke-width": 1 }));
  }
  svg.appendChild(gridGroup);

  const edgesLayer = svgEl("g", { class: "edges-layer" });
  const nodesLayer = svgEl("g", { class: "nodes-layer" });

  const pairIndex = new Map();
  const visibleEdges = data.edges.filter(e => {
    if (!filters.showPlanned && e.isPlanned) return false;
    if (filters.edgeKind !== "ALL" && e.kind !== filters.edgeKind) return false;
    if (filters.status !== "ALL" && e.status !== filters.status) return false;
    return domainsById.has(e.from) && domainsById.has(e.to);
  });

  for (const edge of visibleEdges) {
    const pairKey = [edge.from, edge.to].sort().join("--");
    const count = pairIndex.get(pairKey) || 0;
    pairIndex.set(pairKey, count + 1);

    const src = domainsById.get(edge.from);
    const dst = domainsById.get(edge.to);
    const pathD = buildEdgePath(src, dst, count);

    let stroke = EDGE_COLORS[edge.kind] || "#64748b";
    let markerId = `arrow-${edge.kind.replace(/[^a-z0-9]/gi, "_").toLowerCase()}`;
    let strokeWidth = edge.isPlanned ? 1.8 : 2.1;
    let dimmed = false;
    let opacity = edge.isPlanned ? 0.72 : 0.62;

    if (activeDomainId && ripple) {
      if (ripple.litEdgeIds.has(edge.id)) {
        const isUp = edge.to === activeDomainId || (ripple.upstream.has(edge.from) && ripple.upstream.has(edge.to));
        const isDown = edge.from === activeDomainId || (ripple.downstream.has(edge.from) && ripple.downstream.has(edge.to));
        if (edge.to === activeDomainId) {
          stroke = "#2dd4bf";
          markerId = "arrow-upstream";
          strokeWidth = 3.0;
          opacity = 0.96;
        } else if (edge.from === activeDomainId) {
          stroke = "#f59e0b";
          markerId = "arrow-downstream";
          strokeWidth = 3.0;
          opacity = 0.96;
        } else if (isUp) {
          stroke = "#2dd4bf";
          markerId = "arrow-upstream";
          strokeWidth = 2.2;
          opacity = 0.65;
        } else if (isDown) {
          stroke = "#f59e0b";
          markerId = "arrow-downstream";
          strokeWidth = 2.2;
          opacity = 0.65;
        }
      } else {
        dimmed = true;
      }
    } else if (activeHook) {
      const touches = new Set(activeHook.touchesDomains || [activeHook.primaryDomain]);
      if (touches.has(edge.from) && touches.has(edge.to)) {
        strokeWidth = 2.6;
        opacity = 0.88;
      } else {
        dimmed = true;
      }
    } else if (activeEdgeId) {
      if (edge.id === activeEdgeId) {
        strokeWidth = 3.4;
        opacity = 1;
      } else {
        dimmed = true;
      }
    }

    const path = svgEl("path", {
      d: pathD,
      class: `causal-edge-path${dimmed ? " is-dimmed" : ""}`,
      stroke,
      "stroke-width": strokeWidth,
      "stroke-opacity": dimmed ? 0.1 : opacity,
      "stroke-dasharray": edge.isPlanned ? "6 4" : null,
      "marker-end": `url(#${markerId})`,
      onClick: (ev) => {
        ev.stopPropagation();
        store.select({ type: "edge", id: edge.id, item: edge });
      }
    });
    path.appendChild(svgEl("title", null, `${edge.label} (${edge.kind})`));
    edgesLayer.appendChild(path);
  }

  for (const dom of data.domains) {
    const matchesStatus = filters.status === "ALL" || dom.status === filters.status;
    const matchesComplex = filters.complexity === "ALL" || dom.complexity === filters.complexity;

    let relation = null;
    let dimmed = !(matchesStatus && matchesComplex);

    if (activeDomainId && ripple) {
      if (dom.id === activeDomainId) {
        relation = "selected";
        dimmed = false;
      } else if (ripple.upstream.has(dom.id)) {
        relation = `upstream-${ripple.upstream.get(dom.id)}`;
        dimmed = false;
      } else if (ripple.downstream.has(dom.id)) {
        relation = `downstream-${ripple.downstream.get(dom.id)}`;
        dimmed = false;
      } else {
        dimmed = true;
      }
    } else if (activeHook) {
      const touches = new Set(activeHook.touchesDomains || [activeHook.primaryDomain]);
      if (touches.has(dom.id)) {
        relation = dom.id === activeHook.primaryDomain ? "selected" : "hook";
        dimmed = false;
      } else {
        dimmed = true;
      }
    } else if (activeEdgeId) {
      const edge = data.edges.find(e => e.id === activeEdgeId);
      if (edge && (edge.from === dom.id || edge.to === dom.id)) {
        relation = edge.from === dom.id ? "upstream-1" : "downstream-1";
        dimmed = false;
      } else {
        dimmed = true;
      }
    }

    const g = svgEl("g", {
      class: `domain-card-group${dimmed ? " is-dimmed" : ""}`,
      transform: `translate(${dom.x}, ${dom.y})`,
      onClick: (ev) => {
        ev.stopPropagation();
        store.select({ type: "domain", id: dom.id, item: dom });
      }
    });

    let borderStroke = "#2b3342";
    let borderWidth = 1.5;
    if (relation === "selected") {
      borderStroke = "#f59e0b";
      borderWidth = 2.6;
    } else if (relation && relation.startsWith("upstream")) {
      borderStroke = "#2dd4bf";
      borderWidth = relation === "upstream-1" ? 2.2 : 1.6;
    } else if (relation && relation.startsWith("downstream")) {
      borderStroke = "#f59e0b";
      borderWidth = relation === "downstream-1" ? 2.2 : 1.6;
    } else if (relation === "hook") {
      borderStroke = "#38bdf8";
      borderWidth = 2.2;
    }

    g.appendChild(svgEl("rect", {
      x: 0, y: 0, width: CARD_W, height: CARD_H, rx: 10, ry: 10,
      fill: "#161b23", stroke: borderStroke, "stroke-width": borderWidth
    }));
    g.appendChild(svgEl("rect", {
      x: 0, y: 0, width: 5, height: CARD_H, rx: 2,
      fill: dom.accent || "#f59e0b"
    }));
    g.appendChild(svgEl("text", {
      x: 16, y: 26, fill: "#e8edf5", "font-size": 14.5, "font-weight": 700
    }, dom.name));
    g.appendChild(svgEl("text", {
      x: 16, y: 44, fill: "#94a3b8", "font-size": 11
    }, truncate(dom.subtitle || "", 42)));

    const statusColor =
      dom.status === "ACTIVE" ? "#f59e0b" :
      dom.status === "QUEUED" ? "#38bdf8" : "#34d399";
    g.appendChild(svgEl("rect", {
      x: CARD_W - 86, y: 11, width: 74, height: 18, rx: 4,
      fill: "rgba(15, 18, 23, 0.9)", stroke: statusColor, "stroke-width": 1
    }));
    g.appendChild(svgEl("text", {
      x: CARD_W - 49, y: 23, fill: statusColor, "font-size": 9.5, "font-weight": 700, "text-anchor": "middle"
    }, dom.status || "DONE"));

    if (relation && relation !== "selected") {
      const label =
        relation === "upstream-1" ? "↑ 1-HOP DRIVER" :
        relation === "upstream-2" ? "↑ 2-HOP DRIVER" :
        relation === "downstream-1" ? "↓ 1-HOP CONSUMER" :
        relation === "downstream-2" ? "↓ 2-HOP CONSUMER" : "✦ HOOK TARGET";
      const color = relation.startsWith("upstream") ? "#2dd4bf" : relation === "hook" ? "#38bdf8" : "#f59e0b";
      g.appendChild(svgEl("rect", {
        x: 16, y: 54, width: 112, height: 16, rx: 3,
        fill: "rgba(15,18,23,0.92)", stroke: color, "stroke-width": 1
      }));
      g.appendChild(svgEl("text", {
        x: 22, y: 65, fill: color, "font-size": 9, "font-weight": 700
      }, label));
    } else {
      const epicStr = (dom.epics || []).slice(-3).join(" · ");
      g.appendChild(svgEl("text", {
        x: 16, y: 65, fill: "#6f7c91", "font-size": 10.5
      }, truncate(epicStr, 40)));
    }

    g.appendChild(svgEl("line", {
      x1: 14, y1: 78, x2: CARD_W - 14, y2: 78, stroke: "#252c3a", "stroke-width": 1
    }));

    const m = dom.metrics || {};
    const stats = [
      { k: "GOALS", v: m.goalCount ?? 0 },
      { k: "ACTIONS", v: m.actionCount ?? 0 },
      { k: "FACTS", v: m.factCount ?? 0 },
      { k: "TABLES", v: m.tableCount ?? 0 },
      { k: "ROWS", v: m.rowCount ?? 0 },
      { k: "CMDS", v: m.commandCount ?? 0 }
    ];
    stats.forEach((st, idx) => {
      const col = idx % 3;
      const row = Math.floor(idx / 3);
      const sx = 16 + col * 88;
      const sy = 96 + row * 24;
      g.appendChild(svgEl("text", { x: sx, y: sy, fill: "#6f7c91", "font-size": 9.5, "font-weight": 600 }, st.k));
      g.appendChild(svgEl("text", { x: sx + 52, y: sy, fill: st.v > 0 ? "#e8edf5" : "#475569", "font-size": 11, "font-weight": 700 }, String(st.v)));
    });

    if ((m.plannedCount ?? 0) > 0) {
      g.appendChild(svgEl("circle", { cx: CARD_W - 16, cy: CARD_H - 16, r: 9, fill: "rgba(56, 189, 248, 0.2)", stroke: "#38bdf8", "stroke-width": 1 }));
      g.appendChild(svgEl("text", { x: CARD_W - 16, y: CARD_H - 12.5, fill: "#38bdf8", "font-size": 10, "font-weight": 700, "text-anchor": "middle" }, `+${m.plannedCount}`));
    }

    nodesLayer.appendChild(g);
  }

  svg.appendChild(edgesLayer);
  svg.appendChild(nodesLayer);
  viewport.appendChild(svg);
  attachPanZoom(viewport, svg, store);

  return { viewport, svg };
}

function buildEdgePath(src, dst, parallelIdx) {
  const sx = src.x + CARD_W / 2;
  const sy = src.y + CARD_H / 2;
  const dx = dst.x + CARD_W / 2;
  const dy = dst.y + CARD_H / 2;

  const angle = Math.atan2(dy - sy, dx - sx);
  const start = intersectRect(src, dx, dy);
  const end = intersectRect(dst, sx, sy);

  const mx = (start.x + end.x) / 2;
  const my = (start.y + end.y) / 2;
  const dist = Math.hypot(end.x - start.x, end.y - start.y);
  const offsetMag = Math.min(72, Math.max(24, dist * 0.14)) * (parallelIdx % 2 === 0 ? 1 : -1) * (1 + Math.floor(parallelIdx / 2) * 0.55);
  const nx = -Math.sin(angle);
  const ny = Math.cos(angle);
  const cx = mx + nx * offsetMag;
  const cy = my + ny * offsetMag;

  return `M ${start.x.toFixed(1)} ${start.y.toFixed(1)} Q ${cx.toFixed(1)} ${cy.toFixed(1)} ${end.x.toFixed(1)} ${end.y.toFixed(1)}`;
}

function intersectRect(card, targetX, targetY) {
  const cx = card.x + CARD_W / 2;
  const cy = card.y + CARD_H / 2;
  const dx = targetX - cx;
  const dy = targetY - cy;
  const hw = CARD_W / 2 + 4;
  const hh = CARD_H / 2 + 4;
  if (dx === 0 && dy === 0) return { x: cx, y: cy };
  const scale = Math.min(
    dx !== 0 ? Math.abs(hw / dx) : Infinity,
    dy !== 0 ? Math.abs(hh / dy) : Infinity
  );
  return { x: cx + dx * scale, y: cy + dy * scale };
}

function zoomBy(svg, factor) {
  const nw = Math.max(460, Math.min(2400, viewBoxState.w * factor));
  const nh = Math.max(340, Math.min(1800, viewBoxState.h * factor));
  viewBoxState.x += (viewBoxState.w - nw) / 2;
  viewBoxState.y += (viewBoxState.h - nh) / 2;
  viewBoxState.w = nw;
  viewBoxState.h = nh;
  svg.setAttribute("viewBox", `${viewBoxState.x} ${viewBoxState.y} ${viewBoxState.w} ${viewBoxState.h}`);
}

function resetView(svg) {
  viewBoxState = { ...DEFAULT_VIEWBOX };
  svg.setAttribute("viewBox", `${viewBoxState.x} ${viewBoxState.y} ${viewBoxState.w} ${viewBoxState.h}`);
}

function attachPanZoom(viewport, svg, store) {
  let dragging = false;
  let moved = false;
  let startX = 0;
  let startY = 0;
  let origX = 0;
  let origY = 0;

  viewport.addEventListener("wheel", (e) => {
    e.preventDefault();
    const factor = e.deltaY > 0 ? 1.12 : 0.89;
    zoomBy(svg, factor);
  }, { passive: false });

  viewport.addEventListener("pointerdown", (e) => {
    if (e.button !== 0 && e.pointerType === "mouse") return;
    dragging = true;
    moved = false;
    startX = e.clientX;
    startY = e.clientY;
    origX = viewBoxState.x;
    origY = viewBoxState.y;
    viewport.classList.add("is-panning");
  });

  viewport.addEventListener("pointermove", (e) => {
    if (!dragging) return;
    const dx = e.clientX - startX;
    const dy = e.clientY - startY;
    if (Math.abs(dx) > 4 || Math.abs(dy) > 4) moved = true;
    const rect = viewport.getBoundingClientRect();
    const scaleX = viewBoxState.w / Math.max(1, rect.width);
    const scaleY = viewBoxState.h / Math.max(1, rect.height);
    viewBoxState.x = origX - dx * scaleX;
    viewBoxState.y = origY - dy * scaleY;
    svg.setAttribute("viewBox", `${viewBoxState.x} ${viewBoxState.y} ${viewBoxState.w} ${viewBoxState.h}`);
  });

  const endDrag = () => {
    dragging = false;
    viewport.classList.remove("is-panning");
  };
  viewport.addEventListener("pointerup", endDrag);
  viewport.addEventListener("pointercancel", endDrag);
  viewport.addEventListener("pointerleave", endDrag);

  svg.addEventListener("click", () => {
    if (!moved) store.select(null);
  });
}

function truncate(str, max) {
  return str.length <= max ? str : str.slice(0, max - 1) + "…";
}
