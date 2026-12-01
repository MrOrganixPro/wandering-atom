using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player: an atom's nucleus (the core), with electrons (balls) held on its orbitals.
/// It moves by a pulse drive: wavefronts of energy pushed out behind it.
///
/// Thruster: press on it and drag (like a joystick), or use WASD / arrow keys, to
/// fly. It has momentum and drifts to a stop. Enemies that reach the thruster cost a life.
///
/// Balls: added by Orb pickups and arranged in shells like electrons (2, then 8).
/// Each ball is a point mass on a rope under gravity. A rotating hub drives the
/// balls around automatically, but only through a taut rope, so a ball that gets
/// too slow (or is jerked by the thruster) goes slack and falls inward, then snaps
/// taut again. Balls in the same shell spread out evenly. A ball blocks one enemy:
/// both are destroyed.
///
/// Runs after GameManager (execution order) so screen-anchored visuals don't lag
/// behind the camera.
/// </summary>
[DefaultExecutionOrder(100)]
public class PendulumController : MonoBehaviour
{
    public static PendulumController Instance { get; private set; }

    [Header("Thruster (the player)")]
    [Tooltip("Hit radius of the thruster pod.")]
    public float coreRadius = 0.26f;
    public Color podColor = new Color(0.9f, 0.82f, 0.62f);
    public Color thrusterColor = new Color(1f, 0.55f, 0.15f);
    [Tooltip("Color of the core's pulse drive (the energy wavefronts behind it).")]
    public Color driveColor = new Color(0.6f, 0.88f, 1f);
    [Tooltip("Seconds the core shakes unstably after losing all stability, before it explodes.")]
    public float meltdownTime = 1.2f;
    [Header("Nucleus (grows with the element; look only, the hit radius stays coreRadius)")]
    public Color protonColor = new Color(1f, 0.62f, 0.45f);
    public Color neutronColor = new Color(0.62f, 0.6f, 0.58f);
    [Tooltip("Visual radius of a lone proton (hydrogen).")]
    public float nucleusBaseRadius = 0.27f;
    [Tooltip("Visual radius added per square root of the nucleon count.")]
    public float nucleusGrowth = 0.06f;
    public float nucleusMaxRadius = 0.72f;

    [Tooltip("Base acceleration (upgradable).")]
    public float thrustAcceleration = 10f;
    [Tooltip("How quickly the thruster drifts to a stop.")]
    public float pivotDrag = 1.1f;
    [Tooltip("Base top speed (upgradable).")]
    public float maxPivotSpeed = 6f;
    [Tooltip("How close to the thruster (world units) a press must be to start dragging.")]
    public float grabRadius = 1f;
    [Tooltip("Drag distance (world units) that gives full thrust.")]
    public float maxDragDistance = 1.4f;
    public float dragDeadzone = 0.1f;
    [Tooltip("'Torque': extra acceleration that cancels motion you are steering away from (sharper turns/braking). Upgradable.")]
    public float counterThrust = 0f;
    [Tooltip("How effective thrust is when it isn't pushing along your current motion (turning/braking). 1 = full. Upgradable via Torque.")]
    [Range(0f, 1f)] public float turnAuthority = 0.45f;
    [Tooltip("Gravity wells never pull the thruster harder than this fraction of the thrust it can push away with at that moment, so they can always be escaped.")]
    [Range(0.1f, 0.95f)] public float wellEscapeMargin = 0.7f;

    [Header("Orbiting Balls (shells)")]
    public int[] shellCapacities = { 2, 8 };
    public float[] shellLengths = { 1.3f, 2.3f };
    [Tooltip("One color per energy level, inner to outer: " + "cyan, periwinkle, mint, deep green, violet, deep blue, dark teal, lilac" + ".")]
    public Color[] shellColors = { new Color(0.3f, 0.9f, 1f), new Color(0.55f, 0.65f, 1f), new Color(0.55f, 1f, 0.8f), new Color(0.2f, 0.72f, 0.42f), new Color(0.72f, 0.5f, 1f), new Color(0.18f, 0.5f, 0.9f), new Color(0.15f, 0.62f, 0.62f), new Color(0.85f, 0.78f, 1f) };
    public float ballSize = 0.32f;
    public Color chainColor = new Color(0.78f, 0.7f, 0.52f);
    [Tooltip("Automatic spin speed of the hub (degrees per second).")]
    public float spinSpeed = 160f;
    public bool spinClockwise = false;
    [Tooltip("Max tangential acceleration the hub can apply through a taut rope.")]
    public float spinDrive = 14f;
    [Tooltip("How aggressively the hub corrects a ball's speed toward the spin speed.")]
    public float spinResponse = 6f;
    [Tooltip("How strongly balls in the same shell spread out evenly.")]
    public float spacingStrength = 2.5f;
    [Tooltip("How much the thruster's own acceleration swings the balls. 0 = balls move rigidly with the thruster, 1 = full inertia.")]
    [Range(0f, 1f)] public float ballInertia = 0.2f;
    [Tooltip("How many enemy hits each ball can take. Upgradable.")]
    public int ballMaxHits = 1;

    [Header("Rope Physics")]
    public float gravity = 7f;
    public float airDrag = 0.15f;
    public float maxSpeed = 18f;
    [Tooltip("A ball cannot get closer to the thruster than this.")]
    public float minDistance = 0.35f;
    [Tooltip("Outward speed (units/s) above which a rope snap is shown/heard.")]
    public float snapThreshold = 2.5f;
    [Range(1, 8)] public int substeps = 4;
    [Tooltip("Minimum seconds between two rope-snap sounds (many balls snapping at once play one sound).")]
    public float snapSoundCooldown = 0.12f;
    [Tooltip("How much the thruster's speed drags the balls behind it. 0 = balls keep orbiting normally at any speed, 1 = air is still (balls trail behind when fast).")]
    [Range(0f, 1f)] public float speedTrail = 0.1f;

    [Header("Damage")]
    public float invulnerableTime = 1.5f;
    [Tooltip("How much an enemy hit knocks the thruster.")]
    public float impactScale = 0.8f;

    [Header("Hit Reactions (unlocked by upgrades)")]
    [Tooltip("Repel: blast radius around the thruster at upgrade level 1, and added per extra level.")]
    public float repelRadius = 4.5f;
    public float repelRadiusPerLevel = 1f;
    [Tooltip("Repel: outward speed given to enemies at level 1, and added per extra level.")]
    public float repelForce = 8f;
    public float repelForcePerLevel = 3f;
    [Tooltip("Repel: how far enemies are turned to fly away (0..1) at level 1, and added per extra level.")]
    public float repelTurn = 0.6f;
    public float repelTurnPerLevel = 0.1f;
    public float repelCooldown = 0.5f;
    public Color repelColor = new Color(0.75f, 0.9f, 1f);
    [Tooltip("Asteroids: an orb that grazes an asteroid takes one hit, then is safe from asteroids for this many seconds.")]
    public float asteroidHitCooldown = 0.6f;
    [Tooltip("Electrons are solid and stop right at a dust grain's or an enemy's surface: they count as touching it within this gap (world units).")]
    public float contactSlop = 0.03f;
    [Tooltip("Emergency booster: seconds of boost at level 1, and added per extra level.")]
    public float boostDuration = 1.5f;
    public float boostDurationPerLevel = 0.35f;
    [Tooltip("Emergency booster: top speed & thrust multiplier at level 1, and added per extra level.")]
    public float boostMultiplier = 1.6f;
    public float boostMultiplierPerLevel = 0.2f;
    [Tooltip("How fast speed above the normal limit eases back down after a boost (units/s²).")]
    public float boostSettle = 10f;
    public Color boostColor = new Color(0.45f, 0.85f, 1f);

    [Header("Spaceship Turrets (character)")]
    [Tooltip("Shots per second per turret, before Fire Rate upgrades.")]
    public float turretFireRate = 1.6f;
    [Tooltip("Targeting range (world units from the turret), before Turret Range upgrades.")]
    public float turretRange = 5.5f;
    public float turretBulletSpeed = 22f;
    [Tooltip("How fast the barrels swivel to aim (degrees per second).")]
    public float turretTurnSpeed = 900f;
    public Color turretColor = new Color(0.8f, 1f, 0.35f);

    /// <summary>Spaceship: the emitter an inner-orbital electron carries (see AttachTurret).</summary>
    class Turret
    {
        public Ball ball;
        public SpriteRenderer symbol;
        public GameObject root;           // under the electron's bob, so it orbits with it
        public Transform mount, barrel;
        public SpriteRenderer tube, muzzle, hub, glow;
        public float aim, cooldown, recoil, flash, appear;
    }

    class Ball
    {
        public int shell, hp;
        public Turret turret;      // Spaceship: an emitter riding on this electron (inner orbital)
        public bool halogenBond;   // Lab Electronegativity: one more hit it can take while the halogen's power is on
        public float damageFlash;
        public float rockTimer;   // asteroid hit cooldown
        // Electrons are solid (see SolveContacts): dust and enemies stop or shove them along their
        // orbit, never through them. 'blocked' marks one pressed against something this step.
        public bool blocked;
        public SpriteRenderer armor;
        public bool linksSized;    // the bond strand's links have their (fixed) sizes
        public Skin3D skin;        // the 3D electron (b.body drives it)
        public Vector2 pos, vel;
        public bool taut = true;
        public float spacing, snap, snapFlash;
        public GameObject root;
        public Transform bob;
        public SpriteRenderer body, glow;
        public SpriteRenderer[] links;
        public TrailRenderer trail;
    }

    public Vector2 PivotPosition => transform.position;
    public Vector2 PivotVelocity => pivotVel;
    public float Speed => pivotVel.magnitude;
    public float MaxSpeed => maxPivotSpeed;
    public float CoreRadius => coreRadius;
    public float BallRadius => BallWorldSize * 0.45f;
    /// <summary>Ball diameter including the Bigger Balls upgrade.</summary>
    float BallWorldSize => ballSize * ballScale;
    public bool IsBoosting => boostTimer > 0f;
    public bool CanBeHit => alive && !ShakingApart && invulTimer <= 0f;
    public bool IsAlive => alive;
    public bool IsMeltingDown => meltingDown;
    /// <summary>Second Wind is building up (the core almost blows apart, then releases a wave).</summary>
    public bool SecondWinding => secondWinding;
    /// <summary>Meltdown or Second Wind: the core is shaking apart and nothing can touch it.</summary>
    bool ShakingApart => meltingDown || secondWinding;
    public bool IsDragging => dragSource != DragSource.None;
    public int BallCount => balls.Count;
    public int ShellTotal => shellCapacities.Length;
    public int ShellCapacity(int s) => s >= 0 && s < shellCapacities.Length ? shellCapacities[s] : 0;
    /// <summary>Everything orbs can fill: every shell (a Spaceship's emitters are its inner orbital's electrons).</summary>
    public int Capacity { get { int c = 0; foreach (int x in shellCapacities) c += x; return c; } }
    public bool IsFull => ElectronTotal >= Capacity;
    /// <summary>Spaceship: turret slots (0 = no turrets) and how many are built.</summary>
    public int TurretSlots => turretShell && shellCapacities.Length > 0 ? shellCapacities[0] : 0;
    public int TurretCount { get { int n = 0; foreach (var b in balls) if (b.turret != null) n++; return n; } }
    /// <summary>Electrons away from the atom that still count as its own (the alkali metal's thrown one).</summary>
    public int HeldOut => heldOut;
    /// <summary>Every electron the atom has: orbiting, as emitters, and thrown out.</summary>
    public int ElectronTotal => balls.Count + heldOut;   // emitters are electrons too

    /// <summary>How far the electrons reach from the core: the outermost occupied energy level (plus an electron).</summary>
    public float ElectronCloudRadius
    {
        get
        {
            int top = -1;
            foreach (var b in balls) top = Mathf.Max(top, b.shell);
            return top < 0 ? coreRadius + BallRadius : ShellLength(top) + BallRadius;
        }
    }
    /// <summary>The element the atom is right now: its electron count, emitters included (0 = bare hydrogen ion).</summary>
    public int AtomicNumber => ElectronTotal;
    /// <summary>Extra pickup reach from Pickup Range upgrades (world units).</summary>
    public float PickupBonus => pickupBonus;
    /// <summary>Alkali metal: the outermost electron is drawn in this color (null = normal).</summary>
    public Color? AlkaliHighlight { get; set; }

    /// <summary>
    /// Noble Atom: while above 0 its bonds can't be broken. Ionizing hits (free radicals, alpha
    /// particles, gamma rays, isotopes, dust) bounce off; destructive ones (positrons, black holes)
    /// still take electrons. The value is how strongly it shows: the energy levels shine and the
    /// electrons get gold edges (1 = full, lower while it lingers after the full shell was lost).
    /// </summary>
    public float NobleBond { get; set; }
    public static readonly Color NobleGold = new Color(1f, 0.84f, 0.38f);
    int heldOut;
    float TurretRangeNow => turretRange + turretRangeBonus;

    /// <summary>Length of the outermost rope in use (how far the balls reach).</summary>
    public float ReachRadius
    {
        get
        {
            float r = 0f;
            foreach (var b in balls) r = Mathf.Max(r, ShellLength(b.shell));
            return Mathf.Max(r, 1f);
        }
    }

    enum DragSource { None, Mouse, Touch }

    Vector2 pivotVel;
    Vector2 thrust;
    float invulTimer, hitFlash;
    bool alive = true;
    bool meltingDown;          // out of stability: shaking apart, about to explode
    bool secondWinding;        // Second Wind: shaking apart, then a wave instead of the blast
    float secondWindT, secondWindDur;
    float meltdownT, crackleTimer, sparkTimer;

    DragSource dragSource = DragSource.None;
    int dragTouchId = -1;
    Vector2 dragAnchorScreen, dragCurrentScreen;

    readonly List<Ball> balls = new List<Ball>();
    readonly List<Ball> shellScratch = new List<Ball>();

    Transform pod, ropeRoot, thruster;
    SpriteRenderer[] pulses;
    Vector2[] pulseVel;
    float[] pulseAge;
    int pulseNext;
    float pulseTimer;
    SpriteRenderer podBody, podGlow, grabHint, flame, flameCore, headingArrow, headingGlow;
    SpriteRenderer[] shellRings = new SpriteRenderer[0];
    int[] baseShellCaps;
    float[] baseShellLengths;

    public int[] BaseShellCapacities => baseShellCaps;
    public float[] BaseShellLengths => baseShellLengths;
    Material trailMaterial;
    bool ownsTrailMaterial;   // made here (not the pod sprite's own), so destroyed here
    float thrusterEmit;
    float baseMaxSpeed, baseThrust, baseCounterThrust, baseTurnAuthority;
    int baseBallHits;

    // Upgrade-driven extras.
    float ballScale = 1f, pickupBonus;
    int repelLevel, boostLevel;
    float repelTimer, boostTimer, boostMult = 1f;
    SpriteRenderer reachRing;

    // Spaceship: the inner orbital's electrons carry emitters.
    bool turretShell;
    float fireRateMult = 1f, turretRangeBonus;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        baseMaxSpeed = maxPivotSpeed;
        baseThrust = thrustAcceleration;
        baseCounterThrust = counterThrust;
        baseTurnAuthority = turnAuthority;
        baseBallHits = ballMaxHits;
        baseShellCaps = (int[])shellCapacities.Clone();
        baseShellLengths = (float[])shellLengths.Clone();
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        BuildVisuals();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ropeRoot != null) Destroy(ropeRoot.gameObject);
        if (ownsTrailMaterial && trailMaterial != null) Destroy(trailMaterial);
    }

    float ShellLength(int s)
    {
        if (shellLengths == null || shellLengths.Length == 0) return 1.3f + s;
        if (s < shellLengths.Length) return shellLengths[s];
        return shellLengths[shellLengths.Length - 1] + (s - shellLengths.Length + 1);
    }

    public Color ShellColor(int s)
    {
        if (shellColors == null || shellColors.Length == 0) return Pickup.OrbColor;
        return shellColors[Mathf.Min(s, shellColors.Length - 1)];
    }

    public int ShellCount(int s)
    {
        int c = 0;
        foreach (var b in balls) if (b.shell == s) c++;
        return c;
    }

    // ------------------------------------------------------------------ build

    static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, Color color, int order, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }

    void BuildVisuals()
    {
        pod = new GameObject("Pod").transform;
        pod.SetParent(transform, false);

        RebuildShellRings();

        grabHint = NewSprite("GrabHint", pod, ProcSprites.Ring, Color.clear, 7, grabRadius / 0.485f);
        reachRing = NewSprite("PickupReach", pod, ProcSprites.Ring, Color.clear, -9, 1f);

        thruster = new GameObject("Thruster").transform;
        thruster.SetParent(pod, false);
        // Drive: a soft energy wake behind the core (no flame, no nozzle: it's a nucleus).
        flame = NewSprite("DriveWake", thruster, ProcSprites.Glow, Color.clear, 3, 1f);
        flameCore = NewSprite("DriveSpot", thruster, ProcSprites.Glow, Color.clear, 6, 1f);

        podGlow = NewSprite("CoreGlow", pod, ProcSprites.Glow, new Color(podColor.r, podColor.g, podColor.b, 0.35f), 4, 1.3f);
        podBody = NewSprite("Nucleus", pod, ProcSprites.Nucleus, podColor, 5, coreRadius * 2.3f);
        podBody.enabled = false;   // its transform carries the nucleon cluster (see UpdateNucleus)

        // World-space root for electrons and their bonds (not parented to the core, so they can lag and swing).
        ropeRoot = new GameObject("PendulumBalls").transform;

        // Pulse drive wavefronts (pooled, world space).
        pulses = new SpriteRenderer[8];
        pulseVel = new Vector2[pulses.Length];
        pulseAge = new float[pulses.Length];
        for (int i = 0; i < pulses.Length; i++)
        {
            pulses[i] = NewSprite("DrivePulse" + i, ropeRoot, ProcSprites.Ring, Color.clear, 3, 1f);
            pulseAge[i] = 99f;
        }

        // Heading arrow: points where the thruster is moving.
        headingGlow = NewSprite("HeadingGlow", pod, ProcSprites.Glow, Color.clear, 11, 0.7f);
        headingArrow = NewSprite("HeadingArrow", pod, ProcSprites.Arrow, Color.clear, 12, 0.3f);

        trailMaterial = MakeTrailMaterial(podBody);
        ownsTrailMaterial = trailMaterial != podBody.sharedMaterial;
    }

    static Material MakeTrailMaterial(SpriteRenderer fallback)
    {
        string[] shaders =
        {
            "Universal Render Pipeline/2D/Sprite-Unlit-Default",
            "Sprites/Default",
            "Universal Render Pipeline/Particles/Unlit"
        };
        foreach (string n in shaders)
        {
            Shader sh = Shader.Find(n);
            if (sh != null) return new Material(sh) { name = "PendulumTrail" };
        }
        return fallback.sharedMaterial;
    }

    Ball CreateBall(int shell, Vector2 pos, Vector2 vel)
    {
        var b = new Ball { shell = shell, pos = pos, vel = vel };
        Color c = ShellColor(shell);
        float L = ShellLength(shell);

        b.root = new GameObject("Ball_Shell" + shell);
        b.root.transform.SetParent(ropeRoot, false);

        int count = Mathf.Max(3, Mathf.CeilToInt(L / 0.18f));
        b.links = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            bool face = i % 2 == 1;
            b.links[i] = NewSprite("Bond" + i, b.root.transform, ProcSprites.Glow, Color.clear, face ? 1 : 0, 1f);
        }

        b.bob = new GameObject("Bob").transform;
        b.bob.SetParent(b.root.transform, false);
        b.bob.position = pos;
        float size = BallWorldSize;
        b.glow = NewSprite("Glow", b.bob, ProcSprites.Glow, new Color(c.r, c.g, c.b, 0.5f), 9, size * 2.8f);
        b.body = NewSprite("Body", b.bob, ProcSprites.Electron, c, 10, size);
        b.skin = Skin3D.Add(b.body);
        b.armor = NewSprite("Armor", b.bob, ProcSprites.Ring, Color.clear, 11, size * 1.45f);
        b.hp = Mathf.Max(1, ballMaxHits);
        b.halogenBond = halogenBonds;
        if (turretShell && shell == 0) AttachTurret(b, true);   // Spaceship: the inner orbital's electrons are emitters

        b.trail = b.bob.gameObject.AddComponent<TrailRenderer>();
        b.trail.time = 0.2f;
        b.trail.minVertexDistance = 0.03f;
        b.trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        b.trail.widthMultiplier = size * 0.55f;
        b.trail.numCapVertices = 3;
        b.trail.sortingOrder = 8;
        b.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        b.trail.receiveShadows = false;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.3f), 0f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0f, 1f) });
        b.trail.colorGradient = grad;
        b.trail.sharedMaterial = trailMaterial;

        balls.Add(b);
        UpdateChain(b);
        return b;
    }

    // ----------------------------------------------------------------- update

    void Update()
    {
        float dt = Time.deltaTime;
        repelTimer -= dt;
        boostTimer -= dt;

        // Upgrade screen: the core is shown in the UI instead; the electrons fade out meanwhile.
        presence = Mathf.MoveTowards(presence, upgradeHidden ? 0f : 1f, GameTime.UnscaledDeltaTime / 0.35f);
        if (alive && pod.gameObject.activeSelf == upgradeHidden) pod.gameObject.SetActive(!upgradeHidden);

        // No input while paused, nor on the frame a click fired an Excited Atom ability.
        if (alive && !ShakingApart && Time.timeScale > 0f && Time.frameCount != SuppressInputFrame) ReadInput();
        else if (!alive || ShakingApart) { thrust = Vector2.zero; EndDrag(); }
        if (meltingDown) pivotVel *= Mathf.Exp(-4f * dt);   // grinds to a halt while it comes apart
        if (secondWinding && Time.timeScale > 0f) pivotVel *= Mathf.Exp(-4f * GameTime.UnscaledDeltaTime);   // real time: the world is in slow motion

        Simulate(dt);
        UpdateTurrets(dt);

        foreach (var b in balls)
        {
            b.bob.position = b.pos;
            UpdateChain(b);
        }
        UpdateVisuals(dt);
        if (meltingDown) UpdateMeltdown(dt);
        else if (secondWinding) UpdateSecondWind();
        UpdateNucleus(dt);
    }

    // ---------------------------------------------------------------- nucleus

    const int MaxNucleons = 150;
    readonly List<SpriteRenderer> nucleons = new List<SpriteRenderer>();
    readonly List<float> nucleonScale = new List<float>();   // what each was last given (NaN: nothing yet)
    readonly List<Color> nucleonColor = new List<Color>();
    float nucleusShown = 1f;   // eased nucleon count (fractional while it grows or shrinks)
    float nucleusRadius = 0.3f;

    /// <summary>Set by the UI while upgrades play: the core leaves the map (shown in the UI) and the electrons fade.</summary>
    [HideInInspector] public bool upgradeHidden;
    float presence = 1f;
    void Fade(SpriteRenderer sr) { Color c = sr.color; c.a *= presence; sr.color = c; }

    /// <summary>Nucleons in the core right now (fractional while it grows), and its visual radius in world units.</summary>
    public float NucleusShown => nucleusShown;
    public float NucleusRadius => nucleusRadius;

    /// <summary>
    /// Where nucleon i sits in a cluster of 'count' nucleons of radius R (sunflower packing),
    /// and how big each nucleon is. Shared with the UI copy of the core.
    /// </summary>
    public static Vector2 NucleonLayout(int i, float count, float R, out float diameter)
    {
        count = Mathf.Max(1f, count);
        diameter = Mathf.Min(2f * R, 2f * R / Mathf.Sqrt(count) * 1.2f);
        float inner = Mathf.Max(0f, R - diameter * 0.5f);
        float a = i * 2.39996f;                                            // golden angle
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * inner * Mathf.Sqrt((i + 0.5f) / count);
    }

    /// <summary>A new nucleon (a 3D ball) in the core's cluster.</summary>
    SpriteRenderer NucleonSprite(int i)
    {
        var sr = NewSprite("Nucleon" + i, podBody.transform, ProcSprites.Ball, Color.clear, 5, 1f);
        nucleons.Add(sr);
        nucleonScale.Add(float.NaN);
        nucleonColor.Add(new Color(float.NaN, 0f, 0f, 0f));
        return sr;
    }

    /// <summary>How deep the drawn orbits tilt: depth per unit of distance from the core.</summary>
    const float OrbitDepth = 0.6f;

    public static bool IsProton(int i) => Mathf.Repeat(i * 0.618034f, 1f) < 0.5f;   // H = 1 proton, He = 2 + 2, ...

    /// <summary>
    /// The core is a cluster of protons (warm) and neutrons (dim) packed in a sunflower spiral.
    /// It gains nucleons as the element climbs (mass number of the current electron count), each
    /// new one popping in. Rides on podBody's transform, so it trembles, spins, throbs in a
    /// meltdown and takes podBody's color (hit flash, invulnerability blink).
    /// </summary>
    void UpdateNucleus(float dt)
    {
        if (!pod.gameObject.activeSelf) return;
        int target = Mathf.Min(MaxNucleons, Elements.MassNumber(Mathf.Max(1, AtomicNumber)));
        float rate = Mathf.Max(6f, Mathf.Abs(target - nucleusShown) * 2.5f);
        nucleusShown = Mathf.MoveTowards(nucleusShown, target, dt * rate);
        int n = Mathf.CeilToInt(nucleusShown - 0.001f);
        while (nucleons.Count < n)
            Skin3D.Add(NucleonSprite(nucleons.Count), 0.3f);   // a soft glow: bloom on top of the core light washed it out

        float shown = Mathf.Max(1f, nucleusShown);
        float R = Mathf.Min(nucleusMaxRadius, nucleusBaseRadius + nucleusGrowth * Mathf.Sqrt(shown));
        float d = Mathf.Min(2f * R, 2f * R / Mathf.Sqrt(shown) * 1.2f);   // nucleon diameter (slightly overlapping)
        float inner = Mathf.Max(0f, R - d * 0.5f);
        float unit = 1f / (coreRadius * 2.3f);                             // world -> podBody local

        Color tint = podBody.color;
        float kr = tint.r / Mathf.Max(0.01f, podColor.r), kg = tint.g / Mathf.Max(0.01f, podColor.g),
              kb = tint.b / Mathf.Max(0.01f, podColor.b);
        float t = Time.time;
        for (int i = 0; i < nucleons.Count; i++)
        {
            SpriteRenderer sr = nucleons[i];
            float grow = Mathf.Clamp01(nucleusShown - i);
            if (grow <= 0f) { sr.enabled = false; continue; }
            sr.enabled = true;

            float a = i * 2.39996f;                                        // golden angle
            float rr = inner * Mathf.Sqrt((i + 0.5f) / shown);
            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            p += new Vector2(Mathf.Sin(t * (5f + i % 7) + i), Mathf.Cos(t * (4.3f + i % 5) + i * 1.7f)) * d * 0.05f;
            // A ball of nucleons: the inner ones bulge toward the camera, the rim ones sit back.
            float dome = Mathf.Sqrt(Mathf.Max(0f, R * R - rr * rr));
            sr.transform.localPosition = new Vector3(p.x * unit, p.y * unit, -dome * 0.85f * unit);
            float pop = grow < 1f ? grow * (1f + 0.5f * Mathf.Sin(grow * Mathf.PI)) : 1f;
            Vector3 scale = Vector3.one * d * unit * pop;
            if (!scale.x.Equals(nucleonScale[i])) { sr.transform.localScale = scale; nucleonScale[i] = scale.x; }

            bool proton = Mathf.Repeat(i * 0.618034f, 1f) < 0.5f;         // H = 1 proton, He = 2 + 2, ...
            Color c = proton ? protonColor : neutronColor;
            var color = new Color(Mathf.Clamp01(c.r * kr), Mathf.Clamp01(c.g * kg), Mathf.Clamp01(c.b * kb), tint.a);
            if (!color.Equals(nucleonColor[i])) { sr.color = color; nucleonColor[i] = color; }
        }
        nucleusRadius = R;
        if (!ShakingApart) podGlow.transform.localScale = Vector3.one * 1.3f * (R / nucleusBaseRadius) * 0.9f;
    }

    /// <summary>Out of stability: the nucleus starts to shake apart (see UpdateMeltdown, Explode).</summary>
    public void BeginMeltdown()
    {
        if (!alive || meltingDown) return;
        meltingDown = true;
        meltdownT = 0f;
        crackleTimer = sparkTimer = 0f;
        EndDrag();
        Sfx.Play("meltdown", 0.9f);
    }

    void UpdateMeltdown(float dt)
    {
        meltdownT += dt;
        float k = Mathf.Clamp01(meltdownT / Mathf.Max(0.1f, meltdownTime));
        ShakeApart(k, meltdownT, dt);
        if (meltdownT >= meltdownTime) Explode();
    }

    /// <summary>
    /// Lab Second Wind: the core starts shaking apart like a meltdown, slowly (the game runs in
    /// slow motion meanwhile, so this runs on real time), then releases it as a wave.
    /// </summary>
    public void BeginSecondWind(float duration)
    {
        if (!alive || meltingDown) return;
        secondWinding = true;
        secondWindT = 0f;
        secondWindDur = Mathf.Max(0.2f, duration);
        crackleTimer = sparkTimer = 0f;
        EndDrag();
    }

    void UpdateSecondWind()
    {
        float udt = Time.timeScale > 0f ? GameTime.UnscaledDeltaTime : 0f;   // stops while paused
        secondWindT += udt;
        float p = Mathf.Clamp01(secondWindT / secondWindDur);
        ShakeApart(0.92f * Mathf.Pow(p, 1.6f), secondWindT, udt);        // almost, but not quite
        if (p < 1f) return;

        secondWinding = false;
        pod.localPosition = Vector3.zero;
        invulTimer = Mathf.Max(invulTimer, 2f);
        ParticleBursts.Burst(PivotPosition, Color.white, 50, 12f, 0.3f, 0.8f);
        if (GameManager.Instance != null) GameManager.Instance.SecondWindBurst();
    }

    /// <summary>The core shaking apart, 'k' = 0..1 how close it is to blowing up; 't' is its clock.</summary>
    void ShakeApart(float k, float t, float dt)
    {
        Vector2 c = PivotPosition;

        // Violent, growing shake; the nucleus throbs and flickers white / red.
        pod.localPosition = (Vector3)(Random.insideUnitCircle * (0.04f + 0.16f * k * k));
        float throb = 1f + (0.06f + 0.22f * k) * Mathf.Abs(Mathf.Sin(t * (14f + 40f * k)));
        podBody.transform.localScale *= throb;
        bool hot = Mathf.Repeat(t * (5f + 22f * k), 1f) > 0.5f;
        podBody.color = Color.Lerp(podColor, hot ? Color.white : new Color(1f, 0.3f, 0.25f), 0.3f + 0.65f * k);
        podGlow.transform.localScale = Vector3.one * (1.3f + 2.2f * k);
        podGlow.color = new Color(1f, 0.55f, 0.4f, 0.35f + 0.5f * k);

        // Bits of energy spitting off, faster and faster.
        sparkTimer -= dt;
        if (sparkTimer <= 0f)
        {
            sparkTimer = Mathf.Lerp(0.06f, 0.015f, k);
            Vector2 dir = Random.insideUnitCircle.normalized;
            Color sc = Color.Lerp(podColor, Color.white, Random.value);
            sc.a = 0.85f;
            ParticleBursts.Emit(c + dir * coreRadius, dir * Random.Range(2f, 3f + 6f * k), sc, Random.Range(0.06f, 0.14f), 0.35f, 3f);
        }
        crackleTimer -= dt;
        if (crackleTimer <= 0f)
        {
            crackleTimer = Mathf.Lerp(0.28f, 0.08f, k);
            Sfx.Play("snap", 0.25f + 0.45f * k);
        }

        // The electrons feel it too.
        foreach (var b in balls) b.snapFlash = Mathf.Max(b.snapFlash, k * Random.value * 0.8f);

        if (GameManager.Instance != null) GameManager.Instance.AddShake(0.1f + 0.25f * k);
    }

    /// <summary>The core blows apart: a flash and shockwave, every electron is blasted away, and
    /// anything nearby (enemies, dust grains) is shoved back.</summary>
    void Explode()
    {
        meltingDown = false;
        alive = false;
        EndDrag();
        pod.localPosition = Vector3.zero;
        Vector2 c = PivotPosition;

        ParticleBursts.Burst(c, podColor, 60, 12f, 0.4f, 1.2f);
        ParticleBursts.Burst(c, Color.white, 30, 9f, 0.3f, 0.7f);
        ParticleBursts.Burst(c, driveColor, 24, 7f, 0.3f, 0.9f);
        ShockRing.Spawn(c, 6f, Color.Lerp(podColor, Color.white, 0.4f));
        ShockRing.Spawn(c, 3.5f, Color.white);
        Sfx.Play("explode");
        if (GameManager.Instance != null) GameManager.Instance.AddShake(1.1f);

        float size = BallWorldSize;
        foreach (var b in balls)
        {
            Vector2 d = b.pos - c;
            Vector2 dir = d.sqrMagnitude > 1e-4f ? d.normalized : Random.insideUnitCircle.normalized;
            Vector2 vel = dir * Random.Range(8f, 12f) + (b.vel - pivotVel) * 0.3f;
            Debris.Spawn(b.pos, vel, ProcSprites.Electron, ShellColor(b.shell), size, Random.Range(1.3f, 1.9f));
        }
        ClearBalls(false);

        for (int i = EnemyMover.All.Count - 1; i >= 0; i--) EnemyMover.All[i].Repel(c, 7f, 14f, 1f);
        foreach (var h in Hazard.All) h.Repel(c, 7f, 14f);
        pod.gameObject.SetActive(false);
    }

    void UpdateHeadingArrow()
    {
        float spd = pivotVel.magnitude;
        if (!alive || spd < 0.3f)
        {
            headingArrow.color = Color.clear;
            headingGlow.color = Color.clear;
            return;
        }
        float k = Mathf.Clamp01(spd / Mathf.Max(0.01f, maxPivotSpeed));
        Vector2 d = pivotVel / spd;
        float dist = 0.5f + 0.35f * k;
        headingArrow.transform.position = PivotPosition + d * dist;
        headingArrow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        headingArrow.transform.localScale = Vector3.one * (0.24f + 0.12f * k);
        headingArrow.color = new Color(1f, 0.92f, 0.75f, 0.25f + 0.5f * k);
        headingGlow.transform.position = PivotPosition + d * dist;
        headingGlow.color = new Color(1f, 0.85f, 0.5f, 0.1f + 0.2f * k);
    }

    // ------------------------------------------------------------------ input

    void ReadInput()
    {
#if UNITY_EDITOR
        if (ReplayHooks.Active) { thrust = ReplayHooks.Thrust; return; }   // a scripted regression replay (editor only)
#endif
        Camera cam = Camera.main;
        float wpp = View25D.PlaneUnitsPerPixel;

        // Keyboard: WASD / arrows thrust.
        Vector2 keyThrust = Vector2.zero;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) keyThrust.x -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) keyThrust.x += 1f;
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed) keyThrust.y += 1f;
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed) keyThrust.y -= 1f;
        }

        // Mouse: press on the thruster to start dragging.
        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 mp = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && dragSource == DragSource.None && OverPivot(mp, cam))
                BeginDrag(DragSource.Mouse, -1, mp);
            if (dragSource == DragSource.Mouse)
            {
                if (mouse.leftButton.isPressed) dragCurrentScreen = mp;
                else EndDrag();
            }
        }

        // Touch: one dragging finger at a time.
        var ts = Touchscreen.current;
        if (ts != null)
        {
            bool dragFingerFound = false;
            foreach (var t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                Vector2 tp = t.position.ReadValue();
                if (t.press.wasPressedThisFrame && dragSource == DragSource.None && OverPivot(tp, cam))
                {
                    BeginDrag(DragSource.Touch, id, tp);
                    dragFingerFound = true;
                    continue;
                }
                if (dragSource == DragSource.Touch && id == dragTouchId && t.press.isPressed)
                {
                    dragCurrentScreen = tp;
                    dragFingerFound = true;
                }
            }
            if (dragSource == DragSource.Touch && !dragFingerFound) EndDrag();
        }
        else if (dragSource == DragSource.Touch)
        {
            EndDrag();
        }

        Vector2 dragThrust = Vector2.zero;
        if (dragSource != DragSource.None)
        {
            Vector2 d = (dragCurrentScreen - dragAnchorScreen) * wpp;
            float len = d.magnitude;
            if (len > dragDeadzone) dragThrust = d / len * Mathf.Clamp01(len / maxDragDistance);
        }
        thrust = Vector2.ClampMagnitude(dragThrust + keyThrust, 1f);
    }

    bool OverPivot(Vector2 screenPos, Camera cam)
    {
        if (cam == null) return false;
        Vector2 w = View25D.ScreenToPlane(screenPos);
        return (w - PivotPosition).sqrMagnitude < grabRadius * grabRadius;
    }

    void BeginDrag(DragSource src, int touchId, Vector2 screenPos)
    {
        dragSource = src;
        dragTouchId = touchId;
        dragAnchorScreen = screenPos;
        dragCurrentScreen = screenPos;
    }

    void EndDrag()
    {
        dragSource = DragSource.None;
        dragTouchId = -1;
    }

    // ---------------------------------------------------------------- physics

    float SpinDir => spinClockwise ? -1f : 1f;
    float nextSnapSound;

    void Simulate(float dt)
    {
        Vector2 oldPivotVel = pivotVel;
        // Thrust along the current motion is full strength; the part that turns or brakes is
        // scaled by turnAuthority (low at base, raised by Torque upgrades).
        Vector2 accel = thrust;
        float curSpeed = pivotVel.magnitude;
        if (curSpeed > 0.3f)
        {
            Vector2 vdir = pivotVel / curSpeed;
            Vector2 forward = vdir * Mathf.Max(Vector2.Dot(thrust, vdir), 0f);
            accel = forward + (thrust - forward) * turnAuthority;
        }
        float boost = boostTimer > 0f ? boostMult : 1f;   // emergency booster
        pivotVel += accel * thrustAcceleration * boost * dt;

        // Torque / counter-thrust: cancel the part of the motion that isn't going where we steer.
        float power = thrust.magnitude;
        if (counterThrust > 0f && power > 0.05f)
        {
            Vector2 dir = thrust / power;
            Vector2 off = pivotVel - dir * Mathf.Max(Vector2.Dot(pivotVel, dir), 0f);
            float offLen = off.magnitude;
            if (offLen > 1e-4f)
                pivotVel -= off / offLen * Mathf.Min(offLen, counterThrust * power * dt);
        }

        pivotVel *= Mathf.Exp(-pivotDrag * dt);
        // Speed limit: raised while boosting; afterwards the extra speed bleeds off smoothly.
        float cap = maxPivotSpeed * boost;
        float spd = pivotVel.magnitude;
        if (spd > cap)
        {
            float target = boostTimer > 0f ? cap : Mathf.Max(cap, spd - boostSettle * dt);
            pivotVel *= target / spd;
        }

        // The balls mostly move with the thruster; only a fraction of its acceleration swings them.
        CarryBalls(pivotVel - oldPivotVel);

        ComputeSpacing();

        Vector2 pivot = PivotPosition;
        int steps = Mathf.Max(1, substeps);
        float h = dt / steps;
        float dragFactor = Mathf.Exp(-airDrag * h);
        foreach (var b in balls) b.snap = 0f;

        for (int s = 0; s < steps; s++)
        {
            pivot += pivotVel * h;
            foreach (var b in balls) StepBall(b, pivot, h, dragFactor);
            SolveContacts(pivot);   // nothing passes through anything
        }

        transform.position = new Vector3(pivot.x, pivot.y, transform.position.z);

        if (!alive) return;
        float loudest = 0f;
        int snapped = 0;
        foreach (var b in balls)
        {
            if (b.snap <= snapThreshold) continue;
            loudest = Mathf.Max(loudest, b.snap);
            snapped++;
            b.snapFlash = Mathf.Clamp01(b.snap / 8f);
            Vector2 n = (b.pos - pivot).normalized;
            for (int i = 0; i < 4; i++)
                ParticleBursts.Emit(b.pos + n * BallRadius, (n + Random.insideUnitCircle * 0.6f) * 2f,
                    new Color(ShellColor(b.shell).r, ShellColor(b.shell).g, ShellColor(b.shell).b, 0.8f), 0.12f, 0.25f, 5f);
        }
        // One sound for the whole frame, throttled, slightly louder when several snap together.
        if (snapped > 0 && Time.time >= nextSnapSound)
        {
            nextSnapSound = Time.time + snapSoundCooldown;
            float vol = Mathf.Clamp01(loudest / 8f) * 0.6f * Mathf.Min(1.4f, 1f + 0.1f * (snapped - 1));
            Sfx.Play("snap", vol);
        }
    }

    void CarryBalls(Vector2 pivotDeltaV)
    {
        Vector2 carry = pivotDeltaV * (1f - ballInertia);
        foreach (var b in balls) b.vel += carry;
    }

    void StepBall(Ball b, Vector2 pivot, float h, float dragFactor)
    {
        float L = ShellLength(b.shell);
        Vector2 rel = b.pos - pivot;
        float d = rel.magnitude;
        Vector2 n = d > 1e-4f ? rel / d : Vector2.down;
        Vector2 tan = new Vector2(-n.y, n.x) * SpinDir;

        // The hub can only drive the ball through a taut rope.
        if (b.taut && alive)
        {
            float vt = Vector2.Dot(b.vel - pivotVel, tan);
            float target = SpinSpeedNow * Mathf.Deg2Rad * L;
            float drive = spinDrive * spinMult;
            float acc = Mathf.Clamp((target - vt) * spinResponse + b.spacing, -drive, drive);
            b.vel += tan * acc * h;
        }

        b.vel += Vector2.down * gravity * h;
        // Air drag is measured against a frame that moves with the thruster (mostly), so high
        // thruster speed no longer piles every ball up behind it; speedTrail keeps a little trail.
        Vector2 airVel = pivotVel * (1f - speedTrail);
        b.vel = airVel + (b.vel - airVel) * dragFactor;
        b.pos += b.vel * h;

        // Electrons always sit exactly on their energy level: never pulled out past it, never
        // falling inward. Only the motion along the orbit is kept.
        rel = b.pos - pivot;
        d = rel.magnitude;
        n = d > 1e-4f ? rel / d : Vector2.down;
        b.pos = pivot + n * L;
        float vr = Vector2.Dot(b.vel - pivotVel, n);
        if (vr > 0f) b.snap = Mathf.Max(b.snap, vr);   // a hard outward tug still flashes / sounds
        b.vel -= n * vr;
        b.taut = true;
        // Speed limit relative to the thruster: a fast thruster must not cap the forward-swinging balls.
        b.vel = pivotVel + Vector2.ClampMagnitude(b.vel - pivotVel, maxSpeed * Mathf.Max(1f, spinMult));

    }

    /// <summary>Balls in a shell push toward the middle of the gap between their neighbours.</summary>
    void ComputeSpacing()
    {
        Vector2 pivot = PivotPosition;
        float dir = SpinDir;
        for (int s = 0; s < shellCapacities.Length; s++)
        {
            shellScratch.Clear();
            foreach (var b in balls) if (b.shell == s) shellScratch.Add(b);
            int n = shellScratch.Count;
            if (n == 0) continue;
            if (n == 1) { shellScratch[0].spacing = 0f; continue; }

            SortShellByAngle(pivot, dir);
            float L = ShellLength(s);
            for (int i = 0; i < n; i++)
            {
                float a = Angle(shellScratch[i], pivot, dir);
                float aNext = Angle(shellScratch[(i + 1) % n], pivot, dir);
                float aPrev = Angle(shellScratch[(i - 1 + n) % n], pivot, dir);
                float ahead = Mathf.Repeat(aNext - a, Mathf.PI * 2f);
                float behind = Mathf.Repeat(a - aPrev, Mathf.PI * 2f);
                shellScratch[i].spacing = spacingStrength * (ahead - behind) * L;
            }
        }
    }

    // The shell sort's comparer (made once) and the pivot / spin it measures angles from.
    Vector2 sortPivot;
    float sortDir;
    System.Comparison<Ball> byAngle;

    void SortShellByAngle(Vector2 pivot, float dir)
    {
        sortPivot = pivot;
        sortDir = dir;
        byAngle ??= (x, y) => Angle(x, sortPivot, sortDir).CompareTo(Angle(y, sortPivot, sortDir));
        shellScratch.Sort(byAngle);
    }

    static float Angle(Ball b, Vector2 pivot, float dir)
    {
        Vector2 r = b.pos - pivot;
        return Mathf.Atan2(r.y, r.x) * dir;
    }

    /// <summary>Chain from the thruster to the ball's center (end hidden under the ball). Sags when slack.</summary>
    void UpdateChain(Ball b)
    {
        Vector2 pivot = PivotPosition;
        Vector2 rel = b.pos - pivot;
        float d = rel.magnitude;
        float slack = Mathf.Max(0f, ShellLength(b.shell) - d);

        Vector2 c = rel * 0.5f + Vector2.down * slack * 1.1f;
        float approxLen = 0.5f * (d + c.magnitude + (rel - c).magnitude);
        int n = b.links.Length;
        float linkLen = Mathf.Max(0.2f, approxLen / n * 1.45f);

        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n;
            float u = 1f - t;
            Vector2 p = 2f * u * t * c + t * t * rel;
            Vector2 tan = 2f * u * c + 2f * t * (rel - c);
            float ang = tan.sqrMagnitude > 1e-6f ? Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg - 90f : 0f;
            Transform lt = b.links[i].transform;
            lt.position = pivot + p;
            lt.rotation = Quaternion.Euler(0f, 0f, ang);
            if (!b.linksSized) lt.localScale = Vector3.one * (i % 2 == 1 ? 0.13f : 0.08f);   // dotted field strand
        }
        b.linksSized = true;
    }

    // ---------------------------------------------------------------- visuals

    void UpdateVisuals(float dt)
    {
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 4f);

        // Pod.
        Color body = Color.Lerp(podColor, Color.white, hitFlash);
        if (invulTimer > 0f)
        {
            invulTimer -= dt;
            body.a = Mathf.Repeat(invulTimer * 10f, 1f) > 0.4f ? 1f : 0.25f;
        }
        podBody.color = body;
        float tremble = 1f + 0.035f * Mathf.Sin(Time.time * 23f) + 0.02f * Mathf.Sin(Time.time * 37f);
        podBody.transform.localScale = Vector3.one * coreRadius * 2.3f * tremble;
        podBody.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 18f);
        podGlow.color = new Color(1f, Mathf.Lerp(0.85f, 0.4f, hitFlash), Mathf.Lerp(0.5f, 0.4f, hitFlash),
            0.3f + 0.1f * Mathf.Sin(Time.time * 3f) + 0.4f * hitFlash);

        float nobleShine = alive ? Mathf.Clamp01(NobleBond) : 0f;
        for (int s = 0; s < shellRings.Length; s++)
        {
            Color c = ShellColor(s);
            c.a = ShellCount(s) > 0 ? 0.1f : 0.025f;
            if (nobleShine > 0f)   // Noble Atom: the energy levels shine gold
            {
                float shimmer = 0.8f + 0.2f * Mathf.Sin(Time.time * 4f + s * 1.3f);
                c = Color.Lerp(c, Color.Lerp(NobleGold, Color.white, 0.25f), nobleShine);
                c.a = Mathf.Lerp(c.a, 0.75f * shimmer, nobleShine);
            }
            shellRings[s].color = c;
        }

        grabHint.color = alive && dragSource == DragSource.None
            ? new Color(1f, 0.85f, 0.5f, 0.1f + 0.08f * Mathf.Sin(Time.time * 4f))
            : Color.clear;

        // Faint ring showing the thruster's extra pickup reach (Pickup Range upgrade).
        if (pickupBonus > 0f && alive)
        {
            reachRing.transform.localScale = Vector3.one * (coreRadius + pickupBonus) / 0.485f;
            reachRing.color = new Color(Pickup.Gold.r, Pickup.Gold.g, Pickup.Gold.b, 0.12f);
        }
        else reachRing.color = Color.clear;
        float size = BallWorldSize;

        // Balls. An alkali metal's outermost electron (the one it throws) stands out.
        int outer = AlkaliHighlight.HasValue ? OutermostIndex() : -1;
        Ball special = outer >= 0 ? balls[outer] : null;
        foreach (var b in balls)
        {
            b.snapFlash = Mathf.MoveTowards(b.snapFlash, 0f, dt * 5f);
            b.damageFlash = Mathf.MoveTowards(b.damageFlash, 0f, dt * 4f);
            b.rockTimer -= dt;
            float speed01 = (b.vel - pivotVel).magnitude / Mathf.Max(1f, maxSpeed);
            Color c = b == special ? AlkaliHighlight.Value : ShellColor(b.shell);
            if (b == special) speed01 = Mathf.Max(speed01, 0.5f + 0.3f * Mathf.Sin(Time.time * 6f));   // a bigger, pulsing glow
            b.body.color = Color.Lerp(c, Color.white, b.damageFlash);
            // 2.5D: each energy level is drawn as a tilted orbit, so its electrons pass in front of
            // the core on one side and behind it on the other. Only the picture: they still play
            // (and are shown) on the plane where they are.
            if (b.skin != null)
            {
                float tilt = (25f + 67f * b.shell) * Mathf.Deg2Rad;
                Vector2 rel = b.pos - PivotPosition;
                b.skin.depth = (-rel.x * Mathf.Sin(tilt) + rel.y * Mathf.Cos(tilt)) * OrbitDepth;
            }

            // Armor ring: one extra ring brightness per extra hit the ball can still take.
            // Noble Atom: the bond can't break, so the ring becomes a tight gold edge instead.
            float nobleEdge = Mathf.Clamp01(NobleBond);
            if (nobleEdge > 0f)
            {
                Color edge = Color.Lerp(NobleGold, Color.white, b.snapFlash * 0.7f);
                edge.a = (0.65f + 0.35f * b.snapFlash) * nobleEdge;
                b.armor.color = edge;
                b.armor.transform.localScale = Vector3.one * size * 1.22f;
            }
            else if (b.halogenBond)
            {
                // Electronegativity: a halogen-green ring while the extra bond is there.
                Color ring = GameManager.HalogenColor;
                ring.a = 0.5f + 0.15f * Mathf.Min(b.hp - 1, 3);
                b.armor.color = ring;
                b.armor.transform.localScale = Vector3.one * size * (1.4f + 0.1f * Mathf.Min(b.hp - 1, 3));
            }
            else if (b.hp > 1)
            {
                b.armor.color = new Color(1f, 1f, 1f, Mathf.Min(0.9f, 0.3f + 0.2f * (b.hp - 2)));
                b.armor.transform.localScale = Vector3.one * size * (1.45f + 0.1f * Mathf.Min(b.hp - 2, 3));
            }
            else
            {
                b.armor.color = Color.clear;
            }
            Color g = c;
            g.a = 0.3f + 0.45f * speed01;
            b.glow.color = g;
            b.glow.transform.localScale = Vector3.one * size * (2.5f + 0.8f * speed01);

            // Bond to the core: a faint dotted strand in the shell's color that shimmers along its length.
            Color bond = Color.Lerp(c, Color.white, b.snapFlash * 0.7f);
            float baseA = (b.taut ? 0.4f : 0.2f) + 0.5f * b.snapFlash;
            float now = Time.time;
            for (int i = 0; i < b.links.Length; i++)
            {
                float shimmer = 0.6f + 0.4f * Mathf.Sin(now * 6f - i * 0.9f);
                b.links[i].color = new Color(bond.r, bond.g, bond.b, baseA * shimmer);
            }

            // Upgrade screen: the electrons fade off the map while the core is away.
            if (presence < 1f)
            {
                Fade(b.body); Fade(b.glow); Fade(b.armor);
                foreach (var l in b.links) Fade(l);
            }
            bool trailOn = presence > 0.98f;
            if (b.trail.enabled != trailOn)
            {
                b.trail.enabled = trailOn;
                if (trailOn) b.trail.Clear();
            }
        }

        UpdateThruster(dt);
        UpdateHeadingArrow();
    }


    const float DriveSparkAlpha = 0.2f;   // the wake and bright spot behind the core: kept faint (80% see-through)

    void UpdateThruster(float dt)
    {
        float power = thrust.magnitude;
        if (power > 0.02f)
            thruster.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(thrust.y, thrust.x) * Mathf.Rad2Deg);

        // Emergency boost: a bigger, blue-hot flame along the direction of travel (fades out at the end).
        float bk = alive && boostTimer > 0f ? Mathf.Clamp01(boostTimer / 0.3f) : 0f;
        if (bk > 0f && power <= 0.02f && pivotVel.sqrMagnitude > 0.01f)
            thruster.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(pivotVel.y, pivotVel.x) * Mathf.Rad2Deg);
        float drive = Mathf.Max(power, bk);

        float a = drive > 0.02f ? 0.45f + 0.45f * drive : 0.12f;
        if (!alive) a = 0f;
        Color fc = Color.Lerp(driveColor, boostColor, bk);
        Vector2 back = -(Vector2)thruster.right;

        // Soft wake hugging the back of the nucleus, and a bright spot where the drive pushes off.
        float len = (0.3f + 0.7f * drive) * (1f + 0.5f * bk);
        flame.transform.localPosition = new Vector3(-0.15f - len * 0.3f, 0f, 0f);
        flame.transform.localScale = new Vector3(len * 1.1f, 0.55f + 0.25f * drive, 1f);
        flame.color = new Color(fc.r, fc.g, fc.b, a * 0.55f * DriveSparkAlpha);
        flameCore.transform.localPosition = new Vector3(-coreRadius * 0.9f, 0f, 0f);
        flameCore.transform.localScale = Vector3.one * (0.3f + 0.25f * drive) * (0.9f + 0.1f * Mathf.Sin(Time.time * 30f));
        flameCore.color = new Color(1f, 1f, 1f, a * 0.8f * DriveSparkAlpha);

        // Wavefronts: arcs that leave the back of the core, spread and fade.
        if (alive && drive > 0.05f)
        {
            pulseTimer -= dt;
            if (pulseTimer <= 0f)
            {
                pulseTimer = Mathf.Lerp(0.2f, 0.07f, drive) * (bk > 0f ? 0.6f : 1f);
                int i = pulseNext;
                pulseNext = (pulseNext + 1) % pulses.Length;
                pulseAge[i] = 0f;
                pulseVel[i] = pivotVel * 0.3f + back * (2.5f + 3.5f * drive);
                pulses[i].transform.position = PivotPosition + back * (coreRadius + 0.05f);
                pulses[i].transform.rotation = thruster.rotation;
            }
        }
        const float life = 0.5f;
        for (int i = 0; i < pulses.Length; i++)
        {
            if (pulseAge[i] >= life) { pulses[i].color = Color.clear; continue; }
            pulseAge[i] += dt;
            float k = Mathf.Clamp01(pulseAge[i] / life);
            Transform t = pulses[i].transform;
            t.position += (Vector3)(pulseVel[i] * dt);
            float sz = 0.35f + 0.9f * k;
            t.localScale = new Vector3(sz * 0.45f, sz, 1f);   // flattened: reads as an arc / wavefront
            pulses[i].color = new Color(fc.r, fc.g, fc.b, (1f - k) * 0.75f);
        }

        // A few motes of light in the wake.
        if (alive && drive > 0.05f)
        {
            thrusterEmit -= dt;
            if (thrusterEmit <= 0f)
            {
                thrusterEmit = Mathf.Lerp(0.08f, 0.03f, drive) * (bk > 0f ? 0.5f : 1f);
                Vector2 origin = PivotPosition + back * (coreRadius + 0.1f);
                Vector2 v = pivotVel * 0.5f + back * Random.Range(2f, 4f) * drive + Random.insideUnitCircle * 0.8f;
                Color c = Color.Lerp(fc, Color.white, Random.value * 0.6f);
                c.a = 0.7f;
                ParticleBursts.Emit(origin, v, c, Random.Range(0.06f, 0.12f), Random.Range(0.25f, 0.45f), 3f);
            }
        }
    }

    // ------------------------------------------------------------ gameplay api

    /// <summary>Adds a ball to the innermost shell with room. Returns false if every shell is full.</summary>
    public bool AddBall()
    {
        if (!alive) return false;
        for (int s = 0; s < shellCapacities.Length; s++)
        {
            if (ShellCount(s) >= shellCapacities[s]) continue;

            // Place it in the middle of the biggest gap in this shell.
            Vector2 pivot = PivotPosition;
            float dir = SpinDir;
            shellScratch.Clear();
            foreach (var b in balls) if (b.shell == s) shellScratch.Add(b);
            float angle;
            if (shellScratch.Count == 0)
            {
                angle = Random.Range(0f, Mathf.PI * 2f);
            }
            else
            {
                SortShellByAngle(pivot, dir);
                float bestGap = -1f;
                angle = 0f;
                for (int i = 0; i < shellScratch.Count; i++)
                {
                    float a = Angle(shellScratch[i], pivot, dir);
                    float gap = shellScratch.Count == 1
                        ? Mathf.PI * 2f
                        : Mathf.Repeat(Angle(shellScratch[(i + 1) % shellScratch.Count], pivot, dir) - a, Mathf.PI * 2f);
                    if (gap > bestGap) { bestGap = gap; angle = a + gap * 0.5f; }
                }
                angle *= dir; // back to world angle
            }

            float L = ShellLength(s);
            Vector2 n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tan = new Vector2(-n.y, n.x) * dir;
            var ball = CreateBall(s, pivot + n * L, pivotVel + tan * SpinSpeedNow * Mathf.Deg2Rad * L);
            ParticleBursts.Burst(ball.pos, ShellColor(s), 14, 4f, 0.22f, 0.5f);
            return true;
        }
        return false;
    }

    /// <summary>True if the thruster or any ball overlaps the circle (used for collecting pickups).</summary>
    public bool Touches(Vector2 p, float r)
    {
        if (!alive || ShakingApart) return false;
        float rc = r + coreRadius + pickupBonus;
        if ((PivotPosition - p).sqrMagnitude < rc * rc) return true;
        float rb = r + BallRadius + pickupBonus;
        foreach (var b in balls)
            if ((b.pos - p).sqrMagnitude < rb * rb) return true;
        return false;
    }

    public enum ElectronHit { None, Survived, Taken }

    /// <summary>
    /// An enemy at p (radius r) touching an electron: the electron takes a hit. If that was its
    /// last one it leaves the atom (Taken): it is removed quietly and its position and color are
    /// returned, so the enemy can show it being snatched or knocked away. Electrons listed in
    /// 'skip' are passed through (piercing gamma rays); the one hit is added to it. An electron
    /// that survives glides along its orbital out of 'from' (if given) and can't be hit meanwhile,
    /// except by what ignores binding (positrons).
    /// </summary>
    public ElectronHit HitElectron(Vector2 p, float r, out Vector2 takenPos, out Color takenColor, List<object> skip = null,
                                   bool ignoreBinding = false, Transform from = null)
    {
        takenPos = p;
        takenColor = Pickup.OrbColor;
        if (!alive || ShakingApart) return ElectronHit.None;
        float rb = r + BallRadius + contactSlop;   // electrons are solid: they stop right at an enemy's surface
        for (int i = 0; i < balls.Count; i++)
        {
            Ball b = balls[i];
            if ((skip != null && skip.Contains(b)) || (b.pos - p).sqrMagnitude >= rb * rb) continue;
            skip?.Add(b);
            OnHitReaction();
            if (!ignoreBinding && NobleBond > 0f)   // Noble Atom: an unbreakable bond
            {
                NobleBlock(b);
                return ElectronHit.Survived;
            }
            if (!ignoreBinding && b.halogenBond)   // Lab Electronegativity: the halogen holds on once more
            {
                HalogenHold(b, from, r);
                return ElectronHit.Survived;
            }
            if (ignoreBinding) b.hp = 0;
            if (--b.hp > 0)
            {
                b.damageFlash = 1f;
                ParticleBursts.Burst(b.pos, Color.white, 10, 4f, 0.2f, 0.4f);
                Sfx.Play("snap", 0.8f);
                return ElectronHit.Survived;
            }
            takenPos = b.pos;
            takenColor = ShellColor(b.shell);
            Sfx.Play("snap");
            if (GameManager.Instance != null) GameManager.Instance.AddShake(0.15f);
            Destroy(b.root);
            balls.RemoveAt(i);
            return ElectronHit.Taken;
        }
        return ElectronHit.None;
    }

    // ------------------------------------------------------------- solid contacts

    /// <summary>
    /// Electrons are solid, like real bodies: they stay on their orbit and never inside a dust
    /// grain or an enemy. One that overlaps something is put back on its orbit just touching it,
    /// on the side it came from, and loses any motion along the orbit into it, so the spin presses
    /// it against a rock and a drifting rock or a pushing enemy shoves it along. Electrons on the
    /// same orbit don't overlap each other either: they bunch up behind a blocked one. (Positrons
    /// annihilate and gamma rays pierce, so they aren't solid; a black hole's core crushes.)
    /// </summary>
    // The solid things an electron can't pass through, gathered once per solve (nothing in a solve
    // moves them), in the same order the lists hold them: dust grains, then solid enemies.
    readonly List<Vector2> obstacleAt = new List<Vector2>();
    readonly List<float> obstacleRadius = new List<float>();

    void SolveContacts(Vector2 pivot)
    {
        obstacleAt.Clear();
        obstacleRadius.Clear();
        foreach (var h in Hazard.All)
            if (h != null && h.Type == HazardType.Asteroid) { obstacleAt.Add(h.transform.position); obstacleRadius.Add(h.radius); }
        foreach (var e in EnemyMover.All)
            if (e != null && !e.IsDead && SolidToElectrons(e.Type)) { obstacleAt.Add(e.Position); obstacleRadius.Add(e.radius); }

        foreach (var b in balls)
        {
            b.blocked = false;
            PushOutOfObstacles(b, pivot);
        }
        SeparateOrbitMates(pivot);
        foreach (var b in balls) PushOutOfObstacles(b, pivot);   // obstacles have the last word
    }

    static bool SolidToElectrons(EnemyType t) => t == EnemyType.Shard || t == EnemyType.Brute || t == EnemyType.Broken;

    void PushOutOfObstacles(Ball b, Vector2 pivot)
    {
        float L = ShellLength(b.shell);
        for (int i = 0; i < obstacleAt.Count; i++) PushOutAlongOrbit(b, pivot, L, obstacleAt[i], obstacleRadius[i]);
    }

    /// <summary>If the electron overlaps the circle (c, radius), moves it along its orbit to where it just touches.</summary>
    void PushOutAlongOrbit(Ball b, Vector2 pivot, float L, Vector2 c, float radius)
    {
        float rr = radius + BallRadius;
        if ((b.pos - c).sqrMagnitude >= rr * rr) return;
        Vector2 toC = c - pivot;
        float D = toC.magnitude;
        if (D < 1e-4f || L < 1e-4f) return;
        // Where the orbit (radius L) meets the circle around it (radius rr): at phi +- delta.
        float cosDelta = (L * L + D * D - rr * rr) / (2f * L * D);
        if (cosDelta <= -1f) return;   // the whole orbit is inside it: nowhere to stand (can't happen beside the core)
        float delta = Mathf.Acos(Mathf.Min(cosDelta, 1f));
        float phi = Mathf.Atan2(toC.y, toC.x);
        Vector2 rel = b.pos - pivot;
        float off = Mathf.DeltaAngle(phi * Mathf.Rad2Deg, Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg);
        float side = off >= 0f ? 1f : -1f;   // leave by the side it's on (it came from there)
        float a = phi + side * (delta + 0.002f);
        Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        b.pos = pivot + u * L;
        Vector2 away = new Vector2(-u.y, u.x) * side;   // along the orbit, away from it
        float into = Vector2.Dot(b.vel - pivotVel, away);
        if (into < 0f) b.vel -= away * into;
        b.blocked = true;
    }

    /// <summary>Electrons on the same orbit push apart along it; a blocked one holds, the other gives way.</summary>
    void SeparateOrbitMates(Vector2 pivot)
    {
        float min = 2f * BallRadius;
        for (int i = 0; i < balls.Count; i++)
            for (int j = i + 1; j < balls.Count; j++)
            {
                Ball p = balls[i], q = balls[j];
                if (p.shell != q.shell || (p.pos - q.pos).sqrMagnitude >= min * min) continue;
                float L = ShellLength(p.shell);
                if (L < 1e-4f) continue;
                Vector2 rp = p.pos - pivot, rq = q.pos - pivot;
                float ap = Mathf.Atan2(rp.y, rp.x), aq = Mathf.Atan2(rq.y, rq.x);
                float gap = Mathf.DeltaAngle(ap * Mathf.Rad2Deg, aq * Mathf.Rad2Deg) * Mathf.Deg2Rad;   // q relative to p
                float dir = gap >= 0f ? 1f : -1f;
                float need = 2f * Mathf.Asin(Mathf.Min(1f, min / (2f * L))) + 0.002f;
                float deficit = need - Mathf.Abs(gap);
                if (deficit <= 0f) continue;
                float moveP = p.blocked == q.blocked ? 0.5f : p.blocked ? 0f : 1f;
                ap -= dir * deficit * moveP;
                aq += dir * deficit * (1f - moveP);
                p.pos = pivot + new Vector2(Mathf.Cos(ap), Mathf.Sin(ap)) * L;
                q.pos = pivot + new Vector2(Mathf.Cos(aq), Mathf.Sin(aq)) * L;
                // No closing speed along the orbit between them.
                Vector2 t = new Vector2(-Mathf.Sin(aq), Mathf.Cos(aq)) * dir;   // from p toward q, along the orbit
                float vp = Vector2.Dot(p.vel - pivotVel, t), vq = Vector2.Dot(q.vel - pivotVel, t);
                if (vp > vq)
                {
                    float shared = p.blocked && !q.blocked ? vp : q.blocked && !p.blocked ? vq : (vp + vq) * 0.5f;
                    p.vel += t * (shared - vp);
                    q.vel += t * (shared - vq);
                }
                if (p.blocked || q.blocked) p.blocked = q.blocked = true;   // a jam behind a blocked one holds
            }
    }

    /// <summary>Noble Atom: a hit that the bond shrugged off (a gold flash along it).</summary>
    void NobleBlock(Ball b)
    {
        b.snapFlash = 1f;
        ParticleBursts.Burst(b.pos, NobleGold, 12, 4.5f, 0.2f, 0.4f);
        Sfx.Play("block", 0.7f);
    }

    /// <summary>Size of an electron on the map (for the snatched copies enemies carry off).</summary>
    public float ElectronSize => BallWorldSize;

    /// <summary>Applies upgrade levels on top of the base (Inspector) values.</summary>
    public void ApplyUpgrades(float speedMultiplier, float thrustMultiplier, float extraCounterThrust,
        float extraTurnAuthority, int extraBallHits)
    {
        maxPivotSpeed = baseMaxSpeed * speedMultiplier;
        thrustAcceleration = baseThrust * thrustMultiplier;
        counterThrust = baseCounterThrust + extraCounterThrust;
        turnAuthority = Mathf.Clamp01(baseTurnAuthority + extraTurnAuthority);
        int newMax = Mathf.Max(1, baseBallHits + extraBallHits);
        int gained = newMax - ballMaxHits;
        ballMaxHits = newMax;
        if (gained > 0) foreach (var b in balls) b.hp += gained;   // existing balls get the armor too
    }

    /// <summary>
    /// Upgrades beyond movement: ball size multiplier, extra pickup reach (world units),
    /// and the Repel / Emergency Booster levels (0 = locked).
    /// </summary>
    public void ApplyExtraUpgrades(float ballScaleMultiplier, float pickupRangeBonus, int repel, int booster)
    {
        ballScale = Mathf.Max(0.1f, ballScaleMultiplier);
        pickupBonus = Mathf.Max(0f, pickupRangeBonus);
        repelLevel = Mathf.Max(0, repel);
        boostLevel = Mathf.Max(0, booster);
        float size = BallWorldSize;
        foreach (var b in balls)
        {
            b.body.transform.localScale = Vector3.one * size;
            b.trail.widthMultiplier = size * 0.55f;
        }
    }

    // ---------------------------------------------------------- hit reactions

    /// <summary>The thruster or a ball was hit: fire the unlocked Repel blast and Emergency Booster.</summary>
    /// <summary>
    /// Alkali: the atom's own throw exploding next to it shoves it away from the blast, by up to
    /// 'strength' x top speed point-blank, fading to nothing at 'radius'. Never hurts it.
    /// </summary>
    public void BlastPush(Vector2 from, float radius, float strength)
    {
        if (!alive || ShakingApart || radius <= 0f) return;
        Vector2 d = PivotPosition - from;
        float dist = d.magnitude;
        if (dist >= radius) return;
        float k = 1f - dist / radius;
        Vector2 dir = dist > 1e-3f ? d / dist
                    : pivotVel.sqrMagnitude > 0.01f ? pivotVel.normalized : Vector2.up;
        Vector2 old = pivotVel;
        pivotVel = Vector2.ClampMagnitude(pivotVel + dir * maxPivotSpeed * strength * k, maxPivotSpeed * 1.5f);
        CarryBalls(pivotVel - old);
    }

    bool halogenBonds;

    /// <summary>
    /// Lab Electronegativity, set by GameManager: true while the halogen's power is on. Turning on
    /// gives every electron (and every one gained meanwhile) its extra bond; turning off takes the
    /// unused ones back.
    /// </summary>
    public bool HalogenBonds
    {
        get => halogenBonds;
        set
        {
            if (value == halogenBonds) return;
            halogenBonds = value;
            foreach (var b in balls) b.halogenBond = value;
        }
    }

    /// <summary>Electronegativity holding an electron through a hit (spends its extra bond).</summary>
    void HalogenHold(Ball b, Transform from, float r)
    {
        b.halogenBond = false;
        b.damageFlash = 1f;
        ParticleBursts.Burst(b.pos, GameManager.HalogenColor, 12, 4.5f, 0.2f, 0.4f);
        Sfx.Play("block", 0.6f);
    }

    void OnHitReaction()
    {
        if (!alive) return;
        if (boostLevel > 0) TriggerBoost();
        if (repelLevel > 0 && repelTimer <= 0f) RepelBlast();
    }

    /// <summary>Shockwave around the thruster that knocks enemies back and turns them away (never kills).</summary>
    void RepelBlast()
    {
        repelTimer = repelCooldown;
        int extra = repelLevel - 1;
        float radius = repelRadius + extra * repelRadiusPerLevel;
        float force = repelForce + extra * repelForcePerLevel;
        float turn = Mathf.Clamp01(repelTurn + extra * repelTurnPerLevel);
        Vector2 c = PivotPosition;

        for (int i = EnemyMover.All.Count - 1; i >= 0; i--) EnemyMover.All[i].Repel(c, radius, force, turn);
        foreach (var h in Hazard.All) h.Repel(c, radius, force);

        ShockRing.Spawn(c, radius, repelColor);
        ParticleBursts.Burst(c, repelColor, 26, radius * 2.2f, 0.22f, 0.45f);
        Sfx.Play("repel");
        if (GameManager.Instance != null) GameManager.Instance.AddShake(0.25f);
    }

    /// <summary>Temporarily raises top speed and thrust, with a kick toward where you're steering.</summary>
    void TriggerBoost()
    {
        bool fresh = boostTimer <= 0f;
        int extra = boostLevel - 1;
        boostMult = boostMultiplier + extra * boostMultiplierPerLevel;
        boostTimer = boostDuration + extra * boostDurationPerLevel;

        Vector2 dir = thrust.sqrMagnitude > 0.01f ? thrust.normalized
                    : pivotVel.sqrMagnitude > 0.01f ? pivotVel.normalized : Vector2.zero;
        if (dir != Vector2.zero)
        {
            Vector2 old = pivotVel;
            pivotVel += dir * maxPivotSpeed * (boostMult - 1f) * 0.6f;
            CarryBalls(pivotVel - old);
        }
        if (fresh)
        {
            Sfx.Play("boost");
            ParticleBursts.Burst(PivotPosition, boostColor, 18, 6f, 0.25f, 0.5f);
        }
    }

    void RebuildShellRings()
    {
        foreach (var r in shellRings) if (r != null) Destroy(r.gameObject);
        shellRings = new SpriteRenderer[shellCapacities.Length];
        for (int s = 0; s < shellRings.Length; s++)
            shellRings[s] = NewSprite("ShellRing" + s, pod, ProcSprites.Ring, Color.clear, -10, ShellLength(s) / 0.485f);
    }

    /// <summary>
    /// Replaces the shell layout (used by game-changing upgrades). Balls in shells that no
    /// longer exist are removed; balls in surviving shells simply get the new rope length.
    /// </summary>
    public void SetShellLayout(int[] capacities, float[] lengths)
    {
        shellCapacities = (int[])capacities.Clone();
        shellLengths = (float[])lengths.Clone();
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            if (balls[i].shell < shellCapacities.Length) continue;
            ParticleBursts.Burst(balls[i].pos, ShellColor(balls[i].shell), 12, 6f, 0.28f, 0.7f);
            Destroy(balls[i].root);
            balls.RemoveAt(i);
        }
        RebuildShellRings();
    }

    /// <summary>
    /// Gravity well: pulls the thruster and each ball toward the hazard. The pull on the thruster
    /// is capped below the thrust it can push away with right now (this scales with Speed / Torque
    /// upgrades), so a well can always be escaped, even at the core. The electrons are pulled
    /// with the same reduction.
    /// </summary>
    public void ApplyPull(Hazard h, float dt)
    {
        if (!alive) return;
        Vector2 pull = h.PullAt(PivotPosition);
        float raw = pull.magnitude;
        float scale = 1f;
        if (raw > 1e-4f)
        {
            float cap = wellEscapeMargin * EscapeAccel(-pull / raw);
            if (raw > cap) scale = cap / raw;
        }
        pivotVel += pull * scale * dt;
        foreach (var b in balls) b.vel += h.PullAt(b.pos) * scale * dt;
    }

    /// <summary>
    /// How hard the thruster can accelerate toward dir at this moment (without the booster):
    /// full thrust along its motion, only turnAuthority of it for turning / braking.
    /// </summary>
    float EscapeAccel(Vector2 dir)
    {
        float a = thrustAcceleration;
        float spd = pivotVel.magnitude;
        if (spd > 0.3f)
        {
            float c = Mathf.Max(Vector2.Dot(dir, pivotVel / spd), 0f);
            a *= c * c + (1f - c * c) * turnAuthority;
        }
        return a;
    }

    /// <summary>
    /// Solid circle (asteroid / gravity-well core). A well's core destroys balls outright; an
    /// asteroid bounces them off and costs one hit (armor counts). The thruster is pushed out,
    /// bounced, and takes a hit.
    /// </summary>
    /// <param name="ejectSpeed">Extra outward speed given to the thruster on contact.</param>
    /// <param name="crushBalls">True for a well's core: balls are destroyed regardless of armor.</param>
    /// <param name="source">The hazard itself: a bound electron that survives glides out of it.</param>
    public void HazardCircle(Vector2 c, float r, Vector2 hazardVel, Color col, float ejectSpeed, bool crushBalls = true,
                             Transform source = null)
    {
        if (!alive || ShakingApart) return;

        float rb = r + BallRadius;
        bool hit = false;
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            Ball b = balls[i];
            Vector2 off = b.pos - c;
            float touch = crushBalls ? rb : rb + contactSlop;   // dust: resting against it counts (it's solid)
            if (off.sqrMagnitude >= touch * touch) continue;
            if (crushBalls)
            {
                if (GameManager.Instance != null) GameManager.Instance.TryConductiveZap(b.pos, null);   // Conductive: it goes out as a zap
                RemoveBall(i, col);
                hit = true;
                continue;
            }

            // Dust: solid (SolveContacts keeps the electron on its orbit, outside the grain). While
            // touching, it takes a hit now and then (rockTimer).
            if (b.rockTimer > 0f) continue;
            b.rockTimer = asteroidHitCooldown;
            hit = true;
            if (NobleBond > 0f) { NobleBlock(b); continue; }                           // Noble Atom: dust can't break the bond
            if (b.halogenBond) { HalogenHold(b, source, r); continue; }               // Lab Electronegativity
            if (--b.hp <= 0)
            {
                if (GameManager.Instance != null) GameManager.Instance.TryConductiveZap(b.pos, null);
                RemoveBall(i, col);
            }
            else
            {
                b.damageFlash = 1f;
                ParticleBursts.Burst(b.pos, col, 10, 4f, 0.2f, 0.4f);
                Sfx.Play("snap", 0.8f);
            }
        }
        if (hit) OnHitReaction();

        Vector2 rel = PivotPosition - c;
        float d = rel.magnitude;
        float rc = r + coreRadius;
        if (d >= rc) return;

        Vector2 n = d > 1e-4f ? rel / d : Vector2.up;
        transform.position = new Vector3(c.x + n.x * rc, c.y + n.y * rc, transform.position.z);

        Vector2 old = pivotVel;
        float vr = Vector2.Dot(pivotVel - hazardVel, n);
        if (vr < 0f) pivotVel -= n * vr * 1.6f;          // bounce off
        pivotVel += n * ejectSpeed;
        CarryBalls(pivotVel - old);

        if (CanBeHit)
        {
            ParticleBursts.Burst(PivotPosition - n * coreRadius, col, 14, 5f, 0.3f, 0.6f);
            TakeHit(n * 3f, col);
        }
    }

    /// <summary>
    /// Excited Atom abilities: burns the outermost electron (the highest shell, so inner energy
    /// levels stay filled). False if there is none.
    /// </summary>
    public bool SacrificeOutermost(Color fxColor, out Vector2 at)
    {
        at = PivotPosition;
        int best = -1;
        for (int i = 0; i < balls.Count; i++)
            if (best < 0 || balls[i].shell >= balls[best].shell) best = i;
        if (best < 0) return false;
        Ball b = balls[best];
        at = b.pos;
        ParticleBursts.Burst(b.pos, ShellColor(b.shell), 18, 7f, 0.3f, 0.6f);
        ParticleBursts.Burst(b.pos, fxColor, 14, 9f, 0.25f, 0.5f);
        Destroy(b.root);
        balls.RemoveAt(best);
        return true;
    }

    /// <summary>
    /// Electrodash: the whole atom jumps by 'offset' at once, keeps flying that way, and is
    /// untouchable for 'invulnerable' seconds.
    /// </summary>
    /// <summary>
    /// The Excited atom's dash: a jump by 'offset', leaving at least 'exitShare' of top speed along
    /// it. Above 1 that's past the speed limit, and the extra bleeds off like the booster's does.
    /// </summary>
    public void Dash(Vector2 offset, float invulnerable, float exitShare)
    {
        if (!alive) return;
        transform.position += (Vector3)offset;
        foreach (var b in balls) b.pos += offset;
        float len = offset.magnitude;
        if (len > 1e-4f)
        {
            Vector2 old = pivotVel;
            pivotVel = offset / len * Mathf.Max(pivotVel.magnitude, maxPivotSpeed * exitShare);
            CarryBalls(pivotVel - old);
        }
        invulTimer = Mathf.Max(invulTimer, invulnerable);
    }

    void RemoveBall(int index, Color hitColor)
    {
        Ball b = balls[index];
        ParticleBursts.Burst(b.pos, ShellColor(b.shell), 16, 6f, 0.28f, 0.6f);
        ParticleBursts.Burst(b.pos, hitColor, 10, 5f, 0.25f, 0.5f);
        Sfx.Play("pop");
        if (GameManager.Instance != null) GameManager.Instance.AddShake(0.2f);
        Destroy(b.root);
        balls.RemoveAt(index);
    }

    void ClearBalls(bool burst)
    {
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            if (burst) ParticleBursts.Burst(balls[i].pos, ShellColor(balls[i].shell), 12, 6f, 0.28f, 0.7f);
            Destroy(balls[i].root);
        }
        balls.Clear();
        heldOut = 0;
    }

    /// <summary>The ball in the highest shell (the one abilities burn and the alkali metal throws), or -1.</summary>
    int OutermostIndex()
    {
        int best = -1;
        for (int i = 0; i < balls.Count; i++)
            if (best < 0 || balls[i].shell >= balls[best].shell) best = i;
        return best;
    }

    /// <summary>
    /// Alkali metal: the outermost electron leaves its orbit to be thrown. It still counts as the
    /// atom's (HeldOut) until ReturnHeld. False if there is none.
    /// </summary>
    /// <summary>Where the electron a throw would take (the outermost) is now. False if there is none.</summary>
    public bool OutermostPosition(out Vector2 at)
    {
        int i = OutermostIndex();
        at = i >= 0 ? balls[i].pos : PivotPosition;
        return i >= 0;
    }

    public bool ThrowOutermost(out Vector2 at)
    {
        at = PivotPosition;
        int i = OutermostIndex();
        if (i < 0) return false;
        Ball b = balls[i];
        at = b.pos;
        Destroy(b.root);
        balls.RemoveAt(i);
        heldOut++;
        return true;
    }

    /// <summary>The thrown electron is back: it rejoins an orbit.</summary>
    public void ReturnHeld()
    {
        if (heldOut <= 0) return;
        heldOut--;
        if (alive) AddBall();
    }

    /// <summary>True if the circle touches the core or an electron (no pickup reach).</summary>
    public bool Contacts(Vector2 p, float r)
    {
        if (!alive || ShakingApart) return false;
        float rc = r + coreRadius;
        if ((PivotPosition - p).sqrMagnitude < rc * rc) return true;
        float rb = r + BallRadius;
        foreach (var b in balls)
            if ((b.pos - p).sqrMagnitude < rb * rb) return true;
        return false;
    }

    /// <summary>Called by an enemy that reached the thruster.</summary>
    public void TakeHit(Vector2 force, Color enemyColor)
    {
        if (!CanBeHit) return;
        Vector2 old = pivotVel;
        pivotVel = Vector2.ClampMagnitude(pivotVel + force * impactScale, maxPivotSpeed * 1.5f);
        CarryBalls(pivotVel - old);
        invulTimer = invulnerableTime;
        hitFlash = 1f;
        ParticleBursts.Burst(PivotPosition, enemyColor, 18, 7f, 0.3f, 0.6f);
        ParticleBursts.Burst(PivotPosition, podColor, 10, 4f, 0.25f, 0.5f);
        if (GameManager.Instance != null) GameManager.Instance.OnPlayerHit();
        OnHitReaction();
    }

    /// <summary>Destroys the thruster and all balls (game over).</summary>
    public void Kill()
    {
        if (!alive) return;
        alive = false;
        meltingDown = false;
        secondWinding = false;
        pod.localPosition = Vector3.zero;
        EndDrag();
        ParticleBursts.Burst(PivotPosition, podColor, 40, 10f, 0.35f, 1.1f);
        ParticleBursts.Burst(PivotPosition, driveColor, 20, 7f, 0.3f, 0.8f);
        ClearBalls(true);
        pod.gameObject.SetActive(false);
    }

    /// <summary>
    /// Prepares for a run. hard = stop moving and remove all balls (after dying / from the
    /// title); otherwise keep balls and motion. The thruster keeps its world position.
    /// </summary>
    public void ResetState(bool hard = true)
    {
        alive = true;
        meltingDown = false;
        secondWinding = false;
        pod.localPosition = Vector3.zero;
        invulTimer = 0f;
        hitFlash = 0f;
        boostTimer = 0f;
        repelTimer = 0f;
        pod.gameObject.SetActive(true);
        if (!hard) return;
        pivotVel = Vector2.zero;
        ClearBalls(false);
    }

    // -------------------------------------------------------- spaceship turrets

    /// <summary>
    /// Spaceship: the inner orbital's electrons are emitters (true) or plain electrons again
    /// (false). An emitter is an electron like any other (it orbits, swings, can be hit, and is
    /// protected by whatever protects electrons); it just carries an emitter that aims and fires.
    /// Call it after SetShellLayout, which sets how many the inner orbital holds.
    /// </summary>
    public void SetTurretShell(bool on)
    {
        if (on == turretShell) return;
        turretShell = on;
        foreach (var b in balls)
        {
            if (on && b.shell == 0 && b.turret == null) AttachTurret(b, true);
            else if (!on && b.turret != null) DetachTurret(b);
        }
    }

    /// <summary>Angular Momentum: electrons orbit this many times faster (the hub drives them harder to match).</summary>
    public void SetSpinMultiplier(float multiplier) => spinMult = Mathf.Max(0.1f, multiplier);
    float spinMult = 1f;
    float SpinSpeedNow => spinSpeed * spinMult;

    /// <summary>Fire Rate (shots/s multiplier) and Turret Range (extra world units) upgrades.</summary>
    public void ApplyTurretUpgrades(float fireRateMultiplier, float rangeBonus, bool waves = false)
    {
        fireRateMult = Mathf.Max(0.05f, fireRateMultiplier);
        turretRangeBonus = Mathf.Max(0f, rangeBonus);
        decayWaves = waves;
    }

    /// <summary>Input is ignored on this frame (the click that fired an ability).</summary>
    public static int SuppressInputFrame = -1;

    /// <summary>Play mode starts without a domain reload: statics outlive a Play session (see ProcMeshes).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay() => SuppressInputFrame = -1;

    bool decayWaves;   // Lab Decay Waves: emitters fire widening arcs instead of bolts
    [Tooltip("Decay Waves: how fast a wave travels (world units per second).")]
    public float decayWaveSpeed = 11f;

    /// <summary>Puts an emitter on an electron: it takes the electron's place in the picture.</summary>
    void AttachTurret(Ball b, bool effects)
    {
        var t = new Turret { ball = b };
        t.root = new GameObject("Emitter");
        t.root.transform.SetParent(b.bob, false);
        t.mount = t.root.transform;
        t.glow = NewSprite("Glow", t.mount, ProcSprites.Glow, Color.clear, 12, 0.6f);
        t.symbol = NewSprite("Trefoil", t.mount, ProcSprites.Trefoil, new Color(turretColor.r, turretColor.g, turretColor.b, 0.85f), 13, 0.36f);
        t.barrel = new GameObject("Barrel").transform;
        t.barrel.SetParent(t.mount, false);
        t.tube = NewSprite("Beam", t.barrel, ProcSprites.Glow, new Color(turretColor.r, turretColor.g, turretColor.b, 0.8f), 14, 1f);
        t.tube.transform.localScale = new Vector3(0.36f, 0.1f, 1f);
        t.muzzle = NewSprite("Muzzle", t.barrel, ProcSprites.Glow, Color.clear, 15, 0.4f);
        t.muzzle.transform.localPosition = new Vector3(0.3f, 0f, 0f);
        t.hub = NewSprite("Hub", t.mount, ProcSprites.Ball, turretColor, 15, 0.13f);
        Skin3D.Add(t.hub);

        Vector2 out1 = b.pos - PivotPosition;
        t.aim = out1.sqrMagnitude > 1e-4f ? Mathf.Atan2(out1.y, out1.x) * Mathf.Rad2Deg : 0f;
        t.cooldown = 0.25f + 0.3f * TurretCount;   // staggered so they don't fire in unison
        b.body.gameObject.SetActive(false);         // the emitter is what shows
        b.glow.gameObject.SetActive(false);
        b.turret = t;
        if (effects) ParticleBursts.Burst(b.pos, turretColor, 16, 4f, 0.22f, 0.5f);
    }

    /// <summary>Back to a plain electron.</summary>
    void DetachTurret(Ball b)
    {
        if (b.turret == null) return;
        Destroy(b.turret.root);
        b.turret = null;
        b.body.gameObject.SetActive(true);
        b.glow.gameObject.SetActive(true);
    }

    void UpdateTurrets(float dt)
    {
        if (!turretShell) return;
        float range = TurretRangeNow;
        EnemyMover claimed = null;   // the next emitter prefers a different target
        int n = 0;
        foreach (var b in balls)
        {
            Turret t = b.turret;
            if (t == null) continue;
            t.appear = Mathf.MoveTowards(t.appear, 1f, dt * 4f);
            t.recoil = Mathf.MoveTowards(t.recoil, 0f, dt * 9f);
            t.flash = Mathf.MoveTowards(t.flash, 0f, dt * 14f);
            t.cooldown -= dt;

            Vector2 mount = b.pos;
            Vector2 outward = b.pos - PivotPosition;
            float desired = outward.sqrMagnitude > 1e-4f ? Mathf.Atan2(outward.y, outward.x) * Mathf.Rad2Deg : t.aim;   // idle: point out
            EnemyMover target = alive && dt > 0f ? FindTarget(mount, range, claimed) : null;
            if (target != null)
            {
                Vector2 d = Lead(mount, target) - mount;
                desired = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                claimed = target;
            }
            t.aim = Mathf.MoveTowardsAngle(t.aim, desired, turretTurnSpeed * dt);
            if (target != null && t.cooldown <= 0f && Mathf.Abs(Mathf.DeltaAngle(t.aim, desired)) < 8f)
                Fire(t);

            // Visuals: pop in when built, recoil and muzzle flash when firing; it flashes when hit
            // like any electron.
            float a = t.appear - 1f;
            float pop = 1f + 2.7f * a * a * a + 1.7f * a * a;   // ease-out-back
            t.root.transform.localScale = Vector3.one * Mathf.Max(0.01f, pop);
            t.barrel.rotation = Quaternion.Euler(0f, 0f, t.aim);
            t.tube.transform.localPosition = new Vector3(0.13f - 0.07f * t.recoil, 0f, 0f);
            t.muzzle.color = new Color(turretColor.r, turretColor.g, turretColor.b, 0.9f * t.flash);
            t.muzzle.transform.localScale = Vector3.one * (0.25f + 0.3f * t.flash);
            t.hub.color = Color.Lerp(turretColor, Color.white, Mathf.Max(t.flash * 0.6f, b.damageFlash));
            t.glow.color = new Color(turretColor.r, turretColor.g, turretColor.b, 0.2f + 0.1f * Mathf.Sin(Time.time * 4f + n) + 0.3f * t.flash);
            t.symbol.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f);
            t.symbol.color = Color.Lerp(new Color(turretColor.r, turretColor.g, turretColor.b, 0.85f), Color.white, b.damageFlash);
            n++;
        }
    }

    /// <summary>Nearest living enemy in range; 'avoid' is skipped if there is any other choice.</summary>
    static EnemyMover FindTarget(Vector2 from, float range, EnemyMover avoid)
    {
        EnemyMover best = null, second = null;
        float bestD = range * range, secondD = range * range;
        foreach (var e in EnemyMover.All)
        {
            if (e == null || e.IsDead) continue;
            float d = (e.Position - from).sqrMagnitude;
            if (d >= secondD) continue;
            if (d < bestD)
            {
                second = best; secondD = bestD;
                best = e; bestD = d;
            }
            else
            {
                second = e; secondD = d;
            }
        }
        return best == avoid && second != null ? second : best;
    }

    /// <summary>Where to aim so a bullet meets the enemy (one refinement of the lead).</summary>
    Vector2 Lead(Vector2 from, EnemyMover e)
    {
        float s = Mathf.Max(1f, decayWaves ? decayWaveSpeed : turretBulletSpeed);
        Vector2 p = e.Position, v = e.Velocity;
        float t = (p - from).magnitude / s;
        t = (p + v * t - from).magnitude / s;
        return p + v * t;
    }

    void Fire(Turret t)
    {
        t.cooldown = 1f / Mathf.Max(0.05f, turretFireRate * fireRateMult);
        t.recoil = t.flash = 1f;
        float a = t.aim * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 muzzle = (Vector2)t.mount.position + dir * 0.3f;
        float speed = Mathf.Max(1f, turretBulletSpeed);
        if (decayWaves) DecayWave.Spawn(muzzle, dir, decayWaveSpeed, TurretRangeNow + 0.6f, turretColor);
        else TurretBullet.Spawn(muzzle, dir * speed, (TurretRangeNow + 0.6f) / speed, turretColor);
        for (int i = 0; i < 3; i++)
            ParticleBursts.Emit(muzzle, dir * Random.Range(2f, 4f) + Random.insideUnitCircle * 1.2f + pivotVel * 0.5f,
                turretColor, 0.1f, 0.15f, 6f);
        Sfx.Play("shoot", 0.32f);
    }
}
