using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): the nucleus: its nucleons, meltdown and explosion.</summary>
public partial class PendulumController
{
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
        TouchStick.Release();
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
        TouchStick.Release();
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
        TouchStick.Release();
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
}
