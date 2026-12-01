using System.Collections.Generic;
using UnityEngine;

/// <summary>Sfx (partial): the synthesis toolkit: filter, room, envelopes, renderers.</summary>
public static partial class Sfx
{
    // ============================================================ toolkit

    const float Tau = 2f * Mathf.PI;

    static float Note(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

    static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

    /// <summary>Envelope: rises over 'attack' seconds, then decays exponentially (0 before t = 0).</summary>
    static float Env(float t, float attack, float decay) =>
        t < 0f ? 0f : Mathf.Clamp01(t / Mathf.Max(1e-4f, attack)) * Mathf.Exp(-t * decay);

    /// <summary>Phase (in cycles) of a tone gliding from f0 to f1 on an exponential curve.</summary>
    static float Glide(float t, float f0, float f1, float speed) =>
        f1 * t + (f0 - f1) * (1f - Mathf.Exp(-t * speed)) / speed;

    /// <summary>
    /// A soft glassy note that slides up into pitch over its first few milliseconds, with a
    /// little FM brightness at the start that fades.
    /// </summary>
    static float Ping(float t, float f, float decay)
    {
        if (t < 0f) return 0f;
        float p = Tau * Glide(t, f * 0.88f, f, 60f);
        float bright = 0.7f * Mathf.Exp(-t * 30f);
        float s = Mathf.Sin(p + bright * Mathf.Sin(2f * p)) + 0.12f * Mathf.Sin(3.01f * p) * Mathf.Exp(-t * decay);
        return s * Env(t, 0.003f, decay);
    }

    static readonly float[] GlassRatio = { 1f, 2.76f, 5.4f, 8.93f };   // inharmonic, like glass or a small bell
    static readonly float[] GlassAmp = { 1f, 0.45f, 0.22f, 0.1f };
    static readonly float[] GlassDecay = { 1f, 1.8f, 3f, 4.5f };

    /// <summary>A struck glass bell: inharmonic partials, the high ones dying first.</summary>
    static float Glass(float t, float f, float decay)
    {
        if (t < 0f) return 0f;
        float v = 0f;
        for (int i = 0; i < GlassRatio.Length; i++)
        {
            float hz = f * GlassRatio[i];
            if (hz > Rate * 0.45f) break;
            v += Mathf.Sin(Tau * hz * t) * GlassAmp[i] * Mathf.Exp(-t * decay * GlassDecay[i]);
        }
        return v * Mathf.Clamp01(t * 800f) * 0.6f;
    }

    /// <summary>A plucked string-ish note: harmonics falling off in level, the high ones dying first.</summary>
    static float Pluck(float t, float f, float decay)
    {
        if (t < 0f) return 0f;
        float v = 0f;
        for (int k = 1; k <= 6; k++)
        {
            if (f * k > Rate * 0.45f) break;
            v += Mathf.Sin(Tau * f * k * t) / k * Mathf.Exp(-t * decay * (0.6f + 0.4f * k));
        }
        return v * Mathf.Clamp01(t * 1500f);
    }

    /// <summary>A rounded, muted low note (a few odd harmonics, slightly detuned pair).</summary>
    static float Muted(float t, float f, float decay)
    {
        if (t < 0f) return 0f;
        float v = 0f;
        for (int d = 0; d < 2; d++)
        {
            float p = Tau * f * (d == 0 ? 1f : 1.006f) * t;
            v += Mathf.Sin(p) + 0.25f * Mathf.Sin(3f * p) + 0.08f * Mathf.Sin(5f * p);
        }
        return v * 0.5f * Env(t, 0.004f, decay);
    }

    /// <summary>State-variable filter (low, band and high pass at once).</summary>
    class Svf
    {
        float ic1, ic2;
        public float Low, Band, High;
        public int rate = Rate;

        public void Run(float x, float hz, float q)
        {
            float g = Mathf.Tan(Mathf.PI * Mathf.Clamp(hz, 20f, rate * 0.45f) / rate);
            float k = 1f / Mathf.Max(0.1f, q);
            float a1 = 1f / (1f + g * (g + k)), a2 = g * a1, a3 = g * a2;
            float v3 = x - ic2;
            float v1 = a1 * ic1 + a2 * v3;
            float v2 = ic2 + a2 * ic1 + a3 * v3;
            ic1 = 2f * v1 - ic1;
            ic2 = 2f * v2 - ic2;
            Low = v2;
            Band = v1;
            High = x - k * v1 - v2;
        }
    }

    /// <summary>
    /// A small stereo room (4 damped combs + 2 allpasses per side, slightly different lengths
    /// left and right), about 0.8 s long: the shared space every designed sound is put in.
    /// </summary>
    class Room
    {
        const float Damp = 0.35f;
        readonly float Feedback = 0.78f;   // higher rings longer (0.9: about twice as long)
        readonly float[][] comb = new float[8][];
        readonly int[] combPos = new int[8];
        readonly float[] combLp = new float[8];
        readonly float[][] ap = new float[4][];
        readonly int[] apPos = new int[4];

        public Room(float feedback) : this() { Feedback = Mathf.Clamp(feedback, 0.5f, 0.95f); }

        public Room()
        {
            int[] combLen = { 781, 832, 894, 949 };
            int[] apLen = { 389, 309 };
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < 4; i++) comb[s * 4 + i] = new float[combLen[i] + s * 17];
                for (int i = 0; i < 2; i++) ap[s * 2 + i] = new float[apLen[i] + s * 17];
            }
        }

        public void Process(float x, out float l, out float r)
        {
            l = Side(0, x);
            r = Side(1, x);
        }

        float Side(int s, float x)
        {
            float input = x * 0.25f, sum = 0f;
            for (int i = 0; i < 4; i++)
            {
                int c = s * 4 + i;
                float[] buf = comb[c];
                float o = buf[combPos[c]];
                combLp[c] += (o - combLp[c]) * (1f - Damp);
                buf[combPos[c]] = input + combLp[c] * Feedback;
                if (++combPos[c] >= buf.Length) combPos[c] = 0;
                sum += o;
            }
            for (int i = 0; i < 2; i++)
            {
                int a = s * 2 + i;
                float[] buf = ap[a];
                float d = buf[apPos[a]];
                buf[apPos[a]] = sum + d * 0.5f;
                sum = d - sum * 0.5f;
                if (++apPos[a] >= buf.Length) apPos[a] = 0;
            }
            return sum;
        }
    }

    /// <summary>
    /// Renders 'sample' for 'dur' seconds (dry, mono), then adds 'tail' seconds of the shared
    /// room at 'wet', and normalizes the stereo result to a peak of 'peak'.
    /// </summary>
    static AudioClip Design(string name, float dur, float tail, float wet, float peak, System.Func<float, float> sample)
    {
        int n = Mathf.Max(1, (int)(dur * Rate)), total = n + (int)(tail * Rate);
        return Rendered(name, total, 2, Rate, () =>
        {
            var room = new Room();
            var data = new float[total * 2];
            float max = 1e-6f;
            for (int i = 0; i < total; i++)
            {
                float dry = 0f;
                if (i < n)
                {
                    float t = i / (float)Rate;
                    dry = sample(t) * Mathf.Clamp01(t * 400f) * Mathf.Clamp01((dur - t) * 200f);
                }
                room.Process(dry, out float l, out float r);
                float L = dry + l * wet, R = dry + r * wet;
                data[2 * i] = L;
                data[2 * i + 1] = R;
                max = Mathf.Max(max, Mathf.Max(Mathf.Abs(L), Mathf.Abs(R)));
            }
            float g = peak / max;
            int fade = Mathf.Min(total, Rate / 20);   // the room's last moments fade to silence
            for (int i = 0; i < total; i++)
            {
                float e = i >= total - fade ? (total - i) / (float)fade : 1f;
                data[2 * i] *= g * e;
                data[2 * i + 1] *= g * e;
            }
            return data;
        });
    }

    const int Rate = 44100;

    /// <summary>Renders sample(t) for 'dur' seconds, with tiny fades at both ends.</summary>
    static AudioClip Build(string name, float dur, System.Func<float, float> sample)
    {
        int n = Mathf.Max(1, (int)(dur * Rate));
        return Rendered(name, n, 1, Rate, () =>
        {
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float edge = Mathf.Clamp01(t * 400f) * Mathf.Clamp01((dur - t) * 60f);
                data[i] = Mathf.Clamp(sample(t) * edge, -1f, 1f);
            }
            return data;
        });
    }

    /// <param name="square">0 = pure sine, 1 = square wave (buzzier).</param>
    static AudioClip Synth(string name, float dur, System.Func<float, float> freq, float noiseMix, float decay, float vol, float square = 0f)
    {
        const int rate = 44100;
        int n = Mathf.Max(1, (int)(dur * rate));
        return Rendered(name, n, 1, rate, () =>
        {
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                phase += 2f * Mathf.PI * freq(t) / rate;
                float sine = Mathf.Sin(phase);
                float tone = Mathf.Lerp(sine, Mathf.Sign(sine) * 0.7f, square);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float s = tone * (1f - noiseMix) + noise * noiseMix;
                float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 400f) * Mathf.Clamp01((dur - t) * 60f);
                data[i] = s * env * vol;
            }
            return data;
        });
    }
}
