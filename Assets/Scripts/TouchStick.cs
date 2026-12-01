using UnityEngine;

/// <summary>
/// The on-screen joystick that steers the atom (mouse and touch alike). It floats: a press
/// anywhere in the bottom-right zone puts its base under the finger, and the knob follows the
/// finger up to the base's rim. Released, it rests at its home spot (drawn faintly by GameUI).
/// Screen pixels throughout, origin bottom-left (as the Input System reports them).
/// Read and driven by PendulumController.ReadInput; drawn by GameUI.Joystick.
/// </summary>
public static class TouchStick
{
    /// <summary>A finger (or the mouse) is holding the stick.</summary>
    public static bool Active { get; private set; }
    /// <summary>Where the base sits and where the knob is (screen px).</summary>
    public static Vector2 Base { get; private set; }
    public static Vector2 Knob { get; private set; }
    /// <summary>The push: length 0..1 (full at the rim).</summary>
    public static Vector2 Value { get; private set; }
    /// <summary>-1 = the mouse; otherwise the touch id holding it.</summary>
    public static int Pointer { get; private set; } = -2;
    /// <summary>The stick was pushed at least once since the game started (its idle hint stops).</summary>
    public static bool EverUsed { get; private set; }

    /// <summary>How far the knob can go from the base (screen px).</summary>
    public static float Radius => Screen.height * 0.085f;

    /// <summary>Where the stick rests when no one holds it.</summary>
    public static Vector2 Home => new Vector2(Screen.width - Radius * 2.3f, Radius * 2.3f);

    /// <summary>A press here grabs the stick: the bottom-right part of the screen.</summary>
    public static bool InZone(Vector2 screen) => screen.x > Screen.width * 0.55f && screen.y < Screen.height * 0.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay()
    {
        Active = false;
        Pointer = -2;
        Value = Vector2.zero;
        EverUsed = false;
    }

    /// <summary>Takes hold of the stick at 'screen' (its base goes there, kept clear of the edges).</summary>
    public static void Grab(int pointer, Vector2 screen)
    {
        float r = Radius * 1.2f;
        Base = new Vector2(Mathf.Min(screen.x, Screen.width - r), Mathf.Max(screen.y, r));
        Active = true;
        Pointer = pointer;
        Drag(screen);
    }

    /// <summary>The holding finger moved to 'screen'.</summary>
    public static void Drag(Vector2 screen)
    {
        float r = Mathf.Max(1f, Radius);
        Vector2 d = Vector2.ClampMagnitude(screen - Base, r);
        Knob = Base + d;
        Value = d / r;
        if (Value.sqrMagnitude > 0.04f) EverUsed = true;
    }

    /// <summary>Let go (finger lifted, or the atom can't be steered any more).</summary>
    public static void Release()
    {
        Active = false;
        Pointer = -2;
        Value = Vector2.zero;
    }
}
