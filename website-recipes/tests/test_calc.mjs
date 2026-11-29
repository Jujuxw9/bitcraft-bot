// Tests des calculs de la page (arbre, coches, « j'en ai déjà », totaux, stacks, recherche).
//   node --test website-recipes/tests/
// Données inventées pour les cas précis ; données réelles (build/data.json) pour les cas de Julien, si présentes.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { pushRecent, agoLabel, RECENT_MAX, addToProject, projectTree, projectProgress, groupedRows, projectText, PROJECT_MAX, buildTree, pooled, groupByStation, stationKey, stacks, stackLabel, fmtNum, compareRecipes, COMPARE_MAX, neededText, groupNeeded, groupTitle, jobOf, itemHash, parseItemHash, search, buildIndex, craftsNeeded, editDistance, progress } from "../public/calc.js";

// Données inventées : une hache = 1 manche + 2 lingots ; un lingot = 1 minerai + 1 bûche ; un manche = 1 bûche ;
// un tronc donne 6 bûches (recette « split »).
const D = {
  items: {
    axe: { n: "Test Axe", k: "i", t: 3, v: 0, st: null, o: "craft" },
    handle: { n: "Handle", k: "i", t: 1, v: 600, st: 10, o: "craft" },
    ingot: { n: "Test Ingot", k: "i", t: 1, v: 600, st: 10, o: "craft" },
    ore: { n: "Test Ore", k: "c", t: 1, v: 6000, st: 1, o: "gather" },
    log: { n: "Wood Log", k: "i", t: 1, v: 120, st: 50, o: "craft" },
    trunk: { n: "Wood Trunk", k: "c", t: 1, v: 6000, st: 1, o: "gather" },
  },
  recipes: {
    r_axe: { o: "axe", oq: 1, in: [["handle", 1], ["ingot", 2]], b: null },
    r_handle: { o: "handle", oq: 1, in: [["log", 4]], b: null },
    r_ingot: { o: "ingot", oq: 1, in: [["ore", 1], ["log", 1]], b: null },
    r_log: { o: "log", oq: 6, in: [["trunk", 1]], b: null },
    r_ingot2: { o: "ingot", oq: 1, in: [["ore", 5]], b: null },
  },
  best: { axe: "r_axe", handle: "r_handle", ingot: "r_ingot", log: "r_log" },
  alts: { ingot: ["r_ingot2"] },
  sources: {},
};

const rawOf = (res) => Object.fromEntries(res.raw.map((x) => [x.key, x.left]));

test("nombre de fabrications arrondi au-dessus", () => {
  assert.equal(craftsNeeded(0, 6), 0);
  assert.equal(craftsNeeded(1, 6), 1);
  assert.equal(craftsNeeded(6, 6), 1);
  assert.equal(craftsNeeded(7, 6), 2);
});

test("arbre : quantités par branche", () => {
  const t = buildTree(D, "axe", 3);
  assert.equal(t.need, 3);
  const [handle, ingot] = t.children;
  assert.equal(handle.need, 3);
  assert.equal(ingot.need, 6);
  assert.equal(handle.children[0].need, 12);          // 3 manches × 4 bûches
  assert.equal(handle.children[0].children[0].need, 2); // 12 bûches = 2 troncs
});

test("totaux mis en commun : pas de double arrondi", () => {
  // 1 hache : manche 4 bûches + 2 lingots × 1 bûche = 6 bûches = 1 seul tronc (2 si on arrondit par branche).
  const res = pooled(D, buildTree(D, "axe", 1));
  assert.deepEqual(rawOf(res), { trunk: 1, ore: 2 });
  const logStep = res.steps.find((s) => s.key === "log");
  assert.equal(logStep.crafts, 1);
  assert.equal(logStep.made, 6);
});

test("ordre de fabrication : de la matière vers l'objet final", () => {
  const keys = pooled(D, buildTree(D, "axe", 1)).steps.map((s) => s.key);
  assert.ok(keys.indexOf("log") < keys.indexOf("handle"));
  assert.ok(keys.indexOf("log") < keys.indexOf("ingot"));
  assert.equal(keys[keys.length - 1], "axe");
});

test("cocher un objet grise toute sa branche et l'enlève des totaux", () => {
  const t = buildTree(D, "axe", 1, { checked: { "axe/ingot": true } });
  const ingot = t.children[1];
  assert.ok(ingot.done && ingot.checked);
  assert.ok(ingot.children.every((c) => c.done));
  assert.deepEqual(rawOf(pooled(D, t)), { trunk: 1 });
});

test("cocher l'objet final : plus rien à faire", () => {
  const t = buildTree(D, "axe", 2, { checked: { axe: true } });
  const res = pooled(D, t);
  assert.equal(res.raw.length, 0);
  assert.equal(res.steps.length, 0);
});

test("« j'en ai déjà » réduit la branche", () => {
  const t = buildTree(D, "axe", 1, { owned: { "axe/ingot": 1 } });
  assert.equal(t.children[1].left, 1);
  assert.equal(t.children[1].children[0].need, 1);   // 1 seul minerai
  assert.deepEqual(rawOf(pooled(D, t)), { trunk: 1, ore: 1 });
  const all = buildTree(D, "axe", 1, { owned: { "axe/ingot": 5 } });
  assert.equal(all.children[1].left, 0);
});

test("choix d'une autre recette", () => {
  const t = buildTree(D, "axe", 1, { recipe: { ingot: "r_ingot2" } });
  assert.deepEqual(rawOf(pooled(D, t)), { ore: 10, trunk: 1 });
  // Recette inconnue ou d'un autre objet : on revient à la plus facile.
  const bad = buildTree(D, "axe", 1, { recipe: { ingot: "r_axe" } });
  assert.equal(bad.children[1].recipeId, "r_ingot");
});

test("progression de 0 à 100 %", () => {
  assert.equal(progress(D, "axe", 1, {}), 0);
  assert.equal(progress(D, "axe", 1, { checked: { axe: true } }), 1);
  const p = progress(D, "axe", 1, { checked: { "axe/ingot": true } });
  assert.ok(p > 0 && p < 1);
});

test("boucle de recettes : l'arbre s'arrête", () => {
  const L = structuredClone(D);
  L.recipes.r_loop = { o: "ore", oq: 1, in: [["ingot", 1]], b: null };
  L.best.ore = "r_loop";
  const t = buildTree(L, "axe", 1);
  const ore = t.children[1].children[0];
  assert.equal(ore.children[0].key, "ingot");
  assert.ok(ore.children[0].cycle);
  pooled(L, t);   // ne doit pas tourner sans fin
});

test("stacks : inventaire et cargo", () => {
  assert.deepEqual(stacks(D.items.ingot, 25), { per: 10, stacks: 3, cargo: false });
  assert.deepEqual(stacks(D.items.ore, 4), { per: 1, stacks: 4, cargo: true });
  assert.equal(stacks(D.items.axe, 1), null);
  assert.equal(stacks(D.items.ingot, 0), null);
});

test("recherche tolérante aux fautes", () => {
  const idx = buildIndex(D);
  assert.equal(search(D, idx, "axe")[0], "axe");
  assert.equal(search(D, idx, "ingto")[0], "ingot");      // faute de frappe
  assert.equal(search(D, idx, "wood tr")[0], "trunk");
  assert.deepEqual(search(D, idx, "t3"), ["axe"]);         // filtre par tier
  assert.deepEqual(search(D, idx, "zzzz"), []);
  assert.equal(editDistance("trunk", "trnuk"), 1);   // deux lettres inversées = une faute
  assert.equal(editDistance("plank", "plnak"), 1);
  assert.equal(editDistance("axe", "axxe"), 1);
});

// ---------- Cas réels de Julien (données du jeu) ----------
const here = path.dirname(fileURLToPath(import.meta.url));
const dataFile = path.join(here, "..", "build", "data.json");
const real = existsSync(dataFile) ? JSON.parse(readFileSync(dataFile, "utf8")) : null;
const key = (name) => Object.keys(real.items).find((k) => real.items[k].n === name);
const name = (k) => real.items[k].n;

test("réel — cas 1 : hache T3 (Emarium Axe)", { skip: !real }, () => {
  const k = key("Emarium Axe");
  const r = real.recipes[real.best[k]];
  const ins = r.in.map(([i]) => name(i));
  assert.ok(ins.includes("Pyrelite Axe") && ins.includes("Emarium Ingot"));
  assert.match(r.b.n, /Smithing Station/);
  const res = pooled(real, buildTree(real, k, 1));
  const raws = res.raw.map((x) => name(x.key));
  assert.ok(raws.includes("Emarium Ore Chunk"));
  assert.ok(raws.includes("Metalworking Flux"));
  assert.ok(!raws.some((n) => /Pirate/.test(n)), "pas de butin rare dans le chemin le plus facile");
});

test("réel — totaux : les troncs T3 sont mis en commun", { skip: !real }, () => {
  const k = key("Emarium Axe");
  const tree = buildTree(real, k, 1);
  let perBranch = 0;
  (function walk(n) { if (n.key === key("Sturdy Wood Trunk")) perBranch += n.need; n.children.forEach(walk); })(tree);
  const pooledTrunks = pooled(real, tree).raw.find((x) => x.key === key("Sturdy Wood Trunk")).left;
  assert.ok(pooledTrunks <= perBranch);
  assert.ok(pooledTrunks >= 1);
});

test("réel — cas 3 : machette T5 sans recette d'amélioration", { skip: !real }, () => {
  const k = key("Luminite Machete");
  const total = pooled(real, buildTree(real, k, 1)).raw.reduce((s, x) => s + x.left, 0);
  assert.ok(total < 2000, "total raisonnable (un autre site en trouvait 591 267) : " + total);
});

test("réel — cas 2 : supplies du claim", { skip: !real }, () => {
  assert.equal(real.supplies.length, 64);
  const timber = real.supplies.find(([k]) => name(k) === "Sturdy Timber");
  assert.equal(timber[1], 340);
});

test("réel — cas 5 : d'où viennent les troncs", { skip: !real }, () => {
  const src = real.sources[key("Sturdy Wood Trunk")];
  assert.ok(src.some((s) => s.fd && /Tree|Stump/.test(s.res) && s.tl && s.tl[0] === "Axe"));
});

test("réel — recherche", { skip: !real }, () => {
  const idx = buildIndex(real);
  assert.equal(name(search(real, idx, "emarium axe")[0]), "Emarium Axe");
  assert.equal(name(search(real, idx, "emarum axe")[0]), "Emarium Axe");
  assert.ok(search(real, idx, "trunk").map(name).includes("Sturdy Wood Trunk"));
  assert.ok(search(real, idx, "axe t3").map(name).includes("Emarium Axe"));
});

test("texte des stacks : inventaire, cargo, volume inconnu", () => {
  assert.equal(stackLabel(D.items.log, 120), "3 stacks of 50");
  assert.equal(stackLabel(D.items.log, 10), "1 stack of 50");
  assert.equal(stackLabel(D.items.ore, 1), "1 cargo slot");
  assert.equal(stackLabel(D.items.ore, 4), "4 cargo slots");
  assert.equal(stackLabel(D.items.axe, 3), "");
});

test("liste à copier : titre, une ligne par matière, cas « tout est là »", () => {
  const { raw } = pooled(D, buildTree(D, "axe", 2, {}));
  const txt = neededText(D, "axe", 2, raw);
  const lines = txt.split("\n");
  assert.equal(lines[0], "Still needed for 2x Test Axe (T3):");
  assert.equal(lines.length, 1 + raw.length);
  assert.ok(lines.includes("- 4x Test Ore (T1) · 4 cargo slots"));
  assert.ok(lines.every((l, i) => i === 0 || l.startsWith("- ")));
  assert.equal(neededText(D, "axe", 1, []), "Still needed for 1x Test Axe (T3):\n- nothing, I have everything!");
});

test("lien à partager : adresse écrite puis relue", () => {
  assert.equal(itemHash(D, "ingot", 5, "r_ingot"), "#/item/ingot?qty=5");
  assert.equal(itemHash(D, "ingot", 5, "r_ingot2"), "#/item/ingot?qty=5&recipe=r_ingot2");
  assert.deepEqual(parseItemHash(D, "#/item/ingot?qty=5&recipe=r_ingot2"), { key: "ingot", qty: 5, recipe: "r_ingot2" });
  assert.deepEqual(parseItemHash(D, "#/item/ingot"), { key: "ingot", qty: null, recipe: null });
  assert.equal(parseItemHash(D, "#/supplies"), null);
});

test("lien à partager : valeurs invalides ignorées", () => {
  assert.equal(parseItemHash(D, "#/item/ingot?qty=0").qty, null);
  assert.equal(parseItemHash(D, "#/item/ingot?qty=abc").qty, null);
  assert.equal(parseItemHash(D, "#/item/ingot?qty=999999999").qty, 100000);
  assert.equal(parseItemHash(D, "#/item/ingot?qty=2.7").qty, 2);
  assert.equal(parseItemHash(D, "#/item/ingot?recipe=r_axe").recipe, null);   // recette d'un autre objet
  assert.equal(parseItemHash(D, "#/item/%E0%A4%A"), null);  // adresse cassée
});

// ---- Ordre de fabrication regroupé par machine (v0.1.5)
// Mêmes recettes que D, avec des machines : bûches à la scie, manche et hache à l'établi, lingot au four.
const M = structuredClone(D);
M.recipes.r_log.b = { n: "Saw", t: 1 };
M.recipes.r_handle.b = { n: "Workbench", t: 1 };
M.recipes.r_axe.b = { n: "Workbench", t: 1 };
M.recipes.r_ingot.b = { n: "Furnace", t: 1 };

const groupsOf = (data, tree) => groupByStation(data, pooled(data, tree).steps).map((g) => g.name + ":" + g.steps.map((s) => s.key).join(","));

test("par machine : une machine terminée d'un coup passe avant une machine où il faudrait revenir", () => {
  // Établi en dernier : manche et hache ensemble, au lieu d'établi → four → établi.
  assert.deepEqual(groupsOf(M, buildTree(M, "axe", 1)), ["Saw:log", "Furnace:ingot", "Workbench:handle,axe"]);
});

test("par machine : jamais un objet avant ses ingrédients, aucune étape perdue ni doublée", () => {
  const steps = pooled(M, buildTree(M, "axe", 3)).steps;
  const flat = groupByStation(M, steps).flatMap((g) => g.steps);
  assert.equal(flat.length, steps.length);
  assert.deepEqual(new Set(flat.map((s) => s.key)), new Set(steps.map((s) => s.key)));
  const pos = new Map(flat.map((s, i) => [s.key, i]));
  for (const s of flat) for (const [k] of M.recipes[s.recipeId].in) if (pos.has(k)) assert.ok(pos.get(k) < pos.get(s.key), k + " avant " + s.key);
});

test("par machine : une machine revient quand l'ordre l'impose", () => {
  const R = structuredClone(M);
  R.recipes.r_handle.b = { n: "Furnace", t: 1 };   // manche au four : four (lingot + manche) puis établi (hache)
  R.recipes.r_log.b = { n: "Workbench", t: 1 };    // bûches à l'établi : établi → four → établi
  assert.deepEqual(groupsOf(R, buildTree(R, "axe", 1)), ["Workbench:log", "Furnace:handle,ingot", "Workbench:axe"]);
});

test("par machine : sans machine = « By hand », même nom mais tier différent = deux machines", () => {
  assert.equal(stationKey(D.recipes.r_axe), "hand");
  assert.deepEqual(groupsOf(D, buildTree(D, "axe", 1)), ["By hand:log,handle,ingot,axe"]);
  assert.notEqual(stationKey({ b: { n: "Workbench", t: 1 } }), stationKey({ b: { n: "Workbench", t: 2 } }));
  assert.deepEqual(groupByStation(M, []), []);
});

test("par machine, données réelles : ordre respecté et moins de changements de machine", { skip: !real }, () => {
  let flatSwitches = 0, groupSwitches = 0, n = 0;
  for (const k of Object.keys(real.best).filter((_, i) => i % 4 === 0)) {   // un objet sur 4 : test rapide
    const steps = pooled(real, buildTree(real, k, 1)).steps;
    if (steps.length < 2) continue;
    const groups = groupByStation(real, steps);
    const flat = groups.flatMap((g) => g.steps);
    assert.equal(flat.length, steps.length, k);
    const pos = new Map(flat.map((s, i) => [s.key, i]));
    const before = new Map(steps.map((s, i) => [s.key, i]));   // boucles du jeu (graine ← plante) : ignorées comme dans la liste
    for (const s of flat) for (const [ik] of real.recipes[s.recipeId].in)
      if (before.has(ik) && before.get(ik) < before.get(s.key)) assert.ok(pos.get(ik) < pos.get(s.key), k + " : " + ik);
    for (let i = 1; i < steps.length; i++) if (stationKey(real.recipes[steps[i].recipeId]) !== stationKey(real.recipes[steps[i - 1].recipeId])) flatSwitches++;
    groupSwitches += groups.length - 1;
    n++;
  }
  assert.ok(n > 100, String(n));
  assert.ok(groupSwitches <= flatSwitches, groupSwitches + " > " + flatSwitches);
  console.log("objets :", n, "· changements de machine, liste :", flatSwitches, "→ par machine :", groupSwitches);
});

// ---- Projet à plusieurs objets et image des machines (v0.1.6)
test("projet : même objet ajouté deux fois = quantités additionnées, recettes reprises, limite de 30", () => {
  let p = addToProject(null, "axe", 2, {});
  p = addToProject(p, "axe", 3, { ingot: "r_ingot2" });
  assert.deepEqual(p.entries, [{ key: "axe", qty: 5 }]);
  assert.equal(p.recipe.ingot, "r_ingot2");
  p = addToProject(p, "handle", "abc");                 // quantité illisible → 1
  assert.equal(p.entries[1].qty, 1);
  const full = { entries: Array.from({ length: PROJECT_MAX }, (_, i) => ({ key: "k" + i, qty: 1 })) };
  assert.equal(addToProject(full, "axe", 1), null);
  assert.ok(addToProject(full, "k3", 1));               // objet déjà là : toujours permis
});

test("projet : totaux mis en commun entre les objets", () => {
  // 1 hache (1 manche + 2 lingots) + 2 manches : 3 manches et 2 lingots, bûches mises en commun.
  const p = { entries: [{ key: "axe", qty: 1 }, { key: "handle", qty: 2 }], recipe: {} };
  const res = pooled(D, projectTree(D, p));
  const handle = res.steps.find((s) => s.key === "handle");
  assert.equal(handle.crafts, 3);
  // bûches : 3 manches × 4 + 2 lingots × 1 = 14 → 3 troncs (et pas 1 + 2 = 3 par hasard : on vérifie le total)
  assert.deepEqual(rawOf(res), { trunk: 3, ore: 2 });
  // un seul objet dans le projet = même résultat que sa page
  const one = pooled(D, projectTree(D, { entries: [{ key: "axe", qty: 2 }] }));
  assert.deepEqual(rawOf(one), rawOf(pooled(D, buildTree(D, "axe", 2))));
});

test("projet : coches et « have » propres à chaque objet, progression", () => {
  const p = { entries: [{ key: "axe", qty: 1 }, { key: "handle", qty: 2 }], recipe: {}, checked: { "axe/handle": true }, owned: {} };
  const res = pooled(D, projectTree(D, p));
  assert.equal(res.steps.find((s) => s.key === "handle").crafts, 2);   // le manche de la hache est coché, pas les 2 autres
  assert.ok(projectProgress(D, p) > 0 && projectProgress(D, p) < 1);
  assert.equal(projectProgress(D, { entries: [{ key: "axe", qty: 1 }], checked: { axe: true } }), 1);
});

test("projet : choix de recette, objet inconnu ignoré, projet vide", () => {
  const p = { entries: [{ key: "ingot", qty: 1 }, { key: "nope", qty: 4 }], recipe: { ingot: "r_ingot2" } };
  assert.deepEqual(rawOf(pooled(D, projectTree(D, p))), { ore: 5 });
  const empty = pooled(D, projectTree(D, { entries: [] }));
  assert.deepEqual(empty, { raw: [], steps: [] });
});

test("projet : texte à copier", () => {
  const p = { entries: [{ key: "axe", qty: 1 }, { key: "handle", qty: 2 }] };
  const left = pooled(D, projectTree(D, p)).raw;
  const t = projectText(D, p, left).split("\n");
  assert.equal(t[0], "Still needed for my project (1x Test Axe (T3), 2x Handle (T1)):");
  assert.ok(t.includes("- 3x Wood Trunk (T1) · 3 cargo slots"));
  assert.equal(projectText(D, p, []).split("\n")[1], "- nothing, I have everything!");
});

test("par machine : l'image de la machine est rendue", () => {
  const I = structuredClone(M);
  I.recipes.r_log.b.ic = "GeneratedIcons/Saw";
  const g = groupByStation(I, pooled(I, buildTree(I, "axe", 1)).steps);
  assert.equal(g[0].ic, "GeneratedIcons/Saw");
  assert.equal(g[1].ic, null);
  assert.equal(groupByStation(D, pooled(D, buildTree(D, "axe", 1)).steps)[0].ic, null);
});

test("réel : toutes les machines des recettes ont une image", { skip: !real }, () => {
  const none = new Set();
  for (const r of Object.values(real.recipes)) if (r.b && !r.b.ic) none.add(r.b.n);
  console.log("machines sans image :", [...none].join(", ") || "aucune");
  assert.ok(none.size <= 5, [...none].join(", "));
});

// ---- Objets consultés récemment (v0.1.7)
test("récents : en tête, sans doublon, 12 au plus, liste abîmée nettoyée", () => {
  let l = pushRecent(null, "axe", 1);
  l = pushRecent(l, "ore", 2);
  l = pushRecent(l, "axe", 3);
  assert.deepEqual(l, [{ k: "axe", t: 3 }, { k: "ore", t: 2 }]);
  for (let i = 0; i < 20; i++) l = pushRecent(l, "k" + i, 10 + i);
  assert.equal(l.length, RECENT_MAX);
  assert.equal(l[0].k, "k19");
  assert.deepEqual(pushRecent([null, 5, { k: 7 }, { k: "ore", t: 1 }], "axe", 9), [{ k: "axe", t: 9 }, { k: "ore", t: 1 }]);
  assert.deepEqual(pushRecent("abîmé", "axe", 9), [{ k: "axe", t: 9 }]);
});

test("récents : durée lisible", () => {
  const now = 10 * 86400000;
  assert.equal(agoLabel(now - 5000, now), "just now");
  assert.equal(agoLabel(now - 5 * 60000, now), "5 min ago");
  assert.equal(agoLabel(now - 3 * 3600000, now), "3 h ago");
  assert.equal(agoLabel(now - 30 * 3600000, now), "yesterday");
  assert.equal(agoLabel(now - 4 * 86400000, now), "4 days ago");
  assert.equal(agoLabel(now + 60000, now), "just now");   // horloge en avance : pas de valeur négative
});

test("nombres : même texte qu'avant (« 1,234.5 »)", () => {
  for (const v of [0, 1, 1.5, 2.345, 1234, 1234567.891, -3, "12"]) {
    assert.equal(fmtNum(v), Number(v).toLocaleString("en-US", { maximumFractionDigits: 2 }));
  }
});

test("fluidité : ordre par machine rapide sur le plus gros objet du jeu", { skip: !real }, () => {
  // Avant la v0.1.8 : 2 à 3,5 secondes (page figée à chaque coche). Maintenant : quelques dizaines de ms.
  const k = Object.keys(real.items).find((x) => real.items[x].n === "Flawless Settlement Research");
  const { steps } = pooled(real, buildTree(real, k, 1));
  const t = performance.now();
  const groups = groupByStation(real, steps);
  assert.ok(performance.now() - t < 400, "trop lent");
  assert.equal(groups.reduce((s, g) => s + g.steps.length, 0), steps.length);
});

test("fluidité : recherche rapide", { skip: !real }, () => {
  const idx = buildIndex(real);
  const t = performance.now();
  for (const q of ["emarium axe", "plnak", "settlement research", "a"]) search(real, idx, q, 12);
  assert.ok(performance.now() - t < 200, "trop lente");
});

test("« Still needed » par métier : groupes, outil le plus haut, ordre fixe, texte copié", () => {
  const J = {
    items: {
      log: { n: "Log", t: 3, st: 10, o: "gather" }, log1: { n: "Old Log", t: 1, st: 10, o: "gather" },
      ore: { n: "Ore", t: 2, st: 10, o: "gather" }, salt: { n: "Salt", t: 1, st: 10, o: "buy" },
      deer: { n: "Deer", t: 1, st: 1, o: "hunt" }, gem: { n: "Gem", t: 1, st: 10, o: "other" },
      weed: { n: "Weed", t: 1, st: 10, o: "gather" },
    },
    sources: {
      log: [{ res: "Spruce", s: ["Forestry", 30], tl: ["Axe", 3] }],
      log1: [{ res: "Oak", s: ["Forestry", 1], tl: ["Axe", 1] }],
      ore: [{ res: "Vein", s: ["Mining", 20], tl: ["Pickaxe", 2] }],
      weed: [{ res: "Plant" }, { res: "Bush", s: ["Foraging", 1], tl: ["Machete", 1] }],   // la source avec un métier passe d'abord
    },
  };
  const left = [{ key: "gem", left: 9 }, { key: "salt", left: 8 }, { key: "log1", left: 7 }, { key: "deer", left: 6 },
    { key: "ore", left: 5 }, { key: "log", left: 4 }, { key: "weed", left: 3 }];
  const g = groupNeeded(J, left);
  assert.deepEqual(g.map((x) => x.job), ["Forestry", "Mining", "Foraging", "Hunting", "Bought", "Other"]);
  assert.deepEqual(g[0].items.map((x) => x.key), ["log1", "log"]);            // ordre de « left » gardé
  assert.equal(groupTitle(g[0]), "Forestry · Axe T3");                         // outil du tier le plus haut
  assert.deepEqual(g.slice(3).map(groupTitle), ["Hunting", "Bought from a traveler", "Other sources"]);
  assert.equal(jobOf(J, "weed").job, "Foraging");
  assert.equal(g.reduce((s, x) => s + x.items.length, 0), left.length);       // aucune matière perdue
  const D2 = { ...J, items: { ...J.items, axe: { n: "Test Axe", t: 3 } } };
  const txt = neededText(D2, "axe", 1, left, true).split("\n");
  assert.equal(txt[1], "**Forestry · Axe T3**");
  assert.ok(txt.includes("**Bought from a traveler**"));
  assert.equal(txt.filter((l) => l.startsWith("- ")).length, left.length);
  assert.equal(neededText(D2, "axe", 1, left).split("\n").length, 1 + left.length);   // sans rangement : comme avant
});

test("« Still needed » par métier sur les vraies données : rien de perdu, Emarium Axe", { skip: !real }, () => {
  const keys = Object.keys(real.best).filter((_, i) => i % 7 === 0);
  for (const k of keys) {
    const { raw } = pooled(real, buildTree(real, k, 3));
    const g = groupNeeded(real, raw);
    assert.equal(g.reduce((s, x) => s + x.items.length, 0), raw.length, real.items[k].n);
  }
  const ax = Object.keys(real.items).find((x) => real.items[x].n === "Emarium Axe");
  const titles = groupNeeded(real, pooled(real, buildTree(real, ax, 1)).raw).map(groupTitle);
  assert.deepEqual(titles.slice(0, 3), ["Forestry · Axe T3", "Mining · Pickaxe T3", "Foraging · Machete T3"]);
});

test("comparer les recettes : coût complet de chaque recette, la moins chère marquée", () => {
  // Lingot : r_ingot = 1 minerai + 1 bûche ; r_ingot2 = 5 minerais.
  const rows = compareRecipes(D, "ingot", 2, {});
  assert.deepEqual(rows.map((r) => r.rid), ["r_ingot", "r_ingot2"]);
  assert.equal(rows[0].easiest, true);
  assert.equal(rows[0].units, 2 + 1);          // 2 minerais + 1 tronc (2 bûches = 1 tronc)
  assert.equal(rows[0].kinds, 2);
  assert.equal(rows[0].crafts, 2 + 1);         // 2 lingots + 1 découpe de tronc
  assert.equal(rows[1].units, 10);
  assert.equal(rows[1].crafts, 2);
  assert.deepEqual(rows.map((r) => r.cheapest), [true, false]);
  // Les coches et « have » ne changent pas la comparaison ; un objet sans autre recette : une ligne, pas « cheapest ».
  assert.deepEqual(compareRecipes(D, "ingot", 2, {}), rows);
  const one = compareRecipes(D, "handle", 1, {});
  assert.equal(one.length, 1);
  assert.equal(one[0].cheapest, false);
});

test("comparer les recettes sur les vraies données : 12 au plus, chiffres cohérents", { skip: !real }, () => {
  const many = Object.keys(real.alts).filter((k) => real.alts[k].length >= 2).slice(0, 60);
  for (const k of many) {
    const rows = compareRecipes(real, k, 3, {});
    assert.ok(rows.length >= 2 && rows.length <= COMPARE_MAX, real.items[k].n);
    assert.ok(rows.some((r) => r.cheapest));
    const min = Math.min(...rows.map((r) => r.units));
    assert.ok(rows.every((r) => r.cheapest === (r.units === min) && r.units >= 0 && r.kinds >= 0));
  }
});

test("projet « Grouped » : chaque objet une fois, branches additionnées, coche et have par objet", () => {
  const pr = { entries: [{ key: "axe", qty: 2 }, { key: "handle", qty: 1 }], recipe: {}, owned: {}, checked: {} };
  const rows = groupedRows(D, pr);
  const by = Object.fromEntries(rows.map((r) => [r.key, r]));
  assert.equal(rows.length, new Set(rows.map((r) => r.key)).size);
  assert.equal(by.handle.total, 3);           // 2 pour les haches + 1 demandé
  assert.equal(by.log.total, 16);             // 2×4 + 4×1 + 1×4
  assert.equal(by.trunk.total, 3);
  assert.deepEqual(rows.map((r) => r.raw), [false, false, false, false, true, true]);
  assert.equal(rows[0].key, "axe");
  // Coche de l'objet entier : plus de bûches ni de troncs à faire
  pr.checkedKey = { log: true };
  const t = Object.fromEntries(groupedRows(D, pr).map((r) => [r.key, r]));
  assert.equal(t.log.left, 0);
  assert.equal(t.trunk.left, 0);
  assert.equal(t.ore.left, 4);
  assert.ok(projectTree(D, pr).children.every((c) => !JSON.stringify(c).includes('"key":"log","path":"x"')));
  // « have » pour tout le projet : réparti sur les branches, total juste
  pr.checkedKey = {};
  pr.ownedKey = { log: 10 };
  const o = Object.fromEntries(groupedRows(D, pr).map((r) => [r.key, r]));
  assert.equal(o.log.left, 6);
  assert.equal(o.trunk.left, 1);
  assert.deepEqual(rawOf(pooled(D, projectTree(D, pr))), { trunk: 1, ore: 4 });
  assert.ok(projectProgress(D, pr) > 0);
});

test("projet « Grouped » sur les vraies données : outils Pyrelite, mêmes totaux que la liste", { skip: !real }, () => {
  const names = ["Pyrelite Saw", "Pyrelite Machete", "Pyrelite Pickaxe", "Pyrelite Axe"];
  const pr = { entries: names.map((n) => ({ key: key(n), qty: 2 })), recipe: {}, owned: {}, checked: {} };
  const rows = groupedRows(real, pr);
  assert.equal(rows.length, new Set(rows.map((r) => r.key)).size);
  const ingot = rows.find((r) => name(r.key) === "Ferralith Ingot");
  assert.ok(ingot && ingot.total > 0);
  const { raw } = pooled(real, projectTree(real, pr));
  assert.deepEqual(rows.filter((r) => r.raw).map((r) => [r.key, r.total]), raw.map((x) => [x.key, x.left]));
});
