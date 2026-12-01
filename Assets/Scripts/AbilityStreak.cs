using UnityEngine;
using UnityEngine.InputSystem;

public class AbilityStreak : MonoBehaviour
{
    SpriteRenderer core, glow;
    Color color;
    float life, maxLife;

    public void Init(Vector2 a, Vector2 b, float w, Color c, float lifetime)
    {
        color = c;
        maxLife = life = Mathf.Max(0.05f, lifetime);
        Vector2 d = b - a;
        transform.position = (a + b) * 0.5f;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        float px = ProcSprites.Pixel != null ? ProcSprites.Pixel.bounds.size.x : 1f;
        glow = Make("Glow", ProcSprites.Pixel, 36, new Vector3(d.magnitude / px, w * 1.6f / px, 1f));
        core = Make("Core", ProcSprites.Pixel, 37, new Vector3(d.magnitude / px, w * 0.55f / px, 1f));
        Apply(1f);
    }

    SpriteRenderer Make(string name, Sprite s, int order, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localScale = scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    void Apply(float k)
    {
        glow.color = new Color(color.r, color.g, color.b, 0.35f * k);
        core.color = new Color(1f, 1f, 1f, 0.85f * k * k);
        float s = Mathf.Lerp(0.4f, 1f, k);   // the ray narrows as it fades
        transform.localScale = new Vector3(1f, s, 1f);
    }

    void Update()
    {
        life -= Time.deltaTime;
        if (life <= 0f) { Destroy(gameObject); return; }
        Apply(life / maxLife);
    }
}
