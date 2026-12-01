using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// HUD and menus, built in code with UI Toolkit (no UXML / USS / PanelSettings assets needed).
/// Everything is laid out in a 1280x720 reference space that scales with the screen height.
/// Visual first: counts are shown as rows of icons (pips), menus as big buttons with key hints.
/// Reads its data from GameManager every frame and calls back through its public actions.
/// Created by GameManager.
/// </summary>
[DefaultExecutionOrder(200)]
public partial class GameUI : MonoBehaviour
{
    public const string GameName = "WANDERING ATOM";

    static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
    static readonly Color Faint = new Color(1f, 1f, 1f, 0.15f);
    static readonly Color Panel = new Color(0.07f, 0.08f, 0.15f, 0.92f);
    static readonly Color Ink = new Color(0.05f, 0.06f, 0.11f);
    static readonly Color CardGold = new Color(1f, 0.82f, 0.3f);
    static readonly Color Danger = new Color(1f, 0.35f, 0.4f);

    GameManager gm;
    PanelSettings panelSettings;
    GameObject docObject;
    VisualElement root;

    // ------------------------------------------------------------ small widgets

    /// <summary>A row of icons where the first 'filled' are lit (stars, coins, hearts...).</summary>
    class Pips
    {
        public VisualElement row;
        public Sprite sprite;
        public float size, gap;
        public readonly List<VisualElement> items = new List<VisualElement>();
        int shownFilled = -1;
        Color shownOn, shownOff;

        public void Set(int count, int filled, Color on, Color off)
        {
            if (count != items.Count)
            {
                row.Clear();
                items.Clear();
                for (int i = 0; i < count; i++)
                {
                    var e = Icon(row, sprite, size, off);
                    e.style.marginRight = gap;
                    e.style.marginBottom = gap;
                    items.Add(e);
                }
                shownFilled = -1;
            }
            if (filled == shownFilled && on == shownOn && off == shownOff) return;
            shownFilled = filled;
            shownOn = on;
            shownOff = off;
            for (int i = 0; i < items.Count; i++)
                items[i].style.unityBackgroundImageTintColor = i < filled ? on : off;
        }
    }

    /// <summary>
    /// The shared button: a drifting hexagon (see Button). Its parts, and how far into its hover
    /// and press it is, for UpdateButtons.
    /// </summary>
    class MenuButton
    {
        public VisualElement root, glow, content, chevron, electron, ring;
        public VisualElement[] trail;
        public Label label;
        public Color color;
        public bool primary, hover;
        public bool disabled;              // greyed out: no hover life, a press only says "no"
        public float hoverAmt, press, orbit, ringAge = 9f, enabledAmt = 1f;
        public float spinAge;               // seconds into the hover electron's speed loop
        public Color fill, edge, ringColor; // drawn by DrawButtonHex (set in UpdateButtons)
        public float edgeWidth = 1.5f;
        public float seed;                  // its own drift, so a column of buttons doesn't move in step
        public readonly Vector2[] hex = new Vector2[6];
    }
    const float HexDrift = 4f;              // how far a button's corners wander (px)
    readonly List<MenuButton> buttons = new List<MenuButton>();

    /// <summary>Icons of everything the run owns (pause and game-over screens).</summary>
    class Strip { public VisualElement row; public int sig = -1; }

    // ------------------------------------------------------------------ HUD

    VisualElement hud, speedBox, speedFill, pauseButton, controlsHint;
    Pips heartPips;
    float controlsHintFade;
    bool controlsHintDone;

    // Recycler progress (rare upgrades): an icon that fills up, plus a dot per orb.
    class Meter { public VisualElement row, clip; public int shown = -1, shownMax = -1; }
    Meter heartMeter, coinMeter;

    // Floating world-anchored texts ("ORBITALS FULL", recycling progress).
    static GameUI instance;

    /// <summary>Play mode starts without a domain reload: statics outlive a Play session (see ProcMeshes).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForPlay() => instance = null;
    VisualElement floatLayer;
    class Floater { public Label label; public Vector2 world; public float age; }
    readonly List<Floater> floaters = new List<Floater>();
    const float FloatLife = 1.1f;

    // --------------------------------------------------------------- screens

    VisualElement titleScreen, introScreen, pauseScreen, completeScreen, gameOverScreen, upgradeScreen;
    Label introLevel, completeTitle, gameOverLevel;
    VisualElement quitButtonRoot, gameOverButtons, newRunColumn, completeCheck;
    Pips introStars, completeCoins, upgradePicks;
    MenuButton retryButton;
    Strip pauseStrip;


    // ------------------------------------------------------------------ setup

    void Start()
    {
        gm = GetComponent<GameManager>();
        instance = this;

        panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        panelSettings.name = "GameUI Panel";
        panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panelSettings.referenceResolution = new Vector2Int(1280, 720);
        panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panelSettings.match = 1f;   // scale with height
        panelSettings.sortingOrder = 100;
        // Assets/Resources/GameUITheme.tss just imports Unity's default runtime theme.
        var theme = Resources.Load<ThemeStyleSheet>("GameUITheme");
        if (theme != null) panelSettings.themeStyleSheet = theme;

        // Assign the panel before the document is enabled.
        docObject = new GameObject("GameUI");
        docObject.SetActive(false);
        docObject.transform.SetParent(transform, false);
        var doc = docObject.AddComponent<UIDocument>();
        doc.panelSettings = panelSettings;
        docObject.SetActive(true);

        root = doc.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        LoadFonts();
        root.style.unityFontDefinition = fontRegular;

        BuildAll();
        Loc.Changed += BuildAll;
    }

    // The UI's typeface: Chakra Petch (SIL Open Font License; Assets/Resources/Fonts, license
    // beside it). Bold text uses the real Bold cut instead of a faked bold of the Regular.
    static FontDefinition fontRegular, fontBold;

    static void LoadFonts()
    {
        var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var regular = Resources.Load<Font>("Fonts/ChakraPetch-Regular");
        var bold = Resources.Load<Font>("Fonts/ChakraPetch-Bold");
        fontRegular = FontDefinition.FromFont(regular != null ? regular : fallback);
        fontBold = FontDefinition.FromFont(bold != null ? bold : regular != null ? regular : fallback);
        if (regular == null) Debug.LogWarning("GameUI: Resources/Fonts/ChakraPetch-Regular is missing; using the built-in font.");
    }

    /// <summary>(Re)builds every screen; also used when the language changes.</summary>
    void BuildAll()
    {
        root.Clear();
        buttons.Clear();
        floaters.Clear();
        goalFlyers.Clear();
        builtOffer = -1;
        shownBadge = (GameManager.Character)(-1);
        shownElement = -999;

        BuildHud();
        BuildTitle();
        BuildIntro();
        BuildPause();
        BuildComplete();
        BuildGameOver();
        BuildUpgrade();
        BuildAnnounce();
        BuildIndex();
        BuildLab();
        BuildChooser();
        BuildLesson();
        BuildStory();   // last: it covers everything
        BuildFadeLayer();   // ...except the fade to black, which covers even that
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        Loc.Changed -= BuildAll;
        if (docObject != null) Destroy(docObject);
        if (panelSettings != null) Destroy(panelSettings);
    }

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

    /// <summary>Big clickable menu button: icon, label and the keyboard key that does the same.</summary>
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
        var types = (GameManager.UpgradeType[])System.Enum.GetValues(typeof(GameManager.UpgradeType));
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

    // ------------------------------------------------------------------ build

    void BuildHud()
    {
        hud = Layer(root);

        // Top-left: the atom card (element, character, energy levels, the character's meter),
        // then this level's goals (photons, quanta), then the run's resources.
        var left = Box(hud);
        left.style.position = Position.Absolute;
        left.style.left = 24;
        left.style.top = 16;
        left.style.alignItems = Align.FlexStart;

        BuildAtomCard(left);

        // This level's goals: a line of photons, then a line of quanta (GameUI.Goals).
        var goals = Box(left);
        goals.style.marginTop = 12;
        starGoal = MakeGoalPips(goals, ProcSprites.Photon, Pickup.Gold, 24f);
        quantaGoal = MakeGoalPips(goals, ProcSprites.Quanta, Pickup.CoinColor, 20f);
        quantaGoal.row.style.marginTop = 2;

        var run = Row(left);
        run.style.marginTop = 4;
        run.style.alignItems = Align.Center;
        BuildHudNeutrinos(run);
        heartMeter = MakeMeter(run, ProcSprites.Stability, Pickup.HeartColor);
        coinMeter = MakeMeter(run, ProcSprites.Quanta, Pickup.CoinColor);
        heartMeter.row.style.marginLeft = coinMeter.row.style.marginLeft = 10;

        floatLayer = Layer(hud);

        // Top-right: health, then the pause button.
        var right = Row(hud);
        right.style.position = Position.Absolute;
        right.style.right = 20;
        right.style.top = 18;
        heartPips = MakePips(right, ProcSprites.Stability, 30, 5);
        heartPips.row.style.flexWrap = Wrap.NoWrap;

        pauseButton = new VisualElement { pickingMode = PickingMode.Position };
        pauseButton.style.width = pauseButton.style.height = 40;
        pauseButton.style.marginLeft = 14;
        pauseButton.style.marginTop = -4;
        pauseButton.style.flexDirection = FlexDirection.Row;
        pauseButton.style.justifyContent = Justify.Center;
        pauseButton.style.alignItems = Align.Center;
        Radius(pauseButton, 8);
        Border(pauseButton, 1.5f, WithAlpha(Color.white, 0.35f));
        pauseButton.style.backgroundColor = WithAlpha(Panel, 0.5f);
        for (int i = 0; i < 2; i++)
        {
            var bar = Box(pauseButton);
            bar.style.width = 5;
            bar.style.height = 16;
            bar.style.marginLeft = bar.style.marginRight = 3;
            bar.style.backgroundColor = WithAlpha(Color.white, 0.8f);
            Radius(bar, 1.5f);
        }
        pauseButton.RegisterCallback<PointerDownEvent>(ev => { if (ev.button == 0) { gm.Pause(); Sfx.Click(); } });
        right.Add(pauseButton);

        // Bottom-middle: speed as a row of speed-upgrade arrows that fills up like a bar
        // (kept faint so it doesn't hide warnings).
        speedBox = Box(hud);
        speedBox.style.position = Position.Absolute;
        speedBox.style.left = speedBox.style.right = 0;
        speedBox.style.bottom = 14;
        speedBox.style.alignItems = Align.Center;
        var track = Box(speedBox);
        track.style.width = SpeedArrows * SpeedArrowStep;
        track.style.height = SpeedArrowSize;
        SpeedArrowRow(track, new Color(1f, 1f, 1f, 0.1f));
        speedFill = Box(track);
        speedFill.style.position = Position.Absolute;
        speedFill.style.left = speedFill.style.top = speedFill.style.bottom = 0;
        speedFill.style.overflow = Overflow.Hidden;
        SpeedArrowRow(speedFill, new Color(1f, 0.75f, 0.4f, 0.5f));

        BuildAbilityButton();
        BuildGuide();   // Noble Atom: just above the speed bar

        // First level of a run: the controls, until the player moves.
        controlsHint = Row(hud);
        controlsHint.style.position = Position.Absolute;
        controlsHint.style.left = controlsHint.style.right = 0;
        controlsHint.style.bottom = Length.Percent(18);
        controlsHint.style.justifyContent = Justify.Center;
        var move = LegendGroup(controlsHint);
        foreach (var k in new[] { "W", "A", "S", "D" }) Keycap(move, k).style.marginRight = 3;
        LegendWord(move, Loc.T("move", "hareket"));
        Show(controlsHint, false);
    }

    const int SpeedArrows = 8;
    const float SpeedArrowSize = 14f, SpeedArrowStep = 13f;

    static void SpeedArrowRow(VisualElement parent, Color tint)
    {
        var row = Row(parent);
        row.style.position = Position.Absolute;
        row.style.left = row.style.top = 0;
        row.style.width = SpeedArrows * SpeedArrowStep;
        for (int i = 0; i < SpeedArrows; i++)
        {
            var a = Icon(row, ProcSprites.Arrow, SpeedArrowSize, tint);
            a.style.marginRight = SpeedArrowStep - SpeedArrowSize;
        }
    }


    /// <summary>Small EN / TR toggle; the active one is filled.</summary>
    void LanguageChip(VisualElement parent, Language lang, string code)
    {
        bool on = Loc.Current == lang;
        var e = new VisualElement { pickingMode = PickingMode.Position };
        e.style.width = 50;
        e.style.height = 28;
        e.style.marginLeft = 6;
        e.style.justifyContent = Justify.Center;
        Radius(e, 14);
        Border(e, 1.5f, on ? Pickup.OrbColor : WithAlpha(Color.white, 0.25f));
        e.style.backgroundColor = on ? WithAlpha(Pickup.OrbColor, 0.9f) : WithAlpha(Panel, 0.7f);
        var l = Text(e, code, 14, true, on ? Ink : Dim);
        l.style.letterSpacing = 2;
        l.style.textShadow = new TextShadow { color = Color.clear };
        e.RegisterCallback<PointerDownEvent>(ev => { if (ev.button == 0) { Loc.Current = lang; Sfx.Click(); } });
        parent.Add(e);
    }

    static VisualElement LegendGroup(VisualElement parent)
    {
        var g = Row(parent);
        g.style.marginLeft = g.style.marginRight = 18;
        return g;
    }

    static void LegendWord(VisualElement parent, string word)
    {
        Text(parent, word, 17, false, Dim).style.marginLeft = 8;
    }

    void BuildIntro()
    {
        introScreen = Layer(root);
        var col = Column(introScreen, 26f);
        introLevel = Text(col, "", 72, true, Color.white);
        introLevel.style.letterSpacing = 6;
        introStars = MakePips(col, ProcSprites.Photon, 34, 6, 700);
        introStars.row.style.marginTop = 10;
        BuildIntroQuanta(col);
    }

    void BuildPause()
    {
        pauseScreen = Layer(root);
        pauseScreen.style.backgroundColor = new Color(0f, 0f, 0.02f, 0.6f);
        var col = Column(pauseScreen, 16f);
        var title = Text(col, Loc.T("PAUSED", "DURAKLATILDI"), 64, true, Color.white);
        title.style.letterSpacing = 8;
        pauseStrip = MakeStrip(col);
        pauseStrip.row.style.marginTop = 14;
        pauseStrip.row.style.minHeight = 46;

        var buttonsCol = Column(pauseScreen, 50f);
        Button(buttonsCol, ProcSprites.Arrow, Loc.T("RESUME", "DEVAM"), Pickup.OrbColor, true, () => gm.Resume());
        Button(buttonsCol, ProcSprites.TurnArrow, Loc.T("RESTART", "YENİDEN BAŞLA"), Color.white, false, () => gm.RetryLevel());
        Button(buttonsCol, ProcSprites.IndexTable, Loc.T("INDEX", "DİZİN"), Pickup.Gold, false, () => OpenIndex());
        Button(buttonsCol, null, Loc.T("MENU", "MENÜ"), Dim, false, () => gm.QuitToTitle());
    }

    void BuildComplete()
    {
        completeScreen = Layer(root);
        var col = Column(completeScreen, 30f);
        var titleRow = Row(col);
        completeTitle = Text(titleRow, "", 72, true, Pickup.Gold);
        completeTitle.style.letterSpacing = 6;
        completeCheck = Icon(titleRow, ProcSprites.Check, 64, Pickup.Gold);
        completeCheck.style.marginLeft = 18;
        completeCoins = MakePips(col, ProcSprites.Quanta, 34, 8, 700);
        completeCoins.row.style.marginTop = 20;
        BuildNeutrinoAward(col);
    }

    void BuildGameOver()
    {
        gameOverScreen = Layer(root);
        var col = Column(gameOverScreen, 7f);
        var title = Text(col, Loc.T("GAME OVER", "OYUN BİTTİ"), 72, true, Danger);
        title.style.letterSpacing = 6;
        gameOverLevel = Text(col, "", 28, true, Color.white);
        gameOverLevel.style.marginTop = 6;
        gameOverLevel.style.letterSpacing = 4;
        BuildPayout(col);

        // Two choices: replay this level with the run's upgrades, or a fresh run from level 1.
        gameOverButtons = Row(gameOverScreen);
        gameOverButtons.style.position = Position.Absolute;
        gameOverButtons.style.left = gameOverButtons.style.right = 0;
        gameOverButtons.style.top = Length.Percent(60);
        gameOverButtons.style.justifyContent = Justify.Center;
        gameOverButtons.style.alignItems = Align.FlexStart;

        var retryCol = Box(gameOverButtons);
        retryCol.style.alignItems = Align.Center;
        retryCol.style.marginLeft = retryCol.style.marginRight = 16;
        retryButton = Button(retryCol, ProcSprites.TurnArrow, "", Pickup.OrbColor, true, () => gm.RetryLevel());

        newRunColumn = Box(gameOverButtons);
        newRunColumn.style.alignItems = Align.Center;
        newRunColumn.style.marginLeft = newRunColumn.style.marginRight = 16;
        Button(newRunColumn, ProcSprites.Arrow, Loc.T("LEVEL 1", "SEVİYE 1"), Color.white, false, () => gm.NewRun()).root.style.marginTop = 13;

        var labCol = Box(gameOverButtons);
        labCol.style.alignItems = Align.Center;
        labCol.style.marginLeft = labCol.style.marginRight = 16;
        Button(labCol, ProcSprites.DataChip, Loc.T("LAB", "LABORATUVAR"), Lab.DataColor, false, () => OpenLab()).root.style.marginTop = 13;
    }

    // ---------------------------------------------------------------- update

    void LateUpdate()
    {
        if (root == null || gm == null) return;
        var st = gm.CurrentState;

        Show(hud, st != GameManager.State.Title && st != GameManager.State.Story);
        Show(titleScreen, st == GameManager.State.Title);
        Show(introScreen, st == GameManager.State.Playing && gm.LevelTime < 2.5f);
        Show(pauseScreen, st == GameManager.State.Paused);
        Show(completeScreen, st == GameManager.State.LevelComplete);
        Show(gameOverScreen, st == GameManager.State.GameOver && !labOpen && !chooserOpen);
        Show(upgradeScreen, st == GameManager.State.Upgrade);

        if (st != GameManager.State.Title && st != GameManager.State.Story) UpdateHud(st);
        UpdateIndex(st);
        UpdateLab(st);
        UpdateUpgradeWorld(st);
        UpdateAnnounce(st);
        UpdateStory(st);
        UpdateLesson(st);
        UpdateButtons();
        UpdateFade();   // GameUI.Title: the fade to black between screens (outlives them)
        if (st != GameManager.State.Title) titleWasShown = false;   // coming back to it plays the intro again

        switch (st)
        {
            case GameManager.State.Title:
            {
                UpdateTitle();   // GameUI.Title
                break;
            }

            case GameManager.State.Playing:
                if (gm.LevelTime < 2.5f)
                {
                    float t = gm.LevelTime;
                    float a = Mathf.Clamp01(Mathf.Min(t / 0.3f, (2.5f - t) / 0.6f));
                    introLevel.text = Loc.T("LEVEL ", "SEVİYE ") + gm.Level;
                    introLevel.style.opacity = a;
                    introStars.Set(gm.StarsNeeded, gm.StarsNeeded, Pickup.Gold, Pickup.Gold);
                    introStars.row.style.opacity = a;
                    UpdateIntroQuanta(t, a);
                    float pop = 1f + 0.25f * Mathf.Clamp01(1f - t / 0.25f);
                    introLevel.style.scale = new Scale(new Vector3(pop, pop, 1f));
                }
                break;

            case GameManager.State.Paused:
                UpdateStrip(pauseStrip);
                break;

            case GameManager.State.LevelComplete:
            {
                float a = Mathf.Clamp01(gm.StateTime / 0.3f);
                completeScreen.style.backgroundColor = new Color(0f, 0f, 0.02f, 0.3f * a);
                completeTitle.text = Loc.T("LEVEL ", "SEVİYE ") + gm.Level;
                completeTitle.style.opacity = a;
                completeCheck.style.opacity = a;
                int coins = gm.LevelCoins;
                // Coins pop in one by one.
                int shown = Mathf.Clamp(Mathf.FloorToInt((gm.StateTime - 0.4f) / 0.25f) + 1, 0, coins);
                completeCoins.Set(coins, shown, Pickup.CoinColor, Color.clear);
                UpdateNeutrinoAward(coins);
                break;
            }

            case GameManager.State.GameOver:
            {
                float a = Mathf.Clamp01(gm.StateTime / 0.5f);
                gameOverScreen.style.backgroundColor = new Color(0.03f, 0f, 0.02f, 0.6f * a);
                gameOverScreen.style.opacity = a;
                gameOverLevel.text = Loc.T("LEVEL ", "SEVİYE ") + gm.Level;
                retryButton.label.text = Loc.T("LEVEL ", "SEVİYE ") + gm.Level;
                UpdatePayout();
                Show(gameOverButtons, gm.StateTime > 0.8f);
                Show(newRunColumn, gm.Level > 1);
                break;
            }

            case GameManager.State.Upgrade:
            {
                // Picks still waiting (the one in the atom is already spent).
                bool refund = gm.ChoiceIndex >= gm.CoinChoices && gm.RefundTotal > 0;
                Color rc = GameManager.UpgradeColor(GameManager.CharacterCard(gm.ActiveCharacter));
                if (refund)
                    upgradePicks.Set(gm.RefundTotal, gm.RefundTotal - (gm.ChoiceIndex - gm.CoinChoices) - 1, rc, Faint);
                else
                    upgradePicks.Set(gm.CoinChoices, gm.CoinChoices - gm.ChoiceIndex - 1, Pickup.CoinColor, Faint);
                UpdateAtomPicker();
                break;
            }
        }
    }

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
        // Quanta unlocked this level pulse until collected (for the first few seconds).
        int nq = gm.LevelQuanta, fresh = gm.NewQuantaThisLevel;
        bool glowing = st == GameManager.State.Playing && fresh > 0 && gm.LevelTime < 8f;
        UpdateGoalPips(quantaGoal, Mathf.Max(nq, gm.LevelCoins), gm.LevelCoins, gdt,
                       glowing ? Mathf.Max(nq - fresh, gm.LevelCoins) : 0, glowing ? nq : 0);
        heartPips.Set(gm.MaxHealth, gm.Lives, Pickup.HeartColor, Faint);
        UpdateControlsHint(st);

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
