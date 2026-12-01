using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>GameUI (partial): building blocks: text, boxes, icons, keycaps and the menu button.</summary>
public partial class GameUI
{
    // --------------------------------------------------------------- helpers

    static VisualElement Box(VisualElement parent)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        parent?.Add(e);
        return e;
    }

    /// <summary>Absolutely positioned element covering its parent.</summary>
    static VisualElement Layer(VisualElement parent)
    {
        var e = Box(parent);
        e.style.position = Position.Absolute;
        e.style.left = e.style.right = e.style.top = e.style.bottom = 0;
        return e;
    }

    static VisualElement Row(VisualElement parent)
    {
        var e = Box(parent);
        e.style.flexDirection = FlexDirection.Row;
        e.style.alignItems = Align.Center;
        return e;
    }

    /// <summary>Full-width column whose top sits at topPct% of the screen; children are centered.</summary>
    static VisualElement Column(VisualElement parent, float topPct)
    {
        var e = Box(parent);
        e.style.position = Position.Absolute;
        e.style.left = e.style.right = 0;
        e.style.top = Length.Percent(topPct);
        e.style.alignItems = Align.Center;
        return e;
    }

    static Label Text(VisualElement parent, string text, float size, bool bold, Color color,
        TextAnchor align = TextAnchor.MiddleCenter, bool wrap = false)
    {
        var l = new Label(text) { pickingMode = PickingMode.Ignore };
        l.style.fontSize = size;
        l.style.unityFontDefinition = bold ? fontBold : fontRegular;   // the real Bold cut (no faked bold)
        l.style.unityFontStyleAndWeight = FontStyle.Normal;
        l.style.color = color;
        l.style.unityTextAlign = align;
        l.style.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap;
        l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
        l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
        l.style.textShadow = new TextShadow { offset = new Vector2(2f, 2f), blurRadius = 0f, color = new Color(0f, 0f, 0f, 0.6f) };
        parent?.Add(l);
        return l;
    }

    static VisualElement Icon(VisualElement parent, Sprite sprite, float size, Color tint)
    {
        var e = Box(parent);
        e.style.width = e.style.height = size;
        e.style.flexShrink = 0;
        e.style.backgroundImage = new StyleBackground(sprite);
        e.style.unityBackgroundImageTintColor = tint;
        return e;
    }

    static Pips MakePips(VisualElement parent, Sprite sprite, float size, float gap, float maxWidth = 0f)
    {
        var p = new Pips { row = Row(parent), sprite = sprite, size = size, gap = gap };
        p.row.style.flexWrap = Wrap.Wrap;
        p.row.style.justifyContent = Justify.Center;
        if (maxWidth > 0f) p.row.style.maxWidth = maxWidth;
        return p;
    }

    /// <summary>
    /// A character-only upgrade shows its character as a small badge in the top-right corner of
    /// 'host' ('inset' from the corner; negative hangs it over the edge). Nothing for the rest.
    /// </summary>
    static void OwnerBadge(VisualElement host, GameManager.UpgradeType u, float size, float inset)
    {
        GameManager.Character owner = GameManager.OwnerOf(u);
        if (owner == GameManager.Character.None) return;
        GameManager.UpgradeType card = GameManager.CharacterCard(owner);
        Color c = GameManager.UpgradeColor(card);
        var badge = Box(host);
        badge.pickingMode = PickingMode.Ignore;
        badge.style.position = Position.Absolute;
        badge.style.top = badge.style.right = inset;
        badge.style.width = badge.style.height = size;
        badge.style.alignItems = Align.Center;
        badge.style.justifyContent = Justify.Center;
        badge.style.backgroundColor = new Color(Panel.r, Panel.g, Panel.b, 0.95f);
        Radius(badge, size * 0.5f);
        Border(badge, Mathf.Max(1f, size * 0.06f), WithAlpha(c, 0.85f));
        Icon(badge, IconFor(card), size * 0.66f, c).pickingMode = PickingMode.Ignore;
    }

    static void Border(VisualElement e, float width, Color c)
    {
        e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = width;
        e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = c;
    }

    static void Radius(VisualElement e, float r)
    {
        e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
        e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
    }

    static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

    static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

    static float Blink => 0.55f + 0.45f * Mathf.Sin(GameTime.UnscaledTime * 4f);

    /// <summary>A keyboard key drawn as a little keycap.</summary>
    static VisualElement Keycap(VisualElement parent, string key, float size = 26f, Color? color = null)
    {
        Color c = color ?? Dim;
        var e = Box(parent);
        e.style.minWidth = size;
        e.style.height = size;
        e.style.paddingLeft = e.style.paddingRight = size * 0.25f;
        e.style.justifyContent = Justify.Center;
        e.style.flexShrink = 0;
        Border(e, 1.5f, WithAlpha(c, c.a * 0.8f));
        e.style.borderBottomWidth = 3f;
        Radius(e, size * 0.2f);
        var l = Text(e, key, size * 0.5f, true, c);
        l.style.textShadow = new TextShadow { color = Color.clear };
        return e;
    }

    /// <summary>Big clickable menu button: icon and label (see Button).</summary>
    const int ButtonTrail = 8;   // the hover electron's trail dots (the back ones only show when it streaks)

    // The hover electron's speed: it bursts in blazing, cools down, then keeps the normal pace.
    const float SpinBlaze = 0.3f, SpinSlow = 0.6f;
    const float SpinLap = 4.5f;         // normal pace: one lap round the button this long (s)
    const float SpinPeak = 22f;         // the blazing speed, in normal speeds (about 5 laps a second)
    const float SparkSize = 12f, SparkOutline = 2.5f;   // the hover electron, and the dark ring round it

    /// <summary>The hover electron's speed 'age' seconds into a hover, in normal speeds (SpinPeak down to 1).</summary>
    static float SpinSpeed(float age)
    {
        if (age < SpinBlaze) return SpinPeak;
        float t = age - SpinBlaze;
        if (t >= SpinSlow) return 1f;                               // the normal pace, for as long as it's hovered
        float k = 1f - Mathf.Pow(1f - t / SpinSlow, 2f);            // braking hard, then easing in
        return Mathf.Lerp(SpinPeak, 1f, k);
    }

    /// <summary>
    /// The shared button: a dark glass hexagon, pointed at both ends, with a thin edge in its color
    /// (the primary one is filled). Its corners drift slowly, like the atom info panel's. On hover the edge and a glow inside wake up, a small electron
    /// runs round the border, a chevron slides in and the label leans after it, with a soft tick.
    /// On press it squashes and springs back and a ring pulses out. All of it is animated in
    /// UpdateButtons.
    /// </summary>
    MenuButton Button(VisualElement parent, Sprite icon, string label, Color color, bool primary, System.Action onClick)
    {
        var b = new MenuButton { color = color, primary = primary, seed = buttons.Count * 2.37f };
        float h = primary ? 62f : 50f;
        var e = new VisualElement { pickingMode = PickingMode.Position };
        e.style.flexDirection = FlexDirection.Row;
        e.style.alignItems = Align.Center;
        e.style.height = h;
        e.style.minWidth = primary ? 300 : 260;
        e.style.paddingLeft = 32;
        e.style.paddingRight = 24;
        e.style.marginTop = e.style.marginBottom = 6;
        e.style.marginLeft = e.style.marginRight = 10;
        e.style.overflow = Overflow.Visible;
        e.generateVisualContent += mgc => DrawButtonHex(b, mgc, false);

        // A soft glow inside it, woken by hover (first, so it sits under everything else).
        b.glow = Box(e);
        b.glow.pickingMode = PickingMode.Ignore;
        b.glow.style.position = Position.Absolute;
        b.glow.style.left = Length.Percent(-10);
        b.glow.style.right = Length.Percent(-10);
        b.glow.style.top = -h * 0.6f;
        b.glow.style.bottom = -h * 0.6f;
        b.glow.style.backgroundImage = new StyleBackground(ProcSprites.Glow);
        b.glow.style.unityBackgroundImageTintColor = color;
        b.glow.style.opacity = 0f;

        // The chevron, icon and label lean right together on hover; the keycap stays put.
        Color fg = primary ? Ink : color;
        b.content = Row(e);
        b.content.pickingMode = PickingMode.Ignore;
        b.content.style.flexGrow = 1;
        b.chevron = Icon(b.content, ProcSprites.Arrow, 14, fg);
        b.chevron.style.marginRight = 8;
        b.chevron.style.opacity = 0f;
        if (icon != null) Icon(b.content, icon, primary ? 28 : 22, fg).style.marginRight = 12;
        b.label = Text(b.content, label, primary ? 27 : 21, true, fg);
        b.label.style.letterSpacing = 2;
        if (primary) b.label.style.textShadow = new TextShadow { color = Color.clear };

        // The electron that runs round the border on hover, and its trail.
        Color spark = primary ? Color.white : Color.Lerp(color, Color.white, 0.7f);
        b.trail = new VisualElement[ButtonTrail];
        for (int i = ButtonTrail - 1; i >= 0; i--)
        {
            float size = 8f * (1f - 0.09f * (i + 1));
            var dot = Icon(e, ProcSprites.Ball, size, spark);
            dot.pickingMode = PickingMode.Ignore;
            dot.style.position = Position.Absolute;
            dot.style.opacity = 0f;
            b.trail[i] = dot;
        }
        // The electron: a bright ball ringed in the button's edge color (set in UpdateButtons).
        float ring = SparkSize + 2f * SparkOutline;
        b.electron = Box(e);
        b.electron.pickingMode = PickingMode.Ignore;
        b.electron.style.position = Position.Absolute;
        b.electron.style.width = b.electron.style.height = ring;
        b.electron.style.alignItems = Align.Center;
        b.electron.style.justifyContent = Justify.Center;
        Radius(b.electron, ring * 0.5f);
        b.electron.style.backgroundColor = primary ? Color.white : color;
        Icon(b.electron, ProcSprites.Ball, SparkSize, spark).pickingMode = PickingMode.Ignore;
        b.electron.style.opacity = 0f;

        // The ring a press sends out.
        b.ring = Box(e);
        b.ring.pickingMode = PickingMode.Ignore;
        b.ring.style.position = Position.Absolute;
        b.ring.style.left = b.ring.style.right = b.ring.style.top = b.ring.style.bottom = 0;
        b.ringColor = primary ? Color.white : color;
        b.ring.generateVisualContent += mgc => DrawButtonHex(b, mgc, true);
        b.ring.style.opacity = 0f;

        e.RegisterCallback<PointerEnterEvent>(_ =>
        {
            b.hover = true;
            b.orbit = 0f;
            b.spinAge = 0f;   // every hover bursts in blazing
            Sfx.Play("tick", 0.22f);
        });
        e.RegisterCallback<PointerLeaveEvent>(_ => b.hover = false);
        e.RegisterCallback<PointerDownEvent>(ev =>
        {
            if (ev.button != 0) return;
            if (b.disabled) { b.press = 0.5f; Sfx.Play("full", 0.4f); return; }
            b.press = 1f;
            b.ringAge = 0f;
            onClick();
            Sfx.Click();
        });
        parent.Add(e);
        b.root = e;
        buttons.Add(b);
        return b;
    }

    /// <summary>Every upgrade type, in card order (made once; Enum.GetValues makes a new array each call).</summary>
    static readonly GameManager.UpgradeType[] AllUpgradeTypes =
        (GameManager.UpgradeType[])System.Enum.GetValues(typeof(GameManager.UpgradeType));

    void UpdateButtons()
    {
        float dt = GameTime.UnscaledDeltaTime;
        foreach (var b in buttons)
        {
            if (b.root.resolvedStyle.display == DisplayStyle.None) { b.hover = false; b.hoverAmt = 0f; continue; }
            b.hoverAmt = Mathf.MoveTowards(b.hoverAmt, b.hover && !b.disabled ? 1f : 0f, dt * 6f);
            b.enabledAmt = Mathf.MoveTowards(b.enabledAmt, b.disabled ? 0f : 1f, dt * 5f);
            float on = b.enabledAmt;
            b.press = Mathf.MoveTowards(b.press, 0f, dt * 4f);
            b.ringAge += dt;
            float h = b.hoverAmt * b.hoverAmt * (3f - 2f * b.hoverAmt);

            // Body, edge and glow.
            Color grey = new Color(0.3f, 0.32f, 0.38f, 0.85f);   // disabled: a dull, flat hexagon
            b.fill = Color.Lerp(grey, b.primary
                ? WithAlpha(Color.Lerp(b.color, Color.white, 0.2f * h), 0.95f)
                : Color.Lerp(WithAlpha(Panel, 0.78f), new Color(b.color.r * 0.18f, b.color.g * 0.18f, b.color.b * 0.18f, 0.9f), h), on);
            b.content.style.opacity = Mathf.Lerp(0.45f, 1f, on);
            b.edgeWidth = 1.5f + 0.5f * h;
            b.edge = b.primary ? WithAlpha(Color.white, 0.25f + 0.6f * h) : WithAlpha(b.color, 0.5f + 0.5f * h);
            b.root.MarkDirtyRepaint();   // its corners never stop drifting
            b.glow.style.opacity = (b.primary ? 0.45f : 0.3f) * h;

            // Squash on press, springing back past full size.
            float p = b.press, squash = 1f - 0.08f * p * p + 0.03f * Mathf.Sin(Mathf.PI * p) * (1f - p);
            float sc = (1f + 0.025f * h) * squash;
            b.root.style.scale = new Scale(new Vector3(sc, sc, 1f));

            // The chevron slides in; the label leans after it.
            b.chevron.style.opacity = h;
            b.chevron.style.translate = new Translate(-8f * (1f - h), 0f);
            b.content.style.translate = new Translate(4f * h, 0f);

            // The electron runs round the border (the hexagon as it is this frame).
            float w = b.root.resolvedStyle.width, ht = b.root.resolvedStyle.height;
            bool sized = !float.IsNaN(w) && !float.IsNaN(ht) && w > 1f && ht > 1f;
            if (sized && h > 0.001f)
            {
                ButtonHex(b, w, ht);
                float perim = 0f;
                for (int i = 0; i < 6; i++) perim += Vector2.Distance(b.hex[i], b.hex[(i + 1) % 6]);
                b.spinAge += dt;
                float speed = SpinSpeed(b.spinAge), blaze = (speed - 1f) / (SpinPeak - 1f);
                b.orbit = Mathf.Repeat(b.orbit + dt * speed * perim / SpinLap, perim);
                PlaceOnHex(b.electron, b.orbit, b.hex, SparkSize + 2f * SparkOutline);
                b.electron.style.backgroundColor = WithAlpha(b.edge, 1f);   // ringed in the button's own edge color
                b.electron.style.opacity = h;
                // The trail streaks out and brightens with the speed: a short tail at normal pace.
                float gap = Mathf.Lerp(3.5f, 15f, Mathf.Sqrt(blaze));
                for (int i = 0; i < b.trail.Length; i++)
                {
                    PlaceOnHex(b.trail[i], Mathf.Repeat(b.orbit - (i + 1) * gap, perim), b.hex, 8f * (1f - 0.09f * (i + 1)));
                    float fall = 1f - (i + 1) / (float)(b.trail.Length + 1);
                    b.trail[i].style.opacity = Mathf.Clamp01(h * Mathf.Lerp(0.55f, 0.95f, blaze) * Mathf.Lerp(fall * fall, fall, blaze));
                }
            }
            else
            {
                b.electron.style.opacity = 0f;
                foreach (var d in b.trail) d.style.opacity = 0f;
            }

            // A press sends a ring out.
            float q = Mathf.Clamp01(b.ringAge / 0.4f);
            b.ring.style.opacity = b.ringAge < 0.4f ? 0.8f * (1f - q) : 0f;
            if (b.ringAge < 0.4f) b.ring.MarkDirtyRepaint();
            float rs = 1f + 0.18f * (1f - (1f - q) * (1f - q));
            b.ring.style.scale = new Scale(new Vector3(rs, 1f + (rs - 1f) * 2.2f, 1f));
        }
    }

    /// <summary>
    /// The button's hexagon this moment, into b.hex (clockwise from the top left): pointed at both
    /// ends, each corner wandering slowly on its own path, never far enough in to touch the label.
    /// </summary>
    static void ButtonHex(MenuButton b, float w, float h)
    {
        float t = GameTime.UnscaledTime, c = h * 0.4f, m = 1f;   // m: keeps the stroke inside the box
        float A(int i) => 0.5f + 0.5f * Mathf.Sin(t * (0.7f + 0.13f * i) + i * 1.9f + b.seed);
        float B(int i) => 0.5f + 0.5f * Mathf.Sin(t * (0.55f + 0.11f * i) + i * 3.1f + b.seed * 1.7f);
        b.hex[0] = new Vector2(c + (A(0) * 2f - 1f) * HexDrift, m + B(0) * HexDrift * 0.7f);
        b.hex[1] = new Vector2(w - c + (A(1) * 2f - 1f) * HexDrift, m + B(1) * HexDrift * 0.7f);
        b.hex[2] = new Vector2(w - m - A(2) * HexDrift * 1.4f, h * 0.5f + (B(2) * 2f - 1f) * HexDrift);
        b.hex[3] = new Vector2(w - c + (A(3) * 2f - 1f) * HexDrift, h - m - B(3) * HexDrift * 0.7f);
        b.hex[4] = new Vector2(c + (A(4) * 2f - 1f) * HexDrift, h - m - B(4) * HexDrift * 0.7f);
        b.hex[5] = new Vector2(m + A(5) * HexDrift * 1.4f, h * 0.5f + (B(5) * 2f - 1f) * HexDrift);
    }

    /// <summary>Draws a button's hexagon (its body and edge), or for 'ring' the press ring's outline.</summary>
    void DrawButtonHex(MenuButton b, MeshGenerationContext mgc, bool ring)
    {
        Rect r = (ring ? b.ring : b.root).layout;
        if (float.IsNaN(r.width) || r.width < 4f || r.height < 4f) return;
        ButtonHex(b, r.width, r.height);
        var p = mgc.painter2D;
        p.lineJoin = LineJoin.Miter;
        p.BeginPath();
        p.MoveTo(b.hex[0]);
        for (int i = 1; i < 6; i++) p.LineTo(b.hex[i]);
        p.ClosePath();
        if (ring)
        {
            p.strokeColor = b.ringColor;
            p.lineWidth = 2f;
            p.Stroke();
            return;
        }
        p.fillColor = b.fill;
        p.Fill();
        p.strokeColor = b.edge;
        p.lineWidth = b.edgeWidth;
        p.Stroke();
    }

    /// <summary>Puts a dot of 'size' at distance 's' round a closed polygon's border.</summary>
    static void PlaceOnHex(VisualElement dot, float s, Vector2[] poly, float size)
    {
        Vector2 at = poly[0];
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], c = poly[(i + 1) % poly.Length];
            float len = Vector2.Distance(a, c);
            if (s <= len || i == poly.Length - 1) { at = Vector2.Lerp(a, c, len > 0f ? Mathf.Clamp01(s / len) : 0f); break; }
            s -= len;
        }
        dot.style.left = at.x - size * 0.5f;
        dot.style.top = at.y - size * 0.5f;
    }

    Strip MakeStrip(VisualElement parent)
    {
        var s = new Strip { row = Row(parent) };
        s.row.style.flexWrap = Wrap.Wrap;
        s.row.style.justifyContent = Justify.Center;
        s.row.style.maxWidth = 560;
        return s;
    }

    void UpdateStrip(Strip s)
    {
        var types = AllUpgradeTypes;
        int sig = 17;
        foreach (var u in types) sig = sig * 31 + gm.OwnedCount(u);
        if (sig == s.sig) return;
        s.sig = sig;
        s.row.Clear();
        // Character first, then everything else in card order.
        foreach (var u in types) if (GameManager.IsCharacter(u)) AddStripTile(s.row, u);
        foreach (var u in types) if (!GameManager.IsCharacter(u)) AddStripTile(s.row, u);
    }

    void AddStripTile(VisualElement row, GameManager.UpgradeType u)
    {
        int n = gm.OwnedCount(u);
        if (n <= 0) return;
        Color c = GameManager.UpgradeColor(u);
        var tile = Box(row);
        tile.style.width = tile.style.height = 40;
        tile.style.marginLeft = tile.style.marginRight = tile.style.marginTop = tile.style.marginBottom = 3;
        tile.style.alignItems = Align.Center;
        tile.style.justifyContent = Justify.Center;
        tile.style.backgroundColor = WithAlpha(c, 0.14f);
        Border(tile, GameManager.IsCharacter(u) ? 2f : 1f, WithAlpha(c, GameManager.IsCharacter(u) ? 0.9f : 0.45f));
        Radius(tile, 8);
        Icon(tile, IconFor(u), 26, c);
        OwnerBadge(tile, u, 17f, -6f);
        if (n > 1)
        {
            var count = Text(tile, n.ToString(), 13, true, Color.white);
            count.style.position = Position.Absolute;
            count.style.right = 3;
            count.style.bottom = 1;
        }
    }
}
