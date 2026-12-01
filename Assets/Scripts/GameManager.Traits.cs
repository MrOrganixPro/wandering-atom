using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Characters added after the first three (traits and characters are the same thing).
/// Halogen and Alkali Metal are Characters (from the character card, one per run) whose powers
/// only hold while the atom's electron count is a real member of that element group:
///  - Halogen (F, Cl, Br, I, At, Ts): every electron on the map drifts toward it, its electron
///    pickup range doubles, and a free radical that touches it is destroyed and its electron taken.
///    Upgrades: Stronger Pull, Wider Grasp, Radical Snatch.
///  - Alkali metal (Li, Na, K, Rb, Cs, Fr): its outermost electron glows differently and can be
///    thrown with the ability button (see GameManager.Abilities and AlkaliShot).
///    Upgrades: Bigger Blast, Longer Throw, Wider Path, Quick Recovery.
/// And the Conductive character: conductivity builds up over time (to 5). An electron it would
/// lose becomes a zap instead (1 conductivity), hopping between enemies for 1 damage each. One tick
/// past full makes it overcharged: the next enemy that comes close is zapped for free.
/// </summary>
public partial class GameManager
{
    public enum ElementTrait { None, Halogen, Alkali }

    [Header("Halogen and Alkali Metal (characters)")]
    [Tooltip("Halogen: every map electron creeps toward the atom at this speed...")]
    public float halogenDriftSpeed = 0.5f;
    [Tooltip("...plus this / (1 + distance), so it speeds up close by.")]
    public float halogenDriftNear = 6f;
    [Tooltip("Halogen: electron pickup range is doubled, but at least this much extra reach.")]
    public float halogenMinPickupBonus = 1.2f;
    [Tooltip("Halogen Stronger Pull: drift speed multiplier added per upgrade.")]
    public float halogenPullPerUpgrade = 0.5f;
    [Tooltip("Halogen Wider Grasp: extra electron reach per upgrade (world units).")]
    public float halogenGraspPerUpgrade = 0.6f;
    [Tooltip("Halogen Radical Snatch: radicals this much further away get stolen, per upgrade.")]
    public float halogenSnatchPerUpgrade = 0.4f;
    public int maxHalogenUpgrades = 3;
    [Tooltip("Alkali: how far the thrown electron can be aimed, measured from that electron (world units).")]
    public float alkaliThrowRange = 4f;
    public float alkaliThrowSpeed = 26f;
    [Tooltip("Alkali: enemies this close to the electron's path are destroyed.")]
    public float alkaliPathRadius = 0.7f;
    public float alkaliBlastRadius = 2.2f;
    [Tooltip("Alkali: seconds between throws (before Quick Recovery).")]
    public float alkaliCooldown = 3f;
    [Tooltip("Alkali Quick Recovery: seconds taken off the cooldown per upgrade (3 of them bring 3 s down to 1.5 s).")]
    public float alkaliCooldownPerUpgrade = 0.5f;
    [Tooltip("Alkali: how hard its blast pushes dust and black holes (1 = a full push; the path pushes 60% of it).")]
    public float alkaliHazardPush = 1f;
    [Tooltip("Alkali Bigger Blast: blast radius added per upgrade.")]
    public float alkaliBlastPerUpgrade = 0.6f;
    [Tooltip("Alkali Longer Throw: throw range added per upgrade (3 of them bring 4 up to 7). The card shows no number.")]
    public float alkaliRangePerUpgrade = 1f;
    [Tooltip("Alkali: a throw exploding right next to the atom launches it away, strongest point-blank and nothing at "
           + "the blast's edge (a share of top speed, like the Emergency Booster's kick). Deliberately not explained "
           + "anywhere in the game: a trick for players to find.")]
    public float alkaliSelfPush = 0.45f;
    public int maxAlkaliUpgrades = 3;

    [Header("Conductive (character)")]
    [Tooltip("Seconds per conductivity point.")]
    public float conductTick = 5f;
    [Tooltip("Fast Charge upgrade: seconds taken off the tick, each.")]
    public float conductTickPerUpgrade = 1f;
    [Tooltip("Zap: how far it can jump to the next enemy (world units).")]
    public float zapRange = 3f;
    public float zapRangePerUpgrade = 1f;
    [Tooltip("Zap: hops after the first target (1 = two enemies at most).")]
    public int zapHops = 1;
    public int maxConductUpgrades = 3;
    [Tooltip("Overcharged: an enemy this close to the core gets zapped.")]
    public float overchargeRadius = 2f;
    public const int MaxConductivity = 5;

    [Header("Character Lab upgrades")]
    [Tooltip("Lab Electroplating: chance an enemy destroyed by a zap drops an electron.")]
    [Range(0f, 1f)] public float platingChance = 0.5f;
    [Tooltip("Lab Violent Reaction: seconds the alkali blast keeps burning.")]
    public float alkaliFireTime = 1f;

    public static readonly Color HalogenColor = new Color(0.75f, 1f, 0.4f);
    public static readonly Color AlkaliColor = new Color(1f, 0.62f, 0.25f);
    public static readonly Color ConductiveColor = new Color(0.95f, 0.9f, 0.35f);
    public static readonly Color ExcitedColor = new Color(0.95f, 0.5f, 1f);

    [Header("Noble Atom (character)")]
    [Tooltip("Lab Lingering Nobility: seconds the unbreakable bonds last after the full shell is lost.")]
    public float nobleLingerTime = 5f;
    [Tooltip("Lab Proclamation of Nobility: radius of the wave (world units).")]
    public float proclaimRadius = 9f;
    [Tooltip("Proclamation: at most one wave every this many seconds.")]
    public float proclaimCooldown = 10f;
    [Tooltip("Proclamation: how hard its wave pushes dust and black holes (1 = a full push).")]
    public float proclaimHazardPush = 1f;

    static readonly int[] Halogens = { 9, 17, 35, 53, 85, 117 };
    static readonly int[] Alkalis = { 3, 11, 19, 37, 55, 87 };

    int upgHopRange, upgHopCount, upgChargeRate;
    int upgHalogenPull, upgHalogenGrasp, upgHalogenSnatch;
    int upgAlkaliBlast, upgAlkaliRange, upgAlkaliReload;
    bool wasNobleForm;
    ElementTrait lastTrait;
    float nobleLinger, proclaimTimer;
    int conductivity;
    bool overcharged;
    float conductTimer, crackleTimer;

    // ------------------------------------------------------- halogen / alkali metal

    /// <summary>
    /// The element power active right now: only for the Halogen / Alkali Metal character, and only
    /// while the electron count is a member of that group (Lab Increased Reactivity: a halogen's
    /// also counts one electron short of one).
    /// </summary>
    public ElementTrait Trait
    {
        get
        {
            if (pendulum == null || !pendulum.IsAlive) return ElementTrait.None;
            ElementTrait want = character == Character.Halogen ? ElementTrait.Halogen
                              : character == Character.Alkali ? ElementTrait.Alkali : ElementTrait.None;
            if (want == ElementTrait.None) return ElementTrait.None;
            int n = pendulum.ElectronTotal;
            if (TraitOf(n) == want) return want;
            if (want == ElementTrait.Halogen && Lab.Has(LabPerk.HalogenReactivity) && TraitOf(n + 1) == ElementTrait.Halogen) return want;
            return ElementTrait.None;
        }
    }

    public static ElementTrait TraitOf(int electrons) =>
        System.Array.IndexOf(Halogens, electrons) >= 0 ? ElementTrait.Halogen
        : System.Array.IndexOf(Alkalis, electrons) >= 0 ? ElementTrait.Alkali : ElementTrait.None;

    public bool IsHalogen => state == State.Playing && Trait == ElementTrait.Halogen;
    public bool IsAlkali => Trait == ElementTrait.Alkali;

    /// <summary>Halogen: drift speed of a map electron this far away.</summary>
    public float HalogenDrift(float distance) =>
        (halogenDriftSpeed + halogenDriftNear / (1f + distance)) * (1f + upgHalogenPull * halogenPullPerUpgrade);

    /// <summary>Halogen: reach added on top of the normal pickup reach, for electrons only.</summary>
    public float HalogenPickupExtra
    {
        get
        {
            float b = pendulum != null ? pendulum.PickupBonus : 0f;
            return Mathf.Max(b * 2f, halogenMinPickupBonus) - b + upgHalogenGrasp * halogenGraspPerUpgrade;
        }
    }

    /// <summary>Halogen: a free radical touching the atom is destroyed and its electron taken.</summary>
    public bool TryHalogenSteal(EnemyMover e)
    {
        if (!IsHalogen || e == null || e.IsDead || e.Type != EnemyType.Shard) return false;
        if (!pendulum.Contacts(e.Position, e.radius + upgHalogenSnatch * halogenSnatchPerUpgrade)) return false;
        Vector2 p = e.Position;
        e.Vaporize(HalogenColor);
        pendulum.AddBall();
        ParticleBursts.Burst(p, HalogenColor, 18, 6f, 0.25f, 0.5f);
        AbilityAim.Streak(p, pendulum.PivotPosition, 0.18f, HalogenColor, 0.3f);
        Sfx.Play("orb");
        Sfx.Play("tick", 0.5f);
        return true;
    }


    public float AlkaliThrowRange => alkaliThrowRange + upgAlkaliRange * alkaliRangePerUpgrade;
    public float AlkaliBlastRadius => alkaliBlastRadius + upgAlkaliBlast * alkaliBlastPerUpgrade;
    public float AlkaliPathRadius => alkaliPathRadius;
    public float AlkaliCooldownTime => Mathf.Max(0.2f, alkaliCooldown - upgAlkaliReload * alkaliCooldownPerUpgrade);

    // ------------------------------------------------------------- noble atom

    /// <summary>Noble Atom with a full outer shell (its electron count is a noble gas).</summary>
    public bool IsNobleForm => character == Character.Sluggish && pendulum != null && pendulum.IsAlive
                               && Elements.IsNoble(pendulum.ElectronTotal);
    /// <summary>The bonds can't be broken right now (full shell, or still lingering after it).</summary>
    public bool NobleUnbreakable => pendulum != null && pendulum.NobleBond > 0f;
    /// <summary>Lingering Nobility: how much of the lingering time is left (0..1).</summary>
    public float NobleLinger01 => nobleLingerTime > 0f ? Mathf.Clamp01(nobleLinger / nobleLingerTime) : 0f;

    void UpdateNoble(float dt)
    {
        proclaimTimer -= dt;
        bool now = IsNobleForm;
        if (now)
        {
            nobleLinger = Lab.Has(LabPerk.NobleLinger) ? nobleLingerTime : 0f;
            if (!wasNobleForm)
            {
                // The shell just closed: a gold flash, and the Proclamation if researched.
                ParticleBursts.Burst(pendulum.PivotPosition, PendulumController.NobleGold, 24, 6f, 0.25f, 0.5f);
                Sfx.Play("star", 0.6f);
                Teach(LessonKind.Noble, NobleLessonKey);   // the first time ever: what a full shell does
                if (Lab.Has(LabPerk.NobleProclaim) && proclaimTimer <= 0f)
                {
                    proclaimTimer = proclaimCooldown;
                    NobleWave.Spawn(pendulum.PivotPosition, proclaimRadius, proclaimHazardPush);
                    AddShake(0.45f);
                }
            }
        }
        else
        {
            if (wasNobleForm && nobleLinger <= 0f) Sfx.Play("snap", 0.5f);   // the bonds are breakable again
            nobleLinger = Mathf.Max(0f, nobleLinger - dt);
        }
        wasNobleForm = now;

        // Full strength while the shell is full; lingering fades and flickers as it runs out.
        float bond = 0f;
        if (now) bond = 1f;
        else if (nobleLinger > 0f)
        {
            float left = nobleLinger / Mathf.Max(0.01f, nobleLingerTime);
            float flicker = nobleLinger < 1.5f ? 0.5f + 0.5f * Mathf.Sin(Time.time * 22f) : 1f;
            bond = Mathf.Max(0.05f, (0.35f + 0.45f * left) * flicker);
        }
        pendulum.NobleBond = bond;
    }

    // ------------------------------------------------------------- conductive

    public bool IsConductive => character == Character.Conductive;
    public int Conductivity => conductivity;
    public bool Overcharged => overcharged;
    float ConductTickTime => Mathf.Max(1f, conductTick - upgChargeRate * conductTickPerUpgrade);
    float ZapRange => zapRange + upgHopRange * zapRangePerUpgrade;
    int ZapHops => zapHops + upgHopCount;

    void ResetTraits()
    {
        upgHopRange = upgHopCount = upgChargeRate = 0;
        upgHalogenPull = upgHalogenGrasp = upgHalogenSnatch = 0;
        upgAlkaliBlast = upgAlkaliRange = upgAlkaliReload = 0;
        wasNobleForm = false;
        lastTrait = ElementTrait.None;
        nobleLinger = proclaimTimer = 0f;
        if (pendulum != null) pendulum.NobleBond = 0f;
        ResetConductivity();
        AlkaliShot.ReturnAll();
    }

    void ResetConductivity()
    {
        conductivity = 0;
        overcharged = false;
        conductTimer = 0f;
    }

    /// <summary>Lab Superconductor: the Conductive starts every level fully charged.</summary>
    void SuperconductOnLevelStart()
    {
        if (!IsConductive || !Lab.Has(LabPerk.ConductSuper)) return;
        conductivity = MaxConductivity;
        conductTimer = 0f;
    }

    /// <summary>Every frame of play.</summary>
    void UpdateTraits(float dt)
    {
        if (pendulum == null) return;
        ElementTrait trait = Trait;
        // Alkali: the throwable electron stands out (none while it's away).
        pendulum.AlkaliHighlight = trait == ElementTrait.Alkali && !AlkaliShot.Out ? AlkaliColor : (Color?)null;
        // Lab Electronegativity: while the halogen's power is on, every electron holds on once more.
        // (Read from the electron count, not the game state, so pausing can't renew a spent bond.)
        pendulum.HalogenBonds = trait == ElementTrait.Halogen && Lab.Has(LabPerk.HalogenElectronegativity);
        // The first time ever a halogen / alkali metal power comes on, the game explains it.
        if (trait != lastTrait)
        {
            if (trait == ElementTrait.Halogen) Teach(LessonKind.Halogen, HalogenLessonKey);
            else if (trait == ElementTrait.Alkali) Teach(LessonKind.Alkali, AlkaliLessonKey);
            lastTrait = trait;
        }
        UpdateNoble(dt);
        if (!IsConductive || !pendulum.IsAlive) return;

        if (!overcharged)
        {
            conductTimer += dt;
            if (conductTimer >= ConductTickTime)
            {
                conductTimer = 0f;
                if (conductivity < MaxConductivity)
                {
                    conductivity++;
                    Sfx.Play("conduct", 0.35f);
                }
                else
                {
                    overcharged = true;
                    Sfx.Play("overcharge", 0.7f);   // a real electric zap (Resources/Sfx/overcharge_zap)
                    ParticleBursts.Burst(pendulum.PivotPosition, ConductiveColor, 20, 6f, 0.2f, 0.4f);
                }
            }
        }
        if (!overcharged) return;

        // A crackle around the core while it holds the charge.
        crackleTimer -= dt;
        if (crackleTimer <= 0f)
        {
            crackleTimer = Random.Range(0.08f, 0.2f);
            Vector2 at = pendulum.PivotPosition + Random.insideUnitCircle.normalized * Random.Range(0.3f, 0.6f);
            ParticleBursts.Emit(at, Random.insideUnitCircle * 2f, ConductiveColor, 0.08f, 0.15f, 2f);
        }

        EnemyMover near = NearestEnemy(pendulum.PivotPosition, overchargeRadius, null);
        if (near == null) return;
        overcharged = false;
        conductTimer = 0f;
        Zap(pendulum.PivotPosition, near);
    }

    /// <summary>
    /// An electron is about to be lost at 'at', taken by 'attacker' (null: crushed by dust or a
    /// black hole). With conductivity to spend it becomes a zap instead: the attacker is hit first,
    /// otherwise the nearest enemy in range. True if it zapped (the electron is gone either way).
    /// </summary>
    public bool TryConductiveZap(Vector2 at, EnemyMover attacker)
    {
        if (!IsConductive || conductivity <= 0 || state != State.Playing) return false;
        if (attacker == null && NearestEnemy(at, ZapRange, null) == null) return false;
        conductivity--;
        Zap(at, attacker);
        return true;
    }

    /// <summary>A bolt from 'from' to 'first' (or the nearest enemy), then hopping on: 1 damage each.</summary>
    void Zap(Vector2 from, EnemyMover first)
    {
        var hit = new List<EnemyMover>();
        var points = new List<Vector2> { from };
        int targets = 1 + ZapHops;
        Vector2 p = from;
        EnemyMover next = first != null ? first : NearestEnemy(from, ZapRange, hit);
        while (next != null && hit.Count < targets)
        {
            hit.Add(next);
            Vector2 q = next.Position;
            points.Add(q);
            next.Shot(q - p);
            // Lab Electroplating: a zapped-out enemy sometimes leaves an electron behind.
            if (next.IsDead && Lab.Has(LabPerk.ConductPlating) && Random.value < platingChance) DropElectron(q);
            p = q;
            next = NearestEnemy(p, ZapRange, hit);
        }
        ZapBolt.Spawn(points, ConductiveColor);
        Sfx.Play("zap", 0.7f);
        AddShake(0.1f);
    }

    static EnemyMover NearestEnemy(Vector2 p, float range, List<EnemyMover> exclude)
    {
        EnemyMover best = null;
        float bestD = float.MaxValue;
        foreach (var e in EnemyMover.All)
        {
            if (e == null || e.IsDead || (exclude != null && exclude.Contains(e))) continue;
            float d = Vector2.Distance(e.Position, p) - e.radius;
            if (d > range || d >= bestD) continue;
            bestD = d;
            best = e;
        }
        return best;
    }
}
