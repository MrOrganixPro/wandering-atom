using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): the Radiant atom's turrets.</summary>
public partial class PendulumController
{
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
    public void ApplyTurretUpgrades(float fireRateMultiplier, float rangeBonus, bool waves = false, bool criticalMass = false)
    {
        fireRateMult = Mathf.Max(0.05f, fireRateMultiplier);
        turretRangeBonus = Mathf.Max(0f, rangeBonus);
        decayWaves = waves;
        this.criticalMass = criticalMass;
    }

    bool criticalMass;   // Lab Critical Mass: every CriticalEvery-th shot of an emitter is a heavy, bursting bolt
    const int CriticalEvery = 5;
    [Tooltip("Critical Mass: radius (world units) of a heavy shot's burst.")]
    public float criticalBurstRadius = 1.8f;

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
                Vector2 d = target.Position - mount;   // straight at it, where it is now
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
            // Critical Mass: the glow builds up as the heavy shot comes round.
            float charge = criticalMass ? (t.shots % CriticalEvery) / (float)(CriticalEvery - 1) : 0f;
            t.glow.color = new Color(turretColor.r, turretColor.g, turretColor.b, 0.2f + 0.1f * Mathf.Sin(Time.time * 4f + n) + 0.3f * t.flash + 0.35f * charge * charge);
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

    void Fire(Turret t)
    {
        t.cooldown = 1f / Mathf.Max(0.05f, turretFireRate * fireRateMult);
        t.recoil = t.flash = 1f;
        float a = t.aim * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 muzzle = (Vector2)t.mount.position + dir * 0.3f;
        float speed = Mathf.Max(1f, turretBulletSpeed);
        t.shots++;
        bool heavy = criticalMass && t.shots % CriticalEvery == 0;   // Lab Critical Mass (a bolt, even with Decay Waves)
        if (heavy)
        {
            TurretBullet.Spawn(muzzle, dir * speed, (TurretRangeNow + 0.6f) / speed, turretColor, criticalBurstRadius);
            Sfx.Play("shoot", 0.5f);
        }
        else if (decayWaves) DecayWave.Spawn(muzzle, dir, decayWaveSpeed, TurretRangeNow + 0.6f, turretColor);
        else TurretBullet.Spawn(muzzle, dir * speed, (TurretRangeNow + 0.6f) / speed, turretColor);
        for (int i = 0; i < 3; i++)
            ParticleBursts.Emit(muzzle, dir * Random.Range(2f, 4f) + Random.insideUnitCircle * 1.2f + pivotVel * 0.5f,
                turretColor, 0.1f, 0.15f, 6f);
        Sfx.Play("shoot", 0.32f);
    }
}
