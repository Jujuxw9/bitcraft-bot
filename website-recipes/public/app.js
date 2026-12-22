// Page du site des recettes : recherche, page d'objet (arbre, coches, reste à obtenir), supplies, outils.
// Les calculs sont dans calc.js ; ce fichier ne fait que l'affichage. Textes du site en anglais (D-077).
import { pushRecent, agoLabel, RECENT_MAX, addToProject, projectTree, projectProgress, groupedRows, projectText, PROJECT_MAX, groupByStation, buildTree, pooled, stackLabel, fmtNum, compareRecipes, neededText, groupNeeded, groupTitle, search, buildIndex, recipeFor, progress, itemHash, parseItemHash } from "./calc.js";

const MAP_URL = "https://bitjita.com/map";
const app = document.getElementById("app");
const searchBox = document.getElementById("search");
const results = document.getElementById("results");
let data = null;
let index = null;

// ---------- Outils d'affichage ----------

function h(tag, attrs = {}, ...kids) {
  const el = document.createElement(tag);
  for (const [k, v] of Object.entries(attrs || {})) {
    if (v === null || v === undefined || v === false) continue;
    if (k === "class") el.className = v;
    else if (k === "style") el.style.cssText = v;   // par le CSSOM : permis par la politique de sécurité (CSP)
    else if (k.startsWith("on")) el.addEventListener(k.slice(2), v);
    else el.setAttribute(k, v === true ? "" : v);
  }
  for (const kid of kids.flat()) {
    if (kid === null || kid === undefined || kid === false) continue;
    el.append(kid instanceof Node ? kid : document.createTextNode(String(kid)));
  }
  return el;
}

// Même texte qu'avant (« 1,234.5 »), avec un format préparé une fois : 50 fois plus rapide sur les gros arbres.
const fmt = fmtNum;
const item = (k) => data.items[k];
const link = (k) => "#/item/" + k;

function icon(path, alt, cls = "ic") {
  if (!path) return h("span", { class: cls + " ic-none", title: alt }, (alt || "?").slice(0, 2));
  const img = h("img", { class: cls, src: "icons/" + path + ".webp", alt: alt || "", loading: "lazy" });
  img.addEventListener("error", () => img.replaceWith(h("span", { class: cls + " ic-none", title: alt }, (alt || "?").slice(0, 2))));
  return img;
}

function tierBadge(t) {
  return t > 0 ? h("span", { class: "tier t" + t }, "T" + t) : null;
}

const stackText = stackLabel;

function originLabel(it) {
  return { craft: "Crafted", gather: "Gathered", buy: "Bought from a traveler", hunt: "Hunted", other: "Other source" }[it.o] || "";
}

function info(text) {
  // Bouton « i » : l'aide reste cachée tant qu'on ne clique pas (méthode de DOGGO-ESPORT).
  const tip = h("span", { class: "tip", hidden: true }, text);
  const b = h("button", { class: "info", type: "button", "aria-label": "Help", onclick: () => { tip.hidden = !tip.hidden; } }, "i");
  return h("span", { class: "info-wrap" }, b, tip);
}

// ---------- État gardé dans le navigateur (pas de compte) ----------

function loadState(key) {
  try {
    return JSON.parse(localStorage.getItem("rr:" + key)) || {};
  } catch {
    return {};
  }
}

function saveState(key, st) {
  try {
    localStorage.setItem("rr:" + key, JSON.stringify(st));
  } catch { /* stockage plein ou interdit : on continue sans sauvegarde */ }
}

// Projet à plusieurs objets : gardé dans ce navigateur seulement (« rr:project »).
const loadProject = () => loadState("project");
const saveProject = (p) => { saveState("project", p); updateProjectNav(); };
function updateProjectNav() {
  const a = document.getElementById("nav-project");
  if (!a) return;
  const n = (loadProject().entries || []).length;
  a.textContent = n ? "Project (" + n + ")" : "Project";
}

// ---------- Recherche ----------

let active = -1;

function showResults() {
  const q = searchBox.value;
  const keys = q.trim() ? search(data, index, q, 12) : [];
  results.replaceChildren(...keys.map((k, i) => {
    const it = item(k);
    return h("a", { class: "res" + (i === active ? " active" : ""), href: link(k), onclick: closeResults },
      icon(it.ic, it.n), h("span", { class: "res-name" }, it.n), tierBadge(it.t), h("span", { class: "res-kind" }, originLabel(it)));
  }));
  if (q.trim() && keys.length === 0) results.append(h("div", { class: "res empty" }, "Nothing found"));
  results.hidden = !q.trim();
}

function closeResults() {
  results.hidden = true;
  active = -1;
  searchBox.value = "";
  searchBox.blur();
}

searchBox.addEventListener("input", () => { active = -1; showResults(); });
searchBox.addEventListener("keydown", (e) => {
  const rows = [...results.querySelectorAll("a.res")];
  if (e.key === "ArrowDown" || e.key === "ArrowUp") {
    e.preventDefault();
    if (!rows.length) return;
    active = (active + (e.key === "ArrowDown" ? 1 : -1) + rows.length) % rows.length;
    rows.forEach((r, i) => r.classList.toggle("active", i === active));
  } else if (e.key === "Enter") {
    const r = rows[active >= 0 ? active : 0];
    if (r) { location.hash = r.getAttribute("href"); closeResults(); }
  } else if (e.key === "Escape") {
    closeResults();
  }
});
document.addEventListener("click", (e) => {
  if (!e.target.closest(".searchbar")) results.hidden = true;
});
document.addEventListener("keydown", (e) => {
  if (e.key === "/" && document.activeElement !== searchBox && !/INPUT|TEXTAREA/.test(document.activeElement.tagName)) {
    e.preventDefault();
    searchBox.focus();
  }
});

// ---------- Pages ----------

function pageHome() {
  const feat = data.featured.map((k) => chip(k));
  const projectSize = (loadProject().entries || []).filter((e) => item(e.key)).length;
  return h("section", { class: "home" },
    h("h1", {}, "What do you want to craft?"),
    h("p", { class: "muted" }, "Type an item name in the search bar. Typos are fine."),
    h("div", { class: "shortcuts" },
      projectSize ? h("a", { class: "shortcut", href: "#/project" }, h("b", {}, "📋 My project"),
        h("span", {}, projectSize + (projectSize === 1 ? " item" : " items") + ", one shopping list")) : null,
      h("a", { class: "shortcut", href: "#/supplies" }, h("b", {}, "Claim supplies"), h("span", {}, "What fills your claim")),
      h("a", { class: "shortcut", href: "#/tools" }, h("b", {}, "Tools"), h("span", {}, "Every tool by profession and tier"))),
    h("h2", {}, "🔒 Riverwood guild"),
    h("p", { class: "muted" }, "For guild members only: the password is asked once."),
    h("div", { class: "shortcuts guild" },
      h("a", { class: "shortcut", href: "/stats" }, h("b", {}, "Stats"), h("span", {}, "Members' levels, XP and treasury")),
      h("a", { class: "shortcut", href: "/quetes" }, h("b", {}, "Quêtes"), h("span", {}, "Traveler quests worth handing in")),
      h("a", { class: "shortcut", href: "/rappels" }, h("b", {}, "Rappels"), h("span", {}, "What is ready to collect"))),
    recentSection(),
    h("h2", {}, "Popular items"),
    h("div", { class: "chips" }, feat));
}

// Objets consultés récemment : propres à ce navigateur (rien n'est envoyé au serveur).
const loadRecent = () => { try { return JSON.parse(localStorage.getItem("rr:recent")) || []; } catch { return []; } };
const saveRecent = (list) => { try { localStorage.setItem("rr:recent", JSON.stringify(list)); } catch { /* stockage interdit */ } };

function recentSection() {
  const list = loadRecent().filter((x) => x && item(x.k));
  if (!list.length) return null;
  const box = h("div", { class: "recent" });
  const now = Date.now();
  const chips = list.slice(0, RECENT_MAX).map(({ k, t }) => {
    const it = item(k);
    const st = loadState(k);
    const qty = Math.max(1, Math.floor(Number(st.qty) || 1));
    let pct = null;
    if (it.o === "craft" && (Object.keys(st.checked || {}).length || Object.keys(st.owned || {}).length)) {
      pct = Math.round(progress(data, k, qty, st) * 100);
    }
    const href = it.o === "craft" ? itemHash(data, k, qty, recipeFor(data, k, st.recipe || {})) : link(k);
    return h("a", { class: "chip recent-chip", href, title: it.n + " · viewed " + agoLabel(t, now) },
      icon(it.ic, it.n), h("span", {}, it.n), tierBadge(it.t),
      qty > 1 ? h("span", { class: "muted small" }, "×" + fmt(qty)) : null,
      pct !== null ? h("span", { class: "recent-pct" + (pct >= 100 ? " full" : "") }, pct + "%") : null);
  });
  box.append(
    h("div", { class: "recent-head" }, h("h2", {}, "Recently viewed"),
      h("button", { type: "button", class: "btn small ghost", title: "Forget the items you viewed (this browser only)",
        onclick: () => { saveRecent([]); box.remove(); } }, "Clear")),
    h("div", { class: "chips" }, chips),
    h("p", { class: "muted small" }, "Only you can see this list: it is kept in this browser."));
  return box;
}

function chip(k, extra) {
  const it = item(k);
  return h("a", { class: "chip", href: link(k) }, icon(it.ic, it.n), h("span", {}, it.n), tierBadge(it.t), extra || null);
}

function pageItem(key, fromLink = {}) {
  const it = item(key);
  if (!it) return h("section", {}, h("h1", {}, "Item not found"), h("a", { href: "#/" }, "Back"));
  const st = loadState(key);
  saveRecent(pushRecent(loadRecent(), key));
  // Lien partagé : la quantité et la recette de l'adresse passent avant celles gardées dans ce navigateur.
  if (fromLink.qty) st.qty = fromLink.qty;
  if (fromLink.recipe) { st.recipe = st.recipe || {}; st.recipe[key] = fromLink.recipe; }
  if (!st.qty) st.qty = 1;
  const wrap = h("section", { class: "item" });

  const head = h("div", { class: "item-head" },
    icon(it.ic, it.n, "ic big"),
    h("div", { class: "item-title" },
      h("h1", {}, it.n, " ", tierBadge(it.t)),
      h("div", { class: "muted" }, [it.g, originLabel(it), it.r.filter(Boolean).length > 1 ? it.r.join(" / ") : null].filter(Boolean).join(" · ")),
      it.d ? h("p", { class: "desc" }, it.d) : null));
  wrap.append(head);

  if (it.o === "craft") {
    wrap.append(craftSection(key, st));
  } else {
    wrap.append(whereSection(key));
  }
  wrap.append(usedInSection(key));
  return wrap;
}

function whereSection(key) {
  const it = item(key);
  const box = h("div", { class: "card" }, h("h2", {}, "Where to get it"));
  const src = data.sources[key] || [];
  if (src.length) {
    const list = h("div", { class: "sources" });
    src.slice(0, 8).forEach((s) => {
      list.append(h("div", { class: "source" + (s.rare ? " rare" : "") },
        icon(s.ic, s.res),
        h("div", {},
          h("b", {}, s.res), " ", tierBadge(s.rt),
          h("div", { class: "muted small" }, [
            s.fd ? "when fully harvested" : (s.p < 1 ? Math.round(s.p * 1000) / 10 + "% per action" : "every action"),
            s.tl ? s.tl[0] + " T" + s.tl[1] : "bare hands",
            s.s ? s.s[0] + " lvl " + s.s[1] : null,
            s.rare ? "rare spot" : null,
          ].filter(Boolean).join(" · ")))));
    });
    box.append(list);
    if (src.length > 8) box.append(h("p", { class: "muted small" }, "+ " + (src.length - 8) + " other sources"));
  } else if (it.o === "buy") {
    box.append(h("p", {}, it.d || "Sold by a traveler."));
  } else if (it.o === "hunt") {
    box.append(h("p", {}, "Hunt this animal, then process it at a hunting station."));
  } else {
    box.append(h("p", { class: "muted" }, "No crafting recipe and no gathering spot in the game data (loot, quest, event or market)."));
  }
  box.append(h("p", {}, h("a", { class: "btn", href: MAP_URL, target: "_blank", rel: "noopener" }, "Open the Bitjita map ↗"),
    " ", info("The game data does not say in which biome a resource grows. The Bitjita map shows resources by tier.")));
  return box;
}

function usedInSection(key) {
  const used = data.usedIn[key] || [];
  if (!used.length) return h("div");
  const box = h("div", { class: "card" }, h("h2", {}, "Used in ", h("span", { class: "muted" }, "(" + used.length + ")")));
  const grid = h("div", { class: "chips" });
  const show = (n) => grid.replaceChildren(...used.slice(0, n).map((k) => chip(k)));
  show(24);
  box.append(grid);
  if (used.length > 24) {
    const more = h("button", { class: "btn", type: "button", onclick: () => { show(used.length); more.remove(); } }, "Show all");
    box.append(more);
  }
  return box;
}

// ---------- Fabrication : arbre, coches, reste ----------

function craftSection(key, st) {
  const box = h("div", { class: "craft" });
  const save = () => saveState(key, st);
  st.owned = st.owned || {};
  st.checked = st.checked || {};
  st.recipe = st.recipe || {};
  st.collapsed = st.collapsed || {};
  st.view = st.view || (window.matchMedia("(max-width: 760px)").matches ? "list" : "tree");

  // Quantité : champ qui s'élargit avec le nombre, et boutons -50 -5 -1 / +1 +5 +50 (demande de Julien, 26/11).
  const qty = h("input", { type: "text", inputmode: "numeric", value: st.qty, class: "qty", "aria-label": "Quantity" });
  const fitQty = () => { qty.style.width = (String(qty.value).length + 2) + "ch"; };
  const setQty = (v) => {
    st.qty = Math.max(1, Math.min(100000, Math.floor(Number(v) || 1)));
    qty.value = st.qty;
    fitQty();
    save();
    draw();
  };
  const step = (d) => h("button", { type: "button", class: "step" + (d < 0 ? " minus" : ""), title: (d > 0 ? "+" : "") + d,
    onclick: () => setQty(st.qty + d) }, (d > 0 ? "+" : "−") + Math.abs(d));
  const qtyBox = h("div", { class: "qty-box" }, step(-50), step(-5), step(-1), qty, step(1), step(5), step(50));
  fitQty();
  const rid = recipeFor(data, key, st.recipe);
  const alts = [data.best[key], ...(data.alts[key] || [])].filter(Boolean);
  const sel = h("select", { class: "recipe-select", "aria-label": "Recipe" },
    alts.slice(0, 12).map((r, i) => h("option", { value: r, selected: r === rid }, recipeLabel(r, i === 0))));
  // Bascule Arbre / Liste : le bouton actif est remis à jour à chaque dessin (il ne l'était pas, 26/11).
  const viewButton = (v, label) => h("button", { type: "button", "data-view": v, onclick: () => { st.view = v; save(); draw(); } }, label);
  const seg = h("div", { class: "seg" }, viewButton("tree", "Tree"), viewButton("list", "List"));
  const bar = h("div", { class: "toolbar" },
    h("div", { class: "qty-wrap" }, h("span", {}, "Quantity"), qtyBox),
    alts.length > 1 ? h("label", {}, "Recipe ", sel) : h("span", { class: "muted" }, recipeLabel(rid, true)),
    alts.length > 1 ? h("button", { type: "button", class: "btn", title: "Compare the raw materials needed by each recipe",
      onclick: () => { comparing = !comparing; draw(); } }, "Compare recipes") : null,
    seg,
    copyButton({ label: "Share link", done: "✔ Link copied", cls: "btn",
      title: "Copy a link to this page (item, quantity and recipe) to send to a friend",
      getText: () => location.href, box: (b) => b.closest(".toolbar") }),
    h("button", { type: "button", class: "btn gold", title: "Add this item (with this quantity and recipe) to your project: several items, one shopping list",
      onclick: (e) => {
        const b = e.currentTarget;
        const p = addToProject(loadProject(), key, st.qty, st.recipe);
        if (!p) { b.textContent = "Project full (" + PROJECT_MAX + " items)"; }
        else { saveProject(p); b.textContent = "✔ Added to project"; }
        setTimeout(() => { b.textContent = "+ Add to project"; }, 2000);
      } }, "+ Add to project"),
    h("button", { type: "button", class: "btn danger", title: "Untick everything and clear the numbers", onclick: () => {
      st.owned = {}; st.checked = {}; save(); draw();
    } }, "Reset"),
    info("Tick an item when you have it (or already crafted it): its whole branch turns grey. Or type how many you already have. Everything is saved in this browser only."));

  qty.addEventListener("input", () => { qty.value = qty.value.replace(/[^0-9]/g, "").slice(0, 6); fitQty(); });
  qty.addEventListener("change", () => setQty(qty.value));
  qty.addEventListener("keydown", (e) => {
    if (e.key === "Enter") qty.blur();
    else if (e.key === "ArrowUp" || e.key === "ArrowDown") { e.preventDefault(); setQty(st.qty + (e.key === "ArrowUp" ? 1 : -1)); }
  });
  sel.addEventListener("change", () => { st.recipe[key] = sel.value; save(); draw(); });

  const progressBar = h("div", { class: "progress" }, h("div", { class: "fill" }), h("span", {}));
  const body = h("div", { class: "craft-body" });
  const compareBox = h("div");
  box.append(bar, compareBox, progressBar, body);

  let view = null;   // vue de l'arbre gardée entre deux dessins (zoom et position)
  let comparing = false;   // tableau « Compare recipes » ouvert
  const useRecipe = (r) => { sel.value = r; st.recipe[key] = r; save(); draw(); };

  function draw() {
    const hash = itemHash(data, key, st.qty, recipeFor(data, key, st.recipe));
    if (location.hash !== hash) history.replaceState(null, "", hash);
    seg.querySelectorAll("button").forEach((b) => b.classList.toggle("on", b.dataset.view === st.view));
    const tree = buildTree(data, key, st.qty, st);
    const p = progress(data, key, st.qty, st);
    progressBar.querySelector(".fill").style.width = Math.round(p * 100) + "%";
    progressBar.querySelector("span").textContent = Math.round(p * 100) + "% of raw materials gathered";
    const { raw: left, steps } = pooled(data, tree);
    const main = st.view === "tree" ? treeView(tree, st, save, draw, view) : listView(tree, st, save, draw);
    if (st.view === "tree") view = main.view;
    body.replaceChildren(main.el, sidePanel(left, steps, (byJob) => neededText(data, key, st.qty, left, byJob)));
    compareBox.replaceChildren(comparing ? compareCard(key, st, recipeFor(data, key, st.recipe), useRecipe, () => { comparing = false; draw(); }) : "");
  }
  draw();
  return box;
}

// Tableau « Compare recipes » : coût complet de chaque recette pour la quantité choisie (sans les coches).
function compareCard(key, st, current, use, close) {
  const rows = compareRecipes(data, key, st.qty, st.recipe);
  const total = [data.best[key], ...(data.alts[key] || [])].filter(Boolean).length;
  const ingredients = (rid) => data.recipes[rid].in.map(([k, q]) => q + " " + item(k).n).join(", ");
  const table = h("table", { class: "table compare" },
    h("thead", {}, h("tr", {}, h("th", {}, "Recipe"), h("th", { class: "num" }, "Raw materials"), h("th", { class: "num" }, "Kinds"),
      h("th", { class: "num" }, "Slots"), h("th", { class: "num" }, "Crafts"), h("th", {}, ""))),
    h("tbody", {}, rows.map((r) => {
      const rec = data.recipes[r.rid];
      return h("tr", { class: (r.rid === current ? "in-use" : "") + (r.cheapest ? " cheapest" : "") },
        h("td", {}, h("b", {}, rec.b ? rec.b.n : "By hand"), " ", r.easiest ? h("span", { class: "tag" }, "★ Easiest") : null,
          r.cheapest ? h("span", { class: "tag ok" }, "Cheapest") : null,
          h("div", { class: "muted small" }, ingredients(r.rid) + (rec.oq > 1 ? " → " + rec.oq : ""))),
        h("td", { class: "num" }, fmt(r.units)), h("td", { class: "num" }, fmt(r.kinds)), h("td", { class: "num" }, fmt(r.slots)),
        h("td", { class: "num" }, fmt(r.crafts)),
        h("td", {}, r.rid === current ? h("span", { class: "muted small" }, "In use")
          : h("button", { type: "button", class: "btn small", onclick: () => use(r.rid) }, "Use")));
    })));
  return h("div", { class: "card compare-card" },
    h("h2", { class: "side-head" }, h("span", {}, "Compare recipes ",
      info("Everything needed from raw materials for " + fmt(st.qty) + "× " + item(key).n + ", with each recipe. Your ticks and “have” numbers are not counted. Raw materials: total units to gather or buy. Slots: inventory or cargo slots they take.")),
      h("button", { type: "button", class: "btn small ghost", title: "Close", onclick: close }, "✕")),
    total > rows.length ? h("p", { class: "muted small" }, "First " + rows.length + " of " + total + " recipes.") : null,
    h("div", { class: "scroll-x" }, table));
}

function recipeLabel(rid, isBest) {
  const r = data.recipes[rid];
  if (!r) return "";
  const where = r.b ? r.b.n : "By hand";
  const names = r.in.map(([k, q]) => q + " " + item(k).n).join(", ");
  return (isBest ? "★ Easiest: " : "") + where + " — " + names + (r.oq > 1 ? " → " + r.oq : "");
}

function nodeControls(n, st, save, draw) {
  const it = item(n.key);
  const box = h("input", { type: "checkbox", checked: n.done, disabled: n.done && !n.checked, title: "I have it",
    "aria-label": "I have " + it.n });
  box.addEventListener("change", () => {
    if (box.checked) st.checked[n.path] = true;
    else { delete st.checked[n.path]; if (st.checkedKey) delete st.checkedKey[n.key]; }
    save(); draw();
  });
  const have = h("input", { type: "number", min: 0, class: "have", value: (n.ownHave ?? n.have) || "", placeholder: "have",
    disabled: n.done, title: "How many you already have", "aria-label": "Already have" });
  have.addEventListener("change", () => {
    const v = Math.max(0, Math.floor(Number(have.value) || 0));
    if (v > 0) st.owned[n.path] = v; else delete st.owned[n.path];
    save(); draw();
  });
  return [box, have];
}

function nodeMeta(n) {
  const r = n.recipeId ? data.recipes[n.recipeId] : null;
  if (r) {
    return [r.b ? r.b.n : "By hand", r.s ? r.s[0] + " " + r.s[1] : null, n.crafts ? n.crafts + "× craft" : null].filter(Boolean).join(" · ");
  }
  if (n.cycle) return "Loop: see above";
  const it = item(n.key);
  const s = (data.sources[n.key] || [])[0];
  if (s) return "Gather: " + s.res + (s.tl ? " · " + s.tl[0] + " T" + s.tl[1] : "");
  return originLabel(it);
}

// Vue en arbre : de haut en bas, zoom (molette, boutons), déplacement (glisser), branches repliables.
function treeView(tree, st, save, draw, previous) {
  const W = 190, H = 150, GX = 18, GY = 46;
  const nodes = [];
  const edges = [];
  // Placement : chaque feuille prend une colonne ; un parent est centré sur ses enfants.
  let col = 0;
  (function place(n, depth) {
    const kids = st.collapsed[n.path] ? [] : n.children;
    let x;
    if (kids.length === 0) {
      x = col * (W + GX);
      col++;
    } else {
      const xs = kids.map((c) => place(c, depth + 1));
      x = (xs[0] + xs[xs.length - 1]) / 2;
      kids.forEach((c, i) => edges.push([x, depth, xs[i], depth + 1, c.done]));
    }
    nodes.push({ n, x, y: depth * (H + GY) });
    return x;
  })(tree, 0);
  const width = Math.max(col * (W + GX), W);
  const depthMax = Math.max(...nodes.map((o) => o.y)) + H;

  const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  svg.setAttribute("width", width);
  svg.setAttribute("height", depthMax);
  svg.setAttribute("class", "edges");
  for (const [x1, d1, x2, d2, done] of edges) {
    const y1 = d1 * (H + GY) + H, y2 = d2 * (H + GY);
    const path = document.createElementNS("http://www.w3.org/2000/svg", "path");
    const my = (y1 + y2) / 2;
    path.setAttribute("d", `M${x1 + W / 2},${y1} C${x1 + W / 2},${my} ${x2 + W / 2},${my} ${x2 + W / 2},${y2}`);
    path.setAttribute("class", done ? "edge done" : "edge");
    svg.append(path);
  }

  const canvas = h("div", { class: "canvas", style: `width:${width}px;height:${depthMax}px` }, svg);
  for (const { n, x, y } of nodes) {
    if (n.virtual) {
      canvas.append(h("div", { class: "node project-root", style: `left:${x}px;top:${y}px;width:${W}px;height:${H}px` },
        h("div", { class: "node-top" }, h("span", { class: "ic ic-hand" }, "📋"), h("b", { class: "node-name" }, "My project")),
        h("div", { class: "node-meta" }, n.children.length + (n.children.length === 1 ? " item" : " items"))));
      continue;
    }
    const it = item(n.key);
    const [box, have] = nodeControls(n, st, save, draw);
    const fold = n.children.length ? h("button", { type: "button", class: "fold", title: st.collapsed[n.path] ? "Expand" : "Collapse",
      onclick: () => { if (st.collapsed[n.path]) delete st.collapsed[n.path]; else st.collapsed[n.path] = true; save(); draw(); } },
    st.collapsed[n.path] ? "+" : "−") : null;
    canvas.append(h("div", { class: "node" + (n.done ? " done" : "") + (n.left === 0 && !n.done ? " ok" : ""),
      style: `left:${x}px;top:${y}px;width:${W}px;height:${H}px` },
    h("div", { class: "node-top" }, icon(it.ic, it.n), h("a", { href: link(n.key), class: "node-name", title: it.n }, it.n), tierBadge(it.t)),
    h("div", { class: "node-qty" }, h("b", {}, "×" + fmt(n.need)), n.have && !n.done ? h("span", { class: "muted" }, " (" + fmt(n.left) + " left)") : null),
    h("div", { class: "node-stack muted" }, stackText(it, n.need)),
    h("div", { class: "node-meta" }, nodeMeta(n)),
    h("div", { class: "node-ctl" }, box, have, fold)));
  }

  const viewport = h("div", { class: "viewport" }, canvas);
  const v = previous || { s: 1, x: 0, y: 0, fitted: false };
  const apply = () => { canvas.style.transform = `translate(${v.x}px,${v.y}px) scale(${v.s})`; };
  const zoomAt = (f, cx, cy) => {
    const s = Math.max(0.15, Math.min(2.5, v.s * f));
    v.x = cx - (cx - v.x) * (s / v.s);
    v.y = cy - (cy - v.y) * (s / v.s);
    v.s = s;
    apply();
  };
  const fit = () => {
    const r = viewport.getBoundingClientRect();
    const s = Math.max(0.15, Math.min(1, (r.width - 20) / width, (r.height - 20) / depthMax));
    v.s = s;
    v.x = (r.width - width * s) / 2;
    v.y = 10;
    v.fitted = true;
    apply();
  };
  // Première vue : lisible d'abord (pas plus petit que 60 %), centrée sur l'objet final, en haut.
  const start = () => {
    const r = viewport.getBoundingClientRect();
    const s = Math.max(0.6, Math.min(1, (r.width - 20) / width, (r.height - 20) / depthMax));
    const rootX = nodes[nodes.length - 1].x + W / 2;
    v.s = s;
    v.x = width * s <= r.width ? (r.width - width * s) / 2 : r.width / 2 - rootX * s;
    v.y = 10;
    v.fitted = true;
    apply();
  };
  viewport.addEventListener("wheel", (e) => {
    e.preventDefault();
    const r = viewport.getBoundingClientRect();
    zoomAt(e.deltaY < 0 ? 1.15 : 1 / 1.15, e.clientX - r.left, e.clientY - r.top);
  }, { passive: false });
  // Déplacement à la souris ou au doigt, sauf sur les cases et les champs.
  let drag = null;
  viewport.addEventListener("pointerdown", (e) => {
    if (e.target.closest("input,button,a,select")) return;
    e.preventDefault();
    window.getSelection()?.removeAllRanges();
    drag = { x: e.clientX - v.x, y: e.clientY - v.y };
    viewport.setPointerCapture(e.pointerId);
    viewport.classList.add("dragging");
  });
  viewport.addEventListener("pointermove", (e) => { if (drag) { v.x = e.clientX - drag.x; v.y = e.clientY - drag.y; apply(); } });
  const stop = () => { drag = null; viewport.classList.remove("dragging"); };
  viewport.addEventListener("pointerup", stop);
  viewport.addEventListener("pointercancel", stop);

  const center = () => { const r = viewport.getBoundingClientRect(); return [r.width / 2, r.height / 2]; };
  const zoomBar = h("div", { class: "zoombar" },
    h("button", { type: "button", title: "Zoom in", onclick: () => zoomAt(1.25, ...center()) }, "+"),
    h("button", { type: "button", title: "Zoom out", onclick: () => zoomAt(0.8, ...center()) }, "−"),
    h("button", { type: "button", title: "Fit to screen", onclick: fit }, "Fit"));
  const el = h("div", { class: "tree-wrap" }, viewport, zoomBar);
  if (v.fitted || previous) requestAnimationFrame(apply); else requestAnimationFrame(start);
  return { el, view: v };
}

// Vue en liste (téléphone) : même contenu, en retrait.
function listView(tree, st, save, draw) {
  const ul = h("div", { class: "list" });
  (function walk(n, depth) {
    if (n.virtual) { n.children.forEach((c) => walk(c, depth)); return; }
    const it = item(n.key);
    const [box, have] = nodeControls(n, st, save, draw);
    const folded = st.collapsed[n.path];
    const fold = n.children.length ? h("button", { type: "button", class: "fold",
      onclick: () => { if (folded) delete st.collapsed[n.path]; else st.collapsed[n.path] = true; save(); draw(); } }, folded ? "+" : "−") : h("span", { class: "fold-space" });
    ul.append(h("div", { class: "row" + (n.done ? " done" : ""), style: `--d:${depth}` },
      fold, box, icon(it.ic, it.n),
      h("div", { class: "row-main" },
        h("div", {}, h("b", {}, "×" + fmt(n.need)), " ", h("a", { href: link(n.key) }, it.n), " ", tierBadge(it.t),
          n.have && !n.done ? h("span", { class: "muted" }, " (" + fmt(n.left) + " left)") : null),
        h("div", { class: "muted small" }, [stackText(it, n.need), nodeMeta(n)].filter(Boolean).join(" · "))),
      have));
    if (!folded) n.children.forEach((c) => walk(c, depth + 1));
  })(tree, 0);
  return { el: ul };
}

// Copie dans le presse-papiers ; repli pour les navigateurs sans API (page non sécurisée).
async function copyToClipboard(text) {
  try { await navigator.clipboard.writeText(text); return true; } catch { /* repli ci-dessous */ }
  const ta = h("textarea", { style: "position:fixed;top:0;left:0;opacity:0" });
  ta.value = text;
  document.body.append(ta);
  ta.select();
  let ok = false;
  try { ok = document.execCommand("copy"); } catch { ok = false; }
  ta.remove();
  return ok;
}

// Bouton qui copie un texte ; si le navigateur refuse, le texte s'affiche déjà sélectionné, après box(bouton).
function copyButton({ label, done, cls, title, getText, box }) {
  const b = h("button", { type: "button", class: cls, title }, label);
  b.addEventListener("click", async () => {
    const text = getText();
    const ok = await copyToClipboard(text);
    const where = box(b);
    b.textContent = ok ? done : "Copy it below";
    if (where.nextElementSibling?.classList.contains("copy-box")) where.nextElementSibling.remove();
    if (!ok) {
      const ta = h("textarea", { class: "copy-box", readonly: true, rows: Math.min(12, text.split("\n").length) });
      ta.value = text;
      where.after(ta);
      ta.focus();
      ta.select();
    }
    setTimeout(() => { b.textContent = label; }, 2000);
  });
  return b;
}

function sidePanel(left, steps, getText) {
  return h("div", { class: "side-col" }, needCard(left, getText), orderCard(steps));
}

// « Still needed » : rangé par métier (par défaut, v0.1.9) ou une seule liste, du plus nombreux au moins nombreux.
// Le choix est gardé dans le navigateur ; le texte copié suit le même rangement.
function needCard(left, getText, forced) {
  let byJob = true;
  try { byJob = localStorage.getItem("rr:need-view") !== "all"; } catch { /* stockage interdit : par métier */ }
  if (forced !== undefined) byJob = forced;
  const row = ({ key, left: n }) => {
    const it = item(key);
    const s = (data.sources[key] || [])[0];
    return h("a", { class: "need-row", href: link(key) }, icon(it.ic, it.n),
      h("div", {}, h("b", {}, "×" + fmt(n)), " ", it.n, " ", tierBadge(it.t),
        h("div", { class: "muted small" }, [stackText(it, n), s ? s.res : originLabel(it)].filter(Boolean).join(" · "))));
  };
  const card = h("div", { class: "card side" });
  let content;
  if (!left.length) content = h("p", { class: "done-msg" }, "✔ You have everything!");
  else if (!byJob) content = h("div", { class: "need" }, left.map(row));
  else content = h("div", { class: "need-groups" }, groupNeeded(data, left).map((g) =>
    h("div", { class: "need-group" },
      h("div", { class: "need-group-head" }, h("b", {}, groupTitle(g)),
        h("span", { class: "muted small" }, g.items.length + (g.items.length === 1 ? " item" : " items"))),
      h("div", { class: "need" }, g.items.map(row)))));
  const toggle = h("div", { class: "seg small" }, [["job", "By profession", "Grouped by profession and tool: one gathering trip per tool"],
    ["all", "All", "One list, largest amounts first"]].map(([v, label, title]) =>
    h("button", { type: "button", class: (v === "job") === byJob ? "on" : "", title,
      onclick: () => { try { localStorage.setItem("rr:need-view", v); } catch { /* stockage interdit */ }
        card.replaceWith(needCard(left, getText, v === "job")); } }, label)));
  card.append(h("h2", { class: "side-head" }, "Still needed", copyButton({ label: "Copy", done: "✔ Copied", cls: "btn small",
      title: "Copy the list as text (for Discord)", getText: () => getText(byJob), box: (b) => b.closest("h2") })),
    left.length ? h("div", { class: "order-view" }, toggle) : null, content);
  return card;
}

// « Craft order » : par machine (par défaut) ou une ligne par objet ; le choix est gardé dans le navigateur.
function orderCard(steps, forced) {
  let byMachine = true;
  try { byMachine = localStorage.getItem("rr:order-view") !== "steps"; } catch { /* stockage interdit : par machine */ }
  if (forced !== undefined) byMachine = forced;
  const stepLine = (s, withMachine) => {
    const r = data.recipes[s.recipeId];
    const it = item(s.key);
    return h("li", {}, h("b", {}, s.crafts + "×"), " ", it.n, " ", tierBadge(it.t),
      h("div", { class: "muted small" }, (withMachine ? (r.b ? r.b.n : "By hand") + " · " : "") + "makes " + fmt(s.made)));
  };
  let content;
  if (!steps.length) content = h("p", { class: "muted" }, "Nothing left to craft.");
  else if (!byMachine) content = h("ol", { class: "steps" }, steps.map((s) => stepLine(s, true)));
  else content = h("div", { class: "stations" }, groupByStation(data, steps).map((g, i) =>
    h("div", { class: "station" },
      h("div", { class: "station-head" }, h("span", { class: "station-n" }, String(i + 1)),
        g.station === "hand" ? h("span", { class: "ic station-ic ic-hand", title: "By hand" }, "✋") : icon(g.ic, g.name, "ic station-ic"),
        h("b", {}, g.name),
        g.station === "hand" ? null : tierBadge(g.tier),
        h("span", { class: "muted small" }, g.steps.length + (g.steps.length === 1 ? " item" : " items"))),
      h("ul", { class: "steps station-steps" }, g.steps.map((s) => stepLine(s, false))))));
  const card = h("div", { class: "card side" });
  const toggle = h("div", { class: "seg small" }, [["machine", "By machine", "Do everything you can at one machine before moving to the next"],
    ["steps", "Step by step", "One line per item, in crafting order"]].map(([v, label, title]) =>
    h("button", { class: (v === "machine") === byMachine ? "on" : "", title,
      onclick: () => { try { localStorage.setItem("rr:order-view", v); } catch { /* stockage interdit */ }
        card.replaceWith(v === "steps" ? orderCard(steps, false) : orderCard(steps, true)); } }, label)));
  card.append(h("h2", {}, "Craft order ", info("From raw materials to the final item. By machine: everything you can do at one machine, then the next one. A machine can come back later when an item needs something made elsewhere first.")), h("div", { class: "order-view" }, toggle), content);
  return card;
}

// ---------- Supplies et outils ----------

function pageSupplies() {
  const rows = [...data.supplies];
  const sortBy = { key: "t", dir: 1 };
  const table = h("table", { class: "table" });
  function draw() {
    rows.sort((a, b) => {
      const A = sortBy.key === "v" ? a[1] : sortBy.key === "n" ? item(a[0]).n : item(a[0]).t;
      const B = sortBy.key === "v" ? b[1] : sortBy.key === "n" ? item(b[0]).n : item(b[0]).t;
      return (A > B ? 1 : A < B ? -1 : 0) * sortBy.dir || a[1] - b[1];
    });
    const th = (k, label) => h("th", { onclick: () => { sortBy.dir = sortBy.key === k ? -sortBy.dir : 1; sortBy.key = k; draw(); } },
      label + (sortBy.key === k ? (sortBy.dir > 0 ? " ▲" : " ▼") : ""));
    table.replaceChildren(
      h("thead", {}, h("tr", {}, th("n", "Item"), th("t", "Tier"), th("v", "Supplies"))),
      h("tbody", {}, rows.map(([k, v]) => {
        const it = item(k);
        return h("tr", {}, h("td", {}, h("a", { href: link(k), class: "cell-item" }, icon(it.ic, it.n), it.n)),
          h("td", {}, tierBadge(it.t)), h("td", { class: "num" }, fmt(v)));
      })));
  }
  draw();
  return h("section", {}, h("h1", {}, "Claim supplies ", info("Cargo that refills a claim's supplies, and how many supplies each one gives. Click a column to sort.")), table);
}

// ---------- Demandes bug / idée (DS-001) ----------
// Le texte part au serveur (POST /api/feedback), qui le vérifie et l'enregistre ; rien n'est affiché sur le site.

let lastPage = "#/";   // page d'où vient la demande (ajoutée seule à la demande)

function pageFeedback() {
  const MAX = 2000;
  let kind = null;
  const kindButton = (v, label) => h("button", { type: "button", "data-kind": v, onclick: () => { kind = v; paint(); } }, label);
  const seg = h("div", { class: "seg" }, kindButton("bug", "🐞 Bug"), kindButton("idea", "💡 Idea"));
  const paint = () => seg.querySelectorAll("button").forEach((b) => b.classList.toggle("on", b.dataset.kind === kind));
  const message = h("textarea", { class: "fb-text", maxlength: MAX, rows: 7, "aria-label": "Message",
    placeholder: "What is wrong, or what would you like? Which item, which page?" });
  const count = h("span", { class: "muted small" }, "0 / " + MAX);
  message.addEventListener("input", () => { count.textContent = message.value.length + " / " + MAX; });
  const name = h("input", { type: "text", class: "fb-name", maxlength: 40, autocomplete: "nickname", "aria-label": "Name",
    placeholder: "Your in-game name (optional)" });
  // Piège à robots : champ invisible pour un humain, qui doit rester vide.
  const trap = h("input", { type: "text", name: "website", class: "fb-trap", tabindex: "-1", autocomplete: "off", "aria-hidden": "true" });
  const status = h("p", { class: "fb-status", role: "status" });
  const send = h("button", { type: "button", class: "btn" }, "Send");
  const from = lastPage;

  send.addEventListener("click", async () => {
    const text = message.value.trim();
    if (!kind) { status.textContent = "Choose Bug or Idea."; return; }
    if (text.length < 5) { status.textContent = "Please write a few words."; return; }
    send.disabled = true;
    status.textContent = "Sending…";
    try {
      const r = await fetch("api/feedback", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ type: kind, message: text, name: name.value.trim(), page: from, website: trap.value }),
      });
      const answer = await r.json().catch(() => ({}));
      if (r.ok && answer.ok) {
        form.replaceChildren(h("p", { class: "done-msg" }, "✔ Thank you! Your message has been saved."),
          h("p", {}, h("a", { class: "btn", href: from }, "Back"), " ",
            h("a", { class: "btn ghost", href: "#/feedback", onclick: () => setTimeout(route, 0) }, "Send another one")));
        return;
      }
      status.textContent = answer.error || "Could not send. Please try again later.";
    } catch {
      status.textContent = "Could not send. Check your connection and try again.";
    }
    send.disabled = false;
  });

  const form = h("div", { class: "card fb" },
    h("p", { class: "muted" }, "Found a bug or have an idea for this site? Tell us here. Text only; it is read by Julien."),
    h("div", { class: "fb-row" }, h("span", {}, "Type"), seg),
    message, h("div", { class: "fb-count" }, count),
    name, trap,
    h("div", { class: "fb-row" }, send, status));
  return h("section", {}, h("h1", {}, "Feedback"), form);
}

function pageTools() {
  const groups = new Map();
  for (const [k, it] of Object.entries(data.items)) {
    if (!/ Tool$/.test(it.g) || it.t < 1 || it.o !== "craft") continue;
    const g = it.g.replace(/ Tool$/, "");
    if (!groups.has(g)) groups.set(g, {});
    const byTier = groups.get(g);
    (byTier[it.t] = byTier[it.t] || []).push(k);
  }
  const tiers = Array.from({ length: 10 }, (_, i) => i + 1);
  const cell = (k) => h("a", { href: link(k), title: item(k).n, class: "tool-cell" },
    icon(item(k).ic, item(k).n), h("span", {}, item(k).n.split(" ").slice(-1)[0]));
  const row = ([g, byTier]) => h("tr", {}, h("td", {}, h("b", {}, g)),
    tiers.map((t) => h("td", {}, (byTier[t] || []).map(cell))));
  const table = h("table", { class: "table tools" },
    h("thead", {}, h("tr", {}, h("th", {}, "Profession"), tiers.map((t) => h("th", {}, tierBadge(t))))),
    h("tbody", {}, [...groups.entries()].sort().map(row)));
  return h("section", {}, h("h1", {}, "Tools"), h("div", { class: "scroll-x" }, table));
}

// ---------- Projet à plusieurs objets ----------

function pageProject() {
  const pr = loadProject();
  pr.entries = (pr.entries || []).filter((e) => item(e.key));
  pr.owned = pr.owned || {};
  pr.checked = pr.checked || {};
  pr.recipe = pr.recipe || {};
  pr.collapsed = pr.collapsed || {};
  pr.checkedKey = pr.checkedKey || {};
  pr.ownedKey = pr.ownedKey || {};
  pr.view = pr.view || (window.matchMedia("(max-width: 760px)").matches ? "list" : "tree");
  const save = () => saveProject(pr);
  const wrap = h("section", { class: "item project" },
    h("div", { class: "item-head" }, h("span", { class: "ic big ic-hand" }, "📋"),
      h("div", { class: "item-title" }, h("h1", {}, "My project"),
        h("div", { class: "muted" }, "Several items, one shopping list. Saved in this browser only."))));
  const box = h("div");
  wrap.append(box);
  let view = null;

  // Un chemin « clé/… » appartient à l'objet « clé » : on l'oublie quand l'objet quitte le projet.
  const forget = (key) => ["owned", "checked", "collapsed"].forEach((f) => {
    for (const p of Object.keys(pr[f])) if (p === key || p.startsWith(key + "/")) delete pr[f][p];
  });

  function entryRow(e) {
    const it = item(e.key);
    const setQty = (v) => { e.qty = Math.max(1, Math.min(100000, Math.floor(Number(v) || 1))); save(); draw(); };
    const qty = h("input", { type: "text", inputmode: "numeric", value: e.qty, class: "qty", "aria-label": "Quantity of " + it.n });
    qty.style.width = (String(e.qty).length + 2) + "ch";
    qty.addEventListener("input", () => { qty.value = qty.value.replace(/[^0-9]/g, "").slice(0, 6); qty.style.width = (qty.value.length + 2) + "ch"; });
    qty.addEventListener("change", () => setQty(qty.value));
    qty.addEventListener("keydown", (ev) => { if (ev.key === "Enter") qty.blur(); });
    const step = (d) => h("button", { type: "button", class: "step" + (d < 0 ? " minus" : ""), onclick: () => setQty(e.qty + d) }, (d > 0 ? "+" : "−") + Math.abs(d));
    const alts = [data.best[e.key], ...(data.alts[e.key] || [])].filter(Boolean);
    let recipe = null;
    if (alts.length > 1) {
      const rid = recipeFor(data, e.key, pr.recipe);
      recipe = h("select", { class: "recipe-select", "aria-label": "Recipe for " + it.n },
        alts.slice(0, 12).map((r, i) => h("option", { value: r, selected: r === rid }, recipeLabel(r, i === 0))));
      recipe.addEventListener("change", () => { pr.recipe[e.key] = recipe.value; forget(e.key); save(); draw(); });
    }
    return h("div", { class: "entry" },
      icon(it.ic, it.n),
      h("div", { class: "entry-name" }, h("a", { href: link(e.key) }, it.n), " ", tierBadge(it.t)),
      h("div", { class: "qty-box" }, step(-5), step(-1), qty, step(1), step(5)),
      recipe,
      h("button", { type: "button", class: "btn small ghost", title: "Remove from project", "aria-label": "Remove " + it.n,
        onclick: () => { pr.entries = pr.entries.filter((x) => x !== e); forget(e.key); save(); draw(); } }, "✕"));
  }

  function draw() {
    if (!pr.entries.length) {
      box.replaceChildren(h("div", { class: "card" }, h("p", {}, "Your project is empty."),
        h("p", { class: "muted" }, "Open an item, choose the quantity, then press “+ Add to project”. Add as many items as you like (up to " + PROJECT_MAX + "): the site makes one shopping list and one craft order for all of them.")));
      return;
    }
    const viewButton = (v, label) => h("button", { type: "button", class: pr.view === v ? "on" : "", onclick: () => { pr.view = v; save(); draw(); } }, label);
    const bar = h("div", { class: "toolbar" },
      h("div", { class: "seg" }, viewButton("tree", "Tree"), viewButton("list", "List"),
        h("button", { type: "button", class: pr.view === "grouped" ? "on" : "", title: "Each item once, all branches added together",
          onclick: () => { pr.view = "grouped"; save(); draw(); } }, "Grouped")),
      h("button", { type: "button", class: "btn danger", title: "Untick everything and clear the numbers", onclick: () => {
        pr.owned = {}; pr.checked = {}; pr.checkedKey = {}; pr.ownedKey = {}; save(); draw();
      } }, "Reset"),
      h("button", { type: "button", class: "btn ghost", title: "Remove every item from the project", onclick: () => {
        if (!confirm("Remove every item from your project?")) return;
        pr.entries = []; pr.owned = {}; pr.checked = {}; pr.collapsed = {}; pr.checkedKey = {}; pr.ownedKey = {}; save(); draw();
      } }, "Clear project"),
      info("Tick an item when you have it, or type how many you already have. An item needed by several parts of the project is counted once. Everything is saved in this browser only."));
    const tree = projectTree(data, pr);
    const p = projectProgress(data, pr);
    const progressBar = h("div", { class: "progress" }, h("div", { class: "fill", style: "width:" + Math.round(p * 100) + "%" }),
      h("span", {}, Math.round(p * 100) + "% of raw materials gathered"));
    const { raw: left, steps } = pooled(data, tree);
    const main = pr.view === "tree" ? treeView(tree, pr, save, draw, view)
      : pr.view === "grouped" ? groupedView(pr, save, draw) : listView(tree, pr, save, draw);
    if (pr.view === "tree") view = main.view;
    box.replaceChildren(
      h("div", { class: "card entries" }, h("h2", {}, "Items ", h("span", { class: "muted" }, "(" + pr.entries.length + ")")), pr.entries.map(entryRow)),
      bar, progressBar,
      h("div", { class: "craft-body" }, main.el, sidePanel(left, steps, (byJob) => projectText(data, pr, left, byJob))));
  }
  draw();
  return wrap;
}

// Vue « Grouped » du projet (v0.1.11) : chaque objet une seule fois, quantités de toutes les branches additionnées.
// La coche et « have » valent pour l'objet entier (partout où il apparaît dans l'arbre).
function groupedView(pr, save, draw) {
  const rows = groupedRows(data, pr);
  const row = (r) => {
    const it = item(r.key);
    const own = !!pr.checkedKey[r.key];
    const done = own || r.left === 0;
    const box = h("input", { type: "checkbox", checked: done, disabled: done && !own,
      title: done && !own ? "Already covered (ticked in the tree, or by what you have)" : "I have all of them", "aria-label": "I have all " + it.n });
    box.addEventListener("change", () => { if (box.checked) pr.checkedKey[r.key] = true; else delete pr.checkedKey[r.key]; save(); draw(); });
    const have = h("input", { type: "number", min: 0, class: "have", value: pr.ownedKey[r.key] || "", placeholder: "have",
      disabled: own, title: "How many you already have (for the whole project)", "aria-label": "Already have " + it.n });
    have.addEventListener("change", () => {
      const v = Math.max(0, Math.floor(Number(have.value) || 0));
      if (v > 0) pr.ownedKey[r.key] = v; else delete pr.ownedKey[r.key];
      save(); draw();
    });
    return h("div", { class: "row" + (done ? " done" : ""), style: "--d:0" },
      h("span", { class: "fold-space" }), box, icon(it.ic, it.n),
      h("div", { class: "row-main" },
        h("div", {}, h("b", {}, "×" + fmt(r.total)), " ", h("a", { href: link(r.key) }, it.n), " ", tierBadge(it.t),
          !done && r.left < r.total ? h("span", { class: "muted" }, " (" + fmt(r.left) + " left)") : null),
        h("div", { class: "muted small" }, [stackText(it, r.total),
          nodeMeta({ key: r.key, recipeId: r.recipeId, crafts: r.crafts, cycle: false })].filter(Boolean).join(" · "))),
      have);
  };
  const crafted = rows.filter((r) => !r.raw);
  const raw = rows.filter((r) => r.raw);
  const head = (t, n) => h("div", { class: "group-title" }, t, " ", h("span", { class: "muted small" }, "(" + n + ")"));
  return { el: h("div", { class: "list grouped" },
    crafted.length ? head("To craft", crafted.length) : null, crafted.map(row),
    raw.length ? head("Raw materials", raw.length) : null, raw.map(row)) };
}

// ---------- Navigation ----------

function route() {
  const hash = location.hash || "#/";
  if (hash !== "#/feedback") lastPage = hash;
  updateProjectNav();   // le projet a pu changer dans un autre onglet
  let page;
  const target = parseItemHash(data, hash);
  if (target) page = pageItem(target.key, target);
  else if (hash === "#/supplies") page = pageSupplies();
  else if (hash === "#/tools") page = pageTools();
  else if (hash === "#/feedback") page = pageFeedback();
  else if (hash === "#/project") page = pageProject();
  else page = pageHome();
  app.replaceChildren(page);
  const current = target ? "" : ["#/supplies", "#/tools", "#/feedback", "#/project"].includes(hash) ? hash : "#/";
  for (const a of document.querySelectorAll(".nav a[data-nav]")) {
    const on = a.dataset.nav === current;
    a.classList.toggle("on", on);
    if (on) a.setAttribute("aria-current", "page"); else a.removeAttribute("aria-current");
  }
  const title = target && item(target.key) ? item(target.key).n + " — " : "";
  document.title = (hash === "#/project" ? "My project — " : title) + "Riverwood Recipes";
  window.scrollTo(0, 0);
}

async function start() {
  try {
    const r = await fetch("data.json", { cache: "no-cache" });
    if (!r.ok) throw new Error("HTTP " + r.status);
    data = await r.json();
  } catch (e) {
    app.replaceChildren(h("section", {}, h("h1", {}, "Could not load the recipes"), h("p", { class: "muted" }, String(e))));
    return;
  }
  index = buildIndex(data);
  document.getElementById("version").textContent = "Game data: " + (data.version.updatedAt || "").slice(0, 10);
  searchBox.disabled = false;
  searchBox.placeholder = "Search an item… (press / )";
  window.addEventListener("hashchange", route);
  updateProjectNav();
  route();
}

start();
