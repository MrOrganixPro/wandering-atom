using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>GameManager (partial): stars, electrons, quanta, stability and neutrinos on the map, and collecting them.</summary>
public partial class GameManager
{
    // ------------------------------------------------------------- pickups

    void TopUpStars()
    {
        while (stars.Count < maxActiveStars && starsSpawned < starsNeeded)
        {
            float minD = starMinDistance + (level - 1) * starDistancePerLevel * 0.5f;
            float maxD = Mathf.Min(starMaxDistanceCap, starMaxDistance + (level - 1) * starDistancePerLevel);
            stars.Add(SpawnPickup(PickupKind.Star, minD, Mathf.Max(maxD, minD + 1f)));
            starsSpawned++;
        }
    }

    Pickup SpawnPickup(PickupKind kind, float minD, float maxD)
    {
        Vector2 origin = pendulum.PivotPosition;
        Vector2 pos = origin;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            pos = origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(minD, maxD);
            // Never inside / right next to an asteroid or a gravity well (pickups are also
            // pushed clear of hazards that drift onto them later).
            if (!NearHazard(pos) && !TooClose(pos, stars) && !TooClose(pos, orbs) && !TooClose(pos, extras)) break;
        }

        return SpawnPickupAt(kind, pos);
    }

    Pickup SpawnPickupAt(PickupKind kind, Vector2 pos)
    {
        var go = new GameObject(kind.ToString());
        go.transform.position = pos;
        var p = go.AddComponent<Pickup>();
        p.Init(kind, OnPickupCollected);
        // The Mutated rares: now and then a quantum or an electron comes out mutated.
        if ((kind == PickupKind.Coin && upgMutatedQuanta > 0) || (kind == PickupKind.Orb && upgMutatedElectrons > 0))
            if (Random.value < MutationChance) p.MarkMutated(kind == PickupKind.Coin ? 1.5f : 1.2f);
        return p;
    }

    /// <summary>Mutated Quantum / Electron: the chance each quantum / electron comes out mutated.</summary>
    const float MutationChance = 0.1f;
    /// <summary>The mutated ones' radioactive green.</summary>
    public static readonly Color MutantGreen = new Color(0.55f, 1f, 0.35f);


    /// <summary>A collectible electron left where something was destroyed (Lab Electroplating).</summary>
    void DropElectron(Vector2 at)
    {
        if (state != State.Playing) return;
        orbs.Add(SpawnPickupAt(PickupKind.Orb, at));
        ParticleBursts.Burst(at, Pickup.OrbColor, 12, 4f, 0.2f, 0.4f);
    }

    static bool NearHazard(Vector2 pos)
    {
        foreach (var h in Hazard.All)
        {
            float min = h.PickupClearance + 1f;
            if (((Vector2)h.transform.position - pos).sqrMagnitude < min * min) return true;
        }
        return false;
    }

    bool TooClose(Vector2 pos, List<Pickup> list)
    {
        float min = Mathf.Min(starSpacing, 3f);
        foreach (var p in list)
            if (p != null && ((Vector2)p.transform.position - pos).sqrMagnitude < min * min) return true;
        return false;
    }
}
