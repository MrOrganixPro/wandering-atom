using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Noble Atom, Lab Proclamation of Nobility: a huge gold wave that grows out of the atom,
/// vaporizing every enemy it passes and pushing dust and black holes away. Also Second Wind's
/// release (white, with its own sounds).
/// </summary>
public class NobleWave : MonoBehaviour
{
    const float Life = 0.6f;
    Vector2 center;
    Color color;
    float radius, hazardPush, t;
    readonly HashSet<Hazard> shoved = new HashSet<Hazard>();

    public static void Spawn(Vector2 at, float radius, float hazardPush) =>
        Spawn(at, radius, hazardPush, PendulumController.NobleGold, true);

    /// <param name="hazardPush">How hard dust and black holes it passes are pushed (1 = a full push).</param>
    public static void Spawn(Vector2 at, float radius, float hazardPush, Color c, bool sound)
    {
        var go = new GameObject("NobleWave");
        var w = go.AddComponent<NobleWave>();
        w.center = at;
        w.radius = radius;
        w.hazardPush = hazardPush;
        w.color = c;
        ShockRing.Spawn(at, radius, c);
        ShockRing.Spawn(at, radius * 0.7f, Color.white);
        ParticleBursts.Burst(at, c, 50, 12f, 0.3f, 0.7f);
        ParticleBursts.Burst(at, Color.white, 20, 8f, 0.2f, 0.4f);
        if (!sound) return;
        Sfx.Play("explode", 0.6f);
        Sfx.Play("level", 0.5f);
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / Life);
        float r = radius * (1f - (1f - k) * (1f - k) * (1f - k));   // same easing as the ShockRing
        Color c = color;
        for (int i = EnemyMover.All.Count - 1; i >= 0; i--)
        {
            var e = EnemyMover.All[i];
            if (e == null || e.IsDead) continue;
            if (Vector2.Distance(e.Position, center) <= r + e.radius) e.Vaporize(c);
        }
        foreach (var h in Hazard.All)
        {
            if (h == null || shoved.Contains(h)) continue;
            Vector2 d = (Vector2)h.transform.position - center;
            if (d.magnitude > r + h.radius) continue;
            shoved.Add(h);
            Vector2 away = d.sqrMagnitude > 1e-4f ? d.normalized : Random.insideUnitCircle.normalized;
            h.Shove(away, hazardPush);
            ParticleBursts.Burst(h.transform.position, c, 12, 6f, 0.25f, 0.45f);
        }
        if (t >= Life) Destroy(gameObject);
    }
}
