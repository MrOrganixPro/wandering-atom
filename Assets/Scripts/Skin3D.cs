using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gives a world sprite a 3D body. The SpriteRenderer stays (all the game code keeps setting its
/// sprite, color, enabled and transform exactly as before) but stops drawing; a lit mesh from
/// ProcMeshes draws in its place, following it every frame: same size and facing, its color
/// (hit flashes, fades, blinks), and some of that color as glow for the bloom.
/// Sprites with no 3D version (glows, rings, icons) are left drawing as they were.
/// </summary>
[DefaultExecutionOrder(1000)]   // after everything that moves or recolors sprites
public class Skin3D : MonoBehaviour
{
    /// <summary>Extra depth (world z, + = behind the plane) the body sits at, still shown over its plane position.</summary>
    public float depth;
    /// <summary>Multiplies the shape's own glow.</summary>
    public float glowScale = 1f;

    SpriteRenderer src;
    Transform body;
    MeshFilter mf;
    MeshRenderer mr;
    Sprite shown;
    ProcMeshes.Info info;
    bool has;
    Vector3 tumbleAxis;
    float tumbleSpeed, tumblePhase;

    // What was last written to the renderers (a write that changes nothing is skipped: there are
    // a hundred or more of these, every frame). Compared exactly, so nothing drawn can differ.
    int forcedOff = -1, rendered = -1, lastOrder = int.MinValue;
    bool restingRotation;              // rotation already set to identity for a body that doesn't tumble
    Material lastMaterial;
    Texture lastTex;
    Color lastBase, lastEmission;
    bool blockSet;

    static MaterialPropertyBlock mpb;
    static Material opaque, faded;
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor"),
                        EmissionMap = Shader.PropertyToID("_EmissionMap"), EmissionColor = Shader.PropertyToID("_EmissionColor");

    /// <summary>Gives 'sr' a 3D body (once; returns the existing one if it has it).</summary>
    public static Skin3D Add(SpriteRenderer sr, float glowScale = 1f)
    {
        if (sr == null) return null;
        var s = sr.GetComponent<Skin3D>();
        if (s == null) s = sr.gameObject.AddComponent<Skin3D>();
        s.glowScale = glowScale;
        s.Sync();
        return s;
    }

    void Awake()
    {
        src = GetComponent<SpriteRenderer>();
        var go = new GameObject("Body3D");
        body = go.transform;
        body.SetParent(transform, false);
        mf = go.AddComponent<MeshFilter>();
        mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        tumbleAxis = Random.onUnitSphere;
        tumbleSpeed = Random.Range(25f, 60f) * (Random.value < 0.5f ? -1f : 1f);
        tumblePhase = Random.Range(0f, 360f);
    }

    void OnDestroy()
    {
        if (src != null) src.forceRenderingOff = false;
    }

    void LateUpdate() => Sync();

    void Sync()
    {
        if (src == null) return;
        if (src.sprite != shown)
        {
            shown = src.sprite;
            has = ProcMeshes.TryGet(shown, out info);
            mf.sharedMesh = has ? info.mesh : null;
            restingRotation = false;
        }
        if (forcedOff != (has ? 1 : 0)) { src.forceRenderingOff = has; forcedOff = has ? 1 : 0; }
        Color c = src.color;
        bool visible = has && src.enabled && c.a > 0.003f;
        if (rendered != (visible ? 1 : 0)) { mr.enabled = visible; rendered = visible ? 1 : 0; }
        if (!visible) return;

        // Same footprint as the sprite; as deep as it is wide (sprite scales leave z at 1).
        Vector3 ls = transform.lossyScale;
        float wide = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y)) * 0.5f;
        body.localScale = new Vector3(src.flipX ? -1f : 1f, src.flipY ? -1f : 1f, Mathf.Abs(ls.z) > 1e-5f ? wide / Mathf.Abs(ls.z) : 1f);
        if (info.tumble) body.localRotation = Quaternion.AngleAxis(tumblePhase + tumbleSpeed * Time.time, tumbleAxis);
        else if (!restingRotation) { body.localRotation = Quaternion.identity; restingRotation = true; }
        Vector3 p = transform.position;
        // (Off the plane, e.g. the atom lifting out of it to break into the next sector: along the ray through it.)
        body.position = depth == 0f ? p : p.z == 0f ? View25D.AtDepth(p, p.z + depth) : View25D.AlongRay(p, p.z + depth);

        EnsureMaterials();
        Material mat = c.a >= 0.99f ? opaque : faded;
        if (mat != lastMaterial) { mr.sharedMaterial = mat; lastMaterial = mat; }
        int order = src.sortingOrder;
        if (order != lastOrder) { mr.sortingOrder = order; lastOrder = order; }
        Texture tex = info.tex != null ? info.tex : info.textured && shown != null ? shown.texture : Texture2D.whiteTexture;
        float g = info.glow * glowScale;
        if (info.ownColors) c = OwnColorsTint(c, ref g);
        var emission = new Color(c.r * g, c.g * g, c.b * g, 1f);
        // The block only ever holds these four values, so it's rebuilt from scratch, and only when one changed.
        if (!blockSet || tex != lastTex || !c.Equals(lastBase) || !emission.Equals(lastEmission))
        {
            mpb ??= new MaterialPropertyBlock();
            mpb.Clear();
            mpb.SetTexture(BaseMap, tex);
            mpb.SetTexture(EmissionMap, tex);
            mpb.SetColor(BaseColor, c);
            mpb.SetColor(EmissionColor, emission);
            mr.SetPropertyBlock(mpb);
            lastTex = tex; lastBase = c; lastEmission = emission; blockSet = true;
        }
    }

    Color restTint;
    bool restTintSet;

    /// <summary>
    /// For a body with its own colors: the sprite's tint only dims it (a weakened enemy) or
    /// flashes it toward white (a hit), measured against the tint it first had.
    /// </summary>
    Color OwnColorsTint(Color c, ref float glow)
    {
        if (!restTintSet && c.a >= 0.99f) { restTint = c; restTintSet = true; }
        if (!restTintSet) return new Color(1f, 1f, 1f, c.a);
        float min0 = Mathf.Min(restTint.r, Mathf.Min(restTint.g, restTint.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        float flash = Mathf.Clamp01((min - min0) / Mathf.Max(0.01f, 1f - min0));
        float lum0 = restTint.grayscale, lum = c.grayscale;
        float dim = Mathf.Clamp01(lum / Mathf.Max(0.01f, lum0));
        glow += flash;
        Color k = Color.Lerp(new Color(dim, dim, dim), Color.white, flash);
        k.a = c.a;
        return k;
    }

    // ------------------------------------------------------------------ materials

    /// <summary>Play mode starts without a domain reload: drop materials left from the last session (see ProcMeshes).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay()
    {
        opaque = faded = null;
        mpb = null;
    }

    static void EnsureMaterials()
    {
        if (opaque != null && faded != null) return;
        opaque = MakeLit(false);
        faded = MakeLit(true);
    }

    /// <summary>The game's lit material: URP Simple Lit, glossy, emissive; 'transparent' for fading bodies.</summary>
    public static Material MakeLit(bool transparent)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(sh) { name = transparent ? "Body3D_Fade" : "Body3D" };
        m.SetColor("_SpecColor", new Color(0.35f, 0.35f, 0.35f));
        m.SetFloat("_Smoothness", 0.55f);
        m.EnableKeyword("_SPECULAR_COLOR");
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        return m;
    }
}
