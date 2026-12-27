using System;
using System.Collections.Generic;
using FishBreeder.Genetics;
using UnityEngine;

namespace FishBreeder
{
    /// <summary>
    /// Maps species (and optionally fin/tail combinations within a species) to imported Meshy
    /// models, with a default model for anything else. Create one via Assets > Create > Fish Breeder >
    /// Fish Model Library, or let GameBootstrap use <see cref="LoadBuiltIn"/> (the models in Resources/Fish).
    /// </summary>
    [CreateAssetMenu(menuName = "Fish Breeder/Fish Model Library", fileName = "FishModelLibrary")]
    public class FishModelLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string displayName = "Fish";
            [Tooltip("Species id this model is for (see Species). Empty matches any species.")]
            public string species;
            [Tooltip("Optional: another look for the same species, used only when asked for by name (e.g. the Meshy comet kept for comparison).")]
            public string variant;
            [Tooltip("Optional: only use this model for fish with these fins and tail.")]
            public bool matchFinsAndTail;
            public FinShape finShape;
            public TailShape tailShape;
            [Tooltip("The Meshy model. Any orientation with Y up works; the head end is detected automatically.")]
            public GameObject model;
            public Texture2D albedo;
            public Texture2D normalMap;
            [Tooltip("Optional greyscale smoothness map (white = glossy), multiplied by Smoothness.")]
            public Texture2D smoothnessMap;
            [Range(0f, 1f)] public float smoothness = 0.6f;
            [Tooltip("How much the genetic body colour tints the texture. 0 keeps the texture as is.")]
            [Range(0f, 1f)] public float geneTintStrength;

            [Header("Swimming")]
            [Tooltip("Multiplier on the body wave. 1 = a typical carangiform fish (tail tip sweeps 10% of body length).")]
            public float strokeStrength = 1f;
            [Tooltip("Body waves per body length. About 1 for goldfish and most fish, 2+ for eels.")]
            public float wavesPerBody = 1f;
            [Tooltip("How closely the body follows the head's path through turns (0 = rigid).")]
            [Range(0f, 1f)] public float pathFollow = 0.85f;
            [Tooltip("Peak roll of the tail during each beat, in degrees.")]
            public float tailTwistDegrees = 8f;
            [Tooltip("Tail beats per second at cruising speed.")]
            public float tailBeatsPerSecond = 2.4f;
            [Tooltip("Only for models without a species: 0 = slender fish that bend along most of their body; 1 = deep-bodied fish whose front half stays stiff. Species set where their body bends with bendStart (console Swimming tab).")]
            [Range(0f, 1f)] public float bodyStiffness = 0.3f;
            [Tooltip("Where this model's body starts to wiggle, as a share of the whole model from the nose; -1 uses the species' bendStart. For a model whose tail fin is much longer than the species' usual one.")]
            public float bendStart = -1f;
            [Tooltip("Least the tail fin keeps rippling when the fish hangs still (0..1 of a full stroke): long flowing tails never quite stop.")]
            [Range(0f, 1f)] public float tailFlowAtRest;

            [Header("Fins")]
            [Tooltip("Draw the fins see-through (FishSwimFin shader, the albedo's alpha), with light shining through them from behind.")]
            public bool translucentFins;
            [Tooltip("How much light from behind shines through the see-through fins.")]
            [Range(0f, 2f)] public float finTransmission = 0.8f;

            [Header("Mouth and fins")]
            [Tooltip("Breathe with the mouth and move the fins on top of the body wave (see FishFinMotion). Only the big medium fish do; small fish stay as they are.")]
            public bool animateMouthAndFins;
            [Tooltip("Height of the mouth slit, in the model's part space (head along +Z, the whole fish 1 long and centred).")]
            public float mouthHeight;
            [Tooltip("How far forward the mouth corners sit, in the same space (the nose is at about 0.5).")]
            public float mouthCorner = 0.46f;
            [Tooltip("How far behind the mouth corners the jaw hinges, in the same space.")]
            public float mouthHinge = 0.05f;
        }

        /// <summary>
        /// How stiff each body is. Deep, short bodies (goldfish, angelfish, discus-shaped fish)
        /// swim mostly with the back third; slim fish (danios, tetras, sharks) bend further forward.
        /// </summary>
        static readonly Dictionary<string, float> Stiffness = new Dictionary<string, float>
        {
            { "CometGoldfish", 0.75f }, { "FancyGoldfish", 0.9f }, { "Angelfish", 0.9f }, { "SilverDollar", 0.9f },
            { "Oscar", 0.8f }, { "GreenTerror", 0.7f }, { "BlueAcara", 0.7f }, { "Betta", 0.35f }, { "Clownfish", 0.55f },
            { "BlackMolly", 0.5f }, { "Platy", 0.5f }, { "GoldenMbuna", 0.45f }, { "Guppy", 0.3f }, { "TigerBarb", 0.45f },
            { "NeonTetra", 0.25f }, { "ZebraDanio", 0.15f }, { "Corydoras", 0.6f }, { "RedTailShark", 0.2f }, { "SiameseAlgaeEater", 0.15f },
            { "BlackSkirtTetra", 0.55f }, { "BleedingHeartTetra", 0.5f }, { "RedeyeTetra", 0.45f }, { "SerpaeTetra", 0.4f }, { "FlameTetra", 0.4f },
            { "LemonTetra", 0.4f }, { "XRayTetra", 0.3f }, { "EmperorTetra", 0.35f }, { "CongoTetra", 0.3f }, { "BucktoothTetra", 0.25f },
            { "CrimsonJewelCichlid", 0.8f }, { "SilverFlamefin", 0.5f },
            { "Pumpkinseed", 0.8f }, { "TexasCichlid", 0.7f }, { "JackDempsey", 0.7f }, { "Frontosa", 0.75f }, { "PeacockBass", 0.55f }, { "ArcticGrayling", 0.35f },
            { "BanggaiCardinal", 0.75f }, { "CoralBeauty", 0.8f }, { "ClownLoach", 0.3f }, { "ClownTrigger", 0.85f }, { "GiantTrevally", 0.6f }, { "WatchmanGoby", 0.35f },
            { "NapoleonWrasse", 0.7f }, { "BlueTang", 0.8f }, { "PicassoTrigger", 0.85f }, { "RoyalGramma", 0.45f }, { "YellowTang", 0.85f }, { "ZebraLoach", 0.25f },
        };

        /// <summary>
        /// The medium fish, which breathe and work their fins: tail beats per second, stroke, path
        /// follow and tail twist, then the mouth (slit height, corner, hinge) measured on each Meshy
        /// model in part space. Faster beats for the 15-40 cm fish than for the metre-long wall fish.
        /// </summary>
        static readonly Dictionary<string, (float beats, float stroke, float follow, float twist, float mouth, float corner, float hinge)> MediumFish =
            new Dictionary<string, (float, float, float, float, float, float, float)>
        {
            { "CrimsonJewelCichlid", (1.2f, 1f, 0.8f, 6f, -0.037f, 0.468f, 0.08f) },
            { "SilverFlamefin", (1.2f, 1f, 0.8f, 6f, -0.088f, 0.464f, 0.055f) },
            { "Pumpkinseed", (2.2f, 0.85f, 0.7f, 8f, 0f, 0.47f, 0.05f) },
            { "ArcticGrayling", (2.6f, 1f, 0.85f, 8f, 0.022f, 0.47f, 0.05f) },
            { "TexasCichlid", (2f, 0.85f, 0.75f, 8f, -0.04f, 0.465f, 0.06f) },
            { "Frontosa", (1.6f, 0.8f, 0.7f, 6f, -0.053f, 0.455f, 0.08f) },
            { "JackDempsey", (2f, 0.85f, 0.75f, 8f, -0.01f, 0.47f, 0.06f) },
            { "PeacockBass", (1.8f, 0.95f, 0.8f, 8f, -0.038f, 0.44f, 0.08f) },
            // Reef collage (2026-11-02): the clown triggerfish rows with its fins and hardly bends; the
            // trevally is a fast, deep-beating hunter; the humphead wrasse cruises slowly.
            { "ClownTrigger", (1.6f, 0.6f, 0.6f, 5f, 0.048f, 0.45f, 0.05f) },
            { "GiantTrevally", (1.4f, 1.1f, 0.85f, 7f, -0.03f, 0.47f, 0.06f) },
            { "NapoleonWrasse", (1f, 0.8f, 0.7f, 6f, 0f, 0.46f, 0.07f) },
        };

        /// <summary>
        /// Swimming of the other fish with their own folders (tail beats, stroke, path follow, twist):
        /// the reef collage's small fish. The banggai cardinal hovers, tangs and triggers row with
        /// their fins and beat slowly; gramma, goby and loaches wriggle quickly.
        /// </summary>
        static readonly Dictionary<string, (float beats, float stroke, float follow, float twist)> OwnSwim =
            new Dictionary<string, (float, float, float, float)>
        {
            { "BanggaiCardinal", (2.5f, 0.6f, 0.7f, 6f) }, { "RoyalGramma", (3.2f, 0.9f, 0.8f, 8f) }, { "WatchmanGoby", (3.5f, 1f, 0.85f, 8f) },
            { "CoralBeauty", (2.8f, 0.7f, 0.7f, 6f) }, { "ZebraLoach", (3.6f, 1.1f, 0.9f, 8f) }, { "ClownLoach", (2.8f, 1f, 0.85f, 8f) },
            { "YellowTang", (2.2f, 0.7f, 0.65f, 6f) }, { "BlueTang", (2.2f, 0.75f, 0.7f, 6f) }, { "PicassoTrigger", (2f, 0.6f, 0.6f, 5f) },
        };

        /// <summary>Fish with their own atlases (folder, texture prefix, fish): the wild tetras in two Meshy sets, and the medium fish one per folder.</summary>
        static readonly (string folder, string prefix, string[] fish)[] TetraSets =
        {
            ("Fish/TetraSetA/", "TetraFishA", new[] { "BloodfinTetra", "SerpaeTetra", "XRayTetra", "BlackSkirtTetra", "RedeyeTetra", "LemonTetra", "BleedingHeartTetra", "BuenosAiresTetra" }),
            ("Fish/TetraSetB/", "TetraFishB", new[] { "EmperorTetra", "FlameTetra", "CongoTetra", "PenguinTetra", "GlowlightTetra", "BucktoothTetra", "RubyTetra", "SilvertipTetra", "RummyNoseTetra" }),
            ("Fish/CrimsonJewelCichlid/", "CrimsonJewelCichlid", new[] { "CrimsonJewelCichlid" }),
            ("Fish/SilverFlamefin/", "SilverFlamefin", new[] { "SilverFlamefin" }),
            ("Fish/Pumpkinseed/", "Pumpkinseed", new[] { "Pumpkinseed" }),
            ("Fish/ArcticGrayling/", "ArcticGrayling", new[] { "ArcticGrayling" }),
            ("Fish/TexasCichlid/", "TexasCichlid", new[] { "TexasCichlid" }),
            ("Fish/Frontosa/", "Frontosa", new[] { "Frontosa" }),
            ("Fish/JackDempsey/", "JackDempsey", new[] { "JackDempsey" }),
            ("Fish/PeacockBass/", "PeacockBass", new[] { "PeacockBass" }),
            ("Fish/BanggaiCardinal/", "BanggaiCardinal", new[] { "BanggaiCardinal" }),
            ("Fish/CoralBeauty/", "CoralBeauty", new[] { "CoralBeauty" }),
            ("Fish/ClownLoach/", "ClownLoach", new[] { "ClownLoach" }),
            ("Fish/ClownTrigger/", "ClownTrigger", new[] { "ClownTrigger" }),
            ("Fish/GiantTrevally/", "GiantTrevally", new[] { "GiantTrevally" }),
            ("Fish/WatchmanGoby/", "WatchmanGoby", new[] { "WatchmanGoby" }),
            ("Fish/NapoleonWrasse/", "NapoleonWrasse", new[] { "NapoleonWrasse" }),
            ("Fish/BlueTang/", "BlueTang", new[] { "BlueTang" }),
            ("Fish/PicassoTrigger/", "PicassoTrigger", new[] { "PicassoTrigger" }),
            ("Fish/RoyalGramma/", "RoyalGramma", new[] { "RoyalGramma" }),
            ("Fish/YellowTang/", "YellowTang", new[] { "YellowTang" }),
            ("Fish/ZebraLoach/", "ZebraLoach", new[] { "ZebraLoach" }),
        };

        public Entry defaultModel = new Entry();
        public List<Entry> entries = new List<Entry>();

        /// <summary>Which comet goldfish fish wear (dev setting, to compare the hand-made one with the Meshy one).</summary>
        public enum CometLook { HandMade, Meshy, Both }

        const string CometLookKey = "dev.cometLook";
        public const string MeshyVariant = "Meshy";

        public static CometLook CometChoice
        {
            get => (CometLook)Mathf.Clamp(PlayerPrefs.GetInt(CometLookKey, 0), 0, 2);
            set { PlayerPrefs.SetInt(CometLookKey, (int)value); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// The look variant a fish wears: the Meshy comet when the comparison setting asks for it
        /// (every comet, or every other one for "Both", picked by <paramref name="seed"/>), else the main look.
        /// </summary>
        public static string VariantFor(string species, int seed)
        {
            if (species != Species.CometGoldfish.id) return null;
            switch (CometChoice)
            {
                case CometLook.Meshy: return MeshyVariant;
                case CometLook.Both: return (seed & 1) == 1 ? MeshyVariant : null;
                default: return null;
            }
        }

        public Entry Find(string species, FinShape finShape, TailShape tailShape, string variant = null)
        {
            if (!string.IsNullOrEmpty(variant))
            {
                foreach (var entry in entries)
                    if (entry.model != null && entry.species == species && entry.variant == variant) return entry;
            }
            Entry speciesOnly = null;
            foreach (var entry in entries)
            {
                if (entry.model == null) continue;
                if (!string.IsNullOrEmpty(entry.variant)) continue;
                if (!string.IsNullOrEmpty(entry.species) && entry.species != species) continue;
                if (!entry.matchFinsAndTail)
                {
                    if (speciesOnly == null) speciesOnly = entry;
                    continue;
                }
                if (entry.finShape == finShape && entry.tailShape == tailShape) return entry;
            }
            if (speciesOnly != null) return speciesOnly;
            return defaultModel != null && defaultModel.model != null ? defaultModel : null;
        }

        /// <summary>
        /// Library with every built-in fish: the hand-made Comet Goldfish (also the default, with the
        /// Meshy comet kept as a variant to compare it with) and the Meshy aquarium and freshwater sets
        /// in Resources/Fish, each sharing one texture atlas.
        /// Swimming values are per species: small fish beat their tails faster, angelfish and
        /// bettas glide on big fins, the armoured corydoras bends less.
        /// </summary>
        public static FishModelLibrary LoadBuiltIn()
        {
            var library = CreateInstance<FishModelLibrary>();
            library.name = "Built-in Fish Models";

            // The comet goldfish modelled, painted and animated by hand (Tools/HandMade/comet_goldfish.py):
            // see-through fins, a long tail that flows behind the body's beat, sculling pectorals,
            // a mouth that gulps and gill covers that flare. Its tail fin is about 40% of the whole
            // model, so its body starts to bend further forward (as a share of the model) than the species' value.
            const string hand = "Fish/CometGoldfishHand/";
            var handMade = new Entry
            {
                displayName = "Comet Goldfish",
                species = Species.CometGoldfish.id,
                model = Resources.Load<GameObject>(hand + "CometGoldfishHand"),
                albedo = Resources.Load<Texture2D>(hand + "CometGoldfishHand_Albedo"),
                normalMap = Resources.Load<Texture2D>(hand + "CometGoldfishHand_Normal"),
                smoothnessMap = Resources.Load<Texture2D>(hand + "CometGoldfishHand_Smoothness"),
                smoothness = 0.8f,
                bodyStiffness = Stiffness["CometGoldfish"],
                tailBeatsPerSecond = 2.8f,
                strokeStrength = 1.25f,
                wavesPerBody = 0.9f,
                pathFollow = 0.85f,
                tailTwistDegrees = 7f,
                bendStart = 0.2f,
                tailFlowAtRest = 0.3f,
                animateMouthAndFins = true,
                translucentFins = true,
                finTransmission = 0.9f,
            };

            const string comet = "Fish/CometGoldfish/";
            var meshy = new Entry
            {
                displayName = "Comet Goldfish (Meshy)",
                species = Species.CometGoldfish.id,
                variant = MeshyVariant,
                model = Resources.Load<GameObject>(comet + "CometGoldfish"),
                albedo = Resources.Load<Texture2D>(comet + "CometGoldfish_Albedo"),
                normalMap = Resources.Load<Texture2D>(comet + "CometGoldfish_Normal"),
                bodyStiffness = Stiffness["CometGoldfish"],
            };
            if (handMade.model == null)
            {
                Debug.LogWarning("[FishBreeder] Hand-made Comet Goldfish not found in Resources; using the Meshy one.");
                meshy.variant = null;
                library.defaultModel = meshy;
            }
            else library.defaultModel = handMade;
            if (library.defaultModel.model == null)
                Debug.LogWarning("[FishBreeder] Comet Goldfish model not found in Resources; using placeholder fish.");
            library.entries.Add(library.defaultModel);
            if (library.defaultModel != meshy) library.entries.Add(meshy);

            const string set = "Fish/AquariumSet/";
            var albedo = Resources.Load<Texture2D>(set + "AquariumFish_Albedo");
            var normal = Resources.Load<Texture2D>(set + "AquariumFish_Normal");
            var smoothnessMap = Resources.Load<Texture2D>(set + "AquariumFish_Smoothness");

            AddSetFish(library, set, albedo, normal, smoothnessMap, "FancyGoldfish", 2.2f, 0.9f, 0.8f, 10f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "Angelfish", 1.4f, 0.6f, 0.6f, 6f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "Betta", 1.6f, 0.8f, 0.8f, 12f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "Clownfish", 3.2f, 0.7f, 0.6f, 6f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "Guppy", 3.5f, 1f, 0.85f, 10f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "TigerBarb", 3.6f, 1f, 0.85f, 8f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "NeonTetra", 4f, 1f, 0.9f, 8f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "ZebraDanio", 4.5f, 1.1f, 0.9f, 8f);
            AddSetFish(library, set, albedo, normal, smoothnessMap, "Corydoras", 4f, 1f, 0.5f, 4f);

            // Second Meshy set: livebearers, sharks and cichlids, sharing their own atlas.
            const string freshwater = "Fish/FreshwaterSet/";
            var fwAlbedo = Resources.Load<Texture2D>(freshwater + "FreshwaterFish_Albedo");
            var fwNormal = Resources.Load<Texture2D>(freshwater + "FreshwaterFish_Normal");
            var fwSmoothness = Resources.Load<Texture2D>(freshwater + "FreshwaterFish_Smoothness");
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "BlackMolly", 3f, 0.9f, 0.8f, 10f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "Platy", 3.4f, 1f, 0.85f, 10f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "RedTailShark", 3f, 1f, 0.8f, 8f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "SiameseAlgaeEater", 3.4f, 1f, 0.85f, 8f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "SilverDollar", 2.2f, 0.8f, 0.7f, 6f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "Oscar", 1.8f, 0.8f, 0.7f, 8f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "GreenTerror", 2.2f, 0.9f, 0.75f, 8f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "BlueAcara", 2.4f, 0.9f, 0.75f, 8f);
            AddSetFish(library, freshwater, fwAlbedo, fwNormal, fwSmoothness, "GoldenMbuna", 3f, 1f, 0.8f, 8f);

            // Wild tetras: quick little tail beats like the neon; the big bucktooth and congo a bit slower.
            // The medium fish beat slower and deeper, the metre-long wall-aquarium ones slowest.
            foreach (var tetras in TetraSets)
            {
                var tAlbedo = Resources.Load<Texture2D>(tetras.folder + tetras.prefix + "_Albedo");
                var tNormal = Resources.Load<Texture2D>(tetras.folder + tetras.prefix + "_Normal");
                var tSmoothness = Resources.Load<Texture2D>(tetras.folder + tetras.prefix + "_Smoothness");
                foreach (var id in tetras.fish)
                {
                    if (MediumFish.TryGetValue(id, out var m))
                    {
                        AddSetFish(library, tetras.folder, tAlbedo, tNormal, tSmoothness, id, m.beats, m.stroke, m.follow, m.twist);
                        // Big enough to see them breathe and work their fins. Mouths measured on the Meshy models.
                        var medium = library.entries[library.entries.Count - 1];
                        if (medium.species != id) continue;
                        medium.animateMouthAndFins = true;
                        medium.mouthHeight = m.mouth;
                        medium.mouthCorner = m.corner;
                        medium.mouthHinge = m.hinge;
                        continue;
                    }
                    if (OwnSwim.TryGetValue(id, out var own))
                    {
                        AddSetFish(library, tetras.folder, tAlbedo, tNormal, tSmoothness, id, own.beats, own.stroke, own.follow, own.twist);
                        continue;
                    }
                    bool big = id == "BucktoothTetra" || id == "CongoTetra";
                    AddSetFish(library, tetras.folder, tAlbedo, tNormal, tSmoothness, id, big ? 3.2f : 3.9f, 1f, 0.9f, 8f);
                }
            }
            return library;
        }

        static void AddSetFish(FishModelLibrary library, string folder, Texture2D albedo, Texture2D normal, Texture2D smoothnessMap,
            string id, float beats, float stroke, float follow, float twist)
        {
            var model = Resources.Load<GameObject>(folder + id);
            if (model == null)
            {
                Debug.LogWarning($"[FishBreeder] {id} model not found in Resources/{folder}.");
                return;
            }
            library.entries.Add(new Entry
            {
                displayName = Species.Get(id).displayName,
                species = id,
                model = model,
                albedo = albedo,
                normalMap = normal,
                smoothnessMap = smoothnessMap,
                smoothness = 0.75f,
                tailBeatsPerSecond = beats,
                strokeStrength = stroke,
                pathFollow = follow,
                tailTwistDegrees = twist,
                bodyStiffness = Stiffness.TryGetValue(id, out var stiffness) ? stiffness : 0.3f,
            });
        }
    }
}
