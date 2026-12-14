using System.Collections.Generic;
using FishBreeder.Core;
using UnityEngine;

namespace FishBreeder.Health
{
    /// <summary>The nitrogen cycle's side of a fish's health: its water stress, and what its status window says about the water.</summary>
    public partial class FishHealth
    {
        static partial void NitrogenWaterStress(Genetics.Species species, Tank tank, ref float stress)
        {
            if (!Tank.NitrogenOn || tank == null) return;
            stress = tank.NitrogenStress(species);
        }

        /// <summary>
        /// With a test this session the window names the reading that's too high; without one, a
        /// fish shows only what a keeper would see: gasping (ammonia), dull gills and listlessness
        /// (nitrite) or faded colours (nitrate). Easy fish rarely show anything at all.
        /// </summary>
        static partial void NitrogenWaterNotes(Genetics.Species species, Tank tank, List<string> notes, ref bool handled)
        {
            if (!Tank.NitrogenOn || tank == null || species == null) return;
            handled = true;
            var n = Balance.Data.nitrogen;
            var t = n.ToleranceFor(species.rarity);
            bool a = tank.Ammonia > t.ammonia, b = tank.Nitrite > t.nitrite, c = tank.Nitrate > t.nitrate;
            if (!a && !b && !c) return;
            if (tank.TestedThisStep)
            {
                if (a) notes.Add($"Ammonia {tank.TestedAmmonia:0.##} ppm is too much for it (takes {t.ammonia:0.##})");
                if (b) notes.Add($"Nitrite {tank.TestedNitrite:0.##} ppm is too much for it (takes {t.nitrite:0.##})");
                if (c) notes.Add($"Nitrate {tank.TestedNitrate:0} ppm is too much for it (takes {t.nitrate:0})");
                return;
            }
            if (a) notes.Add("Gasping at the surface: test the water");
            if (b) notes.Add("Listless, with dull gills: test the water");
            if (c) notes.Add("Colours fading: test the water");
        }
    }
}
