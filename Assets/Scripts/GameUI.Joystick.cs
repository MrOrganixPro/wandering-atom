using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The steering joystick (bottom right; the input is TouchStick, read by PendulumController).
/// A dark glass hexagon whose corners wander slowly like the menu buttons', with a glowing
/// core-like knob that leans the way it's pushed. Resting, it waits faintly at its home spot;
/// grabbed, it jumps under the finger and brightens; let go, it glides home and the knob
/// springs back to the middle.
/// </summary>
public partial class GameUI
{
    VisualElement joyRoot, joyBase, joyKnob, joyKnobGlow, joyKnobCore;
    readonly Vector2[] joyHex = new Vector2[6];
    Vector2 joyBaseShown = new Vector2(float.NaN, 0f);   // where the base is drawn (panel px), easing to its target
    Vector2 joyKnobShown, joyKnobVel;                     // knob offset from the base centre (panel px), sprung
    float joyRadius = 90f;                                // the knob's reach (panel px), from TouchStick.Radius
    float joyFade, joyGrip;                               // shown at all (0..1); held (0..1)
    const float JoyKnobSize = 62f;

    void BuildJoystick()
    {
        joyRoot = Box(hud);
        joyRoot.style.position = Position.Absolute;
        joyRoot.style.left = joyRoot.style.top = 0;
        joyRoot.pickingMode = PickingMode.Ignore;   // input comes from the Input System (TouchStick)

        joyBase = Box(joyRoot);
        joyBase.style.position = Position.Absolute;
        joyBase.pickingMode = PickingMode.Ignore;
        joyBase.generateVisualContent += DrawJoystickBase;

        joyKnob = Box(joyRoot);
        joyKnob.style.position = Position.Absolute;
        joyKnob.style.width = joyKnob.style.height = JoyKnobSize;
        joyKnob.style.alignItems = Align.Center;
        joyKnob.style.justifyContent = Justify.Center;
        joyKnob.pickingMode = PickingMode.Ignore;
        joyKnobGlow = Icon(joyKnob, ProcSprites.Glow, JoyKnobSize * 2f, new Color(1f, 0.8f, 0.45f, 0.5f));
        joyKnobGlow.style.position = Position.Absolute;
        joyKnobGlow.style.left = joyKnobGlow.style.top = -JoyKnobSize * 0.5f;
        joyKnobCore = Icon(joyKnob, ProcSprites.Ball, JoyKnobSize * 0.62f, new Color(1f, 0.78f, 0.55f));
        foreach (var e in new[] { joyKnobGlow, joyKnobCore }) e.pickingMode = PickingMode.Ignore;
        Show(joyRoot, false);
    }

    void UpdateJoystick(GameManager.State st)
    {
        if (joyRoot == null) return;
        float dt = GameTime.UnscaledDeltaTime;
        bool on = st == GameManager.State.Playing && !gm.Teaching;
        joyFade = Mathf.MoveTowards(joyFade, on ? 1f : 0f, dt / (on ? 0.3f : 0.2f));
        Show(joyRoot, joyFade > 0f);
        if (joyFade <= 0f || root.panel == null) return;

        // Screen (origin bottom left) -> panel.
        Vector2 ToPanel(Vector2 s) => RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(s.x, Screen.height - s.y));
        Vector2 home = ToPanel(TouchStick.Home);
        joyRadius = Mathf.Max(20f, (ToPanel(TouchStick.Home + new Vector2(TouchStick.Radius, 0f)) - home).x);

        bool held = TouchStick.Active && st == GameManager.State.Playing;
        joyGrip = Mathf.MoveTowards(joyGrip, held ? 1f : 0f, dt / (held ? 0.08f : 0.25f));

        // The base: jumps under the finger when grabbed, glides home when let go.
        Vector2 target = held ? ToPanel(TouchStick.Base) : home;
        if (float.IsNaN(joyBaseShown.x)) joyBaseShown = home;
        joyBaseShown = held ? target : Vector2.Lerp(joyBaseShown, target, 1f - Mathf.Exp(-dt * 9f));

        // The knob: follows the finger exactly while held; springs back (a small wobble) when let go.
        if (held)
        {
            Vector2 k = ToPanel(TouchStick.Knob) - ToPanel(TouchStick.Base);
            joyKnobVel = (k - joyKnobShown) / Mathf.Max(1e-4f, dt);
            joyKnobShown = k;
        }
        else
        {
            joyKnobVel += (-joyKnobShown * 320f - joyKnobVel * 18f) * dt;
            joyKnobShown += joyKnobVel * dt;
        }

        float pad = 14f;
        float size = (joyRadius + pad) * 2f;
        joyBase.style.width = joyBase.style.height = size;
        joyBase.style.left = joyBaseShown.x - size * 0.5f;
        joyBase.style.top = joyBaseShown.y - size * 0.5f;
        joyBase.MarkDirtyRepaint();

        float push = Mathf.Clamp01(joyKnobShown.magnitude / joyRadius);
        float ks = 1f + 0.12f * joyGrip + 0.06f * push;
        joyKnob.style.left = joyBaseShown.x + joyKnobShown.x - JoyKnobSize * 0.5f;
        joyKnob.style.top = joyBaseShown.y + joyKnobShown.y - JoyKnobSize * 0.5f;
        joyKnob.style.scale = new Scale(new Vector3(ks, ks, 1f));
        joyKnobGlow.style.unityBackgroundImageTintColor = new Color(1f, 0.8f, 0.45f, 0.3f + 0.35f * joyGrip + 0.25f * push);

        // Resting: faint; on a run's first sector, until the player moves, it breathes to be noticed.
        float idle = 0.4f;
        if (controlsHintFade > 0f) idle += 0.35f * controlsHintFade * (0.5f + 0.5f * Mathf.Sin(GameTime.UnscaledTime * 4f));
        joyRoot.style.opacity = joyFade * Mathf.Lerp(idle, 1f, joyGrip);
    }

    /// <summary>The base: a drifting hexagon (glass and edge), the knob's reach, and a strand to the knob.</summary>
    void DrawJoystickBase(MeshGenerationContext mgc)
    {
        Rect r = joyBase.layout;
        if (float.IsNaN(r.width) || r.width < 8f) return;
        Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.5f);
        float R = joyRadius + 6f, t = GameTime.UnscaledTime, drift = HexDrift * 1.6f;
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f - 90f) * Mathf.Deg2Rad;   // pointed at the top and bottom
            float wob = Mathf.Sin(t * (0.7f + 0.13f * i) + i * 1.9f) * drift;
            float side = Mathf.Sin(t * (0.55f + 0.11f * i) + i * 3.1f) * drift * 0.6f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            joyHex[i] = c + dir * (R + wob) + new Vector2(-dir.y, dir.x) * side;
        }
        var p = mgc.painter2D;
        p.lineJoin = LineJoin.Miter;
        p.BeginPath();
        p.MoveTo(joyHex[0]);
        for (int i = 1; i < 6; i++) p.LineTo(joyHex[i]);
        p.ClosePath();
        p.fillColor = new Color(0.04f, 0.05f, 0.09f, 0.45f + 0.2f * joyGrip);
        p.Fill();
        p.strokeColor = Color.Lerp(new Color(1f, 1f, 1f, 0.45f), new Color(1f, 0.85f, 0.55f, 0.95f), joyGrip);
        p.lineWidth = 2f + joyGrip;
        p.Stroke();

        // The reach: a faint inner ring.
        p.BeginPath();
        p.Arc(c, joyRadius * 0.55f, 0f, 360f);
        p.strokeColor = new Color(1f, 1f, 1f, 0.08f + 0.08f * joyGrip);
        p.lineWidth = 1.5f;
        p.Stroke();

        // A strand from the middle to the knob, brighter the harder it's pushed.
        float push = Mathf.Clamp01(joyKnobShown.magnitude / Mathf.Max(1f, joyRadius));
        if (push > 0.05f)
        {
            p.BeginPath();
            p.MoveTo(c);
            p.LineTo(c + joyKnobShown);
            p.strokeColor = new Color(1f, 0.85f, 0.55f, 0.5f * push);
            p.lineWidth = 3f;
            p.lineCap = LineCap.Round;
            p.Stroke();
        }
    }
}
