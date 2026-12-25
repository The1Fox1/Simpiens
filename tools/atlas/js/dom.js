/**
 * Safe DOM helpers: builds elements with textContent rather than raw HTML interpolation.
 */

export function el(tag, attrs = null, ...children) {
  const node = document.createElement(tag);
  if (attrs) {
    for (const [k, v] of Object.entries(attrs)) {
      if (v === null || v === undefined || v === false) continue;
      if (k === "class") node.className = v;
      else if (k === "style" && typeof v === "object") Object.assign(node.style, v);
      else if (k.startsWith("on") && typeof v === "function") node.addEventListener(k.slice(2).toLowerCase(), v);
      else if (v === true) node.setAttribute(k, "");
      else node.setAttribute(k, String(v));
    }
  }
  for (const child of children) {
    append(node, child);
  }
  return node;
}

export function svgEl(tag, attrs = null, ...children) {
  const node = document.createElementNS("http://www.w3.org/2000/svg", tag);
  if (attrs) {
    for (const [k, v] of Object.entries(attrs)) {
      if (v === null || v === undefined) continue;
      if (k.startsWith("on") && typeof v === "function") node.addEventListener(k.slice(2).toLowerCase(), v);
      else node.setAttribute(k, String(v));
    }
  }
  for (const child of children) {
    append(node, child);
  }
  return node;
}

function append(parent, child) {
  if (child === null || child === undefined || child === false) return;
  if (Array.isArray(child)) {
    for (const item of child) append(parent, item);
  } else if (child instanceof Node) {
    parent.appendChild(child);
  } else {
    parent.appendChild(document.createTextNode(String(child)));
  }
}

export function clear(node) {
  while (node.firstChild) node.removeChild(node.firstChild);
}

export function statusBadge(status) {
  const norm = (status || "UNKNOWN").toUpperCase();
  const cls =
    norm === "COMPLETED" ? "badge-completed" :
    norm === "ACTIVE" ? "badge-active" :
    norm === "QUEUED" ? "badge-queued" :
    "badge-paused";
  return el("span", { class: `badge ${cls}` }, norm);
}

export function complexityBadge(complexity) {
  if (!complexity || complexity === "Unspecified") return null;
  const low = complexity.toLowerCase();
  const cls =
    low.includes("very") ? "badge-very" :
    low.includes("possibly") ? "badge-possibly" :
    "badge-basic";
  return el("span", { class: `badge ${cls}` }, complexity);
}

export async function copyToClipboard(text, btn) {
  try {
    await navigator.clipboard.writeText(text);
    if (btn) {
      const prev = btn.textContent;
      btn.textContent = "Copied";
      setTimeout(() => { btn.textContent = prev; }, 1100);
    }
  } catch {
    // Ignore clipboard denial in restricted contexts
  }
}
