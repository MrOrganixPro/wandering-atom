using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Owns the game loop: title, levels, stars, lives, pause, level complete, game over,
/// camera follow/shake, hit-stop and the scrolling background. Runs are not saved; only the
/// best level reached is remembered.
/// The HUD and menus are drawn by GameUI (UI Toolkit), which reads this class's state.
/// Created automatically when any scene loads, so it does not need to be in the scene.
/// </summary>
public partial class GameManager : MonoBehaviour
{
    public enum State { Title, Playing, Paused, LevelComplete, Upgrade, GameOver, Dying, Story }

    public static GameManager Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindFirstObjectByType<GameManager>() == null)
            new GameObject("GameManager").AddComponent<GameManager>();
    }

    /// <summary>
    /// Half width/height of the visible play plane in world units, round ViewCenter. While the
    /// camera leans the view is a little lopsided; this covers its farthest edge on each axis.
    /// </summary>
    public static Vector2 HalfExtents
    {
        get
        {
            Camera c = Camera.main;
            if (c == null) return new Vector2(9.8f, 5.5f);
            if (c.orthographic) return new Vector2(c.orthographicSize * c.aspect, c.orthographicSize);
            return View25D.PlaneHalfExtents(ViewCenter);
        }
    }

    /// <summary>World position at the center of the screen (ignoring camera shake).</summary>
    public static Vector2 ViewCenter
    {
        get
        {
            if (Instance != null) return Instance.viewCenter;
            Camera c = Camera.main;
            return c != null ? (Vector2)c.transform.position : Vector2.zero;
        }
    }

    const string LevelKey = "Pendulum_Level";
    const string BestKey = "Pendulum_BestLevel";
    const string UpgradeKeyPrefix = "Pendulum_Upg_";
    const string StorySeenKey = "Pendulum_StorySeen";

    public enum UpgradeType
    {
        Heal, MaxHealth, Speed, Torque, Orbital, BallArmor, Challenger, Sluggish,
        BallSize, PickupRange, Repel, Booster,
        Regeneration,              // rare
        Spaceship,                 // character
        FireRate, TurretRange,     // normal, only with the Spaceship
        Insight, CoinRecycler, HealthRecycler,  // rare
        Conductive,                             // character
        HopRange, HopCount, ChargeRate,         // normal, only with the Conductive
        Halogen,                                // character
        HalogenPull, HalogenGrasp, HalogenSnatch,  // normal, only with the Halogen
        Alkali,                                 // character
        AlkaliBlast, AlkaliRange,               // normal, only with the Alkali Metal
        Excited,                                // character
        AngularMomentum, GroundState,           // normal (Extras)
        Photoelectric, Resonance,               // rare
        AlkaliReload                            // normal, only with the Alkali Metal
    }

    /// <summary>
    /// Every upgrade belongs to exactly one tier:
    /// Normal (1 coin), Rare (1 coin, special card, rarely offered) and
    /// Character (1 coin, uncommon mystery box, at most one per run, changes how the game plays).
    /// </summary>
    public enum UpgradeTier { Normal, Rare, Character }

    /// <summary>The run's Character (at most one per run). Values are saved, so only append.</summary>
    public enum Character { None = 0, Challenger = 1, Sluggish = 2, Spaceship = 3, Conductive = 4, Halogen = 5, Alkali = 6, Excited = 7 }

    [Header("Rules")]
    [Tooltip("Base max health (before upgrades).")]
    public int startingLives = 3;
    [Tooltip("Stars needed on level N = this + ceil(N / levelsPerExtraStar).")]
    public int baseStarsPerLevel = 2;
    [Tooltip("The star requirement grows by one every this many levels.")]
    public int levelsPerExtraStar = 2;
    [Tooltip("How many stars exist on the map at the same time.")]
    public int maxActiveStars = 3;
    public float starMinDistance = 10f;
    public float starMaxDistance = 16f;
    [Tooltip("How much further away stars may appear per level.")]
    public float starDistancePerLevel = 1.2f;
    public float starMaxDistanceCap = 34f;
    public float starSpacing = 5f;
    public float levelCompleteDelay = 2.5f;

    [Header("Orbs (each adds a ball; all spawn at level start)")]
    [Tooltip("Orbs on level 1 and 2 (before the Sluggish multiplier).")]
    public int orbsPerLevel = 3;
    [Tooltip("One more orb spawns per level every this many levels (levels 4, 8, 12, ...).")]
    public int levelsPerExtraOrb = 4;
    public float orbMinDistance = 5f;
    public float orbMaxDistance = 14f;

    [Header("Hazards: Asteroids (no warning)")]
    public int asteroidUnlockLevel = 2;
    public Vector2 asteroidInterval = new Vector2(9f, 16f);
    public Vector2 asteroidRadius = new Vector2(2.5f, 4.5f);
    public Vector2 asteroidSpeed = new Vector2(0.4f, 1.1f);
    public int maxAsteroids = 4;

    [Header("Hazards: Gravity Wells (no warning)")]
    public int wellUnlockLevel = 4;
    public Vector2 wellInterval = new Vector2(22f, 35f);
    public float wellCoreRadius = 0.7f;
    public float wellPullRadius = 6.5f;
    [Tooltip("Pull strength on the level wells unlock (acceleration near the core before the core boost).")]
    public float wellPullStrength = 6f;
    [Tooltip("Pull strength added every level after wells unlock (no cap).")]
    public float wellPullPerLevel = 0.6f;
    [Tooltip("How much stronger the pull gets right next to the core than a plain linear falloff. "
           + "1 = linear (weak at the edge, strong in the middle); higher = much stronger close in.")]
    public float wellCorePullMultiplier = 2f;
    public Vector2 wellSpeed = new Vector2(0.3f, 0.6f);
    public int maxWells = 1;

    [Header("Coins (each = one upgrade choice after the level)")]
    public int coinsPerLevel = 1;
    public float coinMinDistance = 7f;
    public float coinMaxDistance = 15f;

    [Header("Hearts (extremely rare, only when hurt)")]
    [Tooltip("Chance that a level gets a heart at all (at most one per level).")]
    [Range(0f, 1f)] public float heartChancePerLevel = 0.08f;
    [Tooltip("Chance a level holds a neutrino pickup (before Lab research).")]
    [Range(0f, 1f)] public float neutrinoPickupChance = 0.05f;
    [Tooltip("Seconds into the level before the neutrino pickup appears (random in this range).")]
    public Vector2 neutrinoPickupDelay = new Vector2(8f, 25f);
    [Tooltip("Seconds spent hurt in the level before that heart appears.")]
    public float heartMinInterval = 35f;
    public float heartMaxInterval = 70f;
    public float heartMinDistance = 5f;
    public float heartMaxDistance = 10f;

    [Header("Upgrades")]
    public int upgradeChoices = 3;
    [Tooltip("Speed upgrade: top speed +this fraction each.")]
    public float speedPerUpgrade = 0.1f;
    [Tooltip("Speed upgrade: acceleration (thrust) +this fraction each.")]
    public float thrustPerUpgrade = 0.1f;
    public float torquePerUpgrade = 6f;
    [Tooltip("Each Torque upgrade also adds this much turning/braking authority (base 0.45, max 1).")]
    public float turnAuthorityPerTorque = 0.15f;
    [Tooltip("Ball Armor can be bought this many times (balls have at most 1 + this many hit points).")]
    public int maxBallArmorUpgrades = 2;
    [Tooltip("One Ball Armor purchase is unlocked ('banked') every this many levels.")]
    public int levelsPerBallArmor = 4;

    [Tooltip("Bigger Balls: ball size +this fraction per upgrade.")]
    public float ballSizePerUpgrade = 0.35f;
    [Header("Angular Momentum / Ground State (normal)")]
    [Tooltip("Angular Momentum: orbit speed added per level (0.4 = +40%).")]
    public float spinPerUpgrade = 0.4f;
    public int maxSpinUpgrades = 3;
    [Tooltip("Ground State: every energy level is this much closer per level (0.1 = 10%).")]
    public float groundStatePerUpgrade = 0.1f;
    public int maxGroundStateUpgrades = 3;
    [Header("Photoelectric Effect / Resonance (rare)")]
    [Tooltip("Photoelectric Effect: electrons knocked loose by a photon that does knock some loose.")]
    public int photoelectricElectrons = 1;
    [Tooltip("Photoelectric Effect: chance a collected photon knocks any loose. The card only says photons \"may\" "
           + "knock electrons loose; the odds and the count are deliberately not shown to the player.")]
    [Range(0f, 1f)] public float photoelectricChance = 0.5f;
    public float photoelectricMinDistance = 2f, photoelectricMaxDistance = 3.2f;
    public int maxBallSizeUpgrades = 3;
    [Tooltip("Pickup Range: extra reach (world units) for the thruster and every ball, per upgrade.")]
    public float pickupRangePerUpgrade = 0.6f;
    public int maxPickupRangeUpgrades = 3;
    [Tooltip("Repel / Emergency Booster: the first upgrade unlocks it, later ones make it stronger.")]
    public int maxRepelUpgrades = 5;
    public int maxBoosterUpgrades = 5;

    [Header("Rare Upgrades (special card, costs 1 coin)")]
    public int rareUnlockLevel = 3;
    [Tooltip("Chance a set of upgrade cards includes a rare one.")]
    [Range(0f, 1f)] public float rareChance = 0.05f;
    [Tooltip("Coin Recycler: orbs recycled (with full orbitals) per coin.")]
    public int orbsPerRecycledCoin = 5;
    [Tooltip("Health Recycler: orbs recycled (with full orbitals, while hurt) per heart restored.")]
    public int orbsPerRecycledHeart = 3;

    [Header("Orbitals (New Orbital upgrade: +2 electron slots each, no limit)")]
    [Tooltip("Rope length of the innermost shell.")]
    public float firstShellLength = 1.0f;
    [Tooltip("Each further shell sits this much farther out.")]
    public float shellLengthStep = 0.62f;
    [Tooltip("Quanta per level gained (for the rest of the run) for every energy level filled with electrons.")]
    public int coinsPerExtraShell = 1;

    [Header("Upgrade screen (each quantum flies to the center, spins up and opens)")]
    public float upgradeFlyTime = 0.6f;
    public float upgradeSpinTime = 1.6f;
    [Tooltip("Round start: the player's core flies from the map to the center of the screen.")]
    public float upgradeCoreFlyTime = 0.7f;
    [Tooltip("A picked upgrade curls into a ball and flies into the core (scaled like the other timings).")]
    public float upgradeAbsorbTime = 0.9f;
    [Tooltip("Round end: the core flies back to the map.")]
    public float upgradeCoreReturnTime = 0.6f;
    [Tooltip("Each further quantum of the same round plays this much faster (multiplier per pick).")]
    [Range(0.3f, 1f)] public float upgradeSpeedup = 0.72f;
    [Tooltip("The fastest it gets (fraction of the first quantum's timing).")]
    [Range(0.1f, 1f)] public float upgradeMinPace = 0.3f;

    [Header("Characters (uncommon mystery box, costs 1 coin, one per run)")]
    [FormerlySerializedAs("gameChangerUnlockLevel")] public int characterUnlockLevel = 5;
    [Tooltip("Chance a pick includes a Character box.")]
    [FormerlySerializedAs("gameChangerChance")]
    [Range(0f, 1f)] public float characterChance = 0.05f;
    public float mysteryRevealTime = 2.4f;
    [Tooltip("Lonely Ion: quanta per level on levels 1-5 (shells don't add any)...")]
    public int ionBaseQuanta = 2;
    [Tooltip("...and +1 quantum every this many levels after that (6-10: 3, 11-15: 4, ...).")]
    public int ionLevelsPerQuantum = 5;
    [Tooltip("Lonely Ion: free neutrinos every level it completes (on top of the flawless one).")]
    public int ionNeutrinosPerLevel = 1;
    [Tooltip("Lonely Ion: neutrino and stability pickup chances are multiplied by this.")]
    public float ionFindMultiplier = 2f;
    public int sluggishMaxBallArmor = 4;
    [Tooltip("Excited Atom: orbs per level are multiplied by this.")]
    [FormerlySerializedAs("sluggishOrbMultiplier")]
    public int excitedOrbMultiplier = 2;
    [Tooltip("Spaceship: Fire Rate upgrade, +this fraction of shots per second each.")]
    public float fireRatePerUpgrade = 0.25f;
    public int maxFireRateUpgrades = 5;
    [Tooltip("Spaceship: Turret Range upgrade, +this many world units each.")]
    public float turretRangePerUpgrade = 1f;
    public int maxTurretRangeUpgrades = 5;

    [Header("Music")]
    [Tooltip("Volume of the generative ambient score (0 = off).")]
    [Range(0f, 1f)] public float musicVolume = 0.4f;

    [Header("Camera & Look")]
    public float cameraSize = 7f;
    public float cameraSmoothTime = 0.25f;
    [Tooltip("Camera leads ahead of the moving pendulum by this many seconds of its velocity.")]
    public float cameraLookAhead = 0.35f;
    public Color backgroundCenter = new Color(0.10f, 0.12f, 0.22f);
    public Color backgroundEdge = new Color(0.02f, 0.02f, 0.05f);

    public State CurrentState => state;
    /// <summary>Set by GameUI while a full-screen overlay (the Index) is open: menu keys are ignored.</summary>
    public bool OverlayOpen { get; set; }
    public int Level => level;

    State state = State.Title;
    int level = 1, bestLevel = 1;
    int levelStartCoinProgress, levelStartHeartProgress;   // restored when a level is retried
    int lives, starsNeeded, starsCollected, starsSpawned;
    float levelTime, stateTime, shake, hitStop, heartTimer, asteroidTimer, wellTimer;
    bool heartAvailable;   // this level rolled its (rare) heart and hasn't spawned it yet
    readonly List<Pickup> stars = new List<Pickup>();
    readonly List<Pickup> orbs = new List<Pickup>();
    readonly List<Pickup> extras = new List<Pickup>();   // coins + hearts

    // Upgrades (saved).
    int upgMaxHealth, upgSpeed, upgTorque, upgOrbitals, upgBallArmor;
    int upgBallSize, upgPickupRange, upgRepel, upgBooster, upgRegen;
    int upgFireRate, upgTurretRange;
    int upgInsight, upgCoinRecycler, upgHealthRecycler;   // rare, once per run
    int upgSpin, upgGroundState;                          // normal
    int upgPhotoelectric, upgResonance;                   // rare, once per run
    int coinRecycleProgress, heartRecycleProgress;        // orbs recycled toward the next coin / heart
    int rarePity, characterPity;                          // Lab Probability Amplitude: rolls missed in a row this run
    int levelCoins, pendingChoices, choiceIndex, choiceTotal, refundTotal, offerVersion;
    readonly List<UpgradeType> offer = new List<UpgradeType>();
    Character character = Character.None;
    int appliedLayout = -1;
    int pickNumber;          // picks made so far this round (each plays faster)

    // The Lab: what this run is worth (paid out when it ends) and its once-per-run perks.
    int runMaxElectrons;           // highest atomic number reached with real electrons
    int runPaid;                   // Research Data already paid for this run (a retry only pays the difference)
    bool secondWindUsed;
    bool neutrinoPickupPending;
    float neutrinoPickupTimer;
    float ionNeutrinoTimer = -1f;   // Lab Ghost Trail: seconds until the Lonely Ion's guaranteed neutrino (< 0: none)
    public struct Payout { public int atomicNumber, level, value, gain, bank; public bool record; public float bonus; }
    /// <summary>The last run end's Research Data (shown on the game over screen).</summary>
    public Payout LastPayout { get; private set; }
    public int PayoutVersion { get; private set; }

    // Energy levels: filling a shell with electrons gives +1 quantum per level from the next level.
    const string ShellLessonKey = "Pendulum_ShellLessonSeen";
    const string NobleLessonKey = "Pendulum_NobleLessonSeen";
    // The first photon, electron and quantum ever collected each get a lesson; until then, a
    // trail of chevrons around the atom points at the nearest one (GameUI.Guide).
    const string PhotonLessonKey = "Pendulum_PhotonLessonSeen";
    const string ElectronLessonKey = "Pendulum_ElectronLessonSeen";
    const string QuantumLessonKey = "Pendulum_QuantumLessonSeen";

    /// <summary>Dev: the saved "already shown" flags of the lessons.</summary>
    public static readonly string[] TutorialKeys = { ShellLessonKey, NobleLessonKey, HalogenLessonKey, AlkaliLessonKey,
                                                     PhotonLessonKey, ElectronLessonKey, QuantumLessonKey };
    public static string StoryKey => StorySeenKey;

    const string HalogenLessonKey = "Pendulum_HalogenLessonSeen";
    const string AlkaliLessonKey = "Pendulum_AlkaliLessonSeen";

    /// <summary>The one-time lessons (the game freezes and the lines fade in one by one).</summary>
    public enum LessonKind { Shell, Noble, Halogen, Alkali, Photon, Electron, Quantum }
    public LessonKind TeachingKind { get; private set; }
    /// <summary>Goes up with every lesson shown (the UI rebuilds its lines when it changes).</summary>
    public int LessonVersion { get; private set; }
    readonly Queue<LessonKind> lessonQueue = new Queue<LessonKind>();
    int teachEndFrame = -1;
    int shellsFilled;              // this run
    int pendingNewQuanta;          // earned this level, placed from the next one
    int levelQuanta, newQuanta;    // this level
    bool teaching;
    float teachTime;

    // Neutrinos: earned by finishing a level without losing stability; each one opens a
    // locked petal for a single pick (a 4th, 5th or 6th upgrade). They stack without limit.
    int neutrinos;
    bool hurtThisLevel;            // stability was lost this level: no neutrino
    bool levelFlawless;            // the level just completed earned a neutrino
    bool upgradeFinishing;         // last pick made: absorbing it, then the core flies home
    int lastPickIndex = -1;
    UpgradeType lastPicked;
    int lastPickVersion;     // bumped on every pick (the UI shows what was taken)
    int mysteryIndex = -1;   // index in 'offer' of the mystery-box card, or -1

    public int MaxHealth => startingLives + upgMaxHealth + Lab.Level(LabPerk.Stability);
    /// <summary>
    /// Quanta per level from the next level on: the base, +1 for every energy level the player
    /// has filled with electrons this run. The Lonely Ion instead gets 2, +1 every 5 levels.
    /// </summary>
    public int CoinsPerLevel => character == Character.Challenger ? IonQuanta(level)
        : coinsPerLevel + shellsFilled * coinsPerExtraShell;
    int IonQuanta(int l) => ionBaseQuanta + (Lab.Has(LabPerk.IonQuanta) ? 1 : 0)   // Lab: Surplus Charge
                            + Mathf.Max(0, l - 1) / Mathf.Max(1, ionLevelsPerQuantum);
    /// <summary>Pickup chance multiplier (the Lonely Ion finds twice as many neutrinos and stability points).</summary>
    float FindMultiplier => character == Character.Challenger ? ionFindMultiplier : 1f;
    /// <summary>Neutrinos earned by the level just completed (flawless and/or the Lonely Ion's free one).</summary>
    public int LevelNeutrinos { get; private set; }
    public bool IsLonelyIon => character == Character.Challenger;
    /// <summary>Quanta placed in the current level (CoinsPerLevel when it started).</summary>
    public int LevelQuanta => levelQuanta;
    /// <summary>How many of this level's quanta are new (just earned by filling an energy level).</summary>
    public int NewQuantaThisLevel => newQuanta;
    /// <summary>Energy levels (shells) filled with electrons so far this run.</summary>
    public int ShellsFilled => shellsFilled;
    /// <summary>The game is frozen on the "energy level complete" lesson (first time ever).</summary>
    public bool Teaching => teaching;
    public float TeachTime => teachTime;
    int BallArmorCap => character == Character.Sluggish ? sluggishMaxBallArmor : maxBallArmorUpgrades;
    /// <summary>Ball Armor purchases banked so far (one per N levels reached) that haven't been spent.</summary>
    int BallArmorBanked => Mathf.Min(BallArmorCap, level / Mathf.Max(1, levelsPerBallArmor)) - upgBallArmor;
    public static UpgradeTier TierOf(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.Challenger:
            case UpgradeType.Sluggish:
            case UpgradeType.Spaceship:
            case UpgradeType.Conductive:
            case UpgradeType.Halogen:
            case UpgradeType.Alkali:
            case UpgradeType.Excited: return UpgradeTier.Character;
            case UpgradeType.Photoelectric:
            case UpgradeType.Resonance: return UpgradeTier.Rare;
            case UpgradeType.Regeneration:
            case UpgradeType.Insight:
            case UpgradeType.CoinRecycler:
            case UpgradeType.HealthRecycler: return UpgradeTier.Rare;
            default: return UpgradeTier.Normal;
        }
    }
    public static bool IsCharacter(UpgradeType u) => TierOf(u) == UpgradeTier.Character;
    public static bool IsRare(UpgradeType u) => TierOf(u) == UpgradeTier.Rare;
    /// <summary>
    /// The Character a character-only upgrade belongs to (offered only while playing as them),
    /// or None for everyone's upgrades and for the Character cards themselves.
    /// </summary>
    public static Character OwnerOf(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.FireRate:
            case UpgradeType.TurretRange: return Character.Spaceship;
            case UpgradeType.HopRange:
            case UpgradeType.HopCount:
            case UpgradeType.ChargeRate: return Character.Conductive;
            case UpgradeType.HalogenPull:
            case UpgradeType.HalogenGrasp:
            case UpgradeType.HalogenSnatch: return Character.Halogen;
            case UpgradeType.AlkaliBlast:
            case UpgradeType.AlkaliRange:
            case UpgradeType.AlkaliReload: return Character.Alkali;
            default: return Character.None;
        }
    }

    /// <summary>The Character card that gives this Character.</summary>
    public static UpgradeType CharacterCard(Character c) =>
        c == Character.Challenger ? UpgradeType.Challenger
        : c == Character.Sluggish ? UpgradeType.Sluggish
        : c == Character.Conductive ? UpgradeType.Conductive
        : c == Character.Halogen ? UpgradeType.Halogen
        : c == Character.Alkali ? UpgradeType.Alkali
        : c == Character.Excited ? UpgradeType.Excited : UpgradeType.Spaceship;

    // ------------------------------------------------------------- orbitals

    /// <summary>Electron slots per shell for this many New Orbitals (start: 2, each orbital +2).</summary>
    public static int[] ShellLayoutFor(int orbitals)
    {
        var caps = new List<int>();
        int slots = 2 + 2 * Mathf.Max(0, orbitals);
        for (int s = 0; slots > 0; s++)
        {
            int c = Mathf.Min(Elements.ShellSize(s), slots);
            caps.Add(c);
            slots -= c;
        }
        return caps.ToArray();
    }

    public static int ShellsFor(int orbitals) => ShellLayoutFor(orbitals).Length;

    /// <summary>Shells completely filled with slots (the first one always is).</summary>
    public static int FullShellsFor(int orbitals)
    {
        int[] caps = ShellLayoutFor(orbitals);
        int full = 0;
        for (int s = 0; s < caps.Length; s++) if (caps[s] >= Elements.ShellSize(s)) full++;
        return full;
    }

    float[] ShellLengthsFor(int count)
    {
        var lens = new float[count];
        for (int i = 0; i < count; i++) lens[i] = firstShellLength + i * shellLengthStep;
        return lens;
    }

    /// <summary>
    /// Challenger: one extra pick per level beaten (upgrades happen right after beating 'level'),
    /// plus one per ball upgrade bought (they are all taken away).
    /// </summary>
    int ChallengerRefunds => Mathf.Max(0, level) + upgBallArmor + upgBallSize + upgOrbitals;

    // ------------------------------------------------------- read-only state for the UI

    public int Lives => lives;
    public int Neutrinos => neutrinos;
    /// <summary>The level just completed was finished without losing stability (it earned a neutrino).</summary>
    public bool LevelFlawless => levelFlawless;
    public bool HasInsight => upgInsight > 0;
    public bool HasCoinRecycler => upgCoinRecycler > 0;
    public bool HasHealthRecycler => upgHealthRecycler > 0;
    public int CoinRecycleProgress => coinRecycleProgress;
    public int HeartRecycleProgress => heartRecycleProgress;
    public int OrbsPerRecycledCoin => Mathf.Max(1, orbsPerRecycledCoin);
    public int OrbsPerRecycledHeart => Mathf.Max(1, orbsPerRecycledHeart);
    /// <summary>Can an orb be picked up while the orbitals are full (it gets recycled)?</summary>
    public bool CanRecycleOrb => HasCoinRecycler || (HasHealthRecycler && lives < MaxHealth);
    public int StarsCollected => starsCollected;
    public int StarsNeeded => starsNeeded;
    public int LevelCoins => levelCoins;
    public int BestLevel => bestLevel;
    public float StateTime => stateTime;
    public float LevelTime => levelTime;
    public Character ActiveCharacter => character;
    public PendulumController Pendulum => pendulum;
    public IReadOnlyList<UpgradeType> Offer => offer;
    /// <summary>Changes every time a new set of upgrade cards is rolled.</summary>
    public int OfferVersion => offerVersion;
    public int MysteryIndex => mysteryIndex;
    public float MysteryRevealTime => mysteryRevealTime;
    public int ChoiceIndex => choiceIndex;
    /// <summary>Picks paid for with coins this round (refund picks come after these).</summary>
    public int CoinChoices => choiceTotal;
    public int RefundTotal => refundTotal;
    public int NextLevelStars => StarsForLevel(level + 1);

    // Upgrade screen timing: each quantum of a round plays faster than the one before.
    /// <summary>1 for the first quantum of a round, then faster (smaller) for each further one.</summary>
    public float PickPace => Mathf.Max(upgradeMinPace, Mathf.Pow(upgradeSpeedup, pickNumber));
    /// <summary>
    /// The upgrade screen's opening (the core flying in, the quantum flying in and spinning up, a
    /// Character box's reveal) runs at this share of the times set above (in the scene).
    /// </summary>
    const float UpgradeOpenPace = 0.6f;
    public float PickFlyTime => upgradeFlyTime * PickPace * UpgradeOpenPace;
    public int PickNumber => pickNumber;
    /// <summary>Picked upgrade flying into the core (after every pick, scaled by the pace).</summary>
    public float AbsorbTime => upgradeAbsorbTime * PickPace;
    public float CoreFlyTime => upgradeCoreFlyTime * UpgradeOpenPace;
    public float CoreReturnTime => upgradeCoreReturnTime;
    /// <summary>State time at which the quantum starts flying in: after the core arrives (first pick) or after the last pick was absorbed.</summary>
    public float PickStartTime => pickNumber == 0 ? CoreFlyTime : AbsorbTime;
    /// <summary>The last pick of the round was made: it is being absorbed, then the core flies back to the map.</summary>
    public bool UpgradeFinishing => upgradeFinishing;
    public int LastPickIndex => lastPickIndex;
    /// <summary>State time at which the atom opens and its upgrades can be picked.</summary>
    public float OfferOpenTime => PickStartTime + (upgradeFlyTime + upgradeSpinTime) * PickPace * UpgradeOpenPace;
    /// <summary>State time at which a Character box (if any) bursts open.</summary>
    public float MysteryOpenTime => OfferOpenTime + Mathf.Max(0.5f, mysteryRevealTime) * PickPace * UpgradeOpenPace;
    public UpgradeType LastPicked => lastPicked;
    public int LastPickVersion => lastPickVersion;

    PendulumController pendulum;
    EnemySpawner spawner;
    Music music;
    Camera cam;
    float camZ = -10f;
    Vector2 viewCenter, viewVel;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (postProfile != null) Destroy(postProfile);
    }

    void Start()
    {
        Time.timeScale = 1f;
        Lab.RefundRetired();   // Data back for any research that was taken out of the Lab

        pendulum = PendulumController.Instance != null ? PendulumController.Instance : FindFirstObjectByType<PendulumController>();
        if (pendulum == null) pendulum = new GameObject("Pendulum").AddComponent<PendulumController>();

        spawner = FindFirstObjectByType<EnemySpawner>();
        if (spawner == null) spawner = new GameObject("EnemySpawner").AddComponent<EnemySpawner>();
        if (spawner.pendulumController == null) spawner.pendulumController = pendulum;

        cam = Camera.main;
        viewCenter = pendulum.PivotPosition;
        SetupView();   // the 2.5D camera, lights and post-processing (GameManager.View25D.cs)

        BuildBackground();
        Sfx.Init(gameObject);
        if (GetComponent<GameUI>() == null) gameObject.AddComponent<GameUI>();
        ClearOldSave();
        bestLevel = Mathf.Max(1, PlayerPrefs.GetInt(BestKey, 1));
        ResetUpgrades();
        lives = MaxHealth;

        SetState(State.Title);
        StartMusic();
    }

    void StartMusic()
    {
        if (music == null) music = Music.Create(transform);
    }

    // ------------------------------------------------------ gameplay events

    public void OnPlayerHit()
    {
        if (state != State.Playing) return;
        lives--;
        hurtThisLevel = true;
        AddShake(0.5f);
        hitStop = 0.08f;
        Sfx.Play("hit");
        if (lives <= 0 && !secondWindUsed && Lab.Level(LabPerk.SecondWind) > 0)
        {
            // Lab: Second Wind. Once per run the core holds together at 1 stability: in slow motion
            // it almost blows apart, then lets it all out as a wave that clears the screen.
            secondWindUsed = true;
            lives = 1;
            float dur = Mathf.Clamp(Sfx.Length("secondWind"), 1f, 6f);
            pendulum.BeginSecondWind(dur);
            Sfx.Play("secondWind");
            GameUI.Announce(Loc.T("SECOND WIND", "İKİNCİ NEFES"), Color.white, dur + 0.6f, "");
            return;
        }
        if (lives <= 0) EndGame();
    }

    /// <summary>Second Wind's release: a wave from the core that destroys every enemy on screen.</summary>
    public void SecondWindBurst()
    {
        Vector2 c = pendulum.PivotPosition;
        Vector2 half = HalfExtents, vc = ViewCenter;
        float radius = 0f;   // out to the farthest corner of the view
        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = vc + new Vector2(i % 2 == 0 ? -half.x : half.x, i < 2 ? -half.y : half.y);
            radius = Mathf.Max(radius, Vector2.Distance(c, corner));
        }
        spawner.CancelWarnings();
        NobleWave.Spawn(c, radius + 0.5f, 1f, Color.white, false);   // a full push on dust and black holes
        ShockRing.Spawn(c, radius * 0.6f, Color.white);
        Sfx.Play("repel");
        Sfx.Play("explode", 0.6f);
        AddShake(0.9f);
    }

    public void AddShake(float amount) => shake = Mathf.Max(shake, amount);

    // --------------------------------------------------------------- update

    void Update()
    {
        float udt = GameTime.UnscaledDeltaTime;
        stateTime += udt;
        var kb = Keyboard.current;

        switch (state)
        {
            case State.Title:
                break;
            case State.Playing:
                if (teaching)
                {
                    // Frozen on the lesson (GameUI shows it and closes it via EndTeaching).
                    teachTime += udt;
                    break;
                }
                if (abilityAiming)
                {
                    // Frozen while the Noble Atom's ability is aimed (fired or cancelled from here).
                    UpdateAbilityAim();
                    break;
                }
                abilityCooldown = Mathf.Max(0f, abilityCooldown - Time.deltaTime);
                levelTime += Time.deltaTime;
                UpdateHazards(Time.deltaTime);
                UpdateHearts(Time.deltaTime);
                UpdateNeutrinoPickup(Time.deltaTime);
                CheckEnergyLevels();
                UpdateTraits(Time.deltaTime);
                bool abilityKey = kb != null && kb.spaceKey.wasPressedThisFrame;
#if UNITY_EDITOR
                if (ReplayHooks.Active) abilityKey = ReplayHooks.AbilityPress;   // a scripted regression replay (editor only)
#endif
                if (abilityKey && Ability != AbilityKind.None
                    && Time.frameCount != teachEndFrame && !teaching)
                    ToggleAbilityAim();
                if (character != Character.Challenger)
                    runMaxElectrons = Mathf.Max(runMaxElectrons, pendulum.ElectronTotal);
                break;
            case State.Upgrade:
                // Picks are made by clicking a petal (GameUI). After the last one, wait for the
                // core to absorb it and fly back to the map.
                if (upgradeFinishing && stateTime >= AbsorbTime + upgradeCoreReturnTime)
                {
                    upgradeFinishing = false;
                    Time.timeScale = 1f;
                    StartLevel(level + 1, false);
                }
                break;

            case State.LevelComplete:
                if (stateTime > levelCompleteDelay)
                {
                    if (levelCoins > 0) BeginUpgradeChoices();
                    else StartLevel(level + 1, false);
                }
                break;
            case State.Dying:
                if (!pendulum.IsAlive && stateTime > pendulum.meltdownTime + 1f)
                {
                    Sfx.Play("over", 0.8f);
                    PayResearch();
                    SetState(State.GameOver);
                }
                break;

        }

        if (music != null)
        {
            music.volume = state == State.Story ? 0f : musicVolume;
            music.lab = GameUI.LabOpen;
            music.muffled = state == State.Paused;
        }

        if (state != State.Paused && state != State.Upgrade)
        {
            if ((teaching || abilityAiming) && state == State.Playing) Time.timeScale = 0f;   // lesson / aiming an ability
            else if (pendulum != null && pendulum.SecondWinding && state == State.Playing) Time.timeScale = SecondWindSlowMo;
            else if (hitStop > 0f)
            {
                hitStop -= udt;
                Time.timeScale = 0.05f;
            }
            else
            {
                Time.timeScale = 1f;
            }
        }
    }

    void LateUpdate()
    {
        float udt = GameTime.UnscaledDeltaTime;
        UpdateCamera(udt);
        UpdateBackground(udt);
    }

}
