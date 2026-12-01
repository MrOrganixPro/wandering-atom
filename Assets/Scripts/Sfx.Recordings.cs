using System.Collections.Generic;
using UnityEngine;

/// <summary>Sfx (partial): the recorded sounds: tuning them into key, the approach set.</summary>
public static partial class Sfx
{
    // ------------------------------------------------------------ approach

    /// <summary>The enemy-approaching sounds (Resources/Sfx/Approach), lowest pitch first.</summary>
    static AudioClip[] approach = new AudioClip[0];

    /// <summary>Plays the approach sound for 'pace' (0 = slowest spawning, lowest pitch; 1 = fastest, highest).</summary>
    public static void PlayApproach(float pace, float volume = 1f)
    {
#if UNITY_EDITOR
        ReplayHooks.SfxPlayed?.Invoke("approach:" + pace + ":" + volume);
#endif
        if (src == null) return;
        if (approach.Length == 0) { Play("warn", volume); return; }
        LastPlayFrame = Time.frameCount;
        int i = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(pace) * approach.Length), 0, approach.Length - 1);
        src.PlayOneShot(approach[i], volume);
    }

    /// <summary>Loads the approach sounds and sorts them by their measured pitch.</summary>
    /// <summary>An approach sound's samples (read on the main thread), to measure its pitch anywhere.</summary>
    class ApproachClip
    {
        public AudioClip clip;
        public float[] mono;
        public int rate;
        public float Pitch() => EstimatePitch(mono, rate);
    }

    static ApproachClip[] LoadApproachClips()
    {
        var loaded = Resources.LoadAll<AudioClip>("Sfx/Approach");
        var list = new List<ApproachClip>();
        foreach (var c in loaded) if (c != null) list.Add(new ApproachClip { clip = c, mono = MonoData(c), rate = c.frequency });
        return list.ToArray();
    }

    static void LoadApproach(ApproachClip[] measured, float[] hz)
    {
        var list = new List<(AudioClip clip, float hz)>();
        for (int i = 0; i < measured.Length; i++) list.Add((measured[i].clip, hz[i]));
        // Unmeasurable ones (0 Hz) keep their file order, after sorting by name.
        list.Sort((a, b) => string.CompareOrdinal(a.clip.name, b.clip.name));
        if (list.TrueForAll(x => x.hz > 0f)) list.Sort((a, b) => a.hz.CompareTo(b.hz));
        approach = list.ConvertAll(x => x.clip).ToArray();

        var order = new System.Text.StringBuilder("Sfx: approach sounds, low to high:");
        foreach (var x in list) order.Append($" {x.clip.name} ({x.hz:0} Hz)");
        Debug.Log(order.ToString());
    }

    /// <summary>
    /// Fundamental frequency of the loudest part of a clip (normalized autocorrelation over a
    /// short window), or 0 if it can't be read or has no clear pitch.
    /// </summary>
    static float EstimatePitch(float[] mono, int rate)
    {
        if (mono == null || mono.Length < PitchWin * 2) return 0f;

        // Loudest window.
        int best = 0;
        float bestE = -1f;
        for (int s = 0; s + PitchWin * 2 <= mono.Length; s += 512)
        {
            float e = 0f;
            for (int i = 0; i < PitchWin; i++) e += mono[s + i] * mono[s + i];
            if (e > bestE) { bestE = e; best = s; }
        }
        if (bestE <= 1e-6f) return 0f;
        float hz = PitchAt(mono, best, rate, out float clarity);
        return clarity >= 0.5f ? hz : 0f;   // below that: noise, no clear pitch
    }

    const int PitchWin = 2048;

    /// <summary>
    /// Pitch of the window starting at 'start' (needs a window plus the longest lag after it),
    /// with how clearly periodic it is (0..1). 0 Hz if there is none between 50 Hz and 2 kHz.
    /// </summary>
    static float PitchAt(float[] mono, int start, int rate, out float clarity)
    {
        clarity = 0f;
        int minLag = Mathf.Max(2, rate / 2000), maxLag = Mathf.Min(PitchWin, rate / 50);
        if (start + PitchWin + maxLag >= mono.Length) return 0f;
        var nsdf = new float[maxLag + 1];
        float top = 0f;
        for (int lag = minLag; lag <= maxLag; lag++)
        {
            float ac = 0f, m = 0f;
            for (int i = 0; i < PitchWin; i++)
            {
                float a = mono[start + i], b = mono[start + i + lag];
                ac += a * b;
                m += a * a + b * b;
            }
            nsdf[lag] = m > 0f ? 2f * ac / m : 0f;
            top = Mathf.Max(top, nsdf[lag]);
        }
        clarity = top;
        if (top <= 0f) return 0f;

        // The first peak close to the best one (avoids picking a lower octave).
        for (int lag = minLag + 1; lag < maxLag; lag++)
        {
            float v = nsdf[lag];
            if (v >= 0.9f * top && v >= nsdf[lag - 1] && v >= nsdf[lag + 1])
            {
                float a = nsdf[lag - 1], b = v, c = nsdf[lag + 1];
                float d = a - 2f * b + c;
                float shift = Mathf.Abs(d) > 1e-6f ? 0.5f * (a - c) / d : 0f;   // parabolic refinement
                return rate / (lag + shift);
            }
        }
        return 0f;
    }

    static float[] MonoData(AudioClip clip)
    {
        if (clip.loadState != AudioDataLoadState.Loaded && !clip.LoadAudioData()) return null;
        int ch = Mathf.Max(1, clip.channels);
        var raw = new float[clip.samples * ch];
        if (!clip.GetData(raw, 0)) return null;
        if (ch == 1) return raw;
        var mono = new float[clip.samples];
        for (int i = 0; i < mono.Length; i++)
        {
            float s = 0f;
            for (int c = 0; c < ch; c++) s += raw[i * ch + c];
            mono[i] = s / ch;
        }
        return mono;
    }

    // ------------------------------------------------------- recordings

    /// <summary>How a recording is fitted to the designed sounds (see Tune).</summary>
#pragma warning disable 0649   // some options are only there for recordings that need them
    class Tuning
    {
        public string key;
        public float peak = 0.5f;        // loudness it's normalized to (the designed sounds use 0.3..0.9)
        public float highCut = 20000f;   // Hz: rounds off a harsh top end
        public float room = 0.3f;        // how much of the shared room
        public float maxLength = 60f;    // seconds; longer ones fade out over their last half second
        public bool toKey;               // shift its notes into D minor (the music's key)
        public float pitch;              // extra shift, in semitones
        public float sub;                // a deep punch under the hit (120 to 35 Hz), 0..1
        public float thump;              // a body blow under the hit (180 to 60 Hz, quicker), 0..1
        public float crack;              // a bright crack at the very start, 0..1
        public float air;                // brightens the top end (a shelf from about 4 kHz up), 0..1
        public float decay;              // how long the room rings (its feedback, 0.78 normally; 0 = normal)
        public float tail = 0.5f;        // seconds the room keeps ringing after the sound itself ends
    }
#pragma warning restore 0649

    static readonly Tuning[] Tunings =
    {
        // The arpeggios: in key, a little softer on top, in the room.
        // Level start: brighter (no top cut, a lifted top end), two semitones down, ringing out longer.
        new Tuning { key = "levelStart", peak = 0.45f, room = 0.5f, pitch = -2f, air = 0.6f, decay = 0.9f, tail = 2f },
        new Tuning { key = "levelComplete", peak = 0.5f, highCut = 10000f, room = 0.35f, toKey = true },
        new Tuning { key = "neutrino", peak = 0.45f, highCut = 12000f, room = 0.4f, toKey = true },
        // Game over: in key, a touch softer on top and in the room.
        new Tuning { key = "over", peak = 0.6f, highCut = 9000f, room = 0.25f, toKey = true },
        new Tuning { key = "explode", peak = 0.9f, highCut = 6500f, room = 0.3f, maxLength = 2.2f, sub = 0.35f },
        // Conductive overcharged: the crackle kept, the harshest top taken off, short enough to stay out of the way.
        new Tuning { key = "overcharge", peak = 0.55f, highCut = 11000f, room = 0.25f, maxLength = 1f },
        // START on the selection screen: the click, in key, ending with the 1.3 s transition.
        new Tuning { key = "startPick", peak = 0.55f, highCut = 12000f, room = 0.3f, maxLength = 1.4f, toKey = true },
        // Breaking into the next sector: the glass, with a deep punch under the hit.
        new Tuning { key = "breachGlass", peak = 0.8f, highCut = 15000f, room = 0.3f, sub = 0.35f, tail = 0.8f },
        // A failed breach bouncing back: the "wrong answer" sound, sped up (a fifth higher, 1.5x as
        // fast) and in key; its silent end cut off.
        new Tuning { key = "breachBounce", peak = 0.6f, highCut = 14000f, room = 0.2f, pitch = 7f, toKey = true, maxLength = 0.6f, tail = 0.3f },
    };

    /// <summary>
    /// Fits a recording to the designed sounds: starts it on its first sound (no silence before
    /// it), shifts it into D minor if asked (and/or by 'pitch'), rounds off the highs, layers
    /// synthesized punch under the hit, puts it in the shared room, caps its length and
    /// normalizes it. Null if the clip can't be read.
    /// </summary>
    /// <summary>A recording being tuned: read on the main thread, processed anywhere, made into a clip on the main thread.</summary>
    class TuneJob
    {
        public Tuning tu;
        public float[] src;
        public int ch, rate, samples;
        public float length;
        public float[] data;   // the result (null: it couldn't be tuned)
        public int total;
        public string log;

        public void Process() => data = TuneSamples(this);
    }

    static AudioClip Tune(AudioClip raw, Tuning tu)
    {
        var job = TuneRead(raw, tu);
        job?.Process();
        return TuneFinish(job);
    }

    /// <summary>Reads a recording's samples (main thread). Null if it can't be read.</summary>
    static TuneJob TuneRead(AudioClip raw, Tuning tu)
    {
        if (raw.loadState != AudioDataLoadState.Loaded && !raw.LoadAudioData()) return null;
        int ch = Mathf.Max(1, raw.channels);
        var src = new float[raw.samples * ch];
        if (!raw.GetData(src, 0)) return null;
        return new TuneJob { tu = tu, src = src, ch = ch, rate = raw.frequency, samples = raw.samples, length = raw.length };
    }

    /// <summary>The tuned recording as a clip (main thread), logging what was done. Null if it couldn't be tuned.</summary>
    static AudioClip TuneFinish(TuneJob job)
    {
        if (job == null || job.data == null) return null;
        var clip = AudioClip.Create(job.tu.key, job.total, 2, job.rate, false);
        clip.SetData(job.data, 0);
        Debug.Log(job.log);
        return clip;
    }

    /// <summary>
    /// The tuning itself (pure math, any thread): trims the lead-in, shifts it into key, filters
    /// it, adds the punch, puts it in the room, caps its length and normalizes it.
    /// </summary>
    static float[] TuneSamples(TuneJob job)
    {
        Tuning tu = job.tu;
        float[] src = job.src;
        int ch = job.ch, rate = job.rate, samples = job.samples;

        float peak = 0f;
        foreach (float x in src) peak = Mathf.Max(peak, Mathf.Abs(x));
        if (peak <= 1e-5f) return null;
        int start = 0;   // first frame louder than 3% of the peak, minus 5 ms
        while (start < samples && Mathf.Abs(src[start * ch]) < peak * 0.03f && Mathf.Abs(src[start * ch + ch - 1]) < peak * 0.03f) start++;
        start = Mathf.Max(0, start - rate / 200);

        float keyCents = 0f;
        string notes = "";
        if (tu.toKey) keyCents = KeyShift(src, ch, start, rate, tu.pitch, out notes);   // (into key after its own shift)
        float cents = keyCents + tu.pitch * 100f;
        float ratio = Mathf.Pow(2f, cents / 1200f);   // > 1: higher (and shorter)

        int left = (int)((samples - start - 1) / ratio);
        int body = Mathf.Max(1, Mathf.Min(left, (int)(tu.maxLength * rate)));
        bool capped = body < left;
        int fade = capped ? Mathf.Min(body, rate / 2) : Mathf.Min(body, rate / 50);
        int total = body + (int)(Mathf.Max(0.1f, tu.tail) * rate);   // room tail
        bool cut = tu.highCut < 19000f;
        var lpL = new Svf { rate = rate };
        var lpR = new Svf { rate = rate };
        var crackF = new Svf { rate = rate };
        var airL = new Svf { rate = rate };
        var airR = new Svf { rate = rate };
        var rng = new System.Random(113);
        var room = tu.decay > 0f ? new Room(tu.decay) : new Room();
        var data = new float[total * 2];
        float max = 1e-6f;
        for (int i = 0; i < total; i++)
        {
            float l = 0f, r = 0f;
            if (i < body)
            {
                float pos = start + i * ratio;
                int j = (int)pos;
                float f = pos - j;
                int a = j * ch, b = Mathf.Min(j + 1, samples - 1) * ch;
                l = src[a] + (src[b] - src[a]) * f;
                r = src[a + ch - 1] + (src[b + ch - 1] - src[a + ch - 1]) * f;
                if (cut)
                {
                    lpL.Run(l, tu.highCut, 0.7f);
                    lpR.Run(r, tu.highCut, 0.7f);
                    l = lpL.Low;
                    r = lpR.Low;
                }
                if (tu.air > 0f)   // the top end lifted: its highs added back on top
                {
                    airL.Run(l, 4000f, 0.7f);
                    airR.Run(r, 4000f, 0.7f);
                    l += airL.High * tu.air;
                    r += airR.High * tu.air;
                }

                float t = i / (float)rate, layer = 0f;
                if (tu.sub > 0f) layer += Mathf.Sin(Tau * Glide(t, 120f, 35f, 5f)) * Env(t, 0.002f, 3.2f) * tu.sub;
                if (tu.thump > 0f) layer += Mathf.Sin(Tau * Glide(t, 180f, 60f, 25f)) * Env(t, 0.001f, 14f) * tu.thump;
                if (tu.crack > 0f)
                {
                    crackF.Run(Noise(rng), 3500f, 0.7f);
                    layer += crackF.High * Env(t, 0.0005f, 90f) * tu.crack * 1.5f;
                }
                float e = i >= body - fade ? (body - i) / (float)fade : 1f;
                e *= e;
                l = (l + layer * peak) * e;
                r = (r + layer * peak) * e;
            }
            room.Process((l + r) * 0.5f, out float rl, out float rr);
            float L = l + rl * tu.room, R = r + rr * tu.room;
            data[2 * i] = L;
            data[2 * i + 1] = R;
            max = Mathf.Max(max, Mathf.Max(Mathf.Abs(L), Mathf.Abs(R)));
        }
        float g = tu.peak / max;
        int tailFade = rate / 20;
        for (int i = 0; i < total; i++)
        {
            float e = i >= total - tailFade ? (total - i) / (float)tailFade : 1f;
            data[2 * i] *= g * e;
            data[2 * i + 1] *= g * e;
        }
        string keyNote = tu.toKey ? ". Notes found: " + (notes.Length > 0 ? notes : "none, so not shifted into key") : "";
        job.log = $"Sfx: tuned {tu.key} ({job.length:0.00} s, {ch} ch, {rate} Hz): trimmed {start / (float)rate:0.000} s of lead-in, "
                + $"shifted {cents:0} cents, kept {body / (float)rate:0.00} s{(capped ? " (capped)" : "")}{keyNote}.";
        job.total = total;
        return data;
    }

    static readonly int[] DMinor = { 2, 4, 5, 7, 9, 10, 0 };   // pitch classes: D E F G A Bb C
    static readonly string[] NoteNames = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "Bb", "B" };

    /// <summary>
    /// How many cents to shift a recording so its notes land in D minor: finds the pitch of its
    /// loud, clearly tonal moments, then picks the shift (within 2.5 semitones, smaller preferred)
    /// that puts them closest to D minor notes, weighted by loudness. 0 if it has no clear notes.
    /// </summary>
    static float KeyShift(float[] src, int ch, int start, int rate, float transpose, out string notes)
    {
        notes = "";
        int frames = src.Length / ch;
        var mono = new float[Mathf.Max(0, frames - start)];
        for (int i = 0; i < mono.Length; i++)
        {
            float v = 0f;
            for (int c = 0; c < ch; c++) v += src[(start + i) * ch + c];
            mono[i] = v / ch;
        }

        // Only the first few seconds, and only the loudest moments of them: each pitch reading
        // costs a few million operations, and this runs while the game starts.
        const float Seconds = 6f;
        const int MaxReadings = 40;
        int scanEnd = Mathf.Min(mono.Length, (int)(Seconds * rate));
        var energy = new List<(int at, float e)>();
        float loudest = 0f;
        for (int s = 0; s + PitchWin * 2 < scanEnd; s += PitchWin)
        {
            float e = 0f;
            for (int i = 0; i < PitchWin; i++) e += mono[s + i] * mono[s + i];
            energy.Add((s, e));
            loudest = Mathf.Max(loudest, e);
        }
        energy.Sort((x, y) => y.e.CompareTo(x.e));
        if (energy.Count > MaxReadings) energy.RemoveRange(MaxReadings, energy.Count - MaxReadings);
        energy.Sort((x, y) => x.at.CompareTo(y.at));   // back in time order, for the note list

        var found = new List<(float midi, float weight)>();
        var named = new System.Text.StringBuilder();
        int lastNote = int.MinValue;
        foreach (var (at, e) in energy)
        {
            if (e < loudest * 0.08f) continue;
            float hz = PitchAt(mono, at, rate, out float clarity);
            if (hz <= 0f || clarity < 0.8f) continue;
            float midi = 69f + 12f * Mathf.Log(hz / 440f, 2f) + transpose;   // where 'pitch' will put it
            found.Add((midi, Mathf.Sqrt(e) * clarity));
            int rounded = Mathf.RoundToInt(midi);
            if (rounded != lastNote && named.Length < 120)
            {
                named.Append(named.Length > 0 ? " " : "").Append(NoteNames[((rounded % 12) + 12) % 12]).Append(rounded / 12 - 1);
                lastNote = rounded;
            }
        }
        if (found.Count < 2) return 0f;
        notes = named.ToString();

        float bestShift = 0f, bestCost = float.MaxValue;
        for (int cents = -250; cents <= 250; cents += 5)
        {
            float cost = 0f, total = 0f;
            foreach (var (midi, w) in found)
            {
                float m = midi + cents / 100f, nearest = float.MaxValue;
                foreach (int pc in DMinor)
                    nearest = Mathf.Min(nearest, Mathf.Abs(Mathf.Repeat(m - pc + 6f, 12f) - 6f));   // semitones to that note
                cost += w * nearest * nearest;
                total += w;
            }
            cost = cost / Mathf.Max(1e-6f, total) + Mathf.Abs(cents) * 0.0004f;   // prefer the smallest shift that works
            if (cost < bestCost) { bestCost = cost; bestShift = cents; }
        }
        return bestShift;
    }
}
