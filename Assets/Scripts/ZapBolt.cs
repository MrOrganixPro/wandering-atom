using System.Collections.Generic;
using UnityEngine;

/// <summary>A jagged lightning line through the given points that flickers and fades.</summary>
public class ZapBolt : MonoBehaviour
{
    const float Life = 0.28f;
    LineRenderer core, glow;
    List<Vector2> points;
    Color color;
    float age, rejag;
    static Material material;

    public static void Spawn(List<Vector2> points, Color color)
    {
        if (points == null || points.Count < 2) return;
        material = RuntimeMaterials.SpritesDefault;
        var go = new GameObject("ZapBolt");
        var z = go.AddComponent<ZapBolt>();
        z.points = new List<Vector2>(points);
        z.color = color;
        z.glow = z.Line(0.22f, 44);
        z.core = z.Line(0.07f, 45);
        z.Jag();
        foreach (var p in points) ParticleBursts.Burst(p, color, 8, 4f, 0.15f, 0.3f);
    }

    LineRenderer Line(float width, int order)
    {
        var go = new GameObject("Line");
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = material;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.sortingOrder = order;
        return lr;
    }

    /// <summary>Each segment broken into a few kinks, re-rolled now and then so it flickers.</summary>
    void Jag()
    {
        var pts = new List<Vector3>();
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 a = points[i], b = points[i + 1], d = b - a;
            Vector2 side = new Vector2(-d.y, d.x).normalized;
            int kinks = Mathf.Clamp(Mathf.CeilToInt(d.magnitude / 0.5f), 2, 10);
            for (int k = 0; k < kinks; k++)
            {
                float t = k / (float)kinks;
                float off = k == 0 ? 0f : Random.Range(-0.22f, 0.22f);
                pts.Add(a + d * t + side * off);
            }
        }
        pts.Add(points[points.Count - 1]);
        foreach (var lr in new[] { core, glow })
        {
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Life) { Destroy(gameObject); return; }
        rejag -= Time.deltaTime;
        if (rejag <= 0f) { rejag = 0.05f; Jag(); }
        float a = 1f - age / Life;
        core.startColor = core.endColor = new Color(1f, 1f, 1f, a);
        glow.startColor = glow.endColor = new Color(color.r, color.g, color.b, 0.55f * a);
    }
}
