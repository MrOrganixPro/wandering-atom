using UnityEngine;

/// <summary>
/// GameManager (partial): leaving a sector. Collecting every photon no longer ends it: it
/// charges the atom, and the player breaks into the next sector when they choose, by tapping
/// the atom (PendulumController.Breach). That's always allowed, but the atom lifts out of the
/// plane first, frozen and open to hits; without every photon it sputters and falls back, and
/// the backlash costs a stability point. Staying in a charged sector (for leftover quanta,
/// electrons...) means more enemies: they keep coming.
///
/// Breaking through: the atom lunges into the sector's wall, deep behind the plane, and the wall
/// cracks like glass (SectorGlass; slow motion), holds still a moment and fades; the sector
/// is passed while it's still fading.
/// </summary>
public partial class GameManager
{
    /// <summary>Every photon of the sector is in: the atom has the energy to break through.</summary>
    public bool SectorCharged => starsCollected >= starsNeeded;

    static readonly Color BreachGold = new Color(1f, 0.86f, 0.42f);
    static readonly Color BreachDanger = new Color(1f, 0.35f, 0.4f);

    /// <summary>A tap on the atom: it starts to lift out of the plane, if it can right now.</summary>
    public void TryBreach()
    {
        if (state != State.Playing || teaching || abilityAiming || pendulum == null) return;
        if (!pendulum.IsAlive || pendulum.SecondWinding || pendulum.BreachBusy) return;
        pendulum.BeginBreach();
        Sfx.Play("breachRise", 0.9f);
        AddShake(0.08f);
    }

    /// <summary>The atom reached the top of its lift: through (every photon in) or not.</summary>
    public bool BreachPeak()
    {
        if (state != State.Playing) return false;
        if (SectorCharged)
        {
            Sfx.Play("breachLaunch");
            AddShake(0.4f);
            return true;
        }
        // (No sound here: the failed attempt is heard when it bounces, PendulumController.Breach.)
        AddShake(0.15f);
        return false;
    }

    // The glass, in real seconds from the impact: cracks race out (slow motion), a still hold,
    // the cracks fade (time comes back), and the sector is passed while they're still fading.
    const float CrackTime = 0.12f, HoldEnd = 0.4f, ShatterEnd = 0.62f;
    float breachSeqT = -1f;   // seconds since the glass broke (-1: it hasn't)
    bool breachFading;

    /// <summary>The atom hit the sector's wall: it cracks.</summary>
    public void OnBreachThrough()
    {
        if (state != State.Playing) return;
        breachSeqT = 0f;
        breachFading = false;
        Sfx.Play("breachGlass");
        AddShake(0.6f);
        SectorGlass.Spawn(pendulum.BreachPoint);
    }

    /// <summary>The glass sequence (from the Playing update, real time).</summary>
    void UpdateBreachSequence(float udt)
    {
        if (breachSeqT < 0f) return;
        breachSeqT += udt;
        if (!breachFading && breachSeqT >= HoldEnd)
        {
            breachFading = true;
            SectorGlass.FadeNow();
            spawner.ClearAll(true);   // the sector falls away as the glass fades
            AddShake(0.3f);
        }
        if (breachSeqT >= ShatterEnd)
        {
            breachSeqT = -1f;
            CompleteLevel();
        }
    }

    /// <summary>The time scale while the glass breaks (-1: not breaking): slow, then still, then back.</summary>
    float BreachTimeScale =>
        breachSeqT < 0f ? -1f
        : breachSeqT < CrackTime ? 0.2f
        : breachSeqT < HoldEnd ? 0f
        : Mathf.Lerp(0.2f, 1f, Mathf.Clamp01((breachSeqT - HoldEnd) / 0.35f));

    /// <summary>
    /// The next sector starts, and the view flies forward into it from where the breach left it.
    /// The play plane is behind the view by then, so the view is moved back by whole repeats of
    /// the background lattice (it's endless in depth, repeating every two of its depth spans):
    /// it looks exactly the same, but the new sector is now ahead of it.
    /// </summary>
    void EnterNextSector()
    {
        float from = pendulum.ViewTravel;
        StartLevel(level + 1, false);
        float repeat = 2f * Mathf.Max(1, latticeLayers) * Mathf.Max(1f, latticeSpacing);
        float minBack = camDistance * Mathf.Max(1f, pendulum.arriveFlyIn);
        float start = from - repeat * Mathf.Ceil((from + minBack) / repeat);
        RebaseTravel(start - from);
        pendulum.BeginArrival(start);
    }

    /// <summary>Drops a glass sequence in progress (a new sector, the title).</summary>
    void ResetBreachSequence()
    {
        breachSeqT = -1f;
        breachFading = false;
        SectorGlass.Clear();
    }

    /// <summary>The atom fell back without the energy: the backlash, and what's missing.</summary>
    public void OnBreachFailed()
    {
        if (state != State.Playing) return;
        int missing = Mathf.Max(0, starsNeeded - starsCollected);
        GameUI.Announce(Loc.T("NOT ENOUGH ENERGY", "ENERJİ YETERSİZ"), BreachDanger, 1.4f, "");
        GameUI.FloatText(pendulum.PivotPosition + Vector2.up * 1.1f,
            missing == 1 ? Loc.T("1 PHOTON LEFT", "1 FOTON KALDI") : Loc.T(missing + " PHOTONS LEFT", missing + " FOTON KALDI"),
            Pickup.Gold, 26f);
        GameUI.NudgePhotonGoal();
        pendulum.BreachBacklash();
    }

    /// <summary>The last photon is in: the atom is charged (it glows ready; the sector goes on).</summary>
    void OnSectorCharged()
    {
        GameUI.Announce(Loc.T("SECTOR CHARGED", "ENERJİ TAM"), BreachGold, 1.6f, "sectorCharged");
        ParticleBursts.Burst(pendulum.PivotPosition, BreachGold, 26, 6f, 0.3f, 0.8f);
        AddShake(0.25f);
    }
}
