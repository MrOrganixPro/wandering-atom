using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>GameUI (partial): the periodic-table tile of the atom's element.</summary>
public partial class GameUI
{
    // ------------------------------------------------------------ element tile


    VisualElement elementTile;
    Label elementNumber, elementSymbol, elementName, elementCharge;
    int shownElement = -999;
    float elementPop;

    /// <summary>Periodic-table tile (the atom card, top-left): the element your electron count makes you.</summary>
    void BuildElementTile(VisualElement parent)
    {
        elementTile = Box(parent);
        elementTile.style.width = 80;
        elementTile.style.height = 88;
        elementTile.style.alignItems = Align.Center;
        elementTile.style.backgroundColor = WithAlpha(Panel, 0.85f);
        Radius(elementTile, 8);
        elementNumber = Text(elementTile, "", 13, true, Dim, TextAnchor.UpperLeft);
        elementNumber.style.position = Position.Absolute;
        elementNumber.style.left = 7;
        elementNumber.style.top = 4;
        elementCharge = Text(elementTile, "", 18, true, Color.white, TextAnchor.UpperRight);
        elementCharge.style.position = Position.Absolute;
        elementCharge.style.right = 7;
        elementCharge.style.top = 2;
        elementSymbol = Text(elementTile, "", 38, true, Color.white);
        elementSymbol.style.marginTop = 16;
        elementSymbol.style.height = 44;
        elementName = Text(elementTile, "", 11, true, Dim);
        elementName.style.marginTop = 2;
    }

    void UpdateElementTile()
    {
        PendulumController pc = gm.Pendulum;
        int electrons = pc != null ? pc.ElectronTotal : 0;
        bool ion = gm.ActiveCharacter == GameManager.Character.Challenger || electrons == 0;
        int key = ion ? 0 : electrons;
        GameManager.ElementTrait trait = gm.Trait;   // Halogen / Alkali Metal character, while its power is on
        int shownKey = key + 1000 * (int)trait;

        if (shownKey != shownElement)
        {
            bool gained = shownElement != -999 && key > shownElement % 1000;
            shownElement = shownKey;
            elementPop = 1f;
            bool noble = Elements.IsNoble(key);   // a full shell
            Color accent = ion ? Danger : noble ? Pickup.Gold
                         : trait == GameManager.ElementTrait.Halogen ? GameManager.HalogenColor
                         : trait == GameManager.ElementTrait.Alkali ? GameManager.AlkaliColor : Pickup.OrbColor;
            bool bold = noble || trait != GameManager.ElementTrait.None;   // an active element power gets the bold frame too
            elementNumber.text = (ion ? 1 : key).ToString();
            elementSymbol.text = Elements.Symbol(ion ? 1 : key);
            elementCharge.text = ion ? "+" : "";
            elementCharge.style.color = accent;
            elementName.text = Elements.Name(key);
            elementSymbol.style.color = accent;
            Border(elementTile, bold ? 2.5f : 1.5f, WithAlpha(accent, bold ? 0.95f : 0.55f));
            if (gained && noble && pc != null)   // shell completed: celebrate the noble gas
                FloatText(pc.PivotPosition + Vector2.up * 1.2f, elementName.text.ToUpperInvariant(), Pickup.Gold, 26f);
        }
        elementPop = Mathf.MoveTowards(elementPop, 0f, GameTime.UnscaledDeltaTime * 4f);
        float s = 1f + 0.25f * elementPop * elementPop;
        elementTile.style.scale = new Scale(new Vector3(s, s, 1f));
    }

    /// <summary>HUD row: an icon that fills from the bottom, plus a dot per recycled orb.</summary>
    Meter MakeMeter(VisualElement parent, Sprite sprite, Color color)
    {
        var m = new Meter { row = Row(parent) };
        m.row.style.height = 28;
        m.row.style.marginTop = 4;
        var holder = Box(m.row);
        holder.style.width = holder.style.height = 24;
        holder.style.flexShrink = 0;
        var empty = Icon(holder, sprite, 24, new Color(1f, 1f, 1f, 0.18f));
        empty.style.position = Position.Absolute;
        m.clip = Box(holder);
        m.clip.style.position = Position.Absolute;
        m.clip.style.left = 0;
        m.clip.style.bottom = 0;
        m.clip.style.width = 24;
        m.clip.style.overflow = Overflow.Hidden;
        var full = Icon(m.clip, sprite, 24, color);
        full.style.position = Position.Absolute;
        full.style.left = 0;
        full.style.bottom = 0;
        Show(m.row, false);
        return m;
    }

    static void UpdateMeter(Meter m, bool owned, int progress, int max, Color color)
    {
        Show(m.row, owned);
        if (!owned || (m.shown == progress && m.shownMax == max)) return;
        m.shown = progress;
        m.shownMax = max;
        m.clip.style.height = 24f * Mathf.Clamp01(progress / (float)Mathf.Max(1, max));
    }

    /// <summary>Short text that pops up at a world position, then fades.</summary>
    public static void FloatText(Vector2 world, string text, Color color, float size = 20f)
    {
        if (instance == null || instance.floatLayer == null) return;
        var l = Text(instance.floatLayer, text, size, true, color);
        l.style.position = Position.Absolute;
        l.style.width = 300;
        l.style.height = 30;
        instance.floaters.Add(new Floater { label = l, world = world });
        instance.PlaceFloater(instance.floaters[instance.floaters.Count - 1]);
    }

    void PlaceFloater(Floater f)
    {
        var cam = Camera.main;
        if (cam == null || root.panel == null) return;
        Vector2 w = f.world + Vector2.up * 0.6f;   // stays where it appeared (fades, doesn't drift)
        Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, w, cam);
        f.label.style.left = p.x - 150f;
        f.label.style.top = p.y - 15f;
        float pop = f.age < 0.12f ? 1f + 0.35f * (1f - f.age / 0.12f) : 1f;
        f.label.style.scale = new Scale(Vector3.one * pop);
        f.label.style.opacity = Mathf.Clamp01((FloatLife - f.age) / 0.35f);
    }

    void UpdateFloaters()
    {
        for (int i = floaters.Count - 1; i >= 0; i--)
        {
            var f = floaters[i];
            f.age += GameTime.UnscaledDeltaTime;
            if (f.age >= FloatLife || gm.CurrentState == GameManager.State.Title)
            {
                f.label.RemoveFromHierarchy();
                floaters.RemoveAt(i);
                continue;
            }
            PlaceFloater(f);
        }
    }

    void UpdateHud(GameManager.State st)
    {
        UpdateFloaters();
        UpdateMeter(heartMeter, gm.HasHealthRecycler, gm.HeartRecycleProgress, gm.OrbsPerRecycledHeart, Pickup.HeartColor);
        UpdateMeter(coinMeter, gm.HasCoinRecycler, gm.CoinRecycleProgress, gm.OrbsPerRecycledCoin, Pickup.CoinColor);
        Show(pauseButton, st == GameManager.State.Playing);

        UpdateElementTile();
        UpdateAtomCard();
        UpdateHudNeutrinos();
        UpdateAbilityButton(st);
        UpdateGuide(st);

        float gdt = GameTime.UnscaledDeltaTime;
        UpdateGoalFlyers(gdt);
        UpdateGoalPips(starGoal, gm.StarsNeeded, gm.StarsCollected, gdt);
        UpdatePhotonGoalState(st, gdt);
        // Quanta unlocked this level pulse until collected (for the first few seconds).
        int nq = gm.LevelQuanta, fresh = gm.NewQuantaThisLevel;
        bool glowing = st == GameManager.State.Playing && fresh > 0 && gm.LevelTime < 8f;
        UpdateGoalPips(quantaGoal, Mathf.Max(nq, gm.LevelCoins), gm.LevelCoins, gdt,
                       glowing ? Mathf.Max(nq - fresh, gm.LevelCoins) : 0, glowing ? nq : 0);
        heartPips.Set(gm.MaxHealth, gm.Lives, Pickup.HeartColor, Faint);
        UpdateControlsHint(st);
        UpdateJoystick(st);
        UpdateBreachHint(st);
        UpdateTemporaryRow(st);

        PendulumController pc = gm.Pendulum;
        if (pc == null) return;


        Show(speedBox, st == GameManager.State.Playing);
        speedFill.style.width = Length.Percent(100f * Mathf.Clamp01(pc.Speed / Mathf.Max(0.01f, pc.MaxSpeed)));
    }

    /// <summary>Controls shown on level 1 of a run until the player first moves, then fade out.</summary>
    void UpdateControlsHint(GameManager.State st)
    {
        PendulumController pc = gm.Pendulum;
        if (gm.Level == 1 && gm.LevelTime < 0.1f && st == GameManager.State.Playing) controlsHintDone = false;   // a fresh run
        if (pc != null && pc.Speed > 0.05f * pc.MaxSpeed && gm.LevelTime > 0.2f) controlsHintDone = true;
        bool on = st == GameManager.State.Playing && gm.Level == 1 && !controlsHintDone && !gm.Teaching;
        controlsHintFade = Mathf.MoveTowards(controlsHintFade, on ? 1f : 0f, GameTime.UnscaledDeltaTime / (on ? 0.4f : 0.3f));
        Show(controlsHint, controlsHintFade > 0f);
        controlsHint.style.opacity = controlsHintFade;
    }
}
