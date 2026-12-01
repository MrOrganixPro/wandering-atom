#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only regression harness (compiled out of every build). A scripted, deterministic replay of
/// the game: a fixed random seed and a fixed frame time, scripted input (thrust, ability, aim), and a
/// fingerprint of everything observable every frame (the random stream, the game's state, every sound
/// asked for, and everything drawn). Two replays of the same code give the same fingerprints, so a
/// refactor that changes nothing a player can see, hear or feel replays identically.
/// Run from Pendulum > Regression (Assets/Editor/Regression/PendulumRegression.cs).
/// </summary>
public static class ReplayHooks
{
    public const string SessionFlag = "Pendulum.Replay.Active";
    public const string SessionLabel = "Pendulum.Replay.Label";
    public const string SessionDir = "Pendulum.Replay.Dir";
    public const int Seed = 20261130;

    /// <summary>A replay is driving the game: devices are ignored, the fields below are the input.</summary>
    public static bool Active;
    public static Vector2 Thrust;        // the thruster's input (as the keyboard / drag would give it)
    public static bool AbilityPress;     // the ability key was pressed this frame
    public static Vector2 AimPoint;      // where the pointer aims, on the play plane
    public static bool Fire;             // fire the aimed ability this frame

    /// <summary>The replay's fixed frame time, also its real-time step (GameTime).</summary>
    public const float FrameStep = 1f / 60f;
    static int startFrame;
    /// <summary>The replay's real-time clock: whole frames since it began (GameTime.UnscaledTime).</summary>
    public static float ReplayTime => (Time.frameCount - startFrame) * FrameStep;

    /// <summary>Every sound the game asks for (name and settings), as it asks.</summary>
    public static Action<string> SfxPlayed;
    /// <summary>Every procedural texture's final pixels, as ProcSprites builds it (key, w, h, pixels).</summary>
    public static Action<string, int, int, Color[]> TextureBuilt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void BeforeScene()
    {
        Active = SessionState.GetBool(SessionFlag, false);
        Thrust = AimPoint = Vector2.zero;
        AbilityPress = Fire = false;
        if (!Active) return;
        Application.runInBackground = true;   // keeps ticking with the editor unfocused
        UnityEngine.Random.InitState(Seed);
        Time.captureDeltaTime = FrameStep;
        startFrame = Time.frameCount;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterScene()
    {
        if (!Active) return;
        var go = new GameObject("ReplayDriver");
        go.AddComponent<ReplayDriver>();
    }
}

/// <summary>Runs the scripted scenarios and records the per-frame fingerprints (see ReplayHooks).</summary>
[DefaultExecutionOrder(-500)]   // sets the frame's input before the game reads it
public class ReplayDriver : MonoBehaviour
{
    GameManager gm;
    PendulumController pc;
    IEnumerator script;
    int frame, pickTry;
    string step = "boot";
    bool finished;

    readonly StringBuilder log = new StringBuilder(1 << 20);
    readonly StringBuilder sfxThisFrame = new StringBuilder();
    readonly List<int> shotFrames = new List<int>();
    readonly Dictionary<string, (double ms, int frames)> timing = new Dictionary<string, (double, int)>();
    // The game's own cost per frame, from Unity's profiler: its scripts' Update and LateUpdate, and the whole loop.
    static readonly string[] Markers = { "BehaviourUpdate", "LateBehaviourUpdate", "PlayerLoop" };
    readonly Unity.Profiling.ProfilerRecorder[] recorders = new Unity.Profiling.ProfilerRecorder[3];
    readonly Dictionary<string, double[]> markerSums = new Dictionary<string, double[]>();
    readonly System.Diagnostics.Stopwatch frameClock = new System.Diagnostics.Stopwatch();
    double probeMs;
    readonly HashSet<UnityEngine.UIElements.PanelSettings> blinded = new HashSet<UnityEngine.UIElements.PanelSettings>();
    string dir;

    static readonly BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionColorId = Shader.PropertyToID("_EmissionColor"),
                        BaseMapId = Shader.PropertyToID("_BaseMap");

    void Start()
    {
        dir = SessionState.GetString(ReplayHooks.SessionDir, "");
        Directory.CreateDirectory(Path.Combine(dir, "shots"));
        ReplayHooks.SfxPlayed = s => sfxThisFrame.Append(s).Append(';');
        log.Append("#start\t").Append(JsonUtility.ToJson(UnityEngine.Random.state)).Append('\n');
        script = Script();
        for (int i = 0; i < Markers.Length; i++)
            recorders[i] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, Markers[i]);
        StartCoroutine(EndOfFrame());
        frameClock.Start();
    }

    void OnDestroy()
    {
        ReplayHooks.SfxPlayed = null;
        foreach (var r in recorders) r.Dispose();
        ReplayHooks.Active = false;
        Time.captureDeltaTime = 0f;
    }

    void Update()
    {
        if (finished) return;
        if (gm == null) gm = GameManager.Instance;
        if (pc == null) pc = PendulumController.Instance;
        ReplayHooks.AbilityPress = false;
        ReplayHooks.Fire = false;
        // The real mouse can't touch the UI during a replay (a hover would play a sound and draw a random
        // number). The UI is built after this starts and rebuilt on a language change, so checked every frame.
        foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            if (doc.panelSettings != null && blinded.Add(doc.panelSettings))
                doc.panelSettings.SetScreenToPanelSpaceFunction(_ => new Vector2(-1e6f, -1e6f));
        if (!script.MoveNext()) Finish();
    }

    // ------------------------------------------------------------------ the scenarios

    static readonly GameManager.Character[] Characters =
    {
        GameManager.Character.Challenger, GameManager.Character.Sluggish, GameManager.Character.Spaceship,
        GameManager.Character.Conductive, GameManager.Character.Halogen, GameManager.Character.Alkali,
        GameManager.Character.Excited,
    };

    IEnumerator Script()
    {
        // The title, with the Index, the Lab and the atom picker opened and closed.
        step = "title";
        for (int i = 0; i < 150; i++) yield return null;
        var ui = FindFirstObjectByType<GameUI>();
        Call(ui, "OpenIndex"); step = "index";
        for (int i = 0; i < 60; i++) yield return null;
        Call(ui, "CloseIndex"); step = "title";
        for (int i = 0; i < 20; i++) yield return null;
        Call(ui, "OpenLab"); step = "lab";
        for (int i = 0; i < 90; i++) yield return null;
        Call(ui, "CloseLab"); step = "title";
        for (int i = 0; i < 20; i++) yield return null;
        GameUI.OpenChooser(); step = "chooser";
        for (int i = 0; i < 60; i++) yield return null;
        Call(ui, "SelectToken", 6);
        Shot();
        for (int i = 0; i < 50; i++) yield return null;
        Call(ui, "HideChooser"); step = "title";
        for (int i = 0; i < 80; i++) yield return null;
        Shot();

        // A plain run: flying about, a forced level end into the upgrade screen, a pause.
        step = "run";
        gm.StartRun(GameManager.Character.None);
        for (int i = 0; i < 1700; i++)
        {
            Steer();
            if (i == 500) ForceLevelEnd(2);
            if (i == 1300) gm.Pause();
            if (i == 1340) gm.Resume();
            if (i % 250 == 0) Shot();
            yield return null;
            if (gm.CurrentState == GameManager.State.GameOver) break;
        }

        // Every character, with its ability where it has one.
        foreach (var c in Characters)
        {
            step = "to-title";
            if (gm.CurrentState != GameManager.State.Title) gm.QuitToTitle();
            for (int i = 0; i < 40; i++) yield return null;
            step = "char-" + c;
            gm.StartRun(c);
            for (int i = 0; i < 4; i++) yield return null;
            int want = c == GameManager.Character.Alkali ? 3 : 8;
            for (int g = 0; g < 20 && pc.BallCount < want; g++) pc.AddBall();
            for (int i = 0; i < 800; i++)
            {
                Steer();
                if (i == 400) ForceLevelEnd(1);
                if (i % 160 == 80)
                {
                    ReplayHooks.AbilityPress = true;   // aim...
                }
                ReplayHooks.AimPoint = pc.PivotPosition + new Vector2(3f, 1.5f);
                if (i % 160 == 95) ReplayHooks.Fire = true;   // ...and fire
                if (i % 200 == 0) Shot();
                yield return null;
                if (gm.CurrentState == GameManager.State.GameOver) break;
            }
        }

        // The story, skipped part-way, then the title in Turkish and back.
        step = "story";
        if (gm.CurrentState != GameManager.State.Title) gm.QuitToTitle();
        for (int i = 0; i < 40; i++) yield return null;
        gm.PlayStory();
        for (int i = 0; i < 360; i++) { if (i % 120 == 60) Shot(); yield return null; }
        SetField(ui, "storySkipClicked", true);
        for (int i = 0; i < 60; i++) yield return null;
        step = "turkish";
        Loc.Current = Language.Turkish;
        for (int i = 0; i < 90; i++) { if (i == 60) Shot(); yield return null; }
        Loc.Current = Language.English;
        for (int i = 0; i < 30; i++) yield return null;
    }

    /// <summary>Flies a fixed, wandering course; picks upgrades when the upgrade screen asks.</summary>
    void Steer()
    {
        ReplayHooks.Thrust = new Vector2(Mathf.Sin(frame * 0.021f), Mathf.Cos(frame * 0.017f)) * 0.9f;
        if (gm.CurrentState == GameManager.State.Upgrade && !gm.UpgradeFinishing && gm.StateTime >= gm.OfferOpenTime + 0.3f)
            gm.ChooseUpgrade(pickTry++ % 6);
    }

    void ForceLevelEnd(int coins)
    {
        if (gm.CurrentState != GameManager.State.Playing) return;
        SetField(gm, "levelCoins", coins);
        Call(gm, "CompleteLevel");
    }

    // ------------------------------------------------------------------ fingerprints

    IEnumerator EndOfFrame()
    {
        var wait = new WaitForEndOfFrame();
        while (!finished)
        {
            yield return wait;
            if (finished) yield break;
            double frameMs = frameClock.Elapsed.TotalMilliseconds - probeMs;
            frameClock.Restart();
            var probe = System.Diagnostics.Stopwatch.StartNew();
            Record(frameMs);
            if (shotFrames.Contains(frame)) SaveShot();
            probeMs = probe.Elapsed.TotalMilliseconds;
            frame++;
        }
    }

    void Shot() => shotFrames.Add(frame);

    void Record(double frameMs)
    {
        if (frame > 0)
        {
            var t = timing.TryGetValue(step, out var v) ? v : (0.0, 0);
            timing[step] = (t.Item1 + frameMs, t.Item2 + 1);
            if (!markerSums.TryGetValue(step, out var m)) markerSums[step] = m = new double[Markers.Length];
            for (int i = 0; i < Markers.Length; i++) m[i] += recorders[i].Valid ? recorders[i].LastValue * 1e-6 : 0.0;
        }
        string rng = JsonUtility.ToJson(UnityEngine.Random.state);
        ulong game = GameHash(), vis = frame % 5 == 0 ? VisualHash() : 0UL;
        ulong sfx = Fnv(sfxThisFrame.ToString());
        log.Append(frame).Append('\t').Append(step).Append('\t').Append(rng).Append('\t')
           .Append(game.ToString("x16")).Append('\t').Append(sfx.ToString("x16")).Append('\t')
           .Append(frame % 5 == 0 ? vis.ToString("x16") : "-").Append('\t').Append(sfxThisFrame)
           .Append('\t').Append(Time.deltaTime.ToString("R")).Append('/').Append(Time.unscaledDeltaTime.ToString("R")).Append('\n');
        sfxThisFrame.Clear();
    }

    ulong GameHash()
    {
        ulong h = 14695981039346656037UL;
        if (gm != null)
        {
            Mix(ref h, (int)gm.CurrentState); Mix(ref h, gm.StateTime); Mix(ref h, gm.Level);
            Mix(ref h, gm.Lives); Mix(ref h, gm.Neutrinos); Mix(ref h, gm.LevelCoins);
            Mix(ref h, (int)gm.ActiveCharacter);
        }
        if (pc != null)
        {
            Mix(ref h, pc.PivotPosition); Mix(ref h, pc.PivotVelocity); Mix(ref h, pc.BallCount);
        }
        Mix(ref h, Time.time); Mix(ref h, Time.timeScale);
        ulong set = 0; int n = 0;   // the live enemies, in any order
        foreach (var e in EnemyMover.All)
        {
            if (e == null) continue;
            ulong eh = 14695981039346656037UL;
            Mix(ref eh, (Vector2)e.transform.position); Mix(ref eh, (int)e.Type);
            set += eh; n++;
        }
        Mix(ref h, set); Mix(ref h, n);
        return h;
    }

    /// <summary>Everything drawn this frame (sprites, 3D bodies, lines, lights, camera), in any order.</summary>
    ulong VisualHash()
    {
        ulong sum = 0; int n = 0;
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!sr.enabled || sr.forceRenderingOff || sr.sprite == null || sr.color.a <= 0f) continue;
            ulong h = 14695981039346656037UL;
            Mix(ref h, sr.sprite.name); Mix(ref h, sr.transform.position); Mix(ref h, sr.transform.rotation);
            Mix(ref h, sr.transform.lossyScale); Mix(ref h, sr.color); Mix(ref h, sr.sortingOrder);
            Mix(ref h, sr.flipX ? 1 : 0); Mix(ref h, sr.flipY ? 1 : 0);
            sum += h; n++;
        }
        var mpb = new MaterialPropertyBlock();
        foreach (var mr in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!mr.enabled) continue;
            var mf = mr.GetComponent<MeshFilter>();
            ulong h = 14695981039346656037UL;
            Mix(ref h, mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-");
            Matrix4x4 m = mr.localToWorldMatrix;
            for (int i = 0; i < 16; i++) Mix(ref h, m[i]);
            Mix(ref h, mr.sortingOrder);
            Mix(ref h, mr.sharedMaterial != null ? mr.sharedMaterial.shader.name + mr.sharedMaterial.renderQueue : "-");
            if (mr.HasPropertyBlock())
            {
                mr.GetPropertyBlock(mpb);
                Mix(ref h, mpb.GetColor(BaseColorId)); Mix(ref h, mpb.GetColor(EmissionColorId));
                var tex = mpb.GetTexture(BaseMapId);
                Mix(ref h, tex != null ? tex.name + tex.width + "x" + tex.height : "-");
            }
            sum += h; n++;
        }
        foreach (var lr in FindObjectsByType<LineRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!lr.enabled) continue;
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < lr.positionCount; i++) Mix(ref h, lr.GetPosition(i));
            Mix(ref h, lr.startColor); Mix(ref h, lr.endColor); Mix(ref h, lr.widthMultiplier); Mix(ref h, lr.sortingOrder);
            sum += h; n++;
        }
        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!l.enabled) continue;
            ulong h = 14695981039346656037UL;
            Mix(ref h, l.transform.position); Mix(ref h, l.transform.rotation); Mix(ref h, l.color); Mix(ref h, l.intensity); Mix(ref h, l.range);
            sum += h; n++;
        }
        ulong all = 14695981039346656037UL;
        Mix(ref all, sum); Mix(ref all, n);
        var cam = Camera.main;
        if (cam != null) { Mix(ref all, cam.transform.position); Mix(ref all, cam.transform.rotation); Mix(ref all, cam.fieldOfView); }
        return all;
    }

    void SaveShot()
    {
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(dir, "shots", frame.ToString("00000") + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    void Finish()
    {
        finished = true;
        File.WriteAllText(Path.Combine(dir, "replay.tsv"), log.ToString());
        var t = new StringBuilder();
        foreach (var kv in timing)
        {
            int n = Math.Max(1, kv.Value.frames);
            t.Append(kv.Key).Append('\t').Append(kv.Value.frames).Append('\t').Append((kv.Value.ms / n).ToString("0.000"));
            if (markerSums.TryGetValue(kv.Key, out var m))
                for (int i = 0; i < Markers.Length; i++) t.Append('\t').Append(Markers[i]).Append('=').Append((m[i] / n).ToString("0.000"));
            t.Append('\n');
        }
        File.WriteAllText(Path.Combine(dir, "timing.tsv"), t.ToString());
        SessionState.SetBool(ReplayHooks.SessionFlag, false);
        ReplayHooks.Active = false;
        Time.captureDeltaTime = 0f;
        Debug.Log("Replay finished: " + frame + " frames -> " + dir);
        EditorApplication.ExitPlaymode();
    }

    // ------------------------------------------------------------------ helpers

    static void Call(object target, string method, params object[] args)
    {
        var m = target.GetType().GetMethod(method, Any);
        if (m == null) throw new MissingMethodException(target.GetType().Name, method);
        m.Invoke(target, args);
    }

    static void SetField(object target, string field, object value)
    {
        var f = target.GetType().GetField(field, Any);
        if (f == null) throw new MissingFieldException(target.GetType().Name, field);
        f.SetValue(target, value);
    }

    static ulong Fnv(string s) { ulong h = 14695981039346656037UL; Mix(ref h, s); return h; }
    static void Mix(ref ulong h, ulong v) { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; } }
    static void Mix(ref ulong h, int v) => Mix(ref h, (ulong)(uint)v);
    static void Mix(ref ulong h, float v) => Mix(ref h, (ulong)BitConverter.SingleToInt32Bits(v) & 0xffffffffUL);
    static void Mix(ref ulong h, Vector2 v) { Mix(ref h, v.x); Mix(ref h, v.y); }
    static void Mix(ref ulong h, Vector3 v) { Mix(ref h, v.x); Mix(ref h, v.y); Mix(ref h, v.z); }
    static void Mix(ref ulong h, Quaternion q) { Mix(ref h, q.x); Mix(ref h, q.y); Mix(ref h, q.z); Mix(ref h, q.w); }
    static void Mix(ref ulong h, Color c) { Mix(ref h, c.r); Mix(ref h, c.g); Mix(ref h, c.b); Mix(ref h, c.a); }
    static void Mix(ref ulong h, string s) { if (s == null) s = ""; foreach (char ch in s) Mix(ref h, (int)ch); Mix(ref h, s.Length); }
}
#endif
