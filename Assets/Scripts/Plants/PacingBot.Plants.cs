using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Store;

namespace FishBreeder.Sim
{
    /// <summary>
    /// A pacing bot keeps a few plants in its display and for-sale tanks (buying the cheapest
    /// it can when a tank has fewer than two), trims mature plants, plants cuttings out where a
    /// tank has fewer than four, and leaves the rest for shoppers.
    /// </summary>
    public partial class PacingBot
    {
        partial void BotPlants()
        {
            if (!TankDecor.PlantsOn) return;
            foreach (var t in OwnTanks())
            {
                var decor = t.Tank.Decor;
                if (decor == null) continue;
                for (int i = 0; i < decor.PlacedCount; i++)
                    if (decor.IsLivingPlantAt(i) && decor.GrowthAt(i) >= 1f && Does() && t.Tank.TrimPlant(i)) Count("trims");
                if (t.Role != TankRole.Display && t.Role != TankRole.ForSale || t.Tank.Residents.Count == 0) continue;
                int plants = 0;
                for (int i = 0; i < decor.PlacedCount; i++) if (decor.IsLivingPlantAt(i)) plants++;
                foreach (var pair in Inventory.AllCuttings)
                {
                    if (plants >= 4 || decor.IsFull) break;
                    if (t.Tank.PlantCutting(pair.Key)) { plants++; Count("cuttingsPlanted"); }
                }
                if (plants >= 2 || decor.IsFull) continue;
                DecorationBalance cheapest = null;
                foreach (var item in SupplierCatalog.Decorations)
                    if (item.plant && Progression.IsUnlocked(item.UnlockTrack, item.unlockLevel) && item.FitsTankSize(t.Tank.SizeIndex) && (cheapest == null || item.price < cheapest.price)) cheapest = item;
                if (cheapest == null) continue;
                int price = Perks.Decoration(cheapest.price);
                if (!CanSpendOutsideGoal(price * 2) || !Does() || !Economy.TrySpend(price, $"a {cheapest.name.ToLower()}", MoneyKind.Decorations)) continue;
                if (decor.Add(cheapest.id)) Count("plantsBought");
                else Inventory.AddDecoration(cheapest.id);
            }
        }
    }

    public partial class PacingRun
    {
        static partial void SamplePlants(StoreLayout store, PacingBot bot, Dictionary<string, float> m)
        {
            if (!TankDecor.PlantsOn) return;
            int plants = 0, melting = 0;
            float growth = 0f;
            foreach (var t in store.Tanks)
            {
                var decor = t.Tank.Decor;
                if (decor == null) continue;
                for (int i = 0; i < decor.PlacedCount; i++)
                {
                    if (!decor.IsLivingPlantAt(i)) continue;
                    plants++;
                    growth += decor.GrowthAt(i);
                    if (decor.VitalityAt(i) < Balance.Data.livingPlants.meltingBelow) melting++;
                }
            }
            int cuttings = 0;
            foreach (var pair in Inventory.AllCuttings) cuttings += pair.Value;
            m["plants"] = plants;
            m["plantsMelting"] = melting;
            m["plantGrowth"] = plants > 0 ? growth / plants : 0f;
            m["cuttingsOnHand"] = cuttings;
        }
    }
}
