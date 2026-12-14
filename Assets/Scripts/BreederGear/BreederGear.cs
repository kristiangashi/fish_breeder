using System;
using System.Collections.Generic;
using FishBreeder.Core;
using FishBreeder.Genetics;
using FishBreeder.Store;
using UnityEngine;

namespace FishBreeder.Core
{
    /// <summary>What a piece of breeder gear does (one per piece, set on its row).</summary>
    public enum BreederGearEffect { IntakeGuard, SpongeFilter, SpawningMop, BreedingBox, Hatchery, DripChanger }

    /// <summary>
    /// Breeder tank gear (redesign module 4): upgrades only a breeder tank can use, bought once per
    /// tank on its Breeding tab. A breeder tank with an ordinary filter loses fry to its intake
    /// unless the intake is guarded. Gear stays in a tank that changes type, but only works while
    /// it's a breeder tank.
    /// </summary>
    [Serializable]
    public class BreederGearBalance
    {
        [Tooltip("Off: no breeder gear in the game, and filters don't suck up fry.")]
        public bool enabled = true;
        [Tooltip("Fry lost to a working filter's intake in a breeder tank with no intake guard, each per time step.")]
        [Range(0f, 1f)] public float intakeFryLoss = 0.05f;
        public List<BreederGearItem> items = BreederGearItem.CreateDefaults();

        public BreederGearItem Find(string id)
        {
            if (items != null) foreach (var i in items) if (i != null && i.id == id) return i;
            return null;
        }
    }

    [Serializable]
    public class BreederGearItem
    {
        public string id;
        public string name;
        public string blurb;
        public BreederGearEffect effect;
        public int price = 25;
        [Tooltip("Fishkeeping level needed to buy it.")]
        public int unlockLevel = 1;
        [Tooltip("What it does, by effect: Sponge filter: bacteria room (tiny fish). Spawning mop: breeding chance multiplier with egg-layers. Breeding box: share of fry deaths it saves. Hatchery: fry growth multiplier. Drip changer: share of the water changed every time step.")]
        public float amount = 1f;
        [Tooltip("Hatchery: fry deaths per time step it saves (taken off the chance). Spawning mop: share of egg deaths it saves.")]
        public float amount2;

        static BreederGearItem Make(string id, string name, string blurb, BreederGearEffect effect, int price, int level, float amount, float amount2 = 0f) =>
            new BreederGearItem { id = id, name = name, blurb = blurb, effect = effect, price = price, unlockLevel = level, amount = amount, amount2 = amount2 };

        public static List<BreederGearItem> CreateDefaults() => new List<BreederGearItem>
        {
            Make("IntakeGuard", "Intake guard", "A sponge over the filter intake: fry can't be sucked in.", BreederGearEffect.IntakeGuard, 15, 1, 0f),
            Make("SpongeFilter", "Air-driven sponge filter", "Gentle, fry-safe, and its foam holds lots of bacteria.", BreederGearEffect.SpongeFilter, 60, 3, 8f),
            Make("SpawningMop", "Spawning mop", "Yarn strands egg-layers spawn in, and the eggs stay hidden.", BreederGearEffect.SpawningMop, 25, 5, 1.4f, 0.5f),
            Make("BreedingBox", "Breeding box", "A floating box that keeps fry away from hungry adults.", BreederGearEffect.BreedingBox, 35, 8, 0.4f),
            Make("Hatchery", "Brine shrimp hatchery", "Live baby brine shrimp: fry grow faster and stronger.", BreederGearEffect.Hatchery, 90, 12, 1.5f, 0.02f),
            Make("DripChanger", "Drip water changer", "Slowly swaps the water all day, every day.", BreederGearEffect.DripChanger, 300, 20, 0.12f),
        };
    }

    public partial class BalanceData
    {
        public BreederGearBalance breederGear = new BreederGearBalance();
    }

    [Serializable]
    public class GearSave
    {
        public List<string> items = new List<string>();
    }

    public partial class TankSave
    {
        /// <summary>Breeder gear bought for the tank (BreederGear/).</summary>
        public GearSave gear;
    }
}

namespace FishBreeder
{
    public partial class Tank
    {
        readonly HashSet<string> gear = new HashSet<string>();

        static BreederGearBalance GearRules => Balance.Data.breederGear;
        static bool GearOn => GearRules != null && GearRules.enabled;

        public bool HasGear(string id) => gear.Contains(id);

        /// <summary>Gear of this kind that's bought and working (only in a breeder tank), or null.</summary>
        public BreederGearItem ActiveGear(BreederGearEffect effect)
        {
            if (!GearOn || Role != Store.TankRole.Breeder) return null;
            foreach (var id in gear)
            {
                var item = GearRules.Find(id);
                if (item != null && item.effect == effect) return item;
            }
            return null;
        }

        public bool BuyGear(BreederGearItem item)
        {
            if (item == null || gear.Contains(item.id)) return false;
            int price = Perks.Supplier(item.price);
            if (!Economy.TrySpend(price, $"{item.name.ToLower()} for {Title}", MoneyKind.Care)) return false;
            gear.Add(item.id);
            Progression.Award(XpTrack.Fishkeeping, 2);
            GameLog.Add($"Fitted {Title} with a {item.name.ToLower()}.");
            return true;
        }

        partial void GearBacteriaRoom(ref float room)
        {
            var sponge = ActiveGear(BreederGearEffect.SpongeFilter);
            if (sponge != null) room += Mathf.Max(0f, sponge.amount);
        }

        partial void GearAutoWaterChange(ref float share)
        {
            var drip = ActiveGear(BreederGearEffect.DripChanger);
            if (drip != null) share = Mathf.Max(share, Mathf.Clamp01(drip.amount));
        }

        partial void SaveGear(TankSave s) => s.gear = new GearSave { items = new List<string>(gear) };

        partial void LoadGear(TankSave s)
        {
            gear.Clear();
            if (s.gear?.items != null) foreach (var id in s.gear.items) if (!string.IsNullOrEmpty(id)) gear.Add(id);
        }
    }

    public partial class Fish
    {
        partial void GearFryGrowth(ref float rate)
        {
            var hatchery = Tank != null ? Tank.ActiveGear(BreederGearEffect.Hatchery) : null;
            if (hatchery != null) rate *= Mathf.Max(1f, hatchery.amount);
        }
    }

    public partial class EggClutch
    {
        partial void GearEggLoss(ref float chance)
        {
            var mop = Tank != null ? Tank.ActiveGear(BreederGearEffect.SpawningMop) : null;
            if (mop != null) chance *= 1f - Mathf.Clamp01(mop.amount2);
        }
    }
}

namespace FishBreeder.Shop
{
    public static partial class TimeStep
    {
        static partial void GearBreedingChance(StoreTank tank, ref float chance)
        {
            var mop = tank != null ? tank.Tank.ActiveGear(BreederGearEffect.SpawningMop) : null;
            if (mop == null) return;
            int layers = 0, adults = 0;
            foreach (var fish in tank.Tank.Residents)
            {
                if (fish == null || fish.IsDead || fish.Stage != LifeStage.Adult) continue;
                adults++;
                if (fish.Species.reproduction != Reproduction.Livebearer) layers++;
            }
            if (adults > 0 && layers * 2 >= adults) chance *= Mathf.Max(1f, mop.amount);
        }

        /// <summary>A working filter with an open intake (not the sponge filter model, no guard, no sponge filter gear).</summary>
        public static bool SucksUpFry(Tank t)
        {
            if (t == null || !t.FilterWorking || t.ActiveGear(BreederGearEffect.IntakeGuard) != null || t.ActiveGear(BreederGearEffect.SpongeFilter) != null) return false;
            var info = t.GetEquipment(EquipmentKind.Filter)?.Info;
            return info == null || info.name == null || !info.name.Contains("Sponge");
        }

        static partial void GearFryLoss(StoreTank tank, Fish fry, ref float chance)
        {
            var rules = Balance.Data.breederGear;
            if (rules == null || !rules.enabled || tank == null || tank.Role != TankRole.Breeder) return;
            var t = tank.Tank;
            if (SucksUpFry(t)) chance += rules.intakeFryLoss;
            var box = t.ActiveGear(BreederGearEffect.BreedingBox);
            if (box != null) chance *= 1f - Mathf.Clamp01(box.amount);
            var hatchery = t.ActiveGear(BreederGearEffect.Hatchery);
            if (hatchery != null) chance -= Mathf.Max(0f, hatchery.amount2);
        }
    }
}

namespace FishBreeder.Core
{
    public partial class FishTankHUD
    {
        bool gearOpen;

        /// <summary>The breeder tank's gear on its Breeding tab: what it has, and what it can buy.</summary>
        partial void DrawBreederGear(bool can)
        {
            var rules = Balance.Data.breederGear;
            if (rules == null || !rules.enabled || rules.items == null) return;
            bool breeder = storeTank != null && storeTank.Role == TankRole.Breeder;
            int owned = 0;
            foreach (var item in rules.items) if (item != null && tank.HasGear(item.id)) owned++;
            if (!breeder && owned == 0) return;
            if (ui.Button($"Breeder gear ({owned} of {rules.items.Count}) {(gearOpen ? "▲" : "▼")}", "fb-button", true, "Upgrades only breeder tanks can use")) gearOpen = !gearOpen;
            if (!breeder) ui.Label("<i>Breeder gear only works in a breeder tank.</i>", "fb-small");
            else if (Shop.TimeStep.SucksUpFry(tank) && rules.intakeFryLoss > 0f)
                ui.Label($"<color={UiTheme.CoralHex}>The filter's intake sucks up fry: guard it or use a sponge filter.</color>", "fb-small");
            if (!gearOpen) return;
            foreach (var item in rules.items)
            {
                if (item == null) continue;
                ui.BeginRow("fb-row");
                if (tank.HasGear(item.id)) ui.Label($"<color={UiTheme.LeafHex}>✓</color> {item.name}", "fb-text fb-grow").tooltip = item.blurb;
                else if (!Progression.IsUnlocked(XpTrack.Fishkeeping, item.unlockLevel))
                    ui.Label($"<color=#8899aa>{item.name}: {Progression.LockText(XpTrack.Fishkeeping, item.unlockLevel)}</color>", "fb-small fb-grow").tooltip = item.blurb;
                else
                {
                    int price = Perks.Supplier(item.price);
                    if (ui.Button($"{item.name}  {Economy.Format(price)}", "fb-button fb-grow", can && breeder && Economy.CanAfford(price), item.blurb)) tank.BuyGear(item);
                }
                ui.Pop();
            }
        }
    }
}
