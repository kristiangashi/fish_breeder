using System.Collections.Generic;
using FishBreeder.Core;
using UnityEngine;

namespace FishBreeder.Core
{
    /// <summary>
    /// The nitrogen cycle on the aquarium's Care tab: the water jobs (water changes, a test, bottled
    /// bacteria, ammonia for fishless cycling) up with the other chores, and the Cycle meter and the
    /// last test's three tubes down in the tank's readings.
    /// </summary>
    public partial class FishTankHUD
    {
        static readonly string[] CycleInfo =
        {
            "Fish waste and leftover food turn into ammonia (the yellow test). Good bacteria eat ammonia and make nitrite (the pink test). A second kind of bacteria eats nitrite and makes nitrate (the purple test). Ammonia and nitrite are poison; nitrate is mostly harmless, but it feeds algae.",
            "A new tank has hardly any bacteria. They grow to match the waste they get, which takes a few days. Until then the tank is cycling: first ammonia builds up, then nitrite. The Cycle meter shows how far along it is. Bottled bacteria speeds it up; an empty tank can be cycled with a dose of ammonia before fish go in.",
            "Water changes take out some of everything. The bacteria live in the gravel and the filter, so they stay. A deep clean scrubs them away, so the tank cycles again.",
            "Easy fish shrug off a cycling tank. Rare fish don't: they need a cycled tank and clean tests. They only show it by gasping, dull gills or fading colours, so test the water when you keep them.",
            "Plants and algae eat nitrate. A tank with enough plants barely needs water changes; a bare one needs them often, or the algae takes over.",
        };

        static readonly string[] AmmoniaColours = { "#f2e85c", "#d6e05a", "#b5d35a", "#8cc35c", "#5ea95e", "#3a8a5c" };
        static readonly string[] NitriteColours = { "#a9d8ef", "#e6b8da", "#e690c6", "#dc68b2", "#c84391", "#a52272" };
        static readonly string[] NitrateColours = { "#f5eaa0", "#f3c98c", "#ef9f7a", "#e2716f", "#c94a75", "#8f2f73" };

        /// <summary>The water jobs, under the cleaning buttons.</summary>
        partial void DrawNitrogenCare(bool can)
        {
            if (!Tank.NitrogenOn) return;
            var n = Balance.Data.nitrogen;
            int changePrice = tank.WaterChangePrice;
            int left = tank.WaterChangesLeft;
            ui.BeginRow("fb-row fb-pair");
            if (ui.Button($"Water change {n.smallChange * 100f:0}% ({left} left)" + (changePrice > 0 ? $"  {Economy.Format(changePrice)}" : ""), "fb-button fb-grow",
                    can && left > 0 && Economy.CanAfford(changePrice), "Swaps some water for fresh: takes out ammonia, nitrite and nitrate alike. The bacteria stay."))
                tank.WaterChange(false);
            bool shocks = false;
            foreach (var fish in tank.Residents) if (fish != null && !fish.IsDead && fish.Species != null && fish.Species.rarity >= n.shockFrom) shocks = true;
            if (ui.Button($"Big change {n.bigChange * 100f:0}%", "fb-button fb-grow", can && left > 0 && Economy.CanAfford(changePrice),
                    "Twice the change, for a tank in trouble. Sensitive fish can be shocked by it."))
                Confirm(shocks ? $"Rare fish can be shocked by a big water change ({n.bigChangeShockChance * 100f:0}% each)." : null, () => tank.WaterChange(true));
            ui.Pop();
            int test = Perks.Supplier(n.testPrice), bacteria = Perks.Supplier(n.bottledBacteriaPrice);
            ui.BeginRow("fb-row fb-pair");
            if (ui.Button($"Test water  {Economy.Format(test)}", "fb-button fb-grow", can && !tank.TestedThisStep && Economy.CanAfford(test),
                    tank.TestedThisStep ? "Tested: see the tubes under Tank below" : "Ammonia, nitrite and nitrate: the result shows until the next time step"))
                tank.TestWater();
            if (ui.Button($"Bottled bacteria  {Economy.Format(bacteria)}", "fb-button fb-grow", can && Economy.CanAfford(bacteria) && tank.Cycle != CycleState.Cycled,
                    tank.Cycle == CycleState.Cycled ? "The tank is cycled: it has all the bacteria its fish need" : "Live bacteria: the tank cycles much faster"))
                tank.AddBottledBacteria();
            ui.Pop();
            if (tank.Residents.Count == 0 && tank.Cycle != CycleState.Cycled)
            {
                int dose = Perks.Supplier(n.ammoniaDosePrice);
                if (ui.Button($"Dose ammonia (fishless cycle)  {Economy.Format(dose)}", "fb-button", can && Economy.CanAfford(dose),
                        "Feeds the bacteria in an empty tank so it's cycled before any fish go in"))
                    tank.DoseAmmonia();
            }
        }

        /// <summary>The Cycle meter in place of the old water quality bar, the rough look of the water, and the last test's tubes.</summary>
        partial void DrawNitrogenSpecs(ref bool drawn)
        {
            if (!Tank.NitrogenOn) return;
            drawn = true;
            var state = tank.Cycle;
            float progress = tank.CycleProgress;
            ui.BeginRow("fb-row fb-stat");
            ui.BeginRow("fb-row fb-stat__name");
            ui.Label("Cycle", "fb-text");
            if (ui.Button("i", "fb-button fb-info-button", true, "What is this?")) OpenInfo("The nitrogen cycle", CycleInfo);
            ui.Pop();
            var colour = state == CycleState.Cycled ? UiTheme.Leaf : state == CycleState.Uncycled ? UiTheme.Coral : UiTheme.Sun;
            ui.Bar(progress, colour, "fb-bar fb-stat__bar", "How much of the bacteria its fish need the tank has grown");
            ui.Label($"<color=#{ColorUtility.ToHtmlStringRGB(colour)}>{Tank.CycleName(state)}</color>", "fb-text fb-stat__value");
            ui.Label("", "fb-text fb-stat__arrows");
            ui.Pop();

            int rough = tank.RoughWater;
            string look = rough == 0 ? $"<color={UiTheme.LeafHex}>looks fine</color>" : rough == 1 ? $"<color={UiTheme.SunHex}>a little cloudy</color>" : $"<color={UiTheme.CoralHex}>cloudy and smelly</color>";
            ui.Label($"Water {look}" + (tank.TestedThisStep ? "" : "  <size=10>(test it to know for sure)</size>"), "fb-small");
            DrawRoleBadges();

            if (!tank.TestedThisStep) return;
            var n = Balance.Data.nitrogen;
            Tube("Ammonia", tank.TestedAmmonia, "0.##", n.ammoniaScale, AmmoniaColours);
            Tube("Nitrite", tank.TestedNitrite, "0.##", n.nitriteScale, NitriteColours);
            Tube("Nitrate", tank.TestedNitrate, "0", n.nitrateScale, NitrateColours);
            var bothered = new List<string>();
            var seen = new HashSet<string>();
            foreach (var fish in tank.Residents)
            {
                if (fish == null || fish.IsDead || fish.IdentityHidden || fish.Species == null || !seen.Add(fish.Species.id)) continue;
                if (tank.NitrogenStress(fish.Species) > 0f) bothered.Add(fish.Species.displayName);
            }
            if (bothered.Count > 0) ui.Label($"<color={UiTheme.CoralHex}>Too much for: {string.Join(", ", bothered)}</color>", "fb-small");
        }

        /// <summary>Hook for the tank types module (Roles/): a display tank's Mature and Self-sustaining badges.</summary>
        partial void DrawRoleBadges();

        /// <summary>One test tube: its colour on the chart, the reading and its name.</summary>
        void Tube(string name, float level, string format, List<float> scale, string[] colours)
        {
            int index = Mathf.Clamp(Tank.TubeColour(level, scale), 0, colours.Length - 1);
            ui.Label($"<color={colours[index]}>■■</color>  {name} {level.ToString(format)} ppm", "fb-small");
        }
    }
}
