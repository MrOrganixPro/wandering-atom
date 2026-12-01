using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>PendulumController (partial): reading the thruster input (keyboard, mouse drag, touch).</summary>
public partial class PendulumController
{
    // ------------------------------------------------------------------ input

    void ReadInput()
    {
#if UNITY_EDITOR
        if (ReplayHooks.Active) { thrust = ReplayHooks.Thrust; return; }   // a scripted regression replay (editor only)
#endif
        Camera cam = Camera.main;
        float wpp = View25D.PlaneUnitsPerPixel;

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

        // Mouse: press on the thruster to start dragging.
        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 mp = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame && dragSource == DragSource.None && OverPivot(mp, cam))
                BeginDrag(DragSource.Mouse, -1, mp);
            if (dragSource == DragSource.Mouse)
            {
                if (mouse.leftButton.isPressed) dragCurrentScreen = mp;
                else EndDrag();
            }
        }

        // Touch: one dragging finger at a time.
        var ts = Touchscreen.current;
        if (ts != null)
        {
            bool dragFingerFound = false;
            foreach (var t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                Vector2 tp = t.position.ReadValue();
                if (t.press.wasPressedThisFrame && dragSource == DragSource.None && OverPivot(tp, cam))
                {
                    BeginDrag(DragSource.Touch, id, tp);
                    dragFingerFound = true;
                    continue;
                }
                if (dragSource == DragSource.Touch && id == dragTouchId && t.press.isPressed)
                {
                    dragCurrentScreen = tp;
                    dragFingerFound = true;
                }
            }
            if (dragSource == DragSource.Touch && !dragFingerFound) EndDrag();
        }
        else if (dragSource == DragSource.Touch)
        {
            EndDrag();
        }

        Vector2 dragThrust = Vector2.zero;
        if (dragSource != DragSource.None)
        {
            Vector2 d = (dragCurrentScreen - dragAnchorScreen) * wpp;
            float len = d.magnitude;
            if (len > dragDeadzone) dragThrust = d / len * Mathf.Clamp01(len / maxDragDistance);
        }
        thrust = Vector2.ClampMagnitude(dragThrust + keyThrust, 1f);
    }

    bool OverPivot(Vector2 screenPos, Camera cam)
    {
        if (cam == null) return false;
        Vector2 w = View25D.ScreenToPlane(screenPos);
        return (w - PivotPosition).sqrMagnitude < grabRadius * grabRadius;
    }

    void BeginDrag(DragSource src, int touchId, Vector2 screenPos)
    {
        dragSource = src;
        dragTouchId = touchId;
        dragAnchorScreen = screenPos;
        dragCurrentScreen = screenPos;
    }

    void EndDrag()
    {
        dragSource = DragSource.None;
        dragTouchId = -1;
    }
}
