using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The title screen, a "living atom": a big atom on the left (a breathing nucleus, three tilted
/// orbits with electrons racing round them, trails and a little fake depth), and on the right the
/// logo, the best level and the menu. The logo's letters drift in from all over and settle, and
/// the O in ATOM is an atom of its own, an electron circling it. Each time the title comes up it
/// plays in: the atom swells in, the letters gather, the buttons slide in one after another.
/// </summary>
public partial class GameUI
{
    const float TitleAtomSize = 560f;            // the big atom's box (px)
    const float TitleOrbitA = 262f, TitleOrbitB = 92f;   // its orbits' half axes (px)
    const int TitleTrail = 6;                    // dots behind each of its electrons

    VisualElement titleAtom, titleAtomGlow, titleNucleus, titleOElectron, titleORing;
    readonly VisualElement[] titleElectrons = new VisualElement[3];
    readonly VisualElement[][] titleTrails = new VisualElement[3][];
    Label titleBest;
    VisualElement titleBestRow, titleLangs;

    class TitleLetter
    {
        public Label label;
        public VisualElement root;   // the label, or the O's box
        public Vector2 from;         // where it drifts in from (px offset)
        public float spin, delay;
        public bool big;             // a letter of ATOM (it flies off to the selection screen)
    }
    readonly List<TitleLetter> titleLetters = new List<TitleLetter>();
    readonly List<MenuButton> titleButtons = new List<MenuButton>();
    float titleAge;                  // seconds since the title came up (drives the intro)
    bool titleWasShown;
    float titleSpin;                 // the big atom's electrons' phase

    const float MaxAnimStep = 0.05f;   // the intro and pushes never jump ahead more than this in a frame

    // PLAY: the selection screen arrives as the title is pushed aside, each thing off the side of
    // the screen it's on (the atom left; the logo, the menu and the language switch right), its
    // ATOM flying into the selection screen's heading.
    const float TitlePushTime = 0.4f;
    float titlePushAge = -1f;
    bool TitlePushing => titlePushAge >= 0f && titlePushAge < TitlePushTime;

    void BeginTitlePush()
    {
        titlePushAge = 0f;
        Sfx.Play("whoosh", 0.6f);
        // Hand ATOM over: where its letters are now, as one word.
        Rect all = Rect.zero;
        bool any = false;
        foreach (var L in titleLetters)
        {
            if (!L.big) continue;
            Rect b = L.root.worldBound;
            if (float.IsNaN(b.width)) continue;
            all = any ? Rect.MinMaxRect(Mathf.Min(all.xMin, b.xMin), Mathf.Min(all.yMin, b.yMin), Mathf.Max(all.xMax, b.xMax), Mathf.Max(all.yMax, b.yMax)) : b;
            any = true;
        }
        if (any) FlyAtomFrom(chooserScreen.WorldToLocal(all.center), 112f);
    }

    // The fade to black between screens (the selection screen into the game).
    VisualElement fadeLayer;
    float fadeAge = -1f, fadeInTime, fadeHold, fadeOutTime;

    void BuildFadeLayer()
    {
        fadeLayer = Layer(root);
        fadeLayer.pickingMode = PickingMode.Ignore;
        fadeLayer.style.backgroundColor = Color.black;
        fadeLayer.style.opacity = 0f;
        Show(fadeLayer, false);
    }

    /// <summary>Fades to black over 'inTime', holds a frame, and back over 'outTime' (one fade at a time).</summary>
    void FadeTo(float peak, float inTime, float outTime, float hold = 0f)
    {
        if (fadeAge >= 0f) return;
        fadeAge = 0f;
        fadeInTime = Mathf.Max(0.01f, inTime);
        fadeHold = Mathf.Max(0f, hold);   // fully dark this long before it lifts
        fadeOutTime = Mathf.Max(0.01f, outTime);
        fadeLayer.BringToFront();
    }

    void UpdateFade()
    {
        if (fadeAge < 0f) return;
        fadeAge += Mathf.Min(Time.unscaledDeltaTime, MaxAnimStep);
        float a = fadeAge < fadeInTime ? fadeAge / fadeInTime
                : fadeAge < fadeInTime + fadeHold ? 1f
                : 1f - (fadeAge - fadeInTime - fadeHold) / fadeOutTime;
        Show(fadeLayer, a > 0f);
        fadeLayer.style.opacity = Mathf.Clamp01(a);
        if (fadeAge >= fadeInTime + fadeHold + fadeOutTime) { fadeAge = -1f; Show(fadeLayer, false); }
    }

    void BuildTitle()
    {
        titleLetters.Clear();
        titleButtons.Clear();
        titleScreen = Layer(root);
        titleScreen.style.backgroundColor = new Color(0.004f, 0.006f, 0.03f, 0.78f);   // the game grid recedes

        BuildTitleAtom();

        // Right: the logo, the best level, the menu.
        var side = Box(titleScreen);
        side.style.position = Position.Absolute;
        side.style.left = Length.Percent(53);
        side.style.right = Length.Percent(4);
        side.style.top = Length.Percent(12);
        side.style.alignItems = Align.FlexStart;

        BuildTitleLogo(side);

        titleBestRow = Row(side);
        titleBestRow.style.marginTop = 14;
        titleBestRow.style.marginLeft = 6;
        var dot = Icon(titleBestRow, ProcSprites.Ball, 8, WithAlpha(Pickup.OrbColor, 0.8f));
        dot.style.marginRight = 10;
        titleBest = Text(titleBestRow, "", 16, true, Dim, TextAnchor.MiddleLeft);
        titleBest.style.letterSpacing = 3;

        var menu = Box(side);
        menu.style.marginTop = 26;
        menu.style.alignItems = Align.FlexStart;
        titleButtons.Add(Button(menu, ProcSprites.Arrow, Loc.T("PLAY", "OYNA"), Pickup.OrbColor, true, () => gm.NewRun()));
        titleButtons.Add(Button(menu, ProcSprites.IndexTable, Loc.T("INDEX", "DİZİN"), Pickup.Gold, false, () => OpenIndex()));
        titleButtons.Add(Button(menu, ProcSprites.DataChip, Loc.T("LAB", "LABORATUVAR"), Lab.DataColor, false, () => OpenLab()));
        titleButtons.Add(Button(menu, null, Loc.T("STORY", "HİKÂYE"), new Color(0.8f, 0.82f, 0.95f), false, () => gm.PlayStory()));
        var quit = Button(menu, null, Loc.T("QUIT", "ÇIKIŞ"), new Color(0.62f, 0.64f, 0.75f), false, () => gm.QuitApp());
        titleButtons.Add(quit);
        quitButtonRoot = quit.root;
        foreach (var b in titleButtons) b.root.style.width = b.primary ? 320 : 280;   // one column, one width

        // Top right: the language switch.
        var langs = Row(titleScreen);
        titleLangs = langs;
        langs.style.position = Position.Absolute;
        langs.style.right = 24;
        langs.style.top = 20;
        LanguageChip(langs, Language.English, "EN");
        LanguageChip(langs, Language.Turkish, "TR");
        Show(quitButtonRoot, GameManager.CanQuitApp);
        titleWasShown = false;   // a rebuild (a language change) plays the intro again
    }

    // ------------------------------------------------------------- the atom

    void BuildTitleAtom()
    {
        titleAtom = Box(titleScreen);
        titleAtom.pickingMode = PickingMode.Ignore;
        titleAtom.style.position = Position.Absolute;
        titleAtom.style.width = titleAtom.style.height = TitleAtomSize;
        titleAtom.style.left = Length.Percent(27);
        titleAtom.style.top = Length.Percent(52);
        titleAtom.style.marginLeft = titleAtom.style.marginTop = -TitleAtomSize * 0.5f;

        titleAtomGlow = AtomLayer(ProcSprites.Glow, 430f, 430f, WithAlpha(Pickup.OrbColor, 0.22f));
        for (int o = 0; o < 3; o++)
        {
            var ring = AtomLayer(ProcSprites.Ring, TitleOrbitA * 2f, TitleOrbitB * 2f, new Color(0.75f, 0.9f, 1f, 0.16f));
            ring.style.rotate = new Rotate(-o * 60f);   // tilted like QuantaOrbit (screen angles run clockwise)
        }
        titleNucleus = AtomLayer(ProcSprites.Nucleus, 118f, 118f, new Color(1f, 0.86f, 0.72f));
        for (int o = 0; o < 3; o++)
        {
            titleTrails[o] = new VisualElement[TitleTrail];
            for (int j = TitleTrail - 1; j >= 0; j--)
            {
                float size = 22f * (1f - 0.13f * (j + 1));
                titleTrails[o][j] = AtomLayer(ProcSprites.Ball, size, size, WithAlpha(Pickup.OrbColor, 0.5f));
            }
            titleElectrons[o] = AtomLayer(ProcSprites.Electron, 28f, 28f, Pickup.OrbColor);
        }
    }

    /// <summary>A w x h image centered in the big atom's box.</summary>
    VisualElement AtomLayer(Sprite sprite, float w, float h, Color tint)
    {
        var e = Icon(titleAtom, sprite, w, tint);
        e.style.height = h;
        e.pickingMode = PickingMode.Ignore;
        e.style.position = Position.Absolute;
        e.style.left = (TitleAtomSize - w) * 0.5f;
        e.style.top = (TitleAtomSize - h) * 0.5f;
        return e;
    }

    // ------------------------------------------------------------- the logo

    void BuildTitleLogo(VisualElement parent)
    {
        // WANDERING small above, ATOM big below; every letter on its own (they drift in), and the
        // O of ATOM an atom: the letter with an electron circling it.
        string[] words = { "WANDERING", "ATOM" };   // the game's name: the same in every language
        titleOElectron = titleORing = null;
        var rng = new System.Random(5);
        int index = 0;
        for (int w = 0; w < words.Length; w++)
        {
            var row = Row(parent);
            row.style.marginTop = w == 0 ? 0 : -8;
            float size = w == 0 ? 50f : 112f;
            foreach (char ch in words[w])
            {
                bool orbitedO = w == 1 && ch == 'O' && titleOElectron == null;
                VisualElement holder = row;
                if (orbitedO)
                {
                    holder = Box(row);
                    holder.style.overflow = Overflow.Visible;
                }
                var l = Text(holder, ch.ToString(), size, true, w == 0 ? new Color(0.82f, 0.9f, 1f) : Pickup.OrbColor);
                l.style.marginRight = w == 0 ? 7 : 4;
                l.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = w == 0 ? 6f : 14f,
                                                       color = WithAlpha(Pickup.OrbColor, w == 0 ? 0.35f : 0.6f) };
                if (orbitedO)
                {
                    // A faint tilted orbit round the O, and its electron: cyan, glowing.
                    titleORing = Icon(holder, ProcSprites.Ring, 10f, WithAlpha(Pickup.OrbColor, 0.35f));
                    titleORing.pickingMode = PickingMode.Ignore;
                    titleORing.style.position = Position.Absolute;
                    titleORing.style.rotate = new Rotate(25f);
                    var glow = Icon(holder, ProcSprites.Glow, 34f, WithAlpha(Pickup.OrbColor, 0.8f));
                    glow.pickingMode = PickingMode.Ignore;
                    glow.style.position = Position.Absolute;
                    titleOElectron = glow;
                    var core = Icon(glow, ProcSprites.Ball, 12f, Color.Lerp(Pickup.OrbColor, Color.white, 0.6f));
                    core.pickingMode = PickingMode.Ignore;
                    core.style.position = Position.Absolute;
                    core.style.left = core.style.top = 11f;
                }
                float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = 60f + 70f * (float)rng.NextDouble();
                titleLetters.Add(new TitleLetter
                {
                    label = l,
                    root = orbitedO ? holder : l,
                    from = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist,
                    spin = ((float)rng.NextDouble() * 2f - 1f) * 30f,
                    delay = 0.05f + index * 0.045f,
                    big = w == 1,
                });
                index++;
            }
        }
    }

    // ------------------------------------------------------------- every frame

    void UpdateTitle()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, MaxAnimStep), ut = Time.unscaledTime;   // (a hitch can't skip the intro)
        if (!titleWasShown) { titleWasShown = true; titleAge = 0f; titlePushAge = -1f; }
        titleAge += dt;
        float t = titleAge;

        // The atom swells in, then breathes and bobs; its electrons race round, with depth.
        float atomIn = BackOut(Mathf.Clamp01((t - 0.05f) / 0.8f), 1.4f);
        float bob = 6f * Mathf.Sin(ut * 0.8f);
        if (titlePushAge >= 0f) titlePushAge += dt;
        float push = titlePushAge >= 0f ? Mathf.Pow(Mathf.Clamp01(titlePushAge / TitlePushTime), 2f) : 0f;   // eased in: shoved
        float W = root.resolvedStyle.width;
        if (float.IsNaN(W) || W <= 0f) W = 1280f;
        float scale = Mathf.LerpUnclamped(0.6f, 1f, atomIn);
        titleAtom.style.opacity = Mathf.Clamp01((t - 0.05f) / 0.35f);
        titleAtom.style.scale = new Scale(new Vector3(scale, scale, 1f));
        titleAtom.style.translate = new Translate(-0.75f * W * push, bob);   // pushed off the left
        float breathe = 1f + 0.035f * Mathf.Sin(ut * 2.1f) + 0.02f * Mathf.Sin(ut * 3.7f);
        titleNucleus.style.scale = new Scale(new Vector3(breathe, breathe, 1f));
        titleAtomGlow.style.opacity = 0.8f + 0.2f * Mathf.Sin(ut * 1.3f);
        titleSpin += dt;
        for (int o = 0; o < 3; o++)
        {
            float speed = 1.15f + 0.2f * o;
            float th = titleSpin * speed + o * 2.1f;
            PlaceOnTitleOrbit(titleElectrons[o], o, th, 28f, true);
            for (int j = 0; j < TitleTrail; j++)
            {
                var d = titleTrails[o][j];
                float size = 22f * (1f - 0.13f * (j + 1));
                PlaceOnTitleOrbit(d, o, th - 0.09f * (j + 1), size, false);
                d.style.opacity = d.style.opacity.value * 0.5f * (1f - (j + 1) / (TitleTrail + 1f));
            }
        }

        // The logo: letters drift in from all over and settle, then bob gently, out of step.
        for (int i = 0; i < titleLetters.Count; i++)
        {
            var L = titleLetters[i];
            float k = Mathf.Clamp01((t - 0.25f - L.delay) / 0.85f);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            Vector2 off = L.from * (1f - e);
            float idle = k >= 1f ? 2.5f * Mathf.Sin(ut * 1.4f + i * 0.55f) : 0f;
            L.root.style.translate = new Translate(off.x + 0.6f * W * push, off.y + idle);
            L.root.style.rotate = new Rotate(L.spin * (1f - e));
            L.root.style.opacity = Mathf.Clamp01(k * 2.5f) * (L.big && titlePushAge >= 0f ? 0f : 1f);
        }
        // The O's electron: round it on a tilted ellipse, dimmer and smaller when "behind" it.
        if (titleOElectron != null)
        {
            var oBox = titleOElectron.parent;
            float w = oBox.resolvedStyle.width, h = oBox.resolvedStyle.height;
            if (!float.IsNaN(w) && !float.IsNaN(h) && w > 1f)
            {
                // The orbit: an ellipse round the O, tilted 25 degrees (screen angles run clockwise,
                // so the electron's path uses -25).
                float ra = w * 0.66f, rb = h * 0.2f, cy = h * 0.55f;
                titleORing.style.width = ra * 2f;
                titleORing.style.height = rb * 2f;
                titleORing.style.left = w * 0.5f - ra;
                titleORing.style.top = cy - rb;
                float a = ut * 3.2f, tilt = -25f * Mathf.Deg2Rad;
                Vector2 p = new Vector2(Mathf.Cos(a) * ra, Mathf.Sin(a) * rb);
                p = new Vector2(p.x * Mathf.Cos(tilt) - p.y * Mathf.Sin(tilt), p.x * Mathf.Sin(tilt) + p.y * Mathf.Cos(tilt));
                float front = 0.5f + 0.5f * Mathf.Sin(a);
                float sc = 0.7f + 0.3f * front;
                titleOElectron.style.scale = new Scale(new Vector3(sc, sc, 1f));
                titleOElectron.style.left = w * 0.5f + p.x - 17f;
                titleOElectron.style.top = cy + p.y - 17f;
                float show = Mathf.Clamp01((t - 1.2f) / 0.4f);
                titleOElectron.style.opacity = show * (0.4f + 0.6f * front);
                bool handedOver = titlePushAge >= 0f;   // ATOM has flown off to the selection screen
                titleORing.style.opacity = handedOver ? 0f : show;
                if (handedOver) titleOElectron.style.opacity = 0f;
            }
        }

        // The best level fades in, then the buttons slide in one after another.
        titleBest.text = gm.BestLevel > 1 ? Loc.T("BEST  LEVEL  ", "EN YÜKSEK  SEVİYE  ") + gm.BestLevel : Loc.T("A NEW ATOM", "YENİ BİR ATOM");
        titleBestRow.style.opacity = Mathf.Clamp01((t - 0.9f) / 0.4f);
        titleBestRow.style.translate = new Translate(0.6f * W * push, 0f);
        titleLangs.style.translate = new Translate(0.6f * W * push, 0f);   // everything on the right goes right
        for (int i = 0; i < titleButtons.Count; i++)
        {
            float k = Mathf.Clamp01((t - 0.75f - i * 0.08f) / 0.45f);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            float away = Mathf.Pow(Mathf.Clamp01((titlePushAge - i * 0.03f) / TitlePushTime), 2f);   // one after another
            if (titlePushAge < 0f) away = 0f;
            titleButtons[i].root.style.opacity = k;
            titleButtons[i].root.style.translate = new Translate(48f * (1f - e) + 0.6f * W * away, 0f);
        }
    }

    /// <summary>Puts one of the big atom's electrons (or trail dots) on orbit o at angle th, with depth.</summary>
    static void PlaceOnTitleOrbit(VisualElement e, int o, float th, float size, bool head)
    {
        Vector2 p = QuantaOrbit.Point(o, th, TitleOrbitA, TitleOrbitB);
        float depth = Mathf.Sin(th);   // the far half of the orbit, "behind" the nucleus
        float s = size * (0.85f + 0.15f * -depth);
        e.style.width = e.style.height = s;
        e.style.left = TitleAtomSize * 0.5f + p.x - s * 0.5f;
        e.style.top = TitleAtomSize * 0.5f - p.y - s * 0.5f;
        e.style.opacity = head ? 0.65f + 0.35f * -depth : 0.55f + 0.45f * -depth;
    }
}
