using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Wilde Nester an verlassenen Bauten: Klon des wilden Vanilla-Bienenstocks "Beehive" mit dem Modell der Unterkunft.
    /// Das Nest wird nicht in die Location eingebaut, sondern sucht sich einen Platz an einer Wand, sobald der Bau geladen ist
    /// (beim Erzeugen der Zone stehen die festen Teile oft noch nicht). Geht daher auch an schon erkundeten Bauten.
    /// Am LocationProxy: hh_nest = 1 (kein Nest), 2 (Nest gesetzt), 3 (kein Platz gefunden).</summary>
    internal static class WildNests
    {
        internal const string Prefix = "HH_WildNest";
        private const string ZdoKey = "hh_nest";
        private const float WaterLevel = 30f, PlayerBaseRadius = 30f;

        internal static ConfigEntry<float> NestChance;
        internal static ConfigEntry<int> QueenChance;
        internal static ConfigEntry<bool> Attack;

        // Namen geprueft an der Testwelt (Valheim 1.0.32)
        private static readonly Dictionary<string, string[]> sites = new Dictionary<string, string[]> {
            ["Log"] = new[] { "Ruin1", "Ruin2", "StoneHouse3", "StoneHouse4", "StoneTowerRuins03", "StoneTowerRuins07", "StoneTowerRuins08", "StoneTowerRuins09", "StoneTowerRuins10" },
            ["Moss"] = new[] { "SwampHut1", "SwampHut2", "SwampHut3", "SwampHut4", "SwampHut5", "SwampRuin1", "SwampRuin2" },
            ["Stone"] = new[] { "StoneTowerRuins04", "StoneTowerRuins05", "AbandonedLogCabin02", "AbandonedLogCabin03", "AbandonedLogCabin04" },
            ["Skep"] = new[] { "Ruin3", "StoneTower1", "StoneTower3" },
            ["Wall"] = new[] { "Mistlands_GuardTower1_ruined_new", "Mistlands_GuardTower1_ruined_new2", "Mistlands_GuardTower3_ruined_new" },
            ["Charred"] = new[] { "AshlandRuins", "CharredRuins1", "CharredRuins2", "CharredRuins3", "CharredRuins4", "CharredTowerRuins1", "CharredTowerRuins2", "CharredTowerRuins3", "FortressRuins" },
            ["Peat"] = new[] { "DN_hut01", "NorthVillage", "LumberCamp" },
        };
        private static readonly Dictionary<int, string> siteName = new Dictionary<int, string>();
        private static readonly Dictionary<int, string> siteNest = new Dictionary<int, string>();
        private static readonly HashSet<string> ready = new HashSet<string>();
        private static Vector3? forced;       // hier setzt "hh_nests go" das Nest ohne Wuerfeln
        private static float vanillaQueen;

        internal static void BindConfig(ConfigFile cfg)
        {
            const string s = "6 - Bees";
            NestChance = cfg.Bind(s, "WildNestChance", 0.5f, new ConfigDescription("Chance for a wild nest at each fitting abandoned building (at most one per building, decided once). 0 = no wild nests.", new AcceptableValueRange<float>(0f, 1f)));
            QueenChance = cfg.Bind(s, "WildQueenChance", 25, new ConfigDescription("Chance in percent that a destroyed wild nest drops the queen. -1 = same as the wild vanilla beehive.", new AcceptableValueRange<int>(-1, 100)));
            Attack = cfg.Bind(s, "WildHoneyBeesAttack", true, "Wild honey bees (log hive, straw skep) sting when you get close, like the wild vanilla beehive. Bumblebees and wild bees never sting.");
        }

        // ---------------------------------------------------------------- Prefabs
        internal static void RegisterPrefabs()
        {
            var vanilla = PrefabManager.Instance.GetPrefab("Beehive");
            if (vanilla == null) { HerbsAndHives.Warn("Wilde Nester: Vorlage Beehive nicht gefunden"); return; }
            var table = vanilla.GetComponent<DropOnDestroyed>()?.m_dropWhenDestroyed;
            vanillaQueen = ItemChance(table, "QueenBee");
            HerbsAndHives.Log("Vanilla-Wildbienenstock: " + Describe(vanilla));
            foreach (var ps in vanilla.GetComponentsInChildren<ParticleSystem>(true))
            {
                var mat = ps.GetComponent<ParticleSystemRenderer>()?.sharedMaterial;
                HerbsAndHives.Log("Vanilla-Schwarm: Rate " + ps.emission.rateOverTimeMultiplier + ", Groesse " + ps.main.startSizeMultiplier + ", max " + ps.main.maxParticles + ", " + (mat ? mat.name + " (" + mat.shader.name + ")" : "ohne Material"));
            }
            foreach (var a in vanilla.GetComponentsInChildren<AudioSource>(true)) HerbsAndHives.Log("Vanilla-Summen: bis " + a.maxDistance + " m, Lautstaerke " + a.volume);

            foreach (var b in Bees.All)
            {
                try
                {
                    AddNest(b);
                    ready.Add(b.Id);
                    foreach (var site in sites[b.Id]) { siteName[site.GetStableHashCode()] = site; siteNest[site.GetStableHashCode()] = b.Id; }
                }
                catch (Exception e) { HerbsAndHives.Warn("Wildes Nest " + b.Id + ": " + e); }
            }
            HerbsAndHives.Log("Wilde Nester: " + ready.Count + " Arten an " + siteName.Count + " Bauten, Königin " + QueenPercent().ToString("0") + " %");
        }

        private static float QueenPercent() => QueenChance.Value >= 0 ? QueenChance.Value : vanillaQueen * 100f;

        internal static string Describe(GameObject go)
        {
            var sb = new StringBuilder();
            foreach (var c in go.GetComponentsInChildren<Component>(true))
                if (c != null && !(c is Transform)) sb.Append(c.gameObject == go ? "" : c.gameObject.name + "/").Append(c.GetType().Name).Append(", ");
            var d = go.GetComponent<DropOnDestroyed>()?.m_dropWhenDestroyed;
            if (d != null) sb.Append("Beute ").Append(d.m_dropMin).Append("-").Append(d.m_dropMax).Append(" Chance ").Append(d.m_dropChance).Append(d.m_oneOfEach ? " je eins" : "").Append(": ")
                .Append(string.Join(", ", d.m_drops.Select(x => (x.m_item ? x.m_item.name : "?") + " " + x.m_stackMin + "-" + x.m_stackMax + " Gewicht " + x.m_weight)));
            return sb.ToString();
        }

        /// <summary>Wahrscheinlichkeit, dass eine Beute-Tabelle den Gegenstand mindestens einmal gibt (nachgespielt wie DropTable.GetDropList).</summary>
        internal static float ItemChance(DropTable t, string item)
        {
            if (t == null || !t.m_drops.Any(d => d.m_item != null && d.m_item.name == item)) return 0.25f;
            var rnd = new System.Random(1);
            const int runs = 20000;
            int hits = 0;
            for (int r = 0; r < runs; r++)
            {
                if (rnd.NextDouble() > t.m_dropChance) continue;
                var pool = t.m_drops.ToList();
                int n = rnd.Next(t.m_dropMin, t.m_dropMax + 1);
                for (int i = 0; i < n && pool.Count > 0; i++)
                {
                    double roll = rnd.NextDouble() * pool.Sum(d => d.m_weight), sum = 0;
                    int pick = 0;
                    for (int k = 0; k < pool.Count; k++) { sum += pool[k].m_weight; if (roll <= sum) { pick = k; break; } }
                    if (pool[pick].m_item != null && pool[pick].m_item.name == item) { hits++; break; }
                    if (t.m_oneOfEach) pool.RemoveAt(pick);
                }
            }
            return hits / (float)runs;
        }

        private static void AddNest(Bees.BeeSpec b)
        {
            var go = PrefabManager.Instance.CreateClonedPrefab(Prefix + b.Id, "Beehive");

            // Stechender Schwarm: ReplaceModel entfernt alle Collider, deshalb solange abhaengen
            bool stings = b.Kind == Bees.Kind.HoneyBee && Attack.Value;
            var swarms = new List<Transform>();
            foreach (var aoe in go.GetComponentsInChildren<Aoe>(true))
            {
                var t = aoe.transform;
                if (stings && t != go.transform) { swarms.Add(t); t.SetParent(go.transform.parent, false); continue; }
                if (stings) continue;
                foreach (var c in aoe.GetComponents<Collider>()) if (t != go.transform) UnityEngine.Object.DestroyImmediate(c);
                UnityEngine.Object.DestroyImmediate(aoe);
            }
            // Vanilla laesst bei jedem Treffer einen stechenden Schwarm los (Vergiftung). Nur fuer Honigbienen
            if (!stings)
                foreach (var s in go.GetComponentsInChildren<SpawnOnDamaged>(true)) UnityEngine.Object.DestroyImmediate(s);
            var model = Models.ReplaceModel(go, "hives.HH_Hive" + b.Id);
            model.GetComponent<BoxCollider>().isTrigger = false;
            var bounds = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            Visuals.Tint(model, new Color(0.85f, 0.82f, 0.76f)); // nur leicht dunkler und verwittert
            foreach (var t in swarms) t.SetParent(go.transform, false);

            // Schwarm ans Flugloch (-Z), Farbe der Art
            var entrance = new Vector3(0f, Mathf.Max(0.8f, bounds.size.y * 0.6f), bounds.min.z - 0.1f);
            foreach (var t in go.transform.Cast<Transform>().Where(t => t != model.transform && t.GetComponentInChildren<ParticleSystem>(true) != null).ToArray())
                t.localPosition = entrance;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                // Vanilla: wenige winzige schwarze Punkte, kaum zu sehen. Dichter, groesser und goldgelb
                var main = ps.main;
                main.maxParticles = Mathf.Max(main.maxParticles, 60);
                main.startSizeMultiplier *= 1.7f;
                main.startColor = new Color(1f, 0.72f, 0.2f, 1f);
                var emission = ps.emission;
                emission.rateOverTimeMultiplier *= 3f;
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                if (pr != null && pr.sharedMaterial != null)
                {
                    var m = new Material(pr.sharedMaterial);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                    if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.3f, 0.2f, 0.04f)); }
                    pr.sharedMaterial = m;
                }
            }

            var drop = go.GetComponent<DropOnDestroyed>();
            if (drop != null) UnityEngine.Object.DestroyImmediate(drop); // Beute kommt von WildNest
            var phys = go.GetComponent<StaticPhysics>();
            if (phys != null) { phys.m_checkSolids = true; phys.m_pushUp = false; } // steht sonst nicht auf Holzboeden
            // Summen weiter hoerbar, damit man das Nest findet
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) a.maxDistance = Mathf.Max(a.maxDistance * 2f, 25f);
            // Name beim Anvisieren. Der Vanilla-Bienenstock hat keinen. Sichtbar ab 12 m statt 5 m
            var hover = go.GetComponent<HoverText>(); if (hover == null) hover = go.AddComponent<HoverText>();
            hover.m_text = "$hh_wild_" + b.Id.ToLowerInvariant();
            hover.m_hoverOffset = 7f;
            go.AddComponent<WildNest>().Id = b.Id;
            PrefabManager.Instance.AddPrefab(new CustomPrefab(go, false));
        }

        /// <summary>Beute beim Zerstoeren. Laeuft nur beim Besitzer des Objekts.</summary>
        internal class WildNest : MonoBehaviour
        {
            public string Id;

            private void Awake()
            {
                var d = GetComponent<Destructible>();
                if (d != null) d.m_onDestroyed = (Action)Delegate.Combine(d.m_onDestroyed, new Action(Drop));
                var w = GetComponent<WearNTear>();
                if (w != null) w.m_onDestroyed = (Action)Delegate.Combine(w.m_onDestroyed, new Action(Drop));
            }

            private void Drop()
            {
                var b = Bees.All.FirstOrDefault(x => x.Id == Id);
                if (b == null) return;
                float rate = Mathf.Max(0f, Game.m_resourceRate);
                Spawn(b.HoneyId, Mathf.Max(1, Mathf.RoundToInt(UnityEngine.Random.Range(1, 4) * rate)));
                if (b.Kind == Bees.Kind.HoneyBee) Spawn(WaxCare.WaxId, 1);
                if (Pollen.NestMax.Value > 0) Spawn(Pollen.PollenId, Mathf.Max(1, Mathf.RoundToInt(UnityEngine.Random.Range(1, Pollen.NestMax.Value + 1) * rate)));
                if (UnityEngine.Random.value * 100f < QueenPercent()) Spawn(b.QueenId, 1);
            }

            private void Spawn(string id, int amount)
            {
                var prefab = PrefabManager.Instance.GetPrefab(id);
                if (prefab == null) return;
                var zdo = GetComponent<ZNetView>()?.GetZDO();
                var off = UnityEngine.Random.insideUnitCircle * 0.4f;
                // vor das Flugloch, nicht in die Wand
                var pos = transform.position - transform.forward * 0.5f + new Vector3(off.x, 0.6f, off.y);
                var item = Instantiate(prefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0, 360), 0f)).GetComponent<ItemDrop>();
                item.SetStack(amount);
                ItemDrop.OnCreateNew(item, zdo != null && zdo.GetInt(ZDOVars.s_cheated) == 2 && !PlayerProfile.s_bypassCheatChecks);
            }
        }

        // ---------------------------------------------------------------- Platz am Bau
        [HarmonyPatch(typeof(LocationProxy), "SpawnLocation")]
        private static class ProxyPatch
        {
            private static void Postfix(LocationProxy __instance, bool __result)
            {
                if (!__result || !Bees.Enabled.Value) return;
                var zdo = __instance.GetComponent<ZNetView>()?.GetZDO();
                if (zdo == null || !siteNest.ContainsKey(zdo.GetInt(ZDOVars.s_location))) return;
                if (__instance.GetComponent<NestSeeker>() == null) __instance.gameObject.AddComponent<NestSeeker>();
            }
        }

        /// <summary>Wartet, bis der Bau und seine Umgebung ganz geladen sind, und entscheidet dann einmalig.</summary>
        internal class NestSeeker : MonoBehaviour
        {
            private int waited;

            private void Start() => InvokeRepeating(nameof(Check), 2f, 1f);

            private void Check()
            {
                var nview = GetComponent<ZNetView>();
                if (nview == null || !nview.IsValid()) return;
                var zdo = nview.GetZDO();
                bool force = forced.HasValue && Utils.DistanceXZ(forced.Value, transform.position) < 5f;
                if (zdo.GetInt(ZdoKey) != 0 && !(force && zdo.GetInt(ZdoKey) != 2)) { CancelInvoke(); return; }
                if (!nview.IsOwner() || ZNetScene.instance == null || !ZNetScene.instance.IsAreaReady(transform.position)) { waited = 0; return; }
                if (++waited < 3) return;
                CancelInvoke();
                int loc = zdo.GetInt(ZDOVars.s_location);
                if (!siteNest.TryGetValue(loc, out var id)) return;
                var rnd = new System.Random(zdo.GetInt(ZDOVars.s_seed) ^ loc);
                if (!force && (rnd.NextDouble() >= NestChance.Value || PlayerBase(transform.position))) { zdo.Set(ZdoKey, 1); return; }
                if (force) forced = null;
                Place(transform, id, siteName[loc], rnd);
            }
        }

        private static bool PlayerBase(Vector3 pos)
        {
            var list = new List<Piece>();
            Piece.GetAllPiecesInRadius(pos, PlayerBaseRadius, list);
            return list.Any(p => p.IsPlacedByPlayer());
        }

        internal static bool Place(Transform building, string id, string name, System.Random rnd)
        {
            var zdo = building.GetComponent<ZNetView>().GetZDO();
            if (!FindSpot(building, id, name, rnd, out var pos, out var rot))
            {
                zdo.Set(ZdoKey, 3);
                HerbsAndHives.Log("Wildes Nest: kein Platz an " + name + " bei " + building.position.ToString("0"));
                return false;
            }
            UnityEngine.Object.Instantiate(PrefabManager.Instance.GetPrefab(Prefix + id), pos, rot);
            zdo.Set(ZdoKey, 2);
            HerbsAndHives.Log("Wildes Nest: " + id + " an " + name + " bei " + pos.ToString("0"));
            return true;
        }

        private static bool FindSpot(Transform building, string id, string name, System.Random rnd, out Vector3 bestPos, out Quaternion bestRot)
        {
            bestPos = Vector3.zero; bestRot = Quaternion.identity;
            var size = PrefabManager.Instance.GetPrefab(Prefix + id).transform.Find("HH_Model").GetComponent<BoxCollider>();
            var ext = size.size * 0.5f; var center = size.center;
            var loc = ZoneSystem.instance.m_locations.FirstOrDefault(l => l.m_prefabName == name);
            float radius = Mathf.Clamp(loc != null ? loc.m_exteriorRadius : 12f, 6f, 30f);
            int solid = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece");
            int ground = solid | LayerMask.GetMask("terrain");
            int terrain = LayerMask.NameToLayer("terrain");
            float best = float.MinValue;

            for (int i = 0; i < 600; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rnd.NextDouble()) * radius, d = (float)rnd.NextDouble() * Mathf.PI * 2f;
                var from = building.position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (!ZoneSystem.instance.GetGroundHeight(from, out float y)) continue;
                from.y = y + (i % 3 == 2 ? 2.2f : 0.6f); // jeder dritte Versuch fuer Huetten auf Pfaehlen
                var dir = new Vector3(Mathf.Cos(d), 0f, Mathf.Sin(d));

                // Wand: steht senkrecht und ist mindestens so hoch wie der groesste Teil des Nests
                if (!Physics.Raycast(from, dir, out var hit, 10f, ground, QueryTriggerInteraction.Ignore) || !IsWall(hit, building)) continue;
                if (!Physics.Raycast(from + Vector3.up * Mathf.Min(ext.y * 1.6f, 1.3f), dir, out var upper, hit.distance + 0.6f, ground, QueryTriggerInteraction.Ignore) || !IsWall(upper, building)) continue;
                var n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                var rot = Quaternion.LookRotation(-n); // Rueckseite (+Z) an der Wand, Flugloch (-Z) nach vorne
                var pos = hit.point + n * (center.z + ext.z + 0.08f);

                // Untergrund an der Mitte und den vier Ecken: fest, fast eben, ueber dem Wasser
                float min = float.MaxValue, max = float.MinValue; bool ok = true, onTerrain = true;
                for (int k = 0; k < 5 && ok; k++)
                {
                    var c = k == 0 ? Vector3.zero : new Vector3(center.x + (k < 3 ? -ext.x : ext.x) * 0.8f, 0f, center.z + (k % 2 == 0 ? -ext.z : ext.z) * 0.8f);
                    var p = pos + rot * c; p.y = from.y + 0.2f;
                    ok = Physics.Raycast(p, Vector3.down, out var floor, 2.5f, ground, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.75f;
                    if (!ok) break;
                    min = Mathf.Min(min, floor.point.y); max = Mathf.Max(max, floor.point.y);
                    onTerrain &= floor.collider.gameObject.layer == terrain;
                }
                if (!ok || max - min > 0.35f || min < WaterLevel + 0.1f) continue;
                pos.y = min;

                // Nichts im Weg, auch nicht vor dem Flugloch
                var mid = pos + rot * center; float top = pos.y + center.y + ext.y, low = max + 0.12f;
                if (top <= low) continue;
                mid.y = (top + low) * 0.5f;
                if (Physics.CheckBox(mid, new Vector3(ext.x, (top - low) * 0.5f, ext.z), rot, solid, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(mid, n, ext.z + 1.5f, ground, QueryTriggerInteraction.Ignore)) continue;

                // Am liebsten auf dem Boden und an der Aussenseite, nicht an einem Felsen
                bool outside = Vector3.Dot(n, new Vector3(pos.x - building.position.x, 0f, pos.z - building.position.z)) > 0f;
                float score = (onTerrain ? 20f : 0f) + (outside ? 10f : 0f) - (IsRock(hit.collider) ? 40f : 0f) + (float)rnd.NextDouble() * 8f;
                if (score <= best) continue;
                best = score; bestPos = pos; bestRot = rot;
            }
            return best > float.MinValue;
        }

        private static bool IsWall(RaycastHit hit, Transform building)
        {
            if (Mathf.Abs(hit.normal.y) > 0.35f || hit.collider.GetComponentInParent<WildNest>() != null || hit.collider.GetComponentInParent<Character>() != null) return false;
            return hit.collider.transform.IsChildOf(building) || hit.collider.GetComponentInParent<WearNTear>() != null || hit.collider.GetComponentInParent<DungeonGenerator>() != null;
        }

        private static bool IsRock(Collider c)
        {
            for (var t = c.transform; t != null; t = t.parent)
            {
                var n = t.name.ToLowerInvariant();
                if (n.Contains("rock") || n.Contains("tree") || n.Contains("stub") || n.Contains("log_")) return true;
                if (t.GetComponent<LocationProxy>() != null) break;
            }
            return false;
        }

        // ---------------------------------------------------------------- Befehle zum Testen
        internal static Bees.BeeSpec Find(string text) => Bees.All.FirstOrDefault(b =>
            b.Id.Equals(text, StringComparison.OrdinalIgnoreCase) || b.HiveDe.Equals(text, StringComparison.OrdinalIgnoreCase));

        internal static string List(Vector3 me)
        {
            var sb = new StringBuilder("Wilde Nester im Umkreis von 100 m:");
            int count = 0;
            foreach (var n in UnityEngine.Object.FindObjectsByType<WildNest>(FindObjectsSortMode.None).Where(x => Vector3.Distance(x.transform.position, me) < 100f).OrderBy(x => Vector3.Distance(x.transform.position, me)))
            {
                count++;
                sb.Append("\n").Append(Bees.All.First(b => b.Id == n.Id).HiveDe).Append(", ").Append(Vector3.Distance(n.transform.position, me).ToString("0")).Append(" m ").Append(Direction(me, n.transform.position)).Append(", bei ").Append(n.transform.position.ToString("0"));
            }
            if (count == 0) sb.Append(" keine");
            foreach (var p in Buildings(me, 100f))
            {
                var zdo = p.GetComponent<ZNetView>().GetZDO();
                int s = zdo.GetInt(ZdoKey);
                sb.Append("\nBau ").Append(siteName[zdo.GetInt(ZDOVars.s_location)]).Append(", ").Append(Vector3.Distance(p.transform.position, me).ToString("0")).Append(" m: ")
                    .Append(s == 0 ? "noch nicht entschieden (näher herangehen)" : s == 1 ? "ohne Nest" : s == 2 ? "mit Nest" : "kein Platz gefunden");
            }
            return sb.ToString();
        }

        /// <summary>Himmelsrichtung wie auf der Karte (Norden oben, +Z) und Höhenunterschied.</summary>
        private static string Direction(Vector3 me, Vector3 target)
        {
            var d = target - me;
            string[] names = { "Norden", "Nordosten", "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten" };
            int i = Mathf.RoundToInt(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg / 45f);
            string height = Mathf.Abs(d.y) < 1f ? "" : ", " + Mathf.Abs(d.y).ToString("0") + (d.y > 0f ? " m höher" : " m tiefer");
            return "nach " + names[(i + 8) % 8] + height;
        }

        private static WildNest Nearest(Vector3 me) =>
            UnityEngine.Object.FindObjectsByType<WildNest>(FindObjectsSortMode.None).OrderBy(x => Vector3.Distance(x.transform.position, me)).FirstOrDefault();

        /// <summary>Dreht die Figur zum nächsten Nest.</summary>
        internal static string Face(Player p)
        {
            var n = Nearest(p.transform.position);
            if (n == null || Vector3.Distance(n.transform.position, p.transform.position) >= 100f) return "";
            var d = n.transform.position - p.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) p.SetLookDir(d);
            return "\nDu schaust jetzt zum nächsten Nest. hh_nests tp = direkt davor stellen";
        }

        /// <summary>Stellt die Figur direkt vor das nächste Nest (Flugloch-Seite, beim Setzen auf freien Platz geprüft).</summary>
        internal static string GoTo(Player p)
        {
            var n = Nearest(p.transform.position);
            if (n == null) return "Kein Nest geladen. Erst hh_nests go <Art>";
            var t = n.transform;
            if (!p.TeleportTo(t.position - t.forward * 1.6f + Vector3.up * 0.3f, Quaternion.LookRotation(t.forward), false)) return "Geht gerade nicht, gleich noch einmal versuchen";
            return "Springe vor: " + Bees.All.First(b => b.Id == n.Id).HiveDe;
        }

        private static IEnumerable<LocationProxy> Buildings(Vector3 me, float range) =>
            UnityEngine.Object.FindObjectsByType<LocationProxy>(FindObjectsSortMode.None)
                .Where(p => Vector3.Distance(p.transform.position, me) < range && p.GetComponent<ZNetView>()?.GetZDO() != null && siteName.ContainsKey(p.GetComponent<ZNetView>().GetZDO().GetInt(ZDOVars.s_location)))
                .OrderBy(p => Vector3.Distance(p.transform.position, me));

        internal static string Here(Vector3 me, Bees.BeeSpec b)
        {
            var p = Buildings(me, 60f).FirstOrDefault();
            if (p == null) return "Kein passender Bau im Umkreis von 60 m";
            var view = p.GetComponent<ZNetView>();
            if (!view.IsOwner()) view.ClaimOwnership();
            int loc = view.GetZDO().GetInt(ZDOVars.s_location);
            var id = b != null ? b.Id : siteNest[loc];
            if (!ready.Contains(id)) return "Nest " + id + " fehlt, siehe Log";
            return Place(p.transform, id, siteName[loc], new System.Random()) ? "Nest gesetzt an " + siteName[loc] + "\n" + List(me) : "Kein Platz an " + siteName[loc];
        }

        internal static string Go(Player p, Bees.BeeSpec b)
        {
            var hits = ZoneSystem.instance.m_locationInstances.Values.Where(l => sites[b.Id].Contains(l.m_location.m_prefabName))
                .OrderBy(l => l.m_placed).ThenBy(l => Utils.DistanceXZ(l.m_position, p.transform.position)).ToList();
            if (hits.Count == 0) return "Kein Bau gefunden (geht nur in der eigenen Welt, nicht als Mitspieler)";
            var t = hits[0];
            forced = t.m_position;
            p.TeleportTo(t.m_position + new Vector3(t.m_location.m_exteriorRadius + 4f, 2f, 0f), p.transform.rotation, true);
            return "Reise zu " + t.m_location.m_prefabName + " bei " + t.m_position.ToString("0") + ". Nach ein paar Sekunden dort: hh_nests";
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            foreach (var b in Bees.All)
            {
                de["hh_wild_" + b.Id.ToLowerInvariant()] = "Wildes Nest (" + b.BeeDe + ")";
                en["hh_wild_" + b.Id.ToLowerInvariant()] = "Wild nest (" + b.BeeEn + ")";
            }
        }
    }

    internal class NestsCommand : ConsoleCommand
    {
        public override string Name => "hh_nests";
        public override string Help => "Herbs & Hives: wilde Nester in der Nähe. hh_nests go Log = zum nächsten Bau reisen (Nest sicher), hh_nests tp = direkt vor das nächste Nest, hh_nests here [Art] = Nest am nächsten Bau. Arten: Log Moss Stone Skep Wall Charred Peat";
        public override bool IsCheat => true;
        public override void Run(string[] args)
        {
            var p = Player.m_localPlayer;
            if (p == null) return;
            var what = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            var bee = args.Length > 1 ? WildNests.Find(args[1]) : null;
            string msg;
            if (args.Length > 1 && bee == null || what == "go" && bee == null) msg = "Art fehlt oder unbekannt. Arten: Log Moss Stone Skep Wall Charred Peat";
            else if (what == "go") msg = WildNests.Go(p, bee);
            else if (what == "here") msg = WildNests.Here(p.transform.position, bee);
            else if (what == "tp") msg = WildNests.GoTo(p);
            else msg = WildNests.List(p.transform.position) + WildNests.Face(p);
            HerbsAndHives.Log(msg);
            Console.instance.Print(msg);
        }
        public override List<string> CommandOptionList() => new List<string> { "go", "tp", "here" };
    }
}
