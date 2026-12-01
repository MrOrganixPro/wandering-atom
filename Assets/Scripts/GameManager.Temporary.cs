using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager (partial): temporary upgrades. Picked like the extras, they work for the next few
/// sectors only, then wear off:
///   Electron Shower    - twice the electrons on the map, next sector
///   Clean Vacuum       - no dust grains or gravity wells, next 2 sectors
///   Concentrated Light - half the photons needed (rounded up), next sector
///   Stable Field       - stability pickups 4x as likely, next 3 sectors
///   Neutrino Flux      - a neutrino pickup in every sector, next 5 sectors
/// While one is still working (or still to come) it isn't offered again, so they never stack.
/// The HUD shows the ones at work with their sectors left (GameUI.Temporary).
/// </summary>
public partial class GameManager
{
    /// <summary>How many sectors a temporary upgrade lasts (0: it isn't one).</summary>
    public static int TemporarySectors(UpgradeType u)
    {
        switch (u)
        {
            case UpgradeType.ElectronShower: return 1;
            case UpgradeType.CleanVacuum: return 2;
            case UpgradeType.ConcentratedLight: return 1;
            case UpgradeType.StableField: return 3;
            case UpgradeType.NeutrinoFlux: return 5;
            default: return 0;
        }
    }

    public static bool IsTemporary(UpgradeType u) => TemporarySectors(u) > 0;

    /// <summary>Every temporary upgrade, in card order.</summary>
    public static readonly UpgradeType[] Temporaries =
    {
        UpgradeType.ElectronShower, UpgradeType.CleanVacuum, UpgradeType.ConcentratedLight,
        UpgradeType.StableField, UpgradeType.NeutrinoFlux,
    };

    readonly Dictionary<UpgradeType, int> tempComing = new Dictionary<UpgradeType, int>();   // sectors still to come
    readonly List<UpgradeType> tempActive = new List<UpgradeType>();                         // working this sector

    /// <summary>Working in the sector being played.</summary>
    public bool TemporaryActive(UpgradeType u) => tempActive.Contains(u);

    /// <summary>The temporary upgrades working this sector (for the HUD).</summary>
    public IReadOnlyList<UpgradeType> ActiveTemporaries => tempActive;

    /// <summary>Sectors it still works for, this one included (0: not at work).</summary>
    public int TemporarySectorsLeft(UpgradeType u)
    {
        tempComing.TryGetValue(u, out int coming);
        return (TemporaryActive(u) ? 1 : 0) + coming;
    }

    /// <summary>Can be offered: not working any more, nor still to come.</summary>
    bool TemporaryOfferable(UpgradeType u) => !tempComing.TryGetValue(u, out int n) || n <= 0;

    /// <summary>Picked: it works for the next sectors.</summary>
    void TakeTemporary(UpgradeType u) => tempComing[u] = TemporarySectors(u);

    /// <summary>A sector starts: the temporary upgrades still to come go to work for it (none on a fresh run).</summary>
    void BeginTemporarySector(bool freshRun)
    {
        tempActive.Clear();
        if (freshRun) { tempComing.Clear(); return; }
        foreach (var u in Temporaries)
        {
            if (!tempComing.TryGetValue(u, out int n) || n <= 0) continue;
            tempActive.Add(u);
            tempComing[u] = n - 1;
        }
    }

    /// <summary>The temporary upgrades the offer may draw (with the extras).</summary>
    void AddTemporaryCandidates(List<UpgradeType> extras)
    {
        foreach (var u in Temporaries)
        {
            if (!TemporaryOfferable(u)) continue;
            if (u == UpgradeType.ElectronShower && (character == Character.Challenger || pendulum == null || pendulum.Capacity <= 0)) continue;
            extras.Add(u);
        }
    }
}
