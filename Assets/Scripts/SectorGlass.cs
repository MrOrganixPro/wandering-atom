using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The sector's wall breaking (GameManager.Sector): where the atom's lunge hits it, deep behind
/// the play plane and the background lattice, a crack web spreads in the scene (rays, and rings
/// joining them, thick and bright at the impact, thinning outward, chipped), glowing; then it
/// fades away. One dynamic mesh, rebuilt each frame; real time (it plays through the slow
/// motion and the still hold), frozen while the game is paused. It removes itself once faded.
/// </summary>
public class SectorGlass : MonoBehaviour
{
    const int Rays = 8, Rings = 4;
    const float Spread = 0.12f;      // seconds for the cracks to reach their ends
    const float FadeTime = 0.5f;     // seconds it takes to fade away
    const int Order = -98;           // in front of the background's gradient, behind its lattice


    static SectorGlass current;

    Vector2[,] pts;                  // [ray, ring], local (ring 0 = the impact)
    Vector2[,] kink, chip;
    bool[,] ring;
    float[] reach;
    float radius, px;                // the web's size; one screen pixel at this depth (world units)
    float t, fadeT = -1f;

    Mesh mesh;
    SpriteRenderer flash;
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Color> cols = new List<Color>();
    readonly List<int> tris = new List<int>();

    /// <summary>The wall breaks at 'impact' (a point deep behind the plane).</summary>
    public static void Spawn(Vector3 impact)
    {
        Clear();
        var go = new GameObject("SectorGlass");
        go.transform.position = impact;
        current = go.AddComponent<SectorGlass>();
        current.Build(impact);
    }

    /// <summary>The cracks fade away.</summary>
    public static void FadeNow()
    {
        if (current != null && current.fadeT < 0f) current.fadeT = 0f;
    }

    /// <summary>No glass (a new sector, the title).</summary>
    public static void Clear()
    {
        if (current != null) Destroy(current.gameObject);
        current = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay() => current = null;

    void Build(Vector3 impact)
    {
        // Sized by what the camera sees at this depth: the web spans most of the view's height.
        Camera cam = View25D.Cam != null ? View25D.Cam : Camera.main;
        float dist = cam != null ? Mathf.Abs(impact.z - cam.transform.position.z) : 160f;
        float halfH = View25D.HalfHeightAt(dist);
        px = 2f * halfH / Mathf.Max(1, Screen.height);
        radius = halfH * 1.15f;

        // UI-free randomness (a fresh web each time; not the game's random stream).
        var rng = new System.Random(System.Environment.TickCount);
        float R() => (float)rng.NextDouble();
        pts = new Vector2[Rays, Rings + 1];
        kink = new Vector2[Rays, Rings + 1];
        chip = new Vector2[Rays, Rings + 1];
        ring = new bool[Rays, Rings + 1];
        reach = new float[Rays];
        float step = 2f * Mathf.PI / Rays;
        for (int i = 0; i < Rays; i++)
        {
            float a = i * step + (R() - 0.5f) * step * 0.7f;
            reach[i] = 0.6f + 0.4f * R();
            for (int j = 1; j <= Rings; j++)
            {
                float f = Mathf.Pow(j / (float)Rings, 1.6f) * (0.9f + 0.2f * R());
                float wob = a + (R() - 0.5f) * 0.18f;
                pts[i, j] = new Vector2(Mathf.Cos(wob), Mathf.Sin(wob)) * radius * f;
                if (j >= 2 && R() < 0.25f)
                {
                    Vector2 seg = pts[i, j] - pts[i, j - 1];
                    float side = (R() < 0.5f ? -1f : 1f) * (0.45f + 0.35f * R());
                    float cs = Mathf.Cos(side), sn = Mathf.Sin(side);
                    chip[i, j] = new Vector2(seg.x * cs - seg.y * sn, seg.x * sn + seg.y * cs) * (0.15f + 0.25f * R());
                }
            }
        }
        for (int i = 0; i < Rays; i++)
            for (int j = 1; j <= Rings; j++)
            {
                ring[i, j] = R() < 0.85f - 0.17f * j;
                Vector2 p = pts[i, j], q = pts[(i + 1) % Rays, j];
                Vector2 m = (p + q) * 0.5f, n = q - p;
                kink[i, j] = m - m.normalized * n.magnitude * (0.05f + 0.12f * R())
                           + new Vector2(-n.y, n.x).normalized * n.magnitude * (R() - 0.5f) * 0.12f;
            }

        mesh = new Mesh { name = "SectorGlass" };
        mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = RuntimeMaterials.SpritesDefault;
        mr.sortingOrder = Order;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        var fg = new GameObject("ImpactFlash");
        fg.transform.SetParent(transform, false);
        flash = fg.AddComponent<SpriteRenderer>();
        flash.sprite = ProcSprites.Glow;
        flash.sortingOrder = Order + 1;
        Redraw();
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (current == this) current = null;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm != null && gm.CurrentState == GameManager.State.Paused) return;   // frozen with the game
        float dt = GameTime.UnscaledDeltaTime;
        t += dt;
        if (fadeT >= 0f)
        {
            fadeT += dt;
            if (fadeT >= FadeTime) { Destroy(gameObject); return; }
        }
        Redraw();
    }

    void Redraw()
    {
        verts.Clear(); cols.Clear(); tris.Clear();
        float flashK = 1f - Mathf.Clamp01(t / 0.2f);
        flash.transform.localScale = Vector3.one * radius * (0.35f + 0.5f * flashK);
        flash.color = new Color(0.85f, 0.95f, 1f, (0.25f + 0.75f * flashK * flashK) * (fadeT >= 0f ? 1f - Mathf.Clamp01(fadeT / FadeTime) : 1f));

        float fade = fadeT >= 0f ? 1f - Mathf.Clamp01(fadeT / FadeTime) : 1f;
        fade *= fade;
        {
            float grow = Mathf.Clamp01(t / Spread);
            grow = 1f - (1f - grow) * (1f - grow);
            // Two passes: a soft glow, then the bright hairline.
            for (int pass = 0; pass < 2; pass++)
            {
                Color col = pass == 0 ? new Color(0.7f, 0.88f, 1f, 0.25f * fade) : new Color(1f, 1f, 1f, 0.95f * fade);
                float wGlow = pass == 0 ? 8f : 2.6f;
                for (int i = 0; i < Rays; i++)
                {
                    float r = grow * reach[i] * radius;
                    for (int j = 1; j <= Rings; j++)
                    {
                        Vector2 a = pts[i, j - 1], b = pts[i, j];
                        float da = a.magnitude, db = b.magnitude;
                        if (da >= r) break;
                        bool whole = db <= r;
                        Vector2 end = whole ? b : Vector2.Lerp(a, b, (r - da) / Mathf.Max(1e-4f, db - da));
                        float taper = 1f - 0.65f * (j - 1f) / Rings;
                        var c = new Color(col.r, col.g, col.b, col.a * (0.5f + 0.5f * taper));
                        Line(a, end, wGlow * taper * px, c);
                        if (whole && chip[i, j] != Vector2.zero) Line(b, b + chip[i, j], wGlow * taper * 0.6f * px, c);
                    }
                }
                for (int i = 0; i < Rays; i++)
                    for (int j = 1; j <= Rings; j++)
                    {
                        if (!ring[i, j]) continue;
                        int i2 = (i + 1) % Rays;
                        float need = Mathf.Max(pts[i, j].magnitude, pts[i2, j].magnitude);
                        if (need > reach[i] * radius || need > reach[i2] * radius) continue;   // past where a ray ends
                        float show = Mathf.Clamp01((grow * radius - need) / (radius * 0.08f));
                        if (show <= 0f) continue;
                        float thin = 1f - 0.55f * j / Rings;
                        var c = new Color(col.r, col.g, col.b, col.a * show);
                        Line(pts[i, j], kink[i, j], wGlow * 0.8f * thin * px, c);
                        Line(kink[i, j], pts[i2, j], wGlow * 0.8f * thin * px, c);
                    }
            }
        }

        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetColors(cols);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
    }

    /// <summary>A flat strip from a to b, 'width' wide (local space; a slight overlap hides the joins).</summary>
    void Line(Vector3 a, Vector3 b, float width, Color c)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-8f) return;
        Vector3 dir = d.normalized;
        Vector3 n = Vector3.Cross(dir, Vector3.forward);
        if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(dir, Vector3.up);
        n = n.normalized * (width * 0.5f);
        a -= dir * width * 0.3f;
        b += dir * width * 0.3f;
        int k = verts.Count;
        verts.Add(a - n); verts.Add(a + n); verts.Add(b + n); verts.Add(b - n);
        for (int i = 0; i < 4; i++) cols.Add(c);
        tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
        tris.Add(k); tris.Add(k + 2); tris.Add(k + 3);
    }
}
