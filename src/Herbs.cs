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
    /// <summary>9 Kraeuter (eins je Biom), wild pflueckbar, an der Gewuerzmuehle beim Kessel zu Gewuerz gemahlen.
    /// Pflanzen mit eigenem Modell, Kraut und Gewuerz mit eigenem Icon; am Boden liegend noch getoente Vanilla-Modelle.</summary>
    internal static class Herbs
    {
        internal const string MillId = "HH_SpiceMill";
        internal const string HerbPrefix = "HH_Herb", SpicePrefix = "HH_Spice";

        internal class HerbSpec
        {
            public string Id, HerbDe, HerbEn, SpiceDe, SpiceEn, EffectDe, EffectEn, BiomeDe, BiomeEn, PlantBase;
            public Heightmap.Biome Biome;
            public Color Tint;
            public float MinAlt = 1f, MaxAlt = 1000f;
            public int SpawnMax = 4;
        }

        internal static readonly HerbSpec[] All = {
            new HerbSpec { Id="WildGarlic", HerbDe="Bärlauch", HerbEn="Wild garlic", SpiceDe="Bärlauchsalz", SpiceEn="Wild garlic salt",
                EffectDe="Gesundheits-Regeneration +25 %", EffectEn="Health regeneration +25%", BiomeDe="Wiese", BiomeEn="Meadows",
                Biome=Heightmap.Biome.Meadows, PlantBase="Pickable_Thistle", Tint=new Color(0.75f,1f,0.75f) },
            new HerbSpec { Id="Juniper", HerbDe="Wacholder", HerbEn="Juniper", SpiceDe="Wacholderpulver", SpiceEn="Ground juniper",
                EffectDe="Ausdauer-Regeneration +25 %", EffectEn="Stamina regeneration +25%", BiomeDe="Schwarzwald", BiomeEn="Black Forest",
                Biome=Heightmap.Biome.BlackForest, PlantBase="BlueberryBush", Tint=new Color(0.55f,0.75f,0.65f), SpawnMax=3 },
            new HerbSpec { Id="BogMyrtle", HerbDe="Gagel", HerbEn="Bog myrtle", SpiceDe="Gagelwürze", SpiceEn="Bog myrtle spice",
                EffectDe="leichter Giftschutz", EffectEn="Light poison resistance", BiomeDe="Sumpf", BiomeEn="Swamp",
                Biome=Heightmap.Biome.Swamp, PlantBase="Pickable_Thistle", Tint=new Color(0.6f,0.7f,0.4f) },
            new HerbSpec { Id="Samphire", HerbDe="Queller", HerbEn="Samphire", SpiceDe="Meersalz", SpiceEn="Sea salt",
                EffectDe="Schwimmen −25 % Ausdauer", EffectEn="Swimming −25% stamina", BiomeDe="Küste", BiomeEn="Coast",
                Biome=Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest | Heightmap.Biome.Plains,
                PlantBase="Pickable_Dandelion", Tint=new Color(0.4f,0.9f,0.45f), MinAlt=0f, MaxAlt=2f, SpawnMax=5 },
            new HerbSpec { Id="Angelica", HerbDe="Engelwurz", HerbEn="Angelica", SpiceDe="Engelwurzpulver", SpiceEn="Ground angelica",
                EffectDe="leichter Frostschutz", EffectEn="Light frost resistance", BiomeDe="Gebirge", BiomeEn="Mountains",
                Biome=Heightmap.Biome.Mountain, PlantBase="Pickable_Thistle", Tint=new Color(0.95f,1f,0.9f) },
            new HerbSpec { Id="Mustard", HerbDe="Senf", HerbEn="Mustard", SpiceDe="Senfmehl", SpiceEn="Mustard powder",
                EffectDe="Nahkampfschaden +5 %", EffectEn="Melee damage +5%", BiomeDe="Ebene", BiomeEn="Plains",
                Biome=Heightmap.Biome.Plains, PlantBase="Pickable_Dandelion", Tint=new Color(1f,1f,0.55f) },
            new HerbSpec { Id="IcelandMoss", HerbDe="Isländisch Moos", HerbEn="Iceland moss", SpiceDe="Moospulver", SpiceEn="Moss powder",
                EffectDe="Eitr-Regeneration +25 %", EffectEn="Eitr regeneration +25%", BiomeDe="Nebelland", BiomeEn="Mistlands",
                Biome=Heightmap.Biome.Mistlands, PlantBase="Pickable_Dandelion", Tint=new Color(0.75f,0.8f,0.6f) },
            new HerbSpec { Id="Fireweed", HerbDe="Weidenröschen", HerbEn="Fireweed", SpiceDe="Feuerkrautwürze", SpiceEn="Fireweed spice",
                EffectDe="leichter Feuerschutz", EffectEn="Light fire resistance", BiomeDe="Aschland", BiomeEn="Ashlands",
                Biome=Heightmap.Biome.AshLands, PlantBase="Pickable_Thistle", Tint=new Color(1f,0.5f,0.8f) },
            new HerbSpec { Id="ScurvyGrass", HerbDe="Löffelkraut", HerbEn="Scurvy grass", SpiceDe="Löffelkrautwürze", SpiceEn="Scurvy grass spice",
                EffectDe="kein „Kalt“ am Tag", EffectEn="No \"Cold\" during the day", BiomeDe="Hoher Norden", BiomeEn="Deep North",
                Biome=Heightmap.Biome.DeepNorth, PlantBase="Pickable_Dandelion", Tint=new Color(0.85f,1f,0.9f) },
        };

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> SpawnMultiplier, MillRange;
        internal static ConfigEntry<int> HerbsPerSpice;

        internal static void BindConfig(ConfigFile cfg)
        {
            Enabled = cfg.Bind("3 - Herbs", "Enabled", true, "Wild herbs, spices and the spice mill.");
            SpawnMultiplier = cfg.Bind("3 - Herbs", "SpawnMultiplier", 1f, "Multiplier for how many wild herbs spawn per zone (only affects newly generated areas).");
            HerbsPerSpice = cfg.Bind("4 - Spices", "HerbsPerSpice", 3, "Herbs needed to grind one spice at the spice mill.");
            MillRange = cfg.Bind("4 - Spices", "MillRange", 6f, "Max distance between spice mill and cauldron.");
        }

        // ---------------------------------------------------------------- Items, Muehle, Rezepte
        internal static void RegisterPrefabs()
        {
            foreach (var h in All)
            {
                try
                {
                    AddItem(HerbPrefix + h.Id, "Dandelion", h.Tint, "hh_herb_" + h.Id.ToLowerInvariant(), 50, 0.1f, "herbs.HH_Plant" + h.Id);
                    AddItem(SpicePrefix + h.Id, "SpiceForests", h.Tint, "hh_spice_" + h.Id.ToLowerInvariant(), 50, 0.2f);
                    ItemManager.Instance.AddRecipe(new CustomRecipe(new RecipeConfig {
                        Name = "Recipe_" + SpicePrefix + h.Id, Item = SpicePrefix + h.Id, Amount = 1,
                        CraftingStation = "piece_cauldron", MinStationLevel = 1,
                        Requirements = new[] { new RequirementConfig(HerbPrefix + h.Id, Math.Max(1, HerbsPerSpice.Value)) }
                    }));
                }
                catch (Exception e) { HerbsAndHives.Warn("Kraut " + h.Id + ": " + e.Message); }
            }
            try { RegisterMill(); } catch (Exception e) { HerbsAndHives.Warn("Gewürzmühle: " + e.Message); }
        }

        private static void AddItem(string id, string basePrefab, Color tint, string token, int stack, float weight, string model = null)
        {
            var go = PrefabManager.Instance.CreateClonedPrefab(id, basePrefab);
            var drop = go.GetComponent<ItemDrop>();
            var s = drop.m_itemData.m_shared;
            s.m_name = "$" + token;
            s.m_description = "$" + token + "_desc";
            s.m_maxStackSize = stack;
            s.m_weight = weight;
            s.m_itemType = ItemDrop.ItemData.ItemType.Material;
            s.m_food = 0; s.m_foodStamina = 0; s.m_foodEitr = 0;
            try
            {
                if (model != null) Models.ReplaceItemModel(go, model, 0.4f);
                else Visuals.Tint(go, tint);
            }
            catch (Exception e) { HerbsAndHives.Warn("Modell " + id + ": " + e.Message); Visuals.Tint(go, tint); }
            Visuals.SetIcon(s, tint, id);
            ItemManager.Instance.AddItem(new CustomItem(go, true));
        }

        private static void RegisterMill()
        {
            var go = PrefabManager.Instance.CreateClonedPrefab(MillId, "cauldron_ext5_mortarandpestle");
            // Keine echte Kessel-Erweiterung: wuerde sonst eine Kessel-Stufe zaehlen und Vanilla-Rezepte zu frueh freischalten
            foreach (var ext in go.GetComponentsInChildren<StationExtension>(true)) UnityEngine.Object.DestroyImmediate(ext);
            var piece = go.GetComponent<Piece>();
            piece.m_name = "$hh_spicemill";
            piece.m_description = "$hh_spicemill_desc";
            try { Models.ReplaceModel(go, "mill." + MillId); }
            catch (Exception e) { HerbsAndHives.Warn("Modell Gewürzmühle: " + e.Message); Visuals.Tint(go, new Color(0.85f, 0.95f, 0.8f)); }
            go.AddComponent<SpiceMill>(); // E: Mahlen, Text beim Anvisieren
            var icon = Models.LoadSprite("icons." + MillId + ".png");
            if (icon != null) piece.m_icon = icon;
            PieceManager.Instance.AddPiece(new CustomPiece(go, true, new PieceConfig {
                PieceTable = "_HammerPieceTable", Category = "Crafting",
                Requirements = new[] { new RequirementConfig("Stone", 10), new RequirementConfig("Wood", 5), new RequirementConfig("Flint", 3) }
            }));
        }

        // ---------------------------------------------------------------- Wilde Kraeuter
        private static readonly HashSet<string> plantsDone = new HashSet<string>();

        /// <summary>Schon im Hauptmenue anlegen: Das Spiel baut seine Objektliste (ZNetScene) vor den Locations auf.
        /// Spaeter angelegte Pflanzen fehlen dort in der ersten Welt (spawn findet sie nicht, wilde Pflanzen gehen beim Laden verloren).
        /// late = zweiter Versuch beim Laden der Welt fuer alles, dessen Vorlage im Menue noch fehlte.</summary>
        internal static void RegisterVegetation(bool late)
        {
            foreach (var h in All)
            {
                if (plantsDone.Contains(h.Id)) continue;
                try
                {
                    var baseName = h.PlantBase;
                    if (PrefabManager.Instance.GetPrefab(baseName) == null)
                    {
                        if (!late) continue;
                        baseName = "Pickable_Dandelion";
                    }
                    var go = PrefabManager.Instance.CreateClonedPrefab("HH_Pickable_" + h.Id, baseName);
                    if (go == null) continue;
                    plantsDone.Add(h.Id);
                    var pick = go.GetComponent<Pickable>();
                    if (pick == null) { HerbsAndHives.Warn("Kraut " + h.Id + ": Vorlage " + baseName + " hat kein Pickable"); continue; }
                    pick.m_itemPrefab = PrefabManager.Instance.GetPrefab(HerbPrefix + h.Id);
                    pick.m_amount = 1;
                    pick.m_overrideName = "$hh_herb_" + h.Id.ToLowerInvariant();
                    pick.m_extraDrops = new DropTable();
                    go.AddComponent<GroundSnap>();
                    // Ganze Pflanze verschwindet beim Pfluecken und waechst nach
                    try
                    {
                        pick.m_hideWhenPicked = Models.ReplaceModel(go, "herbs.HH_Plant" + h.Id);
                        Models.RemoveGlow(go); // die Distel-Vorlage leuchtet blau, auch noch nach dem Pfluecken
                        if (pick.m_respawnTimeMinutes <= 0f) pick.m_respawnTimeMinutes = 240f;
                    }
                    catch (Exception e) { HerbsAndHives.Warn("Modell " + h.Id + ": " + e.Message); Visuals.Tint(go, h.Tint); }
                    float max = Mathf.Max(0f, h.SpawnMax * SpawnMultiplier.Value);
                    bool ok = ZoneManager.Instance.AddCustomVegetation(new CustomVegetation(go, false, new VegetationConfig {
                        Biome = h.Biome, Min = 0, Max = max, GroupSizeMin = 1, GroupSizeMax = 3, GroupRadius = 3f,
                        BlockCheck = true, MinAltitude = h.MinAlt, MaxAltitude = h.MaxAlt, ScaleMin = 0.9f, ScaleMax = 1.1f
                    }));
                    if (!ok) HerbsAndHives.Warn("Wildkraut " + h.Id + ": nicht angenommen");
                    if (late) PrefabManager.Instance.RegisterToZNetScene(go);
                }
                catch (Exception e) { HerbsAndHives.Warn("Wildkraut " + h.Id + ": " + e.Message); }
            }
            if (!late) return;
            int known = All.Count(h => ZNetScene.instance != null && ZNetScene.instance.GetPrefab("HH_Pickable_" + h.Id) != null);
            string msg = "Wildkräuter im Spiel angemeldet: " + known + " von " + All.Length;
            if (known == All.Length) HerbsAndHives.Log(msg); else HerbsAndHives.Warn(msg);
        }

        // ---------------------------------------------------------------- Mahl-Rezepte nur mit Muehle beim Kessel
        private static readonly List<Piece> nearby = new List<Piece>();

        internal static bool MillNear(CraftingStation station)
        {
            if (station == null) return false;
            nearby.Clear();
            Piece.GetAllPiecesInRadius(station.transform.position, MillRange.Value, nearby);
            return nearby.Any(p => p != null && Utils.GetPrefabName(p.gameObject) == MillId);
        }

        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipeList")]
        private static class RecipeListPatch
        {
            private static void Prefix(List<Recipe> recipes)
            {
                if (recipes == null || Player.m_localPlayer == null) return;
                var station = Player.m_localPlayer.GetCurrentCraftingStation();
                if (SpiceMill.IsOpen(station)) // ueber die Muehle geoeffnet: nur Mahl-Rezepte
                {
                    recipes.RemoveAll(r => r == null || r.m_item == null || !r.m_item.gameObject.name.StartsWith(SpicePrefix));
                    return;
                }
                if (station != null && Utils.GetPrefabName(station.gameObject) == "piece_cauldron" && MillNear(station)) return;
                recipes.RemoveAll(r => r != null && r.m_item != null && r.m_item.gameObject.name.StartsWith(SpicePrefix));
            }
        }

        // ---------------------------------------------------------------- Texte
        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            foreach (var h in All)
            {
                var k = h.Id.ToLowerInvariant();
                de["hh_herb_" + k] = h.HerbDe; en["hh_herb_" + k] = h.HerbEn;
                de["hh_herb_" + k + "_desc"] = "Wildes Kraut aus dem Biom " + h.BiomeDe + ". An der Gewürzmühle beim Kessel zu " + h.SpiceDe + " mahlen." + (Farming.Enabled.Value ? " Lässt sich mit dem Kultivator anpflanzen." : "");
                en["hh_herb_" + k + "_desc"] = "Wild herb from the " + h.BiomeEn + ". Grind it into " + h.SpiceEn + " at the spice mill next to a cauldron." + (Farming.Enabled.Value ? " Can be planted with the cultivator." : "");
                de["hh_spice_" + k] = h.SpiceDe; en["hh_spice_" + k] = h.SpiceEn;
                de["hh_spice_" + k + "_desc"] = "Gewürz aus " + h.HerbDe + ". Im Inventar auf Essen ziehen, um es zu würzen: " + h.EffectDe + ". Bis zu 2 Gewürze pro Portion, jede Mischung hat einen eigenen Effekt.";
                en["hh_spice_" + k + "_desc"] = "Spice made from " + h.HerbEn + ". Drag it onto food in the inventory to season it: " + h.EffectEn + ". Up to 2 spices per portion, every blend has its own effect.";
            }
            de["hh_spicemill"] = "Gewürzmühle"; en["hh_spicemill"] = "Spice mill";
            de["hh_spicemill_desc"] = "Neben einen Kessel stellen, dann kann man an der Mühle und am Kessel Kräuter zu Gewürzen mahlen. Erhöht die Kessel-Stufe nicht.";
            en["hh_spicemill_desc"] = "Place next to a cauldron to grind herbs into spices at the mill or the cauldron. Does not raise the cauldron level.";
            de["hh_mill_use"] = "Kräuter mahlen"; en["hh_mill_use"] = "Grind herbs";
            de["hh_mill_nocauldron"] = "Kein Kessel in der Nähe"; en["hh_mill_nocauldron"] = "No cauldron nearby";
            de["hh_mill_noherbs"] = "Du kennst noch keine Kräuter"; en["hh_mill_noherbs"] = "You do not know any herbs yet";
        }
    }
}
