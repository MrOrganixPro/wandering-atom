using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>GameManager (partial): dust and black holes: spawning them and their effect on the atom.</summary>
public partial class GameManager
{
    // -------------------------------------------------------------- hazards

    void UpdateHazards(float dt)
    {
        if (TemporaryActive(UpgradeType.CleanVacuum)) return;   // Clean Vacuum: no dust grains or gravity wells
        int asteroids = 0, wells = 0;
        foreach (var h in Hazard.All)
        {
            if (h.Type == HazardType.Asteroid) asteroids++;
            else wells++;
        }

        if (level >= asteroidUnlockLevel)
        {
            int allowed = Mathf.Min(maxAsteroids, 1 + (level - asteroidUnlockLevel) / 3);
            asteroidTimer -= dt;
            if (asteroidTimer <= 0f && asteroids < allowed)
            {
                SpawnHazard(HazardType.Asteroid);
                asteroidTimer = Random.Range(asteroidInterval.x, asteroidInterval.y);
            }
        }
        if (level >= wellUnlockLevel)
        {
            wellTimer -= dt;
            if (wellTimer <= 0f && wells < maxWells)
            {
                SpawnHazard(HazardType.GravityWell);
                wellTimer = Random.Range(wellInterval.x, wellInterval.y);
            }
        }
    }

    /// <summary>Hazards start off-screen (no warning) and drift toward the player's general area.</summary>
    void SpawnHazard(HazardType type)
    {
        float r = type == HazardType.Asteroid ? Random.Range(asteroidRadius.x, asteroidRadius.y) : wellCoreRadius;
        float extent = type == HazardType.Asteroid ? r : wellPullRadius * 0.6f;
        float a = Random.Range(0f, Mathf.PI * 2f);
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        Vector2 pos = viewCenter + dir * (HalfExtents.magnitude + extent + 1.5f);
        Vector2 target = pendulum.PivotPosition + Random.insideUnitCircle * 6f;
        Vector2 range = type == HazardType.Asteroid ? asteroidSpeed : wellSpeed;
        Vector2 vel = (target - pos).normalized * Random.Range(range.x, range.y);

        var go = new GameObject(type.ToString());
        go.transform.position = pos;
        var h = go.AddComponent<Hazard>();
        if (type == HazardType.Asteroid) h.InitAsteroid(r, vel);
        else
        {
            float strength = wellPullStrength + wellPullPerLevel * Mathf.Max(0, level - wellUnlockLevel);
            h.InitWell(wellCoreRadius, wellPullRadius, strength, vel, wellCorePullMultiplier);
        }
    }

    void ClearHazards()
    {
        var copy = new List<Hazard>(Hazard.All);
        foreach (var h in copy) if (h != null) Destroy(h.gameObject);
    }

    void UpdateHearts(float dt)
    {
        // At most one heart per level, only on the rare levels that roll one, and only after
        // being hurt for a long while (the timer only runs while below max health).
        extras.RemoveAll(e => e == null);
        if (!heartAvailable || lives >= MaxHealth) return;
        heartTimer -= dt;
        if (heartTimer > 0f) return;
        extras.Add(SpawnPickup(PickupKind.Heart, heartMinDistance, heartMaxDistance));
        heartAvailable = false;
    }

    /// <summary>A level may hold one neutrino pickup (rare; the Lab raises the odds). It appears after a while.</summary>
    void UpdateNeutrinoPickup(float dt)
    {
        if (ionNeutrinoTimer >= 0f)
        {
            ionNeutrinoTimer -= dt;
            if (ionNeutrinoTimer < 0f) extras.Add(SpawnPickup(PickupKind.Neutrino, heartMinDistance, heartMaxDistance));
        }
        if (!neutrinoPickupPending) return;
        neutrinoPickupTimer -= dt;
        if (neutrinoPickupTimer > 0f) return;
        neutrinoPickupPending = false;
        extras.Add(SpawnPickup(PickupKind.Neutrino, heartMinDistance, heartMaxDistance));
    }

    /// <summary>
    /// An orb taken with full orbitals: Health Recycler first (only while hurt), otherwise
    /// Coin Recycler. Enough recycled orbs restore a heart / give a coin.
    /// </summary>
    void RecycleOrb(Vector2 at)
    {
        if (HasHealthRecycler && lives < MaxHealth)
        {
            heartRecycleProgress++;
            if (heartRecycleProgress >= OrbsPerRecycledHeart)
            {
                heartRecycleProgress = 0;
                lives = Mathf.Min(MaxHealth, lives + 1);
                Sfx.Play("heal");
                ParticleBursts.Burst(pendulum.PivotPosition, Pickup.HeartColor, 24, 6f, 0.3f, 0.8f);
                GameUI.FloatText(at, Loc.T("+1 STABILITY", "+1 KARARLILIK"), Pickup.HeartColor, 26f);
            }
            else
            {
                Sfx.Play("recycle");
            }
        }
        else if (HasCoinRecycler)
        {
            coinRecycleProgress++;
            if (coinRecycleProgress >= OrbsPerRecycledCoin)
            {
                coinRecycleProgress = 0;
                levelCoins++;
                Sfx.Play("coin");
                ParticleBursts.Burst(at, Pickup.CoinColor, 24, 6f, 0.3f, 0.8f);
                GameUI.FloatText(at, Loc.T("+1 QUANTUM", "+1 KUANTUM"), Pickup.CoinColor, 26f);
            }
            else
            {
                Sfx.Play("recycle");
            }
        }
    }

    /// <summary>An orb touched with no room for it and nothing to recycle it into.</summary>
    public void WarnOrbitalsFull(Vector2 at)
    {
        Sfx.Play("full", 0.7f);
    }

    void OnPickupCollected(Pickup p)
    {
        stars.Remove(p);
        orbs.Remove(p);
        extras.Remove(p);
        if (state != State.Playing) return;
        Codex.See(Codex.Particle(p.Kind));   // the Index's Particles tab
        // The first ever photon / electron / quantum: what it is (not on the photon that charges the atom).
        if (p.Kind == PickupKind.Star && starsCollected + 1 < starsNeeded) Teach(LessonKind.Photon, PhotonLessonKey);
        else if (p.Kind == PickupKind.Orb && ElectronsTeachable && !pendulum.IsFull) Teach(LessonKind.Electron, ElectronLessonKey);
        else if (p.Kind == PickupKind.Coin) Teach(LessonKind.Quantum, QuantumLessonKey);

        switch (p.Kind)
        {
            case PickupKind.Orb:
                if (pendulum.IsFull) RecycleOrb(p.transform.position);
                else if (pendulum.AddBall(p.Mutated)) Sfx.Play(p.Mutated ? "mutate" : "orb");   // (Mutated Electron: bonds twice as strong)
                return;
            case PickupKind.Coin:
                // Mutated Quantum: worth two.
                for (int i = 0, n = p.Mutated ? 2 : 1; i < n; i++)
                {
                    levelCoins++;
                    GameUI.GoalCollected(PickupKind.Coin, p.transform.position);   // flies to the HUD
                }
                Sfx.Play(p.Mutated ? "mutate" : "coin");
                return;
            case PickupKind.Heart:
                lives = Mathf.Min(MaxHealth, lives + 1);
                Sfx.Play("heal");
                return;
            case PickupKind.Neutrino:
                neutrinos++;
                Sfx.Play("neutrino", 0.9f);
                GameUI.FloatText(p.transform.position, Loc.T("+1 NEUTRINO", "+1 NÖTRİNO"), Pickup.NeutrinoColor, 24f);
                return;
        }

        starsCollected++;
        GameUI.GoalCollected(PickupKind.Star, p.transform.position);   // flies to the HUD
        Sfx.Play("star");
        AddShake(0.15f);
        if (upgPhotoelectric > 0) Photoelectric(p.transform.position);
        // The last one charges the atom: the sector goes on until the player breaks out (GameManager.Sector).
        if (starsCollected == starsNeeded) OnSectorCharged();
        else TopUpStars();
    }
}
