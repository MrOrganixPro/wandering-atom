using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The alkali metal's thrown electron: flies to the aimed point destroying enemies and pushing
/// dust and black holes along its path, explodes there, then flies home harmlessly and rejoins
/// the atom. It still counts as the atom's while out (PendulumController.HeldOut).
/// </summary>
public class AlkaliShot : MonoBehaviour
{
    public static AlkaliShot Current { get; private set; }
    public static bool Out => Current != null;

    GameManager gm;
    Vector2 pos, target, dir;
    bool returning, finished;
    float speed;
    readonly HashSet<Hazard> shoved = new HashSet<Hazard>();
    static Material trailMaterial;

    public static void Launch(Vector2 from, Vector2 to, GameManager gm)
    {
        ReturnAll();
        var go = new GameObject("AlkaliShot");
        var s = go.AddComponent<AlkaliShot>();
        s.gm = gm;
        s.pos = from;
        s.target = to;
        Vector2 d = to - from;
        s.dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right;
        go.transform.position = from;
        Color c = GameManager.AlkaliColor;
        Sprite(go.transform, ProcSprites.Glow, new Color(c.r, c.g, c.b, 0.6f), 41, 1.1f);
        Skin3D.Add(Sprite(go.transform, ProcSprites.Electron, c, 42, 0.42f));
        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.18f;
        trail.widthMultiplier = 0.28f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trailMaterial = RuntimeMaterials.SpritesDefault;
        trail.sharedMaterial = trailMaterial;
        trail.startColor = new Color(c.r, c.g, c.b, 0.8f);
        trail.endColor = new Color(c.r, c.g, c.b, 0f);
        trail.sortingOrder = 40;
        Current = s;
    }

    static SpriteRenderer Sprite(Transform parent, Sprite sprite, Color c, int order, float scale)
    {
        var go = new GameObject("Sprite");
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = c;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>Level over, death, a new run: it rejoins the atom at once.</summary>
    public static void ReturnAll()
    {
        if (Current != null) Current.Finish();
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var pc = PendulumController.Instance;
        if (!returning)
        {
            Vector2 next = Vector2.MoveTowards(pos, target, gm.alkaliThrowSpeed * dt);
            HitAlong(pos, next);
            pos = next;
            if ((pos - target).sqrMagnitude < 1e-4f)
            {
                Explode();
                returning = true;
                speed = 4f;
            }
        }
        else
        {
            if (pc == null || !pc.IsAlive) { Finish(); return; }
            speed = Mathf.Min(speed + 70f * dt, 34f);
            Vector2 home = pc.PivotPosition;
            Vector2 back = Vector2.MoveTowards(pos, home, speed * dt);
            if (Lab.Has(LabPerk.AlkaliBoomerang)) VaporizeAlong(pos, back);   // Lab Boomerang: deadly on the way back too
            pos = back;
            if ((pos - home).sqrMagnitude < 0.3f * 0.3f) { Finish(); return; }
        }
        transform.position = pos;
    }

    void VaporizeAlong(Vector2 a, Vector2 b)
    {
        Color c = GameManager.AlkaliColor;
        for (int i = EnemyMover.All.Count - 1; i >= 0; i--)
        {
            var e = EnemyMover.All[i];
            if (e == null || e.IsDead) continue;
            if (SegmentDistance(e.Position, a, b) <= gm.AlkaliPathRadius + e.radius) e.Vaporize(c);
        }
    }

    void HitAlong(Vector2 a, Vector2 b)
    {
        Color c = GameManager.AlkaliColor;
        VaporizeAlong(a, b);
        foreach (var h in Hazard.All)
        {
            if (h == null || shoved.Contains(h)) continue;
            if (SegmentDistance(h.transform.position, a, b) > gm.AlkaliPathRadius + h.radius) continue;
            shoved.Add(h);
            h.Shove(dir, gm.alkaliHazardPush * 0.6f);
            ParticleBursts.Burst(h.transform.position, c, 14, 6f, 0.25f, 0.45f);
        }
    }

    void Explode()
    {
        Color c = GameManager.AlkaliColor;
        float r = gm.AlkaliBlastRadius;
        for (int i = EnemyMover.All.Count - 1; i >= 0; i--)
        {
            var e = EnemyMover.All[i];
            if (e == null || e.IsDead) continue;
            if (Vector2.Distance(e.Position, pos) <= r + e.radius) e.Vaporize(c);
        }
        foreach (var h in Hazard.All)
        {
            if (h == null) continue;
            Vector2 d = (Vector2)h.transform.position - pos;
            if (d.magnitude > r + h.radius) continue;
            Vector2 away = d.sqrMagnitude > 1e-4f ? d.normalized : dir;
            h.Shove(away, gm.alkaliHazardPush);
        }
        var atom = PendulumController.Instance;   // a blast at point-blank range: a rocket jump
        if (atom != null) atom.BlastPush(pos, r, gm.alkaliSelfPush);
        ShockRing.Spawn(pos, r, c);
        ParticleBursts.Burst(pos, c, 36, 9f, 0.3f, 0.55f);
        ParticleBursts.Burst(pos, Color.white, 14, 6f, 0.2f, 0.35f);
        Sfx.Play("explode", 0.5f);
        gm.AddShake(0.3f);
        if (Lab.Has(LabPerk.AlkaliViolent)) AlkaliFire.Spawn(pos, r, gm.alkaliFireTime);   // Lab Violent Reaction
    }

    static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        if (Current == this) Current = null;
        var pc = PendulumController.Instance;
        if (pc != null) pc.ReturnHeld();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }
}
