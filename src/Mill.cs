using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Gewuerzmuehle direkt benutzen (E): oeffnet das Herstellen-Fenster des Kessels in Reichweite, aber nur mit den Mahl-Rezepten.
    /// Die Rezepte gehoeren weiter zum Kessel und stehen auch dort.</summary>
    internal class SpiceMill : MonoBehaviour, Hoverable, Interactable
    {
        private const float UseDistance = 3f;

        private static SpiceMill active;            // gerade benutzte Muehle
        private static CraftingStation activeStation;
        private static readonly List<CraftingStation> found = new List<CraftingStation>();

        /// <summary>Wurde dieses Fenster ueber die Muehle geoeffnet?</summary>
        internal static bool IsOpen(CraftingStation station) => active != null && station != null && station == activeStation;

        private bool InReach(Humanoid human) => human != null && Vector3.Distance(human.transform.position, transform.position) < UseDistance;

        private CraftingStation FindCauldron()
        {
            found.Clear();
            CraftingStation.FindStationsInRange("$piece_cauldron", transform.position, Herbs.MillRange.Value, found);
            return found.Where(s => Utils.GetPrefabName(s.gameObject) == "piece_cauldron")
                .OrderBy(s => Vector3.Distance(s.transform.position, transform.position)).FirstOrDefault();
        }

        public string GetHoverName() => "$hh_spicemill";
        public float GetHoverOffset() => 0f;

        public string GetHoverText()
        {
            string text = "$hh_spicemill";
            if (FindCauldron() == null) text += "\n<color=orange>$hh_mill_nocauldron</color>";
            else if (!InReach(Player.m_localPlayer)) text += "\n<color=#888888>$piece_toofar</color>";
            else text += "\n[<color=yellow><b>$KEY_Use</b></color>] $hh_mill_use";
            return Localization.instance.Localize(text);
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item) => false;

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            var player = user as Player;
            if (hold || player == null || player != Player.m_localPlayer || !InReach(player)) return false;
            var station = FindCauldron();
            if (station == null) { player.Message(MessageHud.MessageType.Center, "$hh_mill_nocauldron"); return false; }
            if (!station.CheckUsable(player, true)) return false;
            bool knows = Herbs.All.Any(h =>
            {
                var go = ObjectDB.instance.GetItemPrefab(Herbs.HerbPrefix + h.Id);
                return go != null && player.IsKnownMaterial(go.GetComponent<ItemDrop>().m_itemData.m_shared.m_name);
            });
            if (!knows && !player.NoCostCheat()) { player.Message(MessageHud.MessageType.Center, "$hh_mill_noherbs"); return false; }
            active = this; activeStation = station;
            player.SetCraftingStation(station);
            InventoryGui.instance.Show(null, 3);
            return false;
        }

        // Der Kessel darf weiter weg stehen als seine eigene Benutzungs-Entfernung: dann zaehlt der Abstand zur Muehle
        [HarmonyPatch(typeof(CraftingStation), nameof(CraftingStation.InUseDistance))]
        private static class DistancePatch
        {
            private static void Postfix(CraftingStation __instance, Humanoid human, ref bool __result)
            {
                if (!__result && IsOpen(__instance) && human == Player.m_localPlayer) __result = active.InReach(human);
            }
        }

        // Fenster zu oder andere Werkstatt: Muehle vergessen
        [HarmonyPatch(typeof(Player), nameof(Player.SetCraftingStation))]
        private static class StationPatch
        {
            private static void Prefix(Player __instance, CraftingStation station)
            {
                if (__instance == Player.m_localPlayer && station != activeStation) { active = null; activeStation = null; }
            }
        }

        [HarmonyPatch(typeof(CraftingStation), nameof(CraftingStation.Interact))]
        private static class CauldronPatch
        {
            private static void Prefix(Humanoid user, bool repeat)
            {
                if (!repeat && user == Player.m_localPlayer) { active = null; activeStation = null; }
            }
        }

        // Ueberschrift und Symbol der Muehle statt des Kessels
        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
        private static class TitlePatch
        {
            private static void Postfix(InventoryGui __instance, Player player)
            {
                if (player == null || !IsOpen(player.GetCurrentCraftingStation())) return;
                __instance.m_craftingStationName.text = Localization.instance.Localize("$hh_spicemill");
                var piece = active.GetComponent<Piece>();
                if (piece != null && piece.m_icon != null) __instance.m_craftingStationIcon.sprite = piece.m_icon;
                __instance.m_craftingStationLevelRoot.gameObject.SetActive(false);
            }
        }
    }
}
