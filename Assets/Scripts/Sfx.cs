using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sound effects: synthesized ones, replaced by recordings in Assets/Resources/Sfx where there
/// are some (see Files), plus the enemy-approaching set in Resources/Sfx/Approach.
/// </summary>
public static partial class Sfx
{
    static AudioSource src;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    public static void Init(GameObject host)
    {
        src = host.GetComponent<AudioSource>();
        if (src == null) src = host.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        InitVoices(host);
        // (Editor: Play mode starts without a domain reload, so the sounds from the last Play press
        // are still here; they're the same, so they're kept.)
        if (clipsBuilt && AllClipsAlive()) return;
        clipsBuilt = false;

        clips.Clear();
        // The synthesized sounds below are made empty at once and rendered together afterwards on
        // worker threads (each sound's math is its own); see Rendered.
        pending = new List<(AudioClip, System.Func<float[]>)>();
        clips["warn"]  = Synth("warn", 0.09f, t => 880f + t * 2500f, 0f, 25f, 0.22f);
        clips["dodge"] = Synth("dodge", 0.05f, t => 1500f, 0f, 60f, 0.10f);
        clips["hit"]   = Synth("hit", 0.35f, t => 220f * Mathf.Exp(-t * 6f), 0.5f, 9f, 0.75f);
        clips["over"]  = Synth("over", 0.9f, t => 330f * Mathf.Exp(-t * 1.5f), 0.12f, 3f, 0.6f);
        clips["start"] = Synth("start", 0.25f, t => 440f + t * 1600f, 0f, 8f, 0.35f);
        clips["kick"]  = Synth("kick", 0.08f, t => 300f + t * 1500f, 0.35f, 30f, 0.25f);
        clips["snap"]  = Synth("snap", 0.06f, t => 160f, 0.7f, 45f, 0.35f);
        // Orbitals full: a low, square-ish double buzz ("nope").
        clips["full"]  = Synth("full", 0.2f, t => t < 0.09f ? 220f : 165f, 0.05f, 6f, 0.4f, 0.8f);
        // Orb recycled: a quick falling chirp.
        clips["recycle"] = Synth("recycle", 0.14f, t => 1400f - t * 5000f, 0f, 14f, 0.28f);
        // Broken Thruster push: a rough, coughing low burst.
        clips["sputter"] = Synth("sputter", 0.22f, t => 70f + 50f * Mathf.Abs(Mathf.Sin(t * 120f)), 0.6f, 11f, 0.55f, 0.6f);
        clips["star"]  = Synth("star", 0.35f, t => t < 0.08f ? 988f : 1480f, 0f, 7f, 0.4f);
        clips["orb"]   = Synth("orb", 0.22f, t => 600f + t * 3000f, 0f, 9f, 0.35f);
        clips["coin"]  = Synth("coin", 0.25f, t => t < 0.06f ? 1320f : 1760f, 0f, 10f, 0.3f);
        clips["lock"]   = Synth("lock", 0.05f, t => 1900f, 0f, 30f, 0.18f);
        clips["charge"] = Synth("charge", 1.3f, t => 250f + t * 900f, 0.25f, 0.6f, 0.18f);
        clips["zap"]    = Synth("zap", 0.3f, t => 2400f * Mathf.Exp(-t * 8f) + 200f, 0.6f, 9f, 0.55f);
        clips["pop"]   = Synth("pop", 0.15f, t => 500f * Mathf.Exp(-t * 12f), 0.4f, 18f, 0.5f);
        clips["repel"] = Synth("repel", 0.4f, t => 140f + 260f * Mathf.Exp(-t * 10f), 0.45f, 7f, 0.55f);
        clips["boost"] = Synth("boost", 0.45f, t => 220f + t * 2200f, 0.3f, 4.5f, 0.4f);
        // Spaceship turret: a short, buzzy laser chirp.
        clips["shoot"] = Synth("shoot", 0.11f, t => 1750f * Mathf.Exp(-t * 18f) + 420f, 0.06f, 20f, 0.32f, 0.5f);
        clips["reveal"] = Reveal();
        clips["neutrino"] = Neutrino();
        // Core meltdown: a low, rising, trembling rumble; then the blast.
        clips["meltdown"] = Synth("meltdown", 1.2f, t => 55f + 170f * t * t + 25f * Mathf.Sin(t * 70f), 0.45f, 0.4f, 0.5f, 0.3f);
        clips["explode"] = Synth("explode", 1.5f, t => 95f * Mathf.Exp(-t * 3f) + 28f, 0.75f, 3.2f, 0.95f);
        clips["level"] = Synth("level", 0.9f, t => t < 0.15f ? 523f : t < 0.3f ? 659f : t < 0.45f ? 784f : 1046f, 0f, 2.5f, 0.45f);

        // Redesigned with the toolkit below (the originals stay as "name#old", for the
        // Pendulum > Sound Preview window).
        Redesign("orb", Orb());
        Redesign("hit", Hit());
        clips["aim"] = Aim();
        clips["heartbeat"] = Heartbeat();        // the Stability upgrades' animation
        clips["whirr"] = Whirr();                // the spinning upgrades' animation
        clips["clockTicks"] = ClockTicks();      // Quick Recovery's animation
        clips["swell"] = Swell(true);            // a reach growing (the range upgrades' animation)
        clips["shrink"] = Swell(false);          // ...and Ground State's, pulling in
        clips["shimmer"] = Shimmer();            // the glowing / shining upgrades' animation
        clips["electronSplit"] = ElectronPart(true);    // the electron upgrades' animation: coming apart...
        clips["electronMerge"] = ElectronPart(false);   // ...and back together
        clips["clickOpen"] = LatchClick(true);          // New Orbital / Electron Binding: a high click...
        clips["clickLock"] = LatchClick(false);         // ...and a lower one as it locks in
        clips["recycleQuanta"] = RecycleMerge(true);    // the Recyclers' animation: merged into a quantum...
        clips["recycleStability"] = RecycleMerge(false); // ...or into stability
        clips["whoosh"] = Whoosh();              // the moving upgrades' animation
        clips["ionWhirl"] = IonWhirl();          // Lonely Ion's animation
        clips["buzz"] = NeonBuzz();              // the selection screen's info panel switching on                    // an ability armed: was "charge", which outlasted quick aims
        clips["positronium"] = Positronium();   // used to be "charge", which outlasted the spiral
        clips["annihilate"] = Annihilate();      // used to be "zap"
        clips["heal"] = Heal();                  // these five used to be "orb" too
        clips["pick"] = Pick();
        clips["neutrinoLand"] = NeutrinoLand();
        clips["uiOpen"] = UiClick("uiOpen", false);
        clips["research"] = UiClick("research", true);
        Redesign("coin", Coin());
        Redesign("star", Star());
        Redesign("recycle", Recycle());
        Redesign("full", Full());
        Redesign("pop", Pop());
        Redesign("snap", Snap());
        Redesign("zap", Zap());
        Redesign("boost", Boost());
        Redesign("repel", Repel());
        Redesign("charge", Charge());
        Redesign("shoot", Shoot());
        Redesign("sputter", Sputter());
        Redesign("explode", Explode());
        Redesign("meltdown", Meltdown());
        Redesign("lock", Lock());
        clips["tick"] = Tick();          // these three used to be "lock" too
        clips["block"] = Block();
        clips["conduct"] = Conduct();
        Redesign("warn", Warn());
        Redesign("start", StartSound());
        Redesign("level", Level());
        Redesign("reveal", RevealSound());

        // Render them while the recordings below are loaded and tuned here.
        var jobs = pending;
        pending = null;
        var rendering = RenderAll(jobs);

        // Moments that used to share a synthesized sound; each gets its own key now, starting
        // from the old sound in case its recording is missing.
        clips["levelStart"] = clips["start"];
        clips["levelComplete"] = clips["level"];
        clips["energy"] = clips["level"];
        clips["gammaRain"] = clips["charge"];
        clips["secondWind"] = clips["meltdown"];
        clips["overcharge"] = clips["charge"];
        clips["startPick"] = clips["reveal"];

        // Recorded sounds (Assets/Resources/Sfx) replace the synthesized ones. Their samples are read
        // here, tuned on worker threads (like the synthesized ones, pure math), and put in place in order.
        var recordings = new AudioClip[Files.Length];
        var tuneJobs = new TuneJob[Files.Length];
        for (int i = 0; i < Files.Length; i++)
        {
            recordings[i] = Resources.Load<AudioClip>("Sfx/" + Files[i].file);
            if (recordings[i] == null) continue;
            string key = Files[i].key;
            Tuning tuning = System.Array.Find(Tunings, x => x.key == key);
            if (tuning != null) tuneJobs[i] = TuneRead(recordings[i], tuning);
        }
        var approachClips = LoadApproachClips();
        var approachHz = new float[approachClips.Length];
        System.Threading.Tasks.Parallel.For(0, tuneJobs.Length + approachClips.Length, i =>
        {
            if (i < tuneJobs.Length) tuneJobs[i]?.Process();
            else approachHz[i - tuneJobs.Length] = approachClips[i - tuneJobs.Length].Pitch();
        });
        for (int i = 0; i < Files.Length; i++)
        {
            var (key, file) = Files[i];
            var clip = recordings[i];
            if (clip == null) { Debug.LogWarning("Sfx: missing Resources/Sfx/" + file + ", using the synthesized sound."); continue; }
            Tuning tuning = System.Array.Find(Tunings, x => x.key == key);
            AudioClip tuned = tuning != null ? TuneFinish(tuneJobs[i]) : null;
            if (tuning != null && tuned == null) Debug.LogWarning("Sfx: couldn't read Resources/Sfx/" + file + " to tune it; using it as it is.");
            if (tuned == null) { clips[key] = clip; continue; }
#if UNITY_EDITOR
            if (key == "explode") clips["explode#synth"] = clips["explode"];   // the designed one it replaced (Sound Preview)
            clips[key + "#raw"] = clip;
#endif
            clips[key] = tuned;
        }
        LoadApproach(approachClips, approachHz);
        FillRendered(jobs, rendering);
        clipsBuilt = true;
    }

    // ----------------------------------------------------------- rendering

    static bool clipsBuilt;

    static bool AllClipsAlive()
    {
        if (clips.Count == 0) return false;
        foreach (var c in clips.Values) if (c == null) return false;
        return true;
    }

    /// <summary>Clips waiting for their samples while Init runs (null otherwise).</summary>
    static List<(AudioClip clip, System.Func<float[]> render)> pending;

    /// <summary>
    /// Makes a clip of the given size and fills it with render()'s samples: at once, or, while Init
    /// collects them, later and on a worker thread (render only uses its own state and pure math).
    /// </summary>
    static AudioClip Rendered(string name, int frames, int channels, int rate, System.Func<float[]> render)
    {
        var clip = AudioClip.Create(name, frames, channels, rate, false);
        if (pending != null) pending.Add((clip, render));
        else clip.SetData(render(), 0);
        return clip;
    }

    /// <summary>Starts rendering the collected clips on worker threads (skipping any nothing uses any more).</summary>
    static System.Threading.Tasks.Task<float[][]> RenderAll(List<(AudioClip clip, System.Func<float[]> render)> jobs)
    {
        var live = new HashSet<AudioClip>(clips.Values);
        var data = new float[jobs.Count][];
        return System.Threading.Tasks.Task.Run(() =>
        {
            System.Threading.Tasks.Parallel.For(0, jobs.Count, i =>
            {
                if (live.Contains(jobs[i].clip)) data[i] = jobs[i].render();
            });
            return data;
        });
    }

    /// <summary>Fills the rendered clips (main thread, in the order they were made); drops the unused ones.</summary>
    static void FillRendered(List<(AudioClip clip, System.Func<float[]> render)> jobs, System.Threading.Tasks.Task<float[][]> rendering)
    {
        float[][] data;
        try { data = rendering.Result; }
        catch (System.AggregateException e) { throw e.Flatten().InnerException; }
        for (int i = 0; i < jobs.Count; i++)
        {
            if (data[i] != null) jobs[i].clip.SetData(data[i], 0);
            else Object.Destroy(jobs[i].clip);   // replaced before it was ever used (a build keeps no "#old" copies)
        }
    }

    /// <summary>Sound key -> recording in Resources/Sfx.</summary>
    static readonly (string key, string file)[] Files =
    {
        ("over", "game_over_sfx"),
        ("levelStart", "start_sfx"),
        ("levelComplete", "level_sfx"),
        ("energy", "energy_level_completed_sfx"),
        ("gammaRain", "gamma_rain_sfx"),
        ("neutrino", "neutrino_earned_sfx"),
        ("secondWind", "second_wind_charging_sfx"),
        ("explode", "Explosion"),
        ("overcharge", "overcharge_zap"),
        ("startPick", "magic_click"),
    };

    /// <summary>Length in seconds of a sound (0 if there is none).</summary>
    public static float Length(string name) =>
        clips.TryGetValue(name, out AudioClip c) && c != null ? c.length : 0f;

    // --------------------------------------------------------------- hints

    /// <summary>
    /// A short taste of a sound: its first 'seconds' (faded out), played 'repeats' times
    /// 'gap' seconds apart. Used to announce an enemy before it arrives.
    /// </summary>
    public static void PlayHint(string name, float seconds, float volume = 1f, int repeats = 1, float gap = 0.12f)
    {
#if UNITY_EDITOR
        ReplayHooks.SfxPlayed?.Invoke("hint:" + name + ":" + seconds + ":" + volume + ":" + repeats + ":" + gap);
#endif
        if (src == null) return;
        string key = $"{name}#hint{Mathf.RoundToInt(seconds * 1000f)}x{repeats}";
        if (!clips.TryGetValue(key, out AudioClip c))
        {
            c = clips.TryGetValue(name, out AudioClip full) && full != null ? Hint(key, full, seconds, repeats, gap) : null;
            clips[key] = c;
        }
        LastPlayFrame = Time.frameCount;
        if (c != null) src.PlayOneShot(c, volume);
        else Play(name, volume);
    }

    static AudioClip Hint(string key, AudioClip full, float seconds, int repeats, float gap)
    {
        float[] mono = MonoData(full);
        if (mono == null) return null;
        int rate = full.frequency;
        int len = Mathf.Clamp((int)(seconds * rate), 1, mono.Length);
        int step = len + (int)(gap * rate);
        int fade = Mathf.Max(1, Mathf.Min(len / 3, rate / 50));
        repeats = Mathf.Max(1, repeats);
        var data = new float[step * (repeats - 1) + len];
        for (int r = 0; r < repeats; r++)
            for (int i = 0; i < len; i++)
                data[r * step + i] = mono[i] * Mathf.Clamp01((len - i) / (float)fade);
        var clip = AudioClip.Create(key, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>The frame anything last started playing (see Click).</summary>
    public static int LastPlayFrame { get; private set; } = -1;

    /// <summary>
    /// A UI button was clicked: plays the interface click, unless what the click did already
    /// played a sound this frame (opening the Lab, starting a run...).
    /// </summary>
    public static void Click()
    {
        if (LastPlayFrame != Time.frameCount) Play("uiOpen", 0.5f);
    }

    public static void Play(string name, float volume = 1f)
    {
#if UNITY_EDITOR
        ReplayHooks.SfxPlayed?.Invoke(name + ":" + volume);   // the regression replay's record (editor only)
#endif
        if (src == null) return;
        if (!clips.TryGetValue(name, out AudioClip c) || c == null) return;
        LastPlayFrame = Time.frameCount;
        if (Vary.TryGetValue(name, out float spread)) PlayVaried(c, volume, spread);
        else src.PlayOneShot(c, volume);
    }

    /// <summary>Every sound name (for the preview window), without the cached hints and build-ups.</summary>
    public static IEnumerable<string> Names
    {
        get
        {
            foreach (var k in clips.Keys)
                if (!k.Contains("#hint") && !k.StartsWith("suspense")) yield return k;
        }
    }

    public static bool Ready => src != null;

    static void Redesign(string name, AudioClip clip)
    {
#if UNITY_EDITOR
        if (clips.TryGetValue(name, out AudioClip old)) clips[name + "#old"] = old;   // for the Sound Preview window
#endif
        clips[name] = clip;
    }

    // ----------------------------------------------------------- variation

    /// <summary>
    /// Sounds that change slightly every time they play (pitch spread, as a fraction), so the
    /// frequent ones don't sound like the same sample over and over.
    /// </summary>
    static readonly Dictionary<string, float> Vary = new Dictionary<string, float>
    {
        { "orb", 0.02f }, { "hit", 0.02f }, { "clickOpen", 0.015f }, { "clickLock", 0.015f },
        { "heal", 0.015f }, { "pick", 0.015f }, { "neutrinoLand", 0.01f }, { "uiOpen", 0.03f }, { "research", 0.02f }, { "coin", 0.012f }, { "star", 0.012f }, { "recycle", 0.05f }, { "full", 0.02f },
        { "pop", 0.06f }, { "snap", 0.08f }, { "zap", 0.04f }, { "boost", 0.03f }, { "repel", 0.03f },
        { "shoot", 0.05f }, { "sputter", 0.06f }, { "explode", 0.03f },
        { "tick", 0.06f }, { "block", 0.03f }, { "conduct", 0.03f },
        { "heartbeat", 0.02f }, { "whirr", 0.03f }, { "swell", 0.02f }, { "shrink", 0.02f },
        { "shimmer", 0.015f }, { "electronSplit", 0.02f }, { "electronMerge", 0.02f },
        { "recycleQuanta", 0.015f }, { "recycleStability", 0.015f }, { "whoosh", 0.05f },
        { "ionWhirl", 0.015f }, { "buzz", 0.02f },
    };

    static AudioSource[] voices = new AudioSource[0];
    static int nextVoice;

    /// <summary>Pitch changes need their own source (PlayOneShot shares one pitch).</summary>
    static void InitVoices(GameObject host)
    {
        Transform t = host.transform.Find("SfxVoices");
        if (t == null)
        {
            var go = new GameObject("SfxVoices");
            go.hideFlags = host.hideFlags;
            go.transform.SetParent(host.transform, false);
            t = go.transform;
        }
        var list = new List<AudioSource>(t.GetComponents<AudioSource>());
        while (list.Count < 8) list.Add(t.gameObject.AddComponent<AudioSource>());
        foreach (var v in list) { v.playOnAwake = false; v.spatialBlend = 0f; v.loop = false; }
        voices = list.ToArray();
    }

    static void PlayVaried(AudioClip c, float volume, float spread)
    {
        AudioSource v = null;
        for (int i = 0; i < voices.Length && v == null; i++)
        {
            var cand = voices[(nextVoice + i) % voices.Length];
            if (cand != null && !cand.isPlaying) v = cand;
        }
        if (v == null && voices.Length > 0) v = voices[nextVoice % voices.Length];   // all busy: take the oldest
        nextVoice = (nextVoice + 1) % Mathf.Max(1, voices.Length);
        if (v == null) { src.PlayOneShot(c, volume); return; }
        v.clip = c;
        v.pitch = 1f + Random.Range(-spread, spread);
        v.volume = volume * Random.Range(0.9f, 1f);
        v.Play();
    }

    /// <summary>
    /// Character mystery box build-up, exactly 'dur' seconds long so it lands on the reveal:
    /// a low hum for the first quarter, then a rising, ever faster trembling tone over a rumble.
    /// </summary>
    public static void PlaySuspense(float dur, float volume = 1f)
    {
#if UNITY_EDITOR
        ReplayHooks.SfxPlayed?.Invoke("suspense:" + dur + ":" + volume);
#endif
        if (src == null) return;
        string key = "suspense" + Mathf.RoundToInt(dur * 100f);
        if (!clips.TryGetValue(key, out AudioClip c) || c == null)
        {
            c = Suspense(key, Mathf.Max(0.3f, dur));
            clips[key] = c;
        }
        src.PlayOneShot(c, volume);
    }

    static AudioClip Suspense(string name, float dur)
    {
        float tonePhase = 0f, tonePhase2 = 0f, humPhase = 0f, tremPhase = 0f;
        var rumbleF = new Svf();
        var rng = new System.Random(7);
        return Design(name, dur, 0.35f, 0.3f, 0.5f, t =>
        {
            float k = Mathf.Clamp01(t / dur);
            float build = Mathf.Clamp01((k - 0.25f) / 0.75f);          // matches the card's shake
            float b2 = build * build;

            humPhase += 2f * Mathf.PI * (Note(38) * (1f + 0.18f * build)) / Rate;   // D2, drifting up
            float hum = Mathf.Sin(humPhase) * 0.6f + Mathf.Sin(humPhase * 2f) * 0.2f;

            rumbleF.Run(Noise(rng), 120f + 500f * build, 0.9f);          // low rumble, opening up
            float rumble = rumbleF.Low * 2.2f * (0.3f + 0.7f * build);

            float f = Note(55) * Mathf.Pow(2f, 2.2f * b2);              // G3, up ~2 octaves
            tonePhase += 2f * Mathf.PI * f / Rate;
            tonePhase2 += 2f * Mathf.PI * f * 1.006f / Rate;            // detuned twin: a slow shimmer
            tremPhase += 2f * Mathf.PI * (4f + 14f * build) / Rate;      // tremble speeds up
            float trem = 0.5f + 0.5f * Mathf.Sin(tremPhase);
            float tone = (Mathf.Sin(tonePhase + 0.5f * b2 * Mathf.Sin(tonePhase * 2f)) + 0.7f * Mathf.Sin(tonePhase2)
                          + 0.25f * Mathf.Sin(tonePhase * 1.5f)) * 0.6f * trem * b2;

            float env = 0.25f + 0.75f * b2;
            return (hum * 0.35f + rumble * 0.4f + tone * 0.5f) * env * 0.55f;
        });
    }

    /// <summary>
    /// Neutrino earned: two struck glass tones (inharmonic partials, like a wine glass or a glass
    /// bell) ringing a fifth apart with a slow shimmer, over a breath of airy noise.
    /// </summary>
    static AudioClip Neutrino()
    {
        float[] ratios = { 1f, 2.32f, 4.25f, 6.63f };   // glass-like, not whole-number harmonics
        float[] amps = { 1f, 0.45f, 0.22f, 0.1f };
        float[] decays = { 2.2f, 3.6f, 6f, 9f };
        float[] roots = { 1318.5f, 1975.5f };         // E6, then B6
        float[] starts = { 0f, 0.11f };
        float[,] ph = new float[2, 4];
        float lp = 0f, hp = 0f;
        var rng = new System.Random(23);
        return Build("neutrino", 1.8f, t =>
        {
            float v = 0f;
            for (int n = 0; n < 2; n++)
            {
                float tt = t - starts[n];
                if (tt < 0f) continue;
                float attack = Mathf.Clamp01(tt * 900f);
                for (int i = 0; i < ratios.Length; i++)
                {
                    float shimmer = 1f + 0.0025f * Mathf.Sin(tt * (5.5f + i * 1.7f));
                    ph[n, i] += 2f * Mathf.PI * roots[n] * ratios[i] * shimmer / Rate;
                    v += Mathf.Sin(ph[n, i]) * amps[i] * Mathf.Exp(-tt * decays[i]) * attack * (n == 0 ? 1f : 0.8f);
                }
            }
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.5f;
            hp = noise - lp;                                         // thin, airy
            float air = hp * Mathf.Exp(-t * 5f) * 0.12f;
            return v * 0.16f + air;
        });
    }

    /// <summary>Character reveal: a soft boom, a whoosh and a bright rising chord.</summary>
    static AudioClip Reveal()
    {
        float boomPhase = 0f, lp = 0f;
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
        float[] phases = new float[notes.Length];
        var rng = new System.Random(11);
        return Build("reveal", 1.4f, t =>
        {
            boomPhase += 2f * Mathf.PI * (60f + 90f * Mathf.Exp(-t * 18f)) / Rate;
            float boom = Mathf.Sin(boomPhase) * Mathf.Exp(-t * 7f);

            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.35f;
            float whoosh = lp * Mathf.Exp(-t * 9f);

            float chord = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float start = i * 0.045f;                               // quick upward arpeggio
                float vib = 1f + 0.004f * Mathf.Sin(t * 30f + i);
                phases[i] += 2f * Mathf.PI * notes[i] * vib / Rate;
                if (t < start) continue;
                float e = Mathf.Exp(-(t - start) * 2.6f) * Mathf.Clamp01((t - start) * 200f);
                chord += Mathf.Sin(phases[i]) * e;
            }
            return boom * 0.55f + whoosh * 0.35f + chord * 0.16f;
        });
    }

}
