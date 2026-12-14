# Water, tank types, breeding and plants redesign

Kristian's ask (2026-12-14): rebuild algae and water quality around the real nitrogen cycle
(ammonia yellow test, nitrite pink, nitrate purple), give breeder, display and for-sale tanks
different jobs, make breeding happen mostly in breeder tanks with fragile fry, add breeder-only
gear, and make plants living things that grow, clean the water and can be sold. Easy fish stay
easy; rare fish need attention. Direction picked: the Cycle meter (always visible) plus test
tubes (look closer), combined.

## How it's split up

Every part is its own folder and its own commit. The first commit adds empty hooks (C# partial
methods) to the core scripts; on their own they do nothing. Each module only adds files that fill
those hooks in, so a module can be dropped by deleting its folder or reverting its commit, with
no conflicts. Each module also has an `enabled` box in the balance console (tab "Water cycle,
breeding & plants") to switch it off without touching code.

| # | Module | Folder | Balance section | Needs |
|---|--------|--------|-----------------|-------|
| 0 | Hooks (no behaviour) | core scripts | - | - |
| 1 | Nitrogen cycle | `Assets/Scripts/Water` | `nitrogen` | - |
| 2 | Tank types | `Assets/Scripts/Roles` | `tankRoles` | 1 |
| 3 | Breeding odds, fry survival | `Assets/Scripts/BreedingOdds` | `breedingOdds` | - |
| 4 | Breeder gear | `Assets/Scripts/BreederGear` | `breederGear` | 1, 3 |
| 5 | Living plants | `Assets/Scripts/Plants` | `livingPlants` | 1 |

"Needs" means the module's code uses that module's code, so it must be dropped first.

## 1. Nitrogen cycle

* Fish waste (by size: a small fish counts as 2 tiny fish and so on), every feeding, and dead
  fish make **ammonia**. Rotting food and melting plants add more.
* Two bacteria colonies, counted in "tiny fish they can handle", turn ammonia into **nitrite**,
  then nitrite into **nitrate**. A colony grows up to 40% (nitrite eaters 30%) per time step
  while it has more food than it can eat, and slowly starves back when it has far less. The tank's
  surfaces and its filter cap how big a colony gets.
* So a new tank, or one that suddenly gets lots more fish, spikes ammonia, then nitrite, for a
  few days. That's "cycling". The Care tab's **Cycle** meter shows Uncycled, Cycling (ammonia),
  Cycling (nitrite) or Cycled.
* Nitrate only leaves through **water changes**, **plants** and **algae**. Nitrate is what feeds
  algae now: the algae stage comes from nitrate (plus decorations), not from fish and feedings
  directly. Wipes only scrape the glass.
* Player jobs (Care tab): water change 25% or big 50% (2 per session, big ones can shock rare
  fish), water test (three coloured tubes until the next time step), bottled bacteria (jump start
  a cycle), ammonia dose (fishless cycling of an empty tank). Treat water binds 30% of the ammonia
  and nitrite. A deep clean kills 60% of the bacteria, so a scrubbed tank cycles again.
* Fish tolerate less the rarer they are (Common 2 ppm ammonia, Rare 0.5, Ancient 0.1, and the same
  idea for nitrite and nitrate). Untested, a fish's window only shows symptoms: gasping (ammonia),
  dull gills (nitrite), fading colours (nitrate).
* Water quality is now worked out from the three levels, so shoppers, illness chances, eggs and
  the water's look all keep working. Old saves start fully cycled.

## 2. Tank types

| Type | Room for bacteria | Water changes | Unused colony starves |
|------|-------------------|---------------|-----------------------|
| Breeder | 0.4x (bare bottom) | +2 per session | normally |
| Display | 1.6x (deep gravel, rocks) | normal | 0.4x as fast |
| For sale | 1x | +1 per session | 0.5x as fast |

Display tanks that stay cycled, with ammonia and nitrite under 0.25 and nitrate under 40, for 14
days become **Mature** (+8% customers). Mature plus 7 days with no water change makes them
**Self-sustaining** (+18%): only plants can keep nitrate down that long.

## 3. Breeding odds and fry survival

Breeding chance x1.5 in breeder tanks, x0.2 in display, x0.15 for sale, none in quarantine.
Each fry rolls each time step: base loss (6% breeder, ~20% in busy tanks where they get eaten) +
water (fry feel dirt and ammonia far sooner) + 3% per rarity step. Fishkeeping level saves up to
40%. Eggs die in bad water the same way.

## 4. Breeder gear (Breeding tab, breeder tanks only)

| Gear | Fishkeeping | Price | Effect |
|------|-------------|-------|--------|
| Intake guard | 1 | $15 | Filters stop sucking up fry (otherwise +5% fry loss) |
| Air-driven sponge filter | 3 | $60 | +8 bacteria room, fry-safe |
| Spawning mop | 5 | $25 | Egg-layers breed x1.4, half the egg losses |
| Breeding box | 8 | $35 | 40% fewer fry deaths |
| Brine shrimp hatchery | 12 | $90 | Fry grow 1.5x faster, -2% fry loss |
| Drip water changer | 20 | $300 | 12% water change every time step, automatically |

## 5. Living plants

Plants grow from cutting (0) to mature (1) and on to overgrown (1.3) on nitrate, and their model
grows with them. Each takes nitrate out (about 1 ppm a time step when mature), shades out algae
and houses some bacteria. Hungry plants (nitrate under half their need) or plants in a bloom lose
health, melt (giving ammonia back) and can die. Fussy plants (Cryptocoryne, Amazon sword) need
more nitrate and melt sooner; Java moss and ferns are nearly unkillable. Trim a mature plant on
the Tank tab for cuttings: plant them out, sell them to the supplier (15% of price), or keep them:
shoppers buy spares at closing (40% of the plant's price, 4% chance per visitor).

## Not done yet

* Play-tested only by compiling against Unity's libraries in the cloud; not run in Unity.
* The balance console's simulator and the headless pacing bots still use the old water rules.
* The evening to-do list doesn't suggest water changes or tests yet.
