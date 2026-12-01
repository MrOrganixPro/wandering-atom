using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Under the atom while the sector is charged (every photon in): a small gold "TAP" hint that
/// breathes until the player breaks into the next sector (GameManager.Sector).
/// </summary>
public partial class GameUI
{
    Label breachHint;
    float breachHintFade;

    void BuildBreachHint()
    {
        breachHint = Text(hud, "", 20, true, new Color(1f, 0.86f, 0.42f));
        breachHint.style.position = Position.Absolute;
        breachHint.style.letterSpacing = 4;
        breachHint.style.width = 400;
        breachHint.style.unityTextAlign = TextAnchor.UpperCenter;
        breachHint.pickingMode = PickingMode.Ignore;
        Show(breachHint, false);
    }

    void UpdateBreachHint(GameManager.State st)
    {
        if (breachHint == null) return;
        PendulumController pc = gm.Pendulum;
        bool on = st == GameManager.State.Playing && pc != null && pc.IsAlive && gm.SectorCharged && !pc.BreachBusy && !gm.Teaching;
        breachHintFade = Mathf.MoveTowards(breachHintFade, on ? 1f : 0f, GameTime.UnscaledDeltaTime / (on ? 0.5f : 0.15f));
        Show(breachHint, breachHintFade > 0f);
        if (breachHintFade <= 0f || pc == null || root.panel == null || Camera.main == null) return;

        breachHint.text = Loc.T("TAP TO BREACH", "GEÇMEK İÇİN DOKUN");
        Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, pc.PivotPosition + Vector2.down * (Mathf.Max(pc.grabRadius, pc.ReachRadius) + 0.4f), Camera.main);
        breachHint.style.left = at.x - 200f;
        breachHint.style.top = at.y;
        float pulse = 0.5f + 0.5f * Mathf.Sin(GameTime.UnscaledTime * 4f);
        breachHint.style.opacity = breachHintFade * (0.55f + 0.45f * pulse);
    }
}
