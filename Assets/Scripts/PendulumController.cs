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
public partial class PendulumController : MonoBehaviour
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

}
