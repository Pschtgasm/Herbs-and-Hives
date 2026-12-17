using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;

namespace HerbsAndHives
{
    /// <summary>Wuerzbuch im Vanilla-Kompendium: Gewuerze, Mischungen, Honig. Die Seiten werden bei jedem Oeffnen neu erzeugt
    /// und nicht gespeichert. Bekannte Kraeuter und Honigsorten kennt das Spiel selbst (bekannte Materialien),
    /// entdeckte Mischungen stehen in hh_found (siehe Seasoning).</summary>
    internal static class SpiceBook
    {
        internal static ConfigEntry<bool> Enabled;
        internal static bool ShowAll; // nur zum Testen (hh_book), wird nicht gespeichert

        internal static void BindConfig(ConfigFile cfg) =>
            Enabled = cfg.Bind("4 - Spices", "SpiceBook", true, "Show the spice book (spices, blends, honey) in the compendium.");

        private static string L(string token) => Localization.instance.Localize("$" + token);
        private static string Spice(int i) => L("hh_spice_" + Herbs.All[i].Id.ToLowerInvariant());

        // ---------------------------------------------------------------- Was ist bekannt?
        private static bool SpiceKnown(Player p, int i)
        {
            string id = Herbs.All[i].Id.ToLowerInvariant();
            return ShowAll || p.IsMaterialKnown("$hh_herb_" + id) || p.IsMaterialKnown("$hh_spice_" + id);
        }

        private static bool HoneyKnown(Player p, string sharedName) => ShowAll || p.IsMaterialKnown(sharedName);
        private static string HoneyToken(Bees.BeeSpec b) => "$" + b.HoneyId.ToLowerInvariant();

        // ---------------------------------------------------------------- Seiten
        private static TextsDialog.TextInfo Page(string topic, int have, int all, string text) =>
            new TextsDialog.TextInfo(L("hh_book") + ": " + L(topic) + " (" + have + "/" + all + ")", text);

        private static string Title(string s) => "<color=orange>" + s + "</color>\n";
        private static string Head(string s) => "<color=yellow>" + s + "</color>\n\n";

        private static TextsDialog.TextInfo SpicePage(Player p)
        {
            var sb = new StringBuilder(L("hh_book_spices_intro") + "\n\n");
            int have = 0;
            for (int i = 0; i < Herbs.All.Length; i++)
            {
                string id = Herbs.All[i].Id.ToLowerInvariant(), biome = L("hh_book_biome_" + id);
                if (SpiceKnown(p, i))
                {
                    have++;
                    sb.Append(Title(Spice(i))).Append(L("hh_herb_" + id)).Append(" – ").Append(biome).Append('\n')
                      .Append(L("hh_fx_e" + (i + 1) + "_desc")).Append("\n\n");
                }
                else sb.Append(Title("???")).Append(L("hh_book_grows")).Append(": ").Append(biome).Append("\n\n");
            }
            return Page("hh_book_spices", have, Herbs.All.Length, sb.ToString());
        }

        private static TextsDialog.TextInfo BlendPage(Player p)
        {
            var blends = SpiceEffects.All.Where(f => f.B >= 0).ToList();
            var found = blends.Where(f => ShowAll || Seasoning.Known(p, f)).ToList();
            var open = blends.Except(found).ToList();
            var both = open.Where(f => SpiceKnown(p, f.A) && SpiceKnown(p, f.B)).ToList();
            var one = open.Where(f => SpiceKnown(p, f.A) != SpiceKnown(p, f.B)).GroupBy(f => SpiceKnown(p, f.A) ? f.A : f.B).OrderBy(g => g.Key).ToList();
            int none = open.Count - both.Count - one.Sum(g => g.Count());

            var sb = new StringBuilder(L("hh_book_blends_intro") + "\n\n");
            if (found.Count > 0)
            {
                sb.Append(Head(L("hh_book_found")));
                foreach (var f in found)
                    sb.Append(Title(L(f.NameToken.Substring(1)))).Append(Spice(f.A)).Append(" + ").Append(Spice(f.B)).Append('\n')
                      .Append(L(f.DescToken.Substring(1))).Append("\n\n");
            }
            if (both.Count > 0)
            {
                sb.Append(Head(L("hh_book_try")));
                foreach (var f in both) sb.Append("??? – ").Append(Spice(f.A)).Append(" + ").Append(Spice(f.B)).Append('\n');
                sb.Append('\n');
            }
            if (one.Count > 0 || none > 0)
            {
                sb.Append(Head(L("hh_book_missing")));
                foreach (var g in one) sb.Append("??? – ").Append(Spice(g.Key)).Append(" + ? (").Append(g.Count()).Append("×)\n");
                if (none > 0) sb.Append("??? (").Append(none).Append("×)\n");
            }
            return Page("hh_book_blends", found.Count, blends.Count, sb.ToString());
        }

        private static string GlazeLine(int glaze) => L("hh_book_glaze") + ": " + L(SpiceEffects.ForGlaze(glaze).DescToken.Substring(1));

        private static TextsDialog.TextInfo HoneyPage(Player p)
        {
            var sb = new StringBuilder(L("hh_book_honey_intro") + "\n\n");
            int have = 0;
            if (HoneyKnown(p, "$item_honey"))
            {
                have++;
                sb.Append(Title(L("item_honey"))).Append(L("hh_book_clover")).Append('\n').Append(GlazeLine(0)).Append("\n\n");
            }
            else sb.Append(Title("???")).Append(L("hh_book_clover_hint")).Append("\n\n");
            for (int i = 0; i < Bees.All.Length; i++)
            {
                var b = Bees.All[i];
                string biome = L("hh_book_biome_" + b.HoneyId.ToLowerInvariant());
                if (HoneyKnown(p, HoneyToken(b)))
                {
                    have++;
                    sb.Append(Title(L(b.HoneyId.ToLowerInvariant()))).Append(L("hh_book_bee_" + b.HoneyId.ToLowerInvariant())).Append(" – ").Append(biome).Append('\n')
                      .Append(L("hh_book_raw")).Append(": ").Append(b.Food).Append(' ').Append(L("item_food_health")).Append(", ")
                      .Append(b.Stamina).Append(' ').Append(L("item_food_stamina")).Append('\n').Append(GlazeLine(i + 1)).Append("\n\n");
                }
                else sb.Append(Title("???")).Append(L("hh_book_bees")).Append(": ").Append(biome).Append("\n\n");
            }
            return Page("hh_book_honey", have, Bees.All.Length + 1, sb.ToString());
        }

        [HarmonyPatch(typeof(TextsDialog), "AddLog")]
        private static class CompendiumPatch
        {
            private static void Postfix(List<TextsDialog.TextInfo> ___m_texts)
            {
                var p = Player.m_localPlayer;
                if (!Enabled.Value || p == null) return;
                try
                {
                    var pages = new List<TextsDialog.TextInfo>();
                    if (Herbs.Enabled.Value) pages.Add(SpicePage(p));
                    if (Herbs.Enabled.Value && Seasoning.Enabled.Value) pages.Add(BlendPage(p));
                    if (Bees.Enabled.Value) pages.Add(HoneyPage(p));
                    ___m_texts.InsertRange(Math.Min(1, ___m_texts.Count), pages); // gleich nach dem Nachrichtenlogbuch
                }
                catch (Exception e) { HerbsAndHives.Warn("Würzbuch: " + e); }
            }
        }

        // ---------------------------------------------------------------- Meldung bei neuen Kraeutern und Honigsorten
        [HarmonyPatch(typeof(Player), "AddKnownItem")]
        private static class NewEntryPatch
        {
            private static void Prefix(Player __instance, ItemDrop.ItemData item, out bool __state)
            {
                __state = false;
                if (!Enabled.Value || __instance != Player.m_localPlayer || item?.m_shared == null) return;
                string name = item.m_shared.m_name;
                if (string.IsNullOrEmpty(name) || !name.StartsWith("$hh_") || __instance.IsMaterialKnown(name)) return;
                int i = Array.FindIndex(Herbs.All, h => { string id = h.Id.ToLowerInvariant(); return name == "$hh_herb_" + id || name == "$hh_spice_" + id; });
                // Kraut und Gewuerz teilen sich einen Eintrag: nur beim ersten von beiden melden
                __state = i >= 0 ? !SpiceKnown(__instance, i) : Bees.All.Any(b => HoneyToken(b) == name);
            }

            private static void Postfix(Player __instance, ItemDrop.ItemData item, bool __state)
            {
                if (__state) __instance.Message(MessageHud.MessageType.TopLeft, "$hh_book_new: " + item.m_shared.m_name, 0, item.GetIcon());
            }
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            void T(string key, string d, string e) { de[key] = d; en[key] = e; }
            T("hh_book", "Würzbuch", "Spice book");
            T("hh_book_spices", "Gewürze", "Spices");
            T("hh_book_blends", "Mischungen", "Blends");
            T("hh_book_honey", "Honig", "Honey");
            T("hh_book_new", "Neuer Eintrag im Würzbuch", "New spice book entry");
            T("hh_book_spices_intro", "Kräuter werden an der Gewürzmühle neben dem Kessel zu Gewürz gemahlen. Zieh ein Gewürz im Inventar auf ein Essen, um es zu würzen.",
                "Herbs are ground into spices at the spice mill next to the cauldron. Drag a spice onto food in the inventory to season it.");
            T("hh_book_blends_intro", "Zwei verschiedene Gewürze auf einem Essen ergeben eine Mischung mit eigenem Effekt. Iss sie, um sie zu entdecken.",
                "Two different spices on one food make a blend with its own effect. Eat it to discover it.");
            T("hh_book_honey_intro", "Jede Bienenart macht ihren eigenen Honig. Für ihre Unterkunft brauchst du eine Königin der Art. Zieh Honig im Inventar auf ein Essen, um es zu glasieren. Das geht zusätzlich zu den Gewürzen.",
                "Every kind of bee makes its own honey. To build their home you need a queen of that kind. Drag honey onto food in the inventory to glaze it. This works on top of the spices.");
            T("hh_book_grows", "wächst hier", "grows here");
            T("hh_book_bees", "Bienen aus", "Bees from");
            T("hh_book_raw", "roh gegessen", "eaten raw");
            T("hh_book_glaze", "als Glasur", "as a glaze");
            T("hh_book_found", "Entdeckt", "Discovered");
            T("hh_book_try", "Zum Ausprobieren: beide Gewürze kennst du schon", "Try these: you know both spices");
            T("hh_book_missing", "Hier fehlen dir noch Gewürze", "You are still missing spices for these");
            T("hh_book_clover", "Kleehonig aus dem normalen Bienenstock – Wiese", "Clover honey from the normal beehive – Meadows");
            T("hh_book_clover_hint", "Bienen aus: Wiese", "Bees from: Meadows");
            foreach (var h in Herbs.All) T("hh_book_biome_" + h.Id.ToLowerInvariant(), h.BiomeDe, h.BiomeEn);
            foreach (var b in Bees.All)
            {
                T("hh_book_biome_" + b.HoneyId.ToLowerInvariant(), b.BiomeDe, b.BiomeEn);
                T("hh_book_bee_" + b.HoneyId.ToLowerInvariant(), b.BeeDe, b.BeeEn);
            }
        }
    }

    internal class BookCommand : ConsoleCommand
    {
        public override string Name => "hh_book";
        public override string Help => "Herbs & Hives: Würzbuch zum Testen komplett anzeigen, nochmal eingeben zum Beenden (wird nicht gespeichert)";
        public override bool IsCheat => true;
        public override void Run(string[] args)
        {
            SpiceBook.ShowAll = !SpiceBook.ShowAll;
            Console.instance.Print("Herbs & Hives: Würzbuch " + (SpiceBook.ShowAll ? "zeigt alles" : "zeigt wieder nur Entdecktes"));
        }
    }
}
