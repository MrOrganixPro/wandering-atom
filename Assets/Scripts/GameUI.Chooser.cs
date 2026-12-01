using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// The selection screen ("pick your ATOM"), opened by PLAY. A row of eight tokens: the plain atom
/// and all seven characters (the ones not researched shown as silhouettes). They start packed in
/// the middle and spread out. Nothing is picked at first, so START is greyed out; tapping a token
/// grows its ring, and a speech-bubble panel (sharp, drifting corners, charged edges, its tail on
/// the token) flickers on with a buzz to tell what it is. START then plays the way into the game:
/// everything is pushed away, the panel flares and fades, the light dims, the background orbits
/// swell past the screen, and it fades to the game.
///
/// From the title it arrives with the title pushed aside, the logo's ATOM flying into the heading
/// (GameUI.Title). Mouse / touch only: click an atom to pick it, START to begin, BACK to go back.
/// </summary>
public partial class GameUI
{
    const float TokenSize = 84f;
    const float PanelIconScale = 1.7f;    // the picked one's icon in the panel, from the upgrade icon's size
    const float PanelMargin = 18f;        // the panel's outline sits this far out from its contents
    const float PanelDrift = 10f;         // ...and its corners drift inward by up to this much
    const float SpreadTime = 0.42f;       // the tokens fanning out from the middle
    const float StartTime = 2.05f;        // START to the game: push away, flare, dim, dive, black, fade in
    const float StartFadeOut = 1.05f;     // ...the screen starts going black here,
    const float StartBlack = 1.4f;        // ...is fully black here,
    const float StartGo = 1.75f;          // ...and the run starts at the end of the black hold, then it lifts

    VisualElement chooserScreen, chooserTokens, chooserBottom, chooserHead, panelArea, panelFrame, panelContent;
    VisualElement panelIcon, panelResearch;
    Label panelTag, panelName, panelDesc, headAtom, headPrefix, headSuffix;
    MenuButton startButton;
    readonly VisualElement[] chooserOrbits = new VisualElement[3];
    bool chooserOpen;

    class ChooserToken
    {
        public GameManager.Character character;
        public bool unlocked, discovered;
        public VisualElement root, ring;
        public Color color;
        public float wobble, sel;          // sel: 0..1 how picked it looks (grows in, shrinks out)
        public bool hover;
    }

    readonly List<ChooserToken> tokens = new List<ChooserToken>();
    int chooserSel = -1;
    float chooserAge, spreadFrom, panelAge = -1f, startAge = -1f;
    Color chooserTint = Color.clear;
    IconStage panelStage;
    GameManager.Character startAs;

    public static void OpenChooser()
    {
        if (instance != null) instance.ShowChooser();
    }

    bool Starting => startAge >= 0f;

    // ------------------------------------------------------------- build

    void BuildChooser()
    {
        chooserScreen = Layer(root);
        chooserScreen.pickingMode = PickingMode.Position;
        chooserScreen.style.backgroundColor = new Color(0f, 0f, 0.02f, 0.9f);

        // Three faint orbits behind everything (the way in dives through them).
        for (int i = 0; i < chooserOrbits.Length; i++)
        {
            var o = Box(chooserScreen);
            o.pickingMode = PickingMode.Ignore;
            o.style.position = Position.Absolute;
            o.style.width = 980;
            o.style.height = 330;
            o.style.left = Length.Percent(50);
            o.style.top = Length.Percent(46);
            o.style.marginLeft = -490;
            o.style.marginTop = -165;
            o.style.backgroundImage = new StyleBackground(ProcSprites.Ring);
            chooserOrbits[i] = o;
        }

        // "PICK YOUR ATOM" (in Turkish "ATOMUNU SEÇ"): ATOM is the title's word, flown in.
        chooserHead = Column(chooserScreen, 7f);
        var headRow = Row(chooserHead);
        headPrefix = Text(headRow, Loc.T("PICK YOUR", ""), 40, true, Color.white);
        headPrefix.style.letterSpacing = 5;
        headPrefix.style.marginRight = Loc.Current == Language.Turkish ? 0 : 18;   // (a trailing space would be dropped)
        headAtom = Text(headRow, "ATOM", 56, true, Pickup.OrbColor);
        headAtom.style.letterSpacing = 4;
        headAtom.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = 12f, color = WithAlpha(Pickup.OrbColor, 0.6f) };
        headSuffix = Text(headRow, Loc.T("", "UNU SEÇ"), 40, true, Color.white);
        headSuffix.style.letterSpacing = 5;

        BuildInfoPanel();

        // The tokens: always eight, always one row.
        var row = Column(chooserScreen, 63f);
        chooserTokens = Row(row);
        chooserTokens.style.justifyContent = Justify.Center;

        chooserBottom = Column(chooserScreen, 81f);
        var buttonsRow = Row(chooserBottom);
        Button(buttonsRow, null, Loc.T("BACK", "GERİ"), Dim, false, HideChooser);
        startButton = Button(buttonsRow, ProcSprites.Arrow, Loc.T("START", "BAŞLA"), Pickup.OrbColor, true, TryStart);

        BuildFlyingAtom();
        Show(chooserScreen, false);
    }

    // ------------------------------------------------------------- the info panel

    void BuildInfoPanel()
    {
        // Where it sits: centered above the tokens. The frame (drawn) is the contents plus a margin.
        panelArea = Box(chooserScreen);
        panelArea.pickingMode = PickingMode.Ignore;
        panelArea.style.position = Position.Absolute;
        panelArea.style.left = Length.Percent(50);
        panelArea.style.top = Length.Percent(19);
        panelArea.style.width = 720;
        panelArea.style.marginLeft = -360;

        panelFrame = Box(panelArea);
        panelFrame.pickingMode = PickingMode.Ignore;
        panelFrame.style.position = Position.Absolute;
        panelFrame.style.left = panelFrame.style.right = panelFrame.style.top = panelFrame.style.bottom = 0;
        panelFrame.generateVisualContent += DrawInfoPanel;

        panelContent = Row(panelArea);
        panelContent.pickingMode = PickingMode.Ignore;
        panelContent.style.paddingLeft = panelContent.style.paddingRight = PanelMargin + 14;
        panelContent.style.paddingTop = panelContent.style.paddingBottom = PanelMargin + 10;
        panelIcon = Box(panelContent);
        panelIcon.style.width = panelIcon.style.height = 150;
        panelIcon.style.alignItems = Align.Center;
        panelIcon.style.justifyContent = Justify.Center;
        panelIcon.style.flexShrink = 0;
        var info = Box(panelContent);
        info.style.flexGrow = 1;
        info.style.flexShrink = 1;
        info.style.marginLeft = 20;
        info.style.justifyContent = Justify.Center;
        panelTag = Text(info, "", 13, true, CardGold, TextAnchor.MiddleLeft);
        panelTag.style.letterSpacing = 4;
        panelName = Text(info, "", 32, true, Color.white, TextAnchor.MiddleLeft);
        panelName.style.marginTop = 2;
        panelDesc = Text(info, "", 16, false, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft, true);
        panelDesc.style.marginTop = 6;
        panelDesc.style.maxWidth = 440;
        panelResearch = Row(info);
        panelResearch.style.marginTop = 10;
        panelResearch.style.flexWrap = Wrap.Wrap;
        panelArea.style.opacity = 0f;
    }

    /// <summary>
    /// The speech bubble: a sharp quad whose corners drift (always clear of the text), a tail
    /// down to the picked token, and charged edges: a crisp line in its color with small arcs
    /// crawling along it and crackling.
    /// </summary>
    readonly List<Vector2> panelOutline = new List<Vector2>(7);

    void DrawInfoPanel(MeshGenerationContext mgc)
    {
        if (chooserSel < 0 || chooserSel >= tokens.Count) return;
        Rect r = panelFrame.contentRect;
        if (float.IsNaN(r.width) || r.width < 10f) return;
        ChooserToken tk = tokens[chooserSel];
        float ut = GameTime.UnscaledTime;
        float flare = Starting ? Mathf.Clamp01(startAge / 0.35f) : 0f;   // the way in: it lights up
        Color edge = Color.Lerp(tk.unlocked ? tk.color : new Color(0.6f, 0.62f, 0.72f), Color.white, 0.6f * flare);

        // The four corners, each drifting inward on its own slow path.
        Vector2 Corner(int i, float x, float y, float sx, float sy)
        {
            float a = 0.5f + 0.5f * Mathf.Sin(ut * (0.7f + 0.13f * i) + i * 1.9f);
            float b = 0.5f + 0.5f * Mathf.Sin(ut * (0.55f + 0.11f * i) + i * 3.1f);
            return new Vector2(x + sx * PanelDrift * a, y + sy * PanelDrift * b);
        }
        Vector2 tl = Corner(0, r.xMin, r.yMin, 1, 1), tr = Corner(1, r.xMax, r.yMin, -1, 1);
        Vector2 br = Corner(2, r.xMax, r.yMax, -1, -1), bl = Corner(3, r.xMin, r.yMax, 1, -1);

        // The tail: from the bottom edge, as near above the token as it can, down to the token.
        Vector2 tip = new Vector2(r.center.x, r.yMax + 40f);
        Rect tb = tk.ring.worldBound;
        if (!float.IsNaN(tb.width) && tb.width > 0f) tip = panelFrame.WorldToLocal(new Vector2(tb.center.x, tb.yMin - 6f));
        float baseX = Mathf.Clamp(tip.x, Mathf.Max(bl.x, tl.x) + 30f, Mathf.Min(br.x, tr.x) - 30f);
        float k0 = Mathf.InverseLerp(bl.x, br.x, baseX - 16f), k1 = Mathf.InverseLerp(bl.x, br.x, baseX + 16f);
        Vector2 baseL = Vector2.Lerp(bl, br, k0), baseR = Vector2.Lerp(bl, br, k1);

        var outline = panelOutline;   // (reused: this draws every frame)
        outline.Clear();
        outline.Add(tl); outline.Add(tr); outline.Add(br); outline.Add(baseR); outline.Add(tip); outline.Add(baseL); outline.Add(bl);
        var p = mgc.painter2D;
        p.fillColor = new Color(0.035f + 0.15f * flare, 0.045f + 0.17f * flare, 0.09f + 0.18f * flare, 0.92f);
        p.BeginPath();
        p.MoveTo(outline[0]);
        for (int i = 1; i < outline.Count; i++) p.LineTo(outline[i]);
        p.ClosePath();
        p.Fill();

        // The crisp edge...
        p.lineJoin = LineJoin.Miter;
        p.strokeColor = WithAlpha(edge, 0.9f);
        p.lineWidth = 1.6f + 1.2f * flare;
        p.BeginPath();
        p.MoveTo(outline[0]);
        for (int i = 1; i < outline.Count; i++) p.LineTo(outline[i]);
        p.ClosePath();
        p.Stroke();

        // ...and the charge on it: a jittery line along every side, bunched into small arcs that
        // crawl along and flicker (a new crackle every few frames).
        var rng = new System.Random(Time.frameCount / 3);
        p.lineWidth = 1.1f;
        p.strokeColor = WithAlpha(Color.Lerp(edge, Color.white, 0.55f), 0.75f);
        for (int s = 0; s < outline.Count; s++)
        {
            Vector2 a = outline[s], b = outline[(s + 1) % outline.Count];
            float len = Vector2.Distance(a, b);
            if (len < 4f) continue;
            Vector2 dir = (b - a) / len, nrm = new Vector2(-dir.y, dir.x);
            float arcAt = Mathf.Repeat(ut * 0.35f + s * 0.37f, 1f) * len;   // an arc crawling along
            int n = Mathf.Max(2, Mathf.CeilToInt(len / 10f));
            p.BeginPath();
            for (int i = 0; i <= n; i++)
            {
                float d = len * i / n;
                float near = Mathf.Clamp01(1f - Mathf.Abs(d - arcAt) / 36f);
                float amp = 0.7f + 4.5f * near * near;
                float off = i == 0 || i == n ? 0f : ((float)rng.NextDouble() * 2f - 1f) * amp;
                Vector2 pt = a + dir * d + nrm * off;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.Stroke();
        }
    }

    // ------------------------------------------------------------- the flying ATOM

    Label flyingAtom;
    Vector2 flyFrom;
    float flyFromSize, flyAge = -1f;

    void BuildFlyingAtom()
    {
        flyingAtom = Text(chooserScreen, "ATOM", 112, true, Pickup.OrbColor);
        flyingAtom.style.position = Position.Absolute;
        flyingAtom.style.letterSpacing = 4;
        flyingAtom.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = 14f, color = WithAlpha(Pickup.OrbColor, 0.6f) };
        Show(flyingAtom, false);
    }

    /// <summary>The title hands over its ATOM: 'from' is its center on screen (panel coordinates), at 'size'.</summary>
    void FlyAtomFrom(Vector2 from, float size)
    {
        flyFrom = from;
        flyFromSize = size;
        flyAge = 0f;
        Show(flyingAtom, true);
    }

    const float AtomFlyTime = 0.5f;   // the title's ATOM flying into the heading

    /// <summary>
    /// 0 to 1 like a spring let go: it rushes most of the way at once, slows as it gets there,
    /// carries on a little past (about 9%) and eases back (an underdamped spring, settled by 1).
    /// </summary>
    static float AtomSpring(float k)
    {
        if (k >= 1f) return 1f;
        const float zeta = 0.6f, omega = 9f;
        float wd = omega * Mathf.Sqrt(1f - zeta * zeta);
        return 1f - Mathf.Exp(-zeta * omega * k) * (Mathf.Cos(wd * k) + zeta * omega / wd * Mathf.Sin(wd * k));
    }

    void UpdateFlyingAtom(float dt)
    {
        if (flyAge < 0f) { headAtom.style.opacity = 1f; return; }
        flyAge += dt;
        Rect to = headAtom.worldBound;
        headAtom.style.opacity = 0f;
        if (float.IsNaN(to.width) || to.width <= 0f) { flyingAtom.style.opacity = 0f; return; }
        float k = Mathf.Clamp01((flyAge - 0.02f) / AtomFlyTime);
        float e = AtomSpring(k);                                  // a rush, easing in, a touch past, and back
        Vector2 toC = chooserScreen.WorldToLocal(to.center);
        float arc = Mathf.Sin(Mathf.PI * Mathf.Clamp01(e));
        Vector2 c = Vector2.LerpUnclamped(flyFrom, toC, e) + new Vector2(0f, -40f * arc);   // a slight arc
        float sk = Mathf.Clamp01(k / 0.45f);
        float size = Mathf.Lerp(flyFromSize, 56f, 1f - (1f - sk) * (1f - sk) * (1f - sk));
        flyingAtom.style.fontSize = size;
        Rect mine = flyingAtom.layout;
        float w = float.IsNaN(mine.width) ? size * 2.6f : mine.width, h = float.IsNaN(mine.height) ? size : mine.height;
        flyingAtom.style.left = c.x - w * 0.5f;
        flyingAtom.style.top = c.y - h * 0.5f;
        flyingAtom.style.opacity = 1f;
        if (k >= 1f)
        {
            flyAge = -1f;
            Show(flyingAtom, false);
            headAtom.style.opacity = 1f;
        }
    }

    // ------------------------------------------------------------- open / close

    void ShowChooser()
    {
        if (chooserOpen || labOpen || indexOpen) return;
        chooserOpen = true;
        chooserAge = 0f;
        startAge = -1f;
        chooserTokens.Clear();
        tokens.Clear();
        AddToken(GameManager.Character.None, true, true);
        foreach (GameManager.Character c in Lab.Characters)
        {
            LabPerk unlock = UnlockPerkOf(c);
            AddToken(c, Lab.CharacterUnlocked(c), Lab.Discovered(unlock));
        }
        chooserSel = -1;
        panelAge = -1f;
        panelStage = null;
        panelArea.style.opacity = 0f;
        foreach (var o in chooserOrbits) o.style.scale = new Scale(Vector3.one);
        chooserHead.style.translate = chooserBottom.style.translate = chooserTokens.style.translate = new Translate(0f, 0f);
        chooserHead.style.opacity = chooserBottom.style.opacity = chooserTokens.style.opacity = 1f;

        // From the title it arrives as the title is pushed aside, its ATOM flying in.
        bool fromTitle = gm.CurrentState == GameManager.State.Title;
        spreadFrom = fromTitle ? 0.18f : 0.05f;
        if (fromTitle) BeginTitlePush();
        else Sfx.Play("uiOpen", 0.5f);
    }

    void HideChooser()
    {
        if (Starting) return;
        bool wasOpen = chooserOpen;
        chooserOpen = false;
        flyAge = -1f;
        Show(flyingAtom, false);
        if (wasOpen) titleWasShown = false;   // back on the title: it plays its intro again
    }

    /// <summary>The Lab perk that unlocks a character.</summary>
    static LabPerk UnlockPerkOf(GameManager.Character c)
    {
        foreach (LabPerk p in System.Enum.GetValues(typeof(LabPerk)))
            if (Lab.CharacterOf(p) == c) return p;
        return default;
    }

    // ------------------------------------------------------------- tokens

    void AddToken(GameManager.Character c, bool unlocked, bool discovered)
    {
        bool plain = c == GameManager.Character.None;
        GameManager.UpgradeType card = GameManager.CharacterCard(c);
        var tk = new ChooserToken
        {
            character = c, unlocked = unlocked, discovered = discovered,
            color = plain ? Pickup.OrbColor : GameManager.UpgradeColor(card),
        };
        int index = tokens.Count;

        var e = new VisualElement { pickingMode = PickingMode.Position };
        e.style.width = TokenSize + 26;
        e.style.alignItems = Align.Center;
        e.style.opacity = 0f;
        var ring = Box(e);
        ring.style.width = ring.style.height = TokenSize;
        ring.style.alignItems = Align.Center;
        ring.style.justifyContent = Justify.Center;
        Radius(ring, TokenSize * 0.5f);
        Sprite icon = plain ? ProcSprites.Electron : IconFor(card);
        if (unlocked) Icon(ring, icon, 46, tk.color);
        else if (discovered) Icon(ring, icon, 46, new Color(0.35f, 0.38f, 0.48f, 0.55f));   // a silhouette
        else Text(ring, "?", 34, true, WithAlpha(Color.white, 0.3f));
        string name = plain ? Loc.T("ATOM", "ATOM") : discovered ? GameManager.UpgradeTitle(card) : "???";
        var label = Text(e, name, 13, true, unlocked ? tk.color : WithAlpha(Color.white, 0.35f), TextAnchor.MiddleCenter);
        label.style.marginTop = 6;
        label.style.letterSpacing = 1;

        // Hover only lights it up; a tap (or click) picks it.
        e.RegisterCallback<PointerEnterEvent>(_ => tk.hover = true);
        e.RegisterCallback<PointerLeaveEvent>(_ => tk.hover = false);
        e.RegisterCallback<PointerDownEvent>(ev => { if (ev.button == 0 && !Starting) SelectToken(index); });
        tk.root = e;
        tk.ring = ring;
        tokens.Add(tk);
        chooserTokens.Add(e);
    }

    /// <summary>Picks token i: its ring grows in, the panel flickers on (or over) with a buzz.</summary>
    void SelectToken(int i)
    {
        if (i < 0 || i >= tokens.Count) return;
        if (i == chooserSel) { PlayStage(panelStage); return; }
        chooserSel = i;
        FillInfoPanel(tokens[i]);
        panelAge = 0f;
        Sfx.Play("buzz", 0.5f);
        if (panelStage != null && tokens[i].unlocked) PlayStage(panelStage);
    }

    /// <summary>START: off into the game as the picked one, if it's been researched.</summary>
    void TryStart()
    {
        if (Starting) return;
        if (chooserSel < 0 || chooserSel >= tokens.Count || !tokens[chooserSel].unlocked)
        {
            if (chooserSel >= 0 && chooserSel < tokens.Count) tokens[chooserSel].wobble = 1f;
            Sfx.Play("full", 0.5f);
            return;
        }
        startAs = tokens[chooserSel].character;
        startAge = 0f;
        Sfx.Play("startPick", 0.9f);
        fadeLayer.BringToFront();
    }

    // ------------------------------------------------------------- the panel's contents

    void FillInfoPanel(ChooserToken tk)
    {
        bool plain = tk.character == GameManager.Character.None;
        GameManager.UpgradeType card = GameManager.CharacterCard(tk.character);
        panelIcon.Clear();
        panelResearch.Clear();
        panelStage = null;

        if (plain)
        {
            Icon(panelIcon, ProcSprites.Electron, StageSize * PanelIconScale, tk.color);
            panelTag.text = Loc.T("THE USUAL START", "HER ZAMANKİ BAŞLANGIÇ");
            panelTag.style.color = WithAlpha(Color.white, 0.6f);
            panelName.text = Loc.T("ATOM", "ATOM");
            panelDesc.text = Loc.T("A plain atom, no trait. Everything it becomes comes from the upgrades you pick along the way.",
                                   "Özelliksiz, sade bir atom. Ne olacağı yolda seçtiğin güçlendirmelere bağlı.");
        }
        else if (tk.unlocked)
        {
            panelStage = BuildStage(panelIcon, card, tk.color);   // the same animated icon as on the upgrade screen
            SetScale(panelStage.root, PanelIconScale);
            panelTag.text = Loc.T("ATOM TRAIT", "ATOM ÖZELLİĞİ");
            panelTag.style.color = CardGold;
            panelName.text = GameManager.UpgradeTitle(card);
            panelDesc.text = OneLine(gm.IndexDescription(card));
            foreach (LabPerk p in System.Enum.GetValues(typeof(LabPerk)))
                if (UpgradeOwner(p) == tk.character) ResearchChip(p);
        }
        else
        {
            Icon(panelIcon, tk.discovered ? IconFor(card) : ProcSprites.Quanta, StageSize * PanelIconScale, new Color(0.3f, 0.33f, 0.42f, 0.5f));
            panelTag.text = Loc.T("NOT RESEARCHED", "ARAŞTIRILMADI");
            panelTag.style.color = WithAlpha(Color.white, 0.45f);
            if (tk.discovered)
            {
                LabPerk unlock = UnlockPerkOf(tk.character);
                panelName.text = GameManager.UpgradeTitle(card);
                panelDesc.text = OneLine(gm.IndexDescription(card))
                    + Loc.T("\n\nResearch it in the Lab to start as it (" + Lab.NextCost(unlock) + " Data).",
                            "\n\nOnunla başlamak için Laboratuvarda araştır (" + Lab.NextCost(unlock) + " Veri).");
            }
            else
            {
                panelName.text = "???";
                panelDesc.text = Loc.T("Not discovered yet. Meet it in a run, then research it in the Lab.",
                                       "Henüz keşfedilmedi. Bir oyunda onunla karşılaş, sonra Laboratuvarda araştır.");
            }
        }
        panelName.style.color = tk.unlocked ? tk.color : WithAlpha(Color.white, 0.5f);
        Show(panelResearch, panelResearch.childCount > 0);
    }

    /// <summary>An Index description (written as short lines) as one line: "lead: a · b · c".</summary>
    static string OneLine(string text) => text.Replace(":\n", ": ").Replace("\n", " · ");

    /// <summary>One of the character's Lab upgrades in the panel: its icon and name.</summary>
    void ResearchChip(LabPerk p)
    {
        bool has = Lab.Has(p);
        Color c = has ? PerkColor(p) : WithAlpha(Color.white, 0.3f);
        var chip = Row(panelResearch);
        chip.style.marginRight = 10;
        chip.style.marginBottom = 6;
        chip.style.paddingLeft = chip.style.paddingRight = 10;
        chip.style.paddingTop = chip.style.paddingBottom = 4;
        chip.style.backgroundColor = WithAlpha(has ? c : Panel, has ? 0.14f : 0.6f);
        Border(chip, 1f, WithAlpha(c, has ? 0.7f : 0.35f));   // sharp, like the panel
        Icon(chip, PerkIcon(p), 18, c).style.marginRight = 6;
        Text(chip, PerkName(p), 12, true, c);
    }

    // ------------------------------------------------------------- every frame

    void UpdateChooser()
    {
        if (chooserScreen == null) return;
        Show(chooserScreen, chooserOpen);
        if (!chooserOpen) return;
        float dt = Mathf.Min(GameTime.UnscaledDeltaTime, MaxAnimStep), ut = GameTime.UnscaledTime;
        chooserAge += dt;
        UpdateStage(panelStage, dt);
        UpdateFlyingAtom(dt);

        // Arriving from the title: the screen darkens in over it while it's pushed aside.
        float arrive = TitlePushing ? Mathf.Clamp01(titlePushAge / TitlePushTime) : 1f;

        // The tokens fan out from the middle, the picked one's ring grows in, a "no" shakes one.
        Rect row = chooserTokens.worldBound;
        for (int i = 0; i < tokens.Count; i++)
        {
            ChooserToken tk = tokens[i];
            float k = Mathf.Clamp01((chooserAge - spreadFrom) / SpreadTime);
            float e = BackOut(k, 1.2f);
            Rect b = tk.root.worldBound;
            float packed = !float.IsNaN(b.width) && !float.IsNaN(row.width) ? row.center.x - b.center.x : 0f;
            tk.wobble = Mathf.MoveTowards(tk.wobble, 0f, dt * 3f);
            tk.root.style.translate = new Translate(packed * (1f - e) + 7f * tk.wobble * Mathf.Sin(ut * 50f), 0f);
            tk.root.style.opacity = Mathf.Clamp01(k * 3f);
            tk.sel = Mathf.MoveTowards(tk.sel, i == chooserSel ? 1f : 0f, dt * 6f);
            StyleToken(tk);
        }

        // START is unavailable (greyed) until a researched one is picked.
        startButton.disabled = chooserSel < 0 || !tokens[chooserSel].unlocked;
        chooserBottom.style.opacity = Mathf.Clamp01((chooserAge - spreadFrom) / 0.3f);
        headPrefix.style.opacity = headSuffix.style.opacity = Mathf.Clamp01((chooserAge - 0.15f) / 0.25f);

        // The panel: flickers on like neon (in time with the buzz), then holds.
        if (panelAge >= 0f)
        {
            panelAge += dt;
            float a = panelAge < 0.03f ? 0.7f : panelAge < 0.055f ? 0.1f : panelAge < 0.08f ? 0.85f : panelAge < 0.11f ? 0.2f
                    : Mathf.Clamp01(0.4f + (panelAge - 0.11f) / 0.12f);
            float s = 0.97f + 0.03f * Mathf.Clamp01(panelAge / 0.2f);
            panelArea.style.opacity = a;
            panelArea.style.scale = new Scale(new Vector3(s, s, 1f));
        }
        panelFrame.MarkDirtyRepaint();

        // The light leans to the picked one's color; the orbits turn in it.
        Color want = chooserSel >= 0 && tokens[chooserSel].unlocked ? tokens[chooserSel].color : new Color(0.5f, 0.55f, 0.7f);
        chooserTint = Color.Lerp(chooserTint, want, 1f - Mathf.Exp(-dt * 6f));
        float bgA = 0.9f * arrive;
        chooserScreen.style.backgroundColor = Color.Lerp(new Color(0f, 0f, 0.02f, bgA), new Color(chooserTint.r, chooserTint.g, chooserTint.b, bgA), 0.07f);
        for (int i = 0; i < chooserOrbits.Length; i++)
        {
            chooserOrbits[i].style.rotate = new Rotate(i * 60f + ut * (4f + 1.5f * i));
            chooserOrbits[i].style.unityBackgroundImageTintColor = WithAlpha(chooserTint, (0.08f + 0.03f * i) * arrive);
        }

        if (Starting) UpdateStart(dt);
    }

    /// <summary>A token's ring: picked = grown, filled and ringed in its color; hovered = its edge lit.</summary>
    void StyleToken(ChooserToken tk)
    {
        float s = tk.sel * tk.sel * (3f - 2f * tk.sel);
        Color c = tk.unlocked ? tk.color : new Color(0.5f, 0.52f, 0.6f);
        float hov = tk.hover && !Starting ? 1f : 0f;
        tk.ring.style.backgroundColor = Color.Lerp(WithAlpha(Panel, 0.85f + 0.1f * hov), WithAlpha(c, 0.22f), s);
        float edge = Mathf.Lerp(tk.unlocked ? 0.55f : 0.25f, 1f, Mathf.Max(s, 0.6f * hov));
        Border(tk.ring, Mathf.Lerp(1.5f, 3.5f, s) + hov, WithAlpha(c, edge));
        float grow = 1f + 0.14f * s;
        tk.ring.style.scale = new Scale(new Vector3(grow, grow, 1f));
    }

    // ------------------------------------------------------------- START: into the game

    /// <summary>
    /// 0..0.35 s: the tokens and buttons drop away, the heading lifts away. 0..0.6: the panel
    /// flares, swells and fades; the light dims. 0.3..1.0: the orbits swell past the screen (the
    /// dive). 0.8..1.0: fade to black; the run starts; 1.0..1.3: it fades in on the game.
    /// </summary>
    void UpdateStart(float dt)
    {
        startAge += dt;
        float t = startAge;
        float push = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.35f), 3f);
        chooserTokens.style.translate = new Translate(0f, 220f * push * push);
        chooserTokens.style.opacity = 1f - push;
        chooserBottom.style.translate = new Translate(0f, 220f * push * push);
        chooserBottom.style.opacity = Mathf.Min(chooserBottom.style.opacity.value, 1f - push);
        chooserHead.style.translate = new Translate(0f, -160f * push * push);
        chooserHead.style.opacity = 1f - push;

        float flare = Mathf.Clamp01(t / 0.35f);   // gone by the time the rest has been pushed away
        float ps = 1f + 0.4f * (1f - (1f - flare) * (1f - flare));
        panelArea.style.scale = new Scale(new Vector3(ps, ps, 1f));
        panelArea.style.opacity = 1f - Mathf.Pow(flare, 1.3f);

        float dim = Mathf.Clamp01(t / 0.6f);
        chooserScreen.style.backgroundColor = new Color(0f, 0f, 0.01f, Mathf.Lerp(0.9f, 0.98f, dim));
        float dive = Mathf.Pow(Mathf.Clamp01((t - 0.3f) / (StartBlack - 0.3f)), 2f);   // the ovals grow until it's black
        for (int i = 0; i < chooserOrbits.Length; i++)
        {
            float sc = Mathf.Lerp(1f, 5f + i, dive);
            chooserOrbits[i].style.scale = new Scale(new Vector3(sc, sc, 1f));
            chooserOrbits[i].style.unityBackgroundImageTintColor = WithAlpha(Color.Lerp(chooserTint, Color.white, 0.4f * dive), 0.12f + 0.3f * dive);
        }

        // Black, the run starts under it, then the black lifts (UpdateFade carries on after this screen closes).
        if (t >= StartFadeOut) FadeTo(1f, StartBlack - StartFadeOut, StartTime - StartGo, StartGo - StartBlack);
        if (t >= StartGo)
        {
            startAge = -1f;
            chooserOpen = false;
            Show(chooserScreen, false);
            gm.OverlayOpen = false;
            gm.StartRun(startAs);
        }
    }
}
