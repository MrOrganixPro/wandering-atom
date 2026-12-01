using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): what the game asks of the atom: electrons gained, thrown, sacrificed, dashes.</summary>
public partial class PendulumController
{
    // ------------------------------------------------------------ gameplay api

    /// <summary>
    /// Adds a ball to the innermost shell with room. Returns false if every shell is full.
    /// 'mutated' (the Mutated Electron rare): its bonds are twice as strong as the others'.
    /// </summary>
    public bool AddBall(bool mutated = false)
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
            if (mutated) Mutate(ball);
            return true;
        }
        return false;
    }

    /// <summary>How much bigger a mutated electron looks (only a little: it still has to fit its orbital).</summary>
    const float MutantScale = 1.2f;

    float BodySize(Ball b) => BallWorldSize * (b.mutated ? MutantScale : 1f);

    /// <summary>Mutated Electron: twice the hits (its bonds twice as strong), bigger, glowing green (see UpdateVisuals).</summary>
    void Mutate(Ball b)
    {
        b.mutated = true;
        b.hp = 2 * Mathf.Max(1, ballMaxHits);
        b.body.transform.localScale = Vector3.one * BodySize(b);
        ParticleBursts.Burst(b.pos, GameManager.MutantGreen, 16, 4.5f, 0.25f, 0.55f);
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
}
