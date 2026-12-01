using UnityEngine;

/// <summary>
/// PendulumController (partial): breaking into the next sector. A tap on the atom (see Input)
/// lifts it out of the plane toward the camera, frozen in place while its electrons keep
/// orbiting (enemies can still hit it). At the top GameManager.BreachPeak decides:
/// with every photon in, it dives away into the depth and the sector is passed; without, it
/// sputters, falls back to the plane and the backlash costs a stability point.
/// The next sector starts with it dropping back in from the camera's side (BeginArrival).
/// Only the picture leaves the plane: everything still plays where the atom is on it.
///
/// The view goes with it (ViewTravel, read by GameManager's camera): it creeps forward during the
/// pull, then rushes after the atom through the play plane and the lattice, stopping short of
/// the wall it breaks. A failed breach stalls and rewinds; a new sector flies the view in.
/// </summary>
public partial class PendulumController
{
    [Header("Sector Breach")]
    [Tooltip("Seconds the atom takes to pull toward the camera (the last part a hang, like a drawn bow) before it breaks through (or doesn't).")]
    public float breachRiseTime = 1f;
    [Tooltip("How far it pulls toward the camera, as a fraction of the camera's distance (0.5 = twice as big on screen).")]
    [Range(0.05f, 0.7f)] public float breachLift = 0.5f;
    [Tooltip("Seconds of the lunge away into the next sector.")]
    public float breachDiveTime = 0.32f;
    [Tooltip("How deep it lunges (the sector wall it breaks), in camera distances behind the plane.")]
    public float breachDiveDepth = 7f;
    [Tooltip("Without the energy it's still flung, but only this fraction of the way to the wall...")]
    [Range(0.1f, 0.9f)] public float breachFailReach = 0.35f;
    [Tooltip("...over this many seconds, slowing as its energy runs out...")]
    public float breachFailFlingTime = 0.16f;
    [Tooltip("...hits its furthest point at speed and stays there only this long (the bounce)...")]
    public float breachApexTime = 0.05f;
    [Tooltip("...and bounces straight back to the plane in this many seconds.")]
    public float breachFallTime = 0.2f;
    [Tooltip("Seconds the atom takes to drop into a new sector.")]
    public float arriveTime = 0.6f;
    [Tooltip("How far the view creeps forward during the pull (camera distances).")]
    public float breachCreep = 0.16f;
    [Tooltip("How far short of the broken wall the view stops (camera distances; 1 = as far as the plane normally is).")]
    public float breachWallGap = 1.3f;
    [Tooltip("The least distance the view flies into a new sector from (camera distances): it carries on from where the breach left it.")]
    public float arriveFlyIn = 1.6f;
    [Tooltip("Seconds the view takes to fly into a new sector (the atom drops in over the last arriveTime of it).")]
    public float arriveFlyTime = 1.2f;
    public Color breachColor = new Color(1f, 0.86f, 0.42f);

    enum BreachPhase { None, Rising, Diving, Fizzling, Falling, Settling, Gone, Arriving }

    BreachPhase breachPhase;
    float breachT;          // seconds into the phase
    float breachZ;          // how far the picture is off the plane (world z: - = toward the camera)
    float settleFrom, settleHop, settleTime;
    float viewTravel, travelFrom;
    float arriveFrom;               // where the view starts flying into a new sector   // how far the view has gone forward (world z; - = back), and where a move started
    bool depthApplied;      // the picture was off the plane last frame (so it gets put back once)
    float rippleT;
    SpriteRenderer breachRipple;

    /// <summary>The atom is lifting, diving or sputtering: it can't be steered and no ability starts.</summary>
    public bool Breaching => breachPhase == BreachPhase.Rising || breachPhase == BreachPhase.Diving
                          || breachPhase == BreachPhase.Fizzling || breachPhase == BreachPhase.Falling;
    /// <summary>
    /// The atom isn't in the game right now (the title screen; gone into the next sector until the
    /// upgrades): nothing moves it, not even a gravity well.
    /// </summary>
    public bool Absent
    {
        get
        {
            if (breachPhase == BreachPhase.Gone || upgradeHidden) return true;
            var gm = GameManager.Instance;
            return gm != null && (gm.CurrentState == GameManager.State.Title || gm.CurrentState == GameManager.State.Story);
        }
    }
    /// <summary>Anything of a breach going on (lifting, falling back, gone, arriving): a new one can't start.</summary>
    public bool BreachBusy => breachPhase != BreachPhase.None;
    /// <summary>Gone into the next sector, or dropping into a new one: nothing can touch it.</summary>
    bool OffThePlane => breachPhase == BreachPhase.Diving || breachPhase == BreachPhase.Gone || breachPhase == BreachPhase.Arriving
                     || breachPhase == BreachPhase.Fizzling || breachPhase == BreachPhase.Falling;
    /// <summary>Where the atom's picture is right now, off the plane included (the point the glass breaks at).</summary>
    public Vector3 BreachPoint => new Vector3(PivotPosition.x, PivotPosition.y, breachZ);
    /// <summary>How far the atom's picture is off the plane (world z, - = toward the camera).</summary>
    public float BreachDepth => breachZ;
    /// <summary>How charged up the lifting atom looks (0..1): it burns brighter as it rises.</summary>
    public float BreachCharge => breachPhase == BreachPhase.Rising ? Mathf.Clamp01(breachT / Mathf.Max(0.05f, breachRiseTime))
                               : breachPhase == BreachPhase.Diving ? 1f : 0f;
    /// <summary>How far forward the view has travelled with the breach (world z; - = behind where it rests).</summary>
    public float ViewTravel => viewTravel;
    /// <summary>Set by GameManager: every photon of the sector is in (the atom glows ready to go).</summary>
    public bool SectorCharged { get; set; }

    float CameraDistance
    {
        get
        {
            // Where the camera rests (it moves with the breach, so not where it is now).
            float d = GameManager.Instance != null ? GameManager.Instance.CameraRestDistance : 0f;
            return d > 1f ? d : 16f;
        }
    }

    /// <summary>A tap on the atom: it starts to lift (GameManager.TryBreach checks when it may).</summary>
    public void BeginBreach()
    {
        if (!alive || ShakingApart || breachPhase != BreachPhase.None) return;
        breachPhase = BreachPhase.Rising;
        breachT = 0f;
        TouchStick.Release();
    }

    /// <summary>Drops a breach where it is (a menu, a new run, the atom coming apart): back on the plane.</summary>
    public void CancelBreach(bool instant)
    {
        if (instant || breachPhase == BreachPhase.Gone)
        {
            breachPhase = BreachPhase.None;
            breachZ = 0f;
            viewTravel = 0f;
            return;
        }
        if (breachPhase == BreachPhase.None) return;
        Settle(0f, 0.15f);
    }

    /// <summary>Where the atom is shown: on the plane, or (gone through) where it broke the wall.</summary>
    public Vector3 ShownPoint => breachPhase == BreachPhase.Gone ? BreachPoint : (Vector3)PivotPosition;

    /// <summary>
    /// A new sector: the view flies forward into it from 'fromTravel' (behind the plane: GameManager
    /// picks a place that looks just like where the breach left it), and the atom drops in from the
    /// camera's side as it gets there.
    /// </summary>
    public void BeginArrival(float fromTravel)
    {
        breachPhase = BreachPhase.Arriving;
        breachT = 0f;
        breachZ = -CameraDistance * breachLift * 1.8f;
        viewTravel = arriveFrom = Mathf.Min(fromTravel, -CameraDistance * 0.2f);
        presence = 0f;
        if (!pod.gameObject.activeSelf && !upgradeHidden) pod.gameObject.SetActive(true);
    }

    /// <summary>
    /// The failed breach's backlash, landing back on the plane: a real hit (stability, the
    /// flawless neutrino, hit reactions), even through the blink after another hit.
    /// </summary>
    public void BreachBacklash()
    {
        if (!alive) return;
        invulTimer = invulnerableTime;
        hitFlash = 1f;
        ParticleBursts.Burst(PivotPosition, new Color(1f, 0.4f, 0.32f), 20, 7f, 0.3f, 0.6f);
        ParticleBursts.Burst(PivotPosition, breachColor, 12, 4f, 0.25f, 0.5f);
        if (GameManager.Instance != null) GameManager.Instance.OnPlayerHit();
        OnHitReaction();
    }

    void Settle(float hop, float time)
    {
        breachPhase = BreachPhase.Settling;
        breachT = 0f;
        settleFrom = breachZ;
        travelFrom = viewTravel;
        settleHop = hop;
        settleTime = Mathf.Max(0.05f, time);
    }

    /// <summary>Holds the atom still while it breaks out (called before the physics step).</summary>
    void BreachHold(float dt)
    {
        if (Breaching) pivotVel *= Mathf.Exp(-12f * dt);
    }

    /// <summary>Advances the breach and draws its effects (after the rest of the atom's visuals).</summary>
    void UpdateBreach(float dt)
    {
        if (alive && ShakingApart && breachPhase != BreachPhase.None && breachPhase != BreachPhase.Settling)
            Settle(0f, 0.15f);   // coming apart: back to the plane, no more breach

        float lift = CameraDistance * breachLift;
        breachT += dt;
        switch (breachPhase)
        {
            case BreachPhase.Rising:
            {
                // A heavy pull toward the camera (most of the way), then a hang at the top drawing
                // the last bit back like a bow, trembling harder and harder.
                float k = Mathf.Clamp01(breachT / Mathf.Max(0.05f, breachRiseTime));
                const float Pull = 0.65f;
                float z;
                if (k < Pull)
                {
                    float u = 1f - k / Pull;
                    z = 0.88f * (1f - u * u * u);
                }
                else
                {
                    float h = (k - Pull) / (1f - Pull);
                    z = 0.88f + 0.12f * h * h * (3f - 2f * h);
                }
                float tremble = Mathf.Sin(Time.time * 70f) * 0.01f * lift * k * k * k;
                breachZ = -lift * z + tremble;
                viewTravel = CameraDistance * breachCreep * k * k;   // the view builds up speed
                if (k >= 1f)
                {
                    bool through = GameManager.Instance != null && GameManager.Instance.BreachPeak();
                    breachPhase = through ? BreachPhase.Diving : BreachPhase.Fizzling;
                    breachT = 0f;
                    travelFrom = viewTravel;
                    if (through)
                    {
                        ShockRing.Spawn(PivotPosition, ReachRadius + 1.2f, breachColor);
                        ParticleBursts.Burst(PivotPosition, breachColor, 30, 10f, 0.3f, 0.7f);
                    }
                }
                break;
            }
            case BreachPhase.Diving:
            {
                // Released: it lunges away into the depth, faster and faster, and hits the sector's
                // wall far behind the plane (GameManager.OnBreachThrough: the glass breaks).
                float k = Mathf.Clamp01(breachT / Mathf.Max(0.05f, breachDiveTime));
                float e = k * k;   // flung: fast from the start
                breachZ = Mathf.Lerp(-lift, CameraDistance * breachDiveDepth, e);
                // The view rushes after it, through the plane, arriving with it short of the wall.
                viewTravel = Mathf.Lerp(travelFrom, CameraDistance * (breachDiveDepth + 1f - breachWallGap), e);
                if (k >= 1f)
                {
                    breachPhase = BreachPhase.Gone;
                    breachT = 0f;
                    presence = 0f;
                    pod.gameObject.SetActive(false);
                    if (GameManager.Instance != null) GameManager.Instance.OnBreachThrough();
                }
                break;
            }
            case BreachPhase.Fizzling:
            {
                // Not enough energy: it's flung all the same (the view following), but only a
                // fraction of the way: it hits its furthest point still going fast, squashes there
                // for a blink (the bounce: its sound, sparks) and comes straight back.
                float fling = Mathf.Max(0.03f, breachFailFlingTime);
                float reachZ = CameraDistance * breachDiveDepth * breachFailReach;
                float reachTravel = reachZ + CameraDistance * (1f - breachWallGap);
                if (breachT < fling)
                {
                    float k = breachT / fling;
                    float u = 1f - k;
                    float e = Mathf.Lerp(k, 1f - u * u, 0.4f);   // slowing a little, still fast at the end
                    breachZ = Mathf.Lerp(-lift, reachZ, e);
                    viewTravel = Mathf.Lerp(travelFrom, reachTravel, e);
                    break;
                }
                if (breachT - dt < fling)
                {
                    Sfx.Play("breachBounce");   // the "wrong" sound: on the very frame it gets there
                    if (GameManager.Instance != null) GameManager.Instance.AddShake(0.25f);
                    for (int i = 0; i < 14; i++)
                    {
                        Vector2 dir = Random.insideUnitCircle.normalized;
                        ParticleBursts.Emit(PivotPosition + dir * coreRadius, dir * Random.Range(3f, 7f),
                            Color.Lerp(breachColor, new Color(1f, 0.4f, 0.3f), Random.value), Random.Range(0.05f, 0.1f), 0.3f, 2f);
                    }
                }
                // The blink at the furthest point: pressed a touch further, then released.
                float a = Mathf.Clamp01((breachT - fling) / Mathf.Max(0.01f, breachApexTime));
                float squash = Mathf.Sin(a * Mathf.PI) * 0.04f * reachZ;
                breachZ = reachZ + squash;
                viewTravel = reachTravel + squash * 0.5f;
                if (a >= 1f)
                {
                    breachPhase = BreachPhase.Falling;
                    breachT = 0f;
                    settleFrom = reachZ;
                    travelFrom = reachTravel;
                }
                break;
            }
            case BreachPhase.Falling:
            {
                // Back it comes, leaving at speed (a bounce), the view with it: the backlash lands with it.
                float k = Mathf.Clamp01(breachT / Mathf.Max(0.05f, breachFallTime));
                float e = Mathf.Lerp(k, k * k, 0.35f);
                breachZ = settleFrom * (1f - e);
                viewTravel = travelFrom * (1f - e);
                if (k >= 1f)
                {
                    breachZ = 0f;
                    viewTravel = 0f;
                    if (GameManager.Instance != null) GameManager.Instance.OnBreachFailed();
                    Settle(lift * 0.1f, 0.15f);   // a small hop
                    if (GameManager.Instance != null) GameManager.Instance.AddShake(0.35f);
                }
                break;
            }
            case BreachPhase.Settling:
            {
                float k = Mathf.Clamp01(breachT / settleTime);
                breachZ = settleFrom * (1f - k) * (1f - k) - settleHop * Mathf.Sin(k * Mathf.PI);
                viewTravel = travelFrom * (1f - k) * (1f - k);
                if (k >= 1f) { breachPhase = BreachPhase.None; breachZ = 0f; viewTravel = 0f; }
                break;
            }
            case BreachPhase.Gone:
                breachZ = CameraDistance * breachDiveDepth;
                break;
            case BreachPhase.Arriving:
            {
                // The view flies forward into the sector: off from rest (it carries on from the
                // breach's last frame), speeding through the lattice, slowing as it settles...
                float total = Mathf.Max(arriveFlyTime, arriveTime);
                float kv = Mathf.Clamp01(breachT / Mathf.Max(0.05f, total));
                float smooth = kv * kv * kv * (kv * (kv * 6f - 15f) + 10f);
                viewTravel = arriveFrom * (1f - smooth);
                // ...and over its last moments the atom comes down from the camera's side,
                // overshooting a touch into the plane, then settled.
                float dropStart = total - arriveTime;
                float k = Mathf.Clamp01((breachT - dropStart) / Mathf.Max(0.05f, arriveTime));
                const float back = 1.6f;
                float u = k - 1f;
                float e = 1f + (back + 1f) * u * u * u + back * u * u;   // ease out, a little past
                breachZ = -CameraDistance * breachLift * 1.8f * (1f - e);
                if (kv >= 1f)
                {
                    breachPhase = BreachPhase.None;
                    breachZ = 0f;
                    viewTravel = 0f;
                }
                else if (k > 0.5f && breachT - dt < dropStart + arriveTime * 0.5f)
                {
                    ShockRing.Spawn(PivotPosition, ReachRadius + 0.6f, new Color(0.7f, 0.9f, 1f));
                    Sfx.Play("arrive", 0.8f);
                    if (GameManager.Instance != null) GameManager.Instance.AddShake(0.15f);
                }
                break;
            }
        }

        UpdateBreachRing(dt);
    }

    /// <summary>
    /// The ring round the core that says it can be tapped: faint while photons are still out;
    /// gold and pulsing, sending out ripples, once the sector is charged; drawing in on the core
    /// while it lifts.
    /// </summary>
    void UpdateBreachRing(float dt)
    {
        if (breachRipple == null)
            breachRipple = NewSprite("BreachRipple", pod, ProcSprites.Ring, Color.clear, 7, 1f);

        float baseScale = grabRadius / ProcSprites.RingRadius;
        bool show = alive && !ShakingApart && !OffThePlane && GameManager.Instance != null
                    && GameManager.Instance.CurrentState == GameManager.State.Playing;
        if (!show)
        {
            grabHint.color = Color.clear;
            breachRipple.color = Color.clear;
            return;
        }
        float t = Time.time;
        if (breachPhase == BreachPhase.Rising)
        {
            // Energy gathering into the core.
            float k = Mathf.Clamp01(breachT / Mathf.Max(0.05f, breachRiseTime));
            grabHint.transform.localScale = Vector3.one * baseScale * Mathf.Lerp(1.6f, 0.35f, k);
            grabHint.color = new Color(breachColor.r, breachColor.g, breachColor.b, 0.25f + 0.6f * k);
            breachRipple.color = Color.clear;
            podGlow.color = Color.Lerp(podGlow.color, new Color(breachColor.r, breachColor.g, breachColor.b, 0.9f), k);
            return;
        }
        if (breachPhase == BreachPhase.Fizzling)
        {
            bool flick = Mathf.Repeat(t * 23f, 1f) > 0.5f;
            grabHint.transform.localScale = Vector3.one * baseScale * 0.4f;
            grabHint.color = flick ? new Color(1f, 0.45f, 0.35f, 0.6f) : Color.clear;
            breachRipple.color = Color.clear;
            podGlow.color = flick ? new Color(1f, 0.5f, 0.35f, 0.7f) : new Color(1f, 0.85f, 0.5f, 0.15f);
            return;
        }
        if (SectorCharged)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5f);
            grabHint.transform.localScale = Vector3.one * baseScale * (1f + 0.06f * pulse);
            grabHint.color = new Color(breachColor.r, breachColor.g, breachColor.b, 0.35f + 0.3f * pulse);
            rippleT = Mathf.Repeat(rippleT + dt / 1.3f, 1f);
            float r = rippleT;
            breachRipple.transform.localScale = Vector3.one * baseScale * (1f + 0.9f * (1f - (1f - r) * (1f - r)));
            breachRipple.color = new Color(breachColor.r, breachColor.g, breachColor.b, 0.5f * (1f - r) * (1f - r));
            Color g = podGlow.color;
            podGlow.color = Color.Lerp(g, new Color(breachColor.r, breachColor.g, breachColor.b, g.a + 0.15f), 0.6f);
        }
        else
        {
            grabHint.transform.localScale = Vector3.one * baseScale;
            grabHint.color = new Color(1f, 0.85f, 0.5f, 0.06f + 0.04f * Mathf.Sin(t * 4f));
            breachRipple.color = Color.clear;
            rippleT = 0f;
        }
    }

    /// <summary>
    /// Puts the atom's picture at its breach depth (after the camera has moved, before the 3D
    /// bodies follow their sprites). Its place on the plane is untouched.
    /// </summary>
    void LateUpdate()
    {
        float z = breachZ;
        if (z == 0f && !depthApplied) return;
        depthApplied = z != 0f;
        Vector3 p = transform.position;
        transform.position = new Vector3(p.x, p.y, z);
        foreach (var b in balls)
        {
            Vector3 bp = b.bob.position;
            b.bob.position = new Vector3(bp.x, bp.y, z);
            foreach (var l in b.links)
            {
                Transform lt = l.transform;
                Vector3 lp = lt.position;
                lt.position = new Vector3(lp.x, lp.y, z);
            }
        }
        OffPlane(headingArrow.transform, z);
        OffPlane(headingGlow.transform, z);
    }

    static void OffPlane(Transform t, float z)
    {
        Vector3 p = t.position;
        t.position = new Vector3(p.x, p.y, z);
    }
}
