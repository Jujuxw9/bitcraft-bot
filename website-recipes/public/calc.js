// Calculs du site des recettes : arbre de fabrication, coches, « j'en ai déjà », reste à récolter, stacks.
// Module sans accès à la page : testé par tests/test_calc.mjs (Node.js).

// Arbre de fabrication d'un objet.
// state : { owned: {chemin: nombre}, checked: {chemin: true}, recipe: {clé: id de recette} }
// Chaque nœud : { key, path, need, have, done, left, recipeId, crafts, perCraft, children, cycle, depth }
//   need : quantité demandée par le parent ; have : déjà possédé ; done : coché (lui ou un parent) ;
//   left : reste à obtenir (0 si coché) ; crafts : nombre de fabrications pour « left ».
// state.checkedKey {clé: true} et state.ownedKey {clé: nombre} : coche et « have » donnés pour un objet entier
// (vue « Grouped » du projet, v0.1.11). La coche vaut pour chaque endroit où l'objet apparaît ; le nombre est réparti
// sur ces endroits dans l'ordre de l'arbre (state._pool : reste à répartir, partagé entre les objets d'un projet).
export function buildTree(data, key, qty, state = {}, maxDepth = 25) {
  const owned = state.owned || {};
  const checked = state.checked || {};
  const checkedKey = state.checkedKey || {};
  const pool = state._pool || { ...(state.ownedKey || {}) };
  const choice = state.recipe || {};

  function node(k, need, path, ancestors, depth, parentDone) {
    const p = path ? path + "/" + k : k;
    const isChecked = !!checked[p] || !!checkedKey[k];
    const done = parentDone || isChecked;
    const ownHave = Math.max(0, Math.floor(Number(owned[p]) || 0));
    let have = ownHave;
    if (!done && pool[k] > 0) {
      const extra = Math.min(pool[k], Math.max(0, need - have));
      have += extra;
      pool[k] -= extra;
    }
    const left = done ? 0 : Math.max(0, need - have);
    const n = { key: k, path: p, need, have, ownHave, done, checked: isChecked, left, recipeId: null, crafts: 0,
      perCraft: 0, children: [], cycle: false, depth };
    const rid = recipeFor(data, k, choice);
    if (!rid) return n;
    if (ancestors.has(k) || depth >= maxDepth) {
      n.cycle = true;
      return n;
    }
    const r = data.recipes[rid];
    n.recipeId = rid;
    n.perCraft = r.oq;
    // Les enfants gardent la quantité totale (pour l'affichage), mais un parent coché les marque faits.
    const craftsTotal = craftsNeeded(done ? need : left, r.oq);
    n.crafts = done ? 0 : craftsNeeded(left, r.oq);
    const next = new Set(ancestors);
    next.add(k);
    for (const [ik, q] of r.in) {
      n.children.push(node(ik, q * craftsTotal, p, next, depth + 1, done));
    }
    return n;
  }

  return node(key, Math.max(0, Math.floor(Number(qty) || 0)), "", new Set(), 0, false);
}

// Recette utilisée pour un objet : choix de l'utilisateur s'il est valable, sinon la plus facile.
export function recipeFor(data, key, choice = {}) {
  const c = choice[key];
  if (c && data.recipes[c] && data.recipes[c].o === key) return c;
  return data.best[key] || null;
}

// Nombre de fabrications pour obtenir au moins `need` unités.
export function craftsNeeded(need, perCraft) {
  if (!(need > 0)) return 0;
  return Math.ceil(need / perCraft - 1e-9);
}

// Totaux mis en commun : un même objet demandé par plusieurs branches est fabriqué en une fois
// (ex. 4 bûches + 6 bûches = 10 bûches = 2 troncs, et pas 1 + 1 tronc par branche puis 4 au total).
// « J'en ai déjà » et les coches sont additionnés par objet. Rend { raw: [{key, left}], steps: [...] }.
export function pooled(data, tree) {
  const recipeOf = new Map();       // clé → recette utilisée dans l'arbre
  const have = new Map();           // clé → quantité déjà possédée (nombres tapés + cases cochées)
  const edges = new Map();          // clé → clés des ingrédients
  (function walk(n, parentDone) {
    if (parentDone) return;
    if (n.virtual) { n.children.forEach((c) => walk(c, false)); return; }
    if (n.checked) have.set(n.key, (have.get(n.key) || 0) + n.need);
    else if (n.have) have.set(n.key, (have.get(n.key) || 0) + n.have);
    if (n.checked) return;
    if (n.recipeId && !n.cycle) {
      recipeOf.set(n.key, n.recipeId);
      const set = edges.get(n.key) || new Set();
      n.children.forEach((c) => set.add(c.key));
      edges.set(n.key, set);
    }
    n.children.forEach((c) => walk(c, false));
  })(tree, false);

  // Ordre : un objet passe après tous ceux qui l'utilisent (parcours en profondeur, ordre inverse).
  const order = [];
  const seen = new Set();
  const onPath = new Set();
  function visit(k) {
    if (seen.has(k) || onPath.has(k)) return;
    onPath.add(k);
    for (const c of edges.get(k) || []) visit(c);
    onPath.delete(k);
    seen.add(k);
    order.push(k);
  }
  const roots = tree.virtual ? tree.children : [tree];
  roots.forEach((r) => visit(r.key));
  order.reverse();

  const demand = new Map();
  roots.forEach((r) => demand.set(r.key, (demand.get(r.key) || 0) + r.need));
  const raw = [];
  const steps = [];
  order.forEach((k, i) => {
    const want = demand.get(k) || 0;
    const left = Math.max(0, want - (have.get(k) || 0));
    if (left <= 0) return;
    const rid = recipeOf.get(k);
    if (!rid) {
      raw.push({ key: k, left });
      return;
    }
    const r = data.recipes[rid];
    const crafts = craftsNeeded(left, r.oq);
    steps.push({ key: k, need: left, crafts, made: crafts * r.oq, recipeId: rid, rank: order.length - i });
    for (const [ik, q] of r.in) demand.set(ik, (demand.get(ik) || 0) + q * crafts);
  });
  raw.sort((a, b) => b.left - a.left);
  steps.sort((a, b) => a.rank - b.rank);
  return { raw, steps };
}

// Ordre de fabrication regroupé par machine (D-090, amélioration 3).
// On fait tout ce qui est possible sur une machine avant d'en changer, sans jamais fabriquer un objet
// avant ses ingrédients. Une machine peut donc revenir plus loin si l'ordre l'impose.
// Rend [{ station: clé, name, tier, ic: image de la machine, steps: [...] }] ; « By hand » pour les recettes sans machine.
export function stationKey(recipe) {
  return recipe && recipe.b ? recipe.b.n + "|" + (recipe.b.t || 0) : "hand";
}

export function groupByStation(data, steps) {
  // Ingrédients à fabriquer avant : seulement ceux placés plus tôt dans l'ordre (le jeu a des boucles,
  // ex. graine ← plante ← graine : la graine se récolte d'abord, la boucle est ignorée comme dans l'arbre).
  // Version rapide (v0.1.8) : même résultat qu'avant, mais calculé en quelques millisecondes au lieu de
  // plusieurs secondes sur les plus gros objets (machine de chaque étape et score des machines calculés une fois).
  const n = steps.length;
  const pos = new Map(steps.map((s, i) => [s.key, i]));
  const station = steps.map((s) => stationKey(data.recipes[s.recipeId]));
  const deps = steps.map((s, i) => data.recipes[s.recipeId].in.map(([k]) => pos.get(k)).filter((j) => j !== undefined && j < i));
  const done = new Uint8Array(n);
  let left = steps.map((_, i) => i);       // déjà dans l'ordre (matières premières d'abord)
  const groups = [];
  const ready = (i) => deps[i].every((j) => done[j]);
  // Toutes les étapes restantes de la machine k deviennent-elles possibles en restant sur k ?
  // Les ingrédients sont toujours plus tôt dans l'ordre : un seul passage suffit.
  const ok = new Uint8Array(n);
  function finishAt(k) {
    ok.set(done);
    for (const i of left) {
      if (station[i] !== k) continue;
      if (!deps[i].every((j) => ok[j])) return false;
      ok[i] = 1;
    }
    return true;
  }
  let current = null;
  while (left.length) {
    const avail = left.filter(ready);
    if (!avail.length) avail.push(left[0]);   // boucle de recettes (ne devrait pas arriver) : on garde l'ordre
    let pick = avail.filter((i) => station[i] === current);
    if (!pick.length) {
      // Nouvelle machine. D'abord une machine qu'on peut terminer d'un coup (on n'y reviendra pas), puis celle
      // qui a le plus d'étapes possibles maintenant ; à égalité, la première dans l'ordre.
      const count = new Map();
      avail.forEach((i) => count.set(station[i], (count.get(station[i]) || 0) + 1));
      const fin = new Map();
      const finishable = (k) => { if (!fin.has(k)) fin.set(k, finishAt(k) ? 1 : 0); return fin.get(k); };
      let best = null;
      for (const i of avail) {
        const k = station[i];
        if (best === null) { best = k; continue; }
        if (k === best) continue;
        const a1 = finishable(k), b1 = finishable(best);
        if (a1 > b1 || (a1 === b1 && count.get(k) > count.get(best))) best = k;
      }
      current = best;
      const r = data.recipes[steps[avail.find((i) => station[i] === best)].recipeId];
      groups.push({ station: best, name: r.b ? r.b.n : "By hand", tier: r.b ? r.b.t || 0 : 0, ic: r.b ? r.b.ic || null : null, steps: [] });
      pick = avail.filter((i) => station[i] === current);
    }
    const g = groups[groups.length - 1];
    for (const i of pick) { g.steps.push(steps[i]); done[i] = 1; }
    left = left.filter((i) => !done[i]);
  }
  return groups;
}

// Stacks : { per: unités par case, stacks: nombre de cases } ; null si le volume est inconnu.
export function stacks(item, count) {
  if (!item || !item.st || !(count > 0)) return null;
  return { per: item.st, stacks: Math.ceil(count / item.st), cargo: item.k === "c" };
}

// Texte des stacks, ex. « 2 stacks of 10 » ou « 3 cargo slots » ; "" si le volume est inconnu.
// Format préparé une fois (toLocaleString refait tout le travail à chaque appel : très lent sur les gros arbres).
const NUM = new Intl.NumberFormat("en-US", { maximumFractionDigits: 2 });
export const fmtNum = (n) => NUM.format(Number(n));
export function stackLabel(item, count) {
  const s = stacks(item, count);
  if (!s) return "";
  if (s.cargo) return s.stacks === 1 ? "1 cargo slot" : fmtNum(s.stacks) + " cargo slots";
  return (s.stacks === 1 ? "1 stack" : fmtNum(s.stacks) + " stacks") + " of " + s.per;
}

// Liste « Still needed » en texte simple, à coller dans Discord (D-090, amélioration 1).
export function neededText(data, key, qty, left, byJob = false) {
  const it = data.items[key];
  return ["Still needed for " + fmtNum(qty) + "x " + it.n + tierText(it) + ":", ...neededLines(data, left, byJob)].join("\n");
}

const tierText = (x) => (x.t > 0 ? " (T" + x.t + ")" : "");

// Lignes « - 4x Objet (T3) · 1 stack of 10 » ; rangées par métier (avec un titre par groupe) si byJob.
function neededLines(data, left, byJob) {
  if (!left.length) return ["- nothing, I have everything!"];
  const line = ({ key: k, left: n }) => {
    const x = data.items[k];
    const st = stackLabel(x, n);
    return "- " + fmtNum(n) + "x " + x.n + tierText(x) + (st ? " · " + st : "");
  };
  if (!byJob) return left.map(line);
  const out = [];
  for (const g of groupNeeded(data, left)) out.push((out.length ? "\n" : "") + "**" + groupTitle(g) + "**", ...g.items.map(line));
  return out;
}

// ---------- « Still needed » rangé par métier (v0.1.9, choisi par Julien le 29/11) ----------
// Une matière récoltée va dans le métier de sa source (Forestry, Mining, Foraging…) avec son outil ;
// sinon : chasse, achat à un marchand, ou autre source. Les groupes ont toujours le même ordre.
const JOB_ORDER = ["Forestry", "Mining", "Foraging", "Fishing", "Hunting", "Scholar", "Taming", "Construction", "Carpentry",
  "By hand", "Bought", "Other"];
export function jobOf(data, key) {
  const it = data.items[key] || {};
  const list = data.sources[key] || [];
  const s = list.find((x) => x.s) || list[0];
  if (s) return { job: s.s ? s.s[0] : "By hand", tool: s.tl ? s.tl[0] : null, toolTier: s.tl ? s.tl[1] || 0 : 0 };
  if (it.o === "hunt") return { job: "Hunting", tool: null, toolTier: 0 };
  if (it.o === "buy") return { job: "Bought", tool: null, toolTier: 0 };
  return { job: "Other", tool: null, toolTier: 0 };
}

// Rend [{ job, tool, toolTier : tier d'outil le plus haut demandé, items: [{ key, left }] }] ; l'ordre des
// matières reste celui de « left » (les plus nombreuses d'abord).
export function groupNeeded(data, left) {
  const groups = new Map();
  for (const x of left) {
    const j = jobOf(data, x.key);
    if (!groups.has(j.job)) groups.set(j.job, { job: j.job, tool: j.tool, toolTier: 0, items: [] });
    const g = groups.get(j.job);
    if (!g.tool && j.tool) g.tool = j.tool;
    if (j.toolTier > g.toolTier) g.toolTier = j.toolTier;
    g.items.push(x);
  }
  // Métier inconnu de la liste : juste avant « By hand ».
  const rank = (job) => { const i = JOB_ORDER.indexOf(job); return i < 0 ? JOB_ORDER.length - 3.5 : i; };
  return [...groups.values()].sort((a, b) => rank(a.job) - rank(b.job) || a.job.localeCompare(b.job));
}

// « Forestry · Axe T3 », « Bought from a traveler », « Other sources ».
export function groupTitle(g) {
  if (g.job === "Bought") return "Bought from a traveler";
  if (g.job === "Other") return "Other sources";
  return g.job + (g.tool ? " · " + g.tool + (g.toolTier ? " T" + g.toolTier : "") : "");
}

// Progression : part des matières premières déjà réunies (0 à 1).
export function progress(data, key, qty, state) {
  const full = pooled(data, buildTree(data, key, qty, { recipe: state.recipe })).raw;
  const now = pooled(data, buildTree(data, key, qty, state)).raw;
  const total = full.reduce((s, x) => s + x.left, 0);
  const left = now.reduce((s, x) => s + x.left, 0);
  return total > 0 ? Math.max(0, Math.min(1, 1 - left / total)) : 1;
}

// ---------- Comparer les recettes (v0.1.10, idée choisie par Julien le 29/11) ----------
// Pour chaque recette proposée (les mêmes 12 que la liste de choix), le coût complet pour la quantité demandée,
// sans tenir compte des coches ni de « have » : matières premières (unités, sortes, cases) et nombre de fabrications.
// Les autres choix de recette de l'arbre sont gardés ; seule la recette de l'objet change.
export const COMPARE_MAX = 12;
export function compareRecipes(data, key, qty, choices = {}) {
  const ids = [data.best[key], ...(data.alts[key] || [])].filter(Boolean).slice(0, COMPARE_MAX);
  const rows = ids.map((rid, i) => {
    const { raw, steps } = pooled(data, buildTree(data, key, qty, { recipe: { ...choices, [key]: rid } }));
    const slots = raw.reduce((s, x) => { const st = stacks(data.items[x.key], x.left); return s + (st ? st.stacks : 0); }, 0);
    return { rid, easiest: i === 0, units: raw.reduce((s, x) => s + x.left, 0), kinds: raw.length, slots,
      crafts: steps.reduce((s, x) => s + x.crafts, 0), cheapest: false };
  });
  const min = Math.min(...rows.map((r) => r.units));
  rows.forEach((r) => { r.cheapest = rows.length > 1 && r.units === min; });
  return rows;
}

// ---------- Projet à plusieurs objets (D-090, amélioration 4) ----------
// project : { entries: [{ key, qty }], recipe: {clé: recette}, owned, checked, ... } gardé dans le navigateur.
export const PROJECT_MAX = 30;

// Ajoute un objet au projet (même objet : quantités additionnées). Les choix de recette de la page de l'objet
// sont repris. Rend le projet modifié, ou null si le projet est plein.
export function addToProject(project, key, qty, recipeChoices = {}) {
  const p = project || {};
  p.entries = Array.isArray(p.entries) ? p.entries : [];
  p.recipe = p.recipe || {};
  const q = Math.max(1, Math.min(100000, Math.floor(Number(qty) || 1)));
  const old = p.entries.find((e) => e.key === key);
  if (old) old.qty = Math.min(100000, old.qty + q);
  else if (p.entries.length >= PROJECT_MAX) return null;
  else p.entries.push({ key, qty: q });
  Object.assign(p.recipe, recipeChoices);
  return p;
}

// Arbre du projet : une racine virtuelle dont chaque enfant est l'arbre d'un objet (chemins « clé/… » propres à chacun).
export function projectTree(data, project, state = project) {
  const entries = ((project && project.entries) || []).filter((e) => data.items[e.key]);
  const shared = { ...state, _pool: { ...(state.ownedKey || {}) } };
  return { key: "#project", virtual: true, path: "", need: 1, have: 0, done: false, checked: false, left: 1,
    recipeId: null, crafts: 0, perCraft: 0, cycle: false, depth: -1,
    children: entries.map((e) => buildTree(data, e.key, e.qty, shared)) };
}

// Vue « Grouped » du projet (v0.1.11, demande de Julien le 29/11) : chaque objet une seule fois, toutes les
// branches additionnées. Du haut vers le bas (objets finaux, puis intermédiaires), puis les matières premières.
// Rend [{ key, total : quantité pour tout le projet sans coches, left : reste, crafts, recipeId, raw }].
export function groupedRows(data, project) {
  const full = pooled(data, projectTree(data, project, { recipe: project.recipe }));
  const now = pooled(data, projectTree(data, project));
  const leftOf = new Map([...now.raw.map((x) => [x.key, x.left]), ...now.steps.map((x) => [x.key, x.need])]);
  const craftsOf = new Map(now.steps.map((x) => [x.key, x.crafts]));
  const crafted = [...full.steps].reverse().map((x) => ({ key: x.key, total: x.need, left: leftOf.get(x.key) || 0,
    crafts: craftsOf.get(x.key) || 0, recipeId: x.recipeId, raw: false }));
  const raw = full.raw.map((x) => ({ key: x.key, total: x.left, left: leftOf.get(x.key) || 0, crafts: 0, recipeId: null, raw: true }));
  return [...crafted, ...raw];
}

export function projectProgress(data, project) {
  const full = pooled(data, projectTree(data, project, { recipe: project.recipe })).raw;
  const now = pooled(data, projectTree(data, project)).raw;
  const total = full.reduce((s, x) => s + x.left, 0);
  const left = now.reduce((s, x) => s + x.left, 0);
  return total > 0 ? Math.max(0, Math.min(1, 1 - left / total)) : 1;
}

// Texte « Still needed » du projet, à coller dans Discord.
export function projectText(data, project, left, byJob = false) {
  const what = ((project && project.entries) || []).filter((e) => data.items[e.key])
    .map((e) => fmtNum(e.qty) + "x " + data.items[e.key].n + tierText(data.items[e.key])).join(", ");
  return ["Still needed for my project (" + what + "):", ...neededLines(data, left, byJob)].join("\n");
}

// ---------- Objets consultés récemment (D-090, amélioration 5) ----------
// Gardés dans le navigateur du visiteur seulement : chacun a son propre historique (Julien, 28/11).
export const RECENT_MAX = 12;

// Met l'objet en tête de l'historique (sans doublon). Une liste abîmée est nettoyée.
export function pushRecent(list, key, now = Date.now()) {
  const clean = (Array.isArray(list) ? list : []).filter((x) => x && typeof x.k === "string" && x.k !== key);
  return [{ k: key, t: now }, ...clean].slice(0, RECENT_MAX);
}

// « 5 min ago », « 3 h ago », « yesterday », « 4 days ago ».
export function agoLabel(t, now = Date.now()) {
  const s = Math.max(0, (now - t) / 1000);
  if (!(s >= 0) || !Number.isFinite(s)) return "";
  if (s < 60) return "just now";
  if (s < 3600) return Math.floor(s / 60) + " min ago";
  if (s < 86400) return Math.floor(s / 3600) + " h ago";
  const d = Math.floor(s / 86400);
  return d === 1 ? "yesterday" : d + " days ago";
}

// ---------- Lien à partager (D-090, amélioration 2) ----------

// Adresse d'une page d'objet : #/item/<clé>?qty=<n>[&recipe=<recette>] (recette seulement si ce n'est pas la plus facile).
export function itemHash(data, key, qty, recipe) {
  let h = "#/item/" + encodeURIComponent(key) + "?qty=" + qty;
  if (recipe && recipe !== data.best[key]) h += "&recipe=" + encodeURIComponent(recipe);
  return h;
}

// Lit une adresse de page d'objet ; qty et recipe valent null s'ils sont absents ou invalides.
export function parseItemHash(data, hash) {
  if (!String(hash || "").startsWith("#/item/")) return null;
  const [path, query = ""] = hash.slice(7).split("?");
  let key;
  try { key = decodeURIComponent(path); } catch { return null; }
  const params = new URLSearchParams(query);
  const n = Math.floor(Number(params.get("qty")));
  const qty = params.has("qty") && n >= 1 ? Math.min(100000, n) : null;
  const r = params.get("recipe");
  const allowed = [data.best[key], ...(data.alts[key] || [])];
  const recipe = r && allowed.includes(r) ? r : null;
  return { key, qty, recipe };
}

// ---------- Recherche tolérante aux fautes ----------

export function normalize(s) {
  return String(s || "").toLowerCase().normalize("NFD").replace(/[̀-ͯ]/g, "")
    .replace(/[^a-z0-9]+/g, " ").trim();
}

// Distance d'édition (lettre en trop, en moins, changée, ou deux lettres inversées), limitée : rend max+1 au-delà.
export function editDistance(a, b, max = 2) {
  if (Math.abs(a.length - b.length) > max) return max + 1;
  let prev2 = null;
  let prev = Array.from({ length: b.length + 1 }, (_, i) => i);
  for (let i = 1; i <= a.length; i++) {
    const cur = [i];
    let rowMin = i;
    for (let j = 1; j <= b.length; j++) {
      let v = Math.min(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + (a[i - 1] === b[j - 1] ? 0 : 1));
      if (prev2 && i > 1 && j > 1 && a[i - 1] === b[j - 2] && a[i - 2] === b[j - 1]) v = Math.min(v, prev2[j - 2] + 1);
      cur.push(v);
      rowMin = Math.min(rowMin, v);
    }
    if (rowMin > max) return max + 1;
    prev2 = prev;
    prev = cur;
  }
  return prev[b.length];
}

// Index de recherche : un tableau d'entrées { key, words, name }.
export function buildIndex(data) {
  return Object.entries(data.items).map(([key, it]) => ({ key, name: normalize(it.n), words: normalize(it.n).split(" ") }));
}

// Recherche : chaque mot tapé doit trouver un mot du nom (début, milieu ou faute légère).
// « t3 » ou « tier 3 » filtre le tier. Rend les clés triées par pertinence.
export function search(data, index, query, limit = 30) {
  let q = normalize(query);
  let tier = null;
  q = q.replace(/\b(?:tier|t)\s?(\d{1,2})\b/, (_, d) => { tier = Number(d); return " "; }).trim();
  const tokens = q.split(" ").filter(Boolean);
  if (tokens.length === 0 && tier === null) return [];
  // Note d'un mot du nom pour un mot tapé : calculée une seule fois par mot différent (beaucoup de noms
  // partagent les mêmes mots), ce qui rend la recherche plusieurs fois plus rapide à chaque lettre tapée.
  const memo = tokens.map(() => new Map());
  const wordScore = (t, w) => {
    if (w === t) return 10;
    if (w.startsWith(t)) return 7;
    if (t.length >= 3 && w.includes(t)) return 4;
    if (t.length >= 4) {
      const max = t.length >= 7 ? 2 : 1;
      const d = editDistance(t, w.slice(0, Math.max(t.length, Math.min(w.length, t.length + 1))), max);
      if (d <= max) return 3 - d;
    }
    return 0;
  };
  const out = [];
  for (const e of index) {
    const it = data.items[e.key];
    if (tier !== null && it.t !== tier) continue;
    let score = 0;
    let ok = true;
    for (let ti = 0; ti < tokens.length; ti++) {
      const t = tokens[ti];
      const m = memo[ti];
      let best = 0;
      for (const w of e.words) {
        let v = m.get(w);
        if (v === undefined) { v = wordScore(t, w); m.set(w, v); }
        if (v > best) best = v;
      }
      if (best === 0) { ok = false; break; }
      score += best;
    }
    if (!ok) continue;
    if (e.name === q) score += 20;
    if (it.o === "craft") score += 2;
    if (it.o === "gather") score += 1;
    out.push({ key: e.key, score, len: e.name.length, t: it.t });
  }
  out.sort((a, b) => b.score - a.score || a.len - b.len || a.t - b.t);
  return out.slice(0, limit).map((x) => x.key);
}
