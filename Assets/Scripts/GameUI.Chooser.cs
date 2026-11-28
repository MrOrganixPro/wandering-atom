using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>
/// The character chooser on PLAY ("start as"). A showcase of the selected one fills the middle
/// (its icon acting out its animation, its name, what it does, its Lab research), with a fixed
/// row of eight tokens under it: the plain atom and all seven characters, the ones not yet
/// researched shown as silhouettes. Always one row, so it never runs into the Back button.
///
/// Pointer: hovering a token selects it (and plays its animation), clicking starts the run.
/// Keys: left / right (A / D) to browse, Space / Enter to start, Esc to go back.
/// </summary>
public partial class GameUI
{
    const float TokenSize = 84f;
    const float TokenStagger = 0.05f;     // seconds between the tokens popping in
    const float ShowcaseIconScale = 2.2f; // the selected one's icon, from the upgrade icon's size

    VisualElement chooserScreen, chooserTokens, showcaseIcon, showcaseResearch;
    Label showcaseTag, showcaseName, showcaseDesc;
    readonly VisualElement[] chooserOrbits = new VisualElement[3];
    bool chooserOpen;
    int chooserOpenedFrame;

    class ChooserToken
    {
        public GameManager.Character character;
        public bool unlocked, discovered;
        public VisualElement root, ring;
        public Color color;
        public float wobble;
    }

    readonly List<ChooserToken> tokens = new List<ChooserToken>();
    int chooserSel = -1;
    float chooserAge;
    Color chooserTint = Color.clear;
    IconStage showcaseStage;

    public static void OpenChooser()
    {
        if (instance != null) instance.ShowChooser();
    }

    // ------------------------------------------------------------- build

    void BuildChooser()
    {
        chooserScreen = Layer(root);
        chooserScreen.pickingMode = PickingMode.Position;
        chooserScreen.style.backgroundColor = new Color(0f, 0f, 0.02f, 0.9f);

        // Faint orbits turning slowly behind everything, in the selected one's color.
        for (int i = 0; i < chooserOrbits.Length; i++)
        {
            var o = Box(chooserScreen);
            o.pickingMode = PickingMode.Ignore;
            o.style.position = Position.Absolute;
            o.style.width = 980;
            o.style.height = 330;
            o.style.left = Length.Percent(50);
            o.style.top = Length.Percent(42);
            o.style.marginLeft = -490;
            o.style.marginTop = -165;
            o.style.backgroundImage = new StyleBackground(ProcSprites.Ring);
            chooserOrbits[i] = o;
        }

        var head = Column(chooserScreen, 6f);
        var t = Text(head, Loc.T("START AS", "NE OLARAK BAŞLA"), 40, true, Color.white);
        t.style.letterSpacing = 6;

        // The showcase: the big icon on the left, its story on the right.
        var show = Column(chooserScreen, 20f);
        var panel = Row(show);
        panel.style.width = 780;
        panel.style.height = 250;
        panel.style.paddingLeft = panel.style.paddingRight = 28;
        panel.style.backgroundColor = WithAlpha(Panel, 0.75f);
        Radius(panel, 18);
        Border(panel, 1.5f, WithAlpha(Color.white, 0.12f));
        showcaseIcon = Box(panel);
        showcaseIcon.style.width = 210;
        showcaseIcon.style.height = 210;
        showcaseIcon.style.alignItems = Align.Center;
        showcaseIcon.style.justifyContent = Justify.Center;
        showcaseIcon.style.flexShrink = 0;
        var info = Box(panel);
        info.style.flexGrow = 1;
        info.style.marginLeft = 22;
        info.style.justifyContent = Justify.Center;
        showcaseTag = Text(info, "", 14, true, CardGold, TextAnchor.MiddleLeft);
        showcaseTag.style.letterSpacing = 4;
        showcaseName = Text(info, "", 34, true, Color.white, TextAnchor.MiddleLeft);
        showcaseName.style.marginTop = 4;
        showcaseDesc = Text(info, "", 17, false, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft, true);
        showcaseDesc.style.marginTop = 8;
        showcaseDesc.style.maxWidth = 470;
        showcaseResearch = Row(info);
        showcaseResearch.style.marginTop = 14;
        showcaseResearch.style.flexWrap = Wrap.Wrap;

        // The tokens: always eight, always one row.
        var row = Column(chooserScreen, 63f);
        chooserTokens = Row(row);
        chooserTokens.style.justifyContent = Justify.Center;

        var bottom = Column(chooserScreen, 84f);
        Button(bottom, null, Loc.T("BACK", "GERİ"), "ESC", Dim, false, HideChooser);
        Show(chooserScreen, false);
    }

    // ------------------------------------------------------------- open / close

    void ShowChooser()
    {
        if (chooserOpen || labOpen || indexOpen) return;
        chooserOpen = true;
        chooserOpenedFrame = Time.frameCount;   // the key that opened it must not also pick
        chooserAge = 0f;
        chooserTokens.Clear();
        tokens.Clear();
        AddToken(GameManager.Character.None, true, true);
        foreach (GameManager.Character c in Lab.Characters)
        {
            LabPerk unlock = UnlockPerkOf(c);
            AddToken(c, Lab.CharacterUnlocked(c), Lab.Discovered(unlock));
        }
        chooserSel = -1;
        SelectToken(0, false);   // the plain atom, quietly
        Sfx.Play("uiOpen", 0.5f);
    }

    void HideChooser()
    {
        chooserOpen = false;
    }

    void ChooseStart(GameManager.Character c)
    {
        HideChooser();
        gm.OverlayOpen = false;
        gm.StartRun(c);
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

        e.RegisterCallback<PointerEnterEvent>(_ => SelectToken(index, true));
        e.RegisterCallback<PointerDownEvent>(ev =>
        {
            if (ev.button != 0) return;
            SelectToken(index, false);
            TryStart();
        });
        tk.root = e;
        tk.ring = ring;
        tokens.Add(tk);
        chooserTokens.Add(e);
        StyleToken(tk, false);
    }

    void StyleToken(ChooserToken tk, bool on)
    {
        Color c = tk.unlocked ? tk.color : new Color(0.5f, 0.52f, 0.6f);
        tk.ring.style.backgroundColor = WithAlpha(on ? c : Panel, on ? 0.2f : 0.85f);
        Border(tk.ring, on ? 3f : 1.5f, WithAlpha(c, on ? 1f : tk.unlocked ? 0.55f : 0.25f));
    }

    /// <summary>Selects token i and shows it; 'play' acts out its animation (a hover, a key).</summary>
    void SelectToken(int i, bool play)
    {
        if (i < 0 || i >= tokens.Count) return;
        if (i == chooserSel) { if (play) PlayStage(showcaseStage); return; }
        if (chooserSel >= 0) StyleToken(tokens[chooserSel], false);
        chooserSel = i;
        StyleToken(tokens[i], true);
        FillShowcase(tokens[i]);
        if (!play) return;
        if (showcaseStage != null && tokens[i].unlocked) PlayStage(showcaseStage);
        else Sfx.Play("tick", 0.4f);
    }

    /// <summary>Starts with the selected one, if it's been researched (otherwise a "no").</summary>
    void TryStart()
    {
        if (chooserSel < 0 || chooserSel >= tokens.Count) return;
        ChooserToken tk = tokens[chooserSel];
        if (tk.unlocked) { Sfx.Click(); ChooseStart(tk.character); return; }
        tk.wobble = 1f;
        Sfx.Play("full", 0.5f);
    }

    // ------------------------------------------------------------- showcase

    void FillShowcase(ChooserToken tk)
    {
        bool plain = tk.character == GameManager.Character.None;
        GameManager.UpgradeType card = GameManager.CharacterCard(tk.character);
        showcaseIcon.Clear();
        showcaseResearch.Clear();
        showcaseStage = null;

        if (plain)
        {
            Icon(showcaseIcon, ProcSprites.Electron, StageSize * ShowcaseIconScale, tk.color);
            showcaseTag.text = Loc.T("THE USUAL START", "HER ZAMANKİ BAŞLANGIÇ");
            showcaseTag.style.color = WithAlpha(Color.white, 0.6f);
            showcaseName.text = Loc.T("ATOM", "ATOM");
            showcaseDesc.text = Loc.T("A plain atom, no trait. Everything it becomes comes from the upgrades you pick along the way.",
                                      "Özelliksiz, sade bir atom. Ne olacağı yolda seçtiğin güçlendirmelere bağlı.");
        }
        else if (tk.unlocked)
        {
            // The same animated icon as on the upgrade screen, much bigger.
            showcaseStage = BuildStage(showcaseIcon, card, tk.color);
            SetScale(showcaseStage.root, ShowcaseIconScale);
            showcaseTag.text = Loc.T("ATOM TRAIT", "ATOM ÖZELLİĞİ");
            showcaseTag.style.color = CardGold;
            showcaseName.text = GameManager.UpgradeTitle(card);
            showcaseDesc.text = gm.IndexDescription(card).Replace("\n", " ");
            // Its Lab research: lit if bought, dim if not yet.
            foreach (LabPerk p in System.Enum.GetValues(typeof(LabPerk)))
                if (UpgradeOwner(p) == tk.character) ResearchChip(p);
        }
        else
        {
            Icon(showcaseIcon, tk.discovered ? IconFor(card) : ProcSprites.Quanta, StageSize * ShowcaseIconScale,
                 new Color(0.3f, 0.33f, 0.42f, 0.5f));
            showcaseTag.text = Loc.T("NOT RESEARCHED", "ARAŞTIRILMADI");
            showcaseTag.style.color = WithAlpha(Color.white, 0.45f);
            if (tk.discovered)
            {
                LabPerk unlock = UnlockPerkOf(tk.character);
                showcaseName.text = GameManager.UpgradeTitle(card);
                showcaseDesc.text = gm.IndexDescription(card).Replace("\n", " ")
                    + Loc.T("\n\nResearch it in the Lab to start as it (" + Lab.NextCost(unlock) + " Data).",
                            "\n\nOnunla başlamak için Laboratuvarda araştır (" + Lab.NextCost(unlock) + " Veri).");
            }
            else
            {
                showcaseName.text = "???";
                showcaseDesc.text = Loc.T("Not discovered yet. Meet it in a run, then research it in the Lab.",
                                          "Henüz keşfedilmedi. Bir oyunda karşılaş, sonra Laboratuvarda araştır.");
            }
        }
        showcaseName.style.color = tk.unlocked ? tk.color : WithAlpha(Color.white, 0.5f);
        Show(showcaseResearch, showcaseResearch.childCount > 0);
    }

    /// <summary>One of the character's Lab upgrades in the showcase: its icon and name.</summary>
    void ResearchChip(LabPerk p)
    {
        bool has = Lab.Has(p);
        Color c = has ? PerkColor(p) : WithAlpha(Color.white, 0.3f);
        var chip = Row(showcaseResearch);
        chip.style.marginRight = 10;
        chip.style.marginBottom = 6;
        chip.style.paddingLeft = chip.style.paddingRight = 10;
        chip.style.paddingTop = chip.style.paddingBottom = 4;
        chip.style.backgroundColor = WithAlpha(has ? c : Panel, has ? 0.14f : 0.6f);
        Radius(chip, 8);
        Border(chip, 1f, WithAlpha(c, has ? 0.7f : 0.35f));
        Icon(chip, PerkIcon(p), 18, c).style.marginRight = 6;
        Text(chip, PerkName(p), 12, true, c);
    }

    // ------------------------------------------------------------- every frame

    void UpdateChooser()
    {
        if (chooserScreen == null) return;
        Show(chooserScreen, chooserOpen);
        if (!chooserOpen) return;
        float dt = Time.unscaledDeltaTime;
        chooserAge += dt;
        UpdateStage(showcaseStage, dt);

        // Tokens pop in one by one; the selected one stands a little bigger; a "no" shakes it.
        for (int i = 0; i < tokens.Count; i++)
        {
            ChooserToken tk = tokens[i];
            float since = chooserAge - 0.05f - i * TokenStagger;
            tk.wobble = Mathf.MoveTowards(tk.wobble, 0f, dt * 3f);
            float s = since < 0f ? 0.5f : AppearScale(since);
            if (i == chooserSel) s *= 1.12f;
            tk.root.style.opacity = since < 0f ? 0f : Mathf.Clamp01(since / 0.08f);
            tk.root.style.scale = new Scale(new Vector3(s, s, 1f));
            tk.root.style.translate = new Translate(7f * tk.wobble * Mathf.Sin(Time.unscaledTime * 50f), 0f);
        }

        // The background leans toward the selected one's color; the orbits turn, in it too.
        Color want = chooserSel >= 0 && tokens[chooserSel].unlocked ? tokens[chooserSel].color : new Color(0.5f, 0.55f, 0.7f);
        chooserTint = Color.Lerp(chooserTint, want, 1f - Mathf.Exp(-dt * 6f));
        chooserScreen.style.backgroundColor = Color.Lerp(new Color(0f, 0f, 0.02f, 0.9f), new Color(chooserTint.r, chooserTint.g, chooserTint.b, 0.9f), 0.07f);
        for (int i = 0; i < chooserOrbits.Length; i++)
        {
            chooserOrbits[i].style.rotate = new Rotate(i * 60f + Time.unscaledTime * (4f + 1.5f * i));
            chooserOrbits[i].style.unityBackgroundImageTintColor = WithAlpha(chooserTint, 0.08f + 0.03f * i);
        }

        var kb = Keyboard.current;
        if (kb == null || Time.frameCount == chooserOpenedFrame) return;
        if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) HideChooser();
        else if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) TryStart();
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) SelectToken(Mathf.Min(chooserSel + 1, tokens.Count - 1), true);
        else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) SelectToken(Mathf.Max(chooserSel - 1, 0), true);
    }
}
