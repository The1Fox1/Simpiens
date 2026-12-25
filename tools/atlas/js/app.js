import { el, clear } from "./dom.js";
import { createStore, EDGE_COLORS } from "./state.js";
import { renderMapLens } from "./lens-map.js";
import { renderGoapLens } from "./lens-goap.js";
import { renderTablesLens } from "./lens-tables.js";
import { renderRoadmapLens } from "./lens-roadmap.js";
import { renderDrawer } from "./drawer.js";

const store = createStore();

async function fetchAtlas(refresh = false) {
  const endpoints = refresh
    ? ["/api/refresh"]
    : ["/api/atlas", "./atlas-data.json"];

  let lastErr = null;
  for (const url of endpoints) {
    try {
      const res = await fetch(url, { cache: "no-store" });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      return await res.json();
    } catch (err) {
      lastErr = err;
    }
  }
  throw lastErr || new Error("Could not load atlas snapshot.");
}

function renderBudgetStrip() {
  const strip = document.getElementById("budget-strip");
  const { data } = store.state;
  clear(strip);
  if (!data) return;

  for (const b of data.budgets) {
    strip.appendChild(el("button", {
      class: `budget-pill sev-${b.severity}`,
      type: "button",
      title: b.note,
      onClick: () => {
        store.setLens("roadmap");
        store.select({ type: "budget", id: b.id, item: b });
      }
    },
      el("span", { class: "budget-dot" }),
      el("span", { class: "budget-label" }, shortBudgetLabel(b.id)),
      el("span", { class: "budget-val" }, `${b.used}/${b.max}${b.unit === "B" ? "B" : ""}`)
    ));
  }

  strip.appendChild(el("button", {
    class: "budget-pill",
    type: "button",
    title: `MemoryPack Save Format v${data.saveFormat.currentVersion}`,
    onClick: () => store.setLens("roadmap")
  },
    el("span", { class: "budget-dot" }),
    el("span", { class: "budget-label" }, "Save Format"),
    el("span", { class: "budget-val" }, `v${data.saveFormat.currentVersion}`)
  ));
}

function shortBudgetLabel(id) {
  const map = {
    state_facts: "StateFacts",
    crawler_life: "CrawlerLife",
    crawler_traits: "CrawlerTraits",
    affinity_record: "AffinityRecord",
    stall_goods: "StallGoods",
    thoughts: "ThoughtTable",
    skills_cap: "Skills",
    equip_slots: "EquipSlots"
  };
  return map[id] || id;
}

function countActiveFilters(lens, f) {
  let n = 0;
  if (lens === "map") {
    if (f.status !== "ALL") n++;
    if (f.complexity !== "ALL") n++;
    if (f.edgeKind !== "ALL") n++;
    if (!f.showPlanned) n++;
  } else if (lens === "goap") {
    if (f.domain !== "ALL") n++;
    if (f.goapMotive !== "ALL") n++;
  } else if (lens === "tables") {
    if (f.domain !== "ALL") n++;
  } else if (lens === "roadmap") {
    if (f.status !== "ALL") n++;
    if (f.complexity !== "ALL") n++;
    if (f.domain !== "ALL") n++;
  }
  return n;
}

function renderFilterBar() {
  const bar = document.getElementById("filter-bar");
  const { data, lens, filters, ui } = store.state;
  clear(bar);
  if (!data) return;

  const activeCount = countActiveFilters(lens, filters);
  const mobileToggle = el("div", { class: "filter-mobile-head" },
    el("button", {
      class: `chip${ui.filtersOpenMobile || activeCount > 0 ? " is-active" : ""}`,
      type: "button",
      onClick: () => store.updateUi({ filtersOpenMobile: !ui.filtersOpenMobile })
    }, ui.filtersOpenMobile ? "Hide Filters ▲" : `Filters${activeCount > 0 ? ` (${activeCount})` : ""} ▼`),
    activeCount > 0
      ? el("button", {
          class: "chip",
          type: "button",
          onClick: () => store.updateFilter({ status: "ALL", complexity: "ALL", edgeKind: "ALL", domain: "ALL", goapMotive: "ALL", showPlanned: true })
        }, "Reset")
      : null
  );
  bar.appendChild(mobileToggle);

  const groupsWrap = el("div", { class: `filter-groups${ui.filtersOpenMobile ? " is-open" : ""}` });

  if (lens === "map") {
    groupsWrap.appendChild(filterChipGroup("Status", ["ALL", "COMPLETED", "ACTIVE", "QUEUED"], filters.status, v => store.updateFilter({ status: v })));
    groupsWrap.appendChild(filterChipGroup("Complexity", ["ALL", "Basic", "Possibly Complex", "Very Complex"], filters.complexity, v => store.updateFilter({ complexity: v })));
    groupsWrap.appendChild(filterChipGroup("Edge Kind", ["ALL", ...Object.keys(EDGE_COLORS)], filters.edgeKind, v => store.updateFilter({ edgeKind: v })));
    groupsWrap.appendChild(el("div", { class: "filter-group" },
      el("span", { class: "filter-label" }, "Ripple"),
      ...[1, 2].map(d => el("button", {
        class: `chip is-teal${filters.rippleDepth === d ? " is-active" : ""}`,
        type: "button",
        onClick: () => store.updateFilter({ rippleDepth: d })
      }, `${d}-hop`))
    ));
    groupsWrap.appendChild(el("button", {
      class: `chip${filters.showPlanned ? " is-active" : ""}`,
      type: "button",
      onClick: () => store.updateFilter({ showPlanned: !filters.showPlanned })
    }, filters.showPlanned ? "Planned Hooks: ON" : "Planned Hooks: OFF"));
  } else if (lens === "goap") {
    groupsWrap.appendChild(filterChipGroup("Domain", ["ALL", ...data.domains.map(d => d.id)], filters.domain, v => store.updateFilter({ domain: v })));
    groupsWrap.appendChild(filterChipGroup("Motive", ["ALL", ...data.goap.motives], filters.goapMotive, v => store.updateFilter({ goapMotive: v })));
  } else if (lens === "tables") {
    groupsWrap.appendChild(filterChipGroup("Domain", ["ALL", ...data.domains.map(d => d.id)], filters.domain, v => store.updateFilter({ domain: v })));
  } else if (lens === "roadmap") {
    groupsWrap.appendChild(filterChipGroup("Status", ["ALL", "COMPLETED", "ACTIVE", "QUEUED"], filters.status, v => store.updateFilter({ status: v })));
    groupsWrap.appendChild(filterChipGroup("Complexity", ["ALL", "Basic", "Possibly Complex", "Very Complex"], filters.complexity, v => store.updateFilter({ complexity: v })));
    groupsWrap.appendChild(filterChipGroup("Domain", ["ALL", ...data.domains.map(d => d.id)], filters.domain, v => store.updateFilter({ domain: v })));
  }

  bar.appendChild(groupsWrap);
}

function filterChipGroup(label, values, activeValue, onPick) {
  return el("div", { class: "filter-group" },
    el("span", { class: "filter-label" }, label),
    ...values.map(val => el("button", {
      class: `chip${activeValue === val ? " is-active" : ""}`,
      type: "button",
      onClick: () => onPick(val)
    }, val === "ALL" ? "All" : val))
  );
}

function renderMeta() {
  const sub = document.getElementById("meta-subtitle");
  const m = store.state.data?.meta;
  if (!m) return;
  sub.textContent = `${m.goalCount} Goals · ${m.actionCount} Actions · ${m.stateFactUsed}/${m.stateFactMax} Facts · ${m.tableCount} Tables · ${m.commandCount} Cmds · v${m.saveFormatVersion}`;
}

function renderActiveLens() {
  const stage = document.getElementById("stage");
  const { data, lens } = store.state;
  if (!data) return;

  document.querySelectorAll(".lens-tab").forEach(tab => {
    const active = tab.dataset.lens === lens;
    tab.classList.toggle("is-active", active);
    tab.setAttribute("aria-selected", active ? "true" : "false");
  });

  if (lens === "map") renderMapLens(stage, store);
  else if (lens === "goap") renderGoapLens(stage, store);
  else if (lens === "tables") renderTablesLens(stage, store);
  else if (lens === "roadmap") renderRoadmapLens(stage, store);
}

function wireSearch() {
  const input = document.getElementById("global-search");
  const dropdown = document.getElementById("search-results");

  function close() {
    dropdown.hidden = true;
    clear(dropdown);
  }

  input.addEventListener("input", () => {
    const q = input.value.trim().toLowerCase();
    const entries = store.state.index?.searchEntries || [];
    if (!q) {
      close();
      return;
    }
    const matches = entries.filter(e => e.haystack.includes(q)).slice(0, 18);
    clear(dropdown);
    if (matches.length === 0) {
      dropdown.appendChild(el("div", { class: "search-item" }, el("span", { class: "search-item-sub" }, "No matching simulation items.")));
    } else {
      for (const m of matches) {
        dropdown.appendChild(el("button", {
          class: "search-item",
          type: "button",
          role: "option",
          onClick: () => {
            if (m.tableId) store.updateFilter({ tableId: m.tableId, domain: "ALL" });
            store.setLens(m.lens);
            store.select(m.selection);
            input.value = "";
            close();
          }
        },
          el("div", null,
            el("div", null, m.label),
            el("div", { class: "search-item-sub" }, m.sub)
          ),
          el("span", { class: "badge" }, m.kind)
        ));
      }
    }
    dropdown.hidden = false;
  });

  document.addEventListener("click", (e) => {
    if (!e.target.closest(".search-wrap")) close();
  });
}

function syncMobileDrawerChrome() {
  const drawer = document.getElementById("details-drawer");
  const backdrop = document.getElementById("drawer-backdrop");
  const bar = document.getElementById("mobile-selection-bar");
  const { selection, ui } = store.state;
  const isMobile = window.innerWidth <= 820;

  drawer.classList.toggle("is-mobile-open", isMobile && ui.drawerOpenMobile);
  backdrop.hidden = !(isMobile && ui.drawerOpenMobile);

  if (isMobile && selection && !ui.drawerOpenMobile) {
    document.getElementById("mobile-sel-kicker").textContent = document.getElementById("drawer-kicker").textContent;
    document.getElementById("mobile-sel-title").textContent = document.getElementById("drawer-title").textContent;
    bar.hidden = false;
  } else {
    bar.hidden = true;
  }
}

function wireChrome() {
  document.querySelectorAll(".lens-tab").forEach(btn => {
    btn.addEventListener("click", () => {
      const next = btn.dataset.lens;
      const url = new URL(window.location.href);
      url.searchParams.set("lens", next);
      window.history.replaceState(null, "", url);
      store.setLens(next);
    });
  });

  document.getElementById("drawer-close").addEventListener("click", () => {
    if (window.innerWidth <= 820 && store.state.ui.drawerOpenMobile) {
      store.updateUi({ drawerOpenMobile: false });
    } else {
      store.select(null);
    }
  });

  document.getElementById("drawer-backdrop").addEventListener("click", () => {
    store.updateUi({ drawerOpenMobile: false });
  });

  document.getElementById("btn-mobile-drawer").addEventListener("click", () => {
    store.updateUi({ drawerOpenMobile: true });
  });

  document.getElementById("btn-mobile-clear").addEventListener("click", () => {
    store.select(null);
  });

  window.addEventListener("resize", () => syncMobileDrawerChrome());

  const refreshBtn = document.getElementById("btn-refresh");
  refreshBtn.addEventListener("click", async () => {
    refreshBtn.textContent = "Refreshing…";
    refreshBtn.disabled = true;
    try {
      const fresh = await fetchAtlas(true);
      store.setData(fresh);
      refreshBtn.textContent = "Refreshed ✓";
      setTimeout(() => { refreshBtn.textContent = "Refresh Live"; }, 1200);
    } catch {
      refreshBtn.textContent = "Export Only";
      setTimeout(() => { refreshBtn.textContent = "Refresh Live"; }, 1500);
    } finally {
      refreshBtn.disabled = false;
    }
  });

  document.addEventListener("keydown", (e) => {
    const inField = e.target.tagName === "INPUT" || e.target.tagName === "TEXTAREA";
    if (e.key === "/" && !inField) {
      e.preventDefault();
      document.getElementById("global-search").focus();
      return;
    }
    if (e.key === "Escape") {
      document.getElementById("search-results").hidden = true;
      if (!inField) store.select(null);
      return;
    }
    if (inField) return;
    if (e.key === "1") store.setLens("map");
    else if (e.key === "2") store.setLens("goap");
    else if (e.key === "3") store.setLens("tables");
    else if (e.key === "4") store.setLens("roadmap");
  });
}

store.subscribe(() => {
  renderMeta();
  renderBudgetStrip();
  renderFilterBar();
  renderActiveLens();
  renderDrawer(store);
  syncMobileDrawerChrome();
});

wireChrome();
wireSearch();

fetchAtlas(false)
  .then(data => {
    const params = new URLSearchParams(window.location.search);
    const initialLens = params.get("lens");
    if (initialLens && ["map", "goap", "tables", "roadmap"].includes(initialLens)) {
      store.state.lens = initialLens;
    }
    store.setData(data);
  })
  .catch(err => {
    const stage = document.getElementById("stage");
    clear(stage);
    stage.appendChild(el("div", { class: "roadmap-layout" },
      el("div", { class: "panel-card" },
        el("h2", null, "Atlas Snapshot Unavailable"),
        el("p", { class: "drawer-prose" }, `Failed to load atlas data (${err.message}). Run: dotnet run --project dotnet/Simpiens.Host -- atlas serve`)
      )
    ));
  });
