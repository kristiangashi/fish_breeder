using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Genetics;
using FishBreeder.Store;
using UnityEngine;

namespace FishBreeder.Sim
{
    /// <summary>
    /// How a pacing bot looks after the nitrogen cycle: wipes only for algae on the glass, tests
    /// for tanks with fussy fish or fry (or when the water looks off), water changes when a test
    /// says so (or on a routine when untested), and bottled bacteria for a tank still cycling.
    /// Careless bots test less and forget more.
    /// </summary>
    public partial class PacingBot
    {
        partial void BotWaterCare(StoreTank t, ref bool handled)
        {
            if (!Tank.NitrogenOn) return;
            handled = true;
            var tank = t.Tank;
            var n = Balance.Data.nitrogen;
            Sessions++;
            bool overloaded = tank.FishLoad > tank.FilterFishCapacity;
            if (overloaded) OverloadedSessions++;

            if (tank.InBloom) { if (Does()) PlayerActions.DeepClean(t); }
            else
                while (tank.TooMuchAlgae && tank.CleansLeft > 0 && Does())
                {
                    if (!PlayerActions.Clean(t)) break;
                    Wipes++;
                    if (overloaded) WipesOverloaded++;
                }

            // The fussiest fish here decides how clean the water must be; fry need it cleaner still.
            var rarest = SpeciesRarity.Common;
            bool fry = false;
            foreach (var fish in tank.Residents)
            {
                if (fish == null || fish.IsDead || fish.Species == null) continue;
                if (fish.Stage == LifeStage.Fry) fry = true;
                if (!fish.IdentityHidden && fish.Species.rarity > rarest) rarest = fish.Species.rarity;
            }
            var tol = n.ToleranceFor(rarest);
            float scale = fry ? 0.5f : 1f;
            bool rough = tank.RoughWater >= 1;
            bool sensitive = rarest >= SpeciesRarity.Uncommon || fry;
            if (!tank.TestedThisStep && (rough || sensitive && style.care >= 0.9f) && Does() && tank.TestWater()) Count("tests");

            float a, b, c;
            bool need, big;
            if (tank.TestedThisStep)
            {
                a = tank.TestedAmmonia; b = tank.TestedNitrite; c = tank.TestedNitrate;
                need = a > tol.ammonia * 0.5f * scale || b > tol.nitrite * 0.5f * scale || c > tol.nitrate * 0.6f;
                big = a > tol.ammonia * scale || b > tol.nitrite * scale || c > tol.nitrate;
            }
            else
            {
                a = b = c = 0f;
                // Untested: change when it looks off, or every few days as a routine.
                need = rough || tank.StepsSinceWaterChange >= 8;
                big = rough && tank.RoughWater >= 2;
            }
            if (need) ChoreSessions++;
            int changes = 0;
            while (need && tank.WaterChangesLeft > 0 && changes < 3 && Does())
            {
                bool bigOne = big && changes == 0;
                if (!tank.WaterChange(bigOne)) break;
                changes++;
                Count("waterChanges");
                if (!tank.TestedThisStep) break;
                // The player knows a change takes out its share: what the test would read now.
                float keep = 1f - (bigOne ? n.bigChange : n.smallChange);
                a *= keep; b *= keep; c *= keep;
                need = a > tol.ammonia * 0.5f * scale || b > tol.nitrite * 0.5f * scale || c > tol.nitrate * 0.6f;
                big = false;
            }

            // A tank still cycling with fish that mind it gets a bottle of bacteria.
            int bottle = Perks.Supplier(n.bottledBacteriaPrice);
            if (tank.Residents.Count > 0 && tank.Cycle != CycleState.Cycled && (rough || sensitive) && CanSpendOutsideGoal(bottle) && Does() && tank.AddBottledBacteria())
                Count("bottles");

            if (tank.RoughWater >= 1 || tank.NitrogenStressWorst() > 0f)
            {
                if (overloaded) OverwhelmedOverloaded++;
                else OverwhelmedWithinFilter++;
            }
        }
    }

    public partial class PacingRun
    {
        /// <summary>The water in the tanks with fish: average and worst ammonia, nitrite and nitrate, and how many are cycled.</summary>
        static partial void SampleWater(StoreLayout store, PacingBot bot, Dictionary<string, float> m)
        {
            if (!Tank.NitrogenOn) return;
            int tanks = 0, cycled = 0, stressed = 0;
            float a = 0f, b = 0f, c = 0f, maxA = 0f, maxB = 0f, maxC = 0f;
            foreach (var t in store.Tanks)
            {
                if (t.Role == TankRole.Exhibit || t.Role == TankRole.Holding || t.Tank.Residents.Count == 0) continue;
                var tank = t.Tank;
                tanks++;
                if (tank.Cycle == CycleState.Cycled) cycled++;
                if (tank.NitrogenStressWorst() > 0f) stressed++;
                a += tank.Ammonia; b += tank.Nitrite; c += tank.Nitrate;
                maxA = Mathf.Max(maxA, tank.Ammonia); maxB = Mathf.Max(maxB, tank.Nitrite); maxC = Mathf.Max(maxC, tank.Nitrate);
            }
            m["nitrogenTanks"] = tanks;
            m["tanksCycled"] = cycled;
            m["tanksStressedWater"] = stressed;
            if (tanks == 0) return;
            m["ammonia"] = a / tanks; m["nitrite"] = b / tanks; m["nitrate"] = c / tanks;
            m["maxAmmonia"] = maxA; m["maxNitrite"] = maxB; m["maxNitrate"] = maxC;
        }
    }
}

namespace FishBreeder
{
    public partial class Tank
    {
        /// <summary>The most any fish here is stressed by the water's chemistry (0 none).</summary>
        public float NitrogenStressWorst()
        {
            float worst = 0f;
            foreach (var fish in residents)
                if (fish != null && !fish.IsDead && fish.Species != null) worst = Mathf.Max(worst, NitrogenStress(fish.Species));
            return worst;
        }
    }
}
