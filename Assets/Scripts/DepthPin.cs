using UnityEngine;

/// <summary>
/// Keeps a flat sprite a little in front of (or behind) its parent in depth while it still
/// shows exactly over the parent's center, wherever the parent is on screen. Without it, the
/// perspective camera slides anything off the plane away from the screen's center.
/// </summary>
[DefaultExecutionOrder(1000)]   // after the camera has moved
public class DepthPin : MonoBehaviour
{
    /// <summary>World z offset from the parent (+ = behind it, away from the camera).</summary>
    public float depth;

    public static DepthPin Add(Component c, float depth)
    {
        var p = c.gameObject.AddComponent<DepthPin>();
        p.depth = depth;
        p.LateUpdate();
        return p;
    }

    void LateUpdate()
    {
        Transform parent = transform.parent;
        if (parent == null) return;
        Vector3 p = parent.position;
        transform.position = View25D.AtDepth(p, p.z + depth);
    }
}
