using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): the thruster and electron physics, and solid contacts.</summary>
public partial class PendulumController
{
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
        if (gained > 0) foreach (var b in balls) b.hp += b.mutated ? 2 * gained : gained;   // existing balls get the armor too (mutated: twice)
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
            b.body.transform.localScale = Vector3.one * BodySize(b);
            b.trail.widthMultiplier = size * 0.55f;
        }
    }
}
