using System;
using System.Collections.Generic;
using FishBreeder.Core;
using UnityEngine;

namespace FishBreeder.Core
{
    /// <summary>
    /// Living plants (redesign module 5). Every plant grows, from a cutting to mature and then past
    /// it (overgrown, needing a trim), on the nitrate fish waste ends up as, and in turn takes that
    /// nitrate out of the water, shades out algae and gives bacteria somewhere to live. A plant
    /// that goes hungry (too little nitrate) or sits in an algal bloom loses health and starts to
    /// melt, giving ammonia back; one that melts away is gone. Trimming a mature plant gives
    /// cuttings to plant in another tank or sell: shoppers buy spare cuttings at closing time.
    /// Plants are far easier than fish, but slow: a cutting takes a couple of weeks to mature.
    /// </summary>
    [Serializable]
    public class LivingPlantsBalance
    {
        [Tooltip("Off: plants are plain decorations again (no growth, no cuttings).")]
        public bool enabled = true;
        [Tooltip("Growth of a plant put in from stock (0 a cutting, 1 mature), of a cutting planted out, and the most a plant grows to before it must be trimmed.")]
        public float startGrowth = 0.4f, cuttingGrowth = 0.1f, mostGrowth = 1.3f;
        [Tooltip("Growth a mature plant is cut back to when trimmed, and the growth past mature that gives a second cutting.")]
        public float trimTo = 0.7f, secondCuttingFrom = 1.2f;
        [Tooltip("Health a fed plant gains per time step; health a starved one loses (x its fussiness), and lost in an algal bloom.")]
        public float healthGain = 0.1f, starvedLoss = 0.08f, bloomLoss = 0.06f;
        [Tooltip("Below this health a plant is melting: it shrinks and gives ammonia back (ppm per time step, standard tank). At 0 it's gone, with a last burst of ammonia.")]
        [Range(0f, 1f)] public float meltingBelow = 0.35f;
        public float meltShrink = 0.015f, meltAmmonia = 0.03f, deadPlantAmmonia = 0.2f;
        [Tooltip("Algae load each mature, healthy plant takes away (it shades and outcompetes algae), and bacteria room it adds (tiny fish).")]
        public float algaeShade = 1f, bacteriaRoom = 0.5f;
        [Tooltip("A cutting sells to shoppers for this share of the plant's supplier price; the supplier buys spares back for the second share.")]
        [Range(0f, 1f)] public float cuttingValue = 0.4f, supplierBuyBack = 0.15f;
        [Tooltip("Chance each visitor buys a cutting at closing time (while there are any).")]
        [Range(0f, 1f)] public float buyChancePerVisitor = 0.04f;
        [Tooltip("Fishkeeping XP for a trim.")]
        public int xpTrim = 2;
        [Tooltip("Each plant: nitrate it needs (ppm; half that and it starves), growth per time step when fed, nitrate it takes per time step when mature, and how fussy it is (x health lost when starved). Plants not listed use the Default row.")]
        public List<PlantGrowthBalance> plants = PlantGrowthBalance.CreateDefaults();

        public PlantGrowthBalance For(string id)
        {
            PlantGrowthBalance fallback = null;
            if (plants != null)
                foreach (var p in plants)
                {
                    if (p == null) continue;
                    if (p.id == id) return p;
                    if (p.id == "Default") fallback = p;
                }
            return fallback ?? new PlantGrowthBalance { id = "Default" };
        }
    }

    [Serializable]
    public class PlantGrowthBalance
    {
        public string id;
        public float nitrateNeed = 3f, growthPerStep = 0.025f, nitrateUptake = 1f, fussiness = 1f;

        static PlantGrowthBalance Make(string id, float need, float growth, float uptake, float fussy) => new PlantGrowthBalance { id = id, nitrateNeed = need, growthPerStep = growth, nitrateUptake = uptake, fussiness = fussy };

        public static List<PlantGrowthBalance> CreateDefaults() => new List<PlantGrowthBalance>
        {
            Make("Default", 3f, 0.025f, 1f, 1f),
            Make("Plant", 2f, 0.03f, 1f, 0.6f),
            Make("Seaweed", 2f, 0.03f, 1f, 0.6f),
            Make("TallPlant", 3f, 0.03f, 1.3f, 0.8f),
            Make("FernRock", 1f, 0.02f, 0.6f, 0.4f),
            Make("JavaMoss", 1f, 0.025f, 0.6f, 0.4f),
            Make("Crypt", 5f, 0.018f, 1.2f, 1.6f),
            Make("JungleVal", 6f, 0.03f, 2f, 1.1f),
            Make("AmazonSword", 8f, 0.02f, 1.8f, 1.3f),
            Make("Aponogeton", 6f, 0.025f, 1.6f, 1.2f),
        };
    }

    public partial class BalanceData
    {
        public LivingPlantsBalance livingPlants = new LivingPlantsBalance();
    }

    public partial class SaveData
    {
        /// <summary>Plant cuttings on hand, by plant id (Plants/).</summary>
        public List<KeyInt> plantCuttings = new List<KeyInt>();
    }

    /// <summary>Plant cuttings on hand: trimmed from mature plants, to plant out or sell.</summary>
    public static partial class Inventory
    {
        static readonly Dictionary<string, int> cuttings = new Dictionary<string, int>();

        public static int Cuttings(string id) => id != null && cuttings.TryGetValue(id, out var n) ? n : 0;
        public static void AddCuttings(string id, int count) { if (!string.IsNullOrEmpty(id) && count > 0) cuttings[id] = Cuttings(id) + count; }
        public static bool TakeCutting(string id)
        {
            if (Cuttings(id) <= 0) return false;
            cuttings[id]--;
            return true;
        }

        public static List<KeyValuePair<string, int>> AllCuttings
        {
            get
            {
                var list = new List<KeyValuePair<string, int>>();
                foreach (var pair in cuttings) if (pair.Value > 0) list.Add(pair);
                return list;
            }
        }

        static partial void PlantsReset() => cuttings.Clear();
        static partial void PlantsSave(SaveData d) => d.plantCuttings = SaveGame.Pairs(cuttings, k => k);
        static partial void PlantsLoad(SaveData d)
        {
            cuttings.Clear();
            if (d.plantCuttings != null) SaveGame.Fill(cuttings, d.plantCuttings);
        }

        /// <summary>What a shopper pays for one cutting of this plant.</summary>
        public static int CuttingPrice(string id)
        {
            var item = TankDecor.Find(id);
            return item == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(item.price * Balance.Data.livingPlants.cuttingValue));
        }

        /// <summary>What the supplier pays for one spare cutting.</summary>
        public static int BuyBackPrice(string id)
        {
            var item = TankDecor.Find(id);
            return item == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(item.price * Balance.Data.livingPlants.supplierBuyBack));
        }
    }
}

namespace FishBreeder
{
    public partial class TankDecor
    {
        static LivingPlantsBalance PlantRules => Balance.Data.livingPlants;
        public static bool PlantsOn => PlantRules != null && PlantRules.enabled;

        /// <summary>How far each living plant's model has been scaled for its growth, so it isn't scaled twice.</summary>
        readonly Dictionary<GameObject, float> shownGrowth = new Dictionary<GameObject, float>();

        public int PlacedCount => placed.Count;
        public bool IsLivingPlantAt(int i) => PlantsOn && i >= 0 && i < placed.Count && Find(placed[i].id) is DecorationBalance item && item.plant;
        public float GrowthAt(int i) => i >= 0 && i < placed.Count ? Mathf.Max(0f, placed[i].growth) : 0f;
        public float VitalityAt(int i) => i >= 0 && i < placed.Count ? placed[i].vitality : 1f;

        /// <summary>A plant put in or built again: a new one (or one from a save made before plants grew) starts at the planting growth, then its model is sized for its growth.</summary>
        partial void PlantRestored(Placed p)
        {
            if (p == null || p.piece == null) return;
            var item = Find(p.id);
            if (item == null || !item.plant) return;
            if (p.growth < 0f) p.growth = PlantsOn ? PlantRules.startGrowth : 1f;
            if (p.vitality <= 0f) p.vitality = 1f;
            shownGrowth.Remove(p.piece);
            ShowGrowth(p);
        }

        /// <summary>Sets a plant's growth and health (clamped) and resizes its model.</summary>
        internal void SetPlant(int i, float growth, float vitality)
        {
            if (i < 0 || i >= placed.Count) return;
            var p = placed[i];
            p.growth = Mathf.Clamp(growth, 0f, Mathf.Max(1f, PlantRules.mostGrowth));
            p.vitality = Mathf.Clamp01(vitality);
            ShowGrowth(p);
        }

        /// <summary>How big a plant's model shows at this growth (1 = as bought mature).</summary>
        static float ScaleFor(float growth) => !PlantsOn ? 1f : 0.45f + 0.55f * Mathf.Min(growth, 1f) + 0.5f * Mathf.Max(0f, growth - 1f);

        void ShowGrowth(Placed p)
        {
            if (p.piece == null) return;
            float target = ScaleFor(p.growth);
            float shown = shownGrowth.TryGetValue(p.piece, out var s) ? s : 1f;
            if (Mathf.Abs(target - shown) < 0.005f) return;
            var t = p.piece.transform;
            t.localScale *= target / Mathf.Max(0.01f, shown);
            shownGrowth[p.piece] = target;
            // Rest it on the sand again, the way it was built.
            bool any = false;
            float lowest = 0f;
            foreach (var r in p.piece.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                lowest = any ? Mathf.Min(lowest, r.bounds.min.y) : r.bounds.min.y;
                any = true;
            }
            if (any && root != null) t.position += Vector3.up * (root.position.y - lowest);
        }

        /// <summary>Takes a plant out for good (it melted away): nothing goes back into stock.</summary>
        internal void RemovePlant(int i)
        {
            if (i < 0 || i >= placed.Count) return;
            if (placed[i].piece != null) shownGrowth.Remove(placed[i].piece);
            RemoveAt(i);
        }
    }

    public partial class Tank
    {
        static LivingPlantsBalance PlantRules => Balance.Data.livingPlants;

        /// <summary>One time step for every plant: feed on nitrate (or, without the nitrogen cycle, just grow), gain or lose health, grow or melt.</summary>
        void GrowPlants(ref float ammoniaOut, ref float nitrateLeft, bool cycle)
        {
            if (decor == null || !TankDecor.PlantsOn) return;
            var rules = PlantRules;
            float dilution = Dilution;
            var gone = new List<int>();
            for (int i = 0; i < decor.PlacedCount; i++)
            {
                if (!decor.IsLivingPlantAt(i)) continue;
                var item = TankDecor.Find(decor.IdAt(i));
                var kind = rules.For(item.id);
                float growth = decor.GrowthAt(i), vitality = decor.VitalityAt(i);
                float food = cycle ? Mathf.Clamp01(nitrateLeft / Mathf.Max(0.1f, kind.nitrateNeed)) : 1f;
                if (cycle)
                {
                    float uptake = Mathf.Min(nitrateLeft, kind.nitrateUptake * Mathf.Min(growth, 1.2f) * vitality / dilution);
                    nitrateLeft -= uptake;
                }
                bool starved = food < 0.5f;
                if (starved) vitality -= rules.starvedLoss * Mathf.Max(0f, kind.fussiness) * (1f - food * 2f);
                else vitality += rules.healthGain;
                if (InBloom) vitality -= rules.bloomLoss;
                vitality = Mathf.Clamp01(vitality);
                if (vitality <= 0f)
                {
                    gone.Add(i);
                    ammoniaOut += rules.deadPlantAmmonia / dilution;
                    continue;
                }
                if (vitality < rules.meltingBelow)
                {
                    growth -= rules.meltShrink;
                    ammoniaOut += rules.meltAmmonia / dilution;
                }
                else growth += kind.growthPerStep * vitality * food;
                decor.SetPlant(i, growth, vitality);
            }
            for (int g = gone.Count - 1; g >= 0; g--)
            {
                string name = TankDecor.Find(decor.IdAt(gone[g]))?.name ?? "plant";
                decor.RemovePlant(gone[g]);
                GameLog.Add($"A {name.ToLower()} in {Title} melted away: it went hungry too long. Plants need some nitrate (fish waste) to live.");
            }
        }

        partial void PlantsNitrogen(ref float ammoniaOut, ref float nitrate) => GrowPlants(ref ammoniaOut, ref nitrate, true);

        /// <summary>Without the nitrogen cycle plants still grow (always fed) at each time step.</summary>
        partial void PlantsTimeStep()
        {
            if (NitrogenOn) return;
            float ammoniaOut = 0f, nitrateLeft = 0f;
            GrowPlants(ref ammoniaOut, ref nitrateLeft, false);
        }

        /// <summary>Healthy grown plants, as mature-plant equivalents (growth up to 1.2, times health).</summary>
        float PlantMass
        {
            get
            {
                if (decor == null || !TankDecor.PlantsOn) return 0f;
                float mass = 0f;
                for (int i = 0; i < decor.PlacedCount; i++)
                    if (decor.IsLivingPlantAt(i)) mass += Mathf.Min(decor.GrowthAt(i), 1.2f) * decor.VitalityAt(i);
                return mass;
            }
        }

        partial void PlantsAlgaeShade(ref float load)
        {
            if (TankDecor.PlantsOn) load -= PlantMass * PlantRules.algaeShade;
        }

        partial void PlantsBacteriaRoom(ref float room)
        {
            if (TankDecor.PlantsOn) room += PlantMass * PlantRules.bacteriaRoom;
        }

        /// <summary>Cuts a mature plant back, for one cutting (two if it was well overgrown).</summary>
        public bool TrimPlant(int index)
        {
            if (decor == null || !decor.IsLivingPlantAt(index)) return false;
            var rules = PlantRules;
            float growth = decor.GrowthAt(index);
            if (growth < 1f) return false;
            string id = decor.IdAt(index);
            int count = growth >= rules.secondCuttingFrom ? 2 : 1;
            decor.SetPlant(index, Mathf.Min(growth, rules.trimTo), decor.VitalityAt(index));
            Inventory.AddCuttings(id, count);
            Progression.Award(XpTrack.Fishkeeping, rules.xpTrim);
            GameLog.Add($"Trimmed the {TankDecor.Find(id)?.name.ToLower()} in {Title}: {(count == 1 ? "a cutting" : "two cuttings")} to plant out or sell.");
            return true;
        }

        /// <summary>Plants a cutting from stock here: it starts tiny.</summary>
        public bool PlantCutting(string id)
        {
            if (decor == null || decor.IsFull || !Inventory.TakeCutting(id)) return false;
            if (!decor.Add(id))
            {
                Inventory.AddCuttings(id, 1);
                return false;
            }
            int index = decor.PlacedCount - 1;
            decor.SetPlant(index, PlantRules.cuttingGrowth, 1f);
            GameLog.Add($"Planted a {TankDecor.Find(id)?.name.ToLower()} cutting in {Title}.");
            return true;
        }
    }
}

namespace FishBreeder.Shop
{
    public partial class ShopDay
    {
        /// <summary>At closing, some shoppers took home a plant cutting from the spares on hand.</summary>
        partial void PlantsShopClosed(int visitors)
        {
            var rules = Balance.Data.livingPlants;
            if (rules == null || !rules.enabled || visitors <= 0) return;
            var stock = Inventory.AllCuttings;
            if (stock.Count == 0) return;
            int sold = 0, earned = 0;
            for (int v = 0; v < visitors; v++)
            {
                if (!GameRandom.Chance(rules.buyChancePerVisitor)) continue;
                stock = Inventory.AllCuttings;
                if (stock.Count == 0) break;
                string id = stock[GameRandom.Range(0, stock.Count)].Key;
                if (!Inventory.TakeCutting(id)) continue;
                int price = Inventory.CuttingPrice(id);
                earned += price;
                sold++;
            }
            if (sold == 0) return;
            Economy.Earn(earned, sold == 1 ? "a plant cutting" : $"{sold} plant cuttings", MoneyKind.Sales);
            Progression.Award(XpTrack.Shopkeeping, sold);
            GameLog.Add($"Shoppers took home {sold} plant cutting{(sold == 1 ? "" : "s")} today: {Economy.Format(earned)}.");
        }
    }
}

namespace FishBreeder.Core
{
    public partial class FishTankHUD
    {
        /// <summary>The tank's living plants (growth, health, trim) and the cuttings on hand to plant here or sell.</summary>
        partial void DrawLivingPlants(bool can)
        {
            if (!TankDecor.PlantsOn) return;
            var decor = tank.Decor;
            if (decor == null) return;
            var rules = Balance.Data.livingPlants;
            bool any = false;
            for (int i = 0; i < decor.PlacedCount; i++)
            {
                if (!decor.IsLivingPlantAt(i)) continue;
                if (!any) ui.Label("PLANTS", "fb-heading");
                any = true;
                var item = TankDecor.Find(decor.IdAt(i));
                float growth = decor.GrowthAt(i), vitality = decor.VitalityAt(i);
                string stage = growth >= rules.mostGrowth - 0.01f ? "Overgrown" : growth >= 1f ? "Mature" : growth >= 0.6f ? "Growing" : growth >= 0.3f ? "Rooted" : "Cutting";
                string health = vitality < rules.meltingBelow ? $"<color={UiTheme.CoralHex}>melting</color>" : vitality < 0.7f ? $"<color={UiTheme.SunHex}>hungry</color>" : $"<color={UiTheme.LeafHex}>thriving</color>";
                ui.BeginRow("fb-row fb-stat");
                ui.Label(item.name, "fb-text fb-stat__label");
                ui.Bar(Mathf.Clamp01(growth), vitality < rules.meltingBelow ? UiTheme.Coral : UiTheme.Leaf, "fb-bar fb-stat__bar", $"{stage}: {growth * 100f:0}% grown");
                ui.Label($"{stage}, {health}", "fb-text fb-stat__value");
                ui.Pop();
                if (growth >= 1f)
                {
                    int count = growth >= rules.secondCuttingFrom ? 2 : 1;
                    if (ui.Button($"Trim the {item.name.ToLower()} ({(count == 1 ? "1 cutting" : "2 cuttings")})", "fb-button", can, "Cut it back: the cuttings go into stock to plant out or sell")) tank.TrimPlant(i);
                }
            }
            if (any && tank.Residents.Count == 0) ui.Label("<i>No fish, no nitrate: plants slowly starve in an empty tank.</i>", "fb-small");

            var cuttings = Inventory.AllCuttings;
            if (cuttings.Count == 0) return;
            ui.Label("<b>Cuttings on hand</b>  <size=10>(shoppers buy spares at closing)</size>", "fb-small fb-gap-above");
            foreach (var pair in cuttings)
            {
                var item = TankDecor.Find(pair.Key);
                if (item == null) continue;
                int back = Inventory.BuyBackPrice(pair.Key);
                ui.BeginRow("fb-row fb-pair");
                if (ui.Button($"Plant {item.name.ToLower()} x{pair.Value}", "fb-button fb-grow", can && !decor.IsFull && item.FitsTankSize(tank.SizeIndex), decor.IsFull ? "No free decoration spot" : $"Sells to shoppers for {Economy.Format(Inventory.CuttingPrice(pair.Key))}"))
                    tank.PlantCutting(pair.Key);
                if (ui.Button($"Sell to supplier  {Economy.Format(back)}", "fb-button fb-grow", can, "Right now, for a lot less than shoppers pay") && Inventory.TakeCutting(pair.Key))
                    Economy.Earn(back, $"a {item.name.ToLower()} cutting to the supplier", MoneyKind.Sales);
                ui.Pop();
            }
        }
    }
}
