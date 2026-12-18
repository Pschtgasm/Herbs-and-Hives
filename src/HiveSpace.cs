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

        /// <summary>Anteil der Strahlen, die auf etwas anderes als einen Bienenstock treffen.</summary>
        internal static float Cover(Beehive hive)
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
                if (nearest != null) blocked++;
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
}
