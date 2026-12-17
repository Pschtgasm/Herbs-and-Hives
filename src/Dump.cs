using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Jotunn.Entities;
using UnityEngine;

namespace HerbsAndHives
{
    // Entwickler-Werkzeug: schreibt alle Vanilla-Gerichte mit Werten, Rezepten und Kochstellen
    // sowie die Felder der Spielklassen, die das Konzept braucht, nach BepInEx/HerbsAndHives_dump.txt.
    internal static class Dump
    {
        private static bool done;

        // Klassen, deren Felder und Methoden fuer die geplanten Effekte gebraucht werden
        private static readonly string[] Types = {
            "SE_Stats", "SE_Rested", "StatusEffect", "Ship", "Tameable", "Pickable", "Beehive", "Minimap",
            "Fish", "FishingFloat", "CookingStation", "CraftingStation", "StationExtension", "Trader",
            "Container", "Plant", "BaseAI", "MonsterAI", "Attack", "ItemDrop+ItemData", "ItemDrop+ItemData+SharedData",
            "InventoryGrid", "InventoryGui", "Player", "Humanoid", "Character", "EnvMan", "SE_Wet"
        };

        [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
        private static class SpawnPatch
        {
            private static void Postfix(Player __instance)
            {
                if (done || __instance != Player.m_localPlayer || !HerbsAndHives.DumpOnSpawn.Value) return;
                Run();
            }
        }

        internal static string Run()
        {
            done = true;
            var path = Path.Combine(BepInEx.Paths.BepInExRootPath, "HerbsAndHives_dump.txt");
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Herbs & Hives dump " + HerbsAndHives.Version + "  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                sb.AppendLine("Valheim " + Version.GetVersionString());
                Foods(sb);
                Recipes(sb);
                Cooking(sb);
                Pieces(sb);
                Materials(sb);
                Traders(sb);
                Fields(sb);
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                HerbsAndHives.Log("Dump geschrieben: " + path);
                return path;
            }
            catch (Exception e)
            {
                HerbsAndHives.Warn("Dump fehlgeschlagen: " + e);
                return "Fehler: " + e.Message;
            }
        }

        private static string L(string token) => Localization.instance != null ? Localization.instance.Localize(token) : token;
        private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static IEnumerable<ItemDrop> AllItems() =>
            ObjectDB.instance.m_items.Where(g => g != null).Select(g => g.GetComponent<ItemDrop>()).Where(d => d != null);

        private static bool IsFood(ItemDrop d)
        {
            var s = d.m_itemData.m_shared;
            return s.m_food > 0 || s.m_foodStamina > 0 || s.m_foodEitr > 0;
        }

        private static void Foods(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## FOOD (Prefab | Name | HP | Stamina | Eitr | Regen | Dauer s | Stapel | Gewicht | Statuseffekt)");
            foreach (var d in AllItems().Where(IsFood).OrderBy(d => d.m_itemData.m_shared.m_food + d.m_itemData.m_shared.m_foodStamina))
            {
                var s = d.m_itemData.m_shared;
                sb.AppendLine(string.Join(" | ", d.gameObject.name, L(s.m_name), F(s.m_food), F(s.m_foodStamina), F(s.m_foodEitr),
                    F(s.m_foodRegen), F(s.m_foodBurnTime), s.m_maxStackSize.ToString(), F(s.m_weight),
                    s.m_consumeStatusEffect != null ? s.m_consumeStatusEffect.name : "-"));
            }
        }

        private static string Res(Piece.Requirement[] reqs) =>
            reqs == null ? "" : string.Join(", ", reqs.Where(r => r.m_resItem != null).Select(r => r.m_resItem.gameObject.name + ":" + r.m_amount));

        private static void Recipes(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## FOOD RECIPES (Ergebnis | Menge | Station | Stufe | Zutaten | aktiv)");
            foreach (var r in ObjectDB.instance.m_recipes.Where(r => r != null && r.m_item != null && IsFood(r.m_item)).OrderBy(r => r.m_minStationLevel))
                sb.AppendLine(string.Join(" | ", r.m_item.gameObject.name, r.m_amount.ToString(),
                    r.m_craftingStation != null ? r.m_craftingStation.name : "-", r.m_minStationLevel.ToString(), Res(r.m_resources), r.m_enabled.ToString()));

            // Rohlinge fuer den Ofen u. a. (Ergebnis kein Essen, aber Zutaten aus der Kueche)
            sb.AppendLine().AppendLine("## CAULDRON RECIPES ALL (Ergebnis | Menge | Stufe | Zutaten)");
            foreach (var r in ObjectDB.instance.m_recipes.Where(r => r != null && r.m_item != null && r.m_craftingStation != null && r.m_craftingStation.name == "piece_cauldron").OrderBy(r => r.m_minStationLevel))
                sb.AppendLine(string.Join(" | ", r.m_item.gameObject.name, r.m_amount.ToString(), r.m_minStationLevel.ToString(), Res(r.m_resources)));
        }

        private static IEnumerable<GameObject> Prefabs() => ZNetScene.instance.m_prefabs.Where(p => p != null);

        private static void Cooking(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## COOKING STATIONS (Station | roh -> fertig | Zeit s)");
            foreach (var p in Prefabs())
            {
                var cs = p.GetComponent<CookingStation>();
                if (cs == null) continue;
                foreach (var c in cs.m_conversion)
                    sb.AppendLine(string.Join(" | ", p.name, (c.m_from ? c.m_from.gameObject.name : "?") + " -> " + (c.m_to ? c.m_to.gameObject.name : "?"), F(c.m_cookTime)));
            }
        }

        private static void Pieces(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## STATION EXTENSIONS (Erweiterung | fuer Station | Kosten)");
            foreach (var p in Prefabs())
            {
                var ext = p.GetComponent<StationExtension>();
                if (ext == null) continue;
                var piece = p.GetComponent<Piece>();
                sb.AppendLine(string.Join(" | ", p.name, ext.m_craftingStation ? ext.m_craftingStation.name : "?", piece ? Res(piece.m_resources) : ""));
            }
            sb.AppendLine().AppendLine("## BEEHIVES (Prefab | Honig | max | s je Einheit | Biome | Kosten)");
            foreach (var p in Prefabs())
            {
                var bh = p.GetComponent<Beehive>();
                if (bh == null) continue;
                var piece = p.GetComponent<Piece>();
                sb.AppendLine(string.Join(" | ", p.name, bh.m_honeyItem ? bh.m_honeyItem.gameObject.name : "?", bh.m_maxHoney.ToString(),
                    F(bh.m_secPerUnit), bh.m_biome.ToString(), piece ? Res(piece.m_resources) : ""));
            }
        }

        private static void Materials(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## MATERIALS (Prefab | Name)  - fuer Baukosten, z. B. Torfhuegel im Hohen Norden");
            foreach (var d in AllItems().Where(d => d.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Material).OrderBy(d => d.gameObject.name))
                sb.AppendLine(d.gameObject.name + " | " + L(d.m_itemData.m_shared.m_name));
        }

        private static void Traders(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("## TRADERS (Haendler | Item | Preis | Menge | globaler Schluessel)");
            foreach (var p in Prefabs())
            {
                var t = p.GetComponent<Trader>();
                if (t == null) continue;
                foreach (var i in t.m_items)
                    sb.AppendLine(string.Join(" | ", p.name, i.m_prefab ? i.m_prefab.gameObject.name : "?", i.m_price.ToString(), i.m_stack.ToString(), i.m_requiredGlobalKey));
            }
        }

        private static void Fields(StringBuilder sb)
        {
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            var asm = typeof(Player).Assembly;
            foreach (var name in Types)
            {
                var t = asm.GetType(name);
                sb.AppendLine().AppendLine("## TYPE " + name + (t == null ? "  (nicht gefunden)" : ""));
                if (t == null) continue;
                foreach (var f in t.GetFields(all).OrderBy(f => f.Name))
                    sb.AppendLine("  F " + f.FieldType.Name + " " + f.Name);
                foreach (var m in t.GetMethods(all).Where(m => !m.IsSpecialName).OrderBy(m => m.Name))
                    sb.AppendLine("  M " + m.Name + "(" + string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name)) + ")");
            }
        }
    }

    internal class DumpCommand : ConsoleCommand
    {
        public override string Name => "hh_dump";
        public override string Help => "Herbs & Hives: schreibt Essen, Rezepte und Spielfelder nach BepInEx/HerbsAndHives_dump.txt";
        public override void Run(string[] args)
        {
            Console.instance.Print("Herbs & Hives dump: " + Dump.Run());
        }
    }
}
