using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HerbsAndHives
{
    /// <summary>Die 45 Effekte (E1-E9 einzeln, K1-K36 Mischungen) laut BONUSLISTE_GEWUERZE.md.
    /// Reihenfolge der Mischungen = Paare in der Reihenfolge von Herbs.All, Index 9..44.</summary>
    internal static class SpiceEffects
    {
        internal class Fx
        {
            public int Index;
            public string Id, NameDe, NameEn, De, En;
            public Action<SE_Spice> Setup;
            public int A = -1, B = -1; // Gewuerze (Index in Herbs.All)
            public int Glaze = -1; // Honigsorte: 0 = Vanilla-Honig, sonst Bees.All[Glaze - 1]
            public string NameToken => B < 0 && Glaze < 0 ? "$hh_spice_" + Herbs.All[A].Id.ToLowerInvariant() : "$hh_fx_" + Id.ToLowerInvariant();
            public string DescToken => "$hh_fx_" + Id.ToLowerInvariant() + "_desc";
        }

        internal static readonly List<Fx> All = new List<Fx>();
        private static readonly Dictionary<string, Fx> byId = new Dictionary<string, Fx>();

        static SpiceEffects()
        {
            const HitData.DamageModifier light = HitData.DamageModifier.SlightlyResistant, resist = HitData.DamageModifier.Resistant;

            Single("E1", s => s.m_healthRegenMultiplier = 1.25f);
            Single("E2", s => s.m_staminaRegenMultiplier = 1.25f);
            Single("E3", s => Mod(s, HitData.DamageType.Poison, light));
            Single("E4", s => s.m_swimStaminaUseModifier = -0.25f);
            Single("E5", s => Mod(s, HitData.DamageType.Frost, light));
            Single("E6", s => s.MeleeBonus = 0.05f);
            Single("E7", s => s.m_eitrRegenMultiplier = 1.25f);
            Single("E8", s => Mod(s, HitData.DamageType.Fire, light));
            Single("E9", null);

            Combo("Jägerwürze", "Hunter's blend", "Bogen +10, 25 % weniger Geräusche", "Bows +10, 25% less noise",
                s => { Skill(s, Skills.SkillType.Bows); s.m_noiseModifier = -0.25f; });
            Combo("Sammlerwürze", "Forager's blend", "25 % Chance auf doppelte Ernte bei Beeren, Pilzen, Gemüse und Kräutern", "25% chance for a double harvest of berries, mushrooms, vegetables and herbs");
            Combo("Fischerwürze", "Fisher's blend", "Fische beißen doppelt so oft, Angeln +10", "Fish bite twice as often, Fishing +10", s => Skill(s, Skills.SkillType.Fishing));
            Combo("Hirtenwürze", "Herder's blend", "Tiere in der Nähe werden doppelt so schnell zahm", "Nearby animals are tamed twice as fast", s => s.m_attributes = StatusEffect.StatusAttribute.TamingBoost);
            Combo("Kriegerwürze", "Warrior's blend", "Schwerter +10", "Swords +10", s => Skill(s, Skills.SkillType.Swords));
            Combo("Heilerwürze", "Healer's blend", "Gesundheits-Regeneration +50 %", "Health regeneration +50%", s => s.m_healthRegenMultiplier = 1.5f);
            Combo("Glimmwürze", "Glow blend", "Du leuchtest schwach wie eine kleine Fackel", "You glow faintly like a small torch");
            Combo("Wanderwürze", "Wanderer's blend", "Laufgeschwindigkeit +5 %", "Movement speed +5%", s => s.m_speedModifier = 0.05f);

            Combo("Moorjägerwürze", "Bog hunter's blend", "Speere +10", "Spears +10", s => Skill(s, Skills.SkillType.Spears));
            Combo("Räucherwürze", "Smokehouse blend", "Diese Mahlzeit hält 15 % länger", "This meal lasts 15% longer");
            Combo("Holzfällerwürze", "Woodcutter's blend", "Schläge mit der Axt kosten 25 % weniger Ausdauer", "Axe swings cost 25% less stamina", s => s.AxeStamina = -0.25f);
            Combo("Schildwallwürze", "Shieldwall blend", "Blocken kostet 20 % weniger Ausdauer", "Blocking costs 20% less stamina", s => s.m_blockStaminaUseModifier = -0.2f);
            Combo("Spurenleserwürze", "Tracker's blend", "Tiere und Gegner im Umkreis von 40 m erscheinen auf der Karte", "Animals and enemies within 40 m appear on the map");
            Combo("Rauchwürze", "Smoke blend", "Schleichangriffe +50 % Schaden", "Sneak attacks deal +50% damage", s => s.BackstabBonus = 0.5f);
            Combo("Trapperwürze", "Trapper's blend", "Tragkraft +50", "Carry weight +50", s => s.m_addMaxCarryWeight = 50f);

            Combo("Seehexenwürze", "Sea witch blend", "Schwimmgeschwindigkeit +15 %", "Swimming speed +15%", s => s.m_swimSpeedModifier = 0.15f);
            Combo("Knochenbrecherwürze", "Bonebreaker blend", "Keulen +10", "Clubs +10", s => Skill(s, Skills.SkillType.Clubs));
            Combo("Totengräberwürze", "Gravedigger's blend", "leichter Schutz gegen Stich (Pfeile, Speere)", "Light pierce resistance (arrows, spears)", s => Mod(s, HitData.DamageType.Pierce, light));
            Combo("Imkerwürze", "Beekeeper's blend", "Todesmücken greifen nicht von selbst an, Bienen stechen nicht", "Deathsquitos do not attack unprovoked, bees do not sting");
            Combo("Irrlichtwürze", "Will-o'-wisp blend", "Blitzschutz", "Lightning resistance", s => Mod(s, HitData.DamageType.Lightning, resist));
            Combo("Kaltmoorwürze", "Cold bog blend", "Messer +10", "Knives +10", s => Skill(s, Skills.SkillType.Knives));

            Combo("Seemannswürze", "Sailor's blend", "Dein Boot fährt 10 % schneller", "Your boat is 10% faster");
            Combo("Seefahrerwürze", "Seafarer's blend", "Schwimmen kostet 40 % weniger Ausdauer", "Swimming costs 40% less stamina", s => s.m_swimStaminaUseModifier = -0.4f);
            Combo("Gezeitenwürze", "Tide blend", "Eitr +15", "Eitr +15");
            Combo("Salzglutwürze", "Salt ember blend", "Feuerschutz", "Fire resistance", s => Mod(s, HitData.DamageType.Fire, resist));
            Combo("Sturmwürze", "Storm blend", "Du wirst nicht nass", "You do not get wet");

            Combo("Bergkriegerwürze", "Mountain warrior blend", "Äxte +10", "Axes +10", s => Skill(s, Skills.SkillType.Axes));
            Combo("Gipfelgeistwürze", "Peak spirit blend", "Sturzschaden −50 %", "Fall damage −50%", s => s.m_fallDamageModifier = -0.5f);
            Combo("Kundschafterwürze", "Scout's blend", "Die Karte wird 50 % weiter aufgedeckt", "The map is revealed 50% farther");
            Combo("Bergsteigerwürze", "Climber's blend", "Springen kostet 30 % weniger Ausdauer, Frostschutz", "Jumping costs 30% less stamina, frost resistance",
                s => { s.m_jumpStaminaUseModifier = -0.3f; Mod(s, HitData.DamageType.Frost, resist); });

            Combo("Runenwürze", "Rune blend", "Elementarmagie +10", "Elemental magic +10", s => Skill(s, Skills.SkillType.ElementalMagic));
            Combo("Glutwürze", "Ember blend", "Angriffe kosten 15 % weniger Ausdauer", "Attacks cost 15% less stamina", s => s.m_attackStaminaUseModifier = -0.15f);
            Combo("Schmiedewürze", "Smith's blend", "Spitzhacke +10, Schläge mit ihr kosten 20 % weniger Ausdauer", "Pickaxes +10, swinging them costs 20% less stamina",
                s => { Skill(s, Skills.SkillType.Pickaxes); s.PickaxeStamina = -0.2f; });

            Combo("Blutwürze", "Blood blend", "Blutmagie +10", "Blood magic +10", s => Skill(s, Skills.SkillType.BloodMagic));
            Combo("Nordlichtwürze", "Aurora blend", "Eitr-Regeneration +50 %", "Eitr regeneration +50%", s => s.m_eitrRegenMultiplier = 1.5f);

            Combo("Herdwürze", "Hearth blend", "„Ausgeruht“ hält 50 % länger, wenn du dich damit ausruhst", "\"Rested\" lasts 50% longer when you rest with it");

            int n = Herbs.All.Length, k = n;
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++, k++) { All[k].A = a; All[k].B = b; }

            // Honig-Glasur G1-G8, Index 45..52, Reihenfolge Vanilla-Honig und dann Bees.All
            GlazeFx("Gesundheits-Regeneration +10 %", "Health regeneration +10%", s => s.m_healthRegenMultiplier = 1.1f);
            GlazeFx("Ausdauer-Regeneration +10 %", "Stamina regeneration +10%", s => s.m_staminaRegenMultiplier = 1.1f);
            GlazeFx("Giftschaden −10 %", "Poison damage taken −10%", s => s.PoisonTaken = 0.9f);
            GlazeFx("Frostschaden −10 %", "Frost damage taken −10%", s => s.FrostTaken = 0.9f);
            GlazeFx("Schläge im Nahkampf kosten 5 % weniger Ausdauer", "Melee attacks cost 5% less stamina", s => s.MeleeStamina = -0.05f);
            GlazeFx("Eitr-Regeneration +10 %", "Eitr regeneration +10%", s => s.m_eitrRegenMultiplier = 1.1f);
            GlazeFx("Feuerschaden −10 %", "Fire damage taken −10%", s => s.FireTaken = 0.9f);
            GlazeFx("„Kalt“ und „Frierend“ setzen erst nach 60 Sekunden ein", "\"Cold\" and \"Freezing\" only set in after 60 seconds");
            
        }

        private static void Single(string id, Action<SE_Spice> setup)
        {
            var h = Herbs.All[All.Count];
            Add(new Fx { Id = id, NameDe = h.SpiceDe, NameEn = h.SpiceEn, De = h.EffectDe, En = h.EffectEn, Setup = setup, A = All.Count });
        }

        private static void Combo(string nameDe, string nameEn, string de, string en, Action<SE_Spice> setup = null)
            => Add(new Fx { Id = "K" + (All.Count - Herbs.All.Length + 1), NameDe = nameDe, NameEn = nameEn, De = de, En = en, Setup = setup });

        internal static int GlazeCount => Bees.All.Length + 1;
        internal static string HoneyPrefab(int glaze) => glaze == 0 ? "Honey" : Bees.All[glaze - 1].HoneyId;
        internal static string HoneyToken(int glaze) => glaze == 0 ? "$item_honey" : "$" + Bees.All[glaze - 1].HoneyId.ToLowerInvariant();
        internal static Fx ForGlaze(int glaze) => glaze < 0 ? null : All.FirstOrDefault(f => f.Glaze == glaze);

        private static void GlazeFx(string de, string en, Action<SE_Spice> setup = null)
        {
            int g = All.Count(f => f.Glaze >= 0);
            Add(new Fx { Id = "G" + (g + 1), Glaze = g, De = de, En = en, Setup = setup,
                NameDe = "Glasur: " + (g == 0 ? "Kleehonig" : Bees.All[g - 1].HoneyDe), NameEn = "Glaze: " + (g == 0 ? "Clover honey" : Bees.All[g - 1].HoneyEn) });
        }

        private static void Add(Fx fx) { fx.Index = All.Count; All.Add(fx); byId[fx.Id] = fx; }
        private static void Skill(SE_Spice s, Skills.SkillType t) { s.m_skillLevel = t; s.m_skillLevelModifier = 10f; }
        private static void Mod(SE_Spice s, HitData.DamageType t, HitData.DamageModifier m) => s.m_mods.Add(new HitData.DamageModPair { m_type = t, m_modifier = m });

        internal static Fx Get(string id) => id != null && byId.TryGetValue(id.ToUpperInvariant(), out var fx) ? fx : null;

        internal static Fx For(List<int> spices)
        {
            if (spices.Count == 1) return All[spices[0]];
            if (spices.Count < 2) return null;
            int a = Math.Min(spices[0], spices[1]), b = Math.Max(spices[0], spices[1]);
            return All.FirstOrDefault(f => f.A == a && f.B == b);
        }

        // ---------------------------------------------------------------- Aktive Effekte je Spieler
        private static readonly int ZdoKey = "hh_fx".GetStableHashCode();
        private static class Net { internal static readonly AccessTools.FieldRef<Character, ZNetView> View = AccessTools.FieldRefAccess<Character, ZNetView>("m_nview"); }
        private static ZNetView NView(Player p) => Net.View(p);
        private static readonly SE_Spice[] templates = new SE_Spice[64];
        private static long localMask;
        private static Player localOwner;
        private static Fx debugFx;
        private static float debugUntil;

        /// <summary>Fuer den eigenen Spieler direkt, fuer Mitspieler ueber die Netzwerkdaten der Figur.</summary>
        internal static bool Has(Character c, string id)
        {
            if (!(c is Player p) || p == null) return false;
            long bit = 1L << byId[id].Index;
            if (p == Player.m_localPlayer) return p == localOwner && (localMask & bit) != 0;
            var nv = NView(p);
            return nv != null && nv.IsValid() && (nv.GetZDO().GetLong(ZdoKey, 0L) & bit) != 0;
        }

        internal static void SetDebug(Fx fx) { debugFx = fx; debugUntil = Time.time + 600f; }

        /// <summary>remaining: Effekt -> Restzeit der laengsten Mahlzeit. Gleicher Effekt zaehlt nur einmal.</summary>
        internal static void Apply(Player p, Dictionary<Fx, float> remaining)
        {
            if (debugFx != null)
            {
                if (Time.time < debugUntil) remaining[debugFx] = debugUntil - Time.time; else debugFx = null;
            }
            var man = p.GetSEMan();
            long mask = 0;
            foreach (var fx in remaining.Keys) mask |= 1L << fx.Index;
            localOwner = p;
            localMask = mask;

            foreach (var old in man.GetStatusEffects().OfType<SE_Spice>().ToList())
                if ((mask & (1L << old.Fx.Index)) == 0) man.RemoveStatusEffect(old.NameHash(), true);
            foreach (var kv in remaining)
            {
                var t = Template(kv.Key);
                if (man.GetStatusEffect(t.NameHash()) is SE_Spice running) running.Remaining = kv.Value;
                else if (man.AddStatusEffect(t, false, 0, 0f, -1) is SE_Spice added) added.Remaining = kv.Value;
            }

            if (Has(p, "K26")) man.RemoveStatusEffect(SEMan.s_statusEffectWet, true);
            if (Has(p, "E9") && EnvMan.IsDay()) man.RemoveStatusEffect(SEMan.s_statusEffectCold, true);

            var nv = NView(p);
            if (nv != null && nv.IsValid() && nv.IsOwner() && nv.GetZDO().GetLong(ZdoKey, 0L) != mask) nv.GetZDO().Set(ZdoKey, mask);
        }

        private static SE_Spice Template(Fx fx)
        {
            if (templates[fx.Index] != null) return templates[fx.Index];
            var s = ScriptableObject.CreateInstance<SE_Spice>();
            s.name = "HH_SE_" + fx.Id;
            s.hideFlags = HideFlags.HideAndDontSave;
            s.Fx = fx;
            s.m_name = fx.NameToken;
            s.m_tooltip = fx.DescToken;
            s.m_icon = SpiceIcons.ForEffect(fx);
            fx.Setup?.Invoke(s);
            return templates[fx.Index] = s;
        }

        internal static void AddTranslations(Dictionary<string, string> de, Dictionary<string, string> en)
        {
            foreach (var fx in All)
            {
                string desc = fx.DescToken.Substring(1), name = fx.NameToken.Substring(1);
                de[desc] = fx.De; en[desc] = fx.En;
                if (fx.B < 0 && fx.Glaze < 0) continue;
                de[name] = fx.NameDe; en[name] = fx.NameEn;
            }
        }
    }

    /// <summary>Statuseffekt einer Wuerzung. Dauer kommt von der Mahlzeit, nicht von m_ttl.</summary>
    public class SE_Spice : SE_Stats
    {
        internal SpiceEffects.Fx Fx;
        internal float Remaining, MeleeBonus, BackstabBonus, AxeStamina, PickaxeStamina, MeleeStamina;
        internal float PoisonTaken = 1f, FrostTaken = 1f, FireTaken = 1f;

        public override string GetIconText() => GetTimeString(Remaining);
        public override string GetTooltipString() => m_tooltip;

        public override void ModifyAttack(Skills.SkillType skill, ref HitData hitData)
        {
            base.ModifyAttack(skill, ref hitData);
            if (MeleeBonus > 0f && IsMelee(skill)) hitData.m_damage.Modify(1f + MeleeBonus);
            if (BackstabBonus > 0f && hitData.m_backstabBonus > 1f) hitData.m_backstabBonus *= 1f + BackstabBonus;
        }

        /// <summary>Eingehender Treffer, bevor das Spiel Resistenzen und Ruestung verrechnet.</summary>
        public override void OnDamaged(HitData hit, Character attacker)
        {
            base.OnDamaged(hit, attacker);
            hit.m_damage.m_poison *= PoisonTaken;
            hit.m_damage.m_frost *= FrostTaken;
            hit.m_damage.m_fire *= FireTaken;
        }

        private static bool IsMelee(Skills.SkillType s) => s == Skills.SkillType.Swords || s == Skills.SkillType.Knives || s == Skills.SkillType.Clubs
            || s == Skills.SkillType.Polearms || s == Skills.SkillType.Spears || s == Skills.SkillType.Axes || s == Skills.SkillType.Unarmed;

        public override void ModifyAttackStaminaUsage(float baseStaminaUse, ref float staminaUse)
        {
            base.ModifyAttackStaminaUsage(baseStaminaUse, ref staminaUse);
            if (AxeStamina == 0f && PickaxeStamina == 0f && MeleeStamina == 0f) return;
            var w = (m_character as Humanoid)?.GetCurrentWeapon();
            if (w == null) return;
            if (IsMelee(w.m_shared.m_skillType)) staminaUse += baseStaminaUse * MeleeStamina;
            if (w.m_shared.m_skillType == Skills.SkillType.Axes) staminaUse += baseStaminaUse * AxeStamina;
            if (w.m_shared.m_skillType == Skills.SkillType.Pickaxes) staminaUse += baseStaminaUse * PickaxeStamina;
        }
    }
}
