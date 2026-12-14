using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Store;

namespace FishBreeder.Sim
{
    /// <summary>A pacing bot fits its breeder tanks with gear, in the list's order, as it unlocks and the money allows.</summary>
    public partial class PacingBot
    {
        partial void BotGear()
        {
            var rules = Balance.Data.breederGear;
            if (rules == null || !rules.enabled || rules.items == null) return;
            foreach (var t in OwnTanks())
            {
                if (t.Role != TankRole.Breeder) continue;
                foreach (var item in rules.items)
                {
                    if (item == null || t.Tank.HasGear(item.id) || !Progression.IsUnlocked(XpTrack.Fishkeeping, item.unlockLevel)) continue;
                    int price = Perks.Supplier(item.price);
                    // The cheap essentials (under $50) are care; the rest wait until there's money to spare.
                    // Only bots that upgrade gear (Breeder) go past the essentials, so Cautious stays the no-upgrades baseline.
                    bool essential = price < 50;
                    if (!essential && !style.upgradesGear) break;
                    if (!(essential ? Economy.Money >= price + style.reserve / 2 : CanSpendOutsideGoal(price * 2))) break;
                    if (!Does() || !t.Tank.BuyGear(item)) break;
                    Count("gearBought");
                    Events.Add($"{item.name.ToLower()} for {t.Title}");
                }
            }
        }
    }

    public partial class PacingRun
    {
        static partial void SampleGear(StoreLayout store, PacingBot bot, Dictionary<string, float> m)
        {
            var rules = Balance.Data.breederGear;
            if (rules == null || rules.items == null) return;
            int owned = 0, breeders = 0;
            foreach (var t in store.Tanks)
            {
                if (t.Role != TankRole.Breeder) continue;
                breeders++;
                foreach (var item in rules.items) if (item != null && t.Tank.HasGear(item.id)) owned++;
            }
            m["breederTanks"] = breeders;
            m["gearOwned"] = owned;
        }
    }
}
