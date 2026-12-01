using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The title screen's big atom, in 3D: a ball of nucleons, three tilted orbits and an electron
/// racing round each, with trails. It lives far from the play area with its own camera, which
/// renders it into a texture the title screen shows (GameUI.Title), so the UI still animates it
/// (swelling in, bobbing, pushed off-screen). Seen from the front, its orbits line up with the
/// old drawing's ellipses; their far halves really pass behind the nucleus.
/// The camera only renders while the title asks for it (Ping each frame).
/// </summary>
public class TitleAtom3D : MonoBehaviour
{
    /// <summary>The texture the title shows.</summary>
    public RenderTexture Texture { get; private set; }
    /// <summary>The nucleus's scale (it breathes) and the electrons' phase, set by the title.</summary>
    public float Breathe = 1f, Spin;

    static readonly Vector3 Home = new Vector3(0f, -5000f, 0f);   // far out of the game camera's sight
    const float BoxWorld = 5.6f;            // the UI box (560 px) in world units
    const float OrbitA = 2.62f, OrbitB = 0.92f;   // the old drawing's ellipse half-axes, in world units

    Camera cam;
    Transform nucleus;
    readonly Transform[] electrons = new Transform[3];
    readonly TrailRenderer[] trails = new TrailRenderer[3];
    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Object> owned = new List<Object>();   // the material and meshes made for it, freed with it
    int pinged = -10;

    public static TitleAtom3D Create(int pixels)
    {
        var go = new GameObject("TitleAtom3D");
        var t = go.AddComponent<TitleAtom3D>();
        t.Build(pixels);
        return t;
    }

    /// <summary>Call every frame the title shows the atom; the camera stops rendering otherwise.</summary>
    public void Ping() => pinged = Time.frameCount;

    void Build(int pixels)
    {
        transform.position = Home;
        Texture = new RenderTexture(pixels, pixels, 24, RenderTextureFormat.ARGBHalf) { name = "TitleAtom3D", antiAliasing = 4 };
        Texture.Create();

        var cgo = new GameObject("TitleAtomCamera");
        cgo.transform.SetParent(transform, false);
        cam = cgo.AddComponent<Camera>();
        // Orthographic: in perspective the near half of each tilted orbit drew ~30% bigger than its
        // far half, so the orbits bulged toward the viewer and their middle slid off the nucleus.
        // Flat, every orbit is a true ellipse centered on the nucleus (OrbitA x OrbitB, as drawn
        // before); the lighting and the electrons passing behind the nucleus still give it depth.
        cam.orthographic = true;
        cam.orthographicSize = BoxWorld * 0.5f;
        float dist = BoxWorld * 0.5f / Mathf.Tan(15f * Mathf.Deg2Rad);
        cgo.transform.localPosition = new Vector3(0f, 0f, -dist);
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = dist + 10f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.targetTexture = Texture;
        cam.depth = -10;
        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null) { data.renderPostProcessing = false; data.renderShadows = false; }

        var light = new GameObject("NucleusLight").AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.transform.localPosition = new Vector3(0f, 0f, -1.5f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.85f, 0.65f);
        light.range = 7f;
        light.intensity = 3f;

        ProcMeshes.TryGet(ProcSprites.Ball, out var ball);
        Material lit = Skin3D.MakeLit(false);
        owned.Add(lit);

        // The nucleus: protons and neutrons packed in a ball (a Fibonacci sphere round a few at the middle).
        var pc = PendulumController.Instance;
        Color proton = pc != null ? pc.protonColor : new Color(1f, 0.62f, 0.45f);
        Color neutron = pc != null ? pc.neutronColor : new Color(0.62f, 0.6f, 0.58f);
        nucleus = new GameObject("Nucleus").transform;
        nucleus.SetParent(transform, false);
        // Its middle three sit evenly round the center, and the whole ball is centered on its own
        // middle: it turns in place, right at the orbits' center, instead of wobbling about it.
        const int Outer = 18;
        var spots = new Vector3[Outer + 3];
        Vector3 mid = Vector3.zero;
        for (int i = 0; i < spots.Length; i++)
        {
            if (i < Outer)
            {
                float y = 1f - 2f * (i + 0.5f) / Outer, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f;
                spots[i] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * 0.36f;
            }
            else
            {
                float a = (i - Outer) * Mathf.PI * 2f / 3f;
                spots[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.12f;
            }
            mid += spots[i];
        }
        mid /= spots.Length;
        for (int i = 0; i < spots.Length; i++)
        {
            Color c = PendulumController.IsProton(i) ? proton : neutron;
            Part("Nucleon", nucleus, ball.mesh, lit, spots[i] - mid, 0.48f, c, 0.25f);
        }

        // Three tilted orbits (thin rings) and an electron on each.
        float tilt = Mathf.Acos(OrbitB / OrbitA) * Mathf.Rad2Deg;
        Color electron = Pickup.OrbColor;
        for (int o = 0; o < 3; o++)
        {
            var plane = new GameObject("Orbit" + o).transform;
            plane.SetParent(transform, false);
            plane.localRotation = Quaternion.Euler(0f, 0f, o * 60f) * Quaternion.Euler(tilt, 0f, 0f);
            Mesh ring = Ring(OrbitA, 0.012f);
            owned.Add(ring);
            Part("Ring", plane, ring, lit, Vector3.zero, 1f, new Color(0.75f, 0.9f, 1f, 1f), 0.35f);

            electrons[o] = Part("Electron", plane, ball.mesh, lit, Vector3.zero, 0.3f, electron, 1.6f).transform;
            var tr = electrons[o].gameObject.AddComponent<TrailRenderer>();
            tr.time = 0.35f;
            tr.minVertexDistance = 0.03f;
            tr.widthMultiplier = 0.2f;
            tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            tr.sharedMaterial = RuntimeMaterials.SpritesDefault;
            tr.startColor = new Color(electron.r, electron.g, electron.b, 0.6f);
            tr.endColor = new Color(electron.r, electron.g, electron.b, 0f);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            trails[o] = tr;
        }
    }

    MeshRenderer Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 at, float scale, Color color, float glow)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localScale = Vector3.one * scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        var mpb = new MaterialPropertyBlock();
        mpb.SetTexture("_BaseMap", UnityEngine.Texture2D.whiteTexture);
        mpb.SetTexture("_EmissionMap", UnityEngine.Texture2D.whiteTexture);
        mpb.SetColor("_BaseColor", color);
        mpb.SetColor("_EmissionColor", new Color(color.r * glow, color.g * glow, color.b * glow, 1f));
        mr.SetPropertyBlock(mpb);
        renderers.Add(mr);
        return mr;
    }

    /// <summary>A thin ring of radius r in the x/y plane.</summary>
    static Mesh Ring(float r, float tube)
    {
        const int Segs = 96, Sides = 6;
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var t = new List<int>();
        for (int i = 0; i <= Segs; i++)
        {
            float a = Mathf.PI * 2f * i / Segs;
            Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j <= Sides; j++)
            {
                float b = Mathf.PI * 2f * j / Sides;
                Vector3 d = c * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v.Add(c * r + d * tube);
                n.Add(d);
            }
        }
        for (int i = 0; i < Segs; i++)
            for (int j = 0; j < Sides; j++)
            {
                int a = i * (Sides + 1) + j, c = a + Sides + 1;   // clockwise from outside
                t.Add(a); t.Add(c); t.Add(a + 1);
                t.Add(a + 1); t.Add(c); t.Add(c + 1);
            }
        var m = new Mesh { name = "TitleOrbitRing" };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    void LateUpdate()
    {
        bool on = Time.frameCount - pinged <= 1;
        if (cam.enabled != on)
        {
            cam.enabled = on;
            if (on) foreach (var tr in trails) tr.Clear();
        }
        if (!on) return;

        nucleus.localScale = Vector3.one * Breathe;
        nucleus.localRotation = Quaternion.Euler(Spin * 8f, Spin * 14f, 0f);
        for (int o = 0; o < 3; o++)
        {
            float speed = 1.15f + 0.2f * o;
            float th = Spin * speed + o * 2.1f;
            electrons[o].localPosition = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f) * OrbitA;
        }
    }

    void OnDestroy()
    {
        if (Texture != null) { Texture.Release(); Destroy(Texture); }
        foreach (var o in owned) if (o != null) Destroy(o);
    }
}
