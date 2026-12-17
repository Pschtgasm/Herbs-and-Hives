using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Freier Platz um die eigenen Unterkuenfte: gleiche Regel wie im Spiel (Klasse Cover: 17 Strahlen, 30 m),
    /// aber andere Bienenstoecke in der Naehe zaehlen nicht als Hindernis. So darf man sie eng nebeneinander stellen.</summary>
    internal static class HiveSpace
    {
        private static readonly Vector3[] rays = {
            new Vector3(0, 1, 0), new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1),
            new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1),
            new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 1), new Vector3(0, 1, -1),
            new Vector3(-1, 1, -1), new Vector3(1, 1, -1), new Vector3(-1, 1, 1), new Vector3(1, 1, 1),
        };
        private static readonly RaycastHit[] hits = new RaycastHit[64];
        private static int mask;

        /// <summary>Anteil der Strahlen, die auf etwas anderes als einen Bienenstock treffen. blockers sammelt die Namen.</summary>
        internal static float Cover(Beehive hive, List<string> blockers = null)
        {
            if (mask == 0) mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
            var start = hive.m_coverPoint.position;
            int blocked = 0;
            foreach (var r in rays)
            {
                var dir = r.normalized;
                int n = Physics.RaycastNonAlloc(start + r * 0.5f, dir, hits, 29.5f, mask);
                Collider nearest = null;
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (hits[i].distance <= 0f || hits[i].distance >= best || hits[i].collider.GetComponentInParent<Beehive>() != null) continue;
                    best = hits[i].distance; nearest = hits[i].collider;
                }
                if (nearest == null) continue;
                blocked++;
                var view = nearest.GetComponentInParent<ZNetView>();
                blockers?.Add((view != null ? Utils.GetPrefabName(view.gameObject) : nearest.name) + " " + best.ToString("0.0") + " m");
            }
            return blocked / (float)rays.Length;
        }

        [HarmonyPatch(typeof(Beehive), "HaveFreeSpace")]
        private static class SpacePatch
        {
            private static void Postfix(Beehive __instance, ref bool __result)
            {
                if (__result || __instance.m_coverPoint == null || !Utils.GetPrefabName(__instance.gameObject).StartsWith("HH_Hive")) return;
                __result = Cover(__instance) < __instance.m_maxCover;
            }
        }
    }

    internal class BeesCommand : ConsoleCommand
    {
        public override string Name => "hh_bees";
        public override string Help => "Herbs & Hives: Bienenstöcke im Umkreis von 40 m: Honig, freier Platz und was im Weg ist";
        public override bool IsCheat => true;
        public override void Run(string[] args)
        {
            var p = Player.m_localPlayer;
            if (p == null) return;
            var free = AccessTools.Method(typeof(Beehive), "HaveFreeSpace");
            var biome = AccessTools.Method(typeof(Beehive), "CheckBiome");
            var sb = new StringBuilder("Bienenstöcke im Umkreis:");
            foreach (var h in Object.FindObjectsByType<Beehive>(FindObjectsSortMode.None)
                .Where(x => Vector3.Distance(x.transform.position, p.transform.position) < 40f))
            {
                var zdo = h.GetComponent<ZNetView>()?.GetZDO();
                if (zdo == null || h.m_coverPoint == null) continue;
                var what = new List<string>();
                float cover = HiveSpace.Cover(h, what);
                sb.Append("\n").Append(Localization.instance.Localize(h.m_name)).Append(": ").Append(zdo.GetInt(ZDOVars.s_level)).Append("/").Append(h.m_maxHoney)
                    .Append(" Honig, ").Append(h.m_secPerUnit.ToString("0")).Append(" s je Honig, Platz ").Append((bool)free.Invoke(h, null) ? "frei" : "ZU ENG")
                    .Append(" (").Append((cover * 100f).ToString("0")).Append(" % verdeckt, erlaubt unter ").Append((h.m_maxCover * 100f).ToString("0")).Append(" %)")
                    .Append((bool)biome.Invoke(h, null) ? "" : ", FALSCHES BIOM");
                int need = Pollen.HoneyNeeded(h);
                if (need > 0) sb.Append(", nächster Pollen nach ").Append(need - Pollen.Count(zdo)).Append(" Honig");
                sb.Append(Splits.Describe(zdo)).Append(Pollination.Describe(h));
                if (what.Count > 0) sb.Append(" | im Weg: ").Append(string.Join(", ", what));
            }
            HerbsAndHives.Log(sb.ToString());
            Console.instance.Print(sb.ToString());
        }
    }
}
