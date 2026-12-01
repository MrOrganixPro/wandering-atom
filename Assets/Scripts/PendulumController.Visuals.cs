using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): drawing the pod, electrons, bonds and drive.</summary>
public partial class PendulumController
{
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
            0.24f + 0.08f * Mathf.Sin(Time.time * 3f) + 0.4f * hitFlash);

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

        // Faint ring showing the thruster's extra pickup reach (Pickup Range upgrade).
        if (pickupBonus > 0f && alive)
        {
            reachRing.transform.localScale = Vector3.one * (coreRadius + pickupBonus) / ProcSprites.RingRadius;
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
            float glowSize = 2.5f + 0.8f * speed01;
            if (b.mutated)
            {
                // Mutated: its glow is radioactive green, pulsing slowly (like the pickup it was).
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f + (b.GetHashCode() % 97) * 0.37f);
                g = GameManager.MutantGreen;
                g.a = 0.45f + 0.3f * pulse;
                glowSize = 2.9f + 0.6f * pulse;
            }
            b.glow.color = g;
            b.glow.transform.localScale = Vector3.one * size * glowSize;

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
            bool trailOn = presence > 0.98f && !OffThePlane;   // (not while flung off the plane: they'd smear across the view)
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
}
