using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The background: the atom flies through matter, at the scale of atoms.
///  - Far behind, a crystal lattice: a 3D grid of atoms (a warm nucleus in a faint electron
///    cloud, bonded to its neighbors), layer after layer into the depth, fading as it goes. It is
///    fixed to the world, so moving glides past it with parallax (and shows the motion, as the
///    old grid did).
///  - Between the lattice and the play plane, quantum foam: empty space fizzing with virtual
///    particle pairs. A particle and its antiparticle pop out of one point, drift apart, fall
///    back together and annihilate in a tiny flash, then another pair pops up elsewhere.
///  - A few soft, out-of-focus motes between the camera and the plane rush past.
/// All of it is flat glow sprites at different depths; the camera's perspective does the rest.
/// </summary>
public partial class GameManager
{
    [Header("Background")]
    [Tooltip("Distance between neighboring atoms of the lattice (world units, in all three directions).")]
    public float latticeSpacing = 7f;
    public int latticeLayers = 5;
    [Tooltip("Depth of the lattice's nearest layer behind the play plane.")]
    public float latticeNear = 9f;
    public int foamPairs = 40;
    public int nearMoteCount = 12;
    [Tooltip("How strongly the lattice, the quantum foam and the near motes show (1 = full; the gradient behind them is unaffected).")]
    [Range(0f, 1f)] public float backgroundOpacity = 0.55f;

    static readonly Color LatticeCore = new Color(1f, 0.78f, 0.58f);
    static readonly Color LatticeCloud = new Color(0.42f, 0.62f, 1f);
    static readonly Color LatticeBond = new Color(0.5f, 0.7f, 1f);
    static readonly Color FoamMatter = new Color(0.55f, 0.88f, 1f);
    static readonly Color FoamAntimatter = new Color(1f, 0.5f, 0.78f);

    Transform bgRoot, bgGradient;

    class LatticeLayer
    {
        public float z, fade;
        public Vector2 offset;          // every other layer is shifted half a cell (body-centered)
        public int nx, ny;
        public SpriteRenderer[] cloud, core, bondX, bondY;
        // Kept between frames: the sprites' transforms, each cell's site and rhythm (they only change
        // when the grid snaps a cell over), and what the fixed looks were last set from.
        public Transform[] cloudT, coreT, bondXT, bondYT;
        public Vector3[] site;
        public float[] phase;
        public bool placed, streaked;
        public float lastX0, lastY0, lastSpacing, lastBondW, lastOpacity, lastZ, lastFade;
        public Vector2 lastOffset;
    }

    static void CacheLayer(LatticeLayer L)
    {
        int n = L.nx * L.ny;
        L.cloudT = new Transform[n]; L.coreT = new Transform[n]; L.bondXT = new Transform[n]; L.bondYT = new Transform[n];
        for (int i = 0; i < n; i++)
        {
            L.cloudT[i] = L.cloud[i].transform; L.coreT[i] = L.core[i].transform;
            L.bondXT[i] = L.bondX[i].transform; L.bondYT[i] = L.bondY[i].transform;
        }
        L.site = new Vector3[n];
        L.phase = new float[n];
    }
    LatticeLayer[] lattice;

    class FoamPair
    {
        public SpriteRenderer a, b, link, flash;
        public Vector3 at;
        public Vector2 dir;
        public float age, life, wait, reach, size;
    }
    FoamPair[] foam;

    struct Speck { public Transform t; public SpriteRenderer sr; public Vector2 vel; }
    Speck[] motes;

    // ------------------------------------------------------------------ build

    void BuildBackground()
    {
        bgRoot = new GameObject("Background").transform;

        // The far gradient, fixed to the screen.
        bgGradient = BgSprite(bgRoot, "Gradient", ProcSprites.Background(backgroundCenter, backgroundEdge), Color.white, -100).transform;

        BuildLattice();
        BuildFoam();

        // Near motes: soft, out-of-focus specks between the camera and the plane.
        var mroot = new GameObject("Motes").transform;
        mroot.SetParent(bgRoot, false);
        motes = new Speck[Mathf.Max(0, nearMoteCount)];
        for (int i = 0; i < motes.Length; i++)
        {
            var sr = BgSprite(mroot, "Mote", ProcSprites.Glow, new Color(0.75f, 0.88f, 1f, Random.Range(0.04f, 0.09f) * backgroundOpacity), 60);
            sr.transform.localScale = Vector3.one * Random.Range(0.35f, 0.8f);
            float z = Random.Range(-9f, -3f);
            Vector2 half = LayerHalf(z);
            Vector2 at = LayerCenter(z) + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
            sr.transform.position = new Vector3(at.x, at.y, z);
            motes[i] = new Speck { t = sr.transform, sr = sr, vel = Random.insideUnitCircle * 0.1f };
        }
    }

    void BuildLattice()
    {
        var root = new GameObject("Lattice").transform;
        root.SetParent(bgRoot, false);
        float s = Mathf.Max(1f, latticeSpacing);
        lattice = new LatticeLayer[Mathf.Max(0, latticeLayers)];
        for (int l = 0; l < lattice.Length; l++)
        {
            var L = new LatticeLayer
            {
                z = latticeNear + l * s,
                fade = Mathf.Lerp(1f, 0.28f, lattice.Length > 1 ? l / (lattice.Length - 1f) : 0f),
                offset = (l % 2 == 1) ? new Vector2(s * 0.5f, s * 0.5f) : Vector2.zero,
            };
            // Enough cells to cover the view at this depth, with room for the camera's lean.
            Vector2 half = LayerHalf(L.z) * 1.3f;
            L.nx = Mathf.CeilToInt(half.x * 2f / s) + 2;
            L.ny = Mathf.CeilToInt(half.y * 2f / s) + 2;
            int n = L.nx * L.ny;
            L.cloud = new SpriteRenderer[n];
            L.core = new SpriteRenderer[n];
            L.bondX = new SpriteRenderer[n];
            L.bondY = new SpriteRenderer[n];
            const int order = -96;   // all layers share it: within one order, farther sprites draw first
            for (int i = 0; i < n; i++)
            {
                L.bondX[i] = BgSprite(root, "BondX", ProcSprites.Pixel, Color.clear, order - 1);
                L.bondY[i] = BgSprite(root, "BondY", ProcSprites.Pixel, Color.clear, order - 1);
                L.cloud[i] = BgSprite(root, "Cloud", ProcSprites.Glow, Color.clear, order);
                L.core[i] = BgSprite(root, "Nucleus", ProcSprites.Glow, Color.clear, order + 1);
                L.cloud[i].transform.localScale = Vector3.one * 2.6f;
                L.core[i].transform.localScale = Vector3.one * 0.55f;
            }
            lattice[l] = L;
        }
    }

    void BuildFoam()
    {
        var root = new GameObject("QuantumFoam").transform;
        root.SetParent(bgRoot, false);
        foam = new FoamPair[Mathf.Max(0, foamPairs)];
        for (int i = 0; i < foam.Length; i++)
        {
            var f = new FoamPair
            {
                link = BgSprite(root, "Link", ProcSprites.Pixel, Color.clear, -82),
                a = BgSprite(root, "Particle", ProcSprites.Glow, Color.clear, -81),
                b = BgSprite(root, "Antiparticle", ProcSprites.Glow, Color.clear, -81),
                flash = BgSprite(root, "Annihilation", ProcSprites.Glow, Color.clear, -80),
                wait = Random.Range(0f, 2.5f),   // they start staggered
            };
            foam[i] = f;
        }
    }

    static SpriteRenderer BgSprite(Transform parent, string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.receiveShadows = false;
        return sr;
    }

    /// <summary>Half the visible size of the layer at depth z (+ = behind the plane), from where the camera is.</summary>
    Vector2 LayerHalf(float z)
    {
        float k = Mathf.Max(0.02f, camDistance + z - camTravel) / Mathf.Max(0.01f, camDistance);
        return HalfExtents * k;
    }

    /// <summary>Where the camera's view axis crosses depth z.</summary>
    Vector2 LayerCenter(float z)
    {
        if (cam == null) return viewCenter;
        Vector3 p = cam.transform.position, f = cam.transform.forward;
        if (Mathf.Abs(f.z) < 1e-4f) return p;
        return p + f * ((z - p.z) / f.z);
    }

    /// <summary>
    /// The view jumps by 'dz' along its travel to a place that looks the same (GameManager.Sector):
    /// the near motes and the foam go with it, and its speed isn't counted as motion.
    /// </summary>
    void RebaseTravel(float dz)
    {
        camTravel += dz;
        if (motes != null)
            foreach (var m in motes) m.t.position += new Vector3(0f, 0f, dz);
        if (foam != null)
            foreach (var f in foam)
            {
                f.at.z += dz;
                foreach (var sr in new[] { f.a, f.b, f.link, f.flash }) sr.transform.position += new Vector3(0f, 0f, dz);
            }
    }

    // ------------------------------------------------------------------ update

    void UpdateBackground(float udt)
    {
        // The gradient stays fixed to the screen, far behind everything (wherever the view travels).
        if (bgGradient != null)
        {
            float z = 150f + camTravel;
            Vector2 h = LayerHalf(z);
            Vector2 c = LayerCenter(z);
            bgGradient.position = new Vector3(c.x, c.y, z);
            bgGradient.localScale = new Vector3(h.x * 2f + 8f, h.y * 2f + 8f, 1f);
        }
        float t = GameTime.UnscaledTime;
        UpdateLattice(t);
        UpdateFoam(udt);
        UpdateMotes(udt);
    }

    void UpdateLattice(float t)
    {
        if (lattice == null) return;
        float s = Mathf.Max(1f, latticeSpacing);
        int count = lattice.Length;
        // Travelling (a breach, a new sector flying in): the layers stay where they are in the world
        // and the view moves through them; a layer it passes goes round to the back (the lattice
        // is endless in depth). The nearer the view comes, the closer layers may get before going
        // round; each fades in at the back and out right in front of the camera; at speed its atoms
        // stretch into streaks. At rest (no travel) the layers sit exactly as they were built.
        float camZ = -camDistance + camTravel;
        float w = Mathf.Clamp01(Mathf.Abs(camTravel) / Mathf.Max(0.01f, camDistance));
        float zMin = camZ + Mathf.Lerp(latticeNear + camDistance, 1.5f, w);
        float period = count * s;
        float speed = Mathf.Abs(camTravelSpeed);
        Vector3 camPos = cam != null ? cam.transform.position : new Vector3(viewCenter.x, viewCenter.y, camZ);
        for (int l = 0; l < count; l++)
        {
            var L = lattice[l];
            float fade = L.fade;
            if (camTravel == 0f)
            {
                L.z = latticeNear + l * s;
                L.offset = (l % 2 == 1) ? new Vector2(s * 0.5f, s * 0.5f) : Vector2.zero;
            }
            else
            {
                L.z = zMin + Mathf.Repeat(latticeNear + l * s - zMin, period);
                int idx = Mathf.RoundToInt((L.z - latticeNear) / s);   // body-centered: every other layer is shifted
                L.offset = (idx & 1) == 1 ? new Vector2(s * 0.5f, s * 0.5f) : Vector2.zero;
                float depthFade = Mathf.Lerp(1f, 0.28f, Mathf.Clamp01((L.z - zMin) / Mathf.Max(0.01f, (count - 1) * s)));
                float edges = Mathf.Clamp01((L.z - zMin) / (s * 0.6f)) * Mathf.Clamp01((zMin + period - L.z) / (s * 0.6f));
                fade = Mathf.Lerp(L.fade, depthFade * edges, w);
            }

            // The grid of cells round where the view crosses this layer, snapped to the lattice.
            Vector2 c = LayerCenter(L.z) - L.offset;
            float x0 = (Mathf.Floor(c.x / s) - L.nx / 2) * s + L.offset.x;
            float y0 = (Mathf.Floor(c.y / s) - L.ny / 2) * s + L.offset.y;
            float k = (camDistance + L.z - camTravel) / Mathf.Max(0.01f, camDistance);   // how much farther than the plane is
            float bondW = 0.035f * k;                                                  // bonds look equally thin at every depth
            if (L.coreT == null) CacheLayer(L);
            // Only the atoms' jiggle and the clouds' breathing change every frame. The sites, their
            // rhythm and the bonds' places change when the grid snaps a cell over; the cores' and
            // bonds' colors and the bonds' size only with the settings they come from.
            bool moved = !L.placed || x0 != L.lastX0 || y0 != L.lastY0 || s != L.lastSpacing || L.z != L.lastZ || L.offset != L.lastOffset;
            bool restyle = !L.placed || s != L.lastSpacing || bondW != L.lastBondW || backgroundOpacity != L.lastOpacity || fade != L.lastFade;
            Color coreColor = WithA(LatticeCore, 0.55f * fade * backgroundOpacity);
            Color bondColor = WithA(LatticeBond, 0.07f * fade * backgroundOpacity);
            bool streak = speed > 1f;
            for (int j = 0; j < L.ny; j++)
                for (int i = 0; i < L.nx; i++)
                {
                    int n = j * L.nx + i;
                    if (moved)
                    {
                        var p = new Vector3(x0 + i * s, y0 + j * s, L.z);
                        // World-fixed cell index, so each atom keeps its own rhythm as the grid scrolls.
                        int cx = Mathf.RoundToInt((p.x - L.offset.x) / s), cy = Mathf.RoundToInt((p.y - L.offset.y) / s);
                        L.site[n] = p;
                        L.phase[n] = (cx * 12.9898f + cy * 78.233f) % 100f;
                        // Bonds to the neighbors on the right and above.
                        L.bondXT[n].position = p + new Vector3(s * 0.5f, 0f, 0f);
                        L.bondYT[n].position = p + new Vector3(0f, s * 0.5f, 0f);
                    }
                    Vector3 site = L.site[n];
                    float ph = L.phase[n];
                    // Thermal motion: each atom jiggles a little about its site.
                    Vector3 jig = new Vector3(Mathf.Sin(t * 1.7f + ph), Mathf.Cos(t * 1.3f + ph * 1.3f), 0f) * 0.12f;
                    L.coreT[n].position = site + jig;
                    L.cloudT[n].position = site + jig * 0.6f;
                    float breathe = 0.85f + 0.15f * Mathf.Sin(t * 0.9f + ph);
                    L.cloud[n].color = WithA(LatticeCloud, 0.085f * fade * breathe * backgroundOpacity);
                    if (streak)
                    {
                        // Flying through: each atom smears along its path across the view (out from
                        // the middle), longer the faster and the nearer it is.
                        Vector2 d = (Vector2)site - (Vector2)camPos;
                        float dz = Mathf.Max(0.5f, site.z - camPos.z);
                        float len = Mathf.Min(14f, d.magnitude * speed * (1f / 30f) / dz);
                        Quaternion along = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
                        L.coreT[n].rotation = along;
                        L.coreT[n].localScale = new Vector3(0.55f, 0.55f + len, 1f);
                        L.cloudT[n].rotation = along;
                        L.cloudT[n].localScale = new Vector3(2.6f, 2.6f + len * 0.5f, 1f);
                    }
                    else if (L.streaked)
                    {
                        L.coreT[n].rotation = Quaternion.identity;
                        L.coreT[n].localScale = Vector3.one * 0.55f;
                        L.cloudT[n].rotation = Quaternion.identity;
                        L.cloudT[n].localScale = Vector3.one * 2.6f;
                    }
                    if (restyle)
                    {
                        L.core[n].color = coreColor;
                        L.bondXT[n].localScale = new Vector3(s - 1.2f, bondW, 1f);
                        L.bondX[n].color = bondColor;
                        L.bondYT[n].localScale = new Vector3(bondW, s - 1.2f, 1f);
                        L.bondY[n].color = bondColor;
                    }
                }
            L.placed = true;
            L.streaked = streak;
            L.lastX0 = x0; L.lastY0 = y0; L.lastSpacing = s; L.lastBondW = bondW; L.lastOpacity = backgroundOpacity;
            L.lastZ = L.z; L.lastOffset = L.offset; L.lastFade = fade;
        }
    }

    void UpdateFoam(float udt)
    {
        if (foam == null) return;
        foreach (var f in foam)
        {
            if (f.wait > 0f)
            {
                f.wait -= udt;
                if (f.wait <= 0f) SpawnFoam(f);
                else continue;
            }
            f.age += udt;
            float k = f.age / f.life;
            if (k < 1f)
            {
                // Out and back: they part quickly, slow, and fall back together.
                float sep = Mathf.Pow(Mathf.Sin(Mathf.PI * k), 0.7f) * f.reach;
                Vector3 off = (Vector3)(f.dir * sep * 0.5f);
                float a = Mathf.Clamp01(k / 0.12f) * 0.75f * backgroundOpacity;
                f.a.transform.position = f.at + off;
                f.b.transform.position = f.at - off;
                f.a.transform.localScale = f.b.transform.localScale = Vector3.one * f.size;
                f.a.color = WithA(FoamMatter, a);
                f.b.color = WithA(FoamAntimatter, a);
                // A faint thread between them (they're one pair).
                var lt = f.link.transform;
                lt.position = f.at;
                lt.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(f.dir.y, f.dir.x) * Mathf.Rad2Deg);
                lt.localScale = new Vector3(Mathf.Max(0.001f, sep), 0.025f, 1f);
                f.link.color = new Color(0.85f, 0.75f, 1f, 0.18f * a);
                f.flash.color = Color.clear;
            }
            else
            {
                // Annihilation: a tiny white flash where they met.
                float q = Mathf.Clamp01((f.age - f.life) / 0.3f);
                f.a.color = f.b.color = f.link.color = Color.clear;
                f.flash.transform.position = f.at;
                f.flash.transform.localScale = Vector3.one * f.size * Mathf.Lerp(1.5f, 4f, q);
                f.flash.color = new Color(1f, 0.97f, 0.92f, 0.6f * (1f - q) * (1f - q) * backgroundOpacity);
                if (q >= 1f)
                {
                    f.flash.color = Color.clear;
                    f.wait = Random.Range(0.1f, 1.6f);
                }
            }
        }
    }

    void SpawnFoam(FoamPair f)
    {
        float z = Random.Range(1.5f, 7f) + Mathf.Max(0f, camTravel);   // (ahead of the view when it has travelled)
        Vector2 half = LayerHalf(z);
        Vector2 at = LayerCenter(z) + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
        f.at = new Vector3(at.x, at.y, z);
        f.dir = Random.insideUnitCircle.normalized;
        f.age = 0f;
        f.life = Random.Range(0.9f, 2f);
        f.reach = Random.Range(0.3f, 0.75f);
        f.size = Random.Range(0.14f, 0.24f);
    }

    void UpdateMotes(float udt)
    {
        if (motes == null) return;
        for (int i = 0; i < motes.Length; i++)
        {
            var m = motes[i];
            Vector3 p = m.t.position + (Vector3)(m.vel * udt);
            float big = m.t.localScale.x * 0.5f;
            Vector2 half = LayerHalf(p.z) + Vector2.one * (0.5f + big);
            Vector2 r = (Vector2)p - LayerCenter(p.z);
            if (r.x > half.x) p.x -= half.x * 2f; else if (r.x < -half.x) p.x += half.x * 2f;
            if (r.y > half.y) p.y -= half.y * 2f; else if (r.y < -half.y) p.y += half.y * 2f;
            // The view travelling through them: passed ones go round in front again (and back).
            float ahead = p.z - (-camDistance + camTravel);
            if (ahead < 1f) p.z += 8f; else if (ahead > camDistance + 1f) p.z -= 8f;
            m.t.position = p;
        }
    }

    static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);
}
