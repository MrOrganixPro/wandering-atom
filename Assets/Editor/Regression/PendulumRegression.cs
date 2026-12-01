using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The regression check (editor only): proves a refactor changed nothing a player can see, hear or feel.
///  - Fingerprint: every generated sound (its samples), procedural texture (its pixels) and 3D mesh, hashed.
///  - Replay: a scripted, deterministic run of the game (see ReplayHooks / ReplayDriver), fingerprinted
///    every frame (random stream, game state, sounds asked for, everything drawn) plus screenshots.
///  - Compare: two recordings, side by side; any difference is reported with the first frame it appears.
/// The player's saves are snapshotted before a replay and restored after it (the replay uses its own).
/// Recordings go to the project's Baseline/ folder (not in the build, ignored by git).
/// </summary>
[InitializeOnLoad]
public static class PendulumRegression
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Baseline"));
    static string PrefsSnapshot => Path.Combine(Root, "prefs_snapshot.tsv");
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static PendulumRegression()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredEditMode) RestorePrefs();
        };
        EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) RestorePrefs(); };
    }

    // ------------------------------------------------------------------ menu

    [MenuItem("Pendulum/Regression/Record Fingerprint (baseline)")]
    static void MenuFingerprintBaseline() => Debug.Log(Fingerprint("baseline"));

    [MenuItem("Pendulum/Regression/Record Replay (baseline)")]
    static void MenuReplayBaseline() => BeginReplay("baseline");

    [MenuItem("Pendulum/Regression/Record Fingerprint + Replay (current) and Compare")]
    static void MenuCurrent()
    {
        Debug.Log(Fingerprint("current"));
        BeginReplay("current");   // compare after it finishes: Pendulum > Regression > Compare
    }

    [MenuItem("Pendulum/Regression/Compare current with baseline")]
    static void MenuCompare() => Debug.Log(Compare("baseline", "current"));

    // ------------------------------------------------------------------ fingerprint

    /// <summary>Hashes every generated sound, texture and mesh into Baseline/label/fingerprint.tsv. Returns a summary.</summary>
    public static string Fingerprint(string label)
    {
        string dir = Path.Combine(Root, label);
        Directory.CreateDirectory(dir);
        var rows = new List<string>();
        var times = new StringBuilder();

        // Sounds: everything Sfx.Init builds (synthesized, designed, tuned recordings).
        var host = new GameObject("RegressionSfxHost") { hideFlags = HideFlags.HideAndDontSave };
        ((Dictionary<string, AudioClip>)typeof(Sfx).GetField("clips", Any).GetValue(null)).Clear();   // built fresh, not reused
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Sfx.Init(host);
        times.Append("sfx_init_ms\t").Append(sw.Elapsed.TotalMilliseconds.ToString("0.0")).Append('\n');
        var clips = (Dictionary<string, AudioClip>)typeof(Sfx).GetField("clips", Any).GetValue(null);
        foreach (var key in clips.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var c = clips[key];
            ulong h = Seed();
            if (c == null) { rows.Add("sfx\t" + key + "\tnull"); continue; }
            Mix(ref h, c.channels); Mix(ref h, c.frequency); Mix(ref h, c.samples);
            var data = new float[c.samples * c.channels];
            bool ok = c.loadState == AudioDataLoadState.Loaded && c.GetData(data, 0);
            if (ok) foreach (float f in data) Mix(ref h, f);
            rows.Add("sfx\t" + key + "\t" + h.ToString("x16") + (ok ? "" : "\t(samples unreadable)"));
        }
        UnityEngine.Object.DestroyImmediate(host);

        // Textures: every ProcSprites sprite, built fresh (its final pixels, size, pivot, scale).
        var spriteCache = (System.Collections.IDictionary)typeof(ProcSprites).GetField("cache", Any).GetValue(null);
        // Timed first on its own (the hashing below would inflate it), then built again to be hashed.
        spriteCache.Clear();
        sw.Restart();
        foreach (var prop in typeof(ProcSprites).GetProperties(BindingFlags.Public | BindingFlags.Static))
            if (prop.PropertyType == typeof(Sprite)) prop.GetValue(null);
        for (int v = 0; v < 6; v++) { ProcSprites.Asteroid(v); ProcSprites.AsteroidOutline(v); }
        times.Append("sprites_ms\t").Append(sw.Elapsed.TotalMilliseconds.ToString("0.0")).Append('\n');
        spriteCache.Clear();
        var built = new Dictionary<string, ulong>();
        ReplayHooks.TextureBuilt = (key, w, hgt, px) =>
        {
            ulong h = Seed();
            Mix(ref h, w); Mix(ref h, hgt);
            foreach (var p in px) { Mix(ref h, p.r); Mix(ref h, p.g); Mix(ref h, p.b); Mix(ref h, p.a); }
            built[key] = h;
        };
        var sprites = new List<(string name, Sprite s)>();
        sw.Restart();
        foreach (var prop in typeof(ProcSprites).GetProperties(BindingFlags.Public | BindingFlags.Static).OrderBy(p => p.Name, StringComparer.Ordinal))
            if (prop.PropertyType == typeof(Sprite)) sprites.Add((prop.Name, (Sprite)prop.GetValue(null)));
        for (int v = 0; v < 6; v++)
        {
            sprites.Add(("Asteroid(" + v + ")", ProcSprites.Asteroid(v)));
            sprites.Add(("AsteroidOutline(" + v + ")", ProcSprites.AsteroidOutline(v)));
        }
        sprites.Add(("Background(test)", ProcSprites.Background(new Color(0.06f, 0.08f, 0.2f), new Color(0.01f, 0.01f, 0.04f))));
        ReplayHooks.TextureBuilt = null;
        foreach (var kv in built.OrderBy(k => k.Key, StringComparer.Ordinal))
            rows.Add("tex\t" + kv.Key + "\t" + kv.Value.ToString("x16"));
        foreach (var (name, s) in sprites)
        {
            ulong h = Seed();
            Mix(ref h, s.name); Mix(ref h, s.rect.x); Mix(ref h, s.rect.y); Mix(ref h, s.rect.width); Mix(ref h, s.rect.height);
            Mix(ref h, s.pivot.x); Mix(ref h, s.pivot.y); Mix(ref h, s.pixelsPerUnit);
            Mix(ref h, (int)s.texture.filterMode); Mix(ref h, (int)s.texture.wrapMode); Mix(ref h, s.texture.mipmapCount);
            rows.Add("sprite\t" + name + "\t" + h.ToString("x16"));
        }

        // Meshes: the 3D body of every sprite that has one.
        typeof(ProcMeshes).GetMethod("ResetForPlay", Any)?.Invoke(null, null);
        sw.Restart();
        foreach (var (name, s) in sprites)
        {
            ProcMeshes.Info info;
            try { if (!ProcMeshes.TryGet(s, out info)) continue; }
            catch (Exception e) { rows.Add("mesh\t" + name + "\tthrows " + e.GetType().Name); continue; }   // (dead code the game never reaches)
            ulong h = Seed();
            object boxed = info;
            foreach (var f in boxed.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                object v = f.GetValue(boxed);
                Mix(ref h, f.Name);
                switch (v)
                {
                    case Mesh m: MixMesh(ref h, m); break;
                    case Texture2D t: MixTexture(ref h, t); break;
                    case float fl: Mix(ref h, fl); break;
                    case bool b: Mix(ref h, b ? 1 : 0); break;
                    case int i: Mix(ref h, i); break;
                    case null: Mix(ref h, "null"); break;
                    default: Mix(ref h, v.ToString()); break;
                }
            }
            rows.Add("mesh\t" + name + "\t" + h.ToString("x16"));
        }
        times.Append("meshes_ms\t").Append(sw.Elapsed.TotalMilliseconds.ToString("0.0")).Append('\n');
        spriteCache.Clear();   // the game builds its own when it next runs

        File.WriteAllText(Path.Combine(dir, "fingerprint.tsv"), string.Join("\n", rows) + "\n");
        File.WriteAllText(Path.Combine(dir, "startup_timing.tsv"), times.ToString());
        return "Fingerprint '" + label + "': " + rows.Count + " entries\n" + times;
    }

    static void MixMesh(ref ulong h, Mesh m)
    {
        Mix(ref h, m.name);
        foreach (var v in m.vertices) { Mix(ref h, v.x); Mix(ref h, v.y); Mix(ref h, v.z); }
        foreach (var v in m.normals) { Mix(ref h, v.x); Mix(ref h, v.y); Mix(ref h, v.z); }
        foreach (var v in m.uv) { Mix(ref h, v.x); Mix(ref h, v.y); }
        foreach (var c in m.colors) { Mix(ref h, c.r); Mix(ref h, c.g); Mix(ref h, c.b); Mix(ref h, c.a); }
        for (int s = 0; s < m.subMeshCount; s++) foreach (int i in m.GetTriangles(s)) Mix(ref h, i);
        Mix(ref h, m.bounds.center.x); Mix(ref h, m.bounds.size.x);
    }

    static void MixTexture(ref ulong h, Texture2D t)
    {
        Mix(ref h, t.width); Mix(ref h, t.height); Mix(ref h, (int)t.filterMode); Mix(ref h, (int)t.wrapMode);
        if (!t.isReadable) { Mix(ref h, "unreadable"); return; }
        foreach (var p in t.GetPixels32()) { Mix(ref h, p.r); Mix(ref h, p.g); Mix(ref h, p.b); Mix(ref h, p.a); }
    }

    // ------------------------------------------------------------------ replay

    /// <summary>Enters Play mode and runs the scripted replay into Baseline/label/ (it exits Play mode itself).</summary>
    public static void BeginReplay(string label)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("Regression: leave Play mode first."); return; }
        string dir = Path.Combine(Root, label);
        if (Directory.Exists(Path.Combine(dir, "shots"))) Directory.Delete(Path.Combine(dir, "shots"), true);
        Directory.CreateDirectory(dir);
        foreach (var f in new[] { "replay.tsv", "timing.tsv" }) if (File.Exists(Path.Combine(dir, f))) File.Delete(Path.Combine(dir, f));
        SnapshotPrefs();
        SetReplayPrefs();
        SessionState.SetBool(ReplayHooks.SessionFlag, true);
        SessionState.SetString(ReplayHooks.SessionLabel, label);
        SessionState.SetString(ReplayHooks.SessionDir, dir);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>Every save key the game uses.</summary>
    static IEnumerable<string> SaveKeys()
    {
        foreach (var n in Enum.GetNames(typeof(LabPerk))) yield return "Pendulum_Lab_" + n;
        foreach (var k in new[]
        {
            "Pendulum_Lab_NobleEquip", "Pendulum_LabData", "Pendulum_LabRecord", "Pendulum_BestLevel", "Pendulum_StorySeen",
            "Pendulum_ShellLessonSeen", "Pendulum_NobleLessonSeen", "Pendulum_PhotonLessonSeen", "Pendulum_ElectronLessonSeen",
            "Pendulum_QuantumLessonSeen", "Pendulum_HalogenLessonSeen", "Pendulum_AlkaliLessonSeen", "Language",
        }) yield return k;
        foreach (var id in CodexIds()) yield return "Seen_" + id;
    }

    static IEnumerable<string> CodexIds()
    {
        foreach (GameManager.UpgradeType u in Enum.GetValues(typeof(GameManager.UpgradeType))) yield return Codex.Upgrade(u);
        foreach (EnemyType t in Enum.GetValues(typeof(EnemyType))) yield return Codex.Enemy(t);
        foreach (HazardType t in Enum.GetValues(typeof(HazardType))) yield return Codex.Hazard(t);
        foreach (PickupKind k in Enum.GetValues(typeof(PickupKind))) yield return Codex.Particle(k);
    }

    static void SnapshotPrefs()
    {
        Directory.CreateDirectory(Root);
        if (File.Exists(PrefsSnapshot)) return;   // a previous replay's snapshot not restored yet: keep the real one
        var sb = new StringBuilder();
        foreach (var k in SaveKeys())
            sb.Append(k).Append('\t').Append(PlayerPrefs.HasKey(k) ? PlayerPrefs.GetInt(k).ToString() : "-").Append('\n');
        File.WriteAllText(PrefsSnapshot, sb.ToString());
    }

    static void RestorePrefs()
    {
        if (!File.Exists(PrefsSnapshot)) return;
        foreach (var line in File.ReadAllLines(PrefsSnapshot))
        {
            var p = line.Split('\t');
            if (p.Length < 2) continue;
            if (p[1] == "-") PlayerPrefs.DeleteKey(p[0]); else PlayerPrefs.SetInt(p[0], int.Parse(p[1]));
        }
        PlayerPrefs.Save();
        File.Delete(PrefsSnapshot);
        SessionState.SetBool(ReplayHooks.SessionFlag, false);
        Time.captureDeltaTime = 0f;
        ClearSaveCaches();
        Debug.Log("Regression: your saves are restored.");
    }

    /// <summary>The replay's own save: every character researched with its upgrades, every lesson and entry seen, English.</summary>
    static void SetReplayPrefs()
    {
        foreach (var n in Enum.GetNames(typeof(LabPerk))) PlayerPrefs.SetInt("Pendulum_Lab_" + n, 0);
        foreach (var p in new[]
        {
            LabPerk.UnlockHydrogen, LabPerk.UnlockArgon, LabPerk.UnlockRadium, LabPerk.UnlockConductive, LabPerk.UnlockHalogen,
            LabPerk.UnlockAlkali, LabPerk.UnlockExcited, LabPerk.NobleDash, LabPerk.NobleLinger, LabPerk.NobleProclaim,
            LabPerk.RadiantWaves, LabPerk.ConductSuper, LabPerk.ConductPlating, LabPerk.HalogenReactivity, LabPerk.AlkaliViolent,
            LabPerk.AlkaliBoomerang, LabPerk.IonQuanta, LabPerk.SecondWind,
        }) PlayerPrefs.SetInt("Pendulum_Lab_" + p, 1);
        PlayerPrefs.SetInt("Pendulum_Lab_NobleEquip", (int)LabPerk.NobleDash);
        PlayerPrefs.SetInt("Pendulum_LabData", 300);
        PlayerPrefs.SetInt("Pendulum_LabRecord", 0);
        PlayerPrefs.SetInt("Pendulum_BestLevel", 5);
        PlayerPrefs.SetInt("Pendulum_StorySeen", 1);
        foreach (var k in new[] { "Shell", "Noble", "Photon", "Electron", "Quantum", "Halogen", "Alkali" })
            PlayerPrefs.SetInt("Pendulum_" + k + "LessonSeen", 1);
        PlayerPrefs.SetInt("Language", 0);
        foreach (var id in CodexIds()) PlayerPrefs.SetInt("Seen_" + id, 1);
        PlayerPrefs.Save();
        ClearSaveCaches();
    }

    /// <summary>Drops every in-memory copy of saved data (static state outlives Play mode here).</summary>
    static void ClearSaveCaches()
    {
        Codex.ClearCache();
        typeof(Loc).GetField("current", Any)?.SetValue(null, -1);
        typeof(Lab).GetMethod("ClearCache", Any)?.Invoke(null, null);
    }

    // ------------------------------------------------------------------ compare

    /// <summary>Compares two recordings; writes Baseline/compare_a_b.txt and returns the summary.</summary>
    public static string Compare(string a, string b)
    {
        var sb = new StringBuilder();
        string da = Path.Combine(Root, a), db = Path.Combine(Root, b);

        // Fingerprints.
        var fa = ReadTsv(Path.Combine(da, "fingerprint.tsv"));
        var fb = ReadTsv(Path.Combine(db, "fingerprint.tsv"));
        int fdiff = 0;
        foreach (var k in fa.Keys.Union(fb.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            fa.TryGetValue(k, out var va); fb.TryGetValue(k, out var vb);
            if (va == vb) continue;
            fdiff++;
            if (fdiff <= 40) sb.Append("  fingerprint differs: ").Append(k).Append("  ").Append(va ?? "(missing)").Append(" -> ").Append(vb ?? "(missing)").Append('\n');
        }
        sb.Insert(0, "Fingerprints: " + fa.Count + " vs " + fb.Count + " entries, " + fdiff + " different\n");

        // Replays.
        string ra = Path.Combine(da, "replay.tsv"), rb = Path.Combine(db, "replay.tsv");
        if (File.Exists(ra) && File.Exists(rb))
        {
            var la = File.ReadAllLines(ra).Where(l => !l.StartsWith("#")).ToArray();   // (# lines are notes)
            var lb = File.ReadAllLines(rb).Where(l => !l.StartsWith("#")).ToArray();
            string[] cols = { "frame", "step", "random", "game", "sounds", "visual" };
            var first = new int[cols.Length];
            var count = new int[cols.Length];
            for (int c = 0; c < cols.Length; c++) first[c] = -1;
            int n = Math.Min(la.Length, lb.Length);
            for (int i = 0; i < n; i++)
            {
                var pa = la[i].Split('\t');
                var pb = lb[i].Split('\t');
                for (int c = 1; c < cols.Length; c++)
                {
                    if (pa[c] == pb[c]) continue;
                    count[c]++;
                    if (first[c] < 0) first[c] = i;
                }
            }
            sb.Append("Replay: ").Append(la.Length).Append(" vs ").Append(lb.Length).Append(" frames\n");
            for (int c = 1; c < cols.Length; c++)
            {
                sb.Append("  ").Append(cols[c]).Append(": ");
                if (first[c] < 0) sb.Append("identical\n");
                else
                {
                    var pa = la[first[c]].Split('\t');
                    var pb = lb[first[c]].Split('\t');
                    sb.Append(count[c]).Append(" frames differ, first at frame ").Append(first[c]).Append(" (").Append(pa[1]).Append(")\n");
                    if (c == 4) sb.Append("    a: ").Append(pa.Length > 6 ? pa[6] : "").Append("\n    b: ").Append(pb.Length > 6 ? pb[6] : "").Append('\n');
                }
            }
        }
        else sb.Append("Replay: missing in ").Append(File.Exists(ra) ? b : a).Append('\n');

        // Screenshots.
        string sa = Path.Combine(da, "shots"), sbDir = Path.Combine(db, "shots");
        if (Directory.Exists(sa) && Directory.Exists(sbDir))
        {
            int same = 0, diff = 0, noisy = 0;
            foreach (var file in Directory.GetFiles(sa, "*.png").OrderBy(f => f, StringComparer.Ordinal))
            {
                string other = Path.Combine(sbDir, Path.GetFileName(file));
                if (!File.Exists(other)) { sb.Append("  screenshot missing: ").Append(Path.GetFileName(file)).Append('\n'); diff++; continue; }
                var ta = new Texture2D(2, 2); ta.LoadImage(File.ReadAllBytes(file));
                var tb = new Texture2D(2, 2); tb.LoadImage(File.ReadAllBytes(other));
                int bad = 0, worst = 0;
                if (ta.width != tb.width || ta.height != tb.height) bad = -1;
                else
                {
                    var pa = ta.GetPixels32(); var pb = tb.GetPixels32();
                    for (int i = 0; i < pa.Length; i++)
                    {
                        int d = Math.Max(Math.Max(Math.Abs(pa[i].r - pb[i].r), Math.Abs(pa[i].g - pb[i].g)), Math.Abs(pa[i].b - pb[i].b));
                        if (d > 0) { bad++; worst = Math.Max(worst, d); }
                    }
                }
                UnityEngine.Object.DestroyImmediate(ta); UnityEngine.Object.DestroyImmediate(tb);
                // GPU noise: two runs of the same code differ in at most a few hundred pixels by a few levels.
                bool noise = bad > 0 && bad <= 1000 && worst <= 24;
                if (bad == 0) same++;
                else if (noise) { same++; noisy++; }
                else { diff++; sb.Append("  screenshot ").Append(Path.GetFileName(file)).Append(": ").Append(bad < 0 ? "size differs" : bad + " pixels differ (max " + worst + "/255)").Append('\n'); }
            }
            sb.Append("Screenshots: ").Append(same).Append(" identical (").Append(noisy).Append(" within GPU noise), ").Append(diff).Append(" different\n");
        }

        // Timing (information, not a pass/fail).
        sb.Append(TimingTable(da, db));
        string report = sb.ToString();
        File.WriteAllText(Path.Combine(Root, "compare_" + a + "_" + b + ".txt"), report);
        return report;
    }

    static string TimingTable(string da, string db)
    {
        var sb = new StringBuilder("Timing (ms, " + Path.GetFileName(da) + " -> " + Path.GetFileName(db) + "):\n");
        foreach (var f in new[] { "startup_timing.tsv", "timing.tsv" })
        {
            var ta = ReadTsv(Path.Combine(da, f), 1);
            var tb = ReadTsv(Path.Combine(db, f), 1);
            foreach (var k in ta.Keys)
                sb.Append("  ").Append(k).Append(": ").Append(ta[k]).Append(" -> ").Append(tb.TryGetValue(k, out var v) ? v : "?").Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>A TSV as key (first columns joined) -> the column after it.</summary>
    static Dictionary<string, string> ReadTsv(string path, int keyCols = 2)
    {
        var d = new Dictionary<string, string>();
        if (!File.Exists(path)) return d;
        foreach (var line in File.ReadAllLines(path))
        {
            var p = line.Split('\t');
            if (p.Length < 2) continue;
            if (keyCols == 2 && p.Length >= 3) d[p[0] + " " + p[1]] = p[2] + (p.Length > 3 ? " " + p[3] : "");
            else d[p[0]] = p.Length >= 3 ? p[1] + " frames, " + p[2] + " ms/frame" + (p.Length > 3 ? " " + string.Join(" ", p.Skip(3)) : "") : p[1];
        }
        return d;
    }

    // ------------------------------------------------------------------ hashing

    static ulong Seed() => 14695981039346656037UL;
    static void Mix(ref ulong h, ulong v) { for (int i = 0; i < 8; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; } }
    static void Mix(ref ulong h, int v) => Mix(ref h, (ulong)(uint)v);
    static void Mix(ref ulong h, float v) => Mix(ref h, (ulong)BitConverter.SingleToInt32Bits(v) & 0xffffffffUL);
    static void Mix(ref ulong h, string s) { if (s == null) s = ""; foreach (char c in s) Mix(ref h, (int)c); Mix(ref h, s.Length); }
}
