using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>World-space previews for the Excited Atom's abilities, and their afterglow streaks.</summary>
public class AbilityAim : MonoBehaviour
{
    LineRenderer path, edgeA, edgeB;
    SpriteRenderer fill, ghost, ghostRing, rangeRing;
    static Material Mat => RuntimeMaterials.SpritesDefault;

    public static AbilityAim Create()
    {
        var go = new GameObject("AbilityAim");
        var a = go.AddComponent<AbilityAim>();
        a.path = a.Line("Path", 0.06f, 40);
        a.edgeA = a.Line("EdgeA", 0.05f, 40);
        a.edgeB = a.Line("EdgeB", 0.05f, 40);
        a.fill = a.Sprite("Fill", ProcSprites.Pixel, 38);
        a.ghost = a.Sprite("Ghost", ProcSprites.Glow, 39);
        a.ghostRing = a.Sprite("GhostRing", ProcSprites.Ring, 39);
        a.rangeRing = a.Sprite("RangeRing", ProcSprites.Ring, 37);   // the throw's reach, round its electron
        a.Hide();
        return a;
    }

    LineRenderer Line(string name, float width, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = Mat;
        lr.positionCount = 2;
        lr.widthMultiplier = width;
        lr.numCapVertices = 3;
        lr.sortingOrder = order;
        return lr;
    }

    SpriteRenderer Sprite(string name, Sprite s, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    public void Hide() => gameObject.SetActive(false);

    static void SetLine(LineRenderer lr, Vector2 a, Vector2 b, Color c)
    {
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startColor = c;
        lr.endColor = new Color(c.r, c.g, c.b, c.a * 0.35f);
    }

    /// <summary>Dash: a pulsing line to the landing spot, with a ghost of the atom there.</summary>
    public void ShowDash(Vector2 from, Vector2 to, int electrons, Color c)
    {
        gameObject.SetActive(true);
        float pulse = 0.6f + 0.4f * Mathf.Sin(GameTime.UnscaledTime * 8f);
        SetLine(path, from, to, new Color(c.r, c.g, c.b, 0.8f * pulse));
        edgeA.enabled = edgeB.enabled = fill.enabled = rangeRing.enabled = false;
        ghost.enabled = ghostRing.enabled = true;
        ghost.transform.position = to;
        ghost.transform.localScale = Vector3.one * 1.6f;
        ghost.color = new Color(c.r, c.g, c.b, 0.35f * pulse);
        ghostRing.transform.position = to;
        ghostRing.transform.localScale = Vector3.one * (1.2f + 0.15f * pulse);
        ghostRing.color = new Color(1f, 1f, 1f, 0.6f * pulse);
    }

    /// <summary>
    /// Alkali throw: a line from the electron being thrown to the aimed point, the blast circle
    /// there, and a faint ring round that electron showing how far it can go.
    /// </summary>
    public void ShowThrow(Vector2 from, Vector2 to, float range, float blastRadius, Color c)
    {
        gameObject.SetActive(true);
        float pulse = 0.6f + 0.4f * Mathf.Sin(GameTime.UnscaledTime * 8f);
        SetLine(path, from, to, new Color(c.r, c.g, c.b, 0.8f * pulse));
        edgeA.enabled = edgeB.enabled = fill.enabled = false;
        ghost.enabled = ghostRing.enabled = rangeRing.enabled = true;
        rangeRing.transform.position = from;
        rangeRing.transform.localScale = Vector3.one * range / ProcSprites.RingRadius;
        rangeRing.color = new Color(c.r, c.g, c.b, 0.22f + 0.08f * pulse);
        ghost.transform.position = to;
        ghost.transform.localScale = Vector3.one * blastRadius * 1.4f;
        ghost.color = new Color(c.r, c.g, c.b, 0.18f * pulse);
        ghostRing.transform.position = to;
        ghostRing.transform.localScale = Vector3.one * blastRadius / ProcSprites.RingRadius;
        ghostRing.color = new Color(c.r, c.g, c.b, 0.7f * pulse);
    }

    /// <summary>Blast: the band the ray will sweep, to the edge of the screen.</summary>
    public void ShowBlast(Vector2 origin, Vector2 dir, float length, float width, Color c)
    {
        gameObject.SetActive(true);
        float pulse = 0.6f + 0.4f * Mathf.Sin(GameTime.UnscaledTime * 8f);
        Vector2 side = new Vector2(-dir.y, dir.x) * width * 0.5f;
        Vector2 end = origin + dir * length;
        edgeA.enabled = edgeB.enabled = fill.enabled = true;
        ghost.enabled = ghostRing.enabled = rangeRing.enabled = false;
        SetLine(edgeA, origin + side, end + side, new Color(c.r, c.g, c.b, 0.75f * pulse));
        SetLine(edgeB, origin - side, end - side, new Color(c.r, c.g, c.b, 0.75f * pulse));
        SetLine(path, origin, end, new Color(1f, 1f, 1f, 0.35f * pulse));
        fill.transform.position = origin + dir * length * 0.5f;
        fill.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        fill.transform.localScale = new Vector3(length / PixelWorldSize, width / PixelWorldSize, 1f);
        fill.color = new Color(c.r, c.g, c.b, 0.14f + 0.06f * pulse);
    }

    static float PixelWorldSize => ProcSprites.Pixel != null ? ProcSprites.Pixel.bounds.size.x : 1f;

    /// <summary>A bright band from a to b that fades out over 'life' seconds (the dash trail, the blast ray).</summary>
    public static void Streak(Vector2 a, Vector2 b, float width, Color c, float life)
    {
        var go = new GameObject("AbilityStreak");
        var s = go.AddComponent<AbilityStreak>();
        s.Init(a, b, width, c, life);
    }
}
