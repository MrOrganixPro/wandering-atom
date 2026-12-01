using System;
using UnityEngine;

/// <summary>
/// The quanta atom's three orbits (tilted 0, 60 and 120 degrees, like the Quanta sprite) and the
/// comet streaks that race along them. Shared by the pickup and the upgrade screen.
/// </summary>
public static class QuantaOrbit
{
    /// <summary>Orbit half-axes in the pickup body's local units (the sprite's 0.9 / 0.3 of its half size).</summary>
    public const float A = 0.45f, B = 0.15f;
    public const int TrailDots = 12;
    /// <summary>Seconds of travel the tail covers (so faster comets have longer tails).</summary>
    public const float TrailTime = 0.2f;
    /// <summary>The tail never wraps more than this much of the orbit (radians).</summary>
    public const float MaxTrailAngle = 5.2f;

    public static Vector2 Point(int orbit, float th, float a, float b)
    {
        float tilt = orbit * 60f * Mathf.Deg2Rad;
        float ex = Mathf.Cos(th) * a, ey = Mathf.Sin(th) * b;
        float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
        return new Vector2(ex * c - ey * s, ex * s + ey * c);
    }

    /// <summary>Angle the tail spans for a comet moving at 'speed' radians per second.</summary>
    public static float TrailSpan(float speed) => Mathf.Min(MaxTrailAngle, Mathf.Abs(speed) * TrailTime + 0.25f);

    /// <summary>Tail size (0..1 of the head) and opacity of tail dot j (1 = right behind the head).</summary>
    public static void TrailShape(int j, int count, out float size, out float alpha)
    {
        float k = j / (float)(count + 1);
        size = Mathf.Pow(1f - k, 0.8f);
        alpha = Mathf.Pow(1f - k, 1.6f);
    }

    // TrailShape for dots 1..count of a tail, kept per tail length (LayTrail runs for every comet, every frame).
    static readonly System.Collections.Generic.Dictionary<int, float[]> shapes = new System.Collections.Generic.Dictionary<int, float[]>();

    static float[] Shapes(int count)
    {
        if (shapes.TryGetValue(count, out var t)) return t;
        t = new float[2 * count];
        for (int j = 0; j < count; j++)
        {
            TrailShape(j + 1, count, out float size, out float alpha);
            t[2 * j] = size;
            t[2 * j + 1] = alpha;
        }
        shapes[count] = t;
        return t;
    }

    /// <summary>Places a world-space comet tail (sprites under the same parent as the head).</summary>
    public static void LayTrail(SpriteRenderer[] dots, int orbit, float th, float speed, float a, float b, float headSize, Color color)
    {
        float span = TrailSpan(speed);
        float[] shape = Shapes(dots.Length);
        for (int j = 0; j < dots.Length; j++)
        {
            int n = j + 1;
            float size = shape[2 * j], alpha = shape[2 * j + 1];
            dots[j].transform.localPosition = Point(orbit, th - span * n / dots.Length, a, b);
            dots[j].transform.localScale = Vector3.one * headSize * (0.35f + 0.65f * size);
            Color c = Color.Lerp(Color.Lerp(color, Color.white, 0.5f), color, n / (float)dots.Length);
            c.a = 0.85f * alpha;
            dots[j].color = c;
        }
    }
}
