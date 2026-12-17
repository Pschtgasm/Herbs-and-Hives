using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Bienenwachs von Honigbienen und Waffenpflege: Wachs im Inventar auf eine Waffe, einen Schild oder ein Werkzeug ziehen.
    /// Am Gegenstand: hh_wax = so viele Schuesse, Treffer oder Blocks haelt die Pflege noch.</summary>
    internal static class WaxCare
    {
        internal const string WaxId = "HH_Beeswax";
        private const string WaxKey = "hh_wax";

        internal static ConfigEntry<bool> Enabled, VanillaHive;
        internal static ConfigEntry<int> WaxFrom, SecondWaxFrom;

        internal static void BindConfig(ConfigFile cfg)
        {
            const string s = "6 - Bees";
            Enabled = cfg.Bind(s, "WeaponCare", true, "Drag beeswax onto a weapon, shield or tool in the inventory to wax it (less wear, bows draw faster).");
            WaxFrom = cfg.Bind(s, "BeeswaxFromHoney", 3, "Honey bees (log hive, straw skep, vanilla beehive) give 1 beeswax when you harvest at least this much honey at once. 0 = no beeswax.");
            SecondWaxFrom = cfg.Bind(s, "SecondBeeswaxFromHoney", 5, "2 beeswax when you harvest at least this much honey at once. 0 = never 2. Only reachable if a hive can store that much (see MaxHoney).");
            VanillaHive = cfg.Bind(s, "VanillaHiveExtras", true, "The vanilla beehive also gives beeswax and pollen and pollinates plants.");
        }

        // ---------------------------------------------------------------- Gegenstand
        internal static void RegisterPrefabs()
        {
            var tint = new Color(1f, 0.85f, 0.35f);
            var go = PrefabManager.Instance.CreateClonedPrefab(WaxId, "Resin");
            var s = go.GetComponent<ItemDrop>().m_itemData.m_shared;
            s.m_name = "$hh_beeswax";
            s.m_description = "$hh_beeswax_desc";
            s.m_maxStackSize = 50;
            s.m_weight = 0.2f;
            Visuals.Tint(go, tint);
            Visuals.SetIcon(s, tint, WaxId);
            ItemManager.Instance.AddItem(new CustomItem(go, true));
        }

        // ---------------------------------------------------------------- Wachs beim Honig-Ernten
        [HarmonyPatch(typeof(Beehive), "RPC_Extract")]
        private static class HarvestPatch
        {
            private static void Prefix(ZNetView ___m_nview, out int __state) =>
                __state = ___m_nview != null && ___m_nview.IsValid() ? ___m_nview.GetZDO().GetInt(ZDOVars.s_level) : 0;

            private static void Postfix(Beehive __instance, ZNetView ___m_nview, int __state)
            {
                if (WaxFrom.Value <= 0 || __state < WaxFrom.Value || ___m_nview == null || !___m_nview.IsValid() || !GivesWax(__instance)) return;
                var prefab = PrefabManager.Instance.GetPrefab(WaxId);
                if (prefab == null) return;
                int wax = SecondWaxFrom.Value > 0 && __state >= SecondWaxFrom.Value ? 2 : 1; // zaehlt je Ernte
                var pos = __instance.m_spawnPoint.position + Vector3.up * 0.3f;
                UnityEngine.Object.Instantiate(prefab, pos, Quaternion.identity).GetComponent<ItemDrop>()?.SetStack(wax);
            }

            private static bool GivesWax(Beehive hive)
            {
                string n = Utils.GetPrefabName(hive.gameObject);
                return n == "piece_beehive" ? VanillaHive.Value : Bees.All.Any(b => b.Kind == Bees.Kind.HoneyBee && n == "HH_Hive" + b.Id);
            }
        }

        // ---------------------------------------------------------------- Was laesst sich pflegen?
        internal class Care
        {
            public int Uses;
            public float Wear;      // so viel weniger Verschleiss
            public string Unit, Effect;
            public bool Bow, Crossbow;
        }

        private static readonly Care bow = new Care { Uses = 150, Wear = 0.5f, Unit = "$hh_wax_shots", Effect = "$hh_wax_bow", Bow = true };
        private static readonly Care crossbow = new Care { Uses = 100, Wear = 0.5f, Unit = "$hh_wax_shots", Effect = "$hh_wax_crossbow", Crossbow = true };
        private static readonly Care melee = new Care { Uses = 200, Wear = 0.3f, Unit = "$hh_wax_hits", Effect = "$hh_wax_wear30" };
        private static readonly Care shield = new Care { Uses = 200, Wear = 0.3f, Unit = "$hh_wax_blocks", Effect = "$hh_wax_wear30" };
        private static readonly Care tool = new Care { Uses = 300, Wear = 0.25f, Unit = "$hh_wax_uses", Effect = "$hh_wax_wear25" };

        internal static Care CareFor(ItemDrop.ItemData item)
        {
            var s = item?.m_shared;
            if (s == null || !s.m_useDurability) return null;
            if (s.m_itemType == ItemDrop.ItemData.ItemType.Shield) return shield;
            if (s.m_itemType == ItemDrop.ItemData.ItemType.Tool) return tool;
            bool weapon = s.m_itemType == ItemDrop.ItemData.ItemType.OneHandedWeapon || s.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeapon
                || s.m_itemType == ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft || s.m_itemType == ItemDrop.ItemData.ItemType.Bow;
            if (!weapon) return null;
            switch (s.m_skillType)
            {
                case Skills.SkillType.Bows: return bow;
                case Skills.SkillType.Crossbows: return crossbow;
                case Skills.SkillType.Pickaxes: return tool;
                // Einhandaxt = Werkzeug, Streitaxt = Waffe
                case Skills.SkillType.Axes: return s.m_itemType == ItemDrop.ItemData.ItemType.OneHandedWeapon ? tool : melee;
                case Skills.SkillType.Swords:
                case Skills.SkillType.Knives:
                case Skills.SkillType.Clubs:
                case Skills.SkillType.Polearms:
                case Skills.SkillType.Spears:
                case Skills.SkillType.Unarmed: return melee;
                default: return null; // Staebe, Fackeln
            }
        }

        internal static int Left(ItemDrop.ItemData item) =>
            item?.m_customData != null && item.m_customData.Count > 0 && item.m_customData.TryGetValue(WaxKey, out var s)
            && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Mathf.Max(0, n) : 0;

        internal static void SetLeft(ItemDrop.ItemData item, int left)
        {
            if (left <= 0) item.m_customData.Remove(WaxKey);
            else item.m_customData[WaxKey] = left.ToString(CultureInfo.InvariantCulture);
        }

        private static bool Waxed(ItemDrop.ItemData item) => Enabled.Value && Left(item) > 0;

        // ---------------------------------------------------------------- Wachsen per Ziehen
        private static readonly MethodInfo setupDrag = typeof(InventoryGui).GetMethod("SetupDragItem", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo changed = typeof(Inventory).GetMethod("Changed", BindingFlags.Instance | BindingFlags.NonPublic);

        [HarmonyPatch(typeof(InventoryGui), "OnSelectedItem")]
        private static class DragPatch
        {
            [HarmonyPriority(Priority.High)]
            private static bool Prefix(InventoryGui __instance, InventoryGrid grid, ItemDrop.ItemData item,
                GameObject ___m_dragGo, ItemDrop.ItemData ___m_dragItem, Inventory ___m_dragInventory)
            {
                if (!Enabled.Value || !___m_dragGo || item == null || ___m_dragItem == null || item == ___m_dragItem) return true;
                if (___m_dragItem.m_dropPrefab == null || ___m_dragItem.m_dropPrefab.name != WaxId) return true;
                var care = CareFor(item);
                var p = Player.m_localPlayer;
                if (care == null || p == null || p.IsTeleporting()) return true;
                if (___m_dragInventory == null || !___m_dragInventory.ContainsItem(___m_dragItem)) return true;
                if (Left(item) >= care.Uses) p.Message(MessageHud.MessageType.Center, "$hh_wax_full");
                else
                {
                    SetLeft(item, care.Uses);
                    ___m_dragInventory.RemoveItem(___m_dragItem, 1);
                    changed.Invoke(grid.GetInventory(), new object[] { true, false });
                    __instance.m_moveItemEffects.Create(__instance.transform.position, Quaternion.identity);
                    p.Message(MessageHud.MessageType.TopLeft, "$hh_waxed: " + item.m_shared.m_name + " (" + care.Uses + " " + care.Unit + ")", 0, item.GetIcon());
                }
                setupDrag.Invoke(__instance, new object[] { null, null, 1 });
                return false;
            }
        }

        // ---------------------------------------------------------------- Verschleiss
        internal struct Before { public ItemDrop.ItemData Item; public float Durability; }

        private static Before Remember(ItemDrop.ItemData item) =>
            Waxed(item) ? new Before { Item = item, Durability = item.m_durability } : default;

        /// <summary>Hat die Aktion Haltbarkeit gekostet, einen Teil zurueckgeben und eine Nutzung abziehen.</summary>
        private static void Settle(Before b)
        {
            if (b.Item == null) return;
            float lost = b.Durability - b.Item.m_durability;
            var care = CareFor(b.Item);
            if (lost <= 0f || care == null) return;
            b.Item.m_durability += lost * care.Wear;
            int left = Left(b.Item) - 1;
            SetLeft(b.Item, left);
            if (left <= 0) Player.m_localPlayer?.Message(MessageHud.MessageType.TopLeft, "$hh_wax_gone: " + b.Item.m_shared.m_name, 0, b.Item.GetIcon());
        }

        [HarmonyPatch]
        private static class AttackPatch
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var n in new[] { "ProjectileAttackTriggered", "DoNonAttack", "DoAreaAttack", "DoMeleeAttack" })
                    yield return typeof(Attack).GetMethod(n, BindingFlags.Instance | BindingFlags.NonPublic);
            }

            private static void Prefix(Humanoid ___m_character, ItemDrop.ItemData ___m_weapon, out Before __state) =>
                __state = ___m_character == Player.m_localPlayer ? Remember(___m_weapon) : default;
            private static void Postfix(Before __state) => Settle(__state);
        }

        [HarmonyPatch(typeof(Humanoid), "BlockAttack")]
        private static class BlockPatch
        {
            private static readonly MethodInfo blocker = typeof(Humanoid).GetMethod("GetCurrentBlocker", BindingFlags.Instance | BindingFlags.NonPublic);

            private static void Prefix(Humanoid __instance, out Before __state) =>
                __state = __instance == Player.m_localPlayer ? Remember(blocker.Invoke(__instance, null) as ItemDrop.ItemData) : default;
            private static void Postfix(Before __state) => Settle(__state);
        }

        /// <summary>Hammer, Hacke, Kultivator: bauen, abreissen und reparieren.</summary>
        [HarmonyPatch(typeof(Player), "UpdatePlacement")]
        private static class BuildPatch
        {
            private static void Prefix(Player __instance, ItemDrop.ItemData ___m_rightItem, out Before __state) =>
                __state = __instance == Player.m_localPlayer ? Remember(___m_rightItem) : default;
            private static void Postfix(Before __state) => Settle(__state);
        }

        // ---------------------------------------------------------------- Bogen und Armbrust
        [HarmonyPatch(typeof(Humanoid), "GetAttackDrawPercentage")]
        private static class DrawSpeed
        {
            private static void Postfix(Humanoid __instance, ref float __result)
            {
                if (__result <= 0f || __result >= 1f || __instance != Player.m_localPlayer) return;
                var w = __instance.GetCurrentWeapon();
                if (Waxed(w) && CareFor(w)?.Bow == true) __result = Mathf.Min(1f, __result * 1.15f);
            }
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), "GetDrawStaminaDrain")]
        private static class DrawStamina
        {
            private static void Postfix(ItemDrop.ItemData __instance, ref float __result)
            {
                if (__result > 0f && Waxed(__instance) && CareFor(__instance)?.Bow == true) __result *= 0.85f;
            }
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), "GetWeaponLoadingTime")]
        private static class ReloadSpeed
        {
            private static void Postfix(ItemDrop.ItemData __instance, ref float __result)
            {
                if (Waxed(__instance) && CareFor(__instance)?.Crossbow == true) __result /= 1.1f;
            }
        }

        // ---------------------------------------------------------------- Beim Aufwerten legt das Spiel einen neuen Gegenstand an
        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        private static class UpgradePatch
        {
            private static void Prefix(ItemDrop.ItemData ___m_craftUpgradeItem, out Before __state) =>
                __state = new Before { Item = Left(___m_craftUpgradeItem) > 0 ? ___m_craftUpgradeItem : null };

            private static void Postfix(Player player, Before __state)
            {
                var old = __state.Item;
                if (old == null || player == null || player.GetInventory().ContainsItem(old)) return;
                var now = player.GetInventory().GetItemAt(old.m_gridPos.x, old.m_gridPos.y);
                if (now != null && now.m_shared.m_name == old.m_shared.m_name && Left(now) == 0) SetLeft(now, Left(old));
            }
        }

        // ---------------------------------------------------------------- Anzeige
        [HarmonyPatch(typeof(ItemDrop.ItemData), "GetTooltip", typeof(ItemDrop.ItemData), typeof(int), typeof(bool), typeof(float), typeof(int), typeof(bool))]
        private static class TooltipPatch
        {
            private static void Postfix(ItemDrop.ItemData item, ref string __result)
            {
                int left = Enabled.Value ? Left(item) : 0;
                var care = left > 0 ? CareFor(item) : null;
                if (care != null) __result += "\n\n$hh_waxed: <color=orange>$hh_wax_left " + left + " " + care.Unit + "</color>\n" + care.Effect;
            }
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            void T(string key, string d, string e) { de[key] = d; en[key] = e; }
            T("hh_beeswax", "Bienenwachs", "Beeswax");
            T("hh_beeswax_desc", "Wachs der Honigbienen, fällt beim Honig-Ernten mit ab. Im Inventar auf eine Waffe, einen Schild oder ein Werkzeug ziehen, um sie zu pflegen: weniger Verschleiß, Bögen spannen schneller und leichter.",
                "Wax from honey bees, gained while harvesting honey. Drag it onto a weapon, shield or tool in the inventory to care for it: less wear, bows draw faster and easier.");
            T("hh_waxed", "Gewachst", "Waxed");
            T("hh_wax_left", "noch", "lasts for");
            T("hh_wax_full", "Schon frisch gewachst", "Already freshly waxed");
            T("hh_wax_gone", "Das Wachs ist abgenutzt", "The wax has worn off");
            T("hh_wax_shots", "Schüsse", "shots");
            T("hh_wax_hits", "Treffer", "hits");
            T("hh_wax_blocks", "Blocks", "blocks");
            T("hh_wax_uses", "Nutzungen", "uses");
            T("hh_wax_bow", "Spannt 15 % schneller, Spannen kostet 15 % weniger Ausdauer, Verschleiß −50 %", "Draws 15% faster, drawing costs 15% less stamina, wear −50%");
            T("hh_wax_crossbow", "Lädt 10 % schneller nach, Verschleiß −50 %", "Reloads 10% faster, wear −50%");
            T("hh_wax_wear30", "Verschleiß −30 %", "Wear −30%");
            T("hh_wax_wear25", "Verschleiß −25 %", "Wear −25%");
        }
    }

    internal class WaxCommand : ConsoleCommand
    {
        public override string Name => "hh_wax";
        public override string Help => "Herbs & Hives: Pflege der Waffe in der Hand zum Testen setzen, z. B. hh_wax 3 (0 = entfernen)";
        public override bool IsCheat => true;
        public override void Run(string[] args)
        {
            var w = Player.m_localPlayer != null ? Player.m_localPlayer.GetCurrentWeapon() : null;
            var care = WaxCare.CareFor(w);
            if (care == null) { Console.instance.Print("Herbs & Hives: keine Waffe in der Hand, die man wachsen kann"); return; }
            int n = care.Uses;
            if (args.Length > 0 && int.TryParse(args[0], out int v)) n = Mathf.Clamp(v, 0, care.Uses);
            WaxCare.SetLeft(w, n);
            Console.instance.Print("Herbs & Hives: " + Localization.instance.Localize(w.m_shared.m_name + ": " + n + " " + care.Unit));
        }
    }
}
