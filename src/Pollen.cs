using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Pollen: faellt beim Honig-Ernten mit ab und liegt in wilden Nestern (siehe WildNests.cs). Eine Sorte fuer alle Arten.
    /// Am Bienenstock: hh_pollen = geernteter Honig seit dem letzten Pollen. So geht nichts verloren, egal wie oft man erntet.</summary>
    internal static class Pollen
    {
        internal const string PollenId = "HH_Pollen";
        private const string CountKey = "hh_pollen";

        internal static ConfigEntry<int> PerHoney, PerHoneyWild, NestMax;

        internal static void BindConfig(ConfigFile cfg)
        {
            const string s = "6 - Bees";
            PerHoney = cfg.Bind(s, "HoneyPerPollen", 4, "Honey bees, bumblebees and the vanilla beehive (see VanillaHiveExtras) give 1 pollen per this much harvested honey. Counts across harvests. 0 = no pollen.");
            PerHoneyWild = cfg.Bind(s, "HoneyPerPollen_WildBee", 1, "Wild bees (nesting wall, charred log) give 1 pollen per this much harvested honey. 0 = no pollen.");
            NestMax = cfg.Bind(s, "WildNestPollen", 3, new ConfigDescription("A destroyed wild nest drops 1 up to this much pollen. 0 = no pollen.", new AcceptableValueRange<int>(0, 20)));
        }

        internal static void RegisterPrefabs()
        {
            var tint = new Color(1f, 0.8f, 0.3f);
            var go = PrefabManager.Instance.CreateClonedPrefab(PollenId, "SpiceForests"); // kleiner Beutel
            var s = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            s.m_name = "$hh_pollen";
            s.m_description = "$hh_pollen_desc";
            s.m_itemType = ItemDrop.ItemData.ItemType.Material;
            s.m_food = 0; s.m_foodStamina = 0; s.m_foodEitr = 0;
            s.m_maxStackSize = 50;
            s.m_weight = 0.1f;
            Visuals.Tint(go, tint);
            Visuals.SetIcon(s, tint, PollenId);
            ItemManager.Instance.AddItem(new CustomItem(go, true));
        }

        /// <summary>So viel Honig braucht dieser Bienenstock fuer 1 Pollen, 0 = gibt keinen.</summary>
        internal static int HoneyNeeded(Beehive hive)
        {
            string n = Utils.GetPrefabName(hive.gameObject);
            if (n == "piece_beehive") return WaxCare.VanillaHive.Value ? Mathf.Max(0, PerHoney.Value) : 0;
            var b = Bees.All.FirstOrDefault(x => n == "HH_Hive" + x.Id);
            if (b == null) return 0;
            return Mathf.Max(0, b.Kind == Bees.Kind.WildBee ? PerHoneyWild.Value : PerHoney.Value);
        }

        /// <summary>Geerntet seit dem letzten Pollen.</summary>
        internal static int Count(ZDO zdo) => Mathf.Max(0, zdo.GetInt(CountKey));

        // Laeuft nur beim Besitzer des Bienenstocks
        [HarmonyPatch(typeof(Beehive), "RPC_Extract")]
        private static class HarvestPatch
        {
            private static void Prefix(ZNetView ___m_nview, out int __state) =>
                __state = ___m_nview != null && ___m_nview.IsValid() ? ___m_nview.GetZDO().GetInt(ZDOVars.s_level) : 0;

            private static void Postfix(Beehive __instance, ZNetView ___m_nview, int __state)
            {
                if (__state <= 0 || ___m_nview == null || !___m_nview.IsValid()) return;
                int need = HoneyNeeded(__instance);
                if (need <= 0) return;
                var zdo = ___m_nview.GetZDO();
                int total = Count(zdo) + __state, pollen = total / need;
                zdo.Set(CountKey, total % need);
                if (pollen <= 0) return;
                var prefab = PrefabManager.Instance.GetPrefab(PollenId);
                if (prefab == null) return;
                var pos = __instance.m_spawnPoint.position + Vector3.up * 0.45f;
                UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity).GetComponent<ItemDrop>()?.SetStack(pollen);
            }
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            de["hh_pollen"] = "Pollen"; en["hh_pollen"] = "Pollen";
            de["hh_pollen_desc"] = "Bunter Blütenstaub, den Bienen und Hummeln gesammelt haben. Fällt beim Honig-Ernten mit ab, am meisten bei Wildbienen, und steckt in wilden Nestern. Für Ableger an deinen Unterkünften (Umschalt + E).";
            en["hh_pollen_desc"] = "Colourful pollen gathered by bees and bumblebees. Gained while harvesting honey, most of all from wild bees, and found in wild nests. Needed to split colonies at your hives (Shift + E).";
        }
    }
}
