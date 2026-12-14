using System.Collections.Generic;
using FishBreeder.Store;

namespace FishBreeder.Sim
{
    public partial class PacingRun
    {
        /// <summary>Display tanks, and how many are Mature and Self-sustaining.</summary>
        static partial void SampleRoles(StoreLayout store, PacingBot bot, Dictionary<string, float> m)
        {
            int displays = 0, mature = 0, self = 0;
            foreach (var t in store.Tanks)
            {
                if (t.Role != TankRole.Display) continue;
                displays++;
                if (t.Tank.IsMature) mature++;
                if (t.Tank.IsSelfSustaining) self++;
            }
            m["displayTanks"] = displays;
            m["matureDisplays"] = mature;
            m["selfSustainingDisplays"] = self;
        }
    }
}
