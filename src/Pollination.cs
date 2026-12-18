using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Bestaeubung: Kraeuter und Feldfruechte wachsen in der Naehe eines Bienenstocks schneller.
    /// Es zaehlt nur der staerkste Bienenstock im Umkreis. Baeume sind ausgenommen. Nichts wird gespeichert,
    /// die Wachstumszeit wird bei jeder Abfrage berechnet (Plant.GetGrowTime, das nutzen auch Anzeigen anderer Mods).</summary>
    internal static class Pollination
    {
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> Radius;
        internal static ConfigEntry<int> HoneyBee, Bumblebee, WildBee;

        private static readonly List<Beehive> hives = new List<Beehive>();

        internal static void BindConfig(ConfigFile cfg)
        {
            const string s = "6 - Bees";
            var percent = new AcceptableValueRange<int>(0, 500);
            Enabled = cfg.Bind(s, "PollinationEnabled", true, "Planted herbs and crops grow faster near a hive. Only the strongest hive in range counts. Trees are not affected.");
            Radius = cfg.Bind(s, "PollinationRadius", 10f, new ConfigDescription("Range of a hive in meters.", new AcceptableValueRange<float>(1f, 50f)));
            HoneyBee = cfg.Bind(s, "Pollination_HoneyBee", 20, new ConfigDescription("Growth speed bonus in percent: honey bees (log hive, straw skep, vanilla beehive if VanillaHiveExtras is on).", percent));
            Bumblebee = cfg.Bind(s, "Pollination_Bumblebee", 40, new ConfigDescription("Growth speed bonus in percent: bumblebees (moss nest, stone mound, peat hive).", percent));
            WildBee = cfg.Bind(s, "Pollination_WildBee", 60, new ConfigDescription("Growth speed bonus in percent: wild bees (nesting wall, charred log).", percent));
        }

        [HarmonyPatch(typeof(Beehive), "Awake")]
        private static class AwakePatch
        {
            private static void Postfix(Beehive __instance)
            {
                if (__instance.GetComponent<ZNetView>()?.GetZDO() == null) return; // Bau-Vorschau
                hives.RemoveAll(h => h == null);
                hives.Add(__instance);
            }
        }

        private static int Bonus(Bees.Kind kind) => kind == Bees.Kind.HoneyBee ? HoneyBee.Value : kind == Bees.Kind.Bumblebee ? Bumblebee.Value : WildBee.Value;

        /// <summary>Bonus des Bienenstocks in Prozent, 0 = bestaeubt nicht.</summary>
        internal static int BonusOf(Beehive hive)
        {
            var b = Splits.SpecOf(hive);
            if (b != null) return Bonus(b.Kind);
            return WaxCare.VanillaHive.Value && Utils.GetPrefabName(hive.gameObject) == "piece_beehive" ? HoneyBee.Value : 0;
        }

        /// <summary>Kraeuter, Feldfruechte und Ranken, aber keine Baeume.</summary>
        private static bool IsCrop(Plant plant) => plant.m_grownPrefabs != null && !plant.m_grownPrefabs.Any(g => g != null && g.GetComponent<TreeBase>() != null);

        internal static Beehive Best(Plant plant, out int bonus)
        {
            bonus = 0;
            Beehive best = null;
            if (!Enabled.Value || hives.Count == 0 || !IsCrop(plant)) return null;
            var pos = plant.transform.position;
            float max = Radius.Value * Radius.Value;
            foreach (var h in hives)
            {
                if (h == null || (h.transform.position - pos).sqrMagnitude > max) continue;
                int n = BonusOf(h);
                if (n > bonus) { bonus = n; best = h; }
            }
            return best;
        }

        [HarmonyPatch(typeof(Plant), "GetGrowTime")]
        private static class GrowPatch
        {
            private static void Postfix(Plant __instance, ref float __result)
            {
                if (Best(__instance, out int bonus) != null) __result /= 1f + bonus / 100f;
            }
        }

        [HarmonyPatch(typeof(Plant), "GetHoverText")]
        private static class HoverPatch
        {
            private static void Postfix(Plant __instance, ref string __result)
            {
                if (__instance.GetStatus() != Plant.Status.Healthy) return;
                var hive = Best(__instance, out int bonus);
                if (hive != null) __result += Localization.instance.Localize("\n<color=orange>$hh_pollinated " + BeeName(hive) + ": +" + bonus + " % $hh_pollinated_speed</color>");
            }
        }

        private static string BeeName(Beehive hive)
        {
            var b = Splits.SpecOf(hive);
            return b == null ? "$hh_bee_vanilla" : "$hh_bee_" + b.Id.ToLowerInvariant();
        }

        /// <summary>"Dunkle Waldbiene" -> "Dunklen Waldbienen" (nach "von"), "Mooshummel" -> "Mooshummeln".</summary>
        private static string PluralDe(string bee) => bee.Replace("e ", "en ") + "n";

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            void T(string key, string d, string e) { de[key] = d; en[key] = e; }
            T("hh_pollinated", "Bestäubt von", "Pollinated by");
            T("hh_pollinated_speed", "Wachstum", "growth");
            T("hh_bee_vanilla", "Honigbienen", "honey bees");
            foreach (var b in Bees.All) T("hh_bee_" + b.Id.ToLowerInvariant(), PluralDe(b.BeeDe), b.BeeEn + "s");
        }
    }
}
