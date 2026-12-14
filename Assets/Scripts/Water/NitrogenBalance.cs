using System;
using System.Collections.Generic;
using FishBreeder.Genetics;
using UnityEngine;

namespace FishBreeder.Core
{
    /// <summary>
    /// The nitrogen cycle (redesign module 1). Fish waste, food and anything rotting make ammonia
    /// (the yellow test). Bacteria living on the tank's surfaces and in its filter turn ammonia into
    /// nitrite (pink), and a second kind turns nitrite into nitrate (purple). Nitrate only leaves
    /// through water changes, plants and algae. Each bacteria colony grows to match the waste it
    /// gets (slowly) and starves back when it gets less, so a new tank, or one that suddenly gets a
    /// lot more fish, has an ammonia then a nitrite spike until the bacteria catch up.
    /// Colonies are counted in tiny fish: a colony of 6 handles the waste of 6 tiny fish, fed.
    /// Levels are in ppm and mean the same in every tank size (bigger tanks dilute the waste).
    /// </summary>
    [Serializable]
    public class NitrogenBalance
    {
        [Tooltip("Off: the old water quality percentage comes back (wipes add water quality, no tests or water changes).")]
        public bool enabled = true;

        [Header("Waste (ammonia, ppm per time step in the standard tank)")]
        [Tooltip("Ammonia each fish makes per time step, per tiny fish it counts as (Algae tab: a small fish counts as 2 and so on). Algae eaters count as tiny fish.")]
        public float ammoniaPerFish = 0.06f;
        [Tooltip("Ammonia from each feeding since the last time step (food the fish don't eat rots).")]
        public float ammoniaPerFeeding = 0.12f;
        [Tooltip("Ammonia from each dead fish left in the tank, every time step.")]
        public float ammoniaPerCorpse = 0.35f;
        [Tooltip("Food that rots on the floor: ammonia per 1% of water quality it used to cost (Rules tab).")]
        public float ammoniaPerRotQuality = 3f;

        [Header("Bacteria (in tiny fish they can handle)")]
        [Tooltip("Both colonies in a brand new tank (a little comes in on the gravel).")]
        public float startingBacteria = 0.5f;
        [Tooltip("The least a colony ever falls to, even starved.")]
        public float bacteriaFloor = 0.3f;
        [Tooltip("Most bacteria the gravel and glass of the standard tank hold (bigger tanks hold more). Tank types change this (Tank types section).")]
        public float surfaceRoom = 4f;
        [Tooltip("A working filter holds this many times its Fish it handles (Equipment tab) on top.")]
        public float filterRoomShare = 1.5f;
        [Tooltip("Each time step a hungry colony grows by up to this share of itself (0.4 = 40%). Ammonia eaters.")]
        public float ammoniaBacteriaGrowth = 0.4f;
        [Tooltip("The same for the nitrite eaters: slower, so nitrite spikes after ammonia.")]
        public float nitriteBacteriaGrowth = 0.3f;
        [Tooltip("A colony with far more room than food loses this share of the difference each time step.")]
        public float bacteriaStarving = 0.08f;
        [Tooltip("A colony only starves when it's this many times bigger than its food: a margin for extra feedings and new fish.")]
        public float bacteriaMargin = 1.5f;
        [Tooltip("Each unit of colony clears this many times one tiny fish's ammonia per time step.")]
        public float conversionHeadroom = 1.5f;
        [Tooltip("Nitrate made from each ppm of nitrite the bacteria turn over (nitrate is measured on a bigger scale).")]
        public float nitratePerNitrite = 4f;

        [Header("Water changes and treatments")]
        [Tooltip("Water changes each tank gets per closed-shop session (tank types add more).")]
        public int waterChangesPerSession = 2;
        [Tooltip("Share of the water a normal water change replaces, and a big one.")]
        [Range(0f, 1f)] public float smallChange = 0.25f, bigChange = 0.5f;
        [Tooltip("Dechlorinator for a water change in the standard tank (bigger tanks cost more, by their fish limit).")]
        public int waterChangePrice = 1;
        [Tooltip("A big water change shocks sensitive fish: chance for each fish of this rarity or rarer, and how much it hurts.")]
        public SpeciesRarity shockFrom = SpeciesRarity.Rare;
        [Range(0f, 1f)] public float bigChangeShockChance = 0.15f, bigChangeShock = 0.12f;
        [Tooltip("A bottle of live bacteria: price, and how much it adds to both colonies.")]
        public int bottledBacteriaPrice = 15;
        public float bottledBacteria = 2f;
        [Tooltip("Fishless cycling: a dose of ammonia for an empty tank, its price and ppm (in the standard tank).")]
        public int ammoniaDosePrice = 2;
        public float ammoniaDose = 0.5f;
        [Tooltip("A water test: price per test (all three tubes). The result shows until the next time step.")]
        public int testPrice = 2;
        [Tooltip("Water conditioner (Treat water) binds this share of the ammonia and nitrite.")]
        [Range(0f, 1f)] public float conditionerDetox = 0.3f;
        [Tooltip("A deep clean scrubs the filter and gravel: share of both colonies it kills. It also changes this share of the water.")]
        [Range(0f, 1f)] public float deepCleanKillsBacteria = 0.6f, deepCleanWaterChange = 0.5f;
        [Tooltip("Experience for a water change and a test.")]
        public int xpWaterChange = 2, xpTest = 1;

        [Header("Algae: a symptom of nitrate")]
        [Tooltip("Algae load per ppm of nitrate (in tiny fish, against the algae capacity on the Algae tab). The fish and feeding loads there no longer count: they work through nitrate.")]
        public float algaeLoadPerNitrate = 0.08f;
        [Tooltip("Nitrate algae eat each time step at Healthy green, Overgrown and Bloom.")]
        public float algaeNitrateUptake = 0.25f;
        [Tooltip("The filter no longer holds algae back (it only houses bacteria): share of its old algae capacity kept.")]
        [Range(0f, 1f)] public float filterAlgaeShare;

        [Header("How bad each level is")]
        [Tooltip("Water quality (for shoppers, illness and the water's look) lost per ppm of ammonia and of nitrite, and per ppm of nitrate over the free amount.")]
        public float qualityPerAmmonia = 0.35f, qualityPerNitrite = 0.3f, qualityPerNitrate = 0.005f;
        public float freeNitrate = 20f;
        [Tooltip("Water stress (0..1) for each whole tolerance a reading is over a fish's tolerance: ammonia, nitrite, nitrate.")]
        public float ammoniaStress = 0.5f, nitriteStress = 0.4f, nitrateStress = 0.25f;
        [Tooltip("What each rarity tolerates before it's stressed (ppm). Easy fish shrug off a cycling tank; rare fish need a cycled, tested one.")]
        public List<WaterToleranceBalance> tolerances = WaterToleranceBalance.CreateDefaults();

        [Header("Test tube colours (ppm where each colour starts)")]
        public List<float> ammoniaScale = new List<float> { 0f, 0.25f, 0.5f, 1f, 2f, 4f };
        public List<float> nitriteScale = new List<float> { 0f, 0.25f, 0.5f, 1f, 2f, 5f };
        public List<float> nitrateScale = new List<float> { 0f, 10f, 20f, 40f, 80f, 160f };

        public WaterToleranceBalance ToleranceFor(SpeciesRarity rarity)
        {
            WaterToleranceBalance best = null;
            if (tolerances != null)
                foreach (var t in tolerances)
                {
                    if (t == null) continue;
                    if (t.rarity == rarity) return t;
                    if (t.rarity < rarity && (best == null || t.rarity > best.rarity)) best = t;
                }
            return best ?? new WaterToleranceBalance();
        }
    }

    /// <summary>The most ammonia, nitrite and nitrate (ppm) fish of one rarity take before they're stressed.</summary>
    [Serializable]
    public class WaterToleranceBalance
    {
        public SpeciesRarity rarity;
        public float ammonia = 2f, nitrite = 2f, nitrate = 80f;

        static WaterToleranceBalance Make(SpeciesRarity r, float a, float n, float no3) => new WaterToleranceBalance { rarity = r, ammonia = a, nitrite = n, nitrate = no3 };

        public static List<WaterToleranceBalance> CreateDefaults() => new List<WaterToleranceBalance>
        {
            Make(SpeciesRarity.Common, 2f, 2f, 100f),
            Make(SpeciesRarity.Uncommon, 1f, 1f, 60f),
            Make(SpeciesRarity.Rare, 0.5f, 0.5f, 30f),
            Make(SpeciesRarity.Exotic, 0.25f, 0.25f, 22f),
            Make(SpeciesRarity.Legendary, 0.15f, 0.15f, 15f),
            Make(SpeciesRarity.Ancient, 0.1f, 0.1f, 10f),
        };
    }

    public partial class BalanceData
    {
        public NitrogenBalance nitrogen = new NitrogenBalance();
    }
}
