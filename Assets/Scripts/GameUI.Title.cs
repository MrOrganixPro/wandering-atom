using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The title screen, a "living atom": a big 3D atom on the left (TitleAtom3D: a breathing nucleus, three tilted
/// orbits with electrons racing round them and trails, rendered into the box), and on the right the
/// logo, the best level and the menu. The logo's letters drift in from all over and settle, and
/// the O in ATOM is an atom of its own, an electron circling it. Each time the title comes up it
/// plays in: the atom swells in, the letters gather, the buttons slide in one after another.
/// </summary>
public partial class GameUI
{
    const float TitleAtomSize = 560f;            // the big atom's box (px)

    VisualElement titleAtom, titleAtomGlow, titleOElectron, titleORing;
    TitleAtom3D titleAtom3D;                     // the atom itself, rendered in 3D into the box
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
        // The atom: a 3D nucleus, tilted orbits and electrons, rendered by its own camera into this box.
        if (titleAtom3D == null) titleAtom3D = TitleAtom3D.Create(1024);
        var view = new VisualElement();
        view.pickingMode = PickingMode.Ignore;
        view.style.position = Position.Absolute;
        view.style.left = view.style.top = 0f;
        view.style.width = view.style.height = TitleAtomSize;
        view.style.backgroundImage = Background.FromRenderTexture(titleAtom3D.Texture);
        titleAtom.Add(view);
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
                    // The O is no glyph but a thin orbital, slowly warping, with its electron riding
                    // it. The (invisible) letter stays only to keep the word's spacing.
                    l.style.color = Color.clear;
                    l.style.textShadow = new TextShadow { color = Color.clear };
                    titleORing = Box(holder);
                    titleORing.pickingMode = PickingMode.Ignore;
                    titleORing.style.position = Position.Absolute;
                    titleORing.style.left = titleORing.style.top = 0f;
                    titleORing.style.right = 4f;   // the letter's margin
                    titleORing.style.bottom = 0f;
                    titleORing.generateVisualContent += DrawTitleO;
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

    // The O of ATOM, drawn as an orbital: an ellipse the size of the letter that slowly
    // stretches and leans.
    const int TitleOSegments = 72;
    float titleOWarp;   // the warp's clock (unscaled seconds)

    /// <summary>The point at angle th on the O's orbital, warped as at time t, in r's space.</summary>
    static Vector2 TitleOPoint(Rect r, float th, float t)
    {
        // Always a clean ellipse: only its width, height and tilt drift, slowly and out of step,
        // so it stretches and leans like a wobbling orbital without ever losing its oval shape.
        float rx = r.width * 0.40f * (1f + 0.07f * Mathf.Sin(t * 1.1f));
        float ry = r.height * 0.33f * (1f + 0.06f * Mathf.Sin(t * 0.8f + 2f));
        float tilt = 7f * Mathf.Deg2Rad * Mathf.Sin(t * 0.6f + 0.5f);
        Vector2 c = new Vector2(r.width * 0.5f, r.height * 0.55f);
        Vector2 e = new Vector2(Mathf.Cos(th) * rx, -Mathf.Sin(th) * ry);
        float cs = Mathf.Cos(tilt), sn = Mathf.Sin(tilt);
        return c + new Vector2(e.x * cs - e.y * sn, e.x * sn + e.y * cs);
    }

    void DrawTitleO(MeshGenerationContext mgc)
    {
        Rect r = titleORing.contentRect;
        if (float.IsNaN(r.width) || r.width <= 1f) return;
        var p = mgc.painter2D;
        p.lineJoin = LineJoin.Round;
        // A soft glow under a thin bright line.
        for (int pass = 0; pass < 2; pass++)
        {
            p.strokeColor = pass == 0 ? WithAlpha(Pickup.OrbColor, 0.18f) : Color.Lerp(Pickup.OrbColor, Color.white, 0.25f);
            p.lineWidth = pass == 0 ? 9f : 3f;
            p.BeginPath();
            for (int i = 0; i < TitleOSegments; i++)
            {
                Vector2 q = TitleOPoint(r, i * Mathf.PI * 2f / TitleOSegments, titleOWarp);
                if (i == 0) p.MoveTo(q); else p.LineTo(q);
            }
            p.ClosePath();
            p.Stroke();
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
        titleAtomGlow.style.opacity = 0.8f + 0.2f * Mathf.Sin(ut * 1.3f);
        titleSpin += dt;
        if (titleAtom3D != null)
        {
            titleAtom3D.Breathe = breathe;
            titleAtom3D.Spin = titleSpin;
            titleAtom3D.Ping();   // keeps its camera rendering while the title shows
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
        // The O: its orbital warps, and its electron rides round it.
        if (titleOElectron != null)
        {
            titleOWarp = ut;
            titleORing.MarkDirtyRepaint();
            Rect r = titleORing.contentRect;
            if (!float.IsNaN(r.width) && r.width > 1f)
            {
                Vector2 p = TitleOPoint(r, ut * 2.6f, ut);
                titleOElectron.style.left = r.x + p.x - 17f;
                titleOElectron.style.top = r.y + p.y - 17f;
                float pulse = 1f + 0.08f * Mathf.Sin(ut * 5f);
                titleOElectron.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
                float show = Mathf.Clamp01((t - 1.2f) / 0.4f);
                titleOElectron.style.opacity = titlePushAge >= 0f ? 0f : show;   // gone once ATOM flies off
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
}

