using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Ableger: An einer eigenen Unterkunft mit Pollen und Honig der Art (schneller mit Gelée royale) eine neue Koenigin ziehen.
    /// Am Bienenstock: hh_split_start = Beginn (Ticks), hh_split_sec = Dauer, hh_split_pollen/_honey/_jelly = bezahlte Zutaten.
    /// Bis die Koenigin schluepft, gibt es keinen neuen Honig.</summary>
    internal static class Splits
    {
        private const string StartKey = "hh_split_start", SecKey = "hh_split_sec", PollenKey = "hh_split_pollen", HoneyKey = "hh_split_honey", JellyKey = "hh_split_jelly";
        private const string JellyId = "RoyalJelly";

        internal static ConfigEntry<bool> Enabled, SimpleEnabled;
        internal static ConfigEntry<int> SimplePollen, SimpleHoney, JellyPollen, JellyHoney, JellyAmount, TwinChance;
        internal static ConfigEntry<float> SimpleDays, JellyDays;

        internal static void BindConfig(ConfigFile cfg)
        {
            const string s = "6 - Bees";
            var amount = new AcceptableValueRange<int>(0, 100);
            var days = new AcceptableValueRange<float>(0.01f, 100f);
            Enabled = cfg.Bind(s, "SplitEnabled", true, "Split a colony at one of the new hives (Shift + E) to raise a new queen of the same species. No new honey until she hatches.");
            SimpleEnabled = cfg.Bind(s, "SplitSimpleEnabled", true, "Allow splitting without royal jelly.");
            SimplePollen = cfg.Bind(s, "SplitPollen", 10, new ConfigDescription("Pollen needed without royal jelly.", amount));
            SimpleHoney = cfg.Bind(s, "SplitHoney", 5, new ConfigDescription("Honey of the species needed without royal jelly.", amount));
            SimpleDays = cfg.Bind(s, "SplitDays", 4f, new ConfigDescription("In-game days until the queen hatches without royal jelly.", days));
            JellyAmount = cfg.Bind(s, "SplitJelly", 1, new ConfigDescription("Royal jelly needed for the fast way. It is used automatically if you carry enough of everything.", new AcceptableValueRange<int>(1, 100)));
            JellyPollen = cfg.Bind(s, "SplitJellyPollen", 5, new ConfigDescription("Pollen needed with royal jelly.", amount));
            JellyHoney = cfg.Bind(s, "SplitJellyHoney", 3, new ConfigDescription("Honey of the species needed with royal jelly.", amount));
            JellyDays = cfg.Bind(s, "SplitJellyDays", 2f, new ConfigDescription("In-game days until the queen hatches with royal jelly.", days));
            TwinChance = cfg.Bind(s, "SplitTwinChance_Skep", 10, new ConfigDescription("Chance in percent for a second queen from a straw skep (heath bees like to swarm).", amount));
        }

        // ---------------------------------------------------------------- Zustand
        internal static Bees.BeeSpec SpecOf(Beehive hive)
        {
            var n = Utils.GetPrefabName(hive.gameObject);
            return n.StartsWith("HH_Hive") ? Bees.All.FirstOrDefault(b => n == "HH_Hive" + b.Id) : null;
        }

        private static ZNetView View(Beehive hive)
        {
            var v = hive.GetComponent<ZNetView>();
            return v != null && v.IsValid() ? v : null;
        }

        internal static bool Running(ZDO zdo) => zdo.GetLong(StartKey, 0L) != 0L;

        private static long EndTicks(ZDO zdo) => zdo.GetLong(StartKey, 0L) + (long)(zdo.GetFloat(SecKey, 0f) * (double)TimeSpan.TicksPerSecond);

        /// <summary>Sekunden bis zum Schluepfen, 0 = fertig.</summary>
        internal static double Left(ZDO zdo) => Math.Max(0.0, (EndTicks(zdo) - ZNet.instance.GetTime().Ticks) / (double)TimeSpan.TicksPerSecond);

        internal static bool Ready(ZDO zdo) => Running(zdo) && Left(zdo) <= 0.0;

        private static float DayLength => EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 0 ? EnvMan.instance.m_dayLengthSec : 1800f;

        internal static string TimeText(double sec)
        {
            double d = Math.Round(sec / DayLength, 1);
            if (d >= 1.0) return d.ToString("0.#") + (d == 1.0 ? " $hh_split_day" : " $hh_split_days");
            int min = Math.Max(1, (int)Math.Ceiling(sec / 60.0));
            return min + (min == 1 ? " $hh_split_minute" : " $hh_split_minutes");
        }

        // ---------------------------------------------------------------- Zutaten
        private class Way { public int Pollen, Honey, Jelly; public float Days; }

        private static Way Simple => new Way { Pollen = SimplePollen.Value, Honey = SimpleHoney.Value, Days = SimpleDays.Value };
        private static Way WithJelly => new Way { Pollen = JellyPollen.Value, Honey = JellyHoney.Value, Jelly = JellyAmount.Value, Days = JellyDays.Value };

        private static string NameOf(string prefab) => PrefabManager.Instance.GetPrefab(prefab)?.GetComponent<ItemDrop>()?.m_itemData.m_shared.m_name ?? prefab;

        private static IEnumerable<KeyValuePair<string, int>> Cost(Way w, Bees.BeeSpec b)
        {
            if (w.Pollen > 0) yield return new KeyValuePair<string, int>(NameOf(Pollen.PollenId), w.Pollen);
            if (w.Honey > 0) yield return new KeyValuePair<string, int>(NameOf(b.HoneyId), w.Honey);
            if (w.Jelly > 0) yield return new KeyValuePair<string, int>(NameOf(JellyId), w.Jelly);
        }

        private static bool Has(Inventory inv, Way w, Bees.BeeSpec b) => Cost(w, b).All(c => inv.CountItems(c.Key) >= c.Value);

        /// <summary>Mit Gelée royale, wenn dafuer alles da ist. Sonst der einfache Weg (falls erlaubt).</summary>
        private static Way Choose(Inventory inv, Bees.BeeSpec b)
        {
            if (Has(inv, WithJelly, b) || !SimpleEnabled.Value) return WithJelly;
            if (Has(inv, Simple, b)) return Simple;
            return inv.CountItems(NameOf(JellyId)) >= JellyAmount.Value ? WithJelly : Simple;
        }

        // ---------------------------------------------------------------- Bedienen
        /// <summary>Haengt bewusst vor Beehive.Interact: Mods mit Massenernte (z. B. All in One QoL) wuerden sonst auch
        /// beim Ansetzen oder Entnehmen alle Nachbarstoecke ernten.</summary>
        [HarmonyPatch(typeof(Player), "Interact")]
        private static class InteractPatch
        {
            private static bool Prefix(Player __instance, GameObject go, bool hold, bool alt)
            {
                if (go == null || __instance != Player.m_localPlayer) return true;
                var hive = go.GetComponentInParent<Beehive>();
                var b = hive != null ? SpecOf(hive) : null;
                var view = b != null ? View(hive) : null;
                if (view == null) return true;
                bool ready = Ready(view.GetZDO());
                if (!ready && (!alt || !Enabled.Value)) return true; // normal ernten
                if (hold || __instance.InAttack() || __instance.InDodge()) return false;
                if (!PrivateArea.CheckAccess(hive.transform.position)) return false;
                if (ready) view.InvokeRPC("HH_SplitTake");
                else if (Running(view.GetZDO())) __instance.Message(MessageHud.MessageType.Center, "$hh_split_wait " + TimeText(Left(view.GetZDO())));
                else Start(__instance, view, b);
                return false;
            }
        }

        private static void Start(Player p, ZNetView view, Bees.BeeSpec b)
        {
            var inv = p.GetInventory();
            var way = Choose(inv, b);
            if (!Has(inv, way, b))
            {
                var missing = Cost(way, b).Where(c => inv.CountItems(c.Key) < c.Value).Select(c => (c.Value - inv.CountItems(c.Key)) + " " + c.Key);
                p.Message(MessageHud.MessageType.Center, "$hh_split_missing: " + string.Join(", ", missing));
                return;
            }
            foreach (var c in Cost(way, b)) inv.RemoveItem(c.Key, c.Value);
            float sec = way.Days * DayLength;
            view.InvokeRPC("HH_SplitStart", sec, way.Pollen, way.Honey, way.Jelly);
            p.Message(MessageHud.MessageType.Center, "$hh_split_started " + TimeText(sec));
        }

        [HarmonyPatch(typeof(Beehive), "Awake")]
        private static class AwakePatch
        {
            private static void Postfix(Beehive __instance)
            {
                var hive = __instance;
                var b = SpecOf(hive);
                var view = b != null ? hive.GetComponent<ZNetView>() : null;
                if (view == null || view.GetZDO() == null) return; // Bau-Vorschau
                view.Register("HH_SplitStart", (long sender, float sec, int pollen, int honey, int jelly) =>
                {
                    if (!view.IsOwner()) return;
                    var zdo = view.GetZDO();
                    if (Running(zdo)) { Refund(hive, b, pollen, honey, jelly); return; } // zwei Spieler gleichzeitig
                    zdo.Set(StartKey, ZNet.instance.GetTime().Ticks);
                    zdo.Set(SecKey, sec);
                    zdo.Set(PollenKey, pollen); zdo.Set(HoneyKey, honey); zdo.Set(JellyKey, jelly);
                });
                view.Register("HH_SplitTake", (long sender) =>
                {
                    if (!view.IsOwner() || !Ready(view.GetZDO())) return;
                    GiveQueen(hive, b);
                    view.GetZDO().Set(StartKey, 0L);
                });
                var wear = hive.GetComponent<WearNTear>();
                if (wear != null) wear.m_onDestroyed = (Action)Delegate.Combine(wear.m_onDestroyed, new Action(() => OnDestroyed(hive, view, b)));
            }
        }

        /// <summary>Abgerissen oder zerstoert: fertige Koenigin oder die Zutaten fallen heraus.</summary>
        private static void OnDestroyed(Beehive hive, ZNetView view, Bees.BeeSpec b)
        {
            if (!view.IsValid() || !view.IsOwner()) return;
            var zdo = view.GetZDO();
            if (!Running(zdo)) return;
            if (Ready(zdo)) GiveQueen(hive, b);
            else Refund(hive, b, zdo.GetInt(PollenKey), zdo.GetInt(HoneyKey), zdo.GetInt(JellyKey));
            zdo.Set(StartKey, 0L);
        }

        private static void GiveQueen(Beehive hive, Bees.BeeSpec b)
        {
            hive.m_spawnEffect.Create(hive.m_spawnPoint.position, Quaternion.identity);
            bool twin = b.Id == "Skep" && UnityEngine.Random.value * 100f < TwinChance.Value;
            Drop(hive, b.QueenId, twin ? 2 : 1);
        }

        private static void Refund(Beehive hive, Bees.BeeSpec b, int pollen, int honey, int jelly)
        {
            Drop(hive, Pollen.PollenId, pollen); Drop(hive, b.HoneyId, honey); Drop(hive, JellyId, jelly);
        }

        private static void Drop(Beehive hive, string id, int amount)
        {
            var prefab = amount > 0 ? PrefabManager.Instance.GetPrefab(id) : null;
            if (prefab == null) return;
            var off = UnityEngine.Random.insideUnitCircle * 0.2f;
            UnityEngine.Object.Instantiate(prefab, hive.m_spawnPoint.position + new Vector3(off.x, 0.3f, off.y), Quaternion.identity).GetComponent<ItemDrop>()?.SetStack(amount);
        }

        // ---------------------------------------------------------------- Kein Honig bis zum Schluepfen
        [HarmonyPatch(typeof(Beehive), "UpdateBees")]
        private static class PausePatch
        {
            private static void Prefix(Beehive __instance)
            {
                var view = View(__instance);
                if (view == null || !view.IsOwner()) return;
                var zdo = view.GetZDO();
                if (!Running(zdo)) return;
                // Das Spiel rechnet mit der Zeit seit s_lastTime. Die Zeit des Ablegers zaehlt nicht mit, auch wenn niemand in der Naehe war
                long until = Math.Min(EndTicks(zdo), ZNet.instance.GetTime().Ticks);
                if (zdo.GetLong(ZDOVars.s_lastTime, 0L) < until) zdo.Set(ZDOVars.s_lastTime, until);
            }
        }

        // ---------------------------------------------------------------- Anzeige
        [HarmonyPatch(typeof(Beehive), "GetHoverText")]
        private static class HoverPatch
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Beehive __instance, ref string __result)
            {
                var b = SpecOf(__instance);
                var view = b != null ? View(__instance) : null;
                var p = Player.m_localPlayer;
                if (view == null || p == null || !PrivateArea.CheckAccess(__instance.transform.position, 0f, flash: false)) return;
                var zdo = view.GetZDO();
                string text;
                if (Ready(zdo))
                    text = Localization.instance.Localize("$hh_hive_" + b.Id.ToLowerInvariant() + "\n<color=orange>$hh_split_ready</color>\n[<color=yellow><b>$KEY_Use</b></color>] $hh_split_take");
                else if (Running(zdo))
                    text = __result + Localization.instance.Localize("\n<color=orange>$hh_split: $hh_split_wait " + TimeText(Left(zdo)) + "</color>\n$hh_split_nohoney");
                else if (Enabled.Value)
                {
                    bool pad = ZInput.IsNonClassicFunctionality() && ZInput.IsGamepadActive();
                    text = __result + Localization.instance.Localize("\n[<color=yellow><b>" + (pad ? "$KEY_AltKeys" : "$KEY_AltPlace") + " + $KEY_Use</b></color>] $hh_split_do ("
                        + string.Join(", ", Cost(Choose(p.GetInventory(), b), b).Select(c => c.Value + " " + c.Key)) + ")");
                }
                else return;
                __result = text;
            }
        }

        internal static string Describe(ZDO zdo) => !Running(zdo) ? "" : Ready(zdo) ? ", ABLEGER: Königin fertig"
            : ", ABLEGER: noch " + Left(zdo).ToString("0") + " s";

        /// <summary>Zum Testen: der naechste laufende Ableger ist in sec Sekunden fertig.</summary>
        internal static string Hurry(Vector3 me, float sec)
        {
            var hive = UnityEngine.Object.FindObjectsByType<Beehive>(FindObjectsSortMode.None)
                .Where(h => SpecOf(h) != null && View(h) != null && Running(View(h).GetZDO()) && Vector3.Distance(h.transform.position, me) < 40f)
                .OrderBy(h => Vector3.Distance(h.transform.position, me)).FirstOrDefault();
            if (hive == null) return "Kein laufender Ableger im Umkreis von 40 m";
            var view = View(hive);
            view.ClaimOwnership();
            var zdo = view.GetZDO();
            float passed = (float)((ZNet.instance.GetTime().Ticks - zdo.GetLong(StartKey, 0L)) / (double)TimeSpan.TicksPerSecond);
            zdo.Set(SecKey, passed + sec);
            return SpecOf(hive).HiveDe + ": Königin schlüpft in " + sec.ToString("0") + " s";
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            void T(string key, string d, string e) { de[key] = d; en[key] = e; }
            T("hh_split", "Ableger", "Split");
            T("hh_split_do", "Ableger ansetzen", "Split colony");
            T("hh_split_started", "Ableger angesetzt. Die Königin schlüpft in", "Colony split. The queen hatches in");
            T("hh_split_wait", "Königin schlüpft in", "Queen hatches in");
            T("hh_split_nohoney", "Bis dahin kein neuer Honig", "No new honey until then");
            T("hh_split_ready", "Eine neue Königin ist geschlüpft", "A new queen has hatched");
            T("hh_split_take", "Königin entnehmen", "Take queen");
            T("hh_split_missing", "Für den Ableger fehlt", "Missing for the split");
            T("hh_split_day", "Tag", "day");
            T("hh_split_days", "Tagen", "days");
            T("hh_split_minute", "Minute", "minute");
            T("hh_split_minutes", "Minuten", "minutes");
        }
    }

    internal class SplitCommand : ConsoleCommand
    {
        public override string Name => "hh_split";
        public override string Help => "Herbs & Hives: den nächsten laufenden Ableger beschleunigen. hh_split = in 5 Sekunden fertig, hh_split 60 = in 60 Sekunden";
        public override bool IsCheat => true;
        public override void Run(string[] args)
        {
            var p = Player.m_localPlayer;
            if (p == null) return;
            float sec = args.Length > 0 && int.TryParse(args[0], out int n) ? Mathf.Max(0, n) : 5f;
            var msg = Splits.Hurry(p.transform.position, sec);
            HerbsAndHives.Log(msg);
            Console.instance.Print(msg);
        }
    }
}
