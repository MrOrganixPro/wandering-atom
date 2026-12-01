using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the player has discovered (shown in the Index). Kept across runs and launches.
/// Upgrades count as seen once offered on a card (a Character box once it opens);
/// enemies and hazards once they appear; particles (photons, electrons...) once collected.
/// </summary>
public static class Codex
{
    const string Prefix = "Seen_";
    static readonly Dictionary<string, bool> cache = new Dictionary<string, bool>();

    // The ids ("upg_Heal", "enemy_Shard"...), built once per value instead of on every call.
    static readonly string[] UpgradeIds = Ids<GameManager.UpgradeType>("upg_");
    static readonly string[] EnemyIds = Ids<EnemyType>("enemy_");
    static readonly string[] HazardIds = Ids<HazardType>("hazard_");
    static readonly string[] ParticleIds = Ids<PickupKind>("particle_");

    static string[] Ids<T>(string prefix) where T : System.Enum
    {
        var values = (T[])System.Enum.GetValues(typeof(T));
        int max = 0;
        foreach (var v in values) max = Mathf.Max(max, System.Convert.ToInt32(v));
        var ids = new string[max + 1];
        foreach (var v in values) ids[System.Convert.ToInt32(v)] = prefix + v;
        return ids;
    }

    public static string Upgrade(GameManager.UpgradeType u) => UpgradeIds[(int)u];
    public static string Enemy(EnemyType t) => EnemyIds[(int)t];
    public static string Hazard(HazardType t) => HazardIds[(int)t];
    public static string Particle(PickupKind k) => ParticleIds[(int)k];

    /// <summary>Play mode starts without a domain reload: statics outlive a Play session (see ProcMeshes).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay() => cache.Clear();

    public static bool Seen(string id)
    {
        if (!cache.TryGetValue(id, out bool seen))
        {
            seen = PlayerPrefs.GetInt(Prefix + id, 0) == 1;
            cache[id] = seen;
        }
        return seen;
    }

    /// <summary>Dev: marks an entry as never seen again.</summary>
    public static void Forget(string id)
    {
        cache[id] = false;
        PlayerPrefs.DeleteKey(Prefix + id);
        PlayerPrefs.Save();
    }

    /// <summary>Dev: drops the in-memory cache (after the saved data was wiped from outside).</summary>
    public static void ClearCache() => cache.Clear();

    public static void See(string id)
    {
        if (Seen(id)) return;
        cache[id] = true;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
    }
}
