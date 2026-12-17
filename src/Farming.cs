using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Anbau mit dem Kultivator: Das Kraut selbst wird gesetzt (keine Samen), waechst wie Gerste und gibt 2 bis 3 Kraut.
    /// Vorlagen sind Setzling und Ernte-Pflanze der Gerste, damit Platzbedarf, Sense und Landwirtschaft wie gewohnt gehen.</summary>
    internal static class Farming
    {
        private const string SaplingBase = "sapling_barley", CropBase = "Pickable_Barley";
        private const Heightmap.Biome LandBiomes = Heightmap.Biome.Meadows | Heightmap.Biome.BlackForest | Heightmap.Biome.Swamp |
            Heightmap.Biome.Mountain | Heightmap.Biome.Plains | Heightmap.Biome.Mistlands | Heightmap.Biome.AshLands | Heightmap.Biome.DeepNorth;

        internal static ConfigEntry<bool> Enabled, OnlyInOwnBiome;
        internal static ConfigEntry<int> HarvestAmount;
        internal static ConfigEntry<float> ExtraChance, GrowTime;

        internal static void BindConfig(ConfigFile cfg)
        {
            Enabled = cfg.Bind("3 - Herbs", "Cultivation", true, "Herbs can be planted with the cultivator (costs 1 herb, no seeds).");
            OnlyInOwnBiome = cfg.Bind("3 - Herbs", "PlantOnlyInOwnBiome", false, "true = each herb only grows in its own biome, false = in every land biome.");
            HarvestAmount = cfg.Bind("3 - Herbs", "HarvestAmount", 2, "Herbs harvested from one planted herb.");
            ExtraChance = cfg.Bind("3 - Herbs", "HarvestExtraChance", 0.5f, new ConfigDescription("Chance for one additional herb per harvest (0 - 1).", new AcceptableValueRange<float>(0f, 1f)));
            GrowTime = cfg.Bind("3 - Herbs", "GrowTime", 4000f, "Seconds a planted herb needs to grow (up to 25% longer, vanilla barley: 4000 - 5000). Other mods may override this for all plants.");
        }

        internal static void RegisterPrefabs()
        {
            int ok = 0;
            foreach (var h in Herbs.All)
            {
                try { AddSapling(h, AddCrop(h)); ok++; }
                catch (Exception e) { HerbsAndHives.Warn("Anbau " + h.Id + ": " + e.Message); }
            }
            HerbsAndHives.Log("Kräuter für den Kultivator: " + ok + " von " + Herbs.All.Length);
        }

        private static GameObject Clone(string name, string source)
        {
            var go = PrefabManager.Instance.CreateClonedPrefab(name, source);
            if (go == null) throw new Exception("Vorlage " + source + " fehlt");
            return go;
        }

        /// <summary>Reife Pflanze: verschwindet nach der Ernte ganz, wie Gerste.</summary>
        private static GameObject AddCrop(Herbs.HerbSpec h)
        {
            var go = Clone("HH_Crop_" + h.Id, CropBase);
            var pick = go.GetComponent<Pickable>();
            if (pick == null) throw new Exception(CropBase + " hat kein Pickable");
            var herb = PrefabManager.Instance.GetPrefab(Herbs.HerbPrefix + h.Id);
            if (herb == null) throw new Exception("Kraut fehlt");
            var res = "herbs.HH_Plant" + h.Id;
            var mesh = Models.LoadMesh(res + ".hhm");
            var mat = Models.MakeMaterial(res + "_c.jpg", res + "_n.jpg");
            Models.RemoveVisuals(go);
            Stage(go, "HH_Model", mesh, mat, 1f, true);

            pick.m_itemPrefab = herb;
            pick.m_amount = Mathf.Max(1, HarvestAmount.Value);
            pick.m_minAmountScaled = 1;
            pick.m_overrideName = "$hh_herb_" + h.Id.ToLowerInvariant();
            pick.m_hideWhenPicked = null;
            pick.m_respawnTimeMinutes = 0f;
            pick.m_extraDrops = new DropTable { m_dropChance = ExtraChance.Value, m_dropMin = 1, m_dropMax = 1 };
            if (ExtraChance.Value > 0f)
                pick.m_extraDrops.m_drops.Add(new DropTable.DropData { m_item = herb, m_stackMin = 1, m_stackMax = 1, m_weight = 1f, m_dontScale = true });
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
            return go;
        }

        private static void AddSapling(Herbs.HerbSpec h, GameObject crop)
        {
            var k = h.Id.ToLowerInvariant();
            var go = Clone("HH_Sapling_" + h.Id, SaplingBase);
            var plant = go.GetComponent<Plant>();
            var piece = go.GetComponent<Piece>();
            if (plant == null || piece == null) throw new Exception(SaplingBase + " ist kein Setzling");

            var res = "herbs.HH_Plant" + h.Id;
            var mesh = Models.LoadMesh(res + ".hhm");
            var mat = Models.MakeMaterial(res + "_c.jpg", res + "_n.jpg");
            var sick = new Material(mat) { name = mat.name + "_sick", color = new Color(0.6f, 0.45f, 0.25f) };
            // Collider bleiben: das Spiel sucht bei der Platzpruefung den Setzling direkt am Collider
            Models.RemoveVisuals(go);
            SetStage(plant, "m_healthy", Stage(go, "HH_Healthy", mesh, mat, 0.35f, true));
            SetStage(plant, "m_unhealthy", Stage(go, "HH_Unhealthy", mesh, sick, 0.35f, false));
            SetStage(plant, "m_healthyGrown", Stage(go, "HH_HealthyGrown", mesh, mat, 0.65f, false));
            SetStage(plant, "m_unhealthyGrown", Stage(go, "HH_UnhealthyGrown", mesh, sick, 0.65f, false));

            var biome = OnlyInOwnBiome.Value ? h.Biome : LandBiomes;
            plant.m_name = "$hh_herb_" + k;
            plant.m_grownPrefabs = new[] { crop };
            plant.m_growTime = Mathf.Max(10f, GrowTime.Value);
            plant.m_growTimeMax = plant.m_growTime * 1.25f;
            plant.m_minScale = 0.9f; plant.m_maxScale = 1.1f;
            plant.m_biome = biome;
            plant.m_tolerateHeat = plant.m_tolerateCold = true; // sonst ginge Aschland, Gebirge und Hoher Norden nur unter einem Schild
            var size = mesh.bounds.size;
            plant.m_growRadius = Mathf.Clamp(Mathf.Max(size.x, size.z) * 0.5f, 0.5f, 1f);

            piece.m_name = "$hh_herb_" + k;
            piece.m_description = "$hh_sapling_desc";
            piece.m_onlyInBiome = biome;
            var icons = PrefabManager.Instance.GetPrefab(Herbs.HerbPrefix + h.Id).GetComponent<ItemDrop>().m_itemData.m_shared.m_icons;
            if (icons != null && icons.Length > 0) piece.m_icon = icons[0];
            PieceManager.Instance.AddPiece(new CustomPiece(go, true, new PieceConfig {
                PieceTable = "_CultivatorPieceTable",
                Requirements = new[] { new RequirementConfig(Herbs.HerbPrefix + h.Id, 1, 0, false) }
            }));
        }

        /// <summary>Plant-Felder fuer die Wachstumsstufen sind privat.</summary>
        private static void SetStage(Plant plant, string field, GameObject stage)
        {
            var f = AccessTools.Field(typeof(Plant), field);
            if (f == null) throw new Exception("Feld fehlt: " + field);
            f.SetValue(plant, stage);
        }

        private static GameObject Stage(GameObject go, string name, Mesh mesh, Material mat, float scale, bool active)
        {
            var m = new GameObject(name) { layer = go.layer };
            m.transform.SetParent(go.transform, false);
            m.transform.localScale = Vector3.one * scale;
            m.AddComponent<MeshFilter>().sharedMesh = mesh;
            m.AddComponent<MeshRenderer>().sharedMaterial = mat;
            m.SetActive(active);
            return m;
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            de["hh_sapling_desc"] = "In bearbeiteten Boden setzen. Braucht freien Himmel und etwas Platz.";
            en["hh_sapling_desc"] = "Plant in cultivated soil. Needs open sky and some space.";
        }
    }
}
