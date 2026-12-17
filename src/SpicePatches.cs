using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Effekte, fuer die Valheim keinen fertigen Wert hat.</summary>
    internal static class SpicePatches
    {
        // ---- K24: Eitr +15
        [HarmonyPatch(typeof(Player), "GetTotalFoodValue")]
        private static class Eitr
        {
            private static void Postfix(Player __instance, ref float eitr) { if (SpiceEffects.Has(__instance, "K24")) eitr += 15f; }
        }

        // ---- K26: nicht nass, E9: tagsueber nicht kalt, G8: Kaelte setzt 60 s spaeter ein
        [HarmonyPatch(typeof(SEMan), "AddStatusEffect", typeof(int), typeof(bool), typeof(int), typeof(float), typeof(short))]
        private static class WetCold
        {
            private static float coldSince, coldLast = -100f;

            // Das Spiel versucht es bei Kaelte laufend neu. Mehr als 5 s Pause = man war zwischendurch im Warmen.
            private static bool Delayed(Character c)
            {
                if (c == null || c != Player.m_localPlayer) return false;
                if (Time.time - coldLast > 5f || Time.time < coldLast) coldSince = Time.time;
                coldLast = Time.time;
                return Time.time - coldSince < 60f && SpiceEffects.Has(c, "G8");
            }

            private static bool Prefix(int nameHash, Character ___m_character, ref StatusEffect __result)
            {
                if (nameHash != SEMan.s_statusEffectWet && nameHash != SEMan.s_statusEffectCold && nameHash != SEMan.s_statusEffectFreezing) return true;
                bool block = nameHash == SEMan.s_statusEffectWet ? SpiceEffects.Has(___m_character, "K26")
                    : Delayed(___m_character) || (nameHash == SEMan.s_statusEffectCold && SpiceEffects.Has(___m_character, "E9") && EnvMan.IsDay());
                if (block) __result = null;
                return !block;
            }
        }

        // ---- K2: doppelte Ernte
        [HarmonyPatch(typeof(Pickable), "Interact")]
        private static class DoubleHarvest
        {
            private static readonly System.Reflection.MethodInfo drop = AccessTools.Method(typeof(Pickable), "Drop");

            private static void Prefix(Pickable __instance, Humanoid character, bool ___m_picked, bool ___m_pickedLocal, int ___m_enabled, out bool __state)
            {
                __state = !___m_picked && !___m_pickedLocal && ___m_enabled != 0 && character == Player.m_localPlayer
                    && SpiceEffects.Has(character, "K2") && Counts(__instance);
            }

            private static void Postfix(Pickable __instance, bool ___m_pickedLocal, bool __state)
            {
                // m_pickedLocal wird erst bei echtem Pfluecken gesetzt (nicht z. B. im Teer)
                if (!__state || !___m_pickedLocal || Random.value >= 0.25f) return;
                int amount = Mathf.Max(1, __instance.m_amount);
                for (int i = 0; i < amount; i++) drop.Invoke(__instance, new object[] { __instance.m_itemPrefab, i + 1, 1 });
                DamageText.instance?.ShowText(DamageText.TextType.Bonus, __instance.transform.position + Vector3.up, "+" + amount, true);
            }

            private static bool Counts(Pickable p)
            {
                var item = p.m_itemPrefab != null ? p.m_itemPrefab.GetComponent<ItemDrop>() : null;
                if (item == null) return false;
                string n = p.m_itemPrefab.name;
                return item.m_itemData.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable
                    || n.StartsWith(Herbs.HerbPrefix) || n == "Dandelion" || n == "Thistle" || n == "Turnip" || n == "Kale";
            }
        }

        // ---- K3: Fische beissen doppelt so oft
        [HarmonyPatch(typeof(Fish), "FindFloat")]
        private static class FishBite
        {
            private static readonly System.Reflection.MethodInfo owner = AccessTools.Method(typeof(FishingFloat), "GetOwner");

            private static void Prefix(Fish __instance, out float __state)
            {
                __state = -1f;
                foreach (var f in FishingFloat.GetAllInstances())
                {
                    if (f == null || Vector3.Distance(__instance.transform.position, f.transform.position) > f.m_range) continue;
                    if (!SpiceEffects.Has(owner.Invoke(f, null) as Character, "K3")) continue;
                    __state = __instance.m_baseHookChance;
                    __instance.m_baseHookChance = Mathf.Min(1f, __state * 2f);
                    return;
                }
            }

            private static void Finalizer(Fish __instance, float __state) { if (__state >= 0f) __instance.m_baseHookChance = __state; }
        }

        // ---- K19: Todesmuecken und Bienen
        private static readonly ConditionalWeakTable<BaseAI, object> provoked = new ConditionalWeakTable<BaseAI, object>();

        [HarmonyPatch(typeof(MonsterAI), "OnDamaged")]
        private static class Provoke
        {
            private static void Postfix(MonsterAI __instance, Character attacker)
            {
                if (attacker != null && attacker.IsPlayer() && !provoked.TryGetValue(__instance, out _)) provoked.Add(__instance, new object());
            }
        }

        [HarmonyPatch(typeof(BaseAI), "CanSenseTarget", typeof(Character), typeof(bool))]
        private static class Squito
        {
            private static bool Prefix(BaseAI __instance, Character target, ref bool __result)
            {
                if (!SpiceEffects.Has(target, "K19") || Utils.GetPrefabName(__instance.gameObject) != "Deathsquito" || provoked.TryGetValue(__instance, out _)) return true;
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(Aoe), "ShouldHit")]
        private static class BeeSting
        {
            private static void Postfix(Aoe __instance, Collider collider, ref bool __result)
            {
                if (!__result) return;
                var go = Projectile.FindHitObject(collider);
                if (go == null || !SpiceEffects.Has(go.GetComponent<Character>(), "K19")) return;
                for (var t = __instance.transform; t != null; t = t.parent)
                    if (t.name.ToLowerInvariant().Contains("beehive") || t.name.StartsWith("HH_Hive") || t.name.StartsWith(WildNests.Prefix)) { __result = false; return; }
            }
        }

        // ---- K22: Boot +10 %. Der Widerstand waechst mit dem Quadrat des Tempos, also Kraft x 1,21
        [HarmonyPatch(typeof(Ship), "CustomFixedUpdate")]
        private static class Boat
        {
            private static void Prefix(Ship __instance, List<Player> ___m_players, out Vector2 __state)
            {
                __state = new Vector2(-1f, 0f);
                foreach (var p in ___m_players)
                {
                    if (p == null || !SpiceEffects.Has(p, "K22")) continue;
                    __state = new Vector2(__instance.m_sailForceFactor, __instance.m_backwardForce);
                    __instance.m_sailForceFactor *= 1.21f;
                    __instance.m_backwardForce *= 1.21f;
                    return;
                }
            }

            private static void Finalizer(Ship __instance, Vector2 __state)
            {
                if (__state.x < 0f) return;
                __instance.m_sailForceFactor = __state.x;
                __instance.m_backwardForce = __state.y;
            }
        }

        // ---- K29: Karte weiter aufdecken (nach anderen Mods, die den Radius setzen)
        [HarmonyPatch(typeof(Minimap), "UpdateExplore")]
        private static class Explore
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(Minimap __instance, Player player, out float __state)
            {
                __state = -1f;
                if (!SpiceEffects.Has(player, "K29")) return;
                __state = __instance.m_exploreRadius;
                __instance.m_exploreRadius *= 1.5f;
            }

            private static void Finalizer(Minimap __instance, float __state) { if (__state >= 0f) __instance.m_exploreRadius = __state; }
        }

        // ---- K36: Ausgeruht haelt laenger
        [HarmonyPatch(typeof(SE_Rested), "UpdateTTL")]
        private static class Rested
        {
            private static void Prefix(SE_Rested __instance, out Vector2 __state)
            {
                __state = new Vector2(-1f, 0f);
                if (!SpiceEffects.Has(__instance.m_character, "K36")) return;
                __state = new Vector2(__instance.m_baseTTL, __instance.m_TTLPerComfortLevel);
                __instance.m_baseTTL *= 1.5f;
                __instance.m_TTLPerComfortLevel *= 1.5f;
            }

            private static void Finalizer(SE_Rested __instance, Vector2 __state)
            {
                if (__state.x < 0f) return;
                __instance.m_baseTTL = __state.x;
                __instance.m_TTLPerComfortLevel = __state.y;
            }
        }

        // ---- K7: Leuchten, auch bei Mitspielern sichtbar
        [HarmonyPatch(typeof(Player), "Awake")]
        private static class GlowPatch
        {
            private static void Postfix(Player __instance) => __instance.gameObject.AddComponent<SpiceGlow>();
        }

        // ---- K13: Punkte auf der Karte
        [HarmonyPatch(typeof(Minimap), "Update")]
        private static class Tracker
        {
            private static readonly Dictionary<Character, Minimap.PinData> pins = new Dictionary<Character, Minimap.PinData>();
            private static readonly List<Character> gone = new List<Character>();
            private static Minimap map;
            private static float next;

            private static void Postfix(Minimap __instance, ref bool ___m_pinUpdateRequired)
            {
                if (map != __instance) { pins.Clear(); map = __instance; }
                if (Time.time < next) return;
                next = Time.time + 0.5f;
                var me = Player.m_localPlayer;
                bool on = me != null && SpiceEffects.Has(me, "K13");
                if (!on && pins.Count == 0) return;

                gone.Clear();
                foreach (var kv in pins)
                    if (!on || !Wanted(kv.Key, me)) gone.Add(kv.Key);
                foreach (var c in gone) { __instance.RemovePin(pins[c]); pins.Remove(c); }
                if (!on) return;
                foreach (var c in Character.GetAllCharacters())
                {
                    if (!Wanted(c, me)) continue;
                    if (!pins.TryGetValue(c, out var pin))
                    {
                        pin = __instance.AddPin(c.transform.position, Minimap.PinType.Player, "", false, false);
                        pin.m_icon = SpiceIcons.Dot(BaseAI.IsEnemy(me, c) && c.GetFaction() != Character.Faction.AnimalsVeg);
                        pins[c] = pin;
                    }
                    pin.m_pos = c.transform.position;
                }
                ___m_pinUpdateRequired = true;
            }

            private static bool Wanted(Character c, Player me) => c != null && !c.IsPlayer() && !c.IsDead() && !c.IsTamed()
                && Vector3.Distance(c.transform.position, me.transform.position) <= 40f;
        }
    }

    internal class SpiceGlow : MonoBehaviour
    {
        private Player player;
        private Light glow;
        private float next;

        private void Awake() => player = GetComponent<Player>();

        private void Update()
        {
            if (Time.time < next) return;
            next = Time.time + 1f;
            bool on = SpiceEffects.Has(player, "K7");
            if (on && glow == null)
            {
                var go = new GameObject("HH_Glow");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1.3f, 0.2f);
                glow = go.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.range = 9f;
                glow.intensity = 1.1f;
                glow.color = new Color(1f, 0.78f, 0.5f);
                glow.shadows = LightShadows.None;
            }
            if (glow != null && glow.enabled != on) glow.enabled = on;
        }
    }
}
