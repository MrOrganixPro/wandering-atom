using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): reading the input: keyboard, the on-screen joystick, and taps on the atom.</summary>
public partial class PendulumController
{
    // ------------------------------------------------------------------ input

    void ReadInput()
    {
#if UNITY_EDITOR
        if (ReplayHooks.Active) { thrust = ReplayHooks.Thrust; return; }   // a scripted regression replay (editor only)
#endif
        Camera cam = Camera.main;

        // Keyboard: WASD / arrows thrust.
        Vector2 keyThrust = Vector2.zero;
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) keyThrust.x -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) keyThrust.x += 1f;
            if (kb.upArrowKey.isPressed || kb.wKey.isPressed) keyThrust.y += 1f;
            if (kb.downArrowKey.isPressed || kb.sKey.isPressed) keyThrust.y -= 1f;
        }

        // Mouse and touch: a press on the atom tries to break into the next sector (GameManager.TryBreach);
        // a press in the bottom-right zone takes the joystick (TouchStick), which steers.
        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 mp = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame) Press(-1, mp, cam);
            if (TouchStick.Active && TouchStick.Pointer == -1)
            {
                if (mouse.leftButton.isPressed) TouchStick.Drag(mp);
                else TouchStick.Release();
            }
        }

        var ts = Touchscreen.current;
        if (ts != null)
        {
            bool stickFingerFound = false;
            foreach (var t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                Vector2 tp = t.position.ReadValue();
                if (t.press.wasPressedThisFrame) Press(id, tp, cam);
                if (TouchStick.Active && TouchStick.Pointer == id && t.press.isPressed)
                {
                    TouchStick.Drag(tp);
                    stickFingerFound = true;
                }
            }
            if (TouchStick.Active && TouchStick.Pointer >= 0 && !stickFingerFound) TouchStick.Release();
        }
        else if (TouchStick.Active && TouchStick.Pointer >= 0)
        {
            TouchStick.Release();
        }

        Vector2 stick = Vector2.zero;
        if (TouchStick.Active)
        {
            Vector2 v = TouchStick.Value;
            if (v.magnitude > dragDeadzone) stick = v;
        }
        thrust = Breaching ? Vector2.zero : Vector2.ClampMagnitude(stick + keyThrust, 1f);
    }

    /// <summary>A new press (mouse = -1, or a touch id): on the atom it's a breach, in the stick's zone it grabs the stick.</summary>
    void Press(int pointer, Vector2 screen, Camera cam)
    {
        if (OverPivot(screen, cam))
        {
            if (GameManager.Instance != null) GameManager.Instance.TryBreach();
            return;
        }
        if (!TouchStick.Active && TouchStick.InZone(screen)) TouchStick.Grab(pointer, screen);
    }

    bool OverPivot(Vector2 screenPos, Camera cam)
    {
        if (cam == null) return false;
        Vector2 w = View25D.ScreenToPlane(screenPos);
        return (w - PivotPosition).sqrMagnitude < grabRadius * grabRadius;
    }
}
