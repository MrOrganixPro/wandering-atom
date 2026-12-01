using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// HUD and menus, built in code with UI Toolkit (no UXML / USS / PanelSettings assets needed).
/// Everything is laid out in a 1280x720 reference space that scales with the screen height.
/// Visual first: counts are shown as rows of icons (pips), menus as big buttons (no keyboard
/// shortcuts: only Space, for the ability).
/// The class is split over GameUI.*.cs, one file per screen or part.
/// Reads its data from GameManager every frame and calls back through its public actions.
/// Created by GameManager.
/// </summary>
[DefaultExecutionOrder(200)]
public partial class GameUI : MonoBehaviour
{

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
        BuildTemporaryRow(left);   // the temporary upgrades at work, with their sectors left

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
        BuildJoystick();   // bottom right: steering
        BuildBreachHint();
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
        Button(buttonsCol, ProcSprites.Arrow, Loc.T("RESUME", "DEVAM ET"), Pickup.OrbColor, true, () => gm.Resume());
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
        Button(newRunColumn, ProcSprites.Arrow, Loc.T("SECTOR 1", "SEKTÖR 1"), Color.white, false, () => gm.NewRun()).root.style.marginTop = 13;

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
                    introLevel.text = Loc.T("SECTOR ", "SEKTÖR ") + gm.Level;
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
                completeTitle.text = Loc.T("SECTOR ", "SEKTÖR ") + gm.Level;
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
                gameOverLevel.text = Loc.T("SECTOR ", "SEKTÖR ") + gm.Level;
                retryButton.label.text = Loc.T("SECTOR ", "SEKTÖR ") + gm.Level;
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

}
