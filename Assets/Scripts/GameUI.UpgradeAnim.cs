using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Upgrade animations. On the upgrade screen every upgrade's icon is a small stage that can act
/// out what the upgrade does in under a second: the offers pop into their petals one after
/// another, each playing its animation once (a Character box plays it when it bursts open), and
/// it plays again every time the pointer comes onto the petal.
///
/// To give an upgrade an animation: add a kind to IconAnim, map the upgrade to it in AnimFor,
/// give it a length (and a sound, if any), build its layers in BuildStage and move them in
/// UpdateStage. Upgrades with no animation yet just sit still (IconAnim.None).
/// </summary>
public partial class GameUI
{
    enum IconAnim
    {
        None,
        Heartbeat,   // the Stability icons: the nucleus in the middle beats, lub-dub
        NewSlot,     // Max Stability: an empty stability slot (hollow core, a "+") pops open
        Divide,      // Electron Shower: the electron swells and divides in two, they spring apart and back ("x2")
        Dissolve,    // Clean Vacuum: the dust grain crumbles to specks, the slash sweeps across, it ghosts back
        Merge,       // Concentrated Light: two photons slide in and merge into one with a flash ("1/2")
        Glint,       // Neutrino Flux: the neutrino glints and turns once ("x5")
        Mutate,      // the Mutated rares: flickers green twice, swells in a green burst, settles
        Spin,        // the turning-arrow icons: one full turn the way the arrow points, flung fast and slowing
        Glow,        // Photoelectric, Excited: lights up and swells a little
        Shine,       // Noble Atom: a gleam sweeps across the sphere
        Dash,        // Speed: shoots off the petal's right end, comes back in from the left
        RingGrow,    // a reach growing: Pickup Range, Radiation Range, Zap Range, Bigger Blast
        RingShrink,  // Ground State: the orbit pulls in
        Repel,       // a shockwave bursts out of the ring
        Orbits,      // Lonely Ion: three particles race around the icon's three orbits
        Split,       // New Orbital: the electron opens into two empty slots, then closes back
        Bind,        // Electron Binding: two electrons held to a core by bonds that strengthen
        Grow,        // Bigger Electrons: a small electron swells up
        Volley,      // Radiant, Decay Rate: a shot from each of the trefoil's three blades, one after another
        Stretch,     // Longer Throw: the arrow's shaft lengthens, the head pushing ahead
        Boost,       // Booster: winds back, then lunges forward in a burst of flame
        Recycle,     // the Recyclers: the icon parts into the electrons it takes, then they merge back
        Flicker,     // Fast Charge: the bolt flashes bright twice, spitting sparks
        Arc,         // Conductive: three flashes, and a jagged arc leaps off the bolt each time
        Hops,        // Zap Hops: the link grows into a chain and a spark hops along it, link to link
        Pull,        // Halogen: an electron is drawn in from the side and snaps onto it
        Tug,         // Stronger Pull: the electron is yanked inward twice, wobbling
        Grasp,       // Wider Grasp: the reach grows (like Pickup Range) while bits are pulled in to it
        Snatch,      // Radical Snatch: a free radical darts in and is caught mid-flight
        Burst,       // Alkali Metal: the star flares and bursts like its throw's explosion, turning once
        Clock,       // Quick Recovery: the timer's hands sweep round (time flies), fast then slowing
        SeeThrough,  // Insight: the dust grain turns to a bright outline, seen through, then solid again
    }

    static IconAnim AnimFor(GameManager.UpgradeType u)
    {
        switch (u)
        {
            case GameManager.UpgradeType.MaxHealth: return IconAnim.NewSlot;
            case GameManager.UpgradeType.ElectronShower: return IconAnim.Divide;
            case GameManager.UpgradeType.CleanVacuum: return IconAnim.Dissolve;
            case GameManager.UpgradeType.ConcentratedLight: return IconAnim.Merge;
            case GameManager.UpgradeType.NeutrinoFlux: return IconAnim.Glint;
            case GameManager.UpgradeType.MutatedQuantum:
            case GameManager.UpgradeType.MutatedElectron: return IconAnim.Mutate;
            case GameManager.UpgradeType.StableField:
            case GameManager.UpgradeType.Heal:
            case GameManager.UpgradeType.Regeneration:
            case GameManager.UpgradeType.Resonance: return IconAnim.Heartbeat;
            case GameManager.UpgradeType.CoinRecycler:
            case GameManager.UpgradeType.HealthRecycler: return IconAnim.Recycle;
            case GameManager.UpgradeType.ChargeRate: return IconAnim.Flicker;
            case GameManager.UpgradeType.Conductive: return IconAnim.Arc;
            case GameManager.UpgradeType.HopCount: return IconAnim.Hops;
            case GameManager.UpgradeType.Halogen: return IconAnim.Pull;
            case GameManager.UpgradeType.HalogenPull: return IconAnim.Tug;
            case GameManager.UpgradeType.HalogenGrasp: return IconAnim.Grasp;
            case GameManager.UpgradeType.HalogenSnatch: return IconAnim.Snatch;
            case GameManager.UpgradeType.Alkali: return IconAnim.Burst;
            case GameManager.UpgradeType.Torque:
            case GameManager.UpgradeType.AngularMomentum: return IconAnim.Spin;
            case GameManager.UpgradeType.AlkaliReload: return IconAnim.Clock;
            case GameManager.UpgradeType.Photoelectric:
            case GameManager.UpgradeType.Excited: return IconAnim.Glow;
            case GameManager.UpgradeType.Sluggish: return IconAnim.Shine;
            case GameManager.UpgradeType.Speed: return IconAnim.Dash;
            case GameManager.UpgradeType.PickupRange:
            case GameManager.UpgradeType.TurretRange:
            case GameManager.UpgradeType.HopRange:
            case GameManager.UpgradeType.AlkaliBlast: return IconAnim.RingGrow;
            case GameManager.UpgradeType.GroundState: return IconAnim.RingShrink;
            case GameManager.UpgradeType.Repel: return IconAnim.Repel;
            case GameManager.UpgradeType.Challenger: return IconAnim.Orbits;
            case GameManager.UpgradeType.Orbital: return IconAnim.Split;
            case GameManager.UpgradeType.BallArmor: return IconAnim.Bind;
            case GameManager.UpgradeType.BallSize: return IconAnim.Grow;
            case GameManager.UpgradeType.Spaceship:
            case GameManager.UpgradeType.FireRate: return IconAnim.Volley;
            case GameManager.UpgradeType.AlkaliRange: return IconAnim.Stretch;
            case GameManager.UpgradeType.Booster: return IconAnim.Boost;
            case GameManager.UpgradeType.Insight: return IconAnim.SeeThrough;
            default: return IconAnim.None;
        }
    }

    /// <summary>
    /// How much faster than as written every upgrade animation runs. AnimLength and the cues are
    /// in animation time; a stage's clock runs this much faster than real time. Sounds timed to an
    /// animation are built at the same pace (Sfx.UpgradeAnimPace).
    /// </summary>
    const float AnimSpeed = 1f / Sfx.UpgradeAnimPace;

    /// <summary>Real seconds an animation takes to play.</summary>
    static float AnimSeconds(IconAnim a) => AnimLength(a) / AnimSpeed;

    /// <summary>The animation's length in animation time (see AnimSpeed).</summary>
    static float AnimLength(IconAnim a)
    {
        switch (a)
        {
            case IconAnim.Heartbeat: return 0.75f;
            case IconAnim.NewSlot: return 0.7f;
            case IconAnim.Divide: return 0.9f;
            case IconAnim.Dissolve: return 1.0f;
            case IconAnim.Merge: return 0.8f;
            case IconAnim.Glint: return 0.9f;
            case IconAnim.Mutate: return 1.0f;
            case IconAnim.Spin: return 0.85f;
            case IconAnim.Glow: return 0.9f;
            case IconAnim.Shine: return 0.8f;
            case IconAnim.Dash: return 0.7f;
            case IconAnim.RingGrow:
            case IconAnim.RingShrink: return 0.75f;
            case IconAnim.Repel: return 0.65f;
            case IconAnim.Orbits: return 1.1f;
            case IconAnim.Split: return 0.95f;
            case IconAnim.Bind: return 1.15f;
            case IconAnim.Grow: return 1.1f;
            case IconAnim.Volley: return VolleyGap * (VolleyBlades.Length - 1) + VolleyFlight + 0.05f;
            case IconAnim.Stretch: return 0.8f;
            case IconAnim.Boost: return 0.75f;
            case IconAnim.Recycle: return 1.1f;
            case IconAnim.Flicker: return FlickerGap + FlickerFade + 0.1f;
            case IconAnim.Arc: return FlickerGap * 2f + FlickerFade + 0.12f;
            case IconAnim.Hops: return 0.95f;
            case IconAnim.Pull: return 0.85f;
            case IconAnim.Tug: return 0.8f;
            case IconAnim.Grasp: return 0.9f;
            case IconAnim.Snatch: return 0.75f;
            case IconAnim.Burst: return 0.85f;
            case IconAnim.Clock: return 0.9f;
            case IconAnim.SeeThrough: return 1.0f;
            default: return 0f;
        }
    }

    /// <summary>The sound an upgrade's animation plays as it starts (null: silent), with its volume.</summary>
    static string AnimSound(GameManager.UpgradeType u, out float volume)
    {
        volume = 0.5f;
        switch (u)
        {
            case GameManager.UpgradeType.PickupRange: return "orb";      // what picking things up sounds like
            case GameManager.UpgradeType.Repel: volume = 0.55f; return "repel";
            case GameManager.UpgradeType.ElectronShower: volume = 0.5f; return "electronShower";   // two pickups, the second higher
            case GameManager.UpgradeType.CleanVacuum: volume = 0.5f; return "whoosh";              // as the slash sweeps (AnimCue)
            case GameManager.UpgradeType.ConcentratedLight: volume = 0.5f; return "star";          // as they merge (AnimCue)
            case GameManager.UpgradeType.NeutrinoFlux: volume = 0.6f; return "neutrinoLand";
            case GameManager.UpgradeType.MutatedQuantum:
            case GameManager.UpgradeType.MutatedElectron: volume = 0.55f; return "mutate";
            case GameManager.UpgradeType.StableField:
            case GameManager.UpgradeType.Heal:
            case GameManager.UpgradeType.MaxHealth:
            case GameManager.UpgradeType.Regeneration:
            case GameManager.UpgradeType.Resonance: volume = 0.55f; return "heartbeat";   // lub-dub with the beats
            case GameManager.UpgradeType.Torque:
            case GameManager.UpgradeType.AngularMomentum: volume = 0.45f; return "whirr"; // spun up, winding down
            case GameManager.UpgradeType.Challenger: volume = 0.5f; return "ionWhirl";    // its three particles racing round
            case GameManager.UpgradeType.AlkaliReload: volume = 0.5f; return "clockTicks"; // ticks with the hand, a ding as it stops
            case GameManager.UpgradeType.BallSize:   // (bigger electrons: grown like a reach)
            case GameManager.UpgradeType.TurretRange:
            case GameManager.UpgradeType.HopRange:
            case GameManager.UpgradeType.AlkaliBlast:
            case GameManager.UpgradeType.HalogenGrasp: volume = 0.45f; return "swell";   // a reach growing
            case GameManager.UpgradeType.GroundState: volume = 0.45f; return "shrink";   // ...or pulling in
            case GameManager.UpgradeType.Photoelectric:
            case GameManager.UpgradeType.Excited:
            case GameManager.UpgradeType.Sluggish:
            case GameManager.UpgradeType.Insight: volume = 0.5f; return "shimmer";       // lighting up
            case GameManager.UpgradeType.Orbital:
            case GameManager.UpgradeType.BallArmor: volume = 0.55f; return "clickOpen";   // a click apart (then "clickLock": see AnimCue)
            case GameManager.UpgradeType.Speed:
            case GameManager.UpgradeType.AlkaliRange:
            case GameManager.UpgradeType.HalogenPull: volume = 0.5f; return "whoosh";     // (again on the way back / the 2nd yank: AnimCue)
            // The Recyclers' burst-out sound depends on their electron count: built in BuildStage.
            case GameManager.UpgradeType.Spaceship:
            case GameManager.UpgradeType.FireRate: volume = 0.45f; return "shoot";   // and again for the second pair
            case GameManager.UpgradeType.Booster: volume = 0.55f; return "boost";   // as it lunges, not at the wind-up
            case GameManager.UpgradeType.ChargeRate:
            case GameManager.UpgradeType.Conductive: volume = 0.45f; return "conduct";   // with every flash
            case GameManager.UpgradeType.HopCount: volume = 0.4f; return "conduct";      // with every landing
            case GameManager.UpgradeType.Halogen: volume = 0.5f; return "orb";            // as it snaps on (an electron gained)
            case GameManager.UpgradeType.HalogenSnatch: volume = 0.45f; return "snap";    // as it's caught
            case GameManager.UpgradeType.Alkali: volume = 0.3f; return "explode";         // kept quiet, as it bursts
            default: return null;
        }
    }

    /// <summary>
    /// A second sound later in an upgrade's animation (none for most): New Orbital and Electron
    /// Binding lock back together with "clickLock", each at the moment its own animation does.
    /// </summary>
    static void AnimCue(GameManager.UpgradeType u, IconStage st)
    {
        float at;
        switch (u)
        {
            case GameManager.UpgradeType.Orbital: at = 0.78f * AnimLength(IconAnim.Split); break;   // the slots merge
            case GameManager.UpgradeType.BallArmor: at = 0.86f * AnimLength(IconAnim.Bind); break;  // the pair folds in
            case GameManager.UpgradeType.CleanVacuum:
                st.cues = new[] { DissolveSlash * AnimLength(IconAnim.Dissolve) };
                st.soundOnCue = true;
                return;
            case GameManager.UpgradeType.ConcentratedLight:
                st.cues = new[] { MergeAt * AnimLength(IconAnim.Merge) };
                st.soundOnCue = true;
                return;
            case GameManager.UpgradeType.Speed:
                st.cues = new[] { 0.42f * AnimLength(IconAnim.Dash) };   // coming back in from the left
                return;                                                   // (the same whoosh)
            case GameManager.UpgradeType.HalogenPull:
                st.cues = new[] { 0.38f };                                // the second yank
                return;
            case GameManager.UpgradeType.CoinRecycler:
            case GameManager.UpgradeType.HealthRecycler:
                st.cues = new[] { 0.72f * AnimLength(IconAnim.Recycle) }; // its swirl lands (0.12 s on) as the icon pops back
                st.cueSound = u == GameManager.UpgradeType.CoinRecycler ? "recycleQuanta" : "recycleStability";
                st.cueVolume = 0.55f;
                return;
            default: return;
        }
        st.cues = new[] { at };
        st.cueSound = "clickLock";
        st.cueVolume = 0.6f;
    }

    const float NewSlotCoreAlpha = 0.16f;   // Max Stability: how faint its empty middle is
    const float DivideApart = 26f;          // Electron Shower: how far the two halves spring apart (px)
    const int DissolveSpecks = 7;           // Clean Vacuum: specks the grain crumbles into
    const float DissolveSlash = 0.32f;      // ...and when the slash sweeps back in (fraction of the animation)
    const float MergeAt = 0.45f;            // Concentrated Light: when the two photons become one (fraction)
    const float MergeFrom = 34f;            // ...and how far apart they start (px)

    /// <summary>A label on the icon's shoulder ("+", "x2"...): stays when the animation rests.</summary>
    static void AddTag(IconStage st, string text, float size)
    {
        var l = Text(st.root, text, size, true, st.color);
        l.style.position = Position.Absolute;
        l.style.width = StageSize * 0.5f;
        l.style.height = StageSize * 0.4f;
        l.style.right = -StageSize * 0.12f;
        l.style.top = -StageSize * 0.08f;
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        st.tag = l;
    }

    const float DashReach = 70f;          // Speed: how far out it runs (px from the center, either side)
    const int DashGhosts = 2;             // ...and the fading copies trailing behind it
    const int RepelSparks = 6;
    const int OrbitTrail = 4;             // Lonely Ion: dots behind each racing particle
    // ...and where on its orbit each one starts: the orbits are tilted 0, 60 and 120 degrees, so
    // these put the three a third of a turn apart (at 0, 240 and 120 degrees), never side by side.
    static readonly float[] OrbitStart = { 0f, Mathf.PI, 0f };
    const float GrowRest = 0.45f;         // Electron Size: its resting size (of the icon's)...
    const float GrowEnd = 0.55f;          // ...grown (past full size, settling) by this far into it...
    const float GrowBack = 0.8f;          // ...held at full size until here, then easing back to rest
    const float SplitApart = 17f;         // New Orbital: each empty slot's distance from the center (px)
    const float BindApart = 30f;          // Electron Binding: each electron's distance from the core (px)
    const float BindElectron = 0.42f;     // ...their size (of the icon's), and the core's
    const float BindCore = 0.32f;
    const float VolleyGap = 0.12f;        // Radiant / Decay Rate: seconds between the blades' shots
    // ...the blades they leave from, in firing order (degrees, as drawn in ProcSprites.Trefoil):
    // top, lower right, lower left, so they go round clockwise.
    static readonly float[] VolleyBlades = { 90f, 330f, 210f };
    const float VolleyFlight = 0.34f;     // ...how long a shot flies
    const float VolleyReach = 62f;        // ...and how far (px from the center)
    const float StretchMore = 26f;        // Longer Throw: how much longer the arrow gets (px)
    const float BoostFire = 0.16f;        // Booster: when it lunges (after winding back)
    const float BoostBack = 8f;           // ...how far it winds back, and how far it lunges (px)
    const float BoostLunge = 22f;
    const int BoostSparks = 7;
    const float RecycleRing = 24f;        // Recyclers: the ring their electrons part into (px radius)
    const float RecycleElectron = 15f;    // ...and each electron's size (px)
    const float FlickerGap = 0.17f;       // Fast Charge / Conductive: seconds between flashes
    const float FlickerFade = 0.22f;      // ...how long a flash takes to die down
    const int FlickerSparks = 5;          // ...sparks thrown by each flash
    const int ArcSegments = 5;            // Conductive: the arc's jagged pieces
    const float ArcReach = 50f;           // ...how far it leaps (px from the center)
    const float HopApart = 30f;           // Zap Hops: the side links' distance from the middle one (px)
    const float HopSideScale = 0.72f;     // ...their size (they lie sideways, interlocking with it)
    const float HopHeight = 11f;          // ...how high the spark arcs between links (px)
    static readonly float[] HopLand = { 0.2f, 0.36f, 0.52f };   // ...when it lands: left, middle, right
    const float PullArrive = 0.38f;       // Halogen: when the drawn-in electron snaps on
    const float PullFrom = 52f;           // ...where it starts (px to the right)
    const int GraspBits = 7;              // Wider Grasp: bits pulled in from outside the reach
    const float SnatchCatch = 0.24f;      // Radical Snatch: when it's caught
    const float SnatchFrom = 58f;         // ...where it darts in from (px to the left)
    const float BurstAt = 0.14f;          // Alkali Metal: when it bursts (after flaring up)
    const int BurstSparks = 8;

    const float StageSize = 62f;          // the icon's size on a petal (px)
    const float OfferGap = -0.2f;         // the next offer pops in this long after the one before finishes
                                          // (negative: it overlaps the end of the last one a little)
    const float OfferFirstDelay = 0.06f;  // after the atom bursts open, before the first one
    const float AppearPopTime = 0.22f;     // the pop-in itself

    class IconStage
    {
        public IconAnim kind;
        public VisualElement root;        // StageSize square; the layers sit inside it
        public VisualElement icon;        // the upgrade's icon (or the part of it that stays put)
        public VisualElement core, glow, streak;
        public Label tag;                 // a label on its shoulder ("+", "x2", "1/2"...): always shown
        public VisualElement[] extra;     // more moving parts (ghosts, sparks, slots, electrons...)
        public VisualElement[] bonds;     // Electron Binding's two bonds; Conductive's arc pieces
        public Color color;
        public string sound;
        public float volume;
        public float[] cues;              // more plays of the sound, at these seconds in (ascending)
        public int nextCue;
        public bool mute;                 // playing without its sounds (a hover replay)
        public string cueSound;           // what the cues play (null: the stage's own sound)
        public float cueVolume;
        public bool soundOnCue;           // only at the cues, not as it starts
        public float t = -1f;             // seconds into the animation; < 0 at rest
    }

    /// <summary>The icon for 'u', built as the layers its animation moves.</summary>
    IconStage BuildStage(VisualElement parent, GameManager.UpgradeType u, Color color)
    {
        var st = new IconStage { kind = AnimFor(u), color = color };
        st.sound = AnimSound(u, out st.volume);
        st.root = Box(parent);
        st.root.style.width = st.root.style.height = StageSize;
        st.root.style.flexShrink = 0;
        switch (st.kind)
        {
            case IconAnim.Heartbeat:
                st.icon = Layer(st.root, ProcSprites.StabilityRing, StageSize, StageSize, color);
                st.core = Layer(st.root, ProcSprites.StabilityCore, StageSize, StageSize, color);
                if (u == GameManager.UpgradeType.StableField) AddTag(st, "\u00d74", StageSize * 0.3f);   // Stable Field: x4
                break;
            case IconAnim.NewSlot:
            {
                // The ring with nothing in it (like an empty slot in the HUD), and a "+" on its shoulder.
                st.icon = Layer(st.root, ProcSprites.StabilityRing, StageSize, StageSize, color);
                st.core = Layer(st.root, ProcSprites.StabilityCore, StageSize, StageSize, WithAlpha(color, NewSlotCoreAlpha));
                AddTag(st, "+", StageSize * 0.42f);
                break;
            }
            case IconAnim.Divide:
            {
                // The two it divides into (hidden at rest), then the electron itself and its "x2".
                st.extra = new VisualElement[2];
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i] = Layer(st.root, IconFor(u), StageSize * 0.8f, StageSize * 0.8f, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                AddTag(st, "\u00d72", StageSize * 0.3f);
                break;
            }
            case IconAnim.Dissolve:
            {
                // The dust grain, the specks it crumbles into (hidden at rest), and the slash over it.
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.extra = new VisualElement[DissolveSpecks];
                for (int i = 0; i < DissolveSpecks; i++)
                {
                    st.extra[i] = Layer(st.root, ProcSprites.Ball, 7f, 7f, color);
                    st.extra[i].style.opacity = 0f;
                }
                var slash = Layer(st.root, null, StageSize * 1.05f, 5f, Color.white);
                slash.style.backgroundColor = Color.Lerp(color, Color.white, 0.3f);
                Radius(slash, 2.5f);
                slash.style.rotate = new Rotate(-38f);
                st.core = slash;
                break;
            }
            case IconAnim.Merge:
            {
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.6f, StageSize * 1.6f, color);
                st.glow.style.opacity = 0f;
                st.extra = new VisualElement[2];
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i] = Layer(st.root, IconFor(u), StageSize * 0.75f, StageSize * 0.75f, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                AddTag(st, "1/2", StageSize * 0.26f);
                break;
            }
            case IconAnim.Glint:
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.streak = Layer(st.root, ProcSprites.NeutrinoGlint, StageSize, StageSize, Color.white);
                st.streak.style.opacity = 0f;
                AddTag(st, "\u00d75", StageSize * 0.3f);
                break;
            case IconAnim.Mutate:
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.9f, StageSize * 1.9f, GameManager.MutantGreen);
                st.glow.style.opacity = 0f;
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            case IconAnim.Glow:
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 2f, StageSize * 2f, color);
                st.glow.style.opacity = 0f;
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            case IconAnim.Shine:
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                // The gleam is clipped to the sphere: a round window over it.
                float d = StageSize * 0.96f;
                var window = Layer(st.root, null, d, d, Color.white);
                Radius(window, d * 0.5f);
                window.style.overflow = Overflow.Hidden;
                st.streak = Layer(window, ProcSprites.Glow, d * 0.42f, d * 1.7f, Color.white);
                st.streak.style.left = (d - d * 0.42f) * 0.5f;
                st.streak.style.top = (d - d * 1.7f) * 0.5f;
                st.streak.style.rotate = new Rotate(28f);
                st.streak.style.opacity = 0f;
                break;
            case IconAnim.Dash:
                st.extra = new VisualElement[DashGhosts];
                for (int i = DashGhosts - 1; i >= 0; i--)
                {
                    st.extra[i] = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            case IconAnim.RingGrow:
            case IconAnim.RingShrink:
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.4f, StageSize * 1.4f, color);
                st.glow.style.opacity = 0f;
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            case IconAnim.Repel:
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.core = Layer(st.root, ProcSprites.Ring, StageSize, StageSize, color);   // the shockwave
                st.core.style.opacity = 0f;
                st.extra = new VisualElement[RepelSparks];
                for (int i = 0; i < RepelSparks; i++)
                {
                    st.extra[i] = Layer(st.root, ProcSprites.Ball, 7f, 7f, Color.Lerp(color, Color.white, 0.5f));
                    st.extra[i].style.opacity = 0f;
                }
                break;
            case IconAnim.Orbits:
            {
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                // Per orbit: a head and its trail, heads last so they're on top.
                st.extra = new VisualElement[3 * (OrbitTrail + 1)];
                Color bright = Color.Lerp(color, Color.white, 0.6f);
                for (int j = OrbitTrail; j >= 0; j--)
                    for (int o = 0; o < 3; o++)
                    {
                        float size = j == 0 ? 9f : 9f * (1f - j / (OrbitTrail + 1.5f));
                        var dot = Layer(st.root, ProcSprites.Ball, size, size, j == 0 ? bright : color);
                        dot.style.opacity = 0f;
                        st.extra[o * (OrbitTrail + 1) + j] = dot;
                    }
                break;
            }
            case IconAnim.Split:
                st.extra = new VisualElement[2];
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i] = Layer(st.root, ProcSprites.ElectronSlot, StageSize * 0.5f, StageSize * 0.5f, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            case IconAnim.Bind:
            {
                // Bonds first (underneath), then the core, then the two electrons; the icon on top.
                st.bonds = new VisualElement[2];
                for (int i = 0; i < 2; i++)
                {
                    var b = Layer(st.root, null, BindApart, 2f, color);
                    b.style.backgroundColor = color;
                    b.style.opacity = 0f;
                    st.bonds[i] = b;
                }
                st.core = Layer(st.root, ProcSprites.Nucleus, StageSize * BindCore, StageSize * BindCore, Color.Lerp(color, Color.white, 0.3f));
                st.core.style.opacity = 0f;
                st.extra = new VisualElement[2];
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i] = Layer(st.root, IconFor(u), StageSize * BindElectron, StageSize * BindElectron, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            }
            case IconAnim.Grow:
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.5f, StageSize * 1.5f, color);
                st.glow.style.opacity = 0f;
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                SetScale(st.icon, GrowRest);   // it rests small: the animation only ever grows it
                SetScale(st.glow, GrowRest);
                break;
            case IconAnim.Volley:
            {
                // A shot per blade, under the icon, built like the atom's own: a soft stretched
                // glow with a thin bright core, turned to fly straight out along its blade.
                st.extra = new VisualElement[VolleyBlades.Length];
                for (int i = 0; i < VolleyBlades.Length; i++)
                {
                    var shot = Layer(st.root, null, 18f, 9f, color);
                    var glow = Layer(shot, ProcSprites.Glow, 18f, 9f, WithAlpha(color, 0.5f));
                    glow.style.left = 0f;
                    glow.style.top = 0f;
                    var core = Layer(shot, ProcSprites.Ball, 10f, 3f, Color.Lerp(color, Color.white, 0.55f));
                    core.style.left = 4f;
                    core.style.top = 3f;
                    shot.style.rotate = new Rotate(-VolleyBlades[i]);   // (screen angles run clockwise)
                    shot.style.opacity = 0f;
                    st.extra[i] = shot;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                var cues = new float[VolleyBlades.Length - 1];
                for (int i = 1; i < VolleyBlades.Length; i++) cues[i - 1] = i * VolleyGap;   // a shot sound for each
                st.cues = cues;
                break;
            }
            case IconAnim.Stretch:
            {
                // The shaft is a plain rounded bar (so it can stretch); the head is its own image.
                float half = StageSize * 0.5f;
                var shaft = Layer(st.root, null, (ProcSprites.ShaftHead - ProcSprites.ShaftTail) * half,
                                  ProcSprites.ShaftHalf * 2f * half, color);
                shaft.style.left = half + ProcSprites.ShaftTail * half;
                shaft.style.backgroundColor = color;
                Radius(shaft, ProcSprites.ShaftHalf * half);
                st.core = shaft;
                st.icon = Layer(st.root, ProcSprites.StraightArrowHead, StageSize, StageSize, color);
                break;
            }
            case IconAnim.SeeThrough:
                // Its icon is dust grain 0 (see IconFor); the outline traces the same shape.
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.core = Layer(st.root, ProcSprites.AsteroidOutline(0), StageSize, StageSize, Color.Lerp(color, Color.white, 0.4f));
                st.core.style.opacity = 0f;
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.5f, StageSize * 1.5f, color);
                st.glow.style.opacity = 0f;
                break;
            case IconAnim.Flicker:
            case IconAnim.Arc:
            {
                int flashes = st.kind == IconAnim.Arc ? 3 : 2;
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.6f, StageSize * 1.6f, color);
                st.glow.style.opacity = 0f;
                if (st.kind == IconAnim.Arc)
                {
                    st.bonds = new VisualElement[ArcSegments];
                    for (int i = 0; i < ArcSegments; i++)
                    {
                        var seg = Layer(st.root, null, 10f, 2.5f, Color.white);
                        seg.style.backgroundColor = Color.Lerp(color, Color.white, 0.6f);
                        seg.style.transformOrigin = new TransformOrigin(0f, Length.Percent(50f));
                        seg.style.opacity = 0f;
                        st.bonds[i] = seg;
                    }
                }
                st.extra = new VisualElement[FlickerSparks];
                for (int i = 0; i < FlickerSparks; i++)
                {
                    st.extra[i] = Layer(st.root, ProcSprites.Ball, 5f, 5f, Color.Lerp(color, Color.white, 0.5f));
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                var cues = new float[flashes - 1];
                for (int i = 1; i < flashes; i++) cues[i - 1] = i * FlickerGap;
                st.cues = cues;
                break;
            }
            case IconAnim.Hops:
            {
                // Side links (under the middle one, lying sideways like a chain), then the spark.
                st.bonds = new VisualElement[2];
                for (int i = 0; i < 2; i++)
                {
                    st.bonds[i] = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                    st.bonds[i].style.rotate = new Rotate(90f);
                    st.bonds[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.glow = Layer(st.root, ProcSprites.Glow, 22f, 22f, Color.Lerp(color, Color.white, 0.4f));
                st.core = Layer(st.root, ProcSprites.Ball, 7f, 7f, Color.white);
                st.glow.style.opacity = st.core.style.opacity = 0f;
                st.cues = HopLand;
                st.soundOnCue = true;
                break;
            }
            case IconAnim.Pull:
                st.extra = new VisualElement[1];
                st.extra[0] = Layer(st.root, ProcSprites.Electron, StageSize * 0.45f, StageSize * 0.45f, Pickup.OrbColor);
                st.extra[0].style.opacity = 0f;
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.5f, StageSize * 1.5f, color);
                st.glow.style.opacity = 0f;
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.cues = new[] { PullArrive };
                st.soundOnCue = true;
                break;
            case IconAnim.Tug:
                st.extra = new VisualElement[2];   // motion streaks behind it
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i] = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            case IconAnim.Grasp:
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.4f, StageSize * 1.4f, color);
                st.glow.style.opacity = 0f;
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.extra = new VisualElement[GraspBits];
                for (int i = 0; i < GraspBits; i++)
                {
                    st.extra[i] = Layer(st.root, ProcSprites.Ball, 6f, 6f, Color.Lerp(color, Color.white, 0.4f));
                    st.extra[i].style.opacity = 0f;
                }
                break;
            case IconAnim.Snatch:
                st.core = Layer(st.root, ProcSprites.Ring, StageSize * 0.8f, StageSize * 0.8f, Color.Lerp(color, Color.white, 0.5f));
                st.core.style.opacity = 0f;   // the snap's flash ring
                st.extra = new VisualElement[2];   // streaks behind it as it darts
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i] = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.cues = new[] { SnatchCatch };
                st.soundOnCue = true;
                break;
            case IconAnim.Clock:
                st.icon = Layer(st.root, ProcSprites.ClockFace, StageSize, StageSize, color);
                st.core = Layer(st.root, ProcSprites.ClockHourHand, StageSize, StageSize, color);
                st.core.style.rotate = new Rotate(ProcSprites.ClockHourRest);
                st.streak = Layer(st.root, ProcSprites.ClockMinuteHand, StageSize, StageSize, color);
                break;
            case IconAnim.Burst:
            {
                Color hot = Color.Lerp(color, new Color(1f, 0.9f, 0.6f), 0.6f);
                st.glow = Layer(st.root, ProcSprites.Glow, StageSize * 1.8f, StageSize * 1.8f, hot);
                st.glow.style.opacity = 0f;
                st.core = Layer(st.root, ProcSprites.Ring, StageSize, StageSize, hot);   // the blast ring
                st.core.style.opacity = 0f;
                st.extra = new VisualElement[BurstSparks];
                for (int i = 0; i < BurstSparks; i++)
                {
                    float size = i % 2 == 0 ? 7f : 5f;
                    st.extra[i] = Layer(st.root, ProcSprites.Ball, size, size, i % 2 == 0 ? hot : Color.Lerp(hot, Color.white, 0.6f));
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.cues = new[] { BurstAt };
                st.soundOnCue = true;
                break;
            }
            case IconAnim.Recycle:
            {
                // As many electrons as the recycler takes for one quantum / one stability.
                int n = Mathf.Clamp(u == GameManager.UpgradeType.CoinRecycler ? gm.OrbsPerRecycledCoin : gm.OrbsPerRecycledHeart, 1, 10);
                st.sound = Sfx.RecycleOutKey(n, AnimSeconds(IconAnim.Recycle));   // a blip per electron, as they burst out
                st.volume = 0.5f;
                st.extra = new VisualElement[n];
                for (int i = 0; i < n; i++)
                {
                    st.extra[i] = Layer(st.root, ProcSprites.Electron, RecycleElectron, RecycleElectron, Pickup.OrbColor);
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
            }
            case IconAnim.Boost:
            {
                // Flame sparks behind the arrow (under it), hotter than the card's color.
                Color hot = Color.Lerp(color, new Color(1f, 0.85f, 0.45f), 0.55f);
                st.extra = new VisualElement[BoostSparks];
                for (int i = 0; i < BoostSparks; i++)
                {
                    float size = 5f + (i % 3) * 1.5f;
                    st.extra[i] = Layer(st.root, ProcSprites.Ball, size, size, i % 2 == 0 ? hot : Color.Lerp(hot, Color.white, 0.5f));
                    st.extra[i].style.opacity = 0f;
                }
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                st.cues = new[] { BoostFire };
                st.soundOnCue = true;
                break;
            }
            default:
                st.icon = Layer(st.root, IconFor(u), StageSize, StageSize, color);
                break;
        }
        AnimCue(u, st);
        return st;
    }

    /// <summary>A w x h image centered in a stage (absolute, so layers stack).</summary>
    static VisualElement Layer(VisualElement stage, Sprite sprite, float w, float h, Color tint)
    {
        var e = Box(stage);
        e.pickingMode = PickingMode.Ignore;
        e.style.position = Position.Absolute;
        e.style.width = w;
        e.style.height = h;
        e.style.left = (StageSize - w) * 0.5f;
        e.style.top = (StageSize - h) * 0.5f;
        if (sprite != null)
        {
            e.style.backgroundImage = new StyleBackground(sprite);
            e.style.unityBackgroundImageTintColor = tint;
        }
        return e;
    }

    /// <summary>Starts (or restarts) a stage's animation, with its sound.</summary>
    /// <summary>Starts (or restarts) a stage's animation; with its sounds unless 'sound' is false.</summary>
    static void PlayStage(IconStage st, bool sound = true)
    {
        if (st == null || st.kind == IconAnim.None) return;
        st.t = 0f;
        st.nextCue = 0;
        st.mute = !sound;
        if (sound && st.sound != null && !st.soundOnCue) Sfx.Play(st.sound, st.volume);
    }

    /// <summary>Moves a playing stage on by 'dt' seconds; puts it back at rest when it ends.</summary>
    static void UpdateStage(IconStage st, float dt)
    {
        if (st == null || st.t < 0f) return;
        st.t += dt * AnimSpeed;
        while (st.cues != null && st.nextCue < st.cues.Length && st.t >= st.cues[st.nextCue])
        {
            st.nextCue++;
            if (st.mute) continue;
            if (st.cueSound != null) Sfx.Play(st.cueSound, st.cueVolume);
            else if (st.sound != null) Sfx.Play(st.sound, st.volume);
        }
        float len = AnimLength(st.kind);
        if (st.t >= len) { RestStage(st); return; }
        float k = st.t / len;
        float bell = Mathf.Sin(Mathf.PI * k);   // 0 -> 1 -> 0 over the animation

        switch (st.kind)
        {
            case IconAnim.NewSlot:
            {
                // The empty slot opens: the ring pops out and settles, its hollow middle glimmers
                // once, and the "+" springs up after it.
                float open = Bump(st.t, 0f, 0.3f);
                SetScale(st.icon, 1f + 0.22f * open);
                SetScale(st.core, 0.85f + 0.15f * (1f - open));
                st.core.style.unityBackgroundImageTintColor = WithAlpha(st.color, NewSlotCoreAlpha + 0.2f * Bump(st.t, 0.12f, 0.3f));
                SetScale(st.tag, 1f + 0.6f * Bump(st.t, 0.12f, 0.28f));
                break;
            }
            case IconAnim.Divide:
            {
                // Swells, divides: two spring apart (a little past, settling), hold, come back
                // together and it's one again; then the "x2" springs up.
                float swell = Bump(k, 0f, 0.3f);
                float apart = BackOut(Mathf.InverseLerp(0.22f, 0.45f, k), 1.6f) * (1f - Smooth(Mathf.InverseLerp(0.65f, 0.85f, k)));
                bool split = k > 0.22f && k < 0.85f;
                SetScale(st.icon, 1f + 0.25f * swell + 0.12f * Bump(k, 0.83f, 0.17f));
                st.icon.style.opacity = split ? 0f : 1f;
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    st.extra[i].style.translate = new Translate(side * DivideApart * apart, 0f);
                    st.extra[i].style.opacity = split ? 1f : 0f;
                }
                SetScale(st.tag, 1f + 0.6f * Bump(k, 0.82f, 0.18f));
                break;
            }
            case IconAnim.Dissolve:
            {
                // Crumbles to specks that drift off and fade; the slash pulls back and sweeps in
                // again; the grain comes back as a ghost under it.
                float gone = Smooth(Mathf.Clamp01(k / 0.3f)) * (1f - Smooth(Mathf.InverseLerp(0.6f, 0.85f, k)));
                st.icon.style.opacity = 1f - gone;
                SetScale(st.icon, 1f - 0.1f * gone);
                for (int i = 0; i < st.extra.Length; i++)
                {
                    float a = (i * 137.5f + 20f) * Mathf.Deg2Rad;
                    float f = Mathf.Clamp01((k - 0.04f * i) / 0.55f);
                    float r = StageSize * (0.12f + 0.32f * f);
                    st.extra[i].style.translate = new Translate(Mathf.Cos(a) * r, -Mathf.Sin(a) * r - 10f * f);
                    st.extra[i].style.opacity = f > 0f && f < 1f ? (1f - f) : 0f;
                }
                float sweep = k < 0.15f ? 1f - Smooth(k / 0.15f)
                            : Smooth(Mathf.InverseLerp(DissolveSlash, DissolveSlash + 0.22f, k));
                st.core.style.scale = new Scale(new Vector3(Mathf.Max(0.001f, sweep), 1f, 1f));
                break;
            }
            case IconAnim.Merge:
            {
                // Two photons slide in from the sides and become one, flashing; the "1/2" with it.
                float slide = Smooth(Mathf.Clamp01(k / MergeAt));
                bool merged = k >= MergeAt;
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    st.extra[i].style.translate = new Translate(side * MergeFrom * (1f - slide), 0f);
                    st.extra[i].style.opacity = merged ? 0f : Mathf.Clamp01(k / 0.1f);
                }
                st.icon.style.opacity = merged ? 1f : 0f;
                float flash = merged ? Bump(k, MergeAt, 0.35f) : 0f;
                SetScale(st.icon, 1f + 0.25f * flash);
                st.glow.style.opacity = 0.8f * flash;
                SetScale(st.tag, 1f + 0.5f * flash);
                break;
            }
            case IconAnim.Glint:
            {
                // Turns once, fast then slowing, and glints as it goes; the "x5" pulses.
                st.icon.style.rotate = new Rotate(-360f * (1f - Mathf.Pow(1f - k, 3f)));
                st.streak.style.opacity = Bump(k, 0.05f, 0.55f);
                st.streak.style.rotate = new Rotate(-360f * (1f - Mathf.Pow(1f - k, 3f)));
                SetScale(st.tag, 1f + 0.4f * Bump(k, 0.4f, 0.35f));
                break;
            }
            case IconAnim.Mutate:
            {
                // Two green flickers, then it swells in a green burst and settles.
                bool flick = (k > 0.08f && k < 0.16f) || (k > 0.24f && k < 0.32f);
                st.icon.style.unityBackgroundImageTintColor = flick ? Color.Lerp(GameManager.MutantGreen, Color.white, 0.4f) : st.color;
                float burst = Bump(k, 0.36f, 0.55f);
                SetScale(st.icon, 1f + 0.3f * burst);
                SetScale(st.glow, 0.7f + 0.6f * burst);
                st.glow.style.opacity = (flick ? 0.5f : 0f) + 0.85f * burst;
                break;
            }
            case IconAnim.Heartbeat:
            {
                // Lub-dub: a strong beat, a softer one right after, then calm.
                float beat = Bump(st.t, 0f, 0.2f) * 0.3f + Bump(st.t, 0.24f, 0.22f) * 0.18f;
                SetScale(st.core, 1f + beat);
                if (st.tag != null) SetScale(st.tag, 1f + 1.6f * beat);   // (Stable Field's "x4" springs with the beat)
                SetScale(st.icon, 1f + beat * 0.12f);   // the ring feels it a little
                break;
            }
            case IconAnim.Spin:
                // The turning arrow runs counter-clockwise: one full turn that way, flung off at
                // full speed and slowing all the way to a stop (quartic ease-out).
                st.icon.style.rotate = new Rotate(-360f * (1f - Mathf.Pow(1f - k, 4f)));
                break;
            case IconAnim.Glow:
                st.glow.style.opacity = 0.75f * bell;
                SetScale(st.icon, 1f + 0.14f * bell);
                break;
            case IconAnim.Shine:
            {
                float d = StageSize * 0.96f;
                st.streak.style.translate = new Translate(Mathf.Lerp(-d * 0.75f, d * 0.75f, Smooth(k)), 0f);
                st.streak.style.opacity = 0.85f * bell;
                SetScale(st.icon, 1f + 0.05f * bell);
                break;
            }
            case IconAnim.Dash:
            {
                // Out to the right, speeding up and fading at the end; then in from the left,
                // slowing down into the middle. Ghosts trail it while it moves fast.
                const float Out = 0.42f;
                float x, a, speed;
                if (k < Out)
                {
                    float q = k / Out;
                    x = DashReach * q * q;
                    a = 1f - Smooth(Mathf.InverseLerp(0.6f, 1f, q));
                    speed = q;
                }
                else
                {
                    float q = (k - Out) / (1f - Out), e = 1f - q;
                    x = -DashReach * e * e;
                    a = Smooth(Mathf.Clamp01(q / 0.35f));
                    speed = e;
                }
                st.icon.style.translate = new Translate(x, 0f);
                st.icon.style.opacity = a;
                for (int i = 0; i < st.extra.Length; i++)   // it always travels rightward: ghosts trail on the left
                {
                    float back = (i + 1) * 11f * speed;
                    st.extra[i].style.translate = new Translate(x - back, 0f);
                    st.extra[i].style.opacity = a * speed * (i == 0 ? 0.4f : 0.18f);
                }
                break;
            }
            case IconAnim.RingGrow:
            case IconAnim.RingShrink:
            {
                // Reaches out (or pulls in), holds a moment, eases back.
                float swell = Smooth(Mathf.Clamp01(k / 0.4f)) * (1f - Smooth(Mathf.InverseLerp(0.6f, 1f, k)));
                float to = st.kind == IconAnim.RingGrow ? 1.35f : 0.68f;
                SetScale(st.icon, Mathf.Lerp(1f, to, swell));
                SetScale(st.glow, Mathf.Lerp(1f, to, swell));
                st.glow.style.opacity = 0.35f * swell;
                break;
            }
            case IconAnim.Orbits:
            {
                // Each particle appears on its orbit already racing, covers about one and a
                // quarter turns slowing all the way (like the spins), and fades out. Orbits start
                // a third of a turn apart (see OrbitStart).
                float fade = Mathf.Clamp01(k / 0.1f) * Mathf.Clamp01((1f - k) / 0.2f);
                float travel = Mathf.PI * 2.5f * (1f - Mathf.Pow(1f - k, 4f));
                float speed = Mathf.PI * 2.5f * 4f * Mathf.Pow(1f - k, 3f) / AnimLength(st.kind);   // d(travel)/dt
                float span = Mathf.Min(1.6f, speed * 0.06f);                               // trail length (rad)
                for (int o = 0; o < 3; o++)
                    for (int j = 0; j <= OrbitTrail; j++)
                    {
                        float th = OrbitStart[o] + travel - span * j / OrbitTrail;
                        Vector2 p = QuantaOrbit.Point(o, th, 0.9f, 0.3f) * (StageSize * 0.5f);
                        var dot = st.extra[o * (OrbitTrail + 1) + j];
                        dot.style.translate = new Translate(p.x, -p.y);
                        dot.style.opacity = fade * (j == 0 ? 1f : 0.55f * (1f - j / (OrbitTrail + 1f)));
                    }
                break;
            }
            case IconAnim.Split:
            {
                // The electron gives way to two empty slots sliding apart; they hold, slide back
                // together and merge, and the electron pops back in.
                float open = Smooth(Mathf.Clamp01(k / 0.28f)) * (1f - Smooth(Mathf.InverseLerp(0.6f, 0.82f, k)));
                SetScale(st.icon, Mathf.LerpUnclamped(1f, 0.35f, open) * (1f + 0.12f * Bump(k, 0.8f, 0.2f)));
                st.icon.style.opacity = 1f - open;
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    float pulse = 1f + 0.06f * Bump(k, 0.32f, 0.26f);
                    st.extra[i].style.translate = new Translate(side * SplitApart * open, 0f);
                    SetScale(st.extra[i], (0.6f + 0.4f * open) * pulse);
                    st.extra[i].style.opacity = open;
                }
                break;
            }
            case IconAnim.Bind:
            {
                // Split: two electrons slide out sideways and a core shows between them; the
                // bonds to the core thicken and brighten; then it all folds back into one.
                float open = Smooth(Mathf.Clamp01(k / 0.22f)) * (1f - Smooth(Mathf.InverseLerp(0.72f, 0.92f, k)));
                float tight = Smooth(Mathf.InverseLerp(0.25f, 0.6f, k));   // how strong the bonds are
                SetScale(st.icon, Mathf.LerpUnclamped(1f, BindElectron, open) * (1f + 0.1f * Bump(k, 0.9f, 0.1f)));
                st.icon.style.opacity = 1f - open;
                SetScale(st.core, 0.6f + 0.4f * open + 0.08f * Bump(k, 0.45f, 0.25f));
                st.core.style.opacity = open;
                float half = BindApart * open;
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    st.extra[i].style.translate = new Translate(side * half, 0f);
                    st.extra[i].style.opacity = open;
                    // A bond runs from the core's centre to its electron's (they cover its ends).
                    float thick = Mathf.Lerp(1.5f, 6f, tight);
                    var b = st.bonds[i];
                    b.style.width = Mathf.Max(0.01f, half);
                    b.style.height = thick;
                    b.style.left = StageSize * 0.5f - (i == 0 ? half : 0f);
                    b.style.top = (StageSize - thick) * 0.5f;
                    b.style.opacity = open * Mathf.Lerp(0.35f, 0.95f, tight);
                    b.style.backgroundColor = Color.Lerp(st.color, Color.white, 0.5f * tight);
                    Radius(b, thick * 0.5f);
                }
                break;
            }
            case IconAnim.Grow:
            {
                // From its small resting size it swells up past full size and settles there a
                // moment, then eases back down to rest.
                float s;
                if (k < GrowEnd) s = Mathf.LerpUnclamped(GrowRest, 1f, BackOut(k / GrowEnd, 2.2f));
                else if (k < GrowBack) s = 1f;
                else s = Mathf.Lerp(1f, GrowRest, Smooth((k - GrowBack) / (1f - GrowBack)));
                SetScale(st.icon, s);
                SetScale(st.glow, s);
                st.glow.style.opacity = 0.4f * Bump(k, 0f, GrowBack);
                break;
            }
            case IconAnim.Volley:
            {
                // Each blade fires in turn: its shot leaves the blade and flies straight out,
                // fading over its last stretch, and the trefoil kicks back a touch against it.
                Vector2 recoil = Vector2.zero;
                float kick = 0f;
                for (int i = 0; i < st.extra.Length; i++)
                {
                    float fired = st.t - i * VolleyGap;
                    float a = VolleyBlades[i] * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float push = Bump(fired, 0f, 0.12f);
                    recoil -= dir * 2.5f * push;
                    kick += 0.08f * push;
                    float f = fired / VolleyFlight;
                    var shot = st.extra[i];
                    if (f < 0f || f > 1f) { shot.style.opacity = 0f; continue; }
                    float dist = Mathf.Lerp(StageSize * 0.3f, VolleyReach, 1f - (1f - f) * (1f - f));   // from the blade, out
                    shot.style.translate = new Translate(dir.x * dist, -dir.y * dist);
                    shot.style.opacity = Mathf.Clamp01(f / 0.1f) * (1f - Smooth(Mathf.InverseLerp(0.6f, 1f, f)));
                }
                SetScale(st.icon, 1f + kick);
                st.icon.style.translate = new Translate(recoil.x, -recoil.y);
                break;
            }
            case IconAnim.Stretch:
            {
                // Out (a touch past, settling), a beat at full length, then back.
                float grow = k < 0.45f ? BackOut(k / 0.45f, 1.4f) : 1f - Smooth(Mathf.InverseLerp(0.62f, 1f, k));
                float more = StretchMore * grow;
                float half = StageSize * 0.5f;
                st.core.style.width = (ProcSprites.ShaftHead - ProcSprites.ShaftTail) * half + more;
                st.icon.style.translate = new Translate(more, 0f);
                break;
            }
            case IconAnim.SeeThrough:
            {
                // The rock fades to a ghost while its outline lights up (a faint glow behind it,
                // the outline breathing a little); it holds there, seen through, then turns solid.
                float clear = Smooth(Mathf.Clamp01(k / 0.3f)) * (1f - Smooth(Mathf.InverseLerp(0.65f, 1f, k)));
                st.icon.style.opacity = 1f - 0.85f * clear;
                st.core.style.opacity = clear;
                SetScale(st.core, 1f + 0.03f * clear * Mathf.Sin(st.t * 14f));
                st.glow.style.opacity = 0.3f * clear;
                break;
            }
            case IconAnim.Flicker:
            case IconAnim.Arc:
            {
                // Each flash: the bolt jumps to white-hot and swells a touch, glows, throws a few
                // sparks, and dies down; the next one comes before it's quite out. Conductive's
                // flashes also fire an arc off the bolt, a new jagged path every time.
                int flashes = st.kind == IconAnim.Arc ? 3 : 2;
                int f = Mathf.Min(flashes - 1, Mathf.FloorToInt(st.t / FlickerGap));
                float since = st.t - f * FlickerGap;
                float heat = Mathf.Clamp01(1f - since / FlickerFade);
                heat *= heat;
                st.icon.style.unityBackgroundImageTintColor = Color.Lerp(st.color, Color.white, 0.85f * heat);
                SetScale(st.icon, 1f + 0.1f * heat);
                st.glow.style.opacity = 0.6f * heat;

                float sp = Mathf.Clamp01(since / FlickerFade);
                for (int i = 0; i < st.extra.Length; i++)
                {
                    // Directions shuffle with each flash (a fixed pattern, so it looks the same each play).
                    float ang = (i * 2.4f + f * 1.3f) % (Mathf.PI * 2f);
                    float dist = StageSize * (0.2f + (0.28f + 0.08f * ((i + f) % 3)) * (1f - (1f - sp) * (1f - sp)));
                    st.extra[i].style.translate = new Translate(Mathf.Cos(ang) * dist, -Mathf.Sin(ang) * dist);
                    st.extra[i].style.opacity = (1f - sp) * Mathf.Clamp01(since / 0.02f);
                }

                if (st.bonds != null)
                {
                    // The arc: from the bolt's edge out to one side, zig-zagging; shown sharp, then fading.
                    float side = f % 2 == 0 ? 1f : -1f;
                    float tilt = (f - 1) * 0.35f;
                    Vector2 from = new Vector2(side * StageSize * 0.2f, 0f), prev = from;
                    float arcA = Mathf.Clamp01(1f - since / (FlickerFade * 0.7f));
                    for (int i = 0; i < st.bonds.Length; i++)
                    {
                        float q = (i + 1f) / st.bonds.Length;
                        float jag = (i == st.bonds.Length - 1 ? 0f : ((i + f) % 2 == 0 ? 1f : -1f)) * (5f + 3f * ((i * 3 + f) % 2));
                        Vector2 along = new Vector2(side * Mathf.Cos(tilt), Mathf.Sin(tilt));
                        Vector2 next = from + along * (ArcReach - StageSize * 0.2f) * q + new Vector2(-along.y, along.x) * jag;
                        Vector2 d = next - prev;
                        var seg = st.bonds[i];
                        seg.style.width = d.magnitude + 1f;   // a hair long, so the joints don't gap
                        seg.style.left = StageSize * 0.5f + prev.x;
                        seg.style.top = StageSize * 0.5f - prev.y - 1.25f;
                        seg.style.rotate = new Rotate(-Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                        seg.style.opacity = arcA;
                        prev = next;
                    }
                }
                break;
            }
            case IconAnim.Hops:
            {
                // The side links swing out from behind the middle one; the spark drops onto the
                // left link, hops to the middle, then to the right, each landing a flash on that
                // link (and a tick); the chain folds back into the single link.
                float chain = Smooth(Mathf.Clamp01(k / 0.18f)) * (1f - Smooth(Mathf.InverseLerp(0.68f, 0.92f, k)));
                float[] at = { -HopApart, 0f, HopApart };
                VisualElement[] links = { st.bonds[0], st.icon, st.bonds[1] };
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    st.bonds[i].style.translate = new Translate(side * HopApart * chain, 0f);
                    SetScale(st.bonds[i], HopSideScale * (0.6f + 0.4f * chain));
                    st.bonds[i].style.opacity = chain;
                }

                // Where the spark is: falling in to the first link, then arcing between them.
                float t = st.t;
                Vector2 pos;
                float sparkA;
                if (t < HopLand[0])
                {
                    float q = Mathf.Clamp01((t - 0.08f) / (HopLand[0] - 0.08f));
                    pos = new Vector2(at[0], HopHeight * 1.6f * (1f - q * q));
                    sparkA = Mathf.Clamp01(q * 3f);
                }
                else if (t < HopLand[2])
                {
                    int leg = t < HopLand[1] ? 0 : 1;
                    float q = (t - HopLand[leg]) / (HopLand[leg + 1] - HopLand[leg]);
                    pos = new Vector2(Mathf.Lerp(at[leg], at[leg + 1], q), HopHeight * Mathf.Sin(Mathf.PI * q));
                    sparkA = 1f;
                }
                else
                {
                    pos = new Vector2(at[2], 0f);
                    sparkA = Mathf.Clamp01(1f - (t - HopLand[2]) / 0.15f);
                }
                foreach (var e in new[] { st.glow, st.core })
                {
                    e.style.translate = new Translate(pos.x * chain, -pos.y);
                    e.style.opacity = sparkA * chain;
                }

                // Each link flashes as the spark lands on it.
                for (int i = 0; i < 3; i++)
                {
                    float flash = Mathf.Clamp01(1f - Mathf.Abs(t - HopLand[i]) / 0.09f);
                    if (t < HopLand[i]) flash *= 0.3f;   // a faint pre-glow, the bright flash on landing
                    links[i].style.unityBackgroundImageTintColor = Color.Lerp(st.color, Color.white, 0.8f * flash);
                }
                SetScale(st.icon, 1f + 0.1f * Bump(t, HopLand[1] - 0.02f, 0.14f));
                break;
            }
            case IconAnim.Pull:
            {
                // A loose electron appears off to the right and is drawn in, faster and faster,
                // stretching toward the icon; it snaps on with a flash and a bump, and is gone.
                var e = st.extra[0];
                if (st.t < PullArrive)
                {
                    float q = st.t / PullArrive;
                    float x = PullFrom * (1f - q * q * q);   // accelerating in
                    e.style.translate = new Translate(x, 0f);
                    e.style.opacity = Mathf.Clamp01(q * 4f);
                    e.style.scale = new Scale(new Vector3(1f + 0.35f * q * q, 1f - 0.15f * q * q, 1f));
                }
                else e.style.opacity = 0f;
                float snap = Mathf.Clamp01(1f - (st.t - PullArrive) / 0.3f);
                if (st.t < PullArrive) snap = 0f;
                st.icon.style.unityBackgroundImageTintColor = Color.Lerp(st.color, Color.white, 0.7f * snap * snap);
                SetScale(st.icon, 1f + 0.14f * Bump(st.t, PullArrive - 0.02f, 0.2f));
                st.glow.style.opacity = 0.6f * snap;
                break;
            }
            case IconAnim.Tug:
            {
                // Two yanks to the left (the pull), each overshooting and wobbling as it springs
                // back; streaks trail on the yanks.
                float x = 0f, speed = 0f;
                for (int n = 0; n < 2; n++)
                {
                    float at = 0.05f + n * 0.33f;
                    float q = (st.t - at) / 0.33f;
                    if (q < 0f || q > 1f) continue;
                    float yank = q < 0.18f ? Smooth(q / 0.18f) : Mathf.Exp(-(q - 0.18f) * 6f) * Mathf.Cos((q - 0.18f) * 22f);
                    x = -(9f + 3f * n) * yank;
                    speed = q < 0.18f ? 1f : 0f;
                }
                st.icon.style.translate = new Translate(x, 0f);
                st.icon.style.rotate = new Rotate(x * 0.9f);   // it wobbles with the tug
                st.icon.style.scale = new Scale(new Vector3(1f + Mathf.Abs(x) * 0.012f, 1f - Mathf.Abs(x) * 0.008f, 1f));
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i].style.translate = new Translate(x + (i + 1) * 6f * speed, 0f);
                    st.extra[i].style.opacity = speed * (i == 0 ? 0.35f : 0.15f);
                }
                break;
            }
            case IconAnim.Grasp:
            {
                // The reach grows out (like Pickup Range), and while it's wide bits drift in
                // from beyond it, speeding up as they're drawn to the middle.
                float swell = Smooth(Mathf.Clamp01(k / 0.35f)) * (1f - Smooth(Mathf.InverseLerp(0.65f, 1f, k)));
                SetScale(st.icon, Mathf.Lerp(1f, 1.35f, swell));
                SetScale(st.glow, Mathf.Lerp(1f, 1.35f, swell));
                st.glow.style.opacity = 0.35f * swell;
                for (int i = 0; i < st.extra.Length; i++)
                {
                    float start = 0.12f + 0.06f * i;
                    float q = (k - start) / 0.42f;
                    var b = st.extra[i];
                    if (q < 0f || q > 1f) { b.style.opacity = 0f; continue; }
                    float ang = i * 2.4f + 0.4f;
                    float r = Mathf.Lerp(StageSize * 0.78f, StageSize * 0.08f, q * q);   // pulled in, faster as it nears
                    b.style.translate = new Translate(Mathf.Cos(ang) * r, -Mathf.Sin(ang) * r);
                    b.style.opacity = Mathf.Clamp01(q * 5f) * (1f - Smooth(Mathf.InverseLerp(0.75f, 1f, q)));
                    SetScale(b, 1f - 0.5f * q);
                }
                break;
            }
            case IconAnim.Snatch:
            {
                // Darts in from the left, nose first; caught dead in the middle (a snap, a ring
                // flash, a shudder), then settles.
                float x, streak, alpha;
                if (st.t < SnatchCatch)
                {
                    float q = st.t / SnatchCatch;
                    x = -SnatchFrom * (1f - q);
                    streak = 1f;
                    alpha = Mathf.Clamp01(q * 5f);
                }
                else
                {
                    float q = st.t - SnatchCatch;
                    x = 4f * Mathf.Exp(-q * 18f) * Mathf.Sin(q * 70f);   // the shudder of being caught
                    streak = 0f;
                    alpha = 1f;
                }
                st.icon.style.opacity = alpha;
                st.icon.style.translate = new Translate(x, 0f);
                SetScale(st.icon, 1f + 0.12f * Bump(st.t, SnatchCatch, 0.16f));
                for (int i = 0; i < 2; i++)
                {
                    st.extra[i].style.translate = new Translate(x - (i + 1) * 10f * streak, 0f);
                    st.extra[i].style.opacity = streak * alpha * (i == 0 ? 0.35f : 0.15f);
                }
                float ring = Mathf.Clamp01((st.t - SnatchCatch) / 0.3f);
                st.core.style.opacity = st.t < SnatchCatch ? 0f : 0.8f * (1f - ring);
                SetScale(st.core, Mathf.Lerp(0.5f, 1.3f, 1f - (1f - ring) * (1f - ring)));
                break;
            }
            case IconAnim.Clock:
            {
                // A whole hour goes by in a blink: the long hand flung round once and slowing to a
                // stop (like the spins), the short hand moving its twelfth; the timer ticks as it lands.
                float turn = 1f - Mathf.Pow(1f - k, 4f);
                st.streak.style.rotate = new Rotate(360f * turn);
                st.core.style.rotate = new Rotate(ProcSprites.ClockHourRest + 30f * turn);
                SetScale(st.icon, 1f + 0.05f * Bump(k, 0.82f, 0.18f));
                break;
            }
            case IconAnim.Burst:
            {
                // Flares up (white-hot, swelling) and bursts: a blast ring races out, sparks fly
                // off between the star's points, the glow fades. All the while the star makes one
                // full turn, flung off fast and slowing to a stop (like the spins).
                float flare = st.t < BurstAt ? Smooth(st.t / BurstAt) : Mathf.Exp(-(st.t - BurstAt) * 7f);
                st.icon.style.unityBackgroundImageTintColor = Color.Lerp(st.color, Color.white, 0.75f * flare);
                SetScale(st.icon, 1f + 0.18f * flare - 0.06f * Bump(st.t, BurstAt, 0.12f));
                st.icon.style.rotate = new Rotate(360f * (1f - Mathf.Pow(1f - k, 7f)));   // sharper than the spins' 4: flung off harder
                st.glow.style.opacity = 0.7f * flare;

                float b = Mathf.Clamp01((st.t - BurstAt) / 0.42f), be = 1f - (1f - b) * (1f - b);
                bool after = st.t >= BurstAt;
                SetScale(st.core, Mathf.Lerp(0.4f, 1.9f, be));
                st.core.style.opacity = after ? 0.85f * (1f - b) : 0f;
                for (int i = 0; i < st.extra.Length; i++)
                {
                    // Between the points: the star points up, so its gaps start 36 degrees round.
                    float ang = Mathf.PI * 0.5f + Mathf.PI / 5f + i * Mathf.PI * 2f / st.extra.Length;
                    float reach = StageSize * (0.75f + 0.18f * (i % 3) / 2f);
                    float dist = Mathf.Lerp(StageSize * 0.25f, reach, be);
                    st.extra[i].style.translate = new Translate(Mathf.Cos(ang) * dist, -Mathf.Sin(ang) * dist);
                    st.extra[i].style.opacity = after ? (1f - b) : 0f;
                    SetScale(st.extra[i], 1f - 0.5f * b);
                }
                break;
            }
            case IconAnim.Recycle:
            {
                // The icon gives way to its electrons, which burst out into a ring (one after
                // another, from the top, clockwise), hold there turning a little, then rush back
                // in and merge: the icon pops back.
                int n = st.extra.Length;
                float merge = Smooth(Mathf.InverseLerp(0.62f, 0.86f, k));
                float iconAway = Smooth(Mathf.Clamp01(k / 0.22f)) * (1f - merge);
                SetScale(st.icon, Mathf.LerpUnclamped(1f, 0.3f, iconAway) * (1f + 0.15f * Bump(k, 0.84f, 0.16f)));
                st.icon.style.opacity = 1f - iconAway;
                for (int i = 0; i < n; i++)
                {
                    float start = 0.04f + 0.12f * i / Mathf.Max(1, n - 1);            // staggered
                    float out1 = 1f - Mathf.Pow(1f - Mathf.Clamp01((k - start) / 0.2f), 3f);
                    float r = RecycleRing * out1 * (1f - merge);
                    float ang = Mathf.PI * 0.5f - i * Mathf.PI * 2f / n - 0.35f * Smooth(k);   // from the top, clockwise, drifting
                    var e = st.extra[i];
                    e.style.translate = new Translate(Mathf.Cos(ang) * r, -Mathf.Sin(ang) * r);
                    e.style.opacity = Mathf.Clamp01((k - start) / 0.06f) * (1f - merge);
                    SetScale(e, 0.7f + 0.3f * out1);
                }
                break;
            }
            case IconAnim.Boost:
            {
                // Winds back and crouches a little, lunges forward (the sparks burst out behind
                // it, spreading and fading), then glides back to the middle.
                float x, sq;
                if (st.t < BoostFire)
                {
                    float q = Smooth(st.t / BoostFire);
                    x = -BoostBack * q;
                    sq = 1f - 0.08f * q;
                }
                else
                {
                    float q = (st.t - BoostFire) / (len - BoostFire);
                    float lunge = 1f - Mathf.Pow(1f - Mathf.Clamp01(q / 0.3f), 3f);           // fast out
                    float home = Smooth(Mathf.InverseLerp(0.35f, 1f, q));                   // then back
                    x = Mathf.Lerp(Mathf.Lerp(-BoostBack, BoostLunge, lunge), 0f, home);
                    sq = 1f + 0.1f * Bump(q, 0f, 0.45f);
                }
                st.icon.style.translate = new Translate(x, 0f);
                st.icon.style.scale = new Scale(new Vector3(sq, 2f - sq, 1f));   // stretches as it lunges
                for (int i = 0; i < st.extra.Length; i++)
                {
                    float f = (st.t - BoostFire) / 0.38f;
                    var spark = st.extra[i];
                    if (f < 0f || f > 1f) { spark.style.opacity = 0f; continue; }
                    // Out the back (to the left), fanned within about 40 degrees, at uneven speeds.
                    float ang = Mathf.PI + Mathf.Lerp(-0.7f, 0.7f, i / (float)(st.extra.Length - 1));
                    float reach = 20f + 14f * ((i * 37) % 7) / 6f;
                    float dist = reach * (1f - (1f - f) * (1f - f));
                    float tail = -StageSize * 0.22f;   // they leave from the arrow's back end
                    spark.style.translate = new Translate(tail + Mathf.Cos(ang) * dist, -Mathf.Sin(ang) * dist);
                    spark.style.opacity = (1f - f) * Mathf.Clamp01(f / 0.08f);
                    SetScale(spark, 1f - 0.5f * f);
                }
                break;
            }
            case IconAnim.Repel:
            {
                // The ring kicks, a shockwave races out of it and fades, sparks fly off.
                SetScale(st.icon, 1f + 0.14f * Bump(st.t, 0f, 0.22f));
                float w = Mathf.Clamp01(st.t / 0.45f), we = 1f - (1f - w) * (1f - w);
                SetScale(st.core, Mathf.Lerp(0.35f, 1.9f, we));
                st.core.style.opacity = 0.9f * (1f - w);
                for (int i = 0; i < st.extra.Length; i++)
                {
                    float ang = (i + 0.5f) * Mathf.PI * 2f / st.extra.Length + 0.3f;
                    float dist = Mathf.Lerp(StageSize * 0.32f, StageSize * 0.95f, we);
                    st.extra[i].style.translate = new Translate(Mathf.Cos(ang) * dist, -Mathf.Sin(ang) * dist);
                    st.extra[i].style.opacity = (1f - w) * Mathf.Clamp01(st.t / 0.04f);
                }
                break;
            }
        }
    }

    static void RestStage(IconStage st)
    {
        st.t = -1f;
        if (st.icon != null)
        {
            SetScale(st.icon, 1f);
            st.icon.style.rotate = new Rotate(0f);
            st.icon.style.translate = new Translate(0f, 0f);
            st.icon.style.opacity = 1f;
        }
        if (st.core != null)
        {
            SetScale(st.core, 1f);
            if (st.kind == IconAnim.Repel) st.core.style.opacity = 0f;
        }
        if (st.glow != null) { st.glow.style.opacity = 0f; SetScale(st.glow, 1f); }
        if (st.kind == IconAnim.Grow) { SetScale(st.icon, GrowRest); SetScale(st.glow, GrowRest); }   // Electron Size rests small
        if (st.streak != null && st.kind != IconAnim.Clock) st.streak.style.opacity = 0f;
        if (st.kind == IconAnim.Clock)
        {
            st.streak.style.rotate = new Rotate(0f);                          // back to 12...
            st.core.style.rotate = new Rotate(ProcSprites.ClockHourRest);    // ...and 2, as drawn
        }
        if (st.extra != null) foreach (var e in st.extra) e.style.opacity = 0f;
        if (st.tag != null) SetScale(st.tag, 1f);
        if (st.kind == IconAnim.Dissolve && st.core != null) st.core.style.scale = new Scale(Vector3.one);
        if (st.kind == IconAnim.Mutate && st.icon != null) st.icon.style.unityBackgroundImageTintColor = st.color;
        if (st.bonds != null) foreach (var b in st.bonds) b.style.opacity = 0f;
        if ((st.kind == IconAnim.Flicker || st.kind == IconAnim.Arc || st.kind == IconAnim.Hops || st.kind == IconAnim.Pull
             || st.kind == IconAnim.Burst) && st.icon != null)
            st.icon.style.unityBackgroundImageTintColor = st.color;
        if ((st.kind == IconAnim.Hops || st.kind == IconAnim.Snatch || st.kind == IconAnim.Burst) && st.core != null)
            st.core.style.opacity = 0f;
        if ((st.kind == IconAnim.Bind || st.kind == IconAnim.SeeThrough) && st.core != null) st.core.style.opacity = 0f;
        if (st.kind == IconAnim.Stretch && st.core != null)
            st.core.style.width = (ProcSprites.ShaftHead - ProcSprites.ShaftTail) * StageSize * 0.5f;
    }

    /// <summary>The pop as an offer appears: from small, a little past full size, settling.</summary>
    static float AppearScale(float since) => Mathf.LerpUnclamped(0.5f, 1f, BackOut(since / AppearPopTime, 1.7f));

    /// <summary>Eases 0 to 1, overshooting by about 'back' tenths before settling (k clamped to 0..1).</summary>
    static float BackOut(float k, float back)
    {
        float e = Mathf.Clamp01(k) - 1f;
        return 1f + e * e * ((back + 1f) * e + back);
    }

    /// <summary>A smooth bump starting at 'at', 'width' seconds long, peaking at 1.</summary>
    static float Bump(float t, float at, float width)
    {
        float x = (t - at) / width;
        return x <= 0f || x >= 1f ? 0f : Mathf.Sin(Mathf.PI * x);
    }

    static float Smooth(float k) => k * k * (3f - 2f * k);

    static void SetScale(VisualElement e, float s) => e.style.scale = new Scale(new Vector3(s, s, 1f));
}
