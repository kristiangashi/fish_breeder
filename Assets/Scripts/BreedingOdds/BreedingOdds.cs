using System;
using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Genetics;
using FishBreeder.Health;
using FishBreeder.Store;
using UnityEngine;

namespace FishBreeder.Core
{
    /// <summary>
    /// Breeding odds and fry survival (redesign module 3). Fish breed far less in display and
    /// for-sale tanks (busy, bright, no privacy) and far more in a breeder tank. But fry are
    /// fragile: each time step every fry may die, from a base loss for its tank type (in a
    /// community tank most get eaten) plus the water: fry take much less ammonia and nitrite than
    /// grown fish, and a breeder tank is rarely fully cycled. Rarer fry are more delicate, and
    /// Fishkeeping experience saves more of them. Eggs die in bad water the same way.
    /// </summary>
    [Serializable]
    public class BreedingOddsBalance
    {
        [Tooltip("Off: breeding chances and fry deaths go back to the Time steps tab's rules.")]
        public bool enabled = true;
        [Tooltip("Per tank type: breeding chance multiplier (on the Time steps tab's chance for that tank), and each fry's chance of dying each time step before water.")]
        public List<TankBreedingBalance> roles = TankBreedingBalance.CreateDefaults();
        [Tooltip("Fry take water this many times worse than grown fish of their kind (their water stress is multiplied by it).")]
        public float fryFragility = 2f;
        [Tooltip("Fry feel dirty water (waste, ammonia, nitrite) far sooner than grown fish: water stress per 100% of water quality lost.")]
        public float fryDirtStress = 1f;
        [Tooltip("Each fry's chance of dying per time step for each unit of water stress (0..1).")]
        public float fryLossPerStress = 0.35f;
        [Tooltip("Extra chance of dying per time step for each rarity step above Common.")]
        public float fryLossPerRarity = 0.03f;
        [Tooltip("Each Fishkeeping level past 1 cuts fry and egg deaths by this share, up to the most below.")]
        public float savedPerFishkeepingLevel = 0.01f;
        [Range(0f, 1f)] public float mostSaved = 0.4f;
        [Tooltip("Each egg's chance of dying per time step for each unit of water stress (fragility counted in).")]
        public float eggLossPerStress = 0.35f;
        [Tooltip("Most of one tank's fry that can die in one time step (so a whole spawn isn't wiped out at once).")]
        [Range(0f, 1f)] public float mostLostPerStep = 0.6f;

        public TankBreedingBalance For(TankRole role)
        {
            if (roles != null) foreach (var r in roles) if (r != null && r.role == role) return r;
            return null;
        }

        /// <summary>The share of fry and egg deaths the player's Fishkeeping level saves.</summary>
        public float Saved => Mathf.Clamp01(Mathf.Min(mostSaved, savedPerFishkeepingLevel * (Progression.Fishkeeping - 1)));
    }

    [Serializable]
    public class TankBreedingBalance
    {
        public TankRole role;
        public float breedingChance = 1f;
        [Range(0f, 1f)] public float fryLoss = 0.05f;

        static TankBreedingBalance Make(TankRole role, float chance, float fry) => new TankBreedingBalance { role = role, breedingChance = chance, fryLoss = fry };

        public static List<TankBreedingBalance> CreateDefaults() => new List<TankBreedingBalance>
        {
            Make(TankRole.Breeder, 1.5f, 0.06f),
            Make(TankRole.Display, 0.2f, 0.18f),
            Make(TankRole.ForSale, 0.15f, 0.2f),
            Make(TankRole.Quarantine, 0f, 0.1f),
            Make(TankRole.Exhibit, 1f, 0.25f),
            Make(TankRole.Holding, 0f, 0.1f),
        };
    }

    public partial class BalanceData
    {
        public BreedingOddsBalance breedingOdds = new BreedingOddsBalance();
    }
}

namespace FishBreeder.Shop
{
    public static partial class TimeStep
    {
        static BreedingOddsBalance Odds => Balance.Data.breedingOdds;
        static bool OddsOn => Odds != null && Odds.enabled;

        static partial void BreedingOddsChance(StoreTank tank, ref float chance)
        {
            if (!OddsOn || tank == null) return;
            var r = Odds.For(tank.Role);
            if (r != null) chance *= Mathf.Max(0f, r.breedingChance);
        }

        /// <summary>How hard the water is on a fry of this kind (0..1): its grown kind's stress, times fry fragility.</summary>
        public static float FryWaterStress(Species species, Tank tank) =>
            species == null || tank == null ? 0f
                : Mathf.Clamp01(FishHealth.EnvironmentMismatch(species, tank) * Mathf.Max(0f, Odds.fryFragility) + tank.FryDirt * Mathf.Max(0f, Odds.fryDirtStress));

        /// <summary>A fry's chance of dying at this time step in this tank, before gear.</summary>
        public static float FryLossChance(StoreTank storeTank, Fish fry, out bool waterMostly) => FryLossChance(storeTank, fry, out waterMostly, out _);

        public static float FryLossChance(StoreTank storeTank, Fish fry, out bool waterMostly, out bool unsteady)
        {
            var o = Odds;
            var r = o.For(storeTank.Role);
            float baseLoss = r != null ? r.fryLoss : 0.05f;
            float water = FryWaterStress(fry.Species, storeTank.Tank) * o.fryLossPerStress;
            float rarity = fry.Species != null ? (int)fry.Species.rarity * o.fryLossPerRarity : 0f;
            // Blamed on the water only when it's really dirty (ammonia or nitrite the tubes show); otherwise heat, pH or air swings.
            waterMostly = water > baseLoss && storeTank.Tank.FryDirt >= 0.1f;
            unsteady = water > baseLoss && !waterMostly;
            return (baseLoss + water + rarity) * (1f - o.Saved);
        }

        /// <summary>Each fry may die: the tank's base loss, the water and its rarity, less what experience and gear save.</summary>
        static partial void FrySurvival(IReadOnlyList<StoreTank> tanks, ref int lost)
        {
            if (!OddsOn) return;
            var o = Odds;
            foreach (var storeTank in tanks)
            {
                if (storeTank == null || storeTank.Tank == null) continue;
                var fry = new List<Fish>();
                foreach (var fish in storeTank.Tank.Residents)
                    if (fish != null && !fish.IsDead && fish.Stage == LifeStage.Fry) fry.Add(fish);
                if (fry.Count == 0) continue;
                int most = Mathf.Max(1, Mathf.FloorToInt(fry.Count * Mathf.Clamp01(o.mostLostPerStep)));
                int here = 0, byWater = 0, byUnsteady = 0;
                foreach (var fish in fry)
                {
                    if (here >= most) break;
                    float chance = FryLossChance(storeTank, fish, out bool water, out bool unsteady);
                    GearFryLoss(storeTank, fish, ref chance);
                    if (!GameRandom.Chance(Mathf.Clamp01(chance))) continue;
                    fish.Die(water ? "a weak start in poor water" : unsteady ? "a weak start in unsteady water (heat, pH or air)" : storeTank.Role == TankRole.Breeder ? "a weak start" : "being eaten by tank mates");
                    here++;
                    if (water) byWater++;
                    if (unsteady) byUnsteady++;
                }
                if (here == 0) continue;
                lost += here;
                GameLog.Add($"{here} fry in {storeTank.Title} didn't make it"
                            + (byWater * 2 >= here ? ": the water is too harsh for them. Test it and change it."
                               : byUnsteady * 2 >= here ? ": fry need steady water. Check the heater, the pH and the air." : storeTank.Role == TankRole.Breeder ? "." : ": in a busy tank most fry get eaten. A breeder tank saves more."));
            }
        }

        /// <summary>Hook for breeder gear (BreederGear/): a breeding box, sponge filter or hatchery saves more fry.</summary>
        static partial void GearFryLoss(StoreTank tank, Fish fry, ref float chance);
    }
}

namespace FishBreeder
{
    public partial class EggClutch
    {
        /// <summary>Eggs die in water that's hard on fry of their kind, less with experience.</summary>
        partial void EggLoss(ref float chance)
        {
            var o = Balance.Data.breedingOdds;
            if (o == null || !o.enabled || Tank == null || genomes.Count == 0) return;
            var species = Species.Get(genomes[0].species);
            float water = Shop.TimeStep.FryWaterStress(species, Tank) * o.eggLossPerStress * (1f - o.Saved);
            chance = Mathf.Max(chance, water);
            GearEggLoss(ref chance);
        }

        /// <summary>Hook for breeder gear (BreederGear/): a spawning mop keeps eggs safe.</summary>
        partial void GearEggLoss(ref float chance);
    }
}
