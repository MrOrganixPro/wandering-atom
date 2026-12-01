using UnityEngine;

/// <summary>
/// The 2.5D view. The game still plays on the flat plane z = 0; a perspective camera looks
/// straight at it from -z (leaning a little toward the atom's motion), and things can sit in
/// front of or behind the plane for depth. These helpers map between the screen, the play plane
/// and depth, wherever the camera is pointing.
/// </summary>
public static class View25D
{
    /// <summary>Vertical field of view of the game camera (degrees).</summary>
    public const float FieldOfView = 38f;

    /// <summary>Set by GameManager; Camera.main otherwise.</summary>
    public static Camera Cam;

    static Camera C => Cam != null ? Cam : Camera.main;

    /// <summary>The camera's distance from the plane for a view 'halfHeight' units tall (each way).</summary>
    public static float DistanceFor(float halfHeight) => halfHeight / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);

    /// <summary>Half the visible height of the plane, for a camera 'distance' away.</summary>
    public static float HalfHeightAt(float distance) => distance * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);

    /// <summary>
    /// Where to put something at depth z (positive = behind the plane) so it shows exactly where
    /// plane point 'xy' does: on the camera's ray through it.
    /// </summary>
    public static Vector3 AtDepth(Vector2 xy, float z)
    {
        Camera cam = C;
        if (cam == null || cam.orthographic) return new Vector3(xy.x, xy.y, z);
        Vector3 c = cam.transform.position;
        if (Mathf.Abs(c.z) < 1e-3f) return new Vector3(xy.x, xy.y, z);
        float s = (z - c.z) / -c.z;
        return new Vector3(c.x + (xy.x - c.x) * s, c.y + (xy.y - c.y) * s, z);
    }

    /// <summary>
    /// Where to put something at depth z so it shows exactly where the 3D point 'p' does (on the
    /// camera's ray through it). For p on the plane (p.z = 0) this is AtDepth.
    /// </summary>
    public static Vector3 AlongRay(Vector3 p, float z)
    {
        Camera cam = C;
        if (cam == null || cam.orthographic) return new Vector3(p.x, p.y, z);
        Vector3 c = cam.transform.position;
        float dz = p.z - c.z;
        if (Mathf.Abs(dz) < 1e-3f) return new Vector3(p.x, p.y, z);
        float s = (z - c.z) / dz;
        return new Vector3(c.x + (p.x - c.x) * s, c.y + (p.y - c.y) * s, z);
    }

    /// <summary>The play-plane point under a screen position.</summary>
    public static Vector2 ScreenToPlane(Vector2 screen)
    {
        Camera cam = C;
        if (cam == null) return screen;
        Ray r = cam.ScreenPointToRay(screen);
        if (Mathf.Abs(r.direction.z) < 1e-5f) return r.origin;
        float t = -r.origin.z / r.direction.z;
        return r.origin + r.direction * t;
    }

    static int extentsFrame = -1;
    static Vector2 extentsCenter, extents;

    /// <summary>Play mode starts without a domain reload: statics outlive a Play session (see ProcMeshes).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay()
    {
        Cam = null;
        extentsFrame = -1;
    }

    /// <summary>
    /// Half the visible play plane round 'center': the farthest of the four screen corners from
    /// it on each axis (cached for the frame).
    /// </summary>
    public static Vector2 PlaneHalfExtents(Vector2 center)
    {
        Camera cam = C;
        if (cam == null) return new Vector2(9.8f, 5.5f);
        if (extentsFrame == Time.frameCount && extentsCenter == center) return extents;
        Vector2 half = Vector2.zero;
        for (int i = 0; i < 4; i++)
        {
            Ray r = cam.ViewportPointToRay(new Vector3(i & 1, i >> 1, 0f));
            if (r.direction.z <= 1e-4f) continue;
            Vector2 p = r.origin + r.direction * (-r.origin.z / r.direction.z);
            half = Vector2.Max(half, new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)));
        }
        if (half.x <= 0f || half.y <= 0f)
        {
            float h = HalfHeightAt(Mathf.Abs(cam.transform.position.z));
            half = new Vector2(h * cam.aspect, h);
        }
        extentsFrame = Time.frameCount;
        extentsCenter = center;
        extents = half;
        return half;
    }

    /// <summary>World units on the play plane per screen pixel (at the center of the view).</summary>
    public static float PlaneUnitsPerPixel
    {
        get
        {
            Camera cam = C;
            if (cam == null || Screen.height <= 0) return 0.01f;
            if (cam.orthographic) return 2f * cam.orthographicSize / Screen.height;
            float dist = Mathf.Abs(cam.transform.position.z);
            return 2f * HalfHeightAt(dist) / Screen.height;
        }
    }
}
