import { el, clear } from "./dom.js";

export function renderTablesLens(container, store) {
  const { data, filters, selection } = store.state;
  clear(container);

  const layout = el("div", { class: "tables-layout" });
  const sidebar = el("aside", { class: "tables-sidebar" });

  // Group Core tables by domain
  const byDomain = new Map();
  for (const t of data.tables) {
    if (filters.domain !== "ALL" && t.domain !== filters.domain) continue;
    if (!byDomain.has(t.domain)) byDomain.set(t.domain, []);
    byDomain.get(t.domain).push(t);
  }

  const domainsById = new Map(data.domains.map(d => [d.id, d.name]));

  for (const [domId, tables] of byDomain.entries()) {
    const group = el("div", null,
      el("h3", { class: "tables-group-title" }, domainsById.get(domId) || domId)
    );
    for (const t of tables) {
      const active = filters.tableId === t.id;
      const capLabel = t.capacity ? `${t.rowCount}/${t.capacity}` : String(t.rowCount);
      group.appendChild(el("button", {
        class: `table-nav-btn${active ? " is-active" : ""}`,
        type: "button",
        onClick: () => {
          store.updateFilter({ tableId: t.id, tableQuery: "", tableSortCol: null, tableSortAsc: true });
          store.select({ type: "table", id: t.id, item: t });
        }
      },
        el("span", null, t.name),
        el("span", { class: "badge" }, capLabel)
      ));
    }
    sidebar.appendChild(group);
  }

  // Contracts group (Commands, Chronicle, RNG Salts, KnownFacts)
  const contractGroup = el("div", null,
    el("h3", { class: "tables-group-title" }, "Core Contracts & Streams")
  );
  for (const c of data.contracts) {
    const key = "contract:" + c.id;
    const active = filters.tableId === key;
    contractGroup.appendChild(el("button", {
      class: `table-nav-btn${active ? " is-active" : ""}`,
      type: "button",
      onClick: () => {
        store.updateFilter({ tableId: key, tableQuery: "", tableSortCol: null, tableSortAsc: true });
        store.select({ type: "contract", id: c.id, item: c });
      }
    },
      el("span", null, c.name.split(" (")[0]),
      el("span", { class: "badge" }, String(c.entries.length))
    ));
  }
  sidebar.appendChild(contractGroup);
  layout.appendChild(sidebar);

  // Main Table View
  const main = el("div", { class: "tables-main" });
  const isContract = filters.tableId && filters.tableId.startsWith("contract:");
  let activeTitle = "";
  let activeSource = "";
  let columns = [];
  let rows = [];
  let activeTableObj = null;
  let activeContractObj = null;

  if (isContract) {
    const cid = filters.tableId.slice("contract:".length);
    activeContractObj = data.contracts.find(c => c.id === cid) || data.contracts[0];
    if (activeContractObj) {
      activeTitle = activeContractObj.name;
      activeSource = activeContractObj.sourcePath;
      columns = ["Value", "Name", "Domain", "Note"];
      rows = activeContractObj.entries.map(e => ({
        Value: String(e.value),
        Name: e.name,
        Domain: e.domain,
        Note: e.note || "",
        _raw: e
      }));
    }
  } else {
    activeTableObj = data.tables.find(t => t.id === filters.tableId) || data.tables[0];
    if (activeTableObj) {
      activeTitle = `${activeTableObj.name} (${activeTableObj.rowCount}${activeTableObj.capacity ? "/" + activeTableObj.capacity : ""})`;
      activeSource = activeTableObj.sourcePath;
      columns = activeTableObj.columns;
      rows = activeTableObj.rows;
    }
  }

  const q = (filters.tableQuery || "").trim().toLowerCase();
  let visibleRows = q
    ? rows.filter(r => columns.some(col => String(r[col] ?? "").toLowerCase().includes(q)))
    : rows.slice();

  if (filters.tableSortCol && columns.includes(filters.tableSortCol)) {
    const col = filters.tableSortCol;
    const dir = filters.tableSortAsc ? 1 : -1;
    visibleRows.sort((a, b) => {
      const av = String(a[col] ?? "");
      const bv = String(b[col] ?? "");
      const an = Number(av);
      const bn = Number(bv);
      if (!Number.isNaN(an) && !Number.isNaN(bn) && av !== "" && bv !== "") {
        return (an - bn) * dir;
      }
      return av.localeCompare(bv) * dir;
    });
  }

  const filterInput = el("input", {
    class: "table-filter-input",
    type: "search",
    placeholder: "Filter rows in this table…",
    value: filters.tableQuery || "",
    onInput: (e) => {
      const pos = e.target.selectionStart;
      store.updateFilter({ tableQuery: e.target.value });
      const nextInput = container.querySelector(".table-filter-input");
      if (nextInput) {
        nextInput.focus();
        nextInput.setSelectionRange(pos, pos);
      }
    }
  });

  main.appendChild(el("div", { class: "table-toolbar" },
    el("div", null,
      el("strong", null, activeTitle),
      el("div", { class: "goap-card-meta" }, `${visibleRows.length} shown · ${activeSource}`)
    ),
    filterInput
  ));

  const tableWrap = el("div", { class: "data-table-wrap" });
  const tbl = el("table", { class: "data-table" });
  const thead = el("thead");
  const headRow = el("tr");
  for (const col of columns) {
    const arrow = filters.tableSortCol === col ? (filters.tableSortAsc ? " ▲" : " ▼") : "";
    headRow.appendChild(el("th", {
      onClick: () => {
        const asc = filters.tableSortCol === col ? !filters.tableSortAsc : true;
        store.updateFilter({ tableSortCol: col, tableSortAsc: asc });
      }
    }, col + arrow));
  }
  thead.appendChild(headRow);
  tbl.appendChild(thead);

  const tbody = el("tbody");
  visibleRows.forEach((r, idx) => {
    const rowId = isContract
      ? `${activeContractObj.id}:${r.Name}`
      : `${activeTableObj.id}:${idx}:${r[columns[0]] ?? idx}`;
    const isSel = (selection?.type === "tableRow" || selection?.type === "contractEntry") && selection.id === rowId;
    const tr = el("tr", {
      class: isSel ? "is-selected" : null,
      onClick: () => {
        if (isContract) {
          store.select({ type: "contractEntry", id: rowId, item: { contract: activeContractObj, entry: r._raw } });
        } else {
          store.select({ type: "tableRow", id: rowId, item: { table: activeTableObj, row: r } });
        }
      }
    });
    for (const col of columns) {
      const val = String(r[col] ?? "");
      tr.appendChild(el("td", { title: val }, val));
    }
    tbody.appendChild(tr);
  });
  tbl.appendChild(tbody);
  tableWrap.appendChild(tbl);
  main.appendChild(tableWrap);

  layout.appendChild(main);
  container.appendChild(layout);
}
