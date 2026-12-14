using System;
using System.Collections.Generic;
using FishBreeder.Feeding;
using FishBreeder.Genetics;
using FishBreeder.Health;
using UnityEngine;

namespace FishBreeder.Core
{
    [Serializable]
    public class FoodBalance
    {
        public FoodType type;
        public string name;
        public string blurb;
        public int price;
        public int feedings;
        [Tooltip("Fishkeeping level needed to buy it.")]
        public int unlockLevel = 1;
        [Tooltip("Hunger one bite takes away (hunger runs 0..1).")]
        public float nutrition = 0.35f;
        [Tooltip("Multiplier on the chance a meal makes a fish sick.")]
        public float contamination = 1f;
        [Tooltip("Chance a piece is spoiled (4x as likely to make a fish sick).")]
        [Range(0f, 1f)] public float spoilChance;
        [Tooltip("How fast it sinks, metres per second. Bottom feeders only eat food near the sand.")]
        public float sinkSpeed = 0.07f;
        public Color color = new Color(0.55f, 0.4f, 0.25f);
    }

    /// <summary>
    /// One research project. Its bounty is posted once the Research level (and any project it
    /// builds on) allows; doing the bounty lets you start the research, which then needs this many
    /// research points (earned every night, more with a research budget) and teaches what it says.
    /// </summary>
    [Serializable]
    public class ResearchProjectBalance
    {
        public string id;
        public string name;
        [Tooltip("What finishing it teaches, shown to the player.")]
        public string teaches;
        [Tooltip("What the game shows once it's done.")]
        public ResearchUnlock unlock;
        [Tooltip("The bounty: what to do to be allowed to start the research.")]
        public MilestoneKind bounty;
        [Tooltip("How many times (for fish kept, kinds discovered and levels: how many at once).")]
        public int target = 1;
        [Tooltip("Research points the project needs once started. The bench earns points every night (see the research settings).")]
        public int points = 40;
        [Tooltip("Research level needed before the bounty is posted.")]
        public int level = 1;
        [Tooltip("Id of a project that has to be finished first (empty for none).")]
        public string requires = "";
        public int xpBounty = 20;
        public int xpResearch = 40;

        static ResearchProjectBalance Make(string id, string name, string teaches, ResearchUnlock unlock, MilestoneKind bounty, int target, int points, int level, string requires = "", int xpBounty = 20, int xpResearch = 40)
            => new ResearchProjectBalance { id = id, name = name, teaches = teaches, unlock = unlock, bounty = bounty, target = target, points = points, level = level, requires = requires, xpBounty = xpBounty, xpResearch = xpResearch };

        public static List<ResearchProjectBalance> CreateDefaults() => new List<ResearchProjectBalance>
        {
            Make("health_checkup", "Health check-ups", "The arrows by a fish's health and comfort open up to show why they're rising or falling, and by how much.", ResearchUnlock.HealthDetails, MilestoneKind.FeedFish, 40, 30, 1),
            Make("temperature", "Temperature preferences", "Learn the temperature range every fish you've discovered likes. The heater offers the best setting for a tank.", ResearchUnlock.Temperature, MilestoneKind.KeepFish, 12, 30, 1),
            Make("tank_mates", "Tank mate behaviour", "Health notes say exactly who a fish is afraid of, fights with or likes, and the journal lists how every kind you've discovered gets on.", ResearchUnlock.TankMates, MilestoneKind.DiscoverSpecies, 5, 45, 1),
            Make("water_testing", "Water testing kit", "Measure the pH of every tank: how acidic (below 7) or alkaline (above 7) the water is.", ResearchUnlock.WaterTesting, MilestoneKind.CleanTank, 30, 45, 2, "", 25, 50),
            Make("feeding", "Feeding study", "A fish shows it loves a food the first time it eats one of its favourites, and favourites you've seen already are written up.", ResearchUnlock.FavouriteFoods, MilestoneKind.HatchEggs, 40, 35, 2, "", 25, 50),
            Make("breeding", "Breeding biology", "The breeding tab explains why each fish isn't ready to breed, and you learn which kinds lay eggs and which give birth.", ResearchUnlock.Breeding, MilestoneKind.BreedFish, 30, 50, 2, "", 25, 50),
            Make("shoaling", "Shoaling behaviour", "Learn how many of its own kind each fish wants around it.", ResearchUnlock.Shoaling, MilestoneKind.GrowUp, 15, 35, 2, "", 25, 50),
            Make("pathology", "Fish pathology", "Sick fish show how far along their illness is and which medicine cures it.", ResearchUnlock.Pathology, MilestoneKind.CureFish, 8, 60, 3, "", 30, 60),
            Make("plants", "Plant preferences", "Learn which fish love plants in their tank.", ResearchUnlock.Plants, MilestoneKind.BuyDecoration, 12, 40, 3, "", 30, 60),
            Make("ph", "pH preferences", "Learn the pH range every fish you've discovered likes.", ResearchUnlock.Ph, MilestoneKind.KeepFish, 30, 80, 3, "water_testing", 30, 60),
            Make("lifespan", "Ageing study", "Learn how long each kind of fish lives before it starts to slow down.", ResearchUnlock.Lifespan, MilestoneKind.GrowUp, 50, 100, 4, "", 40, 80),
        };
    }

    /// <summary>
    /// Research: bounties (breed this, cure that) unlock research projects, and finished research
    /// makes the game tell you more. Like Civilization, the bench earns research points every night
    /// towards the project you're on: a base amount, plus more for the money you put in (the daily
    /// budget, paid each night), all sped up by the Research level.
    /// </summary>
    [Serializable]
    public class ResearchBalance
    {
        [Tooltip("Research points the bench earns every night with no money put in.")]
        public float basePointsPerDay = 10f;
        [Tooltip("Extra research points per dollar of the daily research budget.")]
        public float pointsPerDollar = 0.2f;
        [Tooltip("Most the player can put into research each day.")]
        public int maxDailyBudget = 500;
        [Tooltip("How much each +/- click changes the daily budget.")]
        public int budgetStep = 10;
        [Tooltip("Research speed = 1 + this x (Research level - 1): every night's points are multiplied by it.")]
        public float speedPerLevel = 0.2f;
        [Tooltip("Research XP each kind of fish you keep earns per time step.")]
        public int xpPerSpeciesPerStep = 2;
        [Tooltip("Ready projects that can wait in line behind the one at the bench.")]
        public int queueSize = 3;
        public List<ResearchProjectBalance> projects = ResearchProjectBalance.CreateDefaults();
    }

    /// <summary>A room of the shop. The first is open from the start; the rest are expansions, bought in order once reputation is high enough.</summary>
    [Serializable]
    public class SectionBalance
    {
        public string name;
        public int price;
        [Tooltip("Shopkeeping level needed to unlock it.")]
        public int unlockLevel = 1;
        [Tooltip("Reputation (in stars, 0 to 5) the shop needs before this room can be bought.")]
        public float starsNeeded;

        public static List<SectionBalance> CreateDefaults() => new List<SectionBalance>
        {
            new SectionBalance { name = "Main floor", price = 0 },
            // The second room is the last this shop grows into: the public aquarium (twice as deep,
            // with its own entrance and two big exhibits; its name comes from aquarium.roomName).
            // Later growth will be more shops. Rooms past it in an old file are ignored.
            new SectionBalance { name = "Public aquarium", price = 2500, starsNeeded = 1.5f },
        };
    }

    /// <summary>A size a tank can be, from the one every tank starts as to the biggest upgrade.</summary>
    [Serializable]
    public class TankSizeBalance
    {
        public string name;
        [Tooltip("Inside of the glass, in metres.")]
        public float width = 1.6f, height = 0.9f, depth = 0.7f;
        [Tooltip("Most tiny fish (tank fish) it holds. A soft limit: more fit, up to the hard limit, but they're overcrowded.")]
        public int capacity = 24;
        [Tooltip("Most small fish (the hybrids) it holds. A separate limit from the tiny fish, and a hard one.")]
        public int smallCapacity = 6;
        [Tooltip("Most medium fish it holds. A separate, hard limit.")]
        public int mediumCapacity = 4;
        [Tooltip("Most large fish it holds. A separate, hard limit.")]
        public int largeCapacity;
        [Tooltip("Cost to upgrade a tank to this size (the first size is what every tank starts as).")]
        public int upgradePrice;
        [Tooltip("Fishkeeping level needed.")]
        public int unlockLevel = 1;
        [Tooltip("Decorations it has room for.")]
        public int decorationSlots = 12;
        [Tooltip("Aquarium quality (from equipment and decorations) a tank needs before it can be upgraded to this size.")]
        public int qualityNeeded;

        public Vector3 Size => new Vector3(width, height, depth);
    }

    /// <summary>
    /// A box of eggs from the supplier. Each egg hatches a fish from the normal pool or, with a
    /// chance that shrinks for every rare egg already in the box, from the rare pool. So one rare
    /// fish in a box is far likelier than two, and two far likelier than three.
    /// </summary>
    [Serializable]
    public class EggTierBalance
    {
        public string id;
        public string name;
        public string blurb;
        public int price = 30;
        public int eggs = 5;
        [Tooltip("Fishkeeping level needed to buy it.")]
        public int unlockLevel = 1;
        [Tooltip("Rarest and commonest species of the normal pool.")]
        public SpeciesRarity normalMin, normalMax = SpeciesRarity.Uncommon;
        [Tooltip("In the normal pool each step up in rarity is this much less likely (1 = all equal).")]
        [Range(0f, 1f)] public float normalRarityFalloff = 0.4f;
        [Tooltip("Rarity of the rare pool.")]
        public SpeciesRarity rarePool = SpeciesRarity.Rare;
        [Tooltip("Chance the first egg is rare.")]
        [Range(0f, 1f)] public float rareChance = 0.05f;
        [Tooltip("The chance is multiplied by this for every rare egg already in the box.")]
        [Range(0f, 1f)] public float rareFalloff = 0.35f;
        public Color color = new Color(1f, 0.93f, 0.75f);
        public bool speckled;
        [Tooltip("Price of the same tier as a box of fry (as many fry as eggs). Fry boxes can hold any fish, egg boxes only egg-layers.")]
        public int fryPrice = 45;
        [Tooltip("Which fish this box can hatch, how likely each is, and from when. Made from the rarity settings above when empty.")]
        public List<EggHatchBalance> hatch = new List<EggHatchBalance>();
        [Tooltip("Species ids, comma separated: the box opens once you've raised Raise count of these fish to adulthood (empty = no goal).")]
        public string raiseSpecies = "";
        [Tooltip("How many of the Raise species fish you must raise to adulthood before you can buy this box (0 = no goal).")]
        public int raiseCount;
        [Tooltip("A box of saltwater (reef) fish, sold only for salt water tanks. Freshwater boxes hold only freshwater fish, and are sold only for freshwater tanks.")]
        public bool saltwater;

        /// <summary>Whether this box can hold this fish: salt water boxes hold only saltwater fish and freshwater boxes only freshwater ones.</summary>
        public bool SameWater(Species species) => species != null && species.IsSaltwater == saltwater;

        /// <summary>
        /// Fills empty hatch tables from the rarity settings, so the defaults play like the old
        /// rarity rules: normal-pool species share (1 - rare chance) by rarity falloff, and rare-pool
        /// species share the rare chance. Each species can hatch from its unlock level.
        /// </summary>
        public static void FillHatchTables(List<EggTierBalance> tiers, List<Species> species)
        {
            if (tiers == null || species == null) return;
            foreach (var tier in tiers)
            {
                if (tier == null) continue;
                if (tier.hatch == null) tier.hatch = new List<EggHatchBalance>();
                if (tier.hatch.Count > 0) continue;
                float normalTotal = 0f;
                int rareCount = 0;
                // A box that has its own fish (species marked "only in box" with its id) hatches only
                // those; every other box leaves them out. Fish that only live in the public aquarium
                // come from the seller's dives, so they get no share.
                bool ownFish = species.Exists(x => x != null && x.onlyInBox == tier.id);
                foreach (var s in species)
                {
                    if (s == null || s.eastWingOnly || (s.onlyInBox ?? "") != (ownFish ? tier.id : "") || !tier.SameWater(s)) continue;
                    if (s.rarity >= tier.normalMin && s.rarity <= tier.normalMax) normalTotal += Mathf.Pow(Mathf.Max(0.001f, tier.normalRarityFalloff), s.rarity - tier.normalMin);
                    else if (s.rarity == tier.rarePool) rareCount++;
                }
                foreach (var s in species)
                {
                    if (s == null || s.eastWingOnly || (s.onlyInBox ?? "") != (ownFish ? tier.id : "") || !tier.SameWater(s)) continue;
                    float weight = 0f;
                    if (s.rarity >= tier.normalMin && s.rarity <= tier.normalMax && normalTotal > 0f)
                        weight = (1f - tier.rareChance) * Mathf.Pow(Mathf.Max(0.001f, tier.normalRarityFalloff), s.rarity - tier.normalMin) / normalTotal;
                    else if (s.rarity == tier.rarePool && rareCount > 0) weight = tier.rareChance / rareCount;
                    if (weight <= 0f) continue;
                    tier.hatch.Add(new EggHatchBalance { species = s.id, weight = Mathf.Round(weight * 1000f) / 10f, fromLevel = s.unlockLevel });
                }
            }
        }
    }

    /// <summary>One fish an egg or fry box can hatch: how likely it is (against the others in the box) and from when.</summary>
    [Serializable]
    public class EggHatchBalance
    {
        [Tooltip("Species id.")]
        public string species;
        [Tooltip("Relative chance: an egg hatches into this fish with its weight out of the total of every fish it can be right now.")]
        public float weight = 10f;
        [Tooltip("Fishkeeping level from which it can hatch.")]
        public int fromLevel = 1;
        [Tooltip("Day from which it can hatch (0 = from the start).")]
        public int fromDay;
    }

    public enum EquipmentKind { Filter, Heater, Bubbler }

    /// <summary>
    /// One model of filter, heater or bubbler. Equipment wears with age: the chance of breaking at
    /// a time step starts at <see cref="breakChance"/> and grows by <see cref="breakChancePerStep"/>
    /// for every time step it has run, up to <see cref="maxBreakChance"/>. Better models do their
    /// job better and break less.
    /// </summary>
    [Serializable]
    public class EquipmentTierBalance
    {
        public string name;
        public string blurb;
        public int price = 100;
        [Tooltip("Fishkeeping level needed to buy it.")]
        public int unlockLevel = 1;
        [Tooltip("Filter: share of the waste left in the water (lower is better). Heater: how far the water can drift from the setting each time step (C). Bubbler: fish it keeps in full oxygen.")]
        public float effect = 1f;
        [Tooltip("Chance of breaking down at a time step when new.")]
        [Range(0f, 1f)] public float breakChance = 0.02f;
        [Tooltip("Added to the chance for every time step it has been running.")]
        public float breakChancePerStep = 0.004f;
        [Range(0f, 1f)] public float maxBreakChance = 0.3f;
        [Tooltip("What a typical repair costs ($), before the fault and a bit of luck. Better models break less but cost more to fix.")]
        public int repairCost = 15;
        [Tooltip("Made for the wall aquarium: only it can take this model, and it can only take these (ordinary models are too small for it).")]
        public bool wallAquariumOnly;
        [Tooltip("Filters: fish it handles (counted as tiny fish). It adds this much algae capacity (Algae & cleaning tab), and fish past it dirty the water faster. The Steady filters perk adds more.")]
        public int fishCapacity;
    }

    /// <summary>Something that can go wrong with a filter, heater or bubbler, and how dear it is to fix.</summary>
    [Serializable]
    public class EquipmentFaultBalance
    {
        public EquipmentKind equipment;
        [Tooltip("What broke, as the game says it (\"The circuit got wet\").")]
        public string text;
        [Tooltip("Repair price is the model's repair cost times this.")]
        public float cost = 1f;
        [Tooltip("How often this fault comes up compared with the others for the same equipment.")]
        public float weight = 1f;

        static EquipmentFaultBalance Make(EquipmentKind equipment, string text, float cost, float weight = 1f)
            => new EquipmentFaultBalance { equipment = equipment, text = text, cost = cost, weight = weight };

        public static List<EquipmentFaultBalance> CreateDefaults() => new List<EquipmentFaultBalance>
        {
            Make(EquipmentKind.Filter, "The sponge needed replacing", 0.6f, 1.5f),
            Make(EquipmentKind.Filter, "Gunk jammed the impeller", 1f),
            Make(EquipmentKind.Filter, "Snail shells clogged the intake", 0.5f),
            Make(EquipmentKind.Filter, "The intake tube cracked", 0.8f),
            Make(EquipmentKind.Filter, "A seal started leaking", 1.1f),
            Make(EquipmentKind.Filter, "The motor burned out", 1.7f, 0.5f),
            Make(EquipmentKind.Heater, "The circuit got wet", 1.4f),
            Make(EquipmentKind.Heater, "The thermostat stuck", 1f, 1.5f),
            Make(EquipmentKind.Heater, "The glass tube cracked", 1.2f),
            Make(EquipmentKind.Heater, "The power cord frayed", 0.7f),
            Make(EquipmentKind.Heater, "Loose wiring in the plug", 0.5f),
            Make(EquipmentKind.Heater, "The heating element burned out", 1.7f, 0.5f),
            Make(EquipmentKind.Bubbler, "The air stone clogged up", 0.5f, 1.5f),
            Make(EquipmentKind.Bubbler, "The air line split", 0.4f),
            Make(EquipmentKind.Bubbler, "The check valve stuck", 0.6f),
            Make(EquipmentKind.Bubbler, "The pump diaphragm tore", 1f),
            Make(EquipmentKind.Bubbler, "The power switch broke", 0.8f),
            Make(EquipmentKind.Bubbler, "The motor started rattling apart", 1.4f, 0.5f),
        };
    }

    /// <summary>A decoration the supplier sells. The id is the model's name in Resources/Decor.</summary>
    [Serializable]
    public class DecorationBalance
    {
        public string id;
        public string name;
        public int price = 25;
        [Tooltip("Shopkeeping level needed to buy it (Fishkeeping level if fishkeepingUnlock is on).")]
        public int unlockLevel = 1;
        [Tooltip("Its unlock level is a Fishkeeping level, not Shopkeeping (the rarer plants).")]
        public bool fishkeepingUnlock;
        [Tooltip("Counts as a plant: some fish love plants.")]
        public bool plant;
        [Tooltip("A grassy plant: fish swim straight through it and the leaves bend out of their way.")]
        public bool passable;
        [Tooltip("Height in metres, the same in every tank (the wall aquarium multiplies it by its decoration size).")]
        public float height = 0.3f;
        [Tooltip("Goes along the back of the tank (tall pieces) rather than the front.")]
        public bool back;
        [Tooltip("Wall aquarium: Bigger (+) presses taken off the largest size the player can make it (0 = the store's limit).")]
        public int maxSizeStepsOff;
        [Tooltip("Smallest tank it fits in, as an index into the tank sizes (0 = any tank, 1 = Large and up; the wall aquarium always fits).")]
        public int minTankSize;
        [Tooltip("The 3D model (its name in Resources/Decor) when it isn't the id: pieces can share a model.")]
        public string model;
        [Tooltip("In a tank with algae eaters, it grows a film of algae that keeps the tank at least Healthy green: enough to feed a tank of only algae eaters.")]
        public bool algaeFilm;
        [Tooltip("Plants: algae load each one adds, in tiny fish (Algae & cleaning tab). Fast growers shed more; a negative number soaks up algae instead.")]
        public float algaeLoad;

        /// <summary>The model's name in Resources/Decor.</summary>
        public string Model => string.IsNullOrEmpty(model) ? id : model;

        /// <summary>The XP track whose level unlocks it.</summary>
        public XpTrack UnlockTrack => fishkeepingUnlock ? XpTrack.Fishkeeping : XpTrack.Shopkeeping;

        /// <summary>Whether it fits in a tank of this size (see <see cref="Tank.SizeIndex"/>; the wall aquarium's sizes are all bigger).</summary>
        public bool FitsTankSize(int sizeIndex) => sizeIndex >= minTankSize;

        /// <summary>"Large tanks and up, and the wall aquarium, only." for a piece too big for the smaller tanks, else empty.</summary>
        public string SizeNote
        {
            get
            {
                if (minTankSize <= 0) return "";
                var sizes = Balance.Data.store.tankSizes;
                string name = sizes != null && minTankSize < sizes.Count ? sizes[minTankSize].name : "Large";
                return $"{name} tanks and up, and the wall aquarium, only.";
            }
        }
    }

    /// <summary>A picture for the back glass of a tank. The id is the texture's name in Resources/Backgrounds.</summary>
    [Serializable]
    public class BackgroundBalance
    {
        public string id;
        public string name;
        public string blurb;
        [Tooltip("Price to put this background on one tank.")]
        public int price = 20;
        [Tooltip("Shopkeeping level needed to buy it.")]
        public int unlockLevel = 1;
        [Tooltip("Only goes up in wall aquariums (back or sides): a wide photo made for the long glass.")]
        public bool wallAquariumOnly;
    }

    /// <summary>
    /// A tank's quality: what its equipment and decorations add up to. Reaching a size's quality
    /// lets the tank be upgraded to that size (for money), and bigger tanks can keep fish that
    /// want more room.
    /// </summary>
    [Serializable]
    public class QualityBalance
    {
        [Tooltip("Points for having a filter, heater or bubbler at all (the first model).")]
        public float equipmentPoints = 5f;
        [Tooltip("Extra points for each model better than the first.")]
        public float pointsPerEquipmentTier = 5f;
        [Tooltip("Share of its points broken equipment still counts for, until it's repaired.")]
        [Range(0f, 1f)] public float brokenEquipmentShare = 0.5f;
        [Tooltip("Points for each decoration.")]
        public float decorationPoints = 3f;
        [Tooltip("Extra points for each plant.")]
        public float plantPoints = 2f;
        [Tooltip("Extra points for each different kind of decoration, since variety looks better.")]
        public float varietyPoints = 1f;
        [Tooltip("Points for having a picture background on the back glass.")]
        public float backgroundPoints = 4f;
    }

    [Serializable]
    public class StoreBalance
    {
        public int startingMoney = 1000;
        [Tooltip("Grandma believes in you: she sends this every night before the grand opening, and again whenever you go broke after it.")]
        public int grandmaGift = 100;
        [Tooltip("After the grand opening, going to sleep with less money than this counts as broke, and Grandma bails you out.")]
        public int brokeBelow = 10;
        public int starterFlakeFeedings = 10;
        public int breederTankPrice = 350, forSaleTankPrice = 250, displayTankPrice = 500, quarantineTankPrice = 200;
        public int maxBreederTanks = 3, maxForSaleTanks = 6, maxDisplayTanks = 6, maxQuarantineTanks = 1;
        [Tooltip("Shopkeeping level to buy another tank of this kind (for sale and display tanks sit on the shop floor).")]
        public int forSaleTankLevel = 1, displayTankLevel = 2;
        [Tooltip("Fishkeeping level to buy another tank of this kind (they live in the breeding room).")]
        public int breederTankLevel = 4, quarantineTankLevel = 3;
        public List<SectionBalance> sections = SectionBalance.CreateDefaults();
        public List<TankSizeBalance> tankSizes = new List<TankSizeBalance>
        {
            new TankSizeBalance { name = "Standard", width = 1.6f, height = 0.9f, depth = 0.7f, capacity = 24, smallCapacity = 6, mediumCapacity = 4, largeCapacity = 0, upgradePrice = 0, unlockLevel = 1, decorationSlots = 12 },
            new TankSizeBalance { name = "Large", width = 2.3f, height = 1f, depth = 0.85f, capacity = 36, smallCapacity = 9, mediumCapacity = 4, largeCapacity = 0, upgradePrice = 600, unlockLevel = 1, decorationSlots = 16, qualityNeeded = 25 },
            new TankSizeBalance { name = "Grand", width = 3f, height = 1.1f, depth = 1f, capacity = 50, smallCapacity = 12, mediumCapacity = 5, largeCapacity = 1, upgradePrice = 1500, unlockLevel = 1, decorationSlots = 20, qualityNeeded = 55 },
        };
        [Tooltip("The wall aquarium (the public aquarium's two exhibits): it fills most of a wall, set into it and reaching out behind it. Never an upgrade from another size.")]
        public TankSizeBalance wallAquarium = new TankSizeBalance { name = "Wall aquarium", width = 9.23f, height = 1.95f, depth = 1.733f, capacity = 60, smallCapacity = 16, mediumCapacity = 5, largeCapacity = 2, unlockLevel = 1, decorationSlots = 48 };
        [Tooltip("The wall aquarium's upgrades, each taller than the last (same length and depth as the wall aquarium; level is Shopkeeping). The tallest sit lower so they still fit under the roof.")]
        public List<TankSizeBalance> wallAquariumHeights = DefaultWallHeights();
        [Tooltip("How big decorations come out in the wall aquarium, as a share of their own size (the size they are in every other tank). Raising the aquarium never changes it.")]
        public float wallDecorationSize = 2.2f;
        [Tooltip("Smallest and biggest the player can make one decoration in the wall aquarium (Move decorations), as a share of its normal size. A piece never grows taller than the water.")]
        public float wallDecorationMinSize = 0.4f, wallDecorationMaxSize = 4f;
        [Tooltip("What a wall aquarium cost as a shop tank (old saves are refunded this; the public aquarium's exhibits cost aquarium.exhibitPrice).")]
        public int wallAquariumPrice = 12000;
        [Tooltip("Shopkeeping level needed to buy the wall aquarium.")]
        public int wallAquariumLevel = 8;
        [Tooltip("What the big breeding room's wall breeding tank cost (it's gone: saves that had one are refunded this).")]
        public int wallBreederPrice = 15000;
        [Tooltip("What it costs to turn a tank into another type (for sale and display swap on the shop floor, breeder and quarantine in the breeding room).")]
        public int changeTankTypePrice = 100;
        [Tooltip("Decoration ids the three starting tanks come with.")]
        public List<string> starterDecorations = new List<string>();
        [Tooltip("A tank's fish count is a soft limit: you can go over it (with serious problems for the fish) up to this many times the limit.")]
        public float tankHardLimitMultiplier = 1.5f;
        [Tooltip("No ordinary tank holds more small fish than this, soft limit or hard, whatever its size or perks.")]
        public int maxFishPerTank = 80;

        public static List<TankSizeBalance> DefaultWallHeights() => new List<TankSizeBalance>
        {
            new TankSizeBalance { name = "Tall wall aquarium", width = 9.23f, height = 2.4f, depth = 1.733f, capacity = 65, smallCapacity = 18, mediumCapacity = 5, largeCapacity = 2, upgradePrice = 4000, unlockLevel = 12, decorationSlots = 52 },
            new TankSizeBalance { name = "Grand wall aquarium", width = 9.23f, height = 2.85f, depth = 1.733f, capacity = 70, smallCapacity = 20, mediumCapacity = 5, largeCapacity = 3, upgradePrice = 6500, unlockLevel = 18, decorationSlots = 56 },
            new TankSizeBalance { name = "Towering wall aquarium", width = 9.23f, height = 3.3f, depth = 1.733f, capacity = 75, smallCapacity = 22, mediumCapacity = 6, largeCapacity = 3, upgradePrice = 9500, unlockLevel = 26, decorationSlots = 60 },
            new TankSizeBalance { name = "Showpiece wall aquarium", width = 9.23f, height = 3.8f, depth = 1.733f, capacity = 80, smallCapacity = 24, mediumCapacity = 6, largeCapacity = 4, upgradePrice = 14000, unlockLevel = 35, decorationSlots = 64 },
        };

        /// <summary>
        /// The wall aquarium at a height step (0 = as bought, then each upgrade), always as long and
        /// deep as the one bought, since it's set into the wall.
        /// </summary>
        public TankSizeBalance WallAquariumStep(int step)
        {
            if (step <= 0 || wallAquariumHeights == null || wallAquariumHeights.Count == 0) return wallAquarium;
            var info = wallAquariumHeights[Mathf.Min(step, wallAquariumHeights.Count) - 1];
            info.width = wallAquarium.width;
            info.depth = wallAquarium.depth;
            return info;
        }

        public int WallAquariumSteps => 1 + (wallAquariumHeights != null ? wallAquariumHeights.Count : 0);
    }

    [Serializable]
    public class SupplierBalance
    {
        public const string WaferBlurb = "Each feeding keeps the algae eaters fed for the next two time steps, even in a clear tank (they eat nothing else). Bottom feeders eat the wafers too.";
        public const string OldWaferBlurb = "Each feeding adds algae to the tank for algae eaters to graze (they eat nothing else). Bottom feeders eat the wafers too.";
        public List<FoodBalance> food = new List<FoodBalance>
        {
            new FoodBalance { type = FoodType.Flakes, name = "Flakes", blurb = "Cheap everyday food. Now and then a spoiled flake makes a fish sick.", price = 15, feedings = 20,
                nutrition = 0.35f, contamination = 1f, spoilChance = 0.1f, sinkSpeed = 0.06f, color = new Color(0.62f, 0.45f, 0.25f) },
            new FoodBalance { type = FoodType.AlgaeWafers, name = "Algae wafers", blurb = WaferBlurb, price = 30, feedings = 20, unlockLevel = 2,
                nutrition = 0.45f, contamination = 0.5f, spoilChance = 0.03f, sinkSpeed = 0.22f, color = new Color(0.3f, 0.48f, 0.2f) },
            new FoodBalance { type = FoodType.Premium, name = "Premium pellets", blurb = "Filling and much less likely to cause illness.", price = 45, feedings = 20, unlockLevel = 3,
                nutrition = 0.5f, contamination = 0.25f, spoilChance = 0f, sinkSpeed = 0.09f, color = new Color(0.9f, 0.45f, 0.2f) },
            new FoodBalance { type = FoodType.BrineShrimp, name = "Frozen brine shrimp", blurb = "Tiny shrimp that drift slowly down. Small fish go mad for them.", price = 35, feedings = 15, unlockLevel = 3,
                nutrition = 0.45f, contamination = 0.6f, spoilChance = 0.03f, sinkSpeed = 0.045f, color = new Color(0.95f, 0.55f, 0.5f) },
            new FoodBalance { type = FoodType.Bloodworms, name = "Frozen bloodworms", blurb = "Rich midge larvae, a treat for most fish. Frozen food carries a little more risk.", price = 40, feedings = 15, unlockLevel = 4,
                nutrition = 0.6f, contamination = 1.4f, spoilChance = 0.05f, sinkSpeed = 0.1f, color = new Color(0.6f, 0.08f, 0.1f) },
        };
        public List<EggTierBalance> eggTiers = DefaultEggTiers();

        /// <summary>
        /// The egg and fry boxes, one per rarity for each water (version 24): a box hatches fish of
        /// its own rarity, and now and then one of the next rarity up (its "rare" fish, rarer with
        /// every one already in the box). Exotic fish sit between rare and legendary, so rare boxes
        /// find them now and then and legendary boxes hatch them with the legendary fish. Wild tetra
        /// eggs keep their own fish and goal.
        /// </summary>
        public static List<EggTierBalance> DefaultEggTiers()
        {
            var c = SpeciesRarity.Common; var u = SpeciesRarity.Uncommon; var r = SpeciesRarity.Rare;
            var x = SpeciesRarity.Exotic; var l = SpeciesRarity.Legendary; var a = SpeciesRarity.Ancient;
            EggTierBalance Box(string id, string name, string blurb, int price, int fryPrice, int eggs, int level,
                SpeciesRarity from, SpeciesRarity to, SpeciesRarity next, float nextChance, float falloff, Color color, bool speckled, bool salt) =>
                new EggTierBalance { id = id, name = name, blurb = blurb, price = price, fryPrice = fryPrice, eggs = eggs, unlockLevel = level,
                    normalMin = from, normalMax = to, normalRarityFalloff = 0.5f, rarePool = next, rareChance = nextChance, rareFalloff = falloff,
                    color = color, speckled = speckled, saltwater = salt };
            return new List<EggTierBalance>
            {
                Box("Common", "Common eggs", "Everyday fish, now and then an uncommon one.", 30, 45, 5, 1, c, c, u, 0.15f, 0.3f, new Color(1f, 0.93f, 0.75f), false, false),
                Box("Uncommon", "Uncommon eggs", "Uncommon fish, now and then a rare one.", 70, 100, 5, 3, u, u, r, 0.15f, 0.35f, new Color(0.75f, 0.95f, 0.6f), false, false),
                Box("Rare", "Rare eggs", "Rare fish, now and then something exotic.", 160, 230, 5, 8, r, r, x, 0.15f, 0.35f, new Color(0.55f, 0.8f, 1f), true, false),
                new EggTierBalance { id = Species.WildTetraBox, name = "Wild tetra eggs", blurb = "Caught in South American and African rivers: tetras you can't get anywhere else, some of them very rare.", price = 220, fryPrice = 300, eggs = 4, unlockLevel = 1,
                    normalMin = SpeciesRarity.Uncommon, normalMax = SpeciesRarity.Rare, normalRarityFalloff = 0.55f, rarePool = SpeciesRarity.Exotic, rareChance = 0.15f, rareFalloff = 0.35f,
                    color = new Color(0.55f, 0.95f, 0.75f), speckled = true, raiseSpecies = "NeonTetra,TigerBarb", raiseCount = 50 },
                Box("Legendary", "Legendary eggs", "Exotic and legendary fish, now and then an ancient one.", 450, 630, 4, 15, x, l, a, 0.1f, 0.3f, new Color(1f, 0.78f, 0.25f), true, false),
                Box("Ancient", "Ancient eggs", "Ancient fish, the rarest there are.", 5000, 7000, 3, 45, a, a, a, 0f, 0.3f, new Color(0.45f, 0.75f, 0.55f), true, false),
                // Salt water boxes, sold only for salt water tanks (marine salt opens at Fishkeeping 10).
                Box("ReefCommon", "Common reef eggs", "Everyday reef fish, now and then an uncommon one.", 60, 85, 4, 10, c, c, u, 0.15f, 0.3f, new Color(1f, 0.8f, 0.7f), false, true),
                Box("ReefUncommon", "Uncommon reef eggs", "Uncommon reef fish, now and then a rare one.", 110, 160, 4, 10, u, u, r, 0.15f, 0.35f, new Color(1f, 0.62f, 0.55f), false, true),
                Box("ReefRare", "Rare reef eggs", "Gobies and basslets, now and then an exotic tang, dwarf angel, cardinal or triggerfish.", 200, 280, 4, 10, r, r, x, 0.15f, 0.35f, new Color(0.4f, 0.85f, 0.95f), true, true),
                Box("ReefLegendary", "Legendary reef eggs", "Exotic and legendary reef fish: tangs, dwarf angels, cardinals and triggerfish, now and then an ancient one.", 560, 780, 4, 18, x, l, a, 0.1f, 0.3f, new Color(1f, 0.85f, 0.35f), true, true),
                Box("ReefAncient", "Ancient reef eggs", "Ancient reef fish, the rarest there are.", 6000, 8400, 3, 45, a, a, a, 0f, 0.3f, new Color(0.35f, 0.7f, 0.75f), true, true),
            };
        }
        public List<BackgroundBalance> backgrounds = WithWallAquariumBackgrounds(new List<BackgroundBalance>
        {
            new BackgroundBalance { id = "SandyShallows", name = "Sandy shallows", blurb = "Pale sand, dark rocks and a little seaweed in bright, shallow water.", price = 15, unlockLevel = 1 },
            new BackgroundBalance { id = "OpenOcean", name = "Open ocean", blurb = "Deep blue water with sunbeams from far above.", price = 15, unlockLevel = 1 },
            new BackgroundBalance { id = "PlantedStream", name = "Planted stream", blurb = "Lush green and red stem plants over smooth river stones.", price = 20, unlockLevel = 2 },
            new BackgroundBalance { id = "DriftwoodForest", name = "Driftwood forest", blurb = "Tangled roots and fallen leaves in tea-coloured blackwater, like a tetra's home river.", price = 20, unlockLevel = 2 },
            new BackgroundBalance { id = "CoralReef", name = "Coral reef", blurb = "A sunlit reef bursting with colourful corals.", price = 25, unlockLevel = 3 },
            new BackgroundBalance { id = "Shipwreck", name = "Shipwreck", blurb = "An old wooden wreck on the sea floor, overgrown with coral.", price = 30, unlockLevel = 4 },
        });

        static List<BackgroundBalance> WithWallAquariumBackgrounds(List<BackgroundBalance> list)
        {
            list.AddRange(WallAquariumBackgrounds());
            return list;
        }

        /// <summary>Photos for the wall aquariums only (added in balance version 14).</summary>
        public static List<BackgroundBalance> WallAquariumBackgrounds() => new List<BackgroundBalance>
        {
            new BackgroundBalance { id = "ReefArch", name = "Reef arch", blurb = "A great rock arch over white sand, kelp and a shoal of fish under sunbeams.", price = 60, unlockLevel = 1, wallAquariumOnly = true },
            new BackgroundBalance { id = "BassLilyPads", name = "Bass pond", blurb = "Bass cruising between reeds and a sunken log under a ceiling of lily pads.", price = 60, unlockLevel = 1, wallAquariumOnly = true },
            new BackgroundBalance { id = "LilyPadReeds", name = "Lily pad shallows", blurb = "Green light through lily pads over a mossy lake bed lined with reeds.", price = 60, unlockLevel = 1, wallAquariumOnly = true },
        };
        public List<DecorationBalance> decorations = new List<DecorationBalance>
        {
            new DecorationBalance { id = "Rock", name = "Rock", price = 15, unlockLevel = 1, height = 0.2f },
            new DecorationBalance { id = "Plant", name = "Leafy plant", price = 20, unlockLevel = 1, plant = true, passable = true, height = 0.5f, back = true, algaeLoad = 1.5f },
            new DecorationBalance { id = "Seaweed", name = "Seaweed", price = 20, unlockLevel = 1, plant = true, passable = true, height = 0.4f, algaeLoad = 2f },
            new DecorationBalance { id = "Driftwood", name = "Driftwood", price = 35, unlockLevel = 2, height = 0.3f, back = true },
            new DecorationBalance { id = "TallPlant", name = "Tall plant", price = 30, unlockLevel = 3, plant = true, passable = true, height = 0.55f, back = true, algaeLoad = 2f },
            new DecorationBalance { id = "FernRock", name = "Fern on a rock", price = 40, unlockLevel = 4, plant = true, height = 0.16f, algaeLoad = 0.5f },
            new DecorationBalance { id = "Clam", name = "Clam shell", price = 45, unlockLevel = 5, height = 0.06f },
            new DecorationBalance { id = "TreasureChest", name = "Treasure chest", price = 80, unlockLevel = 7, height = 0.14f },
            new DecorationBalance { id = "Diver", name = "Deep-sea diver", price = 120, unlockLevel = 9, height = 0.32f },
            // Grows a film of algae for grazers: breeding algae eaters on their own (see AddMissingDecorations).
            new DecorationBalance { id = "JavaMoss", name = "Java moss rock", price = 90, unlockLevel = 20, fishkeepingUnlock = true, plant = true, height = 0.18f, model = "FernRock", algaeFilm = true, algaeLoad = 1f },
            // Rarer plants for skilled fishkeepers (see AddMissingDecorations).
            new DecorationBalance { id = "Crypt", name = "Cryptocoryne", price = 150, unlockLevel = 25, fishkeepingUnlock = true, plant = true, passable = true, height = 0.28f, maxSizeStepsOff = 2, algaeLoad = 1f },
            new DecorationBalance { id = "JungleVal", name = "Jungle vallisneria", price = 170, unlockLevel = 25, fishkeepingUnlock = true, plant = true, passable = true, height = 0.6f, back = true, maxSizeStepsOff = 2, algaeLoad = 2.5f },
            new DecorationBalance { id = "AmazonSword", name = "Amazon sword", price = 190, unlockLevel = 25, fishkeepingUnlock = true, plant = true, passable = true, height = 0.4f, maxSizeStepsOff = 2, algaeLoad = 1.5f },
            new DecorationBalance { id = "Aponogeton", name = "Aponogeton", price = 210, unlockLevel = 25, fishkeepingUnlock = true, plant = true, passable = true, height = 0.48f, back = true, maxSizeStepsOff = 2, algaeLoad = 2f },
            // A tall rock spire with caves to swim through, too big for the smaller tanks (see AddMissingDecorations).
            new DecorationBalance { id = "Grotto", name = "Stone spire grotto", price = 650, unlockLevel = 25, height = 0.7f, back = true, minTankSize = 1, maxSizeStepsOff = 3 },
        };
        [Tooltip("Fishkeeping level needed for care products.")]
        public int waterConditionerLevel = 1, medicineLevel = 1, marineSaltLevel = 10;
        public List<EquipmentTierBalance> filters = new List<EquipmentTierBalance>
        {
            new EquipmentTierBalance { name = "Sponge filter", blurb = "Cheap and basic.", price = 150, unlockLevel = 2, effect = 0.45f, breakChance = 0.02f, breakChancePerStep = 0.004f, maxBreakChance = 0.3f, repairCost = 12, fishCapacity = 24 },
            new EquipmentTierBalance { name = "Hang-on-back filter", blurb = "Cleaner water, and it lasts longer.", price = 350, unlockLevel = 7, effect = 0.32f, breakChance = 0.012f, breakChancePerStep = 0.003f, maxBreakChance = 0.22f, repairCost = 30, fishCapacity = 36 },
            new EquipmentTierBalance { name = "Canister filter", blurb = "Much cleaner water, rarely breaks.", price = 800, unlockLevel = 16, effect = 0.2f, breakChance = 0.007f, breakChancePerStep = 0.002f, maxBreakChance = 0.14f, repairCost = 75, fishCapacity = 50 },
            new EquipmentTierBalance { name = "Sump system", blurb = "The best there is.", price = 1800, unlockLevel = 28, effect = 0.1f, breakChance = 0.003f, breakChancePerStep = 0.001f, maxBreakChance = 0.07f, repairCost = 170, fishCapacity = 80 },
            // The wall aquarium is too big for any of the above: it needs plant-room systems of its own.
            new EquipmentTierBalance { name = "Plant-room sump", blurb = "A big sump in the room behind the wall, pumping the whole wall aquarium through its filter media.", price = 3500, unlockLevel = 8, effect = 0.18f, breakChance = 0.006f, breakChancePerStep = 0.0015f, maxBreakChance = 0.12f, repairCost = 220, wallAquariumOnly = true, fishCapacity = 70 },
            new EquipmentTierBalance { name = "Drum filter and UV system", blurb = "Public aquarium filtration: a self-cleaning drum filter with a UV steriliser.", price = 9000, unlockLevel = 20, effect = 0.07f, breakChance = 0.002f, breakChancePerStep = 0.0008f, maxBreakChance = 0.05f, repairCost = 450, wallAquariumOnly = true, fishCapacity = 120 },
        };
        public List<EquipmentTierBalance> heaters = new List<EquipmentTierBalance>
        {
            new EquipmentTierBalance { name = "Basic heater", blurb = "The water drifts a little either side of the setting.", price = 120, unlockLevel = 1, effect = 1.5f, breakChance = 0.025f, breakChancePerStep = 0.004f, maxBreakChance = 0.3f, repairCost = 15 },
            new EquipmentTierBalance { name = "Adjustable heater", blurb = "Steadier, and it lasts longer.", price = 280, unlockLevel = 6, effect = 1f, breakChance = 0.015f, breakChancePerStep = 0.003f, maxBreakChance = 0.22f, repairCost = 35 },
            new EquipmentTierBalance { name = "Titanium heater", blurb = "Very steady, rarely breaks.", price = 650, unlockLevel = 14, effect = 0.5f, breakChance = 0.008f, breakChancePerStep = 0.002f, maxBreakChance = 0.14f, repairCost = 85 },
            new EquipmentTierBalance { name = "Smart heater controller", blurb = "Holds the exact temperature.", price = 1500, unlockLevel = 26, effect = 0f, breakChance = 0.004f, breakChancePerStep = 0.001f, maxBreakChance = 0.07f, repairCost = 200 },
            new EquipmentTierBalance { name = "Twin inline heaters", blurb = "Two heaters on the sump's return line, for a tank too big for any one heater.", price = 1400, unlockLevel = 8, effect = 0.8f, breakChance = 0.008f, breakChancePerStep = 0.002f, maxBreakChance = 0.14f, repairCost = 160, wallAquariumOnly = true },
            new EquipmentTierBalance { name = "Heat exchanger with controller", blurb = "A titanium heat exchanger run by a controller: holds the exact temperature in all that water.", price = 4200, unlockLevel = 18, effect = 0f, breakChance = 0.003f, breakChancePerStep = 0.001f, maxBreakChance = 0.06f, repairCost = 380, wallAquariumOnly = true },
        };
        public List<EquipmentTierBalance> bubblers = new List<EquipmentTierBalance>
        {
            new EquipmentTierBalance { name = "Air stone", blurb = "Enough air for a small group.", price = 80, unlockLevel = 1, effect = 14f, breakChance = 0.02f, breakChancePerStep = 0.004f, maxBreakChance = 0.3f, repairCost = 8 },
            new EquipmentTierBalance { name = "Twin-outlet air pump", blurb = "Air for a busy tank.", price = 220, unlockLevel = 5, effect = 22f, breakChance = 0.012f, breakChancePerStep = 0.003f, maxBreakChance = 0.22f, repairCost = 20 },
            new EquipmentTierBalance { name = "Silent air pump", blurb = "Air for a crowded tank, rarely breaks.", price = 520, unlockLevel = 12, effect = 34f, breakChance = 0.007f, breakChancePerStep = 0.002f, maxBreakChance = 0.14f, repairCost = 55 },
            new EquipmentTierBalance { name = "Oxygen reactor", blurb = "Air for any tank.", price = 1300, unlockLevel = 24, effect = 60f, breakChance = 0.003f, breakChancePerStep = 0.001f, maxBreakChance = 0.07f, repairCost = 130 },
            new EquipmentTierBalance { name = "Air blower and manifold", blurb = "A blower feeding air lines all along the wall aquarium.", price = 1100, unlockLevel = 8, effect = 120f, breakChance = 0.007f, breakChancePerStep = 0.002f, maxBreakChance = 0.14f, repairCost = 120, wallAquariumOnly = true },
            new EquipmentTierBalance { name = "Oxygen injection system", blurb = "Pure oxygen dissolved into the return line: air for every fish the wall aquarium can hold.", price = 3200, unlockLevel = 18, effect = 240f, breakChance = 0.003f, breakChancePerStep = 0.001f, maxBreakChance = 0.06f, repairCost = 300, wallAquariumOnly = true },
        };
        [Tooltip("Share of the equipment's wear (age) a repair takes off. Old equipment keeps breaking more often until replaced.")]
        [Range(0f, 1f)] public float repairWearRemoved = 0.25f;
        [Tooltip("Repair prices vary by up to this much either way (0.15 = 15%).")]
        [Range(0f, 1f)] public float repairPriceSpread = 0.15f;
        [Tooltip("What can go wrong with each kind of equipment, and how dear each fault is to fix.")]
        public List<EquipmentFaultBalance> faults = EquipmentFaultBalance.CreateDefaults();
        [Tooltip("What a bought fry is worth while it's still too small to tell what it is.")]
        public int unknownFryValue = 4;
        [Tooltip("Cost of one water treatment (conditioner for one tank), paid from the tank's Care tab.")]
        public int waterTreatmentPrice = 5;
        [Tooltip("Cost to turn a tank to salt water (or back).")]
        public int marineSaltPrice = 40;
        public int medicinePrice = 15;
    }

    [Serializable]
    public class ShopBalance
    {
        [Tooltip("Days at the start of the game before the shop can open, to raise some fish to sell.")]
        public int setupDays = 10;
        [Tooltip("Real seconds the shop stays open (3600 = one hour).")]
        public float dayLengthSeconds = 3600f;
        public float customersPerHour = 40f;
        [Tooltip("Extra traffic per display tank (0.15 = +15%).")]
        public float trafficPerDisplayTank = 0.15f;
        public float trafficPerOtherTank = 0.05f;
        [Tooltip("Extra traffic per decoration in a tank customers can see (breeder and quarantine tanks are in the breeding room).")]
        public float trafficPerDecoration = 0.01f;
        public int maxCustomersInStore = 8;
        public int minTankVisits = 2, maxTankVisits = 5;
        public float minLookSeconds = 4f, maxLookSeconds = 9f;
        public float walkSpeed = 1.2f;
        [Tooltip("Chance a happy shopper at a For Sale tank buys a fish they like.")]
        [Range(0f, 1f)] public float purchaseChance = 0.35f;
        [Tooltip("Shoppers pay up to fish value times a random number between these.")]
        public float minPriceTolerance = 0.95f, maxPriceTolerance = 1.35f;
        [Tooltip("Water quality below this grosses shoppers out.")]
        [Range(0f, 1f)] public float grossWaterQuality = 0.45f;
        [Tooltip("Chance a shopper is put off by a tank, for each dead fish in it (up to the max).")]
        [Range(0f, 1f)] public float sadChancePerDeadFish = 0.3f;
        [Range(0f, 1f)] public float maxSadChance = 0.9f;
        [Tooltip("Purchase chance is multiplied by this in a For Sale tank with dead fish in it.")]
        [Range(0f, 1f)] public float deadFishPurchaseMultiplier = 0.6f;
        [Tooltip("Chance a shopper is upset by fish fighting in a tank they look at.")]
        [Range(0f, 1f)] public float fightingUpsetChance = 0.6f;
        [Tooltip("Purchase chance is multiplied by this in a For Sale tank where fish are fighting.")]
        [Range(0f, 1f)] public float fightingPurchaseMultiplier = 0.5f;
        [Tooltip("A shopper at a For Sale tank with fewer fish they could buy than this may complain there's not much for sale.")]
        public int fewFishBelow = 3;
        [Range(0f, 1f)] public float fewFishComplaintChance = 0.5f;
        [Tooltip("Chance a shopper is put off by a tank, for each sick fish they can see in it (up to the max).")]
        [Range(0f, 1f)] public float sickChancePerFish = 0.2f;
        [Range(0f, 1f)] public float maxSickChance = 0.75f;
        [Tooltip("Purchase chance is multiplied by this in a For Sale tank with any sick fish in it. Sick fish themselves never sell.")]
        [Range(0f, 1f)] public float sickFishPurchaseMultiplier = 0.6f;
        [Tooltip("Purchase chance is multiplied by the first number for a fish with no attractiveness and by the second for the most attractive.")]
        public float plainFishPurchase = 0.6f, stunningFishPurchase = 1.5f;
        [Tooltip("How strongly attractiveness steers which fish a shopper looks at (0 = all alike, 2 = the eye-catching ones get most of the looks).")]
        public float attentionPower = 2f;
        [Tooltip("Foot traffic from eye-catching fish in the shop-floor tanks: +this at average attractiveness 100, nothing at 50, minus below.")]
        public float attractivenessTraffic = 0.2f;
        [Tooltip("Reputation (0..1, a fifth of it per star) the shop starts with. Reviews move it up or down each day (Reputation tab).")]
        [Range(0f, 1f)] public float startingReputation = 0.1f;
    }

    /// <summary>Everything that happens at each time step (shop opening and closing).</summary>
    [Serializable]
    public class TimeStepBalance
    {
        [Tooltip("Chance per compatible pair per time step of a pregnancy or a clutch of eggs, in a breeder tank.")]
        [Range(0f, 1f)] public float pregnancyChanceBreederTank = 0.6f;
        [Range(0f, 1f)] public float pregnancyChanceOtherTank = 0.1f;
        [Tooltip("Fish this stressed by their water (wrong temperature, pH, salt, dirt or low oxygen; 0..1) won't breed.")]
        [Range(0f, 1f)] public float maxStressToBreed = 0.35f;
        [Tooltip("Chance per egg per time step of dying in filthy water; falls to nothing at half water quality.")]
        [Range(0f, 1f)] public float eggLossInFilthyWater = 0.5f;
        [Tooltip("Chance per fish of catching something, before water, stress and hardiness.")]
        [Range(0f, 1f)] public float diseaseChance = 0.03f;
        public float waterQualityLossPerStep = 0.04f;
        public float wasteQualityLossPerFish = 0.01f;
        public float corpseQualityLoss = 0.05f;
        [Tooltip("pH drift towards acidic per step in dirty water.")]
        public float phDriftPerStep = 0.15f;
        [Range(0f, 1f)] public float pestChance = 0.08f;
        [Tooltip("No death roll while health is at or above this.")]
        [Range(0f, 1f)] public float deathHealthThreshold = 0.5f;
        [Range(0f, 1f)] public float deathChanceAtZeroHealth = 0.7f;
        [Tooltip("Extra water quality lost per time step for each fish over the tank's limit.")]
        public float overcrowdedWastePerFish = 0.02f;
        [Tooltip("Extra water quality lost per time step for each fish (counted as tiny fish, algae eaters left out) beyond what the tank's working filter handles. The soft fish limit: past the filter's limit, wipes can't keep up.")]
        public float overFilterQualityLossPerFish = 0.03f;
        [Tooltip("Illness chances go up by this share for each fish over the tank's limit.")]
        public float overcrowdedIllnessPerFish = 0.1f;
    }

    /// <summary>How much each factor can take off a fish's health (1 = all of it).</summary>
    [Serializable]
    public class HealthBalance
    {
        public float hungerWeight = 0.6f;
        public float illnessWeight = 0.7f;
        public float comfortWeight = 0.35f;
        public float environmentWeight = 0.6f;
        [Tooltip("Water stress per degree outside a fish's temperature range (1 = as bad as it gets).")]
        public float tempPenaltyPerDegree = 0.2f;
        [Tooltip("Water stress per pH unit outside the fish's range.")]
        public float phPenaltyPerUnit = 0.5f;
        [Tooltip("Water stress per ppt of salt outside the fish's range.")]
        public float saltPenaltyPerPpt = 0.08f;
        public float oldAgeWeight = 0.5f;
        public float perDeadTankmate = 0.08f;
        public float tooFewSchoolmates = 0.2f;
        public float plantsBonus = 0.15f;
        public int idealDecorMin = 3, idealDecorMax = 10;
        public float pestsComfortLoss = 0.25f;
        [Tooltip("Health every fish in a tank loses for each fish over the tank's limit.")]
        public float overcrowdedHealthPerFish = 0.05f;
        [Range(0f, 1f)] public float overcrowdedMaxPenalty = 0.6f;
        [Tooltip("Health only changes at time steps, moving towards what the fish's conditions call for by at most this much per step.")]
        [Range(0f, 1f)] public float healthChangePerStep = 0.35f;
        [Tooltip("A favourite food fills a fish this many times as much.")]
        public float favouriteFoodNutrition = 1.4f;
        [Tooltip("Comfort a fish gets for a time step after a meal of one of its favourite foods.")]
        public float favouriteFoodComfort = 0.1f;
        [Tooltip("Comfort a fish loses in a tank smaller than it wants (see each species' smallest tank).")]
        public float crampedComfortLoss = 0.35f;
        [Tooltip("Comfort a fish loses as soon as its aquarium's level drops below the level it needs (a Large tank's fish need level 2, a Grand tank's level 3).")]
        public float lowLevelComfortLoss = 0.1f;
        [Tooltip("More comfort lost for each quality point the aquarium is short of the level the fish needs.")]
        public float lowLevelLossPerPoint = 0.012f;
        [Tooltip("Most comfort a fish can lose for its aquarium's level being too low.")]
        public float lowLevelMaxLoss = 0.5f;
        [Tooltip("Comfort a fish gets when the tank has a decoration it likes to stay near.")]
        public float likedDecorComfort = 0.08f;
    }

    /// <summary>
    /// Fish like oscars and goldfish keep growing past their shop size when they have room, up to
    /// their real full-grown length (<see cref="Species.fullGrownLength"/>). How far depends on the
    /// tank's water volume: none in the standard tank, the whole way from <see cref="fullSizeVolume"/>
    /// (the wall aquariums), part of the way in between, counted on a log scale. A bigger fish is
    /// worth more and catches the eye more. Fish never shrink back in a smaller tank, they just stop.
    /// </summary>
    [Serializable]
    public class GrowthBalance
    {
        [Tooltip("Water volume (m³) where fish can reach their full-grown length. The wall aquarium is about 31 m³; a Large tank lets them grow about 20% of the way and a Grand about 40%.")]
        public float fullSizeVolume = 30f;
        [Tooltip("Days from adult to full-grown, as a multiple of the species' days to adult.")]
        public float fullSizeTimeMultiplier = 3f;
        [Tooltip("Extra value for growing longer: a fish 75% longer than its shop size is worth 1 + 0.75 x this times as much.")]
        public float valuePerExtraLength = 1.5f;
        [Tooltip("Extra eye appeal (0-1 scale) for growing longer, per 100% longer.")]
        public float looksPerExtraLength = 0.1f;

        /// <summary>How far (0..1) fish in a tank this size can grow towards their full-grown length.</summary>
        public float RoomFor(TankSizeBalance size)
        {
            var sizes = Balance.Data.store.tankSizes;
            float standard = sizes != null && sizes.Count > 0 ? Volume(sizes[0]) : Volume(new TankSizeBalance());
            float volume = Volume(size);
            if (volume <= standard) return 0f;
            if (fullSizeVolume <= standard) return 1f;
            return Mathf.Clamp01(Mathf.Log(volume / standard) / Mathf.Log(fullSizeVolume / standard));
        }

        static float Volume(TankSizeBalance size) => size == null ? 0f : Mathf.Max(0f, size.width) * Mathf.Max(0f, size.height) * Mathf.Max(0f, size.depth);
    }

    /// <summary>
    /// Experience and levels. Two tracks, Fishkeeping (fish care) and Shopkeeping (running the
    /// shop), each up to <see cref="maxLevel"/>. Harder things give more XP.
    /// </summary>
    [Serializable]
    public class ProgressionBalance
    {
        public int maxLevel = 60;
        [Tooltip("XP to go from level 1 to 2.")]
        public float xpForLevel2 = 100f;
        [Tooltip("Each level needs this many times the XP of the one before.")]
        public float xpGrowthPerLevel = 1.08f;

        [Header("Fishkeeping XP")]
        public int xpFeedTank = 2;
        public int xpCleanTank = 1;
        public int xpDeepClean = 3;
        public int xpTreatWater = 2;
        public int xpRepairEquipment = 2;
        public int xpRemoveDeadFish = 1;
        public int xpCureFish = 10;
        public int xpEggHatched = 3;
        [Tooltip("Pregnancy or clutch of eggs from a pair in your tanks.")]
        public int xpBreedingStarted = 10;
        [Tooltip("Each fry born or hatched from your own breeding.")]
        public int xpFryBorn = 4;
        [Tooltip("Bred fish XP is multiplied by 1 + this for each step of species rarity above Common.")]
        public float xpRarityMultiplier = 0.75f;
        [Tooltip("Extra XP for a bred fry with uncommon, rare or exotic looks.")]
        public int xpUncommonLooks = 3, xpRareLooks = 8, xpExoticLooks = 20;

        [Header("Shopkeeping XP")]
        public int xpSaleBase = 6;
        public float xpPerSaleDollar = 0.2f;
        public int xpHappyCustomer = 1;
        [Tooltip("At closing, per review star.")]
        public int xpPerReviewStar = 4;
        public int xpBuyTank = 20;
        public int xpTankUpgrade = 30;
        public int xpUnlockSection = 60;
        public int xpBuyDecoration = 4;
        public int xpBuyEquipment = 6;

        [Header("Daily goals")]
        [Tooltip("XP for finishing a daily goal, plus the per-level amount below.")]
        public int dailyGoalXp = 100;
        public float dailyGoalXpPerLevel = 12f;
        [Tooltip("Goal targets grow by this share per level above 1.")]
        public float goalTargetGrowthPerLevel = 0.08f;
        public List<DailyGoalBalance> dailyGoals = new List<DailyGoalBalance>
        {
            new DailyGoalBalance { kind = GoalKind.BreedFish, track = XpTrack.Fishkeeping, text = "Breed {0} fish", baseTarget = 5 },
            new DailyGoalBalance { kind = GoalKind.HatchEggs, track = XpTrack.Fishkeeping, text = "Hatch {0} eggs", baseTarget = 5 },
            new DailyGoalBalance { kind = GoalKind.FeedTanks, track = XpTrack.Fishkeeping, text = "Feed {0} tanks", baseTarget = 4 },
            new DailyGoalBalance { kind = GoalKind.CleanTanks, track = XpTrack.Fishkeeping, text = "Clean tanks {0} times", baseTarget = 2, weight = 0.35f },
            new DailyGoalBalance { kind = GoalKind.SellFish, track = XpTrack.Shopkeeping, text = "Sell {0} fish", baseTarget = 5 },
            new DailyGoalBalance { kind = GoalKind.HappyCustomers, track = XpTrack.Shopkeeping, text = "Make {0} customers happy", baseTarget = 12 },
            new DailyGoalBalance { kind = GoalKind.EarnMoney, track = XpTrack.Shopkeeping, text = "Earn ${0} from sales", baseTarget = 150 },
            new DailyGoalBalance { kind = GoalKind.BuyDecorations, track = XpTrack.Shopkeeping, text = "Buy {0} decorations", baseTarget = 2 },
        };
    }

    [Serializable]
    public class DailyGoalBalance
    {
        public GoalKind kind;
        public XpTrack track;
        [Tooltip("{0} is replaced by the target.")]
        public string text;
        public int baseTarget = 5;
        [Tooltip("How often it comes up compared with the track's other goals (1 = as often as any).")]
        public float weight = 1f;
    }

    /// <summary>The to-do list you go through after closing the shop.</summary>
    [Serializable]
    public class NotificationBalance
    {
        [Tooltip("Go straight to the first problem after reading the day report.")]
        public bool startAutomatically = true;
        [Tooltip("Seconds to wait after a problem is dealt with before going to the next one (negative = only with the Next button).")]
        public float autoAdvanceSeconds = 1.2f;
        [Tooltip("A tank is 'dirty' below this water health (0..1).")]
        [Range(0f, 1f)] public float dirtyWaterBelow = 0.6f;
        [Tooltip("Last on the list: a tank is told to have a clean once it's Overgrown, or its water quality is under this.")]
        [Range(0f, 1f)] public float cleanQualityBelow = 0.75f;
        [Tooltip("Fish are 'hungry' at this hunger (0..1).")]
        [Range(0f, 1f)] public float hungryAbove = 0.35f;
    }

    /// <summary>What the relationships between tank mates do (the table itself is <see cref="BalanceData.relationships"/>).</summary>
    [Serializable]
    public class TankMateBalance
    {
        [Tooltip("A predator hunts at every time step; chance it catches and eats prey that fits in its mouth.")]
        [Range(0f, 1f)] public float eatChance = 0.35f;
        [Tooltip("Prey up to this share of the predator's length fits in its mouth.")]
        [Range(0f, 1f)] public float preyMaxSizeRatio = 0.6f;
        [Tooltip("Chance a hunt that doesn't end in a meal still wounds the prey.")]
        [Range(0f, 1f)] public float biteChance = 0.5f;
        public float biteInjury = 0.3f;
        [Tooltip("Comfort lost by prey living with a predator of theirs.")]
        public float predatorFear = 0.2f;
        [Tooltip("Comfort lost for each kind of fish that nips it or that it fights.")]
        public float competitiveStress = 0.12f;
        [Tooltip("Nipping only draws blood when the tank holds more than this share of its capacity.")]
        [Range(0f, 1f)] public float crowdedAbove = 0.7f;
        [Tooltip("Chance per time step that a fish with a competitive tank mate gets nipped in a crowded tank.")]
        [Range(0f, 1f)] public float nipChance = 0.35f;
        public float nipInjury = 0.15f;
        [Tooltip("Comfort gained for each kind of preferred tank mate (counted up to 2 kinds).")]
        public float preferredComfort = 0.1f;
        [Tooltip("Health gained for each kind of preferred tank mate (counted up to 2 kinds).")]
        public float preferredHealth = 0.04f;
        [Tooltip("Fish only fight (nip, squabble) when they come within this many metres of each other.")]
        public float fightRange = 0.45f;
        [Tooltip("A predator only goes for prey that comes within this many metres of it.")]
        public float huntRange = 0.7f;
        [Tooltip("Share of the time two fish spend within range of each other at which fighting and hunting are at full strength. Less time near each other means less trouble.")]
        [Range(0.01f, 1f)] public float fullAggressionShare = 0.3f;
        [Tooltip("Below this share of the time near each other (a big enough tank), fish don't fight or hunt at all, and don't fear each other.")]
        [Range(0f, 1f)] public float calmShare = 0.06f;
        [Tooltip("Wounds heal by this much per time step (wounds run 0..1).")]
        public float injuryHealPerStep = 0.1f;
        [Tooltip("Health a fish loses at full wounds.")]
        public float injuryWeight = 0.8f;
        [Tooltip("Too many of a kind that won't share (its Max of kind): each time step the losers of the fight over territory take this much wounding. Against the healing that's about a week to a death.")]
        public float rivalInjury = 0.13f;
        [Tooltip("Wounds on medium and large fish (the public aquarium's sizes) are this share of a small fish's: big fish take a long time to kill each other.")]
        [Range(0f, 1f)] public float bigFishInjury = 0.35f;
    }

    /// <summary>
    /// How far a swimming fish's body may bend (console Swimming tab). The body follows the head's
    /// path through turns and carries the swimming wave; these limits keep the two together from
    /// folding it out of shape. Stiff fish (late bendStart) get the stiff limit, fish that wiggle
    /// from the head the flexible one, and everything in between a mix.
    /// </summary>
    [Serializable]
    public class SwimBalance
    {
        [Tooltip("Most a fish that wiggles from the head (bendStart 10% or less) bends from nose to tail, in degrees: turns and the wiggle together.")]
        public float maxBendFlexible = 70f;
        [Tooltip("Most a stiff, deep-bodied fish (bendStart 55% or more) bends from nose to tail, in degrees.")]
        public float maxBendStiff = 35f;
        [Tooltip("Tightest curve anywhere along the body: degrees of bend per tenth of its length. Lower keeps tails from kinking.")]
        public float sharpestBend = 24f;
        [Tooltip("Share of that curve the stiff front of the body (before bendStart) can still take (0 = rigid).")]
        [Range(0f, 1f)] public float frontBend = 0.15f;
        [Tooltip("Most the body bends up or down from nose to tail, in degrees. Fish bend sideways, so keep this small.")]
        public float maxPitchBend = 8f;
        [Tooltip("How much less the tail rolls than the head when banking into a turn (0 = the fish banks as one piece).")]
        [Range(0f, 1f)] public float bankTwist = 0.1f;
        [Tooltip("How far apart, in metres, schools of different kinds keep their middles (0 = they mix freely).")]
        public float otherSchoolDistance = 0.35f;
    }

    /// <summary>
    /// Medicine goes into the whole tank. It cures fish with the illness it treats; every other fish
    /// in the water is stressed by it, and too many doses close together damage a fish for life.
    /// </summary>
    [Serializable]
    public class MedicineBalance
    {
        [Tooltip("Comfort lost by a fish that got medicine it didn't need (0..1).")]
        public float stressPerDose = 0.3f;
        public float stressRecoveryPerStep = 0.15f;
        [Tooltip("Medicine build-up from one dose in a fish that didn't need it.")]
        public float loadPerDose = 1f;
        [Tooltip("Build-up in a fish the dose was meant for.")]
        public float loadPerNeededDose = 0.5f;
        public float loadClearedPerStep = 0.35f;
        [Tooltip("At this much build-up the fish is overdosed and damaged for life.")]
        public float overdoseLoad = 3f;
        [Tooltip("Health lost for good per overdose.")]
        public float damageHealth = 0.08f;
        [Tooltip("Value lost per overdose (0.2 = 20%).")]
        [Range(0f, 1f)] public float damageValue = 0.2f;
        public int maxDamage = 3;
        [Tooltip("After this many overdoses the fish can't breed any more.")]
        public int infertileAtDamage = 2;
    }

    /// <summary>All the balance sections. Partial: the redesign modules (Water/, Roles/, Breeding/, Plants/) each add their own section.</summary>
    [Serializable]
    public partial class BalanceData
    {
        /// <summary>Which round of default changes this file has been through (see <see cref="Balance.Upgrade"/>).</summary>
        public int dataVersion = Balance.CurrentDataVersion;
        public List<Species> species = Species.CreateDefaults();
        public List<RelationshipBalance> relationships = Relationships.CreateDefaults();
        public List<DiseaseDefinition> diseases = DiseaseDefinition.CreateDefaults();
        public GameConfig rules = new GameConfig();
        public TimeStepBalance timeStep = new TimeStepBalance();
        public HealthBalance health = new HealthBalance();
        public ShopBalance shop = new ShopBalance();
        public StoreBalance store = new StoreBalance();
        public SupplierBalance supplier = new SupplierBalance();
        public ProgressionBalance progression = new ProgressionBalance();
        public NotificationBalance notifications = new NotificationBalance();
        public TankMateBalance tankMates = new TankMateBalance();
        public MedicineBalance medicine = new MedicineBalance();
        public AlgaeBalance algae = new AlgaeBalance();
        public SwimBalance swimming = new SwimBalance();
        public GrowthBalance growth = new GrowthBalance();
        public ResearchBalance research = new ResearchBalance();
        public ReputationBalance reputation = new ReputationBalance();
        public AquariumBalance aquarium = new AquariumBalance();
        public FinanceBalance finances = new FinanceBalance();
        public QualityBalance quality = new QualityBalance();
        public List<MilestoneBalance> milestones = MilestoneBalance.CreateDefaults();
        public CrossBreedingBalance crossBreeding = new CrossBreedingBalance();
        public PerkSettingsBalance perkSettings = new PerkSettingsBalance();
        public List<PerkBalance> perks = PerkBalance.CreateDefaults();
    }

    /// <summary>
    /// All balancing numbers, loaded from Resources/Balance/balance.json (written by the balance
    /// console, see Docs/BalanceConsole.md). Without that file the defaults in code are used.
    /// </summary>
    public static class Balance
    {
        public const string ResourcePath = "Balance/balance";
        /// <summary>
        /// 2: real-world species data (names, families, temperature and pH ranges, schools).
        /// 3: favourite foods and new foods, no starting decorations, one wipe per tank.
        /// 4: research projects, aquarium quality gates tank sizes (not levels), smallest tank per species.
        /// 5: research points and budgets, five expansion rooms unlocked by reputation, egg hatch tables.
        /// 6: much bigger bounties, reputation starts at half a star and climbs slowly (rooms need
        ///    fewer stars), priced repairs with faults instead of repair kits.
        /// 7: wild tetras and the wild tetra egg box (opens after raising 50 neons or tiger barbs).
        /// 8: where each species' body starts to wiggle (bendStart), set on the console's Swimming tab.
        /// 9: wall aquarium equipment, liked decorations and roaming.
        /// 10: the big wall-aquarium fish (Crimson Jewel Cichlid, Silver Flamefin): tank mates, crosses, egg boxes.
        /// 11: the wall aquarium 30% deeper at the same volume, and its height upgrades.
        /// 12: medium fish (the big kinds) get their own, much smaller limit in every tank size.
        /// 13: decorations keep their own size in every tank (no longer grown with its height), and bigger wall pieces.
        /// 14: photo backgrounds for the wall aquariums.
        /// 15: full-grown lengths: oscars, goldfish and the other big growers keep growing in roomy tanks.
        /// 16: six medium fish (pumpkinseed, Arctic grayling, Texas cichlid, frontosa, Jack Dempsey, peacock bass): their relationships, cross pairs and egg boxes.
        /// 17: the public aquarium's new rules: fish that only live there (eastWingOnly), most of a kind per tank (maxOfKind), and no ordinary tank over 80 small fish (the wall tanks were 200 to 390).
        /// 18: size groups set per species (Tiny tank fish, Small hybrids, Medium and Large public aquarium fish) instead of worked out from length and body class.
        /// 19: every tank size has four fish limits, one per size group (tiny, small, medium, large).
        /// 22: twelve fish from the reef collages (ten reef fish, two loaches): relationships, cross pairs, egg boxes and dive finds.
        /// 23: salt and fresh water kept apart: reef egg boxes of their own, saltwater fish out of the freshwater boxes, no relationships or cross pairs across the two.
        /// 28: the Algae control perk becomes Water quality control (each fish dirties the water less), Elbow grease adds water quality instead of taking off algae, and the new Fine filtration perk.
        /// </summary>
        /// 29: algae is a stage (Clear, Healthy green, Overgrown, Bloom) from load over capacity, not a percentage; plants have an algae load, the Java moss rock an algae film; algae shows on the glass.
        public const int CurrentDataVersion = 29;
        public const string AssetPath = "Assets/Resources/Balance/balance.json";

        static BalanceData data;

        /// <summary>Raised after new values are applied while the game is running.</summary>
        public static event Action Changed;

        public static BalanceData Data
        {
            get
            {
                if (data == null) Load();
                return data;
            }
        }

        public static void Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            data = asset != null ? Parse(asset.text) : null;
            if (data == null) data = Defaults();
        }

        /// <summary>Parses balance JSON; missing fields keep their defaults. Null if the JSON is broken.</summary>
        public static BalanceData Parse(string json)
        {
            try
            {
                var parsed = JsonUtility.FromJson<BalanceData>(json);
                if (parsed == null) return null;
                if (parsed.species == null) parsed.species = new List<Species>();
                AddMissingSpecies(parsed.species);
                if (parsed.algae == null) parsed.algae = new AlgaeBalance();
                if (parsed.algae.deepCleanInjuries == null || parsed.algae.deepCleanInjuries.Count == 0) parsed.algae.deepCleanInjuries = InjuryBalance.DeepCleanDefaults();
                Upgrade(parsed, ReadDataVersion(json));
                if (parsed.crossBreeding == null) parsed.crossBreeding = new CrossBreedingBalance();
                if (parsed.swimming == null) parsed.swimming = new SwimBalance();
                if (parsed.growth == null) parsed.growth = new GrowthBalance();
                CrossBreeding.FillCombos(parsed.crossBreeding, parsed.species);
                if (parsed.perkSettings == null) parsed.perkSettings = new PerkSettingsBalance();
                if (parsed.perks == null) parsed.perks = new List<PerkBalance>();
                AddMissingPerks(parsed.perks);
                if (parsed.quality == null) parsed.quality = new QualityBalance();
                if (parsed.research == null) parsed.research = new ResearchBalance();
                if (parsed.research.projects == null) parsed.research.projects = new List<ResearchProjectBalance>();
                AddMissingProjects(parsed.research.projects);
                if (parsed.reputation == null) parsed.reputation = new ReputationBalance();
                if (parsed.reputation.complaints == null || parsed.reputation.complaints.Count == 0) parsed.reputation.complaints = ComplaintBalance.CreateDefaults();
                if (parsed.finances == null) parsed.finances = new FinanceBalance();
                if (parsed.aquarium == null) parsed.aquarium = new AquariumBalance();
                if (parsed.aquarium.boothUpgrades == null || parsed.aquarium.boothUpgrades.Count == 0) parsed.aquarium.boothUpgrades = BoothUpgradeBalance.CreateDefaults();
                FillAquariumRules(parsed.aquarium);
                if (parsed.supplier != null && (parsed.supplier.faults == null || parsed.supplier.faults.Count == 0)) parsed.supplier.faults = EquipmentFaultBalance.CreateDefaults();
                if (parsed.supplier != null) EggTierBalance.FillHatchTables(parsed.supplier.eggTiers, parsed.species);
                if (parsed.supplier != null && !json.Contains("\"passable\"")) FillPassable(parsed.supplier.decorations);
                if (parsed.supplier != null) AddMissingDecorations(parsed.supplier.decorations);
                if (parsed.supplier != null && !json.Contains("\"maxSizeStepsOff\"")) FillMaxSizeStepsOff(parsed.supplier.decorations);
                return parsed;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FishBreeder] Balance file could not be read, using defaults: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Species added to the game after the balance file was saved join it with their default
        /// values, so new fish show up without losing anything edited in the console.
        /// </summary>
        static void AddMissingSpecies(List<Species> species)
        {
            var known = new HashSet<string>();
            foreach (var s in species) if (s != null && !string.IsNullOrEmpty(s.id)) known.Add(s.id);
            foreach (var s in Species.CreateDefaults())
                if (!known.Contains(s.id)) species.Add(s);
        }

        /// <summary>Perks added after the balance file was saved join it with their defaults, like species.</summary>
        static void AddMissingPerks(List<PerkBalance> perks)
        {
            var known = new HashSet<string>();
            foreach (var p in perks) if (p != null && !string.IsNullOrEmpty(p.id)) known.Add(p.id);
            foreach (var p in PerkBalance.CreateDefaults())
                if (!known.Contains(p.id)) perks.Add(p);
        }

        /// <summary>Research projects added after the balance file was saved join it with their defaults, like species.</summary>
        static void AddMissingProjects(List<ResearchProjectBalance> projects)
        {
            var known = new HashSet<string>();
            foreach (var p in projects) if (p != null && !string.IsNullOrEmpty(p.id)) known.Add(p.id);
            foreach (var p in ResearchProjectBalance.CreateDefaults())
                if (!known.Contains(p.id)) projects.Add(p);
        }

        /// <summary>The level 25 plants and the Java moss rock join a file saved before them, with their defaults, like species.</summary>
        static void AddMissingDecorations(List<DecorationBalance> decorations)
        {
            if (decorations == null) return;
            var added = new HashSet<string> { "Crypt", "JungleVal", "AmazonSword", "Aponogeton", "JavaMoss", "Grotto" };
            foreach (var d in new SupplierBalance().decorations)
                if (added.Contains(d.id) && !decorations.Exists(x => x != null && x.id == d.id)) decorations.Add(d);
        }

        /// <summary>
        /// A file saved before the level 25 plants' size cap: every piece gets its default. The
        /// Cryptocoryne lost its roots then too, so its old height would make the leaves bigger.
        /// </summary>
        static void FillMaxSizeStepsOff(List<DecorationBalance> decorations)
        {
            if (decorations == null) return;
            var defaults = new SupplierBalance().decorations;
            foreach (var item in decorations)
                foreach (var d in defaults)
                    if (item != null && d.id == item.id)
                    {
                        item.maxSizeStepsOff = d.maxSizeStepsOff;
                        if (item.id == "Crypt" && Mathf.Approximately(item.height, 0.32f)) item.height = d.height;
                    }
        }

        /// <summary>A file saved before plants could be swum through: the grassy ones get their default.</summary>
        static void FillPassable(List<DecorationBalance> decorations)
        {
            if (decorations == null) return;
            var defaults = new SupplierBalance().decorations;
            foreach (var item in decorations)
                foreach (var d in defaults)
                    if (item != null && d.id == item.id) item.passable = d.passable;
        }

        static int ReadDataVersion(string json)
        {
            var match = System.Text.RegularExpressions.Regex.Match(json, "\"dataVersion\"\\s*:\\s*(\\d+)");
            return match.Success ? int.Parse(match.Groups[1].Value) : 1;
        }

        /// <summary>
        /// Brings a file saved before a change to the defaults up to date, once: version 2 replaces
        /// the made-up species data with real-world names, families, categories, temperature, pH
        /// and salt ranges and school sizes, and sets the new fry box prices.
        /// </summary>
        static void Upgrade(BalanceData data, int fromVersion)
        {
            if (fromVersion < 2)
            {
                var defaults = new Dictionary<string, Species>();
                foreach (var s in Species.CreateDefaults()) defaults[s.id] = s;
                foreach (var s in data.species)
                {
                    if (s == null || s.id == null || !defaults.TryGetValue(s.id, out var d)) continue;
                    if (s.id == "FancyGoldfish" && s.displayName == "Fancy Goldfish") s.displayName = d.displayName;
                    s.scientificName = d.scientificName;
                    s.family = d.family;
                    s.category = d.category;
                    s.tempMin = d.tempMin; s.tempMax = d.tempMax;
                    s.phMin = d.phMin; s.phMax = d.phMax;
                    s.salinityMin = d.salinityMin; s.salinityMax = d.salinityMax;
                    s.schoolSize = d.schoolSize;
                    s.likesPlants = d.likesPlants;
                }
                var tiers = new SupplierBalance().eggTiers;
                if (data.supplier != null && data.supplier.eggTiers != null)
                    foreach (var tier in data.supplier.eggTiers)
                        foreach (var d in tiers)
                            if (tier != null && tier.id == d.id) tier.fryPrice = d.fryPrice;
            }
            if (fromVersion < 3)
            {
                var defaults = new Dictionary<string, Species>();
                foreach (var s in Species.CreateDefaults()) defaults[s.id] = s;
                foreach (var s in data.species)
                    if (s != null && s.id != null && defaults.TryGetValue(s.id, out var d)) s.favoriteFoods = new List<FoodType>(d.favoriteFoods);
                var fresh = new SupplierBalance();
                if (data.supplier != null)
                {
                    // The food list gains new foods and per-food numbers; take the new list, keeping prices you set.
                    var food = new List<FoodBalance>(fresh.food);
                    if (data.supplier.food != null)
                        foreach (var old in data.supplier.food)
                            foreach (var f in food)
                                if (old != null && old.type == f.type) { f.price = old.price; f.feedings = old.feedings; f.unlockLevel = old.unlockLevel; }
                    data.supplier.food = food;
                }
                if (data.store != null) data.store.starterDecorations = new List<string>();
            }
            if (fromVersion < 4)
            {
                var defaults = new Dictionary<string, Species>();
                foreach (var s in Species.CreateDefaults()) defaults[s.id] = s;
                foreach (var s in data.species)
                    if (s != null && s.id != null && defaults.TryGetValue(s.id, out var d)) s.minTankSize = d.minTankSize;
                // Bigger tanks are now earned with aquarium quality instead of Fishkeeping levels.
                var sizes = new StoreBalance().tankSizes;
                if (data.store != null && data.store.tankSizes != null)
                    for (int i = 0; i < data.store.tankSizes.Count && i < sizes.Count; i++)
                    {
                        data.store.tankSizes[i].qualityNeeded = sizes[i].qualityNeeded;
                        data.store.tankSizes[i].unlockLevel = 1;
                    }
            }
            if (fromVersion < 5)
            {
                // Research needs points instead of time steps, and five expansion rooms open with reputation.
                var projects = new Dictionary<string, int>();
                foreach (var p in ResearchProjectBalance.CreateDefaults()) projects[p.id] = p.points;
                if (data.research != null && data.research.projects != null)
                    foreach (var p in data.research.projects)
                        if (p != null) p.points = p.id != null && projects.TryGetValue(p.id, out var points) ? points : Mathf.Max(p.points, 40);
                if (data.research != null)
                {
                    var fresh = new ResearchBalance();
                    data.research.basePointsPerDay = fresh.basePointsPerDay;
                    data.research.pointsPerDollar = fresh.pointsPerDollar;
                    data.research.maxDailyBudget = fresh.maxDailyBudget;
                    data.research.budgetStep = fresh.budgetStep;
                }
                if (data.store != null) data.store.sections = SectionBalance.CreateDefaults();
            }
            if (fromVersion < 6)
            {
                // Bounties ask for much more.
                var targets = new Dictionary<string, int>();
                foreach (var p in ResearchProjectBalance.CreateDefaults()) targets[p.id] = p.target;
                if (data.research != null && data.research.projects != null)
                    foreach (var p in data.research.projects)
                        if (p != null && p.id != null && targets.TryGetValue(p.id, out var target)) p.target = target;
                // Reputation starts at half a star and every star is harder; rooms need fewer stars.
                if (data.shop != null) data.shop.startingReputation = new ShopBalance().startingReputation;
                if (data.store != null && data.store.sections != null)
                {
                    var rooms = SectionBalance.CreateDefaults();
                    for (int i = 0; i < data.store.sections.Count && i < rooms.Count; i++)
                        if (data.store.sections[i] != null) data.store.sections[i].starsNeeded = rooms[i].starsNeeded;
                }
                // Repairs are paid for: each model gets its repair cost.
                var fresh = new SupplierBalance();
                if (data.supplier != null)
                {
                    CopyRepairCosts(data.supplier.filters, fresh.filters);
                    CopyRepairCosts(data.supplier.heaters, fresh.heaters);
                    CopyRepairCosts(data.supplier.bubblers, fresh.bubblers);
                }
                if (data.perks != null)
                    foreach (var p in data.perks)
                    {
                        if (p != null && p.id == "handyman") p.text = "Repairs cost {0} less";
                        if (p != null && p.id == "local_celebrity") p.perRank = 0.005f;
                    }
            }
            if (fromVersion < 7)
            {
                // Wild tetras: their egg box goes in after the rare eggs, and their tank mates join the table.
                var fresh = new SupplierBalance();
                if (data.supplier != null && data.supplier.eggTiers != null && !data.supplier.eggTiers.Exists(t => t != null && t.id == Species.WildTetraBox))
                {
                    int at = data.supplier.eggTiers.FindIndex(t => t != null && t.id == "Rare");
                    var wild = fresh.eggTiers.Find(t => t.id == Species.WildTetraBox);
                    data.supplier.eggTiers.Insert(at >= 0 ? at + 1 : data.supplier.eggTiers.Count, wild);
                }
                if (data.relationships != null)
                {
                    var known = new HashSet<string>();
                    foreach (var r in data.relationships) if (r != null) known.Add(r.a + ">" + r.b);
                    foreach (var r in Relationships.CreateDefaults())
                        if ((IsWildTetra(data, r.a) || IsWildTetra(data, r.b)) && known.Add(r.a + ">" + r.b))
                            data.relationships.Add(r);
                }
            }
            if (fromVersion < 8)
                foreach (var s in data.species)
                    if (s != null) s.bendStart = Species.DefaultBendStart(s.id);
            if (fromVersion < 9)
            {
                // Wall aquarium equipment, which decorations each fish likes, and who roams.
                var fresh = new SupplierBalance();
                if (data.supplier != null)
                {
                    AddWallTiers(data.supplier.filters, fresh.filters);
                    AddWallTiers(data.supplier.heaters, fresh.heaters);
                    AddWallTiers(data.supplier.bubblers, fresh.bubblers);
                }
                var defaults = new Dictionary<string, Species>();
                foreach (var s in Species.CreateDefaults()) defaults[s.id] = s;
                foreach (var s in data.species)
                    if (s != null && s.id != null && defaults.TryGetValue(s.id, out var d))
                    {
                        s.likedDecorations = new List<string>(d.likedDecorations);
                        s.roams = d.roams;
                    }
                if (data.store != null) data.store.wallAquarium = new StoreBalance().wallAquarium;
            }
            if (fromVersion < 10)
            {
                // The big wall-aquarium fish: who they eat and get on with, their cross-breeding
                // partners, and a place in the egg boxes whose rare pick is exotic.
                if (data.relationships != null)
                {
                    var known = new HashSet<string>();
                    foreach (var r in data.relationships) if (r != null) known.Add(r.a + ">" + r.b);
                    foreach (var r in Relationships.CreateDefaults())
                        if ((BigFish.Contains(r.a) || BigFish.Contains(r.b)) && known.Add(r.a + ">" + r.b))
                            data.relationships.Add(r);
                }
                if (data.crossBreeding != null && data.crossBreeding.pairs != null)
                    foreach (var pair in CrossBreeding.DefaultPairs())
                        if ((BigFish.Contains(pair.a) || BigFish.Contains(pair.b))
                            && !data.crossBreeding.pairs.Exists(x => x != null && ((x.a == pair.a && x.b == pair.b) || (x.a == pair.b && x.b == pair.a))))
                            data.crossBreeding.pairs.Add(pair);
                if (data.supplier != null && data.supplier.eggTiers != null)
                    foreach (var tier in data.supplier.eggTiers)
                    {
                        if (tier == null || tier.hatch == null || tier.hatch.Count == 0 || tier.rarePool != SpeciesRarity.Exotic) continue;
                        foreach (var s in Species.CreateDefaults())
                            if (BigFish.Contains(s.id) && !tier.hatch.Exists(h => h != null && h.species == s.id))
                                tier.hatch.Add(new EggHatchBalance { species = s.id, weight = 2f, fromLevel = s.unlockLevel });
                    }
            }
            if (fromVersion < 11 && data.store != null)
            {
                // The wall aquarium is 30% deeper and shorter, holding the same water, and can be
                // raised in steps.
                var fresh = new StoreBalance();
                var wall = data.store.wallAquarium;
                if (wall == null) data.store.wallAquarium = fresh.wallAquarium;
                else
                {
                    wall.width = fresh.wallAquarium.width;
                    wall.depth = fresh.wallAquarium.depth;
                }
                if (data.store.wallAquariumHeights == null || data.store.wallAquariumHeights.Count == 0)
                    data.store.wallAquariumHeights = StoreBalance.DefaultWallHeights();
            }
            if (fromVersion < 12)
            {
                // Medium fish have their own limit: the default per size (which fish are medium is the size group, version 18).
                var fresh = new StoreBalance();
                if (data.store != null)
                {
                    CopyMediumCapacity(data.store.tankSizes, fresh.tankSizes);
                    if (data.store.wallAquarium != null) data.store.wallAquarium.mediumCapacity = fresh.wallAquarium.mediumCapacity;
                    CopyMediumCapacity(data.store.wallAquariumHeights, fresh.wallAquariumHeights);
                }
            }
            if (fromVersion < 13 && data.store != null)
            {
                // Decorations no longer grow with the tank's height (they were sized for a 0.9 m tank):
                // the wall aquarium as bought keeps the look it had, its taller upgrades no longer grow
                // them, and the player can make each piece up to twice as big as before.
                var fresh = new StoreBalance();
                float wallHeight = (data.store.wallAquarium ?? fresh.wallAquarium).height;
                data.store.wallDecorationSize *= wallHeight / 0.9f;
                data.store.wallDecorationMaxSize = Mathf.Max(data.store.wallDecorationMaxSize, fresh.wallDecorationMaxSize);
            }
            if (fromVersion < 14 && data.supplier != null)
            {
                // New photos for the wall aquariums, added to the saved list unless it has them.
                data.supplier.backgrounds ??= new List<BackgroundBalance>();
                foreach (var b in SupplierBalance.WallAquariumBackgrounds())
                    if (!data.supplier.backgrounds.Exists(x => x != null && x.id == b.id)) data.supplier.backgrounds.Add(b);
            }
            if (fromVersion < 15 && data.species != null)
            {
                // Real full-grown lengths for the fish that keep growing with room.
                foreach (var s in data.species)
                    if (s != null && s.fullGrownLength <= 0f) s.fullGrownLength = Species.DefaultFullGrownLength(s.id);
            }
            if (fromVersion < 16)
            {
                // The six medium fish of 2026-11-01 (AddMissingSpecies adds the fish themselves): who
                // they eat and get on with, their cross-breeding partners, and their places in the
                // egg boxes, as a fresh file would have them.
                if (data.relationships != null)
                {
                    var known = new HashSet<string>();
                    foreach (var r in data.relationships) if (r != null) known.Add(r.a + ">" + r.b);
                    foreach (var r in Relationships.CreateDefaults())
                        if ((MediumFish.Contains(r.a) || MediumFish.Contains(r.b)) && known.Add(r.a + ">" + r.b))
                            data.relationships.Add(r);
                }
                if (data.crossBreeding != null && data.crossBreeding.pairs != null)
                    foreach (var pair in CrossBreeding.DefaultPairs())
                        if ((MediumFish.Contains(pair.a) || MediumFish.Contains(pair.b))
                            && !data.crossBreeding.pairs.Exists(x => x != null && ((x.a == pair.a && x.b == pair.b) || (x.a == pair.b && x.b == pair.a))))
                            data.crossBreeding.pairs.Add(pair);
                if (data.supplier != null && data.supplier.eggTiers != null)
                {
                    var fresh = new SupplierBalance().eggTiers;
                    EggTierBalance.FillHatchTables(fresh, Species.CreateDefaults());
                    foreach (var tier in data.supplier.eggTiers)
                    {
                        if (tier == null || tier.hatch == null || tier.hatch.Count == 0) continue;
                        var def = fresh.Find(t => t.id == tier.id);
                        if (def == null) continue;
                        foreach (var h in def.hatch)
                            if (MediumFish.Contains(h.species) && !tier.hatch.Exists(x => x != null && x.species == h.species)) tier.hatch.Add(h);
                    }
                }
            }
            if (fromVersion < 17)
            {
                // The public aquarium's rules: the big wall fish only live there now, some fish won't
                // share a tank with too many of their kind, and the wall tanks hold at most 80 small
                // fish (a saved number that's already lower stays).
                if (data.species != null)
                    foreach (var s in data.species)
                    {
                        if (s == null) continue;
                        s.eastWingOnly = Species.DefaultEastWingOnly(s.id);
                        s.maxOfKind = Species.DefaultMaxOfKind(s.id);
                    }
                if (data.store != null)
                {
                    var fresh = new StoreBalance();
                    if (data.store.maxFishPerTank <= 0) data.store.maxFishPerTank = fresh.maxFishPerTank;
                    if (data.store.wallAquarium != null) data.store.wallAquarium.capacity = Mathf.Min(data.store.wallAquarium.capacity, fresh.wallAquarium.capacity);
                    if (data.store.wallAquariumHeights != null)
                        for (int i = 0; i < data.store.wallAquariumHeights.Count; i++)
                            if (data.store.wallAquariumHeights[i] != null)
                                data.store.wallAquariumHeights[i].capacity = Mathf.Min(data.store.wallAquariumHeights[i].capacity, fresh.wallAquariumHeights[Mathf.Min(i, fresh.wallAquariumHeights.Count - 1)].capacity);
                }
            }
            if (fromVersion < 18 && data.species != null)
            {
                // Size groups: the game's own fish get theirs from the table; any other kind (a copy
                // made in the console) is Large if it lives only in the aquarium, Small if it grows
                // with room, else Tiny, as the old length rules had it.
                var ownFish = new HashSet<string>();
                foreach (var s in Species.CreateDefaults()) ownFish.Add(s.id);
                foreach (var s in data.species)
                {
                    if (s == null) continue;
                    var group = Species.DefaultSizeGroup(s.id);
                    if (!ownFish.Contains(s.id ?? ""))
                        group = s.eastWingOnly ? SizeGroup.Large : s.GrowsWithRoom ? SizeGroup.Small : SizeGroup.Tiny;
                    s.sizeGroup = group;
                }
            }
            if (fromVersion < 19 && data.store != null)
            {
                // A limit of their own for small (hybrid) and large fish in every tank size, as a fresh
                // file has them; tiny and medium keep the numbers saved.
                var fresh = new StoreBalance();
                CopyGroupCapacity(data.store.tankSizes, fresh.tankSizes);
                if (data.store.wallAquarium != null) { data.store.wallAquarium.smallCapacity = fresh.wallAquarium.smallCapacity; data.store.wallAquarium.largeCapacity = fresh.wallAquarium.largeCapacity; }
                CopyGroupCapacity(data.store.wallAquariumHeights, fresh.wallAquariumHeights);
            }
            if (fromVersion < 20) UpgradeAlgae(data);
            if (fromVersion < 22) AddSpeciesRows(data, CollageFish);
            if (fromVersion < 23) SeparateWaters(data);
            if (fromVersion < 24) RarityBoxes(data);
            if (fromVersion < 27) UpgradeAlgaeTargets(data);
            if (fromVersion < 28) UpgradeWaterPerks(data);
            if (fromVersion < 29) UpgradeAlgaeStages(data);
            data.dataVersion = CurrentDataVersion;
        }

        /// <summary>
        /// Version 20, the algae rework: algae eaters for every tank size, fish limits and steady
        /// algae levels for the filters (by name, else by place in the list), the cleaning goal
        /// comes up less and asks for less, and the to-do list minds algae when customers start to.
        /// </summary>
        static void UpgradeAlgae(BalanceData data)
        {
            if (data.progression != null && data.progression.dailyGoals != null)
                foreach (var goal in data.progression.dailyGoals)
                {
                    if (goal == null) continue;
                    goal.weight = 1f;
                    if (goal.kind != GoalKind.CleanTanks) continue;
                    goal.text = "Clean tanks {0} times";
                    goal.baseTarget = Mathf.Min(goal.baseTarget, 2);
                    goal.weight = 0.35f;
                }
            if (data.supplier != null && data.supplier.food != null)
                foreach (var food in data.supplier.food)
                    if (food != null && food.type == FoodType.AlgaeWafers && food.blurb == "Sinking wafers of algae and greens, for grazers and bottom feeders.") food.blurb = SupplierBalance.WaferBlurb;
            if (data.milestones != null)
                foreach (var m in data.milestones)
                    if (m != null && m.text == "Wipe a tank") m.text = "Clean a tank";
            if (data.perks != null)
                foreach (var perk in data.perks)
                {
                    if (perk == null) continue;
                    if (perk.effect == PerkEffect.StrongerWipes && perk.text == "Wipes clean {0} more") perk.text = "Clean tank takes off {0} more algae";
                    if (perk.effect == PerkEffect.ExtraWipes && perk.text == "{0} extra wipe for every tank each session") perk.text = "{0} extra clean for every tank each session";
                    if (perk.effect == PerkEffect.SlowerAlgae && perk.text == "Algae grows {0} slower") perk.text = "Algae climbs {0} slower (its maximum stays the same)";
                }
        }

        /// <summary>
        /// Version 27 (25 and 26 were a soft cap and a growth rate, replaced before they shipped),
        /// algae targets: every filter gets its fish limit back and every plant how much it raises
        /// the target (by name or id, else by place in the list), feeding adds algae that goes again,
        /// blooms start the moment algae reaches 60%, and the filter perk adds fish.
        /// </summary>
        static void UpgradeAlgaeTargets(BalanceData data)
        {
            if (data.supplier != null && data.supplier.filters != null)
            {
                var defaults = new SupplierBalance().filters;
                for (int i = 0; i < data.supplier.filters.Count; i++)
                {
                    var filter = data.supplier.filters[i];
                    if (filter == null) continue;
                    filter.fishCapacity = (defaults.Find(x => x.name == filter.name) ?? defaults[Mathf.Min(i, defaults.Count - 1)]).fishCapacity;
                }
            }
            if (data.perks != null)
                foreach (var perk in data.perks)
                {
                    if (perk == null) continue;
                    if (perk.effect == PerkEffect.SlowerAlgae && perk.text != null && perk.text.StartsWith("Algae climbs {0} slower")) perk.text = PerkBalance.SlowerAlgaeText;
                    if (perk.id == "steady_filters")
                    {
                        var d = PerkBalance.CreateDefaults().Find(x => x.id == perk.id);
                        perk.text = d.text;
                        perk.perRank = d.perRank;
                        perk.percent = d.percent;
                    }
                }
        }

        /// <summary>
        /// Version 28: Algae control is replaced (in its place) by Water quality control, Elbow grease
        /// adds water quality, and Fine filtration joins after Steady filters. Points spent on Algae
        /// control come back, since that perk is gone.
        /// </summary>
        static void UpgradeWaterPerks(BalanceData data)
        {
            if (data.perks == null) return;
            data.perks.RemoveAll(p => p != null && (p.id == "water_quality_control" || p.id == "fine_filtration"));
            int algae = data.perks.FindIndex(p => p != null && p.id == "algae_control");
            if (algae >= 0) data.perks[algae] = PerkBalance.WaterQualityControl();
            else data.perks.Add(PerkBalance.WaterQualityControl());
            int filters = data.perks.FindIndex(p => p != null && p.id == "steady_filters");
            data.perks.Insert(filters >= 0 ? filters + 1 : data.perks.Count, PerkBalance.FineFiltration());
            foreach (var perk in data.perks)
                if (perk != null && perk.effect == PerkEffect.StrongerWipes) perk.text = PerkBalance.StrongerWipesText;
        }

        /// <summary>
        /// Version 29, algae stages: the tank's algae is a stage (Clear, Healthy green, Overgrown,
        /// Bloom) picked from load over capacity, not a percentage. The algae settings start from the
        /// new defaults (the old ones meant percentages), every plant gets its algae load and the
        /// Java moss rock its algae film (by id), and the Steady filters perk text follows.
        /// </summary>
        static void UpgradeAlgaeStages(BalanceData data)
        {
            var old = data.algae;
            var fresh = new AlgaeBalance();
            if (old != null)
            {
                // Cleaning and deep cleaning rules carry over; everything about percentages is new.
                fresh.cleansPerSession = old.cleansPerSession;
                fresh.extraCleanEveryFishkeepingLevels = old.extraCleanEveryFishkeepingLevels;
                fresh.cleanQualityRestored = old.cleanQualityRestored;
                fresh.cleanQualityBonusPerFishkeepingLevel = old.cleanQualityBonusPerFishkeepingLevel;
                fresh.deepCleansPerSession = old.deepCleansPerSession;
                fresh.deepCleanPrice = old.deepCleanPrice;
                fresh.deepCleanQualityRestored = old.deepCleanQualityRestored;
                fresh.deepCleanInjuryChance = old.deepCleanInjuryChance;
                fresh.deepCleanInjuryLessPerLevel = old.deepCleanInjuryLessPerLevel;
                fresh.deepCleanMinInjuryChance = old.deepCleanMinInjuryChance;
                if (old.deepCleanInjuries != null && old.deepCleanInjuries.Count > 0) fresh.deepCleanInjuries = old.deepCleanInjuries;
                fresh.tinyFishLoad = old.tinyFishLoad; fresh.smallFishLoad = old.smallFishLoad; fresh.mediumFishLoad = old.mediumFishLoad; fresh.largeFishLoad = old.largeFishLoad;
                fresh.bloomDeathChance = old.bloomDeathChance; fresh.bloomIllnessChance = old.bloomIllnessChance; fresh.bloomStress = old.bloomStress;
                fresh.healthyAlgaeBonus = old.healthyAlgaeBonus;
            }
            data.algae = fresh;
            if (data.supplier != null && data.supplier.food != null)
                foreach (var food in data.supplier.food)
                    if (food != null && food.blurb == SupplierBalance.OldWaferBlurb) food.blurb = SupplierBalance.WaferBlurb;
            if (data.supplier != null && data.supplier.decorations != null)
            {
                var defaults = new SupplierBalance().decorations;
                foreach (var item in data.supplier.decorations)
                {
                    var d = item != null ? defaults.Find(x => x.id == item.id) : null;
                    if (d == null) continue;
                    item.algaeLoad = d.algaeLoad;
                    item.algaeFilm = d.algaeFilm;
                }
            }
            if (data.perks != null)
                foreach (var perk in data.perks)
                    if (perk != null && perk.id == "steady_filters")
                    {
                        var d = PerkBalance.CreateDefaults().Find(x => x.id == perk.id);
                        if (d != null) perk.text = d.text;
                    }
        }

        /// <summary>The small and large fish limits from the defaults, size by size (the last default carries on).</summary>
        static void CopyGroupCapacity(List<TankSizeBalance> saved, List<TankSizeBalance> defaults)
        {
            if (saved == null || defaults == null || defaults.Count == 0) return;
            for (int i = 0; i < saved.Count; i++)
            {
                if (saved[i] == null) continue;
                var d = defaults[Mathf.Min(i, defaults.Count - 1)];
                saved[i].smallCapacity = d.smallCapacity;
                saved[i].largeCapacity = d.largeCapacity;
            }
        }

        /// <summary>A file saved before the aquarium's size classes, market and dives: empty lists get their defaults.</summary>
        static void FillAquariumRules(AquariumBalance aquarium)
        {
            var fresh = new AquariumBalance();
            if (aquarium.smallPerExhibit == null || aquarium.smallPerExhibit.Count == 0) aquarium.smallPerExhibit = fresh.smallPerExhibit;
            if (aquarium.mediumPerExhibit == null || aquarium.mediumPerExhibit.Count == 0) aquarium.mediumPerExhibit = fresh.mediumPerExhibit;
            if (aquarium.largePerExhibit == null || aquarium.largePerExhibit.Count == 0) aquarium.largePerExhibit = fresh.largePerExhibit;
            if (aquarium.scuba == null) aquarium.scuba = fresh.scuba;
            var scuba = aquarium.scuba;
            if (scuba.gear == null || scuba.gear.Count == 0) scuba.gear = ScubaGearBalance.CreateDefaults();
            if (scuba.finds == null || scuba.finds.Count == 0) scuba.finds = ScubaFindBalance.CreateDefaults();
            if (scuba.rarityWeights == null || scuba.rarityWeights.Count == 0) scuba.rarityWeights = fresh.scuba.rarityWeights;
            if (scuba.holdingFishPerSize == null || scuba.holdingFishPerSize.Count == 0) scuba.holdingFishPerSize = fresh.scuba.holdingFishPerSize;
        }

        static readonly HashSet<string> BigFish = new HashSet<string> { "CrimsonJewelCichlid", "SilverFlamefin" };
        static readonly HashSet<string> MediumFish = new HashSet<string> { "Pumpkinseed", "ArcticGrayling", "TexasCichlid", "Frontosa", "JackDempsey", "PeacockBass" };
        static readonly HashSet<string> CollageFish = new HashSet<string>
        {
            "BanggaiCardinal", "CoralBeauty", "ClownLoach", "ClownTrigger", "GiantTrevally", "WatchmanGoby",
            "NapoleonWrasse", "BlueTang", "PicassoTrigger", "RoyalGramma", "YellowTang", "ZebraLoach",
        };

        /// <summary>
        /// Version 23: salt and fresh water fish never meet. The reef egg boxes join the file (their
        /// hatch tables fill on load), the freshwater boxes lose their saltwater fish, and
        /// relationships and cross pairs between a freshwater and a saltwater kind go.
        /// </summary>
        static void SeparateWaters(BalanceData data)
        {
            var salt = new Dictionary<string, bool>();
            if (data.species != null) foreach (var s in data.species) if (s != null && s.id != null) salt[s.id] = s.IsSaltwater;
            bool Across(string a, string b) => a != null && b != null && salt.TryGetValue(a, out var sa) && salt.TryGetValue(b, out var sb) && sa != sb;
            if (data.relationships != null) data.relationships.RemoveAll(r => r != null && Across(r.a, r.b));
            if (data.crossBreeding != null && data.crossBreeding.pairs != null) data.crossBreeding.pairs.RemoveAll(p => p != null && Across(p.a, p.b));
            if (data.supplier == null || data.supplier.eggTiers == null) return;
            foreach (var tier in data.supplier.eggTiers)
                if (tier != null && tier.hatch != null)
                    tier.hatch.RemoveAll(h => h != null && h.species != null && salt.TryGetValue(h.species, out var s) && s != tier.saltwater);
            foreach (var tier in new SupplierBalance().eggTiers)
                if (tier.saltwater && !data.supplier.eggTiers.Exists(x => x != null && x.id == tier.id)) data.supplier.eggTiers.Add(tier);
        }

        /// <summary>
        /// Version 24: the old boxes (simple, rare, ultra rare, legendary, ancient, reef, rare reef)
        /// become one box per rarity for each water. Their hatch tables fill on load from the
        /// rarities; the wild tetra box and any boxes of the file's own stay as they were.
        /// </summary>
        static void RarityBoxes(BalanceData data)
        {
            if (data.supplier == null) return;
            var old = new HashSet<string> { "Simple", "Rare", "UltraRare", "Legendary", "Ancient", "Reef", "RareReef" };
            var saved = data.supplier.eggTiers ?? new List<EggTierBalance>();
            var tiers = new List<EggTierBalance>();
            foreach (var tier in SupplierBalance.DefaultEggTiers())
            {
                var kept = saved.Find(t => t != null && t.id == tier.id && !old.Contains(t.id));
                tiers.Add(kept ?? tier);
            }
            foreach (var tier in saved)
                if (tier != null && !old.Contains(tier.id ?? "") && !tiers.Exists(t => t.id == tier.id)) tiers.Add(tier);
            data.supplier.eggTiers = tiers;
        }

        /// <summary>
        /// Fish added to the game (AddMissingSpecies adds the fish themselves): who they eat and get
        /// on with, their cross-breeding partners, their places in the egg boxes and the dive finds,
        /// as a fresh file would have them, keeping everything already in the file.
        /// </summary>
        static void AddSpeciesRows(BalanceData data, HashSet<string> fish)
        {
            if (data.relationships != null)
            {
                var known = new HashSet<string>();
                foreach (var r in data.relationships) if (r != null) known.Add(r.a + ">" + r.b);
                foreach (var r in Relationships.CreateDefaults())
                    if ((fish.Contains(r.a) || fish.Contains(r.b)) && known.Add(r.a + ">" + r.b))
                        data.relationships.Add(r);
            }
            if (data.crossBreeding != null && data.crossBreeding.pairs != null)
                foreach (var pair in CrossBreeding.DefaultPairs())
                    if ((fish.Contains(pair.a) || fish.Contains(pair.b))
                        && !data.crossBreeding.pairs.Exists(x => x != null && ((x.a == pair.a && x.b == pair.b) || (x.a == pair.b && x.b == pair.a))))
                        data.crossBreeding.pairs.Add(pair);
            if (data.supplier != null && data.supplier.eggTiers != null)
            {
                var fresh = new SupplierBalance().eggTiers;
                EggTierBalance.FillHatchTables(fresh, Species.CreateDefaults());
                foreach (var tier in data.supplier.eggTiers)
                {
                    if (tier == null || tier.hatch == null || tier.hatch.Count == 0) continue;
                    var def = fresh.Find(t => t.id == tier.id);
                    if (def == null) continue;
                    foreach (var h in def.hatch)
                        if (fish.Contains(h.species) && !tier.hatch.Exists(x => x != null && x.species == h.species)) tier.hatch.Add(h);
                }
            }
            var scuba = data.aquarium != null ? data.aquarium.scuba : null;
            if (scuba != null && scuba.finds != null && scuba.finds.Count > 0)
                foreach (var find in ScubaFindBalance.CreateDefaults())
                    if (fish.Contains(find.species) && !scuba.finds.Exists(x => x != null && x.species == find.species)) scuba.finds.Add(find);
        }

        static bool IsWildTetra(BalanceData data, string id)
        {
            foreach (var s in data.species) if (s != null && s.id == id) return s.onlyInBox == Species.WildTetraBox;
            return false;
        }

        static void AddWallTiers(List<EquipmentTierBalance> saved, List<EquipmentTierBalance> defaults)
        {
            if (saved == null || defaults == null || saved.Exists(t => t != null && t.wallAquariumOnly)) return;
            foreach (var tier in defaults) if (tier.wallAquariumOnly) saved.Add(tier);
        }

        static void CopyMediumCapacity(List<TankSizeBalance> saved, List<TankSizeBalance> defaults)
        {
            if (saved == null || defaults == null || defaults.Count == 0) return;
            for (int i = 0; i < saved.Count; i++)
                if (saved[i] != null) saved[i].mediumCapacity = defaults[Mathf.Min(i, defaults.Count - 1)].mediumCapacity;
        }

        static void CopyRepairCosts(List<EquipmentTierBalance> saved, List<EquipmentTierBalance> defaults)
        {
            if (saved == null || defaults == null) return;
            for (int i = 0; i < saved.Count; i++)
                if (saved[i] != null) saved[i].repairCost = defaults[Mathf.Min(i, defaults.Count - 1)].repairCost;
        }

        /// <summary>Applies new balance JSON right away (the console calls this while playing).</summary>
        public static bool Apply(string json)
        {
            var parsed = Parse(json);
            if (parsed == null) return false;
            data = parsed;
            Changed?.Invoke();
            return true;
        }

        public static string DefaultJson() => JsonUtility.ToJson(Defaults(), true);

        static BalanceData Defaults()
        {
            var defaults = new BalanceData();
            CrossBreeding.FillCombos(defaults.crossBreeding, defaults.species);
            EggTierBalance.FillHatchTables(defaults.supplier.eggTiers, defaults.species);
            return defaults;
        }
    }
}
