using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Alkali Metal, Lab Violent Reaction: the blast keeps burning for a moment; any enemy that
/// enters the fire is destroyed.
/// </summary>
public class AlkaliFire : MonoBehaviour
{
    Vector2 center;
    float radius, life, t, emit;
    SpriteRenderer glow;

    public static void Spawn(Vector2 at, float radius, float life)
    {
        if (life <= 0f) return;
        var go = new GameObject("AlkaliFire");
        go.transform.position = at;
        var f = go.AddComponent<AlkaliFire>();
        f.center = at;
        f.radius = radius;
        f.life = life;
        var g = new GameObject("Glow");
        g.transform.SetParent(go.transform, false);
        g.transform.localScale = Vector3.one * radius * 2.6f;
        f.glow = g.AddComponent<SpriteRenderer>();
        f.glow.sprite = ProcSprites.Glow;
        f.glow.sortingOrder = 39;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        t += dt;
        float k = Mathf.Clamp01(t / life);
        Color c = GameManager.AlkaliColor;
        float flicker = 0.85f + 0.15f * Mathf.Sin(t * 37f);
        glow.color = new Color(c.r, c.g * 0.85f, c.b * 0.6f, 0.6f * (1f - k * k) * flicker);

        for (int i = EnemyMover.All.Count - 1; i >= 0; i--)
        {
            var e = EnemyMover.All[i];
            if (e == null || e.IsDead) continue;
            if (Vector2.Distance(e.Position, center) <= radius + e.radius) e.Vaporize(c);
        }

        // Flames licking up across the patch.
        emit -= dt;
        while (emit <= 0f)
        {
            emit += 0.012f;
            Vector2 p = center + Random.insideUnitCircle * radius * 0.9f;
            Color fc = Color.Lerp(c, new Color(1f, 0.9f, 0.4f), Random.value);
            ParticleBursts.Emit(p, new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(1.5f, 3.5f)), fc, Random.Range(0.08f, 0.16f), 0.35f, 1f);
        }

        if (t >= life) Destroy(gameObject);
    }
}
