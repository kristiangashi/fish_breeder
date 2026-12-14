using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Genetics;
using UnityEngine;

namespace FishBreeder
{
    /// <summary>Where a tank's bacteria are, read from the colonies against the waste the tank makes.</summary>
    public enum CycleState { Uncycled, CyclingAmmonia, CyclingNitrite, Cycled }

    /// <summary>
    /// A tank's nitrogen cycle (see <see cref="NitrogenBalance"/>): ammonia, nitrite and nitrate in
    /// ppm, and the two bacteria colonies that turn one into the next. It runs at each time step in
    /// place of the old water quality drop; water quality is then worked out from the three levels,
    /// so everything that reads it (shoppers, illness, the water's look) keeps working.
    /// </summary>
    public partial class Tank
    {
        float ammonia, nitrite, nitrate;
        /// <summary>The two colonies, in tiny fish they handle: ammonia eaters and nitrite eaters.</summary>
        float ammoniaBacteria = -1f, nitriteBacteria = -1f;
        /// <summary>Ammonia waiting to go in at the next time step (rotting food, melting plants).</summary>
        float pendingAmmonia;
        int waterChangesLeft = -1;
        /// <summary>The last test's readings, until the next time step (testedAt -1: not tested since).</summary>
        float testedAmmonia, testedNitrite, testedNitrate;
        bool tested;
        /// <summary>Time steps since the last water change (the display badges watch it).</summary>
        int stepsSinceWaterChange;

        static NitrogenBalance N => Balance.Data.nitrogen;
        /// <summary>The nitrogen cycle is in charge of the water (the console can turn it off).</summary>
        public static bool NitrogenOn => Balance.Data.nitrogen != null && Balance.Data.nitrogen.enabled;

        public float Ammonia => ammonia;
        public float Nitrite => nitrite;
        public float Nitrate => nitrate;
        public float AmmoniaBacteria { get { EnsureBacteria(); return ammoniaBacteria; } }
        public float NitriteBacteria { get { EnsureBacteria(); return nitriteBacteria; } }
        public bool TestedThisStep => tested;
        public float TestedAmmonia => testedAmmonia;
        public float TestedNitrite => testedNitrite;
        public float TestedNitrate => testedNitrate;
        public int StepsSinceWaterChange => stepsSinceWaterChange;

        /// <summary>Water changes left this closed-shop session.</summary>
        public int WaterChangesLeft
        {
            get
            {
                if (waterChangesLeft < 0) waterChangesLeft = WaterChangesPerSession;
                return waterChangesLeft;
            }
        }

        public int WaterChangesPerSession
        {
            get
            {
                int n = N.waterChangesPerSession;
                RolesWaterChanges(ref n);
                return Mathf.Max(0, n);
            }
        }

        void EnsureBacteria()
        {
            if (ammoniaBacteria >= 0f) return;
            ammoniaBacteria = nitriteBacteria = Mathf.Max(N.bacteriaFloor, N.startingBacteria);
        }

        /// <summary>How much the tank's volume dilutes waste, against the standard tank (by fish limit, like algae).</summary>
        float Dilution => Mathf.Max(0.25f, AlgaeSizeScale);

        /// <summary>The most bacteria the tank can hold, in tiny fish: its surfaces (by size and tank type) and its working filter.</summary>
        public float BacteriaRoom
        {
            get
            {
                float surface = N.surfaceRoom;
                RolesSurfaceRoom(ref surface);
                float room = surface * Dilution + FilterFishCapacity * N.filterRoomShare;
                GearBacteriaRoom(ref room);
                PlantsBacteriaRoom(ref room);
                return Mathf.Max(N.bacteriaFloor, room);
            }
        }

        /// <summary>The waste the fish make each time step, in tiny fish (algae eaters count as tiny; exhibits and holding tanks count every fish as one).</summary>
        public float WasteLoad
        {
            get
            {
                var a = AlgaeRules;
                bool flat = IsExhibit || IsHolding;
                float load = 0f;
                foreach (var fish in residents)
                {
                    if (fish == null || fish.IsDead || fish.Species == null) continue;
                    float size = flat || fish.Species.eatsAlgae ? 1f : a.LoadOf(fish.Species.sizeGroup);
                    // Fry are small: a third of a grown fish's waste.
                    if (fish.Stage == LifeStage.Fry) size *= 0.33f;
                    load += size;
                }
                return load;
            }
        }

        /// <summary>Ammonia one unit of colony clears per time step, in ppm for this tank.</summary>
        float ClearedPerUnit => N.ammoniaPerFish * Mathf.Max(0.1f, N.conversionHeadroom) / Dilution;

        /// <summary>The colony size the tank's fish need (one feeding a time step), in tiny fish.</summary>
        public float BacteriaNeeded
        {
            get
            {
                var n = N;
                float perStep = WasteLoad * n.ammoniaPerFish + (residents.Count > 0 ? n.ammoniaPerFeeding : 0f);
                return perStep / (n.ammoniaPerFish * Mathf.Max(0.1f, n.conversionHeadroom));
            }
        }

        /// <summary>Uncycled, cycling (ammonia or nitrite stage) or cycled, from the colonies against what the fish need (or, empty, against a small tank's worth).</summary>
        public CycleState Cycle
        {
            get
            {
                EnsureBacteria();
                float need = Mathf.Max(BacteriaNeeded, 3f);
                bool a = ammoniaBacteria >= need * 0.95f, b = nitriteBacteria >= need * 0.95f;
                if (a && b) return CycleState.Cycled;
                if (a) return CycleState.CyclingNitrite;
                if (ammoniaBacteria >= need * 0.4f) return CycleState.CyclingAmmonia;
                return CycleState.Uncycled;
            }
        }

        /// <summary>How far through cycling (0..1): the weaker colony against what the fish need.</summary>
        public float CycleProgress
        {
            get
            {
                EnsureBacteria();
                float need = Mathf.Max(BacteriaNeeded, 3f);
                return Mathf.Clamp01(Mathf.Min(ammoniaBacteria, nitriteBacteria) / need);
            }
        }

        public static string CycleName(CycleState state)
        {
            switch (state)
            {
                case CycleState.Cycled: return "Cycled";
                case CycleState.CyclingNitrite: return "Cycling (nitrite)";
                case CycleState.CyclingAmmonia: return "Cycling (ammonia)";
                default: return "Uncycled";
            }
        }

        /// <summary>Water quality worked out from the three levels (1 clean).</summary>
        float QualityFromNitrogen
        {
            get
            {
                var n = N;
                return Mathf.Clamp01(1f - ammonia * n.qualityPerAmmonia - nitrite * n.qualityPerNitrite - Mathf.Max(0f, nitrate - n.freeNitrate) * n.qualityPerNitrate);
            }
        }

        // ------------------------------------------------------------ hooks from the core tank

        partial void NitrogenTimeStep(ref bool handled)
        {
            if (!NitrogenOn) return;
            handled = true;
            RunCycle();
            waterQuality = QualityFromNitrogen;
            tested = false;
            waterChangesLeft = WaterChangesPerSession;
            if (stepsSinceWaterChange < 9999) stepsSinceWaterChange++;
        }

        /// <summary>One time step of the cycle: waste in, both colonies grow or starve and convert, nitrate goes to plants and algae.</summary>
        void RunCycle()
        {
            var n = N;
            EnsureBacteria();
            float dilution = Dilution;
            float waste = WasteLoad * n.ammoniaPerFish + feedings * n.ammoniaPerFeeding + corpses.Count * n.ammoniaPerCorpse;
            ammonia += waste / dilution + pendingAmmonia;
            pendingAmmonia = 0f;

            float auto = 0f;
            GearAutoWaterChange(ref auto);
            if (auto > 0f) Dilute(auto);

            float room = BacteriaRoom;
            float perUnit = ClearedPerUnit;
            float starving = n.bacteriaStarving;
            RolesStarving(ref starving);

            // Ammonia eaters: grow towards the ammonia there is (up to the room), starve back when there's far less.
            ammoniaBacteria = Colony(ammoniaBacteria, ammonia / perUnit, room, n.ammoniaBacteriaGrowth, starving);
            float toNitrite = Mathf.Min(ammonia, ammoniaBacteria * perUnit);
            ammonia -= toNitrite;
            nitrite += toNitrite;

            nitriteBacteria = Colony(nitriteBacteria, nitrite / perUnit, room, n.nitriteBacteriaGrowth, starving);
            float toNitrate = Mathf.Min(nitrite, nitriteBacteria * perUnit);
            nitrite -= toNitrate;
            nitrate += toNitrate * n.nitratePerNitrite;

            // Plants take nitrate (and melting ones give ammonia back), then algae eat what's left over.
            float plantAmmonia = 0f;
            PlantsNitrogen(ref plantAmmonia, ref nitrate);
            pendingAmmonia += Mathf.Max(0f, plantAmmonia);
            if (algaeStage > AlgaeStage.Clear) nitrate -= n.algaeNitrateUptake * (int)algaeStage;

            ammonia = Mathf.Max(0f, ammonia);
            nitrite = Mathf.Max(0f, nitrite);
            nitrate = Mathf.Max(0f, nitrate);
        }

        float Colony(float colony, float food, float room, float growth, float starving)
        {
            var n = N;
            if (food > colony) colony += Mathf.Min(food - colony, Mathf.Max(n.bacteriaFloor, colony) * growth);
            else if (colony > food * n.bacteriaMargin) colony -= (colony - food * n.bacteriaMargin) * starving;
            return Mathf.Clamp(colony, n.bacteriaFloor, Mathf.Max(n.bacteriaFloor, room));
        }

        partial void NitrogenFryDirt(ref float dirt)
        {
            // Fry feel ammonia and nitrite (what the tubes show), not nitrate below their kind's limit.
            if (!NitrogenOn) return;
            dirt = Mathf.Clamp01(ammonia * N.qualityPerAmmonia + nitrite * N.qualityPerNitrite);
        }

        partial void NitrogenPollute(float amount, ref bool handled)
        {
            if (!NitrogenOn) return;
            handled = true;
            pendingAmmonia += amount * 100f * N.ammoniaPerRotQuality * 0.01f / Dilution;
        }

        partial void NitrogenTreatWater(ref float qualityAdded)
        {
            if (!NitrogenOn) return;
            qualityAdded = 0f;
            float keep = 1f - Mathf.Clamp01(N.conditionerDetox);
            ammonia *= keep;
            nitrite *= keep;
            waterQuality = QualityFromNitrogen;
        }

        partial void NitrogenAlgaeLoad(ref float load)
        {
            if (!NitrogenOn) return;
            var a = AlgaeRules;
            // Fish and food feed algae only through the nitrate they end up as.
            load = Mathf.Max(0f, a.naturalLoad * AlgaeSizeScale + nitrate * N.algaeLoadPerNitrate * AlgaeSizeScale + DecorationLoad);
            PlantsAlgaeShade(ref load);
            load = Mathf.Max(0f, load);
        }

        partial void NitrogenAlgaeCapacity(ref float capacity)
        {
            if (!NitrogenOn) return;
            // The filter houses bacteria; it doesn't hold algae back any more (unless the console says so).
            capacity -= FilterFishCapacity * AlgaeRules.filterCapacityShare * (1f - Mathf.Clamp01(N.filterAlgaeShare));
        }

        partial void NitrogenClean(ref float qualityRestored)
        {
            // A wipe scrapes the glass; only water changes take the waste out.
            if (NitrogenOn) qualityRestored = 0f;
        }

        partial void NitrogenDeepClean()
        {
            if (!NitrogenOn) return;
            EnsureBacteria();
            float keep = 1f - Mathf.Clamp01(N.deepCleanKillsBacteria);
            ammoniaBacteria = Mathf.Max(N.bacteriaFloor, ammoniaBacteria * keep);
            nitriteBacteria = Mathf.Max(N.bacteriaFloor, nitriteBacteria * keep);
            Dilute(N.deepCleanWaterChange);
            GameLog.Add($"The deep clean scrubbed {Title}'s filter and gravel too: most of its bacteria went with the dirt, so it will cycle again for a while.");
        }

        // ------------------------------------------------------------ the player's water jobs

        /// <summary>What a water change costs here (dechlorinator, by tank size).</summary>
        public int WaterChangePrice => Mathf.Max(0, Mathf.RoundToInt(Perks.Supplier(N.waterChangePrice) * Mathf.Max(1f, AlgaeSizeScale)));

        /// <summary>Takes this share of every level out, as fresh water does.</summary>
        void Dilute(float share)
        {
            float keep = 1f - Mathf.Clamp01(share);
            ammonia *= keep;
            nitrite *= keep;
            nitrate *= keep;
            pendingAmmonia *= keep;
            waterQuality = QualityFromNitrogen;
        }

        /// <summary>
        /// A water change (normal or big): replaces that share of the water, taking the same share of
        /// ammonia, nitrite and nitrate with it. The bacteria live on the surfaces and stay. A big one
        /// can shock sensitive fish. Limited per closed-shop session.
        /// </summary>
        public bool WaterChange(bool big)
        {
            var n = N;
            if (WaterChangesLeft <= 0)
            {
                GameLog.Add($"{Title} has had its water changes. It gets more at the next time step.");
                return false;
            }
            int price = WaterChangePrice;
            if (price > 0 && !Economy.TrySpend(price, $"a water change in {Title}", MoneyKind.Care)) return false;
            waterChangesLeft--;
            stepsSinceWaterChange = 0;
            float share = big ? n.bigChange : n.smallChange;
            Dilute(share);
            var shocked = new List<string>();
            if (big)
                foreach (var fish in new List<Fish>(residents))
                {
                    if (fish == null || fish.IsDead || fish.Species == null || fish.Species.rarity < n.shockFrom) continue;
                    if (!GameRandom.Chance(n.bigChangeShockChance)) continue;
                    fish.Health.Injure(n.bigChangeShock, "shock from a big water change");
                    shocked.Add(fish.FishName);
                }
            Progression.Award(XpTrack.Fishkeeping, n.xpWaterChange);
            Progression.Count(GoalKind.CleanTanks);
            Fx.Bubbles(InnerBounds.center, 16, SurfaceY, InnerBounds.extents.x * 0.6f);
            Fx.Text(InnerBounds.center + Vector3.up * innerSize.y * 0.3f, big ? "Big water change" : "Water change", UiTheme.Aqua, 18f);
            GameLog.Add($"Changed {share * 100f:0}% of the water in {Title}." + (shocked.Count > 0 ? $" Shocked by the change: {string.Join(", ", shocked)}." : "")
                        + (waterChangesLeft > 0 ? $" {waterChangesLeft} more here this time." : ""));
            return true;
        }

        /// <summary>Tests the water: the three tubes show the levels until the next time step.</summary>
        public bool TestWater()
        {
            int price = Perks.Supplier(N.testPrice);
            if (price > 0 && !Economy.TrySpend(price, $"a water test for {Title}", MoneyKind.Care)) return false;
            tested = true;
            testedAmmonia = ammonia;
            testedNitrite = nitrite;
            testedNitrate = nitrate;
            Progression.Award(XpTrack.Fishkeeping, N.xpTest);
            GameLog.Add($"Tested {Title}: ammonia {testedAmmonia:0.##} ppm, nitrite {testedNitrite:0.##} ppm, nitrate {testedNitrate:0} ppm.");
            return true;
        }

        /// <summary>A bottle of live bacteria: both colonies jump (up to what the tank can hold).</summary>
        public bool AddBottledBacteria()
        {
            var n = N;
            int price = Perks.Supplier(n.bottledBacteriaPrice);
            if (price > 0 && !Economy.TrySpend(price, $"bottled bacteria for {Title}", MoneyKind.Care)) return false;
            EnsureBacteria();
            float room = BacteriaRoom;
            ammoniaBacteria = Mathf.Min(room, ammoniaBacteria + n.bottledBacteria);
            nitriteBacteria = Mathf.Min(room, nitriteBacteria + n.bottledBacteria);
            GameLog.Add($"Poured a bottle of live bacteria into {Title}.");
            return true;
        }

        /// <summary>Fishless cycling: a measured dose of ammonia feeds the bacteria in an empty tank.</summary>
        public bool DoseAmmonia()
        {
            var n = N;
            int price = Perks.Supplier(n.ammoniaDosePrice);
            if (price > 0 && !Economy.TrySpend(price, $"ammonia for cycling {Title}", MoneyKind.Care)) return false;
            ammonia += n.ammoniaDose;
            waterQuality = QualityFromNitrogen;
            GameLog.Add($"Dosed {Title} with ammonia to feed its bacteria.");
            return true;
        }

        // ------------------------------------------------------------ how it reads to fish and the player

        /// <summary>
        /// How much the water's chemistry stresses this kind of fish (0..1): each reading over what
        /// its rarity tolerates adds stress for every whole tolerance it's over. Fry tolerate less
        /// (<paramref name="toleranceScale"/> under 1).
        /// </summary>
        public float NitrogenStress(Species species, float toleranceScale = 1f)
        {
            if (species == null) return 0f;
            var n = N;
            var t = n.ToleranceFor(species.rarity);
            float s = toleranceScale <= 0f ? 1f : toleranceScale;
            return Mathf.Clamp01(Over(ammonia, t.ammonia * s) * n.ammoniaStress + Over(nitrite, t.nitrite * s) * n.nitriteStress + Over(nitrate, t.nitrate * s) * n.nitrateStress);
        }

        static float Over(float level, float tolerance) => tolerance <= 0f ? 0f : Mathf.Max(0f, level / tolerance - 1f);

        /// <summary>The rough look of the water to anyone, judged against what common fish take: 0 fine, 1 off, 2 bad.</summary>
        public int RoughWater
        {
            get
            {
                var t = N.ToleranceFor(SpeciesRarity.Common);
                float worst = Mathf.Max(ammonia / Mathf.Max(0.01f, t.ammonia), Mathf.Max(nitrite / Mathf.Max(0.01f, t.nitrite), nitrate / Mathf.Max(0.01f, t.nitrate)));
                return worst >= 1f ? 2 : worst >= 0.5f ? 1 : 0;
            }
        }

        /// <summary>Which colour on a test tube's chart a reading falls on (0 = the first).</summary>
        public static int TubeColour(float level, List<float> scale)
        {
            int index = 0;
            if (scale != null)
                for (int i = 0; i < scale.Count; i++)
                    if (level >= scale[i] - 1e-4f) index = i;
            return index;
        }

        /// <summary>An old save's tank (from before the cycle): its bacteria match its fish, and its nitrate comes from how dirty it was.</summary>
        void SettleCycled()
        {
            float need = Mathf.Max(BacteriaNeeded, 3f) * 1.2f;
            ammoniaBacteria = nitriteBacteria = need;
            ammonia = nitrite = 0f;
            nitrate = (1f - waterQuality) * 60f;
            pendingAmmonia = 0f;
            if (NitrogenOn) waterQuality = QualityFromNitrogen;
        }

        // Hooks for the other redesign modules: tank types (Roles/), breeder gear (Breeding/) and living plants (Plants/).
        partial void RolesSurfaceRoom(ref float room);
        partial void RolesWaterChanges(ref int changes);
        partial void RolesStarving(ref float starving);
        partial void GearBacteriaRoom(ref float room);
        partial void GearAutoWaterChange(ref float share);
        partial void PlantsBacteriaRoom(ref float room);
        partial void PlantsNitrogen(ref float ammoniaOut, ref float nitrate);
        partial void PlantsAlgaeShade(ref float load);

        // ------------------------------------------------------------ saving

        partial void SaveNitrogen(TankSave s)
        {
            EnsureBacteria();
            s.nitrogen = new NitrogenSave
            {
                saved = true, ammonia = ammonia, nitrite = nitrite, nitrate = nitrate, ammoniaBacteria = ammoniaBacteria, nitriteBacteria = nitriteBacteria,
                pending = pendingAmmonia, changesLeft = WaterChangesLeft, tested = tested, testedAmmonia = testedAmmonia, testedNitrite = testedNitrite,
                testedNitrate = testedNitrate, stepsSinceChange = stepsSinceWaterChange,
            };
        }

        partial void LoadNitrogen(TankSave s)
        {
            var n = s.nitrogen;
            if (n == null || !n.saved)
            {
                SettleCycled();
                return;
            }
            ammonia = Mathf.Max(0f, n.ammonia);
            nitrite = Mathf.Max(0f, n.nitrite);
            nitrate = Mathf.Max(0f, n.nitrate);
            ammoniaBacteria = Mathf.Max(0f, n.ammoniaBacteria);
            nitriteBacteria = Mathf.Max(0f, n.nitriteBacteria);
            pendingAmmonia = Mathf.Max(0f, n.pending);
            waterChangesLeft = Mathf.Max(0, n.changesLeft);
            tested = n.tested;
            testedAmmonia = n.testedAmmonia;
            testedNitrite = n.testedNitrite;
            testedNitrate = n.testedNitrate;
            stepsSinceWaterChange = Mathf.Max(0, n.stepsSinceChange);
            if (NitrogenOn) waterQuality = QualityFromNitrogen;
        }

        /// <summary>Developer: clean, fully cycled water.</summary>
        public void DevCycle()
        {
            ammonia = nitrite = nitrate = 0f;
            float need = Mathf.Max(BacteriaNeeded, 3f) * 1.3f;
            ammoniaBacteria = nitriteBacteria = need;
            waterQuality = QualityFromNitrogen;
        }
    }
}

namespace FishBreeder.Core
{
    [System.Serializable]
    public class NitrogenSave
    {
        public bool saved;
        public float ammonia, nitrite, nitrate, ammoniaBacteria, nitriteBacteria, pending;
        public int changesLeft;
        public bool tested;
        public float testedAmmonia, testedNitrite, testedNitrate;
        public int stepsSinceChange;
    }

    public partial class TankSave
    {
        /// <summary>The tank's nitrogen cycle (Water/); missing in saves from before it.</summary>
        public NitrogenSave nitrogen;
    }
}
