using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>GameManager (partial): the first-run guide, the lessons, and filling energy levels.</summary>
public partial class GameManager
{
    // ------------------------------------------------------------- first-run guide

    /// <summary>The kinds the guide points at (photon, electron, quantum), in GameUI's order.</summary>
    public static readonly PickupKind[] GuideKinds = { PickupKind.Star, PickupKind.Orb, PickupKind.Coin };
    readonly Pickup[] guideTargets = new Pickup[3];

    // The Lonely Ion can't hold electrons: no electron lesson (or pointer) while playing it.
    bool ElectronsTeachable => character != Character.Challenger;

    static string GuideLessonKey(int i) => i == 0 ? PhotonLessonKey : i == 1 ? ElectronLessonKey : QuantumLessonKey;

    /// <summary>
    /// The pickup the guide's chevrons for GuideKinds[i] point at: the nearest one, until the
    /// first one of that kind ever is collected (its lesson seen). Null otherwise.
    /// </summary>
    public Pickup GuideTarget(int i)
    {
        if (state != State.Playing || pendulum == null || PlayerPrefs.GetInt(GuideLessonKey(i), 0) != 0) return null;
        PickupKind kind = GuideKinds[i];
        if (kind == PickupKind.Orb && !ElectronsTeachable) return null;
        List<Pickup> list = kind == PickupKind.Star ? stars : kind == PickupKind.Orb ? orbs : extras;
        Pickup best = null;
        float bestD = float.MaxValue;
        Vector2 at = pendulum.PivotPosition;
        foreach (var q in list)
        {
            if (q == null || q.Kind != kind) continue;
            float d = ((Vector2)q.transform.position - at).sqrMagnitude;
            if (d < bestD) { bestD = d; best = q; }
        }
        // Keep pointing at the same one unless another is much closer (no flicker between two).
        Pickup last = guideTargets[i];
        if (last != null && best != null && list.Contains(last)
            && ((Vector2)last.transform.position - at).sqrMagnitude < bestD * 2.25f)
            best = last;
        guideTargets[i] = best;
        return best;
    }

    /// <summary>Photoelectric Effect: the photon knocks electrons loose around where it was caught.</summary>
    void Photoelectric(Vector2 at)
    {
        if (Random.value >= photoelectricChance) return;   // only sometimes (how often isn't shown)
        Color c = UpgradeColor(UpgradeType.Photoelectric);
        float a0 = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < photoelectricElectrons; i++)
        {
            float a = a0 + i * Mathf.PI * 2f / Mathf.Max(1, photoelectricElectrons) + Random.Range(-0.4f, 0.4f);
            Vector2 pos = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(photoelectricMinDistance, photoelectricMaxDistance);
            var go = new GameObject("Orb");
            go.transform.position = pos;
            var orb = go.AddComponent<Pickup>();
            orb.Init(PickupKind.Orb, OnPickupCollected);
            orbs.Add(orb);
            AbilityAim.Streak(at, pos, 0.1f, c, 0.25f);
            ParticleBursts.Burst(pos, c, 10, 4f, 0.2f, 0.4f);
        }
        Sfx.Play("zap", 0.4f);
    }

    /// <summary>Level over: every pickup still on the map pops, rippling outward from the player.</summary>
    void PopLeftoverPickups()
    {
        var left = new List<Pickup>();
        left.AddRange(stars);
        left.AddRange(orbs);
        left.AddRange(extras);
        left.RemoveAll(p => p == null);
        stars.Clear();
        orbs.Clear();
        extras.Clear();

        Vector2 o = pendulum.PivotPosition;
        left.Sort((a, b) => ((Vector2)a.transform.position - o).sqrMagnitude
                   .CompareTo(((Vector2)b.transform.position - o).sqrMagnitude));
        for (int i = 0; i < left.Count; i++)
            left[i].Pop(0.2f + Mathf.Min(i * 0.07f, 1.2f));
    }

    void ClearPickups()
    {
        foreach (var s in stars) if (s != null) Destroy(s.gameObject);
        foreach (var o in orbs) if (o != null) Destroy(o.gameObject);
        foreach (var e in extras) if (e != null) Destroy(e.gameObject);
        stars.Clear();
        orbs.Clear();
        extras.Clear();
    }

    // ---------------------------------------------------------- energy levels

    /// <summary>Time scale while Second Wind builds up.</summary>
    const float SecondWindSlowMo = 0.12f;

    public const float TeachMinTime = 1f;   // the lesson can't be closed sooner

    /// <summary>
    /// Has the atom just filled another energy level with electrons (2 = He, 10 = Ne, 18 = Ar...)?
    /// Each one counts once per run: +1 quantum per level, from the next level on. The very first
    /// time ever, the game stops to explain it.
    /// </summary>
    void CheckEnergyLevels()
    {
        if (pendulum == null || character == Character.Challenger) return;
        int electrons = pendulum.ElectronTotal;
        int full = 0, total = 0;
        while (total + Elements.ShellSize(full) <= electrons) { total += Elements.ShellSize(full); full++; }
        if (full <= shellsFilled) return;

        int gained = full - shellsFilled;
        shellsFilled = full;
        if (upgResonance > 0 && lives < MaxHealth)
        {
            lives = MaxHealth;
            GameUI.FloatText(pendulum.PivotPosition + Vector2.up * 0.6f, Loc.T("RESONANCE", "REZONANS"),
                             UpgradeColor(UpgradeType.Resonance), 26f);
            ParticleBursts.Burst(pendulum.PivotPosition, Pickup.HeartColor, 30, 7f, 0.3f, 0.7f);
            Sfx.Play("charge", 0.7f);
        }
        pendingNewQuanta += gained * coinsPerExtraShell;
        Sfx.Play("energy", 0.8f);
        AddShake(0.2f);
        ParticleBursts.Burst(pendulum.PivotPosition, Pickup.CoinColor, 36, 8f, 0.3f, 0.9f);

        if (!Teach(LessonKind.Shell, ShellLessonKey))
        {
            GameUI.Announce(Loc.T("ENERGY LEVEL COMPLETE", "ENERJİ SEVİYESİ TAMAMLANDI"), Pickup.CoinColor, 2.6f, "");   // its sound already played
        }
    }

    /// <summary>
    /// Shows a lesson the first time ever (queued if another one is up). False if it was
    /// already seen before.
    /// </summary>
    bool Teach(LessonKind kind, string key)
    {
        if (PlayerPrefs.GetInt(key, 0) != 0) return false;
        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        if (teaching) { lessonQueue.Enqueue(kind); return true; }
        StartTeaching(kind);
        return true;
    }

    void StartTeaching(LessonKind kind)
    {
        if (abilityAiming) EndAbilityAim(false);
        TeachingKind = kind;
        LessonVersion++;
        teaching = true;
        teachTime = 0f;
        Time.timeScale = 0f;
    }

    /// <summary>Closes the lesson (key press here, or the button in GameUI); the next queued one follows.</summary>
    public void EndTeaching()
    {
        if (!teaching || teachTime < TeachMinTime) return;
        teachEndFrame = Time.frameCount;   // this press must not also fire an ability
        if (lessonQueue.Count > 0) { StartTeaching(lessonQueue.Dequeue()); return; }
        teaching = false;
        Time.timeScale = 1f;
        Sfx.Play("start", 0.6f);
    }
}
