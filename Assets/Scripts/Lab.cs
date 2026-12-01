using UnityEngine;

/// <summary>What the Lab can research, grouped by branch (see Lab.Parents for the tree's shape).</summary>
public enum LabPerk
{
    // Atom
    Stability, StartOrbital, StartNeutrino, SecondWind,
    // Field
    Research, ExtraElectrons, StabilityPickup, NeutrinoPickup,
    // Discoveries
    RareChance, CharacterChance, UnlockHydrogen, UnlockArgon, UnlockRadium,
    // Discoveries: two upgrades per character, growing out of its unlock
    IonQuanta, IonNeutrino, NobleDash, NobleBlast, RadiantSides, RadiantWaves,
    // Discoveries: the later characters (their own upgrades are still to come). Saved by name: only append.
    UnlockConductive, UnlockHalogen, UnlockAlkali,
    // The Excited Atom (it took over NobleDash / NobleBlast, which keep their saved names),
    // and the Noble Atom's own two upgrades.
    UnlockExcited, NobleLinger, NobleProclaim,
    // The Discoveries root: Rare Finds and Mutations grow out of it.
    ProbabilityAmplitude,
    // The last three characters' own upgrades.
    ConductSuper, ConductPlating, HalogenReactivity, HalogenElectronegativity, AlkaliViolent, AlkaliBoomerang,
}

/// <summary>
/// The Lab: upgrades that carry over between runs ("experiments"), bought with Research Data.
/// A run pays (highest atomic number reached with real electrons + 2 x the level it ended on),
/// times the Research bonus. Everything is saved in PlayerPrefs. Purchases are permanent.
/// </summary>
public static class Lab
{
    const string DataKey = "Pendulum_LabData";
    const string RecordKey = "Pendulum_LabRecord";
    const string LevelPrefix = "Pendulum_Lab_";

    public static readonly Color DataColor = new Color(0.45f, 1f, 0.72f);

    // ---- what's saved, kept in memory: read once, dropped on every write (the Lab screen and the
    // game read these many times a frame).
    static readonly int PerkCount = System.Enum.GetValues(typeof(LabPerk)).Length;
    static readonly string[] LevelKeys = BuildLevelKeys();   // "Pendulum_Lab_" + the perk's name
    static readonly int[] levels = new int[PerkCount];
    static readonly bool[] levelKnown = new bool[PerkCount];
    static int data, equip;
    static bool dataKnown, equipKnown;

    static string[] BuildLevelKeys()
    {
        var keys = new string[PerkCount];
        foreach (LabPerk p in System.Enum.GetValues(typeof(LabPerk))) keys[(int)p] = LevelPrefix + p;
        return keys;
    }

    /// <summary>Drops the in-memory copies (after the saved data was changed from outside, e.g. a dev wipe).</summary>
    public static void ClearCache()
    {
        System.Array.Clear(levelKnown, 0, levelKnown.Length);
        dataKnown = equipKnown = false;
    }

    /// <summary>Play mode starts without a domain reload: statics outlive a Play session (see ProcMeshes).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay() => ClearCache();

    // Cost of each level ("fast": the whole Lab in roughly 20 runs).
    static readonly int[][] Costs =
    {
        new[] { 10, 20, 35 },          // Stability
        new[] { 20, 35, 50, 70 },      // StartOrbital
        new[] { 10, 15, 25 },          // StartNeutrino
        new[] { 40 },                  // SecondWind
        new[] { 8, 12, 20, 30, 40 },   // Research
        new[] { 10, 20, 30 },          // ExtraElectrons
        new[] { 10, 20, 30 },          // StabilityPickup (same as NeutrinoPickup)
        new[] { 10, 20, 30 },          // NeutrinoPickup
        new[] { 6, 10, 15, 20, 25 },   // RareChance
        new[] { 8, 12, 18, 24, 30 },   // CharacterChance
        new[] { 25 },                  // UnlockHydrogen
        new[] { 25 },                  // UnlockArgon
        new[] { 25 },                  // UnlockRadium
        new[] { 30 },                  // IonQuanta
        new[] { 30 },                  // IonNeutrino
        new[] { 30 },                  // NobleDash
        new[] { 30 },                  // NobleBlast
        new[] { 30 },                  // RadiantSides
        new[] { 30 },                  // RadiantWaves
        new[] { 25 },                  // UnlockConductive
        new[] { 25 },                  // UnlockHalogen
        new[] { 25 },                  // UnlockAlkali
        new[] { 25 },                  // UnlockExcited
        new[] { 30 },                  // NobleLinger
        new[] { 30 },                  // NobleProclaim
        new[] { 10 },                  // ProbabilityAmplitude
        new[] { 30 },                  // ConductSuper
        new[] { 30 },                  // ConductPlating
        new[] { 30 },                  // HalogenReactivity
        new[] { 30 },                  // HalogenElectronegativity
        new[] { 30 },                  // AlkaliViolent
        new[] { 30 },                  // AlkaliBoomerang
    };

    // ---- effect sizes (per level)
    public const float ResearchPerLevel = 0.10f;          // +10% data
    public const float StabilityPickupPerLevel = 0.05f;   // extra stability point chance per level, when a level starts hurt (up to 15%)
    public const float NeutrinoPickupPerLevel = 0.05f;    // neutrino pickup chance per level (5% base, up to 20%)
    public const float RareChancePerLevel = 0.01f;        // 5% base, up to 10%
    public const float CharacterChancePerLevel = 0.01f;   // 5% base, up to 10%
    public const float AmplitudePerMiss = 0.01f;          // +1% per missed rare / character roll (this run)

    // ------------------------------------------------------------- bank

    public static int Data
    {
        get
        {
            if (!dataKnown) { data = Mathf.Max(0, PlayerPrefs.GetInt(DataKey, 0)); dataKnown = true; }
            return data;
        }
        private set { PlayerPrefs.SetInt(DataKey, Mathf.Max(0, value)); PlayerPrefs.Save(); dataKnown = false; }
    }

    /// <summary>Most Research Data a single run has been worth.</summary>
    public static int Record => PlayerPrefs.GetInt(RecordKey, 0);

    public static void AddData(int amount)
    {
        if (amount > 0) Data += amount;
    }

    /// <summary>Records a run's worth; true if it beat the old record.</summary>
    public static bool SubmitRun(int value)
    {
        if (value <= Record) return false;
        PlayerPrefs.SetInt(RecordKey, value);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>What a run is worth: highest atomic number + 2 x level, with the Research bonus.</summary>
    public static int RunValue(int atomicNumber, int level) =>
        Mathf.RoundToInt((Mathf.Max(0, atomicNumber) + 2 * Mathf.Max(0, level)) * ResearchMultiplier);

    public static float ResearchMultiplier => 1f + ResearchPerLevel * Level(LabPerk.Research);

    /// <summary>Research Data still needed to buy every level not yet researched.</summary>
    public static int RemainingCost
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Costs.Length; i++)
                for (int lvl = Level((LabPerk)i); lvl < Costs[i].Length; lvl++) total += Costs[i][lvl];
            return total;
        }
    }

    /// <summary>Research Data needed to buy every level of every perk.</summary>
    public static int TotalCost
    {
        get
        {
            int total = 0;
            foreach (var levels in Costs) foreach (int c in levels) total += c;
            return total;
        }
    }

    // ---- dev tools (Pendulum > Dev menu in the editor)

    /// <summary>Dev: sets a perk's level directly (no cost, no discovery check). 0 forgets it.</summary>
    public static void DevSetLevel(LabPerk p, int level)
    {
        if (level <= 0) PlayerPrefs.DeleteKey(LevelKeys[(int)p]);
        else PlayerPrefs.SetInt(LevelKeys[(int)p], Mathf.Min(level, MaxLevel(p)));
        PlayerPrefs.Save();
        levelKnown[(int)p] = false;
    }

    /// <summary>Dev: forgets every researched perk and the equipped Excited Atom ability (the bank stays).</summary>
    public static void DevResetResearch()
    {
        foreach (LabPerk p in System.Enum.GetValues(typeof(LabPerk))) PlayerPrefs.DeleteKey(LevelKeys[(int)p]);
        PlayerPrefs.DeleteKey(EquipKey);
        PlayerPrefs.Save();
        ClearCache();
    }

    public static void DevSetData(int data) => Data = data;   // saves

    // ---- research that no longer exists

    /// <summary>Perks taken out of the Lab, by the name they were saved under, with their level costs.</summary>
    static readonly (string name, int[] costs)[] Retired =
    {
        ("HalogenHunter", new[] { 30 }),      // Radical Hunter: replaced by Increased Reactivity
        ("HalogenCorrosion", new[] { 30 }),   // Corrosion: replaced by Electronegativity
    };

    /// <summary>
    /// Gives back the Research Data spent on perks that were taken out, and forgets them (once:
    /// their saved levels are deleted). Called as the game starts.
    /// </summary>
    public static void RefundRetired()
    {
        int refund = 0;
        foreach (var (name, costs) in Retired)
        {
            string key = LevelPrefix + name;
            int level = Mathf.Clamp(PlayerPrefs.GetInt(key, 0), 0, costs.Length);
            for (int i = 0; i < level; i++) refund += costs[i];
            PlayerPrefs.DeleteKey(key);
        }
        if (refund <= 0) return;
        Data += refund;   // saves
        Debug.Log("Lab: refunded " + refund + " Research Data for research that was taken out.");
    }
    public static void DevClearRecord() { PlayerPrefs.DeleteKey(RecordKey); PlayerPrefs.Save(); }

    // ------------------------------------------------------------- perks

    public static int MaxLevel(LabPerk p) => Costs[(int)p].Length;
    public static int Level(LabPerk p)
    {
        int i = (int)p;
        if (!levelKnown[i]) { levels[i] = Mathf.Clamp(PlayerPrefs.GetInt(LevelKeys[i], 0), 0, MaxLevel(p)); levelKnown[i] = true; }
        return levels[i];
    }
    public static bool Maxed(LabPerk p) => Level(p) >= MaxLevel(p);
    public static int NextCost(LabPerk p) => Maxed(p) ? 0 : Costs[(int)p][Level(p)];

    public static int Branch(LabPerk p) => p <= LabPerk.SecondWind ? 0 : p <= LabPerk.NeutrinoPickup ? 1 : 2;

    // The tree forks: Atom and Field split after their root and merge again into a keystone
    // that needs both paths; Discoveries grows from Probability Amplitude into Rare Finds and Mutations,
    // and the characters fan out of Mutations.
    static readonly LabPerk[] NoParents = new LabPerk[0];
    static readonly LabPerk[] FromStability = { LabPerk.Stability };
    static readonly LabPerk[] AtomPaths = { LabPerk.StartOrbital, LabPerk.StartNeutrino };
    static readonly LabPerk[] FromResearch = { LabPerk.Research };
    static readonly LabPerk[] FieldPaths = { LabPerk.StabilityPickup, LabPerk.NeutrinoPickup };
    static readonly LabPerk[] FromAmplitude = { LabPerk.ProbabilityAmplitude };
    static readonly LabPerk[] FromMutations = { LabPerk.CharacterChance };
    static readonly LabPerk[] FromIon = { LabPerk.UnlockHydrogen };
    static readonly LabPerk[] FromNoble = { LabPerk.UnlockArgon };
    static readonly LabPerk[] FromExcited = { LabPerk.UnlockExcited };
    static readonly LabPerk[] FromRadiant = { LabPerk.UnlockRadium };
    static readonly LabPerk[] FromConductive = { LabPerk.UnlockConductive };
    static readonly LabPerk[] FromHalogen = { LabPerk.UnlockHalogen };
    static readonly LabPerk[] FromAlkali = { LabPerk.UnlockAlkali };

    /// <summary>The nodes it grows from; it opens once every one of them has a level. Empty for roots.</summary>
    public static LabPerk[] Parents(LabPerk p)
    {
        switch (p)
        {
            case LabPerk.StartOrbital:
            case LabPerk.StartNeutrino: return FromStability;
            case LabPerk.SecondWind: return AtomPaths;
            case LabPerk.StabilityPickup:
            case LabPerk.NeutrinoPickup: return FromResearch;
            case LabPerk.ExtraElectrons: return FieldPaths;
            case LabPerk.UnlockHydrogen:
            case LabPerk.UnlockArgon:
            case LabPerk.UnlockRadium:
            case LabPerk.UnlockConductive:
            case LabPerk.UnlockHalogen:
            case LabPerk.UnlockAlkali:
            case LabPerk.UnlockExcited: return FromMutations;
            case LabPerk.RareChance:
            case LabPerk.CharacterChance: return FromAmplitude;
            case LabPerk.IonQuanta:
            case LabPerk.IonNeutrino: return FromIon;
            case LabPerk.NobleDash:
            case LabPerk.NobleBlast: return FromExcited;
            case LabPerk.NobleLinger:
            case LabPerk.NobleProclaim: return FromNoble;
            case LabPerk.RadiantSides:
            case LabPerk.RadiantWaves: return FromRadiant;
            case LabPerk.ConductSuper:
            case LabPerk.ConductPlating: return FromConductive;
            case LabPerk.HalogenReactivity:
            case LabPerk.HalogenElectronegativity: return FromHalogen;
            case LabPerk.AlkaliViolent:
            case LabPerk.AlkaliBoomerang: return FromAlkali;
            default: return NoParents;   // Stability, Research, ProbabilityAmplitude
        }
    }

    public static bool IsOpen(LabPerk p)
    {
        foreach (LabPerk parent in Parents(p))
            if (Level(parent) < 1) return false;
        return true;
    }

    /// <summary>The character a perk unlocks (None for the others).</summary>
    public static GameManager.Character CharacterOf(LabPerk p) =>
        p == LabPerk.UnlockHydrogen ? GameManager.Character.Challenger
        : p == LabPerk.UnlockArgon ? GameManager.Character.Sluggish
        : p == LabPerk.UnlockRadium ? GameManager.Character.Spaceship
        : p == LabPerk.UnlockConductive ? GameManager.Character.Conductive
        : p == LabPerk.UnlockHalogen ? GameManager.Character.Halogen
        : p == LabPerk.UnlockAlkali ? GameManager.Character.Alkali
        : p == LabPerk.UnlockExcited ? GameManager.Character.Excited
        : GameManager.Character.None;

    /// <summary>Every character the Lab can unlock, in the order the chooser shows them.</summary>
    public static readonly GameManager.Character[] Characters =
    {
        GameManager.Character.Challenger, GameManager.Character.Sluggish, GameManager.Character.Spaceship,
        GameManager.Character.Excited, GameManager.Character.Conductive, GameManager.Character.Halogen,
        GameManager.Character.Alkali,
    };

    /// <summary>A character can only be researched once it has been met in a run (it's in the Index).</summary>
    public static bool Discovered(LabPerk p)
    {
        GameManager.Character c = CharacterOf(p);
        return c == GameManager.Character.None || Codex.Seen(Codex.Upgrade(GameManager.CharacterCard(c)));
    }

    public static bool CanBuy(LabPerk p) => IsOpen(p) && Discovered(p) && !Maxed(p) && Data >= NextCost(p);

    public static bool Buy(LabPerk p)
    {
        if (!CanBuy(p)) return false;
        int cost = NextCost(p);
        Data -= cost;
        PlayerPrefs.SetInt(LevelKeys[(int)p], Level(p) + 1);
        PlayerPrefs.Save();
        levelKnown[(int)p] = false;
        return true;
    }

    // ------------------------------------------------------------- characters

    public static bool CharacterUnlocked(GameManager.Character c)
    {
        switch (c)
        {
            case GameManager.Character.Challenger: return Level(LabPerk.UnlockHydrogen) > 0;
            case GameManager.Character.Sluggish: return Level(LabPerk.UnlockArgon) > 0;
            case GameManager.Character.Spaceship: return Level(LabPerk.UnlockRadium) > 0;
            case GameManager.Character.Conductive: return Level(LabPerk.UnlockConductive) > 0;
            case GameManager.Character.Halogen: return Level(LabPerk.UnlockHalogen) > 0;
            case GameManager.Character.Alkali: return Level(LabPerk.UnlockAlkali) > 0;
            case GameManager.Character.Excited: return Level(LabPerk.UnlockExcited) > 0;
            default: return true;
        }
    }

    public static bool Has(LabPerk p) => Level(p) > 0;

    // ------------------------------------------------------------- Excited Atom ability

    const string NobleEquipKey = "Pendulum_Lab_NobleEquip";
    const string EquipKey = NobleEquipKey;

    /// <summary>
    /// The Excited Atom brings one ability: the equipped one if researched, otherwise whichever
    /// is researched. Null when neither is.
    /// </summary>
    public static LabPerk? ExcitedAbility
    {
        get
        {
            if (!equipKnown) { equip = PlayerPrefs.GetInt(NobleEquipKey, (int)LabPerk.NobleDash); equipKnown = true; }
            var eq = (LabPerk)equip;
            if ((eq == LabPerk.NobleDash || eq == LabPerk.NobleBlast) && Has(eq)) return eq;
            if (Has(LabPerk.NobleDash)) return LabPerk.NobleDash;
            if (Has(LabPerk.NobleBlast)) return LabPerk.NobleBlast;
            return null;
        }
    }

    public static bool IsExcitedAbility(LabPerk p) => p == LabPerk.NobleDash || p == LabPerk.NobleBlast;

    /// <summary>Makes a researched ability the one the Excited Atom brings.</summary>
    public static bool Equip(LabPerk p)
    {
        if (!IsExcitedAbility(p) || !Has(p) || ExcitedAbility == p) return false;
        PlayerPrefs.SetInt(NobleEquipKey, (int)p);
        PlayerPrefs.Save();
        equipKnown = false;
        return true;
    }

    public static bool AnyCharacterUnlocked
    {
        get
        {
            foreach (var c in Characters)
                if (CharacterUnlocked(c)) return true;
            return false;
        }
    }
}
