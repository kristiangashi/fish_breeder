// Runs the balance console's simulator without a browser, on water-redesign scenarios, with the new rules and with
// the five redesign sections removed (old rules), for comparison.
//   node sim-headless.js <full balance json> [results.json]
// The balance json must be the game's full balance (every section filled in), e.g. the console's Raw JSON copy
// while the game runs. The committed Assets/Resources/Balance/balance.json is older and lacks sections.
const fs = require("fs"), vm = require("vm");
const html = fs.readFileSync(require("path").join(__dirname, "index.html"), "utf8");
const src = html.split(/^<script[^>]*>$/m)[1].split(/^<\/script>$/m)[0];
const noop = () => {};
const fakeNode = () => new Proxy(function () {}, { get: (t, k) => (k === Symbol.toPrimitive ? () => "" : fakeNode()), apply: () => fakeNode(), set: () => true });
const ctx = {
  console, setTimeout, clearTimeout, setInterval: noop, Math, JSON, Date, Promise, Map, Set, Object, Array, Number, String, Boolean, Symbol, Error, RegExp, parseInt, parseFloat, isNaN, Infinity, NaN,
  performance: { now: () => Date.now() }, localStorage: { getItem: () => null, setItem: noop },
  document: fakeNode(), window: fakeNode(), location: { search: "", hash: "" }, navigator: {}, addEventListener: noop,
  MutationObserver: class { observe() {} disconnect() {} }, ResizeObserver: class { observe() {} disconnect() {} }, IntersectionObserver: class { observe() {} },
  fetch: () => new Promise(noop), alert: noop, confirm: () => false, requestAnimationFrame: noop, getComputedStyle: () => ({}),
};
vm.createContext(ctx);
try { vm.runInContext(src + "\n;globalThis.__api = { simulate, runSimulation, simDefaultTank, setData: (d) => { data = d; } };", ctx); }
catch (e) { console.error("load error:", e.message); }
const api = ctx.__api;

const FULL = JSON.parse(fs.readFileSync(process.argv[2], "utf8")); api.setData(FULL);
const OLD = JSON.parse(JSON.stringify(FULL)); for (const k of ["nitrogen", "tankRoles", "breedingOdds", "breederGear", "livingPlants"]) delete OLD[k];
const T = (o) => Object.assign(api.simDefaultTank(), { heater: 0, decorations: 4 }, o);
const fish = (species, count, stage = 2) => ({ species, count, stage });
const ALLGEAR = "IntakeGuard,SpongeFilter,SpawningMop,BreedingBox,Hatchery,DripChanger";
const scenarios = [
  ["A. New For sale tank, no filter, 6 Commons (day 1 player)", { level: 1, tanks: [T({ role: 0, filter: -1, fish: [fish("ZebraDanio", 6)] })] }],
  ["B. New For sale tank, sponge filter, 6 Commons", { level: 2, tanks: [T({ role: 0, filter: 0, fish: [fish("ZebraDanio", 6)] })] }],
  ["C. Restock: cycled sponge tank jumps from 6 to 16 Commons", { level: 3, tanks: [T({ role: 0, filter: 0, cycled: true, fish: [fish("ZebraDanio", 16)] })] }],
  ["D. Breeder tank, guppies, no gear (level 3)", { level: 3, tanks: [T({ role: 2, filter: 0, cycled: true, fish: [fish("Guppy", 6)] })] }],
  ["E. Breeder tank, guppies, all gear (level 20)", { level: 20, tanks: [T({ role: 2, filter: 0, cycled: true, gear: ALLGEAR, fish: [fish("Guppy", 6)] })] }],
  ["F. Guppies in a For sale tank (same fish, not a breeder)", { level: 3, tanks: [T({ role: 0, filter: 0, cycled: true, fish: [fish("Guppy", 6)] })] }],
  ["G. Display: cycled, 4 living plants, 8 Commons, no testing, 1 change/session", { level: 5, tanks: [T({ role: 1, filter: 0, cycled: true, testWater: false, waterChanges: 1, livePlants: 4, plants: true, fish: [fish("NeonTetra", 8)] })] }],
  ["H. Display: same, but no water changes at all (self-sustaining?)", { level: 5, tanks: [T({ role: 1, filter: 0, cycled: true, testWater: false, waterChanges: 0, livePlants: 4, plants: true, fish: [fish("NeonTetra", 8)] })] }],
  ["I. Uncommons (tiger barbs), cycled sponge tank, tested", { level: 8, tanks: [T({ role: 0, filter: 0, cycled: true, fish: [fish("TigerBarb", 6)] })] }],
  ["J. Rares (angelfish), Large tank, cycled, basic gear, tested", { level: 15, tanks: [T({ role: 0, size: 1, filter: 1, cycled: true, fish: [fish("Angelfish", 4)] })] }],
  ["K. Rares (angelfish), Large tank, cycled, NO tests or changes", { level: 15, tanks: [T({ role: 0, size: 1, filter: 1, cycled: true, testWater: false, waterChanges: 0, bottledBacteria: false, fish: [fish("Angelfish", 4)] })] }],
  ["L. Starter shop: free For sale tank + breeder, sell grown fish above 8", { level: 1, money: 1000, tanks: [T({ role: 0, filter: 0, sellAbove: 8, fish: [fish("Guppy", 4)] }), T({ role: 2, filter: 0, sellAbove: 8, fish: [fish("Guppy", 4)] })] }],
];
(async () => {
  const rows = [];
  for (const [name, s] of scenarios) {
    const res = {};
    for (const [label, B] of [["new", FULL], ["old", OLD]]) {
      api.setData(B);
      const setup = Object.assign({ days: 40, runs: 40, seed: 7, money: 5000, allowance: true, payUpfront: false }, s);
      setup.tanks = JSON.parse(JSON.stringify(s.tanks));
      const r = await api.runSimulation(setup);
      const sessions = setup.days * setup.tanks.length;
      const total = r.perSpecies.reduce((n, p) => n + p.start + p.born, 0);
      res[label] = {
        endAlive: +r.endAlive.mean.toFixed(1), born: +r.born.toFixed(1), died: +r.died.toFixed(1), eaten: +r.eaten.toFixed(1), fryLost: +r.fryLost.toFixed(1),
        diedShare: total ? +(100 * (r.died + r.eaten) / total).toFixed(0) : 0, sold: +r.sold.toFixed(1), endMoney: Math.round(r.endMoney), sales: Math.round(r.income.sales),
        changesPerSession: +(r.waterChanges / sessions).toFixed(2), tests: +r.tests.toFixed(0), cycled: r.water ? r.water.cycledDay.map((c) => (c.share ? `day ${c.mean.toFixed(1)} (${Math.round(c.share * 100)}%)` : "never")).join(" / ") : "-",
        stressed: r.water ? Math.round(r.water.stressedShare * 100) : null, waterCost: Math.round(r.cost.water || 0), cuttings: +r.cuttings.toFixed(1), plantsLost: +r.plantsLost.toFixed(1),
        peakAmmonia: r.water ? +Math.max(...r.water.ammonia[0].mean).toFixed(2) : null, peakNitrite: r.water ? +Math.max(...r.water.nitrite[0].mean).toFixed(2) : null, endNitrate: r.water ? +r.water.nitrate[0].mean.at(-1).toFixed(0) : null,
        wq: +(r.tankWater[0].mean.slice(1).reduce((a, b) => a + b, 0) / setup.days).toFixed(2),
        causes: Object.entries(r.causes).sort((a, b) => b[1] - a[1]).slice(0, 3).map(([k, v]) => `${k} ${v.toFixed(1)}`).join("; "),
        money: r.money.mean,
      };
    }
    rows.push({ name, ...res });
    console.error("done", name);
  }
  fs.writeFileSync(process.argv[3] || "sim-results.json", JSON.stringify(rows, null, 1));
})();
