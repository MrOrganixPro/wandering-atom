using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The 3D counterparts of ProcSprites: meshes built in code, so the project still needs no
/// imported art. Each one is modelled in its sprite's space (the sprite spans -0.5..0.5 on x and
/// y, facing the camera at -z), so it can stand in for the sprite at the same size and
/// orientation. UVs are a straight projection onto x/y, so a sprite's own texture (its craters,
/// its "+" or "-") lands on the mesh where it was drawn.
/// </summary>
public static class ProcMeshes
{
    public struct Info
    {
        public Mesh mesh;
        public bool textured;   // wear the sprite's own texture (its markings line up with the mesh)
        public bool tumble;     // turns slowly in 3D (rocks, mines); otherwise it keeps facing the camera
        public float glow;      // how much of its color it emits (bloom)
        public Texture2D tex;   // its own texture (instead of the sprite's or plain white)
        public bool ownColors;  // keeps its own colors: the sprite's tint only dims or flashes it
    }

    static readonly Dictionary<string, Info> cache = new Dictionary<string, Info>();

    /// <summary>
    /// The editor enters Play mode without a domain reload (Project Settings > Editor), so statics
    /// outlive a Play session while the meshes and textures they point to are unloaded when it
    /// ends. Start every session with empty caches, or every body would fall back to its flat sprite.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay()
    {
        cache.Clear();
        twoTones.Clear();
    }

    /// <summary>The 3D version of a ProcSprites sprite, or false if it stays a flat sprite (glows, rings, icons).</summary>
    public static bool TryGet(Sprite sprite, out Info info)
    {
        info = default;
        if (sprite == null) return false;
        string key = sprite.name;
        if (cache.TryGetValue(key, out info))
        {
            // Still there? (A mesh or texture it had can have been unloaded since: then build it again.)
            bool lost = ((object)info.mesh != null && info.mesh == null) || ((object)info.tex != null && info.tex == null);
            if (!lost) return info.mesh != null;
        }
        info = Make(key);
        if (info.mesh != null) info.mesh.name = "Mesh_" + key;
        cache[key] = info;
        return info.mesh != null;
    }

    static Info Make(string key)
    {
        switch (key)
        {
            case "Electron": case "Positron": return New(Sphere(0.48f, 18, 28), true, false, 0.55f);
            case "Ball": return New(Sphere(0.48f, 14, 22), false, false, 0.45f);
            case "Spiky": return New(SpikyBall(), true, true, 0.35f);
            case "Brute": return New(BruteBall(), true, true, 0.25f);
            case "Dart": return New(Flat(Lathe(new[] { V(0.475f, 0f), V(0f, 0.21f), V(-0.475f, 0f) }, 4, true)), true, false, 0.4f);
            case "Shard": return New(Flat(Shard()), true, false, 0.4f);
            case "Missile": return New(Missile(), true, false, 0.35f);
            case "BrokenThruster": return New(BrokenThruster(), true, false, 0.25f);
            case "Alpha":
            {
                // Alpha particle: two protons (pink) and two neutrons (purple), each a solid ball in
                // its own color, packed in a tetrahedron so all four show from any side.
                var info = New(TwoToneCluster(new[]
                {
                    new Vector4(-0.13f, -0.13f, -0.06f, 1f), new Vector4(0.14f, -0.12f, 0.1f, 0f),
                    new Vector4(-0.12f, 0.14f, 0.1f, 0f), new Vector4(0.13f, 0.13f, -0.06f, 1f),
                }, 0.2f), false, true, 0.4f);
                info.tex = TwoTone(new Color(1f, 0.42f, 0.74f), new Color(0.55f, 0.32f, 0.98f));
                info.ownColors = true;
                return info;
            }
            case "Isotope": return New(Cluster(new[]
            {
                new Vector4(0.31f, 0.09f, 0.02f, 1f),
                new Vector4(-0.18f, 0.1f, 0.06f, 1f), new Vector4(-0.15f, -0.15f, -0.05f, 1f), new Vector4(0.06f, -0.2f, 0.07f, 1f),
                new Vector4(0.19f, -0.04f, -0.06f, 1f), new Vector4(0.07f, 0.19f, -0.05f, 1f), new Vector4(-0.025f, 0.01f, -0.12f, 1f),
            }, 0.15f), true, true, 0.35f);
            case "Stability": return New(Stability(), true, false, 0.45f);
            case "Quanta": return New(Quanta(), false, false, 0.7f);
            case "Photon": return New(Helix(-0.45f, 0.45f, 4f, 0.17f, 0.035f, x => Mathf.Exp(-x * x * 4f / 0.3f), false), false, false, 0.9f);
            case "Gamma": return New(Helix(-0.475f, 0.46f, 3.2f, 0.16f, 0.035f, x => Mathf.Clamp01((x + 0.475f) / 0.45f), true), false, false, 0.8f);
            case "Asteroid0": return New(DustGrain(0), false, false, 0.04f);   // spins flat (the rock's own spin), so its outline stays the one it collides with
            case "Asteroid1": return New(DustGrain(1), false, false, 0.04f);   // spins flat (the rock's own spin), so its outline stays the one it collides with
            case "Asteroid2": return New(DustGrain(2), false, false, 0.04f);   // spins flat (the rock's own spin), so its outline stays the one it collides with
            default: return default;
        }
    }

    static Info New(Mesh m, bool textured, bool tumble, float glow) =>
        new Info { mesh = m, textured = textured, tumble = tumble, glow = glow };

    static Vector2 V(float x, float y) => new Vector2(x, y);

    // ------------------------------------------------------------------ builder

    class Builder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<int> t = new List<int>();
        public readonly List<Vector2> uv = new List<Vector2>();   // optional: UVs of its own (else straight onto the sprite)

        public void Add(Builder b, Vector3 offset, Quaternion rot, Vector3 scale)
        {
            int baseIndex = v.Count;
            for (int i = 0; i < b.v.Count; i++)
            {
                v.Add(offset + rot * Vector3.Scale(b.v[i], scale));
                n.Add((rot * new Vector3(b.n[i].x / scale.x, b.n[i].y / scale.y, b.n[i].z / scale.z)).normalized);
            }
            foreach (int i in b.t) t.Add(baseIndex + i);
            if (b.uv.Count == b.v.Count) uv.AddRange(b.uv);
        }

        public Mesh ToMesh(bool recalcNormals = false)
        {
            var m = new Mesh();
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            if (recalcNormals || n.Count != v.Count) m.RecalculateNormals();
            else m.SetNormals(n);
            if (uv.Count == v.Count) m.SetUVs(0, uv);
            else
            {
                var uvs = new List<Vector2>(v.Count);
                foreach (var p in v) uvs.Add(new Vector2(p.x + 0.5f, p.y + 0.5f));   // straight onto the sprite
                m.SetUVs(0, uvs);
            }
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>A sphere (poles on y, the seam at the back), its radius shaped by 'radius(dir)'.</summary>
    static Builder SphereB(Func<Vector3, float> radius, int lat, int lon)
    {
        var b = new Builder();
        for (int i = 0; i <= lat; i++)
        {
            float th = Mathf.PI * i / lat;                     // 0 at +y
            for (int j = 0; j <= lon; j++)
            {
                float ph = Mathf.PI * 2f * j / lon;            // 0 at +z (the back, away from the camera)
                var d = new Vector3(Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Cos(ph));
                b.v.Add(d * radius(d));
                b.n.Add(d);
            }
        }
        int row = lon + 1;
        for (int i = 0; i < lat; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = i * row + j, c = a + row;   // clockwise seen from outside (Unity's front faces)
                b.t.Add(a); b.t.Add(c); b.t.Add(a + 1);
                b.t.Add(a + 1); b.t.Add(c); b.t.Add(c + 1);
            }
        return b;
    }

    static Mesh Sphere(float r, int lat, int lon) => SphereB(_ => r, lat, lon).ToMesh();

    /// <summary>A surface of revolution about x: 'profile' runs (x, radius) along it.</summary>
    static Builder LatheB(Vector2[] profile, int sides, bool diamond)
    {
        var b = new Builder();
        float a0 = diamond ? 0f : Mathf.PI / sides;
        for (int i = 0; i < profile.Length; i++)
            for (int j = 0; j <= sides; j++)
            {
                float a = a0 + Mathf.PI * 2f * j / sides;
                b.v.Add(new Vector3(profile[i].x, Mathf.Cos(a) * profile[i].y, Mathf.Sin(a) * profile[i].y));
            }
        int row = sides + 1;
        for (int i = 0; i < profile.Length - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * row + j, c = a + row;
                b.t.Add(a); b.t.Add(c); b.t.Add(a + 1);
                b.t.Add(a + 1); b.t.Add(c); b.t.Add(c + 1);
            }
        return b;
    }

    static Builder Lathe(Vector2[] profile, int sides, bool diamond) => LatheB(profile, sides, diamond);

    /// <summary>Unwelds every triangle, so a low-poly shape gets crisp facets.</summary>
    static Mesh Flat(Builder b)
    {
        var f = new Builder();
        for (int i = 0; i < b.t.Count; i++) { f.v.Add(b.v[b.t[i]]); f.t.Add(i); }
        return f.ToMesh(true);
    }

    /// <summary>A tube along 'path' with radius 'radius[i]' at each point (open ends).</summary>
    static Builder TubeB(IList<Vector3> path, IList<float> radius, int sides, bool closed)
    {
        var b = new Builder();
        int count = path.Count;
        Vector3 prevN = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            Vector3 fwd = closed ? path[(i + 1) % count] - path[(i - 1 + count) % count]
                                 : path[Mathf.Min(i + 1, count - 1)] - path[Mathf.Max(i - 1, 0)];
            fwd.Normalize();
            Vector3 nrm = i == 0 ? Vector3.Cross(fwd, Mathf.Abs(fwd.z) < 0.9f ? Vector3.forward : Vector3.up).normalized
                                 : Vector3.ProjectOnPlane(prevN, fwd).normalized;
            prevN = nrm;
            Vector3 bin = Vector3.Cross(fwd, nrm);
            for (int j = 0; j <= sides; j++)
            {
                float a = Mathf.PI * 2f * j / sides;
                Vector3 d = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a);
                b.v.Add(path[i] + d * radius[i]);
                b.n.Add(d);
            }
        }
        int row = sides + 1, segs = closed ? count : count - 1;
        for (int i = 0; i < segs; i++)
        {
            int ni = (i + 1) % count;
            for (int j = 0; j < sides; j++)
            {
                int a = i * row + j, c = ni * row + j;
                b.t.Add(a); b.t.Add(a + 1); b.t.Add(c);
                b.t.Add(a + 1); b.t.Add(c + 1); b.t.Add(c);
            }
        }
        return b;
    }

    static Builder TorusB(float r, float tube, int segs = 48, int sides = 8)
    {
        var path = new List<Vector3>();
        var rad = new List<float>();
        for (int i = 0; i < segs; i++)
        {
            float a = Mathf.PI * 2f * i / segs;
            path.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            rad.Add(tube);
        }
        return TubeB(path, rad, sides, true);
    }

    // ------------------------------------------------------------------ shapes

    static Mesh SpikyBall()
    {
        // A mine: a ball with 8 spikes round its rim (as the sprite has) plus two toward and away from the camera.
        var spikes = new List<Vector3>();
        for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; spikes.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f)); }
        spikes.Add(Vector3.forward); spikes.Add(Vector3.back);
        return SphereB(d =>
        {
            float s = 0f;
            foreach (var k in spikes) s = Mathf.Max(s, Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, k)), 60f));
            return 0.3f + 0.18f * s;
        }, 36, 56).ToMesh(true);
    }

    static Mesh BruteBall()
    {
        // Heavy armored ball with blunt studs all over.
        var studs = new List<Vector3>();
        const int N = 22;
        for (int i = 0; i < N; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / N, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
            studs.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
        }
        return SphereB(d =>
        {
            float s = 0f;
            foreach (var k in studs) s = Mathf.Max(s, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.93f, 0.985f, Vector3.Dot(d, k))));
            return 0.4f + 0.055f * s;
        }, 28, 44).ToMesh(true);
    }

    static Builder Shard()
    {
        // A three-sided blade: sharp tip at +x, wide notched back.
        return LatheB(new[] { V(0.475f, 0f), V(0.1f, 0.15f), V(-0.2f, 0.27f), V(-0.12f, 0.08f), V(-0.33f, 0f) }, 3, true);
    }

    static Mesh Missile()
    {
        var b = new Builder();
        b.Add(LatheB(new[] { V(0.46f, 0f), V(0.4f, 0.03f), V(0.32f, 0.065f), V(0.25f, 0.085f), V(-0.3f, 0.085f), V(-0.3f, 0f) }, 16, false),
              Vector3.zero, Quaternion.identity, Vector3.one);
        // Four fins at the back.
        var fin = Flat(LatheB(new[] { V(-0.15f, 0f), V(-0.39f, 0.2f), V(-0.39f, 0f) }, 2, true));
        var finB = new Builder();
        finB.v.AddRange(fin.vertices); finB.n.AddRange(fin.normals); finB.t.AddRange(fin.triangles);
        for (int i = 0; i < 4; i++)
            b.Add(finB, Vector3.zero, Quaternion.Euler(45f + i * 90f, 0f, 0f), new Vector3(1f, 1f, 0.12f));
        return b.ToMesh();
    }

    static Mesh BrokenThruster()
    {
        var b = new Builder();
        // Dented pod.
        b.Add(SphereB(d => 0.275f - 0.04f * Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, new Vector3(0.6f, 0.78f, -0.2f).normalized)), 6f), 20, 30),
              new Vector3(0.06f, 0f, 0f), Quaternion.identity, Vector3.one);
        // Bent engine bell at the back.
        b.Add(LatheB(new[] { V(-0.12f, 0.06f), V(-0.175f, 0.08f), V(-0.3f, 0.15f), V(-0.42f, 0.23f), V(-0.41f, 0.2f), V(-0.3f, 0.12f) }, 16, false),
              new Vector3(0f, -0.02f, 0f), Quaternion.Euler(0f, 0f, 8f), Vector3.one);
        return b.ToMesh();
    }

    /// <summary>Packed nucleons: each (x, y, z, brightness) a ball of radius r.</summary>
    static Mesh Cluster(Vector4[] nucleons, float r)
    {
        var b = new Builder();
        var ball = SphereB(_ => r, 10, 16);
        foreach (var c in nucleons) b.Add(ball, new Vector3(c.x, c.y, c.z), Quaternion.identity, Vector3.one);
        return b.ToMesh();
    }

    /// <summary>
    /// Balls that each wear one of two solid colors: (x, y, z, which) with which 1 = the first
    /// color, 0 = the second (see TwoTone). Radius r.
    /// </summary>
    static Mesh TwoToneCluster(Vector4[] balls, float r)
    {
        var b = new Builder();
        foreach (var c in balls)
        {
            var ball = SphereB(_ => r, 12, 18);
            var at = new Vector2(c.w > 0.5f ? 0.25f : 0.75f, 0.5f);   // the middle of its color's texel
            for (int i = 0; i < ball.v.Count; i++) ball.uv.Add(at);
            b.Add(ball, new Vector3(c.x, c.y, c.z), Quaternion.identity, Vector3.one);
        }
        return b.ToMesh();
    }

    static readonly Dictionary<long, Texture2D> twoTones = new Dictionary<long, Texture2D>();

    /// <summary>A 2 x 1 texture: 'first' on the left half, 'second' on the right (for TwoToneCluster).</summary>
    static Texture2D TwoTone(Color first, Color second)
    {
        long key = ((long)ColorUtility.ToHtmlStringRGB(first).GetHashCode() << 32) ^ (uint)ColorUtility.ToHtmlStringRGB(second).GetHashCode();
        if (twoTones.TryGetValue(key, out var cached) && cached != null) return cached;
        var tex = new Texture2D(2, 1, TextureFormat.RGBA32, false)
        {
            name = "TwoTone", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels(new[] { first, second });
        tex.Apply(false, false);
        twoTones[key] = tex;
        return tex;
    }

    static Mesh Stability()
    {
        var b = new Builder();
        var ball = SphereB(_ => 0.125f, 10, 16);
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f + 30f) * Mathf.Deg2Rad;
            b.Add(ball, new Vector3(Mathf.Cos(a) * 0.18f, Mathf.Sin(a) * 0.18f, i % 2 == 0 ? -0.04f : 0.04f), Quaternion.identity, Vector3.one);
        }
        b.Add(ball, new Vector3(0f, 0f, -0.08f), Quaternion.identity, Vector3.one);
        b.Add(TorusB(0.42f, 0.03f), Vector3.zero, Quaternion.identity, Vector3.one);
        return b.ToMesh();
    }

    /// <summary>Rutherford's atom: three circular orbits tilted into the sprite's ellipses, round a small nucleus.</summary>
    static Mesh Quanta()
    {
        var b = new Builder();
        float tilt = Mathf.Acos(0.3f / 0.9f) * Mathf.Rad2Deg;   // a circle seen as the sprite's 0.9 x 0.3 ellipse
        var ring = TorusB(0.45f, 0.028f);
        for (int i = 0; i < 3; i++)
            b.Add(ring, Vector3.zero, Quaternion.Euler(0f, 0f, i * 60f) * Quaternion.Euler(tilt, 0f, 0f), Vector3.one);
        b.Add(SphereB(_ => 0.09f, 10, 16), Vector3.zero, Quaternion.identity, Vector3.one);
        return b.ToMesh();
    }

    /// <summary>A wave packet as a helix along x: 'turns' per unit, radius scaled by 'envelope(x)'.</summary>
    static Mesh Helix(float x0, float x1, float turns, float amp, float tube, Func<float, float> envelope, bool head)
    {
        var path = new List<Vector3>();
        var rad = new List<float>();
        const int N = 90;
        for (int i = 0; i <= N; i++)
        {
            float x = Mathf.Lerp(x0, x1, i / (float)N);
            float e = envelope(x);
            float a = x * Mathf.PI * 2f * turns;
            path.Add(new Vector3(x, Mathf.Sin(a) * amp * e, -Mathf.Cos(a) * amp * e));
            rad.Add(tube * Mathf.Lerp(0.35f, 1f, e));
        }
        var b = TubeB(path, rad, 8, false);
        if (head) b.Add(SphereB(_ => 0.1f, 10, 16), path[path.Count - 1], Quaternion.identity, Vector3.one);
        return b.ToMesh();
    }

    /// <summary>
    /// A dust particle: a fluffy clump of tiny grains stuck together, filling the outline of
    /// ProcSprites.Asteroid(variant) (so it matches what the game collides with), flatter toward
    /// the camera. Each variant is always the same clump.
    /// </summary>
    static Mesh DustGrain(int variant)
    {
        var rng = new System.Random(1234 + variant * 71);
        float R() => (float)rng.NextDouble();
        var b = new Builder();
        // A soft core so the clump has no holes.
        b.Add(SphereB(_ => 0.25f, 10, 16), Vector3.zero, Quaternion.identity, new Vector3(1f, 1f, 0.7f));
        const int Grains = 60;
        for (int i = 0; i < Grains; i++)
        {
            float th = R() * Mathf.PI * 2f;
            float edge = ProcSprites.AsteroidEdge(variant, th) * 0.5f;
            float gr = Mathf.Lerp(0.055f, 0.105f, R());
            // Most grains near the rim (they shape the outline), the rest inside.
            float f = i < Grains * 0.55f ? Mathf.Lerp(0.82f, 1f, R()) : Mathf.Sqrt(R()) * 0.8f;
            float rr = Mathf.Max(0f, edge - gr) * f;
            float depth = Mathf.Sqrt(Mathf.Max(0f, 1f - (rr / edge) * (rr / edge))) * 0.22f;
            float z = (R() * 2f - 1f) * depth;
            var grain = SphereB(_ => gr, 6, 10);
            b.Add(grain, new Vector3(Mathf.Cos(th) * rr, Mathf.Sin(th) * rr, z), Quaternion.identity, Vector3.one);
        }
        return b.ToMesh();
    }
}
