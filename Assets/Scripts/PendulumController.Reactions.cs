using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): hits and the atom's reactions (repel, booster, second wind, holds).</summary>
public partial class PendulumController
{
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
}
