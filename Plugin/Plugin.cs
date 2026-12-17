using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace LimbusCompanyItems
{
    /// <summary>A tuning value that isn't in the config (CJ: only what a player would tune goes there).</summary>
    internal sealed class Fixed<T>
    {
        internal readonly T Value;
        internal Fixed(T v) { Value = v; }
    }

    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("REPOLib", BepInDependency.DependencyFlags.HardDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "bigbootyteam.limbuscompanyitems";
        public const string Name = "LimbusCompanyItems";
        public const string Version = "0.2.4";   // keep in sync with manifest.json

        internal static ManualLogSource Log;

        // ---- F-04-10-13 Pink Shoes ------------------------------------------------------------------
        internal static ConfigEntry<bool> PinkSpawns;
        internal static ConfigEntry<int> PinkValueMin, PinkValueMax;
        internal static Fixed<float> PinkLineMin, PinkLineMax, PinkWalkSpeed, PinkRunDistance, PinkCharmRange;
        internal static ConfigEntry<bool> PinkScreen;
        internal static Fixed<float> PinkScreenIntensity;

        // ---- Tanglecleaver -----------------------------------------------------------------------------
        internal static ConfigEntry<bool> LeiHengEnabled;
        internal static ConfigEntry<float> LeiHengPrice, LeiHengCooldown;
        internal static Fixed<float> LeiHengPush, LeiHengLoose, LeiHengVolume;
        internal static ConfigEntry<int> LeiHengDamage;

        // ---- Book of Vengeance ---------------------------------------------------------------------------
        internal static ConfigEntry<bool> VengeanceEnabled;
        internal static Fixed<bool> VengeanceMonsterOnly;
        internal static ConfigEntry<float> VengeancePrice;
        internal static ConfigEntry<int> VengeanceCap;

        // ---- Golden Urn, Ancient Effigy ----------------------------------------------------------------------
        internal static ConfigEntry<bool> UrnSpawns, EffigySpawns;
        internal static ConfigEntry<bool> VestigeSpawns, ChanceSpawns;
        internal static ConfigEntry<int> ChanceValueMin, ChanceValueMax;
        internal static ConfigEntry<bool> PrescriptSpawns;
        internal static ConfigEntry<int> PrescriptValueMin, PrescriptValueMax;
        internal static ConfigEntry<bool> StallSpawns;
        internal static ConfigEntry<int> StallValueMin, StallValueMax, StallHealthCost;
        internal static Fixed<int> StallBlastDamage = new Fixed<int>(50);
        internal static Fixed<int>[] VestigeMin, VestigeMax;
        internal static Fixed<float>[] VestigeWeight;
        internal static ConfigEntry<int> UrnValueMin, UrnValueMax, UrnBoost, EffigyValueMin, EffigyValueMax, EffigyBonus;

        // ---- Caduceus (Rien) -------------------------------------------------------------------------------
        internal static ConfigEntry<bool> CaduceusEnabled;
        internal static ConfigEntry<float> CaduceusPrice;
        internal static Fixed<float> CaduceusThrustPush, CaduceusThrustCooldown, CaduceusRapierThrust, CaduceusLanceThrust;
        internal static Fixed<float>[] CaduceusDamage, CaduceusWeight, CaduceusKnockback;

        // ---- Erli ---------------------------------------------------------------------------------------------
        internal static ConfigEntry<bool> ErliEnabled;
        internal static ConfigEntry<float> ErliPrice;

        // ---- Laevateinn -------------------------------------------------------------------------------------
        internal static ConfigEntry<bool> LaevEnabled;
        internal static ConfigEntry<float> LaevPrice;
        internal static Fixed<float> LaevLight, LaevGlow, LaevKnock, LaevFlySpeed;
        internal static Fixed<int> LaevPieceDamage;
        internal static Fixed<float>[] LaevDamage;

        static readonly AcceptableValueRange<float> PriceRange = new AcceptableValueRange<float>(0.1f, 20f);

        /// <summary>The key = value lines of a section this config file still has under an old name, if the new name isn't there yet.</summary>
        System.Collections.Generic.Dictionary<string, string> OldSection(string old, string now)
        {
            var found = new System.Collections.Generic.Dictionary<string, string>();
            try
            {
                if (!System.IO.File.Exists(Config.ConfigFilePath)) return found;
                var lines = System.IO.File.ReadAllLines(Config.ConfigFilePath);
                if (System.Array.Exists(lines, l => l.Trim() == "[" + now + "]")) return found;
                bool inOld = false;
                foreach (var raw in lines)
                {
                    var l = raw.Trim();
                    if (l.StartsWith("[")) { inOld = l == "[" + old + "]"; continue; }
                    if (!inOld || l.Length == 0 || l.StartsWith("#")) continue;
                    int eq = l.IndexOf('=');
                    if (eq > 0) found[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
                }
                if (found.Count > 0) Log.LogInfo($"Moved {found.Count} setting(s) from [{old}] to [{now}].");
            }
            catch (System.Exception e) { Log.LogWarning($"Couldn't read the old [{old}] settings: {e.Message}"); }
            return found;
        }

        private void Awake()
        {
            Log = Logger;
            // 0.1.0 called the shoes "Pink Shoes": carry that section's settings over the first time this version loads
            var oldShoes = OldSection("Pink Shoes", "Haunted Shoes");
            // numbers the player never changed follow the mod's defaults (see ConfigUpdate)
            try
            {
                if (System.IO.File.Exists(Config.ConfigFilePath))
                {
                    System.IO.File.WriteAllLines(Config.ConfigFilePath, ConfigUpdate.WithoutUntouched(System.IO.File.ReadAllLines(Config.ConfigFilePath)));
                    Config.Reload();
                }
            }
            catch (System.Exception ex) { Log.LogWarning("Couldn't bring the config's untouched numbers up to date: " + ex.Message); }
            const string p = "Haunted Shoes";
            PinkSpawns = Config.Bind(p, "SpawnsInLevels", true, "Levels can place them like any other valuable. Takes effect after a restart.");
            PinkValueMin = Config.Bind(p, "ValueMin", 1500, "Lowest value. Takes effect after a restart.");
            PinkValueMax = Config.Bind(p, "ValueMax", 3000, "Highest value. Takes effect after a restart.");
            PinkLineMin = new Fixed<float>(8f);
            PinkLineMax = new Fixed<float>(16f);
            PinkWalkSpeed = new Fixed<float>(1f);
            PinkCharmRange = new Fixed<float>(20f);
            PinkRunDistance = new Fixed<float>(6f);

            PinkScreen = Config.Bind(p, "InLoveScreen", true, "While charmed, the wearer's own screen gets a pink vignette that beats like a heart, with small hearts drifting up at the edges. Only the wearer sees it.");
            PinkScreenIntensity = new Fixed<float>(1f);
            foreach (var kv in oldShoes)
                if (Config.ContainsKey(new ConfigDefinition(p, kv.Key))) Config[new ConfigDefinition(p, kv.Key)].SetSerializedValue(kv.Value);

            const string l = "Tanglecleaver";
            LeiHengEnabled = Config.Bind(l, "InShop", true, "Sell it in the shop. Takes effect after a restart; the host's setting decides.");
            LeiHengPrice = Config.Bind(l, "Price", 1.75f, new ConfigDescription("Its price, against REPO's sword's. Takes effect after a restart.", PriceRange));
            LeiHengDamage = Config.Bind(l, "IgniteDamage", 100, "Damage of the slash the chambers' blast makes. A plain swing does the sword's own damage.");
            LeiHengCooldown = Config.Bind(l, "IgniteCooldown", 1f, "Seconds before the chambers can go off again.");
            LeiHengPush = new Fixed<float>(14f);
            LeiHengLoose = new Fixed<float>(0.4f);
            LeiHengVolume = new Fixed<float>(0.9f);

            const string v = "Book of Vengeance";
            VengeanceEnabled = Config.Bind(v, "InShop", true, "Sell it in the shop. Takes effect after a restart; the host's setting decides.");
            VengeancePrice = Config.Bind(v, "Price", 2.5f, new ConfigDescription("Its price, against REPO's strength upgrade's. Takes effect after a restart.", PriceRange));
            VengeanceCap = Config.Bind(v, "MaxStrength", 10, "Most strength it can give, in strength upgrades. Each hit that takes health off you while it's in your inventory gives one.");
            VengeanceMonsterOnly = new Fixed<bool>(false);

            const string u = "Golden Urn";
            UrnSpawns = Config.Bind(u, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            UrnValueMin = Config.Bind(u, "ValueMin", 2000, "Lowest value. Takes effect after a restart.");
            UrnValueMax = Config.Bind(u, "ValueMax", 4000, "Highest value. Takes effect after a restart.");
            UrnBoost = Config.Bind(u, "BoostPercent", 20, "While it's in an extraction point when the extraction goes off, everything extracted there (the urn too) is worth this many percent more.");
            const string e = "Ancient Effigy";
            EffigySpawns = Config.Bind(e, "SpawnsInLevels", true, "Levels can place it like any other valuable. Takes effect after a restart.");
            EffigyValueMin = Config.Bind(e, "ValueMin", 2000, "Lowest value. Takes effect after a restart.");
            EffigyValueMax = Config.Bind(e, "ValueMax", 4000, "Highest value. Takes effect after a restart.");
            EffigyBonus = Config.Bind(e, "BonusLevels", 5, "While you hold it, you sprint as if you had this many more sprint speed upgrades.");

            const string ve = "Vestiges";
            VestigeSpawns = Config.Bind(ve, "SpawnsInLevels", true, "Levels can place them like any other small valuable. Takes effect after a restart.");
            int[] vMin = { 300, 500, 800, 1200, 2000 }, vMax = { 500, 800, 1200, 2000, 3500 };
            float[] vW = { 40f, 25f, 18f, 11f, 6f };
            VestigeMin = new Fixed<int>[5]; VestigeMax = new Fixed<int>[5]; VestigeWeight = new Fixed<float>[5];
            for (int i = 0; i < 5; i++)
            {
                VestigeMin[i] = new Fixed<int>(vMin[i]);
                VestigeMax[i] = new Fixed<int>(vMax[i]);
                VestigeWeight[i] = new Fixed<float>(vW[i]);
            }

            const string cc = "Chance and Choice";
            ChanceSpawns = Config.Bind(cc, "SpawnsInLevels", true, "Levels can place it like any other small valuable. Takes effect after a restart.");
            ChanceValueMin = Config.Bind(cc, "ValueMin", 1000, "Lowest value before the spin. Takes effect after a restart.");
            ChanceValueMax = Config.Bind(cc, "ValueMax", 2000, "Highest value before the spin. Takes effect after a restart.");
            const string pb = "Great Magicked Beeper";
            PrescriptSpawns = Config.Bind(pb, "SpawnsInLevels", true, "Levels can place it like any other small valuable. Takes effect after a restart.");
            PrescriptValueMin = Config.Bind(pb, "ValueMin", 1000, "Lowest value before any prescripts. Takes effect after a restart.");
            PrescriptValueMax = Config.Bind(pb, "ValueMax", 2000, "Highest value before any prescripts. Takes effect after a restart.");
            const string st = "Have You Become Strong";
            StallSpawns = Config.Bind(st, "SpawnsInLevels", true, "Levels can place it like any other tall valuable. Takes effect after a restart.");
            StallValueMin = Config.Bind(st, "ValueMin", 3000, "Lowest value. Takes effect after a restart.");
            StallValueMax = Config.Bind(st, "ValueMax", 5000, "Highest value. Takes effect after a restart.");
            StallHealthCost = Config.Bind(st, "HealthPerSurgery", 20, "Max health each surgery takes, for +1 strength (max health never goes below 10).");

            const string rc = "Caduceus";
            CaduceusEnabled = Config.Bind(rc, "InShop", true, "Sell it in the shop. Takes effect after a restart; the host's setting decides.");
            CaduceusPrice = Config.Bind(rc, "Price", 1.3f, new ConfigDescription("Its price, against REPO's whip's. Takes effect after a restart.", PriceRange));
            CaduceusThrustPush = new Fixed<float>(9f);
            CaduceusThrustCooldown = new Fixed<float>(1f);
            CaduceusRapierThrust = new Fixed<float>(1.3f);
            CaduceusLanceThrust = new Fixed<float>(1.5f);
            int nf = Caduceus.Defaults.GetLength(0);
            CaduceusDamage = new Fixed<float>[nf]; CaduceusWeight = new Fixed<float>[nf]; CaduceusKnockback = new Fixed<float>[nf];
            for (int i = 0; i < nf; i++)
            {
                CaduceusDamage[i] = new Fixed<float>(Caduceus.Defaults[i, 0]);
                CaduceusWeight[i] = new Fixed<float>(Caduceus.Defaults[i, 1]);
                CaduceusKnockback[i] = new Fixed<float>(Caduceus.Defaults[i, 2]);
            }

            const string lv = "Laevateinn";
            const string er = "Erli";
            ErliEnabled = Config.Bind(er, "InShop", true, "Sell it in the shop. Takes effect after a restart; the host's setting decides.");
            ErliPrice = Config.Bind(er, "Price", 1.15f, new ConfigDescription("Its price, against REPO's baseball bat's. Takes effect after a restart.", PriceRange));
            LaevEnabled = Config.Bind(lv, "InShop", true, "Sell it in the shop. Takes effect after a restart; the host's setting decides.");
            LaevPrice = Config.Bind(lv, "Price", 2f, new ConfigDescription("Its price, against REPO's sword's. Takes effect after a restart.", PriceRange));
            float[] ld = { 1f, 1.5f, 2f, 3f };
            LaevDamage = new Fixed<float>[4];
            for (int i = 0; i < 4; i++) LaevDamage[i] = new Fixed<float>(ld[i]);
            LaevPieceDamage = new Fixed<int>(10);
            LaevKnock = new Fixed<float>(8f);
            LaevFlySpeed = new Fixed<float>(6f);
            LaevGlow = new Fixed<float>(1f);
            LaevLight = new Fixed<float>(1f);

            var harmony = new HarmonyLib.Harmony(Guid);
            // each on its own, so a game update that breaks one hook doesn't take every item down with it
            Patch(harmony, typeof(Patches), "the shared hooks");
            Patch(harmony, typeof(BookOfVengeance.HurtPatch), "Book of Vengeance");
            Patch(harmony, typeof(GoldenUrn.HaulPatch), "Golden Urn");
            Patch(harmony, typeof(Laevateinn.BatteryPatch), "Laevateinn");
            Patch(harmony, typeof(Prescript.Hooks), "Great Magicked Beeper");
            Patch(harmony, typeof(ArenaItems), "The arena");
            gameObject.AddComponent<HostSettings>();
            Try("Pink Shoes", PinkShoes.BuildAndRegister);
            Try("Tanglecleaver", LeiHengSword.BuildAndRegister);
            Try("Book of Vengeance", BookOfVengeance.BuildAndRegister);
            Try("Golden Urn", GiftLoot.BuildUrn);
            Try("Ancient Effigy", GiftLoot.BuildEffigy);
            Try("Vestiges", Vestige.BuildAndRegister);
            Try("Chance & Choice", ChanceAndChoice.BuildAndRegister);
            Try("Great Magicked Beeper", Prescript.BuildAndRegister);
            Try("Caduceus", Caduceus.BuildAndRegister);
            Try("Laevateinn", Laevateinn.BuildAndRegister);
            Try("Erli", Erli.BuildAndRegister);
            Patch(harmony, typeof(Erli.Hooks), "Erli");
            Try("Have You Become Strong?", SurgeryStall.BuildAndRegister);
            Patch(harmony, typeof(SurgeryStall.Patches), "Have You Become Strong?");
        }

        static void Patch(HarmonyLib.Harmony harmony, System.Type hooks, string what)
        {
            try { harmony.PatchAll(hooks); }
            catch (System.Exception e) { Log.LogError($"{what}: some of its hooks couldn't attach to the game (an update may have changed it): {e.Message}"); }
        }

        static void Try(string what, System.Action build)
        {
            try { build(); }
            catch (System.Exception e) { Log.LogError($"Could not add {what}: {e}"); }
        }
    }
}
