using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;

namespace HerbsAndHives
{
    [BepInPlugin(Guid, "Herbs & Hives", Version)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    public class HerbsAndHives : BaseUnityPlugin
    {
        public const string Guid = "pscht.herbsandhives";
        public const string Version = "0.11.1";
        internal const string SecGeneral = "1 - General";

        internal static HerbsAndHives Instance;
        private Harmony harmony;
        internal static ConfigEntry<bool> DumpOnSpawn;
        internal static ConfigEntry<string> Language;

        private void Awake()
        {
            Instance = this;
            DumpOnSpawn = Config.Bind(SecGeneral, "DumpOnSpawn", false,
                "Write all vanilla food, recipes, cooking conversions and some game fields to BepInEx/HerbsAndHives_dump.txt once per game start (developer tool). Console command: hh_dump");
            Language = Config.Bind(SecGeneral, "Language", "Auto", new ConfigDescription("Mod texts: Auto (German for German game language, else English), German or English.",
                new AcceptableValueList<string>("Auto", "German", "English")));
            Herbs.BindConfig(Config);
            Farming.BindConfig(Config);
            Seasoning.BindConfig(Config);
            SpiceBook.BindConfig(Config);
            Bees.BindConfig(Config);
            WaxCare.BindConfig(Config);
            Pollen.BindConfig(Config);
            Splits.BindConfig(Config);
            Pollination.BindConfig(Config);
            WildNests.BindConfig(Config);

            harmony = new Harmony(Guid);
            harmony.PatchAll();
            CommandManager.Instance.AddConsoleCommand(new DumpCommand());
            CommandManager.Instance.AddConsoleCommand(new FxCommand());
            CommandManager.Instance.AddConsoleCommand(new BookCommand());
            CommandManager.Instance.AddConsoleCommand(new WaxCommand());
            CommandManager.Instance.AddConsoleCommand(new BeesCommand());
            CommandManager.Instance.AddConsoleCommand(new NestsCommand());
            CommandManager.Instance.AddConsoleCommand(new SplitCommand());
            CommandManager.Instance.AddConsoleCommand(new PlantsCommand());
            AddTranslations();
            if (Herbs.Enabled.Value || Bees.Enabled.Value) PrefabManager.OnVanillaPrefabsAvailable += OnPrefabs;
            if (Herbs.Enabled.Value) ZoneManager.OnVanillaLocationsAvailable += OnLocations;
            Logger.LogInfo("Herbs & Hives " + Version + " registration complete");
        }

        private void OnPrefabs()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnPrefabs;
            Seasoning.PatchOtherMods(harmony);
            if (Herbs.Enabled.Value) { Herbs.RegisterPrefabs(); Herbs.RegisterVegetation(false); if (Farming.Enabled.Value) Farming.RegisterPrefabs(); }
            if (Bees.Enabled.Value) { Bees.RegisterPrefabs(); try { WaxCare.RegisterPrefabs(); } catch (System.Exception e) { Warn("Bienenwachs: " + e.Message); } try { Pollen.RegisterPrefabs(); } catch (System.Exception e) { Warn("Pollen: " + e.Message); } try { WildNests.RegisterPrefabs(); } catch (System.Exception e) { Warn("Wilde Nester: " + e); } }
        }

        private void OnLocations()
        {
            ZoneManager.OnVanillaLocationsAvailable -= OnLocations;
            Herbs.RegisterVegetation(true);
        }

        private void AddTranslations()
        {
            var de = new Dictionary<string, string>();
            var en = new Dictionary<string, string>();
            Herbs.AddTranslations(de, en);
            Farming.AddTranslations(de, en);
            SpiceEffects.AddTranslations(de, en);
            Seasoning.AddTranslations(de, en);
            Bees.AddTranslations(de, en);
            SpiceBook.AddTranslations(de, en);
            WaxCare.AddTranslations(de, en);
            Pollen.AddTranslations(de, en);
            Splits.AddTranslations(de, en);
            Pollination.AddTranslations(de, en);
            WildNests.AddTranslations(de, en);
            var loc = new CustomLocalization(Info.Metadata);
            var mode = Language.Value;
            foreach (var lang in new[] { "English", "German", "Swedish", "French", "Italian", "Spanish", "Russian", "Romanian", "Bulgarian",
                "Macedonian", "Finnish", "Danish", "Norwegian", "Icelandic", "Turkish", "Lithuanian", "Czech", "Hungarian", "Slovak", "Polish",
                "Dutch", "Portuguese_European", "Portuguese_Brazilian", "Chinese", "Chinese_Trad", "Japanese", "Korean", "Hindi", "Thai",
                "Abenaki", "Croatian", "Georgian", "Greek", "Serbian", "Ukrainian", "Latvian" })
            {
                bool german = mode == "German" || (mode != "English" && lang == "German");
                loc.AddTranslation(lang, german ? de : en);
            }
            LocalizationManager.Instance.AddLocalization(loc);
        }

        internal static void Log(string msg) => Instance.Logger.LogInfo(msg);
        internal static void Warn(string msg) => Instance.Logger.LogWarning(msg);
    }
}
