using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Echte Bienenarten je Biom: Unterkunft (Klon von piece_beehive mit eigenem Modell),
    /// Honigsorte und Koenigin. Koenigin bei Haldor nach dem Boss des Bioms (oder aus wilden Nestern, siehe WildNests.cs).
    /// Pollen siehe Pollen.cs. Ableger siehe Splits.cs. Bestaeubung siehe Pollination.cs.</summary>
    internal static class Bees
    {
        internal enum Kind { HoneyBee, Bumblebee, WildBee }

        internal class BeeSpec
        {
            public string Id;            // Log, Moss, ...
            public string HiveDe, HiveEn, HiveDescDe, HiveDescEn;
            public string BeeDe, BeeEn, BiomeDe, BiomeEn;
            public string HoneyId, HoneyDe, HoneyEn, QueenId, QueenDe, QueenEn;
            public Heightmap.Biome Biome;
            public Kind Kind;
            public Color HoneyTint, QueenTint, BeeTint;
            public string BossKey;
            public int Price, Food, Stamina;
            public RequirementConfig[] Cost;
        }

        private static RequirementConfig R(string item, int amount) => new RequirementConfig(item, amount);

        internal static readonly BeeSpec[] All = {
            new BeeSpec { Id="Log", HiveDe="Klotzbeute", HiveEn="Log hive", BeeDe="Dunkle Waldbiene", BeeEn="Dark forest bee",
                HiveDescDe="Ausgehöhlter Kiefernstamm wie bei den Zeidlern. Die Dunkle Waldbiene macht Tannenhonig.",
                HiveDescEn="A hollowed pine log, like the old forest beekeepers used. Dark forest bees make fir honey.",
                BiomeDe="Schwarzwald", BiomeEn="Black Forest", Biome=Heightmap.Biome.BlackForest, Kind=Kind.HoneyBee,
                HoneyId="HH_HoneyFir", HoneyDe="Tannenhonig", HoneyEn="Fir honey", HoneyTint=new Color(0.45f,0.4f,0.25f),
                QueenId="HH_QueenForestBee", QueenDe="Waldbienen-Königin", QueenEn="Forest bee queen", QueenTint=new Color(0.4f,0.3f,0.25f),
                BeeTint=new Color(0.55f,0.45f,0.35f), BossKey="defeated_gdking", Price=150, Food=10, Stamina=40,
                Cost=new[]{ R("RoundLog",6), R("Resin",4), R("Stone",3), R("HH_QueenForestBee",1) } },
            new BeeSpec { Id="Moss", HiveDe="Moosnest", HiveEn="Moss nest", BeeDe="Mooshummel", BeeEn="Moss carder bee",
                HiveDescDe="Rindenkasten unter einem Moospolster. Mooshummeln machen Moorhonig und bestäuben stark.",
                HiveDescEn="A bark box under a cushion of moss. Moss carder bees make bog honey and pollinate strongly.",
                BiomeDe="Sumpf", BiomeEn="Swamp", Biome=Heightmap.Biome.Swamp, Kind=Kind.Bumblebee,
                HoneyId="HH_HoneyBog", HoneyDe="Moorhonig", HoneyEn="Bog honey", HoneyTint=new Color(0.3f,0.2f,0.12f),
                QueenId="HH_QueenMossCarder", QueenDe="Mooshummel-Königin", QueenEn="Moss carder queen", QueenTint=new Color(0.9f,0.6f,0.3f),
                BeeTint=new Color(0.9f,0.65f,0.35f), BossKey="defeated_bonemass", Price=200, Food=12, Stamina=45,
                Cost=new[]{ R("ElderBark",4), R("Wood",4), R("Root",2), R("HH_QueenMossCarder",1) } },
            new BeeSpec { Id="Stone", HiveDe="Steinhügel", HiveEn="Stone mound", BeeDe="Steinhummel", BeeEn="Stone bumblebee",
                HiveDescDe="Bruchsteinhaufen mit Nisthöhle. Steinhummeln machen Bergblütenhonig und fliegen auch bei Kälte.",
                HiveDescEn="A heap of stones with a nesting hollow. Stone bumblebees make mountain blossom honey and fly in the cold.",
                BiomeDe="Gebirge", BiomeEn="Mountains", Biome=Heightmap.Biome.Mountain, Kind=Kind.Bumblebee,
                HoneyId="HH_HoneyMountain", HoneyDe="Bergblütenhonig", HoneyEn="Mountain blossom honey", HoneyTint=new Color(1f,0.85f,0.45f),
                QueenId="HH_QueenStoneBumble", QueenDe="Steinhummel-Königin", QueenEn="Stone bumblebee queen", QueenTint=new Color(0.35f,0.2f,0.2f),
                BeeTint=new Color(0.3f,0.25f,0.25f), BossKey="defeated_dragon", Price=250, Food=14, Stamina=50,
                Cost=new[]{ R("Stone",15), R("WolfPelt",1), R("HH_QueenStoneBumble",1) } },
            new BeeSpec { Id="Skep", HiveDe="Strohkorb", HiveEn="Straw skep", BeeDe="Heidebiene", BeeEn="Heath bee",
                HiveDescDe="Geflochtener Bienenkorb unter einem Strohdach. Heidebienen machen Heidehonig.",
                HiveDescEn="A woven straw skep under a thatched roof. Heath bees make heather honey.",
                BiomeDe="Ebene", BiomeEn="Plains", Biome=Heightmap.Biome.Plains, Kind=Kind.HoneyBee,
                HoneyId="HH_HoneyHeather", HoneyDe="Heidehonig", HoneyEn="Heather honey", HoneyTint=new Color(0.85f,0.45f,0.25f),
                QueenId="HH_QueenHeathBee", QueenDe="Heidebienen-Königin", QueenEn="Heath bee queen", QueenTint=new Color(0.5f,0.45f,0.4f),
                BeeTint=new Color(0.6f,0.55f,0.45f), BossKey="defeated_goblinking", Price=300, Food=16, Stamina=55,
                Cost=new[]{ R("Barley",10), R("Flax",5), R("FineWood",4), R("HH_QueenHeathBee",1) } },
            new BeeSpec { Id="Wall", HiveDe="Nistwand", HiveEn="Nesting wall", BeeDe="Mauerbiene", BeeEn="Mason bee",
                HiveDescDe="Lehmwand mit Röhren im Steinrahmen. Mauerbienen machen Nebelblütenhonig und viel Pollen.",
                HiveDescEn="A clay wall with tubes in a stone frame. Mason bees make mistbloom honey and lots of pollen.",
                BiomeDe="Nebelland", BiomeEn="Mistlands", Biome=Heightmap.Biome.Mistlands, Kind=Kind.WildBee,
                HoneyId="HH_HoneyMist", HoneyDe="Nebelblütenhonig", HoneyEn="Mistbloom honey", HoneyTint=new Color(0.9f,0.85f,1f),
                QueenId="HH_QueenMasonBee", QueenDe="Mauerbienen-Weibchen", QueenEn="Mason bee female", QueenTint=new Color(0.95f,0.45f,0.25f),
                BeeTint=new Color(0.95f,0.5f,0.3f), BossKey="defeated_queen", Price=400, Food=18, Stamina=60,
                Cost=new[]{ R("Stone",10), R("YggdrasilWood",4), R("Sap",2), R("HH_QueenMasonBee",1) } },
            new BeeSpec { Id="Charred", HiveDe="Brandholz-Stamm", HiveEn="Charred log", BeeDe="Blaue Holzbiene", BeeEn="Violet carpenter bee",
                HiveDescDe="Verkohlter Stamm auf Vulkangestein. Holzbienen machen Weidenröschenhonig und viel Pollen.",
                HiveDescEn="A charred log on volcanic stone. Carpenter bees make fireweed honey and lots of pollen.",
                BiomeDe="Aschland", BiomeEn="Ashlands", Biome=Heightmap.Biome.AshLands, Kind=Kind.WildBee,
                HoneyId="HH_HoneyFireweed", HoneyDe="Weidenröschenhonig", HoneyEn="Fireweed honey", HoneyTint=new Color(1f,0.97f,0.85f),
                QueenId="HH_QueenCarpenterBee", QueenDe="Holzbienen-Weibchen", QueenEn="Carpenter bee female", QueenTint=new Color(0.25f,0.2f,0.45f),
                BeeTint=new Color(0.25f,0.2f,0.5f), BossKey="defeated_fader", Price=450, Food=20, Stamina=65,
                Cost=new[]{ R("Blackwood",6), R("Coal",5), R("Grausten",4), R("HH_QueenCarpenterBee",1) } },
            new BeeSpec { Id="Peat", HiveDe="Torfhügel", HiveEn="Peat mound", BeeDe="Polarhummel", BeeEn="Arctic bumblebee",
                HiveDescDe="Hügel aus Torfsoden mit Fell am Eingang. Polarhummeln machen Polarweidenhonig und arbeiten bei Frost.",
                HiveDescEn="A mound of peat with fur at the entrance. Arctic bumblebees make arctic willow honey and work in frost.",
                BiomeDe="Hoher Norden", BiomeEn="Deep North", Biome=Heightmap.Biome.DeepNorth, Kind=Kind.Bumblebee,
                HoneyId="HH_HoneyArctic", HoneyDe="Polarweidenhonig", HoneyEn="Arctic willow honey", HoneyTint=new Color(1f,0.95f,0.75f),
                QueenId="HH_QueenArcticBumble", QueenDe="Polarhummel-Königin", QueenEn="Arctic bumblebee queen", QueenTint=new Color(1f,0.8f,0.35f),
                BeeTint=new Color(1f,0.85f,0.4f), BossKey="defeated_frozenking_p3", Price=500, Food=22, Stamina=70,
                Cost=new[]{ R("Stone",8), R("Wood",4), R("HH_HerbIcelandMoss",5), R("SealHide",1), R("HH_QueenArcticBumble",1) } },
        };

        private const Heightmap.Biome LandBiomes = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest | Heightmap.Biome.Swamp |
            Heightmap.Biome.Mountain | Heightmap.Biome.Plains | Heightmap.Biome.Mistlands | Heightmap.Biome.AshLands | Heightmap.Biome.DeepNorth;

        internal static ConfigEntry<bool> Enabled, HoneyOnlyInOwnBiome, QueenAtTrader;
        internal static ConfigEntry<int> MaxHoney;
        internal static ConfigEntry<float> SecHoneyBee, SecBumblebee, SecWildBee, PriceMultiplier;

        internal static void BindConfig(ConfigFile cfg)
        {
            const string s = "6 - Bees";
            Enabled = cfg.Bind(s, "Enabled", true, "Bee species with their own hives, honey and queens.");
            HoneyOnlyInOwnBiome = cfg.Bind(s, "HoneyOnlyInOwnBiome", false, "true = a hive only makes honey in the biome of its bee species. false = in every land biome.");
            MaxHoney = cfg.Bind(s, "MaxHoney", 5, "Max honey stored in one of the new hives (the vanilla beehive keeps its 4).");
            SecHoneyBee = cfg.Bind(s, "SecondsPerHoney_HoneyBee", 1200f, "Seconds per honey for honey bees (log hive, straw skep). Vanilla beehive: 1200.");
            SecBumblebee = cfg.Bind(s, "SecondsPerHoney_Bumblebee", 2000f, "Seconds per honey for bumblebees (moss nest, stone mound, peat mound): less honey, more pollination later.");
            SecWildBee = cfg.Bind(s, "SecondsPerHoney_WildBee", 3000f, "Seconds per honey for wild bees (nesting wall, charred log): least honey, most pollen.");
            QueenAtTrader = cfg.Bind(s, "QueenAtTrader", true, "Haldor sells the queen of each species once the boss of its biome is defeated.");
            PriceMultiplier = cfg.Bind(s, "QueenPriceMultiplier", 1f, "Multiplier for the queen prices at Haldor (150 to 500 coins).");
        }

        private static float SecPerUnit(Kind k) => Mathf.Max(10f, k == Kind.HoneyBee ? SecHoneyBee.Value : k == Kind.Bumblebee ? SecBumblebee.Value : SecWildBee.Value);

        /// <summary>Andere Mods (z. B. All in One QoL) setzen beim Start jedes Bienenstocks ein eigenes Tempo fuer alle.
        /// Das gilt dann als Grundwert, der Unterschied zwischen den Bienenarten bleibt erhalten.</summary>
        [HarmonyPatch(typeof(Beehive), "Awake")]
        private static class SpeedPatch
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Beehive __instance)
            {
                var name = Utils.GetPrefabName(__instance.gameObject);
                if (!name.StartsWith("HH_Hive")) return;
                var b = All.FirstOrDefault(x => "HH_Hive" + x.Id == name);
                if (b == null) return;
                __instance.m_secPerUnit = AdjustSpeed(__instance.m_secPerUnit, SecPerUnit(b.Kind));
            }
        }

        private const float VanillaSecPerHoney = 1200f;

        internal static float AdjustSpeed(float current, float own) =>
            Mathf.Abs(current - own) < 0.01f ? own : current * own / VanillaSecPerHoney;

        // ---------------------------------------------------------------- Registrierung
        internal static void RegisterPrefabs()
        {
            foreach (var b in All)
            {
                try
                {
                    AddHoney(b);
                    AddQueen(b);
                    AddHive(b);
                }
                catch (Exception e) { HerbsAndHives.Warn("Bienen " + b.Id + ": " + e); }
            }
            if (QueenAtTrader.Value)
            {
                try { AddToTrader(); } catch (Exception e) { HerbsAndHives.Warn("Haldor: " + e.Message); }
            }
        }

        private static void AddHoney(BeeSpec b)
        {
            var go = PrefabManager.Instance.CreateClonedPrefab(b.HoneyId, "Honey");
            var s = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            var k = b.HoneyId.ToLowerInvariant();
            s.m_name = "$" + k; s.m_description = "$" + k + "_desc";
            s.m_food = b.Food; s.m_foodStamina = b.Stamina; // Vanilla-Honig 8 / 35, steigt leicht mit dem Biom
            Visuals.Tint(go, b.HoneyTint);
            Visuals.SetIcon(s, b.HoneyTint, b.HoneyId);
            ItemManager.Instance.AddItem(new CustomItem(go, true));
        }

        private static void AddQueen(BeeSpec b)
        {
            var go = PrefabManager.Instance.CreateClonedPrefab(b.QueenId, "QueenBee");
            var s = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            var k = b.QueenId.ToLowerInvariant();
            s.m_name = "$" + k; s.m_description = "$" + k + "_desc";
            Visuals.Tint(go, b.QueenTint);
            Visuals.SetIcon(s, b.QueenTint, b.QueenId);
            ItemManager.Instance.AddItem(new CustomItem(go, true));
        }

        private static void AddHive(BeeSpec b)
        {
            var id = "HH_Hive" + b.Id;
            var go = PrefabManager.Instance.CreateClonedPrefab(id, "piece_beehive");
            var hive = go.GetComponent<Beehive>();
            var piece = go.GetComponent<Piece>();
            var token = "$hh_hive_" + b.Id.ToLowerInvariant();

            var model = Models.ReplaceModel(go, "hives." + id);
            var bounds = model.GetComponent<MeshFilter>().sharedMesh.bounds;

            // Flugloch vorne (-Z), Abdeckungs-Pruefung in der Mitte
            float h = bounds.size.y;
            var entrance = new Vector3(0f, h * 0.4f, bounds.min.z - 0.1f);
            hive.m_spawnPoint = Point(go, "HH_SpawnPoint", entrance);
            if (hive.m_beeEffect != null)
            {
                hive.m_beeEffect.transform.position = go.transform.TransformPoint(entrance);
                foreach (var ps in hive.m_beeEffect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    var c = main.startColor.color;
                    main.startColor = new Color(c.r * b.BeeTint.r, c.g * b.BeeTint.g, c.b * b.BeeTint.b, c.a);
                }
            }
            hive.m_coverPoint = Point(go, "HH_CoverPoint", new Vector3(0f, h * 0.5f, 0f));
            hive.m_hoverOffset = h * 0.5f;

            hive.m_name = token;
            hive.m_honeyItem = PrefabManager.Instance.GetPrefab(b.HoneyId).GetComponent<ItemDrop>();
            hive.m_maxHoney = Mathf.Max(1, MaxHoney.Value);
            hive.m_secPerUnit = SecPerUnit(b.Kind);
            hive.m_biome = HoneyOnlyInOwnBiome.Value ? b.Biome : LandBiomes;

            piece.m_name = token;
            piece.m_description = token + "_desc";
            var icon = Models.LoadSprite("icons." + id + ".png");
            if (icon != null) piece.m_icon = icon;

            PieceManager.Instance.AddPiece(new CustomPiece(go, true, new PieceConfig {
                PieceTable = "_HammerPieceTable", Category = "Crafting", CraftingStation = "piece_workbench",
                // Ohne Kraeuter-Teil gibt es kein Islaendisch Moos. Erst hier pruefen: im statischen All ist die Config noch nicht geladen
                Requirements = b.Cost.Where(c => Herbs.Enabled.Value || !c.Item.StartsWith(Herbs.HerbPrefix)).ToArray()
            }));
        }

        /// <summary>Eigener Punkt statt des Vanilla-Punkts: der kann verschachtelt oder mehrfach benutzt sein.</summary>
        private static Transform Point(GameObject go, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(go.transform, false);
            t.localPosition = pos;
            return t;
        }

        private static void AddToTrader()
        {
            var haldor = PrefabManager.Instance.GetPrefab("Haldor");
            var trader = haldor != null ? haldor.GetComponent<Trader>() : null;
            if (trader == null) { HerbsAndHives.Warn("Haldor nicht gefunden, Königinnen nicht im Handel"); return; }
            foreach (var b in All)
            {
                if (trader.m_items.Any(t => t.m_prefab != null && t.m_prefab.name == b.QueenId)) continue;
                trader.m_items.Add(new Trader.TradeItem {
                    m_prefab = PrefabManager.Instance.GetPrefab(b.QueenId).GetComponent<ItemDrop>(),
                    m_stack = 1,
                    m_price = Mathf.Max(1, Mathf.RoundToInt(b.Price * PriceMultiplier.Value)),
                    m_requiredGlobalKey = b.BossKey
                });
            }
        }

        // ---------------------------------------------------------------- Texte
        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            foreach (var b in All)
            {
                var hk = "hh_hive_" + b.Id.ToLowerInvariant();
                de[hk] = b.HiveDe; en[hk] = b.HiveEn;
                de[hk + "_desc"] = b.HiveDescDe + " Braucht eine " + b.QueenDe + ". Gibt in jedem Land-Biom Honig (einstellbar), nicht unter einem Dach.";
                en[hk + "_desc"] = b.HiveDescEn + " Needs a " + b.QueenEn + ". Makes honey in every land biome (configurable), not under a roof.";

                var nk = b.HoneyId.ToLowerInvariant();
                de[nk] = b.HoneyDe; en[nk] = b.HoneyEn;
                de[nk + "_desc"] = "Honig der " + b.BeeDe + " aus dem Biom " + b.BiomeDe + ". Roh essbar. Oder im Inventar auf ein Essen ziehen, um es zu glasieren: " + SpiceEffects.ForGlaze(Array.IndexOf(All, b) + 1).De + ".";
                en[nk + "_desc"] = "Honey of the " + b.BeeEn + " from the " + b.BiomeEn + ". Can be eaten raw. Or drag it onto food in the inventory to glaze it: " + SpiceEffects.ForGlaze(Array.IndexOf(All, b) + 1).En + ".";

                var qk = b.QueenId.ToLowerInvariant();
                de[qk] = b.QueenDe; en[qk] = b.QueenEn;
                de[qk + "_desc"] = "Damit baut man die Unterkunft " + b.HiveDe + " (Hammer, an der Werkbank). Aus wilden Nestern an verlassenen Bauten im Biom " + b.BiomeDe + ", bei Haldor, sobald der Boss dort besiegt ist, oder als Ableger aus einer eigenen Unterkunft.";
                en[qk + "_desc"] = "Used to build the " + b.HiveEn + " (hammer, near a workbench). From wild nests at abandoned buildings in the " + b.BiomeEn + ", sold by Haldor once the boss there is defeated, or raised by splitting your own hive.";
            }
        }
    }
}
