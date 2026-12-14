using System.Collections.Generic;
using FishBreeder.Core;
using UnityEngine;

namespace FishBreeder
{
    /// <summary>
    /// The aquarium: its bounds, the fish living (and lying dead) in it, its water and equipment.
    /// Water changes only at time steps (shop opening and closing) and through the player's actions,
    /// so a tank left alone while the shop is closed stays exactly as it is.
    /// </summary>
    public partial class Tank : MonoBehaviour
    {
        [SerializeField] Vector3 innerSize = new Vector3(1.6f, 0.9f, 0.7f);
        [SerializeField] int sizeIndex;
        [SerializeField, Range(0f, 1f)] float waterQuality = 1f;
        [SerializeField] float temperature = 22f;
        [SerializeField] float ph = 7.2f;
        [SerializeField] float salinity;
        [SerializeField] bool pests;
        [SerializeField] float heaterSetting = 25f;
        [SerializeField] InstalledEquipment filter, heater, bubbler;

        readonly List<Fish> residents = new List<Fish>();
        readonly List<Fish> corpses = new List<Fish>();
        Material backWallMaterial;
        Material backgroundMaterial;
        string backgroundId = "";

        /// <summary>The picture on the back glass (a <see cref="BackgroundBalance"/> id), or "" for plain glass.</summary>
        public string BackgroundId => backgroundId;

        /// <summary>Puts a picture on the back glass ("" or null takes it down). A new picture starts centred and as wide as it fits.</summary>
        public void SetBackground(string id)
        {
            backgroundId = id ?? "";
            backgroundZoom = 1f;
            backgroundCenter = new Vector2(0.5f, 0.5f);
            BuildBackground();
        }

        float backgroundZoom = 1f;
        Vector2 backgroundCenter = new Vector2(0.5f, 0.5f);

        readonly List<Material> sideMaterials = new List<Material>();
        string sideBackgroundId = "";

        /// <summary>The picture on both side glasses of a wall aquarium (a <see cref="BackgroundBalance"/> id), or "" for plain glass.</summary>
        public string SideBackgroundId => sideBackgroundId;

        /// <summary>Puts one picture on both side glasses of a wall aquarium ("" or null takes it down).</summary>
        public void SetSideBackground(string id)
        {
            sideBackgroundId = id ?? "";
            BuildSideBackgrounds();
        }

        /// <summary>How far the picture is zoomed in past just covering the glass (1 = as wide as it fits).</summary>
        public float BackgroundZoom => backgroundZoom;
        /// <summary>The middle of the part of the picture that shows, in texture space (0.5, 0.5 is centred).</summary>
        public Vector2 BackgroundCenter => backgroundCenter;

        /// <summary>
        /// Moves and zooms the picture on the back glass. It never gets smaller than the glass: at
        /// zoom 1 it just covers it, and it can't be slid so far that an edge shows.
        /// </summary>
        public void SetBackgroundCrop(Vector2 center, float zoom)
        {
            backgroundZoom = Mathf.Clamp(zoom, 1f, MaxBackgroundZoom);
            backgroundCenter = center;
            ApplyBackgroundCrop();
        }

        public const float MaxBackgroundZoom = 4f;

        /// <summary>Slides the picture by this much in metres across the glass (right and up), as if dragged.</summary>
        public void DragBackground(Vector2 metres)
        {
            if (backgroundMaterial == null) return;
            var scale = backgroundMaterial.mainTextureScale;
            backgroundCenter -= new Vector2(metres.x * scale.x / Mathf.Max(0.01f, innerSize.x), metres.y * scale.y / Mathf.Max(0.01f, innerSize.y));
            ApplyBackgroundCrop();
        }

        /// <summary>The part of the picture showing (in texture space): the cover crop, zoomed, kept inside the picture.</summary>
        void ApplyBackgroundCrop()
        {
            if (backgroundMaterial == null || backgroundMaterial.mainTexture == null) return;
            var texture = backgroundMaterial.mainTexture;
            var b = innerSize;
            float tankAspect = b.x / Mathf.Max(0.01f, b.y), textureAspect = texture.width / (float)Mathf.Max(1, texture.height);
            var cover = tankAspect > textureAspect ? new Vector2(1f, textureAspect / tankAspect) : new Vector2(tankAspect / textureAspect, 1f);
            var scale = cover / backgroundZoom;
            backgroundCenter = new Vector2(Mathf.Clamp(backgroundCenter.x, scale.x * 0.5f, 1f - scale.x * 0.5f), Mathf.Clamp(backgroundCenter.y, scale.y * 0.5f, 1f - scale.y * 0.5f));
            backgroundMaterial.mainTextureScale = scale;
            backgroundMaterial.mainTextureOffset = backgroundCenter - scale * 0.5f;
        }
        TankWater water;
        TankAlgaeGlass algaeGlass;
        Transform visuals;
        TankDecor decor;
        TankBubbles bubbles;
        TankFilterFlow flow;
        /// <summary>The 3D model of each kind of equipment, by <see cref="EquipmentKind"/>.</summary>
        readonly GameObject[] equipmentModels = new GameObject[3];
        static readonly Color ClearWater = new Color(0.12f, 0.35f, 0.55f);
        static readonly Color MurkyWater = new Color(0.25f, 0.33f, 0.12f);

        /// <summary>The tank the camera is looking into; null in the store view.</summary>
        public static Tank Focused;

        /// <summary>Living fish.</summary>
        public IReadOnlyList<Fish> Residents => residents;
        /// <summary>Dead fish floating at the top until the player removes them.</summary>
        public IReadOnlyList<Fish> Corpses => corpses;
        public float WaterQuality => waterQuality;
        /// <summary>How dirty the water is for fry (0..1): water quality lost, or with the nitrogen cycle only what ammonia and nitrite cost (what the test tubes show as danger).</summary>
        public float FryDirt
        {
            get
            {
                float dirt = 1f - waterQuality;
                NitrogenFryDirt(ref dirt);
                return Mathf.Clamp01(dirt);
            }
        }
        partial void NitrogenFryDirt(ref float dirt);
        public float Temperature => temperature;
        public float Ph => ph;
        public float Salinity => salinity;
        public bool IsSaltwater => salinity > 15f;
        public bool HasPests => pests;
        /// <summary>Name the player knows the tank by, for messages ("Breeder tank 1").</summary>
        public string Title { get; set; } = "a tank";
        public bool HasFilter => filter != null;
        public bool HasHeater => heater != null;
        public bool HasBubbler => bubbler != null;
        public bool FilterWorking => filter != null && !filter.broken;
        public bool HeaterWorking => heater != null && !heater.broken;
        public bool BubblerWorking => bubbler != null && !bubbler.broken;

        /// <summary>The installed filter, heater or bubbler, or null.</summary>
        public InstalledEquipment GetEquipment(EquipmentKind kind)
        {
            switch (kind)
            {
                case EquipmentKind.Filter: return filter;
                case EquipmentKind.Heater: return heater;
                default: return bubbler;
            }
        }

        /// <summary>Equipment that has broken down and needs a repair kit.</summary>
        public List<InstalledEquipment> BrokenEquipment
        {
            get
            {
                var list = new List<InstalledEquipment>();
                foreach (var kind in Equipment.Kinds)
                {
                    var item = GetEquipment(kind);
                    if (item != null && item.broken) list.Add(item);
                }
                return list;
            }
        }
        public float HeaterSetting => heaterSetting;
        public TankDecor Decor => decor;
        public int DecorCount => decor != null ? decor.Count : 0;
        public bool HasPlants => decor != null && decor.HasPlants;
        /// <summary>Fed since the last time step (the to-do list uses it to know hungry fish were seen to).</summary>
        public bool FedSinceTimeStep { get; set; }

        /// <summary>Which of the balance's tank sizes this is (0 = the standard size every tank starts as, <see cref="WallSize"/> and up the wall aquarium).</summary>
        public int SizeIndex => sizeIndex;

        /// <summary>
        /// The size index of the East wing's wall aquarium: bigger than every other size, and never
        /// upgraded to. Each height it's raised to is one more (<see cref="StoreBalance.WallAquariumStep"/>).
        /// </summary>
        public const int WallSize = 100;
        public bool IsWallAquarium => sizeIndex >= WallSize;

        public TankSizeBalance SizeInfo
        {
            get
            {
                if (IsWallAquarium) return Balance.Data.store.WallAquariumStep(sizeIndex - WallSize);
                var sizes = Balance.Data.store.tankSizes;
                if (sizes == null || sizes.Count == 0) return new TankSizeBalance { name = "Standard" };
                return sizes[Mathf.Clamp(sizeIndex, 0, sizes.Count - 1)];
            }
        }
        /// <summary>
        /// The tank's fish limit. It's a soft limit: you can put more in (up to <see cref="HardCapacity"/>),
        /// but every fish over it hurts the health of all of them, dirties the water faster and spreads illness.
        /// </summary>
        public int Capacity => IsExhibit ? Store.PublicAquarium.ExhibitCapacity(this) : IsHolding ? Store.PublicAquarium.HoldingCapacity(this) : CapacityOf(SizeInfo);

        /// <summary>What the tank is for, set by <see cref="Store.StoreTank"/>: exhibits and holding tanks have their own rules about who goes in.</summary>
        public Store.TankRole Role { get; set; }
        /// <summary>One of the public aquarium's two exhibits: only fish that grow big, by size class (see <see cref="Store.PublicAquarium.SizeClass"/>).</summary>
        public bool IsExhibit => Role == Store.TankRole.Exhibit;
        /// <summary>A holding tank in the big breeding room, for the fish the seller brings back from his dives.</summary>
        public bool IsHolding => Role == Store.TankRole.Holding;

        /// <summary>How far (0..1) fish here can grow towards their real full-grown length (see <see cref="GrowthBalance"/>).</summary>
        public float GrowthRoom => Balance.Data.growth.RoomFor(SizeInfo);
        /// <summary>How many fish a tank of this size holds, with the Roomy tanks perk.</summary>
        public static int CapacityOf(TankSizeBalance size) => Mathf.Clamp(Mathf.RoundToInt(size.capacity * Perks.More(PerkEffect.RoomierTanks)), 1, MaxFish);
        /// <summary>No ordinary tank holds more small fish than this, whatever its size or perks (the wall tanks included).</summary>
        public static int MaxFish => Mathf.Max(1, Balance.Data.store.maxFishPerTank);
        /// <summary>Decoration spots: the size's own, plus any from the Aquascaper perk.</summary>
        public int DecorationSlots => SizeInfo.decorationSlots + Perks.Count(PerkEffect.DecorationSpots);
        /// <summary>No more small fish than this fit at all.</summary>
        public int HardCapacity => Mathf.Max(Capacity, Mathf.Min(MaxFish, Mathf.FloorToInt(Capacity * Balance.Data.store.tankHardLimitMultiplier)));
        /// <summary>
        /// Each size group has its own limit (see <see cref="Genetics.SizeGroup"/>). Tiny fish have the
        /// tank's main, soft limit (<see cref="Capacity"/>); small (hybrid), medium and large fish each
        /// have their own, and it's a hard one: there's simply no room for another.
        /// </summary>
        public int GroupCapacity(Genetics.SizeGroup group) => group == Genetics.SizeGroup.Tiny ? Capacity : GroupCapacityOf(SizeInfo, group);
        public static int GroupCapacityOf(TankSizeBalance size, Genetics.SizeGroup group)
        {
            switch (group)
            {
                case Genetics.SizeGroup.Small: return Mathf.Max(0, size.smallCapacity);
                case Genetics.SizeGroup.Medium: return Mathf.Max(0, size.mediumCapacity);
                case Genetics.SizeGroup.Large: return Mathf.Max(0, size.largeCapacity);
                default: return CapacityOf(size);
            }
        }
        /// <summary>"24 tiny, 6 small, 4 medium and no large fish": a tank size's four limits.</summary>
        public static string LimitsText(TankSizeBalance size)
        {
            string n(Genetics.SizeGroup g) { int c = GroupCapacityOf(size, g); return c > 0 ? c.ToString() : "no"; }
            return $"{n(Genetics.SizeGroup.Tiny)} tiny, {n(Genetics.SizeGroup.Small)} small, {n(Genetics.SizeGroup.Medium)} medium and {n(Genetics.SizeGroup.Large)} large fish";
        }
        /// <summary>Fish of this size group here.</summary>
        public int GroupCount(Genetics.SizeGroup group)
        {
            int n = 0;
            foreach (var fish in residents) if (fish != null && fish.Species != null && fish.Species.sizeGroup == group) n++;
            return n;
        }
        /// <summary>Room left for this size group (tiny fish: before the hard limit).</summary>
        public int GroupFreeSpace(Genetics.SizeGroup group) => group == Genetics.SizeGroup.Tiny ? FreeSpace : Mathf.Max(0, GroupCapacity(group) - GroupCount(group));
        /// <summary>Tiny fish here: what <see cref="Capacity"/> and crowding count.</summary>
        public int TinyCount => GroupCount(Genetics.SizeGroup.Tiny);
        /// <summary>Tiny fish over the limit (0 when within it).</summary>
        public int OverLimit => Mathf.Max(0, TinyCount - Capacity);
        public bool IsOvercrowded => TinyCount > Capacity;
        public Vector3 InnerSize => innerSize;
        /// <summary>Aquarium quality from its equipment and decorations; it opens up bigger sizes (see <see cref="TankQuality"/>).</summary>
        public int Quality => TankQuality.Score(this);

        /// <summary>Fish the tank keeps in full oxygen: more with a (working) bubbler, and more with a better one.</summary>
        public int OxygenFor => BubblerWorking ? Mathf.Max(1, Mathf.RoundToInt(bubbler.Info.effect)) : Mathf.Max(1, GameConfig.Active.fishPerTankWithoutBubbler);

        /// <summary>1 when there's plenty, dropping as more fish share the water than the air supply covers.</summary>
        public float Oxygen
        {
            get
            {
                int limit = OxygenFor;
                return Mathf.Clamp01(1f - Mathf.Max(0, residents.Count - limit) / (float)limit);
            }
        }

        /// <summary>One number for how the water looks to a customer: 1 sparkling, 0 a swamp. Algae only counts once customers start minding it (see <see cref="AlgaeNuisance"/>).</summary>
        public float WaterHealth => Mathf.Clamp01(Mathf.Min(waterQuality, 1f - AlgaeNuisance) - (pests ? 0.15f : 0f));

        /// <summary>The water, in world space. Tanks only ever turn in quarter turns, so this stays exact when one faces a side wall.</summary>
        public Bounds InnerBounds
        {
            get
            {
                var size = transform.rotation * innerSize;
                return new Bounds(transform.position + Vector3.up * innerSize.y * 0.5f, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
            }
        }

        /// <summary>The side customers look in from (the backdrop is on the other side).</summary>
        public Vector3 Front => -transform.forward;
        /// <summary>Height of the water's surface, where bubbles pop and ripples spread.</summary>
        public float SurfaceY => InnerBounds.max.y - 0.04f;
        /// <summary>Not even one more tiny fish fits (the hard limit, well past the soft one).</summary>
        public bool IsFull => TinyCount >= HardCapacity;
        /// <summary>Room left for tiny fish before the hard limit.</summary>
        public int FreeSpace => Mathf.Max(0, HardCapacity - TinyCount);
        /// <summary>Room left for tiny fish before the tank is overcrowded.</summary>
        public int FreeSpaceBeforeLimit => Mathf.Max(0, Capacity - TinyCount);
        /// <summary>
        /// Whether one more of this kind fits: in an exhibit, against its size class's limit; in a
        /// holding tank, only the seller's finds; elsewhere medium fish against their own limit and
        /// small fish against the hard limit (and never the fish that only live in the aquarium).
        /// </summary>
        public bool HasRoomFor(Genetics.Species species) => FreeSpaceFor(species) > 0;

        /// <summary>A public aquarium exhibit's climate: only fish suited to it go in (None takes any fish).</summary>
        public Store.ExhibitClimate Climate { get; set; }

        /// <summary>Whether this kind of fish suits the tank's climate (always, outside the public aquarium).</summary>
        public bool Suits(Genetics.Species species) => Store.PublicAquarium.Suits(Climate, species);
        /// <summary>How many more of this kind fit (exhibits: its size class; holding tanks: the seller's finds; medium: their own limit; small: the hard limit).</summary>
        public int FreeSpaceFor(Genetics.Species species)
        {
            if (species == null) return FreeSpace;
            if (IsExhibit) return Store.PublicAquarium.ExhibitRoomFor(this, species);
            if (IsHolding) return species.eastWingOnly ? Mathf.Max(0, Capacity - residents.Count) : 0;
            if (species.eastWingOnly || !Suits(species)) return 0;
            return GroupFreeSpace(species.sizeGroup);
        }

        /// <summary>Which of the tank's limits a fish of this kind counts against: an exhibit's size classes, a holding tank's one limit, or its size group's.</summary>
        public int LimitGroup(Genetics.Species species)
        {
            if (IsExhibit) return (int)Store.PublicAquarium.SizeClass(species);
            if (IsHolding || species == null) return 0;
            return (int)species.sizeGroup;
        }

        /// <summary>
        /// Why this fish can't move in here (a few words for the move buttons), or null if it can:
        /// only fish that grow big go in the exhibits, by size class and climate; the seller's finds
        /// live only in the exhibits or a holding tank; and a fish that has grown to its full size
        /// can't go back into an ordinary tank.
        /// </summary>
        public string WhyNotFor(Fish fish)
        {
            if (fish == null || fish.IsDead) return "gone";
            var species = fish.Species;
            if (IsExhibit)
            {
                if (fish.IdentityHidden) return "too young to tell";
                if (!species.CanLiveInEastWing) return "tiny fish: tanks only";
                if (!Suits(species)) return $"{Store.PublicAquarium.ClimateName(Climate).ToLower()} only";
                return HasRoomFor(species) ? null : $"no room for {Store.PublicAquarium.SizeName(Store.PublicAquarium.SizeClass(species)).ToLower()} fish";
            }
            if (IsHolding)
            {
                if (!species.eastWingOnly) return "seller's finds only";
                return HasRoomFor(species) ? null : "full";
            }
            if (species.eastWingOnly) return "aquarium only";
            if (fish.IsFullGrown && species.CanLiveInEastWing) return "full grown: aquarium only";
            if (fish.MinTankSize > SizeIndex) return "too small";
            return HasRoomFor(species) ? null : "full";
        }

        /// <summary>For the move buttons: how many of the fish counted against the same limit as this one are here, and the limit.</summary>
        public void CountFor(Genetics.Species species, out int have, out int limit)
        {
            if (IsExhibit)
            {
                var size = Store.PublicAquarium.SizeClass(species);
                have = Store.PublicAquarium.CountOfSize(this, size);
                limit = Store.PublicAquarium.ExhibitLimit(this, size);
            }
            else if (IsHolding)
            {
                have = residents.Count;
                limit = Capacity;
            }
            else
            {
                var group = species != null ? species.sizeGroup : Genetics.SizeGroup.Tiny;
                have = GroupCount(group);
                limit = GroupCapacity(group);
            }
        }

        /// <summary>1 in clean water, up to GameConfig.dirtyWaterInfectionMultiplier in filthy water; more again when overcrowded.</summary>
        public float InfectionMultiplier => Mathf.Lerp(GameConfig.Active.dirtyWaterInfectionMultiplier, 1f, waterQuality) * (pests ? 1.3f : 1f)
                                            * (1f + OverLimit * Balance.Data.timeStep.overcrowdedIllnessPerFish);

        void Awake()
        {
            temperature = GameConfig.Active.roomTemperature;
            ph = GameConfig.Active.startingPh;
            ResetCleans();
            Perks.Changed += OnPerksChanged;
            Balance.Changed += OnBalanceChanged;
        }

        void OnDestroy()
        {
            Perks.Changed -= OnPerksChanged;
            Balance.Changed -= OnBalanceChanged;
        }

        /// <summary>The console's wall decoration size applies to a wall aquarium's pieces straight away.</summary>
        void OnBalanceChanged()
        {
            if (IsWallAquarium && decor != null) decor.Refresh();
        }

        /// <summary>A perk can add decoration spots: lay the tank's decorations out again with the new count.</summary>
        void OnPerksChanged() => decor.SetSpotCount(DecorationSlots);

        /// <summary>For Sale tanks: fish arriving without a price get their appraised value as a starting price.</summary>
        public bool PricesNewFish { get; set; }

        public void Add(Fish fish)
        {
            corpses.Remove(fish);
            if (!residents.Contains(fish)) residents.Add(fish);
            if (PricesNewFish && fish.Price <= 0) fish.Price = fish.AppraisedPrice;
        }

        public void Remove(Fish fish)
        {
            residents.Remove(fish);
            corpses.Remove(fish);
        }

        /// <summary>A fish died here: it stays (and slowly harms the others) until removed.</summary>
        public void AddCorpse(Fish fish)
        {
            residents.Remove(fish);
            if (!corpses.Contains(fish)) corpses.Add(fish);
        }

        public void Pollute(float amount)
        {
            bool handled = false;
            NitrogenPollute(amount, ref handled);
            if (!handled) waterQuality = Mathf.Clamp01(waterQuality - amount);
        }

        /// <summary>Water conditioner: resets pH for the water type, kills pests, freshens a little.</summary>
        public void TreatWater()
        {
            ph = IsSaltwater ? 8.1f : 7.0f;
            pests = false;
            float freshened = 0.1f;
            NitrogenTreatWater(ref freshened);
            waterQuality = Mathf.Clamp01(waterQuality + freshened);
            GameLog.Add($"Water treated: pH {ph:0.0}, pests gone.");
            var inner = InnerBounds;
            Fx.Bubbles(new Vector3(inner.center.x, inner.min.y + 0.03f, inner.center.z), 14, SurfaceY, inner.extents.x * 0.6f);
            Progression.Award(XpTrack.Fishkeeping, Balance.Data.progression.xpTreatWater);
            Milestones.Add(MilestoneKind.TreatWater);
        }

        /// <summary>Developer shortcut: makes the water filthy to check how dirty tanks look and how shoppers react.</summary>
        /// <summary>Developer: takes this kind of equipment out.</summary>
        public void DevRemoveEquipment(EquipmentKind kind)
        {
            switch (kind)
            {
                case EquipmentKind.Filter: filter = null; break;
                case EquipmentKind.Heater: heater = null; break;
                default: bubbler = null; break;
            }
            if (visuals != null) BuildEquipment(kind);
            UpdateEquipmentLook();
        }

        /// <summary>Developer: crystal clear water, no algae or pests.</summary>
        public void DevMakeClean()
        {
            waterQuality = 1f;
            algaeStage = stageAtStep = AlgaeStage.Clear;
            pests = false;
        }

        public void DevMakeDirty()
        {
            waterQuality = 0.15f;
            if (!InBloom) algaeStage = AlgaeStage.Overgrown;
            GameLog.Add("(dev) Water made dirty.");
        }

        public void SetSaltwater(bool salt)
        {
            salinity = salt ? 35f : 0f;
            ph = salt ? 8.1f : GameConfig.Active.startingPh;
            // Marine tanks get sand, fresh water tanks gravel.
            if (visuals != null) BuildSubstrate();
            GameLog.Add(salt ? "The tank is now salt water." : "The tank is now fresh water.");
        }

        /// <summary>Sets the heater; the water reaches the new temperature right away if the heater works.</summary>
        public void SetHeater(float celsius)
        {
            heaterSetting = Mathf.Clamp(Mathf.Round(celsius), 18f, 32f);
            if (HeaterWorking) temperature = heaterSetting;
        }

        /// <summary>
        /// The temperature that suits the fish in the tank best: the middle of the range they all
        /// share, or the average of their ideal temperatures when they don't share one.
        /// </summary>
        public float SuggestedTemperature
        {
            get
            {
                if (residents.Count == 0) return 25f;
                float low = float.MinValue, high = float.MaxValue, sumMid = 0f;
                foreach (var fish in residents)
                {
                    var species = fish.Species;
                    low = Mathf.Max(low, species.tempMin);
                    high = Mathf.Min(high, species.tempMax);
                    sumMid += (species.tempMin + species.tempMax) * 0.5f;
                }
                return Mathf.Round(low <= high ? (low + high) * 0.5f : sumMid / residents.Count);
            }
        }

        /// <summary>The temperature range every fish in the tank is happy with, or null if they don't share one.</summary>
        public Vector2? SharedTemperatureRange
        {
            get
            {
                if (residents.Count == 0) return null;
                float low = float.MinValue, high = float.MaxValue;
                foreach (var fish in residents)
                {
                    low = Mathf.Max(low, fish.Species.tempMin);
                    high = Mathf.Min(high, fish.Species.tempMax);
                }
                return low <= high ? new Vector2(low, high) : (Vector2?)null;
            }
        }

        /// <summary>
        /// Water quality the next time step takes: a little on its own, more for every fish and dead
        /// fish (a filter takes most of the waste, more with Fine filtration; Water quality control
        /// shrinks each fish's share), for crowding, and for every fish beyond what a working filter
        /// handles (the soft fish limit).
        /// </summary>
        public float WaterQualityLoss
        {
            get
            {
                var balance = Balance.Data.timeStep;
                float waste = (FilterWorking ? filter.Info.effect * Perks.Less(PerkEffect.FilterWaste) : 1f) * Perks.Less(PerkEffect.CleanerWater);
                return balance.waterQualityLossPerStep * waste
                       + residents.Count * balance.wasteQualityLossPerFish * waste * Perks.Less(PerkEffect.FishWaste)
                       + corpses.Count * balance.corpseQualityLoss
                       + OverLimit * balance.overcrowdedWastePerFish
                       + FishOverFilter * balance.overFilterQualityLossPerFish;
            }
        }

        /// <summary>Fish (as tiny fish, algae eaters left out) beyond what the working filter handles; 0 with no working filter, whose fish already make full waste.</summary>
        public float FishOverFilter => FilterWorking ? Mathf.Max(0f, FishLoad - FilterFishCapacity) : 0f;

        /// <summary>How much the water quality will drop at the next time step (it can't go below 0%).</summary>
        public float WaterQualityChangeNextStep => Mathf.Clamp01(waterQuality - WaterQualityLoss) - waterQuality;

        /// <summary>Called by the shop at every time step (opening and closing).</summary>
        public void OnTimeStep()
        {
            var balance = Balance.Data.timeStep;
            // The redesign's nitrogen cycle (Water/) replaces the plain water quality drop when it's on.
            bool waterHandled = false;
            NitrogenTimeStep(ref waterHandled);
            if (!waterHandled) waterQuality = Mathf.Clamp01(waterQuality - WaterQualityLoss);
            UpdateAlgae();
            float neutral = IsSaltwater ? 8.1f : 7f;
            ph = Mathf.MoveTowards(ph, neutral - 1.2f, balance.phDriftPerStep * (1f - waterQuality) * 2f);
            if (!pests && waterQuality < 0.5f && GameRandom.Chance(balance.pestChance * (1.5f - waterQuality)))
            {
                pests = true;
                GameLog.Add($"Snails and worms have got into a tank. Treat the water to get rid of them.");
            }
            WearEquipment();
            // A heater holds the water near its setting; cheaper ones let it drift a little.
            if (HeaterWorking)
            {
                float drift = heater.Info.effect;
                temperature = Mathf.Round((heaterSetting + GameRandom.Range(-drift, drift)) * 10f) / 10f;
            }
            else temperature = GameConfig.Active.roomTemperature;
            ResetCleans();
            FedSinceTimeStep = false;
            PlantsTimeStep();
            RolesTimeStep();
        }

        // Extension points for the water, tank role, breeding and plant redesign. Each is filled in
        // by its own module's files (Water/, Roles/, Plants/...); with a module's files deleted, its
        // hooks do nothing and the game plays as before.
        partial void NitrogenTimeStep(ref bool handled);
        partial void NitrogenPollute(float amount, ref bool handled);
        partial void NitrogenTreatWater(ref float qualityAdded);
        partial void NitrogenFeeding(bool algaeWafers);
        partial void NitrogenAlgaeLoad(ref float load);
        partial void NitrogenAlgaeCapacity(ref float capacity);
        partial void NitrogenClean(ref float qualityRestored);
        partial void NitrogenDeepClean();
        partial void PlantsTimeStep();
        partial void RolesTimeStep();

        public Vector3 RandomPoint(float margin)
        {
            var b = InnerBounds;
            b.Expand(-margin * 2f);
            return GameRandom.InsideBounds(b);
        }

        /// <summary>Random point in open water, at least <paramref name="clearance"/> away from any decoration.</summary>
        public Vector3 RandomFreePoint(float clearance)
        {
            var point = RandomPoint(clearance);
            for (int attempt = 0; attempt < 12; attempt++)
            {
                if (!OverlapsObstacle(point, clearance)) return point;
                point = RandomPoint(clearance);
            }
            return point;
        }

        static readonly Collider[] overlapBuffer = new Collider[16];

        public static bool OverlapsObstacle(Vector3 point, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(point, radius, overlapBuffer, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (TankObstacle.IsObstacle(overlapBuffer[i])) return true;
            return false;
        }

        public Vector3 Clamp(Vector3 point, float margin) => Clamp(point, margin, margin);

        /// <summary>Keeps a point inside the water, with its own (usually smaller) margin above the sand.</summary>
        public Vector3 Clamp(Vector3 point, float margin, float floorMargin)
        {
            var b = InnerBounds;
            return new Vector3(
                Mathf.Clamp(point.x, b.min.x + margin, b.max.x - margin),
                Mathf.Clamp(point.y, b.min.y + floorMargin, b.max.y - margin),
                Mathf.Clamp(point.z, b.min.z + margin, b.max.z - margin));
        }

        void Update() => ApplyWaterLook();

        public Color WaterColor
        {
            get
            {
                // Algae shows on the glass (TankAlgaeGlass), never as green water.
                return Color.Lerp(MurkyWater, ClearWater, waterQuality);
            }
        }

        void ApplyWaterLook()
        {
            var color = WaterColor;
            if (backWallMaterial != null) backWallMaterial.color = color * 1.3f;
            // A picture shows through the water: clean water barely tints it, dirty water more.
            var tint = Color.Lerp(Color.white, color * 1.6f, Mathf.Lerp(0.6f, 0.15f, waterQuality));
            if (backgroundMaterial != null) backgroundMaterial.color = tint;
            foreach (var side in sideMaterials) side.color = tint;
            // Dirty water shows only inside the glass, through the water volume's murk.
            if (water != null) water.SetLook(color, waterQuality);
            if (algaeGlass != null) algaeGlass.SetCover(GlassCover(algaeStage));
        }

        /// <summary>Puts in new equipment of this model, replacing any old one of the same kind.</summary>
        public void Install(EquipmentKind kind, int tier)
        {
            bool had = GetEquipment(kind) != null;
            var item = new InstalledEquipment { kind = kind, tier = tier };
            switch (kind)
            {
                case EquipmentKind.Filter: filter = item; break;
                case EquipmentKind.Heater:
                    heater = item;
                    SetHeater(had ? heaterSetting : SuggestedTemperature);
                    break;
                default: bubbler = item; break;
            }
            // The new model may look different: swap in its design.
            if (visuals != null) BuildEquipment(kind);
            UpdateEquipmentLook();
        }

        /// <summary>
        /// Pays for a broken piece of equipment to be fixed (the price was set by what went wrong
        /// when it broke). It keeps most of its wear.
        /// </summary>
        public bool Repair(EquipmentKind kind)
        {
            var item = GetEquipment(kind);
            if (item == null || !item.broken) return false;
            int price = item.RepairPrice;
            if (!Economy.TrySpend(price, $"repairing the {item.Name.ToLower()} in {Title}", MoneyKind.Care)) return false;
            string fault = item.fault;
            item.broken = false;
            item.fault = null;
            item.repairCost = 0;
            item.wear *= 1f - Mathf.Clamp01(Balance.Data.supplier.repairWearRemoved + Perks.Value(PerkEffect.BetterRepairs));
            if (kind == EquipmentKind.Heater) temperature = heaterSetting;
            UpdateEquipmentLook();
            Progression.Award(XpTrack.Fishkeeping, Balance.Data.progression.xpRepairEquipment);
            GameLog.Add($"Repaired the {item.Name.ToLower()} in {Title} for {Economy.Format(price)}" + (string.IsNullOrEmpty(fault) ? "." : $" ({fault.ToLower()})."));
            Milestones.Add(MilestoneKind.RepairEquipment);
            return true;
        }

        /// <summary>Time step: running equipment wears, and worn equipment may break down.</summary>
        void WearEquipment()
        {
            foreach (var kind in Equipment.Kinds)
            {
                var item = GetEquipment(kind);
                if (item == null || item.broken) continue;
                item.ageSteps++;
                item.wear += 1f;
                if (!GameRandom.Chance(item.BreakChance)) continue;
                item.Break();
                GameLog.Add($"The {item.Name.ToLower()} in {Title} broke down: {item.fault.ToLower()}. Repairing it costs {Economy.Format(item.RepairPrice)}.");
            }
            UpdateEquipmentLook();
        }

        /// <summary>A broken bubbler stops bubbling, and a broken filter stops moving water.</summary>
        void UpdateEquipmentLook()
        {
            if (bubbles != null) bubbles.enabled = BubblerWorking;
            if (flow != null) flow.enabled = FilterWorking;
        }

        /// <summary>Tank height the equipment sizes are for (see <see cref="EquipmentModels"/>).</summary>
        const float StandardTankHeight = 0.9f;

        /// <summary>(Re)builds one kind of equipment's 3D model, for the installed model, or removes it if there is none.</summary>
        void BuildEquipment(EquipmentKind kind)
        {
            int index = (int)kind;
            if (equipmentModels[index] != null) Destroy(equipmentModels[index]);
            equipmentModels[index] = null;
            if (kind == EquipmentKind.Bubbler) bubbles = null;
            if (kind == EquipmentKind.Filter) flow = null;
            var item = GetEquipment(kind);
            if (item == null) return;
            var holder = new GameObject(kind.ToString()).transform;
            holder.SetParent(visuals, false);
            equipmentModels[index] = holder.gameObject;
            switch (kind)
            {
                case EquipmentKind.Filter: BuildFilter(holder, item.tier); break;
                case EquipmentKind.Heater: BuildHeater(holder, item.tier); break;
                default: BuildBubbler(holder, item.tier); break;
            }
        }

        /// <summary>
        /// One equipment design, turned, sized for this tank and lined up with an anchor (see
        /// <see cref="EquipmentModels.Place"/>). Null if the model is missing.
        /// </summary>
        GameObject PlaceModel(string design, Transform holder, Quaternion rotation, Vector3 anchor, Vector3 align, out Bounds bounds, bool colliders = true)
        {
            bounds = default;
            var piece = EquipmentModels.Spawn(design, holder, colliders);
            if (piece == null) return null;
            float size = EquipmentModels.Size(design) * innerSize.y / StandardTankHeight;
            bounds = EquipmentModels.Place(piece, holder, rotation, size, anchor, align);
            if (colliders) piece.AddComponent<TankObstacle>();
            return piece;
        }

        /// <summary>Yaw that turns an equipment model's front towards the glass the camera looks through.</summary>
        static readonly Quaternion FaceFront = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>Turns a filter model so the box on its outside faces out through the right-hand glass.</summary>
        static readonly Quaternion FilterFacing = Quaternion.Euler(0f, 270f, 0f);

        /// <summary>
        /// The filter hangs on the right-hand glass towards the back, the way a hang-on-back filter
        /// does: the intake tube reaches down inside the tank, the box with the media sits outside.
        /// Water is drawn in at the tube's mouth and pours back in over the rim
        /// (<see cref="TankFilterFlow"/>). The model's pivot is where it hangs, on the glass's top edge.
        /// </summary>
        void BuildFilter(Transform holder, int tier)
        {
            var b = innerSize;
            string design = EquipmentModels.Design(EquipmentKind.Filter, tier);
            var piece = EquipmentModels.Spawn(design, holder, true);
            if (piece == null)
            {
                var dark = new Color(0.15f, 0.16f, 0.18f);
                MaterialFactory.Decor(PrimitiveType.Cube, "Filter", holder, new Vector3(b.x * 0.5f + 0.08f, b.y - 0.1f, b.z * 0.22f), new Vector3(0.16f, 0.2f, 0.12f), dark);
                MaterialFactory.Decor(PrimitiveType.Cylinder, "FilterIntake", holder, new Vector3(b.x * 0.5f - 0.05f, b.y * 0.55f, b.z * 0.22f), new Vector3(0.025f, b.y * 0.35f, 0.025f), dark);
                return;
            }
            var t = piece.transform;
            t.localRotation = FilterFacing;
            var size = EquipmentModels.LocalBounds(piece, holder).size;
            float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (longest > 1e-5f) t.localScale *= EquipmentModels.Size(design) * b.y / StandardTankHeight / longest;
            t.localPosition = new Vector3(b.x * 0.5f, b.y, b.z * 0.22f);
            piece.AddComponent<TankObstacle>();

            // Pour from the box's lip, just inside the glass and above the rim, down into the water.
            var lip = new Vector3(b.x * 0.5f - 0.05f, b.y + 0.03f, b.z * 0.22f);
            flow = holder.gameObject.AddComponent<TankFilterFlow>();
            flow.Initialize(lip, EquipmentModels.LowestPart(piece, holder), b.y * 0.94f);
        }

        /// <summary>
        /// The heater stands upright against the back glass on the left. The smart controller's box
        /// hangs on the outside of the left glass, its cable running over the rim to the heater.
        /// </summary>
        void BuildHeater(Transform holder, int tier)
        {
            var b = innerSize;
            // The heater designs lie along their x axis with their suction cups underneath: stand
            // them up (x to up) with the cups against the back glass.
            var upright = Quaternion.LookRotation(Vector3.Cross(Vector3.up, Vector3.back), Vector3.back);
            var anchor = new Vector3(-b.x * 0.43f, b.y * 0.5f, b.z * 0.5f - 0.005f);
            var heaterModel = PlaceModel(EquipmentModels.Design(EquipmentKind.Heater, tier), holder, upright, anchor, new Vector3(0f, 0f, 1f), out var heaterBounds);
            if (heaterModel == null)
            {
                MaterialFactory.Decor(PrimitiveType.Cylinder, "Heater", holder, new Vector3(-b.x * 0.43f, b.y * 0.5f, b.z * 0.42f), new Vector3(0.03f, b.y * 0.3f, 0.03f), new Color(0.75f, 0.3f, 0.2f));
                heaterBounds = new Bounds(new Vector3(-b.x * 0.43f, b.y * 0.5f, b.z * 0.42f), new Vector3(0.03f, b.y * 0.6f, 0.03f));
            }
            if (!EquipmentModels.HasController(EquipmentKind.Heater, tier)) return;

            // Outside the left glass (the frame is 2 cm thick), towards the front so it can be seen.
            var boxAnchor = new Vector3(-b.x * 0.5f - 0.012f, b.y * 0.62f, -b.z * 0.2f);
            if (PlaceModel(EquipmentModels.HeaterController, holder, FaceFront, boxAnchor, new Vector3(1f, 0f, 0f), out var box, false) == null) return;
            float over = b.y + 0.03f;
            var cable = new Color(0.08f, 0.08f, 0.09f);
            var start = new Vector3(box.center.x, box.max.y - 0.01f, box.center.z);
            var rimOutside = new Vector3(box.center.x, over, box.center.z);
            var rimInside = new Vector3(heaterBounds.center.x, over, heaterBounds.center.z);
            var end = new Vector3(heaterBounds.center.x, heaterBounds.max.y - 0.01f, heaterBounds.center.z);
            Cable(holder, start, rimOutside, cable);
            Cable(holder, rimOutside, rimInside, cable);
            Cable(holder, rimInside, end, cable);
        }

        /// <summary>A straight piece of thin cable between two points.</summary>
        static void Cable(Transform parent, Vector3 from, Vector3 to, Color color)
        {
            var length = Vector3.Distance(from, to);
            if (length < 1e-4f) return;
            var piece = MaterialFactory.Decor(PrimitiveType.Cylinder, "Cable", parent, (from + to) * 0.5f, new Vector3(0.007f, length * 0.5f + 0.0035f, 0.007f), color);
            piece.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
        }

        /// <summary>Bubbles from each bubbler model, by tier: better ones bubble more.</summary>
        static readonly int[] BubblesForTier = { 8, 14, 20, 26, 40, 56 };
        /// <summary>Outlets along the long air stone, by tier (the better pump pushes air out of more of it).</summary>
        static readonly int[] OutletsAlongForTier = { 1, 5, 7, 1, 1, 1 };

        /// <summary>
        /// The bubbler on the sand towards the back on the left. Bubbles rise from its outlets: the
        /// top of the air stone, all along the long stone, or every point of the oxygen reactor.
        /// </summary>
        void BuildBubbler(Transform holder, int tier)
        {
            var b = innerSize;
            var anchor = new Vector3(-b.x * 0.2f, 0f, b.z * 0.38f);
            var outlets = new List<Vector3>();
            int t = Mathf.Clamp(tier, 0, BubblesForTier.Length - 1);
            string design = EquipmentModels.Design(EquipmentKind.Bubbler, tier);
            var piece = PlaceModel(design, holder, FaceFront, anchor, new Vector3(0f, -1f, 0f), out var bounds);
            if (piece != null)
            {
                outlets = EquipmentModels.BubbleOutlets(piece, holder, design, OutletsAlongForTier[t]);
                if (outlets.Count == 0) outlets.Add(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            }
            else
            {
                MaterialFactory.Decor(PrimitiveType.Cylinder, "Bubbler", holder, new Vector3(anchor.x, 0.01f, anchor.z), new Vector3(0.1f, 0.01f, 0.1f), new Color(0.3f, 0.32f, 0.35f));
                outlets.Add(new Vector3(anchor.x, 0.02f, anchor.z));
            }
            bubbles = holder.gameObject.AddComponent<TankBubbles>();
            bubbles.Initialize(outlets, BubblesForTier[t], b.y);
        }

        /// <summary>Builds a new tank of the given size with these decorations (ids from the balance file).</summary>
        public void Build(int size, IEnumerable<string> decorations)
        {
            sizeIndex = size;
            innerSize = SizeInfo.Size;
            if (decor == null) decor = gameObject.AddComponent<TankDecor>();
            if (GetComponent<Health.TankMateBehaviour>() == null) gameObject.AddComponent<Health.TankMateBehaviour>();
            BuildVisuals();
            if (decorations != null)
                foreach (var id in decorations) decor.Add(id);
        }

        /// <summary>
        /// Swaps the tank for a bigger (or smaller) size in place: same fish, eggs, water, equipment
        /// and decorations, just more room.
        /// </summary>
        public void Resize(int size)
        {
            sizeIndex = size;
            innerSize = SizeInfo.Size;
            BuildVisuals();
            foreach (var fish in residents) fish.transform.position = Clamp(fish.transform.position, 0.05f);
            foreach (var fish in corpses) fish.transform.position = Clamp(fish.transform.position, 0.05f);
        }

        /// <summary>
        /// The picture on the back glass: a quad just in front of the back wall, the texture cropped
        /// (not stretched) to the tank's shape: centred at first, then wherever the player slid and
        /// zoomed it (see <see cref="SetBackgroundCrop"/>).
        /// </summary>
        void BuildBackground()
        {
            if (visuals == null) return;
            var old = visuals.Find("Background");
            if (old != null) Destroy(old.gameObject);
            backgroundMaterial = null;
            var texture = TankBackgrounds.Texture(backgroundId);
            if (texture == null) return;
            var b = innerSize;
            var quad = MaterialFactory.Decor(PrimitiveType.Quad, "Background", visuals, new Vector3(0f, b.y * 0.5f, b.z * 0.5f - 0.002f), new Vector3(b.x, b.y, 1f), Color.white);
            var material = quad.GetComponent<Renderer>().material;
            material.mainTexture = texture;
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0f);
            backgroundMaterial = material;
            ApplyBackgroundCrop();
            ApplyWaterLook();
        }

        /// <summary>
        /// The picture on the side glasses of a wall aquarium, whose sides run deep into the wall
        /// and are seen from the room. One quad just inside each side glass, facing in, the picture
        /// cropped (not stretched) to the side's shape and centred, reading left to right from inside.
        /// </summary>
        void BuildSideBackgrounds()
        {
            if (visuals == null) return;
            sideMaterials.Clear();
            for (int i = visuals.childCount - 1; i >= 0; i--)
                if (visuals.GetChild(i).name == "SideBackground") Destroy(visuals.GetChild(i).gameObject);
            var texture = IsWallAquarium ? TankBackgrounds.Texture(sideBackgroundId) : null;
            if (texture == null) return;
            var b = innerSize;
            float sideAspect = b.z / Mathf.Max(0.01f, b.y), textureAspect = texture.width / (float)Mathf.Max(1, texture.height);
            var scale = sideAspect > textureAspect ? new Vector2(1f, textureAspect / sideAspect) : new Vector2(sideAspect / textureAspect, 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                var quad = MaterialFactory.Decor(PrimitiveType.Quad, "SideBackground", visuals, new Vector3(s * (b.x * 0.5f - 0.002f), b.y * 0.5f, 0f), new Vector3(b.z, b.y, 1f), Color.white);
                quad.transform.localRotation = Quaternion.Euler(0f, s * 90f, 0f);
                var material = quad.GetComponent<Renderer>().material;
                material.mainTexture = texture;
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0f);
                material.mainTextureScale = scale;
                material.mainTextureOffset = (Vector2.one - scale) * 0.5f;
                sideMaterials.Add(material);
            }
            ApplyWaterLook();
        }

        /// <summary>Simple tank made of primitives. Replace with a Meshy or hand-made tank model later.</summary>
        void BuildVisuals()
        {
            if (visuals != null) Destroy(visuals.gameObject);
            var b = innerSize;
            var root = new GameObject("Visuals").transform;
            root.SetParent(transform, false);
            visuals = root;

            // The tank sits on its stand on a dark base rim; the substrate fills the bottom of the glass.
            var frame = new Color(0.1f, 0.1f, 0.12f);
            MaterialFactory.Decor(PrimitiveType.Cube, "Base", root, new Vector3(0f, -BaseDepth + 0.01f, 0f), new Vector3(b.x + 0.05f, 0.02f, b.z + 0.05f), frame);
            var wall = MaterialFactory.Decor(PrimitiveType.Cube, "BackWall", root, new Vector3(0f, b.y * 0.5f, b.z * 0.5f + 0.01f), new Vector3(b.x + 0.04f, b.y, 0.02f), ClearWater);
            backWallMaterial = wall.GetComponent<Renderer>().sharedMaterial;
            BuildBackground();
            BuildSideBackgrounds();

            // Glass frame: the 12 edges of the box, the bottom ones down at the base below the substrate.
            const float t = 0.02f;
            float bottom = -BaseDepth + 0.02f + t * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                MaterialFactory.Decor(PrimitiveType.Cube, "FrameV", root, new Vector3(sx * b.x * 0.5f, (b.y + bottom) * 0.5f, sz * b.z * 0.5f), new Vector3(t, b.y - bottom, t), frame);
            for (int sy = 0; sy <= 1; sy++)
            for (int s = -1; s <= 1; s += 2)
            {
                float y = sy == 0 ? bottom : b.y;
                MaterialFactory.Decor(PrimitiveType.Cube, "FrameX", root, new Vector3(0f, y, s * b.z * 0.5f), new Vector3(b.x, t, t), frame);
                MaterialFactory.Decor(PrimitiveType.Cube, "FrameZ", root, new Vector3(s * b.x * 0.5f, y, 0f), new Vector3(t, t, b.z), frame);
            }

            foreach (var kind in Equipment.Kinds) BuildEquipment(kind);
            UpdateEquipmentLook();
            decor.WallAquarium = IsWallAquarium;
            decor.Rebuild(root, b, DecorationSlots);
            BuildSubstrate();
            water = TankWater.Build(root, b);
            algaeGlass = TankAlgaeGlass.Build(root, b, BaseDepth, IsWallAquarium, GlassCover(algaeStage));
            // New colliders must be in the physics scene before fish pick spawn points.
            Physics.SyncTransforms();
        }

        /// <summary>How far the tank's base (rim and substrate) reaches below the water's floor.</summary>
        public const float BaseDepth = 0.07f;

        GameObject substrate;

        /// <summary>Sand for salt water, gravel for fresh water. Pure looks: fish swim over it.</summary>
        void BuildSubstrate()
        {
            if (substrate != null) Destroy(substrate);
            substrate = TankSubstrate.Build(visuals, innerSize, IsSaltwater ? TankSubstrate.Kind.Sand : TankSubstrate.Kind.Gravel, BaseDepth - 0.02f);
        }
    }
}
