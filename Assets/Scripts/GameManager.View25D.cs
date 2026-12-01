using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// The 2.5D view: a perspective camera looking straight at the play plane and leaning a few
/// degrees toward where the atom is flying; and the lights and bloom for the 3D bodies.
/// (The background is in GameManager.Background.cs.)
/// </summary>
public partial class GameManager
{
    [Header("2.5D View")]
    [Tooltip("Camera lean, in degrees per unit/second of the atom's speed.")]
    public float cameraLean = 0.9f;
    [Tooltip("Most the camera leans (degrees).")]
    public float cameraMaxLean = 6f;
    public float cameraLeanSmoothTime = 0.6f;

    const float CoreLightIntensity = 1.2f;   // the nucleus's own light (a little under what makes it glare)
    float camDistance = 19f;
    float camTravel, camTravelSpeed;   // the breach's view travel (world z, + = forward) and its speed (real time)

    /// <summary>How far the camera rests from the play plane (it travels away from there in a breach).</summary>
    public float CameraRestDistance => camDistance;
    Vector2 lean, leanVel;
    Light keyLight, coreLight;
    VolumeProfile postProfile;   // made in SetupView, freed in OnDestroy

    // ------------------------------------------------------------------ setup

    void SetupView()
    {
        if (cam == null) return;
        View25D.Cam = cam;
        cam.orthographic = false;
        cam.fieldOfView = View25D.FieldOfView;
        camDistance = View25D.DistanceFor(cameraSize);   // the plane shows as much as the old orthographic view
        camZ = -camDistance;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = backgroundEdge;
        cam.transform.SetPositionAndRotation(new Vector3(viewCenter.x, viewCenter.y, camZ), Quaternion.identity);

        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null)
        {
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = false;
        }

        // Light: a key from the upper left, on the camera's side; a cool ambient fill; and the
        // nucleus's own warm light on its electrons.
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.24f, 0.26f, 0.36f);
        keyLight = new GameObject("KeyLight").AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(1f, 0.96f, 0.9f);
        keyLight.intensity = 1.15f;
        keyLight.shadows = LightShadows.None;
        keyLight.transform.rotation = Quaternion.LookRotation(new Vector3(0.5f, -0.55f, 0.67f));
        coreLight = new GameObject("CoreLight").AddComponent<Light>();
        coreLight.type = LightType.Point;
        coreLight.color = new Color(1f, 0.85f, 0.65f);
        coreLight.range = 4.5f;
        coreLight.intensity = CoreLightIntensity;   // lights its electrons warmly without blowing the nucleus out to white
        coreLight.shadows = LightShadows.None;

        // Post: bloom makes the emissive bodies and glows shine; a soft vignette frames the depth.
        var vgo = new GameObject("PostFX");
        var vol = vgo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        var profile = postProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.85f);
        bloom.intensity.Override(0.9f);
        bloom.scatter.Override(0.68f);
        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.26f);
        vig.smoothness.Override(0.5f);
        vol.sharedProfile = profile;
    }

    // ------------------------------------------------------------------ camera

    void UpdateCamera(float udt)
    {
        if (pendulum != null && udt > 0f)
        {
            Vector2 target = pendulum.PivotPosition + pendulum.PivotVelocity * cameraLookAhead;
            viewCenter = Vector2.SmoothDamp(viewCenter, target, ref viewVel, cameraSmoothTime, Mathf.Infinity, udt);
            // Lean toward the motion (only while playing; menus sit square).
            Vector2 want = state == State.Playing ? Vector2.ClampMagnitude(pendulum.PivotVelocity * cameraLean, cameraMaxLean) : Vector2.zero;
            lean = Vector2.SmoothDamp(lean, want, ref leanVel, cameraLeanSmoothTime, Mathf.Infinity, udt);
        }
        if (coreLight != null && pendulum != null)
        {
            // Rides with the atom when it lifts out of the plane, and burns brighter while it charges.
            coreLight.transform.position = new Vector3(pendulum.PivotPosition.x, pendulum.PivotPosition.y, -1.3f + pendulum.BreachDepth);
            coreLight.intensity = CoreLightIntensity + 1.6f * pendulum.BreachCharge;
        }
        // Breaking into the next sector: the view travels with the atom (PendulumController.Breach).
        float travel = pendulum != null ? pendulum.ViewTravel : 0f;
        camTravelSpeed = udt > 0f ? (travel - camTravel) / udt : 0f;
        camTravel = travel;
        if (cam == null) return;
        shake = Mathf.MoveTowards(shake, 0f, udt * 2.5f);
        Vector2 off = shake > 0f ? Random.insideUnitCircle * shake * 0.35f : Vector2.zero;
        // On a sphere round the view center: looking at it from behind the motion.
        Vector3 dir = Quaternion.Euler(-lean.y, lean.x, 0f) * Vector3.forward;
        Vector3 look = new Vector3(viewCenter.x + off.x, viewCenter.y + off.y, 0f);
        cam.transform.SetPositionAndRotation(look - dir * camDistance + Vector3.forward * camTravel, Quaternion.LookRotation(dir, Vector3.up));
    }
}
