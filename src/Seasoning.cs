using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Wuerzen: Gewuerz im Inventar auf Essen ziehen, bis zu 2 pro Portion. Der Effekt haelt, solange das Gericht im Magen ist.
    /// Dazu eine Honig-Glasur als dritter Platz.
    /// Am Gegenstand: hh_spice1, hh_spice2, hh_glaze (Prefab des Honigs). An der Figur: hh_food (was gerade gewuerzt im Magen ist), hh_found (entdeckte Mischungen).</summary>
    internal static class Seasoning
    {
        private const string Key1 = "hh_spice1", Key2 = "hh_spice2", GlazeKey = "hh_glaze", FoodKey = "hh_food", FoundKey = "hh_found";
        internal static ConfigEntry<bool> Enabled, ShowOnIcon, GlazeOn;

        internal static void BindConfig(ConfigFile cfg)
        {
            Enabled = cfg.Bind("4 - Spices", "Seasoning", true, "Season food by dragging spices onto it in the inventory.");
            GlazeOn = cfg.Bind("4 - Spices", "HoneyGlaze", true, "Glaze food by dragging honey onto it in the inventory (a small bonus on top of the spices).");
            ShowOnIcon = cfg.Bind("4 - Spices", "ShowSpicesOnIcon", true, "Show small spice markers on the icon of seasoned food.");
        }

        // ---------------------------------------------------------------- Daten am Gegenstand
        private static int SpiceIndex(string id) => Array.FindIndex(Herbs.All, h => h.Id == id);

        internal static List<int> Spices(ItemDrop.ItemData item)
        {
            var list = new List<int>();
            var d = item?.m_customData;
            if (d == null || d.Count == 0) return list;
            if (d.TryGetValue(Key1, out var a) && SpiceIndex(a) >= 0) list.Add(SpiceIndex(a));
            if (d.TryGetValue(Key2, out var b) && SpiceIndex(b) >= 0 && !list.Contains(SpiceIndex(b))) list.Add(SpiceIndex(b));
            return list;
        }

        /// <summary>Leer = ungewuerzt. Reihenfolge der Gewuerze egal.</summary>
        internal static string Key(ItemDrop.ItemData item)
        {
            var d = item?.m_customData;
            if (d == null || d.Count == 0 || !(d.ContainsKey(Key1) || d.ContainsKey(GlazeKey))) return "";
            return KeyOf(Spices(item), Glaze(item));
        }

        /// <summary>z. B. "WildGarlic+Mustard", "WildGarlic|HH_HoneyFir" oder "|Honey".</summary>
        private static string KeyOf(List<int> l, int glaze) =>
            string.Join("+", l.OrderBy(i => i).Select(i => Herbs.All[i].Id)) + (glaze >= 0 ? "|" + SpiceEffects.HoneyPrefab(glaze) : "");
        private static List<int> Parse(string key) => key.Split('|')[0].Split('+').Select(SpiceIndex).Where(i => i >= 0).ToList();
        private static int ParseGlaze(string key) { int i = key.IndexOf('|'); return i < 0 ? -1 : HoneyIndex(key.Substring(i + 1)); }
        private static bool Valid(string key) => Parse(key).Count > 0 || ParseGlaze(key) >= 0;

        private static int HoneyIndex(string prefab)
        {
            for (int g = 0; g < SpiceEffects.GlazeCount; g++) if (SpiceEffects.HoneyPrefab(g) == prefab) return g;
            return -1;
        }

        internal static int Glaze(ItemDrop.ItemData item) =>
            item?.m_customData != null && item.m_customData.TryGetValue(GlazeKey, out var s) ? HoneyIndex(s) : -1;

        private static void WriteGlaze(ItemDrop.ItemData item, int glaze)
        {
            if (glaze < 0) item.m_customData.Remove(GlazeKey); else item.m_customData[GlazeKey] = SpiceEffects.HoneyPrefab(glaze);
        }

        private static int HoneyOf(ItemDrop.ItemData item) => item?.m_dropPrefab != null ? HoneyIndex(item.m_dropPrefab.name) : -1;


        private static void Write(ItemDrop.ItemData item, List<int> spices)
        {
            item.m_customData.Remove(Key1);
            item.m_customData.Remove(Key2);
            var l = spices.OrderBy(i => i).ToList();
            if (l.Count > 0) item.m_customData[Key1] = Herbs.All[l[0]].Id;
            if (l.Count > 1) item.m_customData[Key2] = Herbs.All[l[1]].Id;
        }

        private static int SpiceOf(ItemDrop.ItemData item)
        {
            string n = item?.m_dropPrefab != null ? item.m_dropPrefab.name : null;
            return n != null && n.StartsWith(Herbs.SpicePrefix) ? SpiceIndex(n.Substring(Herbs.SpicePrefix.Length)) : -1;
        }

        private static bool IsFood(ItemDrop.ItemData item) => item != null
            && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable && item.m_shared.m_food > 0f;

        // ---------------------------------------------------------------- Wuerzen per Ziehen
        private static readonly MethodInfo setupDrag = typeof(InventoryGui).GetMethod("SetupDragItem", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo changed = typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.NonPublic);

        private static void Changed(Inventory inv) => changed.Invoke(inv, new object[] { true, false });

        [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
        private static class DragPatch
        {
            [HarmonyPriority(Priority.High)]
            private static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item,
                GameObject ___m_dragGo, ItemDrop.ItemData ___m_dragItem, Inventory ___m_dragInventory, int ___m_dragAmount)
            {
                if (!(Enabled.Value || GlazeOn.Value) || !___m_dragGo || item == null || ___m_dragItem == null || item == ___m_dragItem) return true;
                int spice = Enabled.Value ? SpiceOf(___m_dragItem) : -1;
                var p = Player.m_localPlayer;
                // Nur schlichter Honig wird zur Glasur; Honig auf Honig bleibt normales Stapeln
                int honey = GlazeOn.Value && Key(___m_dragItem) == "" && HoneyOf(item) < 0 ? HoneyOf(___m_dragItem) : -1;
                if ((spice < 0 && honey < 0) || !IsFood(item) || p == null || p.IsTeleporting()) return true;
                if (___m_dragInventory == null || !___m_dragInventory.ContainsItem(___m_dragItem)) return true;
                if (Season(p, grid.GetInventory(), item, ___m_dragInventory, ___m_dragItem, spice, honey, ___m_dragAmount))
                    __instance.m_moveItemEffects.Create(__instance.transform.position, Quaternion.identity);
                setupDrag.Invoke(__instance, new object[] { null, null, 1 });
                return false;
            }
        }

        private static bool Season(Player p, Inventory foodInv, ItemDrop.ItemData food, Inventory spiceInv, ItemDrop.ItemData spiceItem, int spice, int honey, int amount)
        {
            var list = Spices(food);
            if (honey >= 0) { if (Glaze(food) >= 0) { p.Message(MessageHud.MessageType.Center, "$hh_glaze_full"); return false; } }
            else if (list.Contains(spice)) { p.Message(MessageHud.MessageType.Center, "$hh_season_same"); return false; }
            else if (list.Count >= 2) { p.Message(MessageHud.MessageType.Center, "$hh_season_full"); return false; }
            int n = Mathf.Min(Mathf.Min(amount, spiceItem.m_stack), food.m_stack);
            if (n <= 0) return false;
            void Put(ItemDrop.ItemData i) { if (honey >= 0) WriteGlaze(i, honey); else Write(i, list); }
            if (honey < 0) list.Add(spice);
            var seasoned = food;
            if (n == food.m_stack) Put(food);
            else
            {
                // Vorrat reicht nicht fuer alle Portionen: Stapel teilen
                var part = food.Clone();
                part.m_stack = n;
                part.m_equipped = false;
                Put(part);
                if (!foodInv.CanAddItem(part, n)) { p.Message(MessageHud.MessageType.Center, "$hh_season_noroom"); return false; }
                food.m_stack -= n;
                seasoned = part;
                if (!foodInv.AddItem(part))
                {
                    // Rest, der keinen Platz fand, bleibt ungewuerzt
                    food.m_stack += part.m_stack;
                    n -= part.m_stack;
                    if (n <= 0) { Changed(foodInv); return false; }
                }
            }
            spiceInv.RemoveItem(spiceItem, n);
            Changed(foodInv);
            if (honey >= 0)
            {
                p.Message(MessageHud.MessageType.TopLeft, "$hh_glazed: " + SpiceEffects.HoneyToken(honey), n, seasoned.GetIcon());
                return true;
            }
            var fx = SpiceEffects.For(list);
            p.Message(MessageHud.MessageType.TopLeft, "$hh_seasoned: " + (Known(p, fx) ? fx.NameToken : "???"), n, seasoned.GetIcon());
            return true;
        }

        // ---------------------------------------------------------------- Stapel trennen
        private static string adding; // Wuerzung des Gegenstands, fuer den gerade Platz gesucht wird

        [HarmonyPatch(typeof(ItemDrop.ItemData), "IsSameType")]
        private static class SameTypePatch
        {
            private static void Postfix(ItemDrop.ItemData __instance, ItemDrop.ItemData other, ref bool __result)
            {
                if (__result && Key(__instance) != Key(other)) __result = false;
            }
        }

        [HarmonyPatch]
        private static class AddContext
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return typeof(Inventory).GetMethod("AddItem", new[] { typeof(ItemDrop.ItemData) });
                yield return typeof(Inventory).GetMethod("AddItem", new[] { typeof(ItemDrop.ItemData), typeof(Vector2i) });
                yield return typeof(Inventory).GetMethod("CanAddItem", new[] { typeof(ItemDrop.ItemData), typeof(int) });
            }

            [HarmonyPriority(Priority.First)]
            private static void Prefix(ItemDrop.ItemData item, out string __state) { __state = adding; adding = Key(item); }
            private static void Finalizer(string __state) => adding = __state;
        }

        private static bool Mixed(Inventory inv, string name)
        {
            if (!string.IsNullOrEmpty(adding)) return true;
            foreach (var i in inv.GetAllItems()) if (i.m_shared.m_name == name && Key(i) != "") return true;
            return false;
        }

        private static bool Fits(ItemDrop.ItemData i, string name, float worldLevel) => i.m_shared.m_name == name
            && i.m_stack < i.m_shared.m_maxStackSize && i.m_worldLevel == worldLevel && Key(i) == (adding ?? "");

        [HarmonyPatch(typeof(Inventory), "FindFreeStackItem")]
        private static class FreeStackPatch
        {
            private static void Postfix(Inventory __instance, string name, int quality, float worldLevel, ref ItemDrop.ItemData __result)
            {
                if (__result == null || !Mixed(__instance, name)) return;
                __result = __instance.GetAllItems().FirstOrDefault(i => i.m_quality == quality && Fits(i, name, worldLevel));
            }
        }

        [HarmonyPatch(typeof(Inventory), "FindFreeStackSpace")]
        private static class FreeSpacePatch
        {
            private static void Postfix(Inventory __instance, string name, float worldLevel, ref int __result)
            {
                if (__result <= 0 || !Mixed(__instance, name)) return;
                __result = __instance.GetAllItems().Where(i => Fits(i, name, worldLevel)).Sum(i => i.m_shared.m_maxStackSize - i.m_stack);
            }
        }

        /// <summary>Gleiches Essen, andere Wuerzung: Plaetze tauschen statt nichts tun.</summary>
        [HarmonyPatch(typeof(InventoryGrid), "DropItem")]
        private static class SwapPatch
        {
            private static bool Prefix(InventoryGrid __instance, Inventory fromInventory, ItemDrop.ItemData item, int amount, Vector2i pos, ref bool __result)
            {
                var inv = __instance.GetInventory();
                var at = inv.GetItemAt(pos.x, pos.y);
                if (at == null || at == item || at.m_shared.m_name != item.m_shared.m_name || Key(at) == Key(item) || item.m_stack != amount) return true;
                fromInventory.RemoveItem(item);
                fromInventory.MoveItemToThis(inv, at, at.m_stack, item.m_gridPos.x, item.m_gridPos.y);
                inv.MoveItemToThis(fromInventory, item, amount, pos.x, pos.y);
                __result = true;
                return false;
            }
        }

        /// <summary>Am Boden legt das Spiel gleichnamige Stapel zusammen, auch verschieden gewuerzte.</summary>
        [HarmonyPatch(typeof(ItemDrop), "AutoStackItems")]
        private static class GroundStackPatch
        {
            private static bool Prefix(ItemDrop __instance)
            {
                if (!IsFood(__instance.m_itemData)) return true;
                string key = Key(__instance.m_itemData), name = __instance.m_itemData.m_shared.m_name;
                foreach (var c in Physics.OverlapSphere(__instance.transform.position, 4f, LayerMask.GetMask("item")))
                {
                    var other = c.attachedRigidbody ? c.attachedRigidbody.GetComponent<ItemDrop>() : null;
                    if (other != null && other != __instance && other.m_itemData.m_shared.m_name == name && Key(other.m_itemData) != key) return false;
                }
                return true;
            }
        }

        /// <summary>"All in One QoL": Sortieren legt Stapel nach Name, Qualitaet und Variante zusammen, Favoriten fuellen nach Name auf.
        /// Beim Sortieren bekommt Gewuerztes deshalb kurz eine eigene Variante.</summary>
        internal static void PatchOtherMods(Harmony h)
        {
            try
            {
                var type = AccessTools.TypeByName("Pscht_QoL.ChestFeatures");
                if (type == null) return;
                var sort = AccessTools.Method(type, "SortInventory");
                if (sort != null) h.Patch(sort, prefix: new HarmonyMethod(typeof(Seasoning), nameof(BeforeSort)), finalizer: new HarmonyMethod(typeof(Seasoning), nameof(AfterSort)));
                var take = AccessTools.GetTypesFromAssembly(type.Assembly)
                    .Select(t => t.GetMethod("Take", AccessTools.allDeclared, null, new[] { typeof(List<Container>), typeof(ItemDrop.ItemData), typeof(int) }, null))
                    .FirstOrDefault(m => m != null);
                if (take != null) h.Patch(take, prefix: new HarmonyMethod(typeof(Seasoning), nameof(BeforeTake)));
                HerbsAndHives.Log("All in One QoL: Sortieren " + (sort != null ? "angepasst" : "nicht gefunden") + ", Favoriten " + (take != null ? "angepasst" : "nicht gefunden"));
            }
            catch (Exception e) { HerbsAndHives.Warn("All in One QoL: " + e.Message); }
        }

        private static void BeforeSort(object[] __args, out List<KeyValuePair<ItemDrop.ItemData, int>> __state)
        {
            __state = new List<KeyValuePair<ItemDrop.ItemData, int>>();
            if (!(__args[0] is Inventory inv)) return;
            foreach (var i in inv.GetAllItems())
            {
                if (Key(i) == "") continue;
                __state.Add(new KeyValuePair<ItemDrop.ItemData, int>(i, i.m_variant));
                i.m_variant = 1000 + 10 * ((SpiceEffects.For(Spices(i))?.Index ?? -1) + 1) + Glaze(i) + 1;
            }
        }

        private static void AfterSort(List<KeyValuePair<ItemDrop.ItemData, int>> __state)
        {
            if (__state != null) foreach (var kv in __state) kv.Key.m_variant = kv.Value;
        }

        private static bool BeforeTake(object[] __args, ref int __result)
        {
            if (Key(__args[1] as ItemDrop.ItemData) == "") return true;
            __result = 0;
            return false;
        }

        // ---------------------------------------------------------------- Essen
        private static Player owner;
        private static readonly Dictionary<string, string> eaten = new Dictionary<string, string>(); // Essen (m_shared.m_name) -> Wuerzung
        private static float nextUpdate;

        [HarmonyPatch(typeof(Player), "EatFood")]
        private static class EatPatch
        {
            private static void Prefix(ItemDrop.ItemData item, out string __state) => __state = Key(item);

            private static void Postfix(Player __instance, ItemDrop.ItemData item, bool __result, string __state)
            {
                if (!__result || __instance != Player.m_localPlayer) return;
                LoadEaten(__instance);
                string name = item.m_shared.m_name;
                if (__state == "") eaten.Remove(name);
                else
                {
                    eaten[name] = __state;
                    var fx = SpiceEffects.For(Parse(__state));
                    if (Enabled.Value && fx != null && fx.B >= 0)
                    {
                        if (fx.Id == "K10")
                            foreach (var f in __instance.GetFoods()) if (f.m_item.m_shared.m_name == name) f.m_time *= 1.15f;
                        Discover(__instance, fx);
                    }
                }
                Refresh(__instance);
            }
        }

        [HarmonyPatch(typeof(Player), "UpdateFood")]
        private static class UpdatePatch
        {
            private static void Postfix(Player __instance, bool forceUpdate)
            {
                if (forceUpdate || __instance != Player.m_localPlayer || Time.time < nextUpdate) return;
                nextUpdate = Time.time + 1f;
                Refresh(__instance);
            }
        }

        private static void LoadEaten(Player p)
        {
            if (owner == p) return;
            owner = p;
            eaten.Clear();
            if (!p.m_customData.TryGetValue(FoodKey, out var s)) return;
            foreach (var part in s.Split(';'))
            {
                int i = part.LastIndexOf('=');
                if (i > 0 && Valid(part.Substring(i + 1))) eaten[part.Substring(0, i)] = part.Substring(i + 1);
            }
        }

        private static void Refresh(Player p)
        {
            if (p.IsDead()) return;
            LoadEaten(p);
            var time = new Dictionary<SpiceEffects.Fx, float>();
            var names = new HashSet<string>();
            void Count(SpiceEffects.Fx fx, float left) { if (fx != null && (!time.TryGetValue(fx, out var t) || t < left)) time[fx] = left; }
            foreach (var f in p.GetFoods())
            {
                string name = f.m_item.m_shared.m_name;
                names.Add(name);
                if (!eaten.TryGetValue(name, out var key)) key = "";
                if (Key(f.m_item) != key)
                {
                    // Nach dem Laden kennt das Spiel nur noch das Grundgericht: fuer die Anzeige wieder wuerzen (Kopie, nie die Vorlage)
                    f.m_item = f.m_item.Clone();
                    Write(f.m_item, Parse(key));
                    WriteGlaze(f.m_item, ParseGlaze(key));
                }
                if (Enabled.Value) Count(SpiceEffects.For(Parse(key)), f.m_time);
                if (GlazeOn.Value) Count(SpiceEffects.ForGlaze(ParseGlaze(key)), f.m_time);

            }
            foreach (var gone in eaten.Keys.Where(k => !names.Contains(k)).ToList()) eaten.Remove(gone);
            if (eaten.Count == 0) p.m_customData.Remove(FoodKey);
            else p.m_customData[FoodKey] = string.Join(";", eaten.Select(kv => kv.Key + "=" + kv.Value));
            SpiceEffects.Apply(p, time);
        }

        // ---------------------------------------------------------------- Entdecken
        internal static bool Known(Player p, SpiceEffects.Fx fx) =>
            fx.B < 0 || (p != null && p.m_customData.TryGetValue(FoundKey, out var s) && s.Split(',').Contains(fx.Id));

        private static void Discover(Player p, SpiceEffects.Fx fx)
        {
            if (Known(p, fx)) return;
            p.m_customData[FoundKey] = p.m_customData.TryGetValue(FoundKey, out var s) && s.Length > 0 ? s + "," + fx.Id : fx.Id;
            p.Message(MessageHud.MessageType.TopLeft, "$hh_blend_found: " + fx.NameToken + "!", 0, SpiceIcons.ForEffect(fx));
        }

        // ---------------------------------------------------------------- Anzeige
        [HarmonyPatch(typeof(ItemDrop.ItemData), "GetTooltip", typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool))]
        private static class TooltipPatch
        {
            private static void Postfix(ItemDrop.ItemData item, ref string __result)
            {
                var l = Spices(item);
                int glaze = Glaze(item);
                if (glaze >= 0) __result += "\n\n$hh_glazed: <color=orange>" + SpiceEffects.HoneyToken(glaze) + "</color>\n" + SpiceEffects.ForGlaze(glaze).DescToken;
                if (l.Count == 0) return;
                var fx = SpiceEffects.For(l);
                __result += "\n\n$hh_seasoned: <color=orange>" + string.Join(" + ", l.Select(i => "$hh_spice_" + Herbs.All[i].Id.ToLowerInvariant())) + "</color>\n";
                if (!Known(Player.m_localPlayer, fx)) __result += "<color=yellow>$hh_blend_unknown</color>";
                else __result += (fx.B < 0 ? "" : "<color=yellow>" + fx.NameToken + "</color>: ") + fx.DescToken;
            }
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), "GetIcon")]
        private static class IconPatch
        {
            private static void Postfix(ItemDrop.ItemData __instance, ref Sprite __result)
            {
                var d = __instance.m_customData;
                if (d == null || d.Count == 0 || !ShowOnIcon.Value || !(d.ContainsKey(Key1) || d.ContainsKey(GlazeKey))) return;
                var l = Spices(__instance);
                int g = Glaze(__instance);
                if (l.Count > 0 || g >= 0) __result = SpiceIcons.ForFood(__result, l, g, KeyOf(l, g));
            }
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            de["hh_seasoned"] = "Gewürzt"; en["hh_seasoned"] = "Seasoned";
            de["hh_glazed"] = "Glasiert"; en["hh_glazed"] = "Glazed";
            de["hh_glaze_full"] = "Schon mit Honig glasiert"; en["hh_glaze_full"] = "Already glazed with honey";
            de["hh_season_same"] = "Dieses Gewürz ist schon dran"; en["hh_season_same"] = "Already seasoned with this spice";
            de["hh_season_full"] = "Schon genug gewürzt"; en["hh_season_full"] = "Already seasoned enough";
            de["hh_season_noroom"] = "Kein Platz zum Teilen des Stapels"; en["hh_season_noroom"] = "No room to split the stack";
            de["hh_blend_unknown"] = "??? – probier es aus"; en["hh_blend_unknown"] = "??? – try it";
            de["hh_blend_found"] = "Neue Würzmischung entdeckt"; en["hh_blend_found"] = "New spice blend discovered";
        }
    }

    internal class FxCommand : ConsoleCommand
    {
        public override string Name => "hh_fx";
        public override string Help => "Herbs & Hives: Effekt 10 Minuten testen, z. B. hh_fx K13 (E1-E9, K1-K36, G1-G8), hh_fx off beendet";
        public override bool IsCheat => true;
        public override List<string> CommandOptionList() => SpiceEffects.All.Select(f => f.Id).Concat(new[] { "off" }).ToList();
        public override void Run(string[] args)
        {
            var fx = args.Length > 0 ? SpiceEffects.Get(args[0]) : null;
            SpiceEffects.SetDebug(fx);
            Console.instance.Print(fx == null ? "Herbs & Hives: kein Test-Effekt" : fx.Id + " " + Localization.instance.Localize(fx.NameToken + ": " + fx.DescToken));
        }
    }
}
