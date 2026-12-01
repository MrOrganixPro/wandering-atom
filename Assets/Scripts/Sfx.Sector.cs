using UnityEngine;

/// <summary>
/// Sfx (partial): the sector breach (GameManager.Sector, PendulumController.Breach): the atom
/// charging, lifting out of the plane, breaking through or sputtering out, and dropping into
/// the next sector.
/// </summary>
public static partial class Sfx
{
    /// <summary>Adds the breach sounds (called from Init with the other designs).</summary>
    static void DesignSectorSounds()
    {
        clips["sectorCharged"] = SectorCharged();
        clips["breachRise"] = BreachRise();
        clips["breachLaunch"] = BreachLaunch();
        clips["breachBounce"] = BreachBounce();
        clips["arrive"] = Arrive();
    }

    /// <summary>
    /// The last photon in: a bright A-major glass arpeggio climbing over a low hum of power that
    /// swells in and holds, shimmering (the atom is charged and waiting).
    /// </summary>
    static AudioClip SectorCharged()
    {
        int[] notes = { 81, 85, 88, 93, 97 };   // A5 C#6 E6 A6 C#7
        return Design("sectorCharged", 1.2f, 0.9f, 0.45f, 0.5f, t =>
        {
            float v = 0f;
            for (int i = 0; i < notes.Length; i++) v += Glass(t - i * 0.055f, Note(notes[i]), 3.2f) * (0.5f + 0.08f * i);
            float swell = Mathf.Clamp01(t / 0.35f) * Mathf.Exp(-Mathf.Max(0f, t - 0.5f) * 2.5f);
            float hum = (Mathf.Sin(Tau * Note(45) * t) + 0.5f * Mathf.Sin(Tau * Note(57) * t) + 0.25f * Mathf.Sin(Tau * Note(64) * t))
                        * swell * (0.8f + 0.2f * Mathf.Sin(Tau * 7f * t)) * 0.3f;
            return v + hum;
        });
    }

    /// <summary>
    /// The atom lifting out of the plane: a soft push off, then air rushing up a rising filter and
    /// a tone climbing under it, trembling faster and faster: tension, cut off at the top.
    /// </summary>
    static AudioClip BreachRise()
    {
        var air = new Svf();
        var rng = new System.Random(211);
        return Design("breachRise", 0.82f, 0.35f, 0.3f, 0.5f, t =>
        {
            float k = Mathf.Clamp01(t / 0.8f);
            float push = Mathf.Sin(Tau * Glide(t, 95f, 48f, 18f)) * Env(t, 0.003f, 10f) * 0.7f;
            air.Run(Noise(rng), 300f + 5200f * k * k, 2.4f);
            float rush = air.Band * (0.15f + 1.1f * k * k);
            float trem = 1f + 0.35f * Mathf.Sin(Tau * (5f + 26f * k) * t);
            float tone = (Mathf.Sin(Tau * Glide(t, 110f, 560f, 1.4f)) + 0.3f * Mathf.Sin(2f * Tau * Glide(t, 110f, 560f, 1.4f)))
                         * (0.08f + 0.32f * k) * trem;
            return push + rush + tone;
        });
    }

    /// <summary>
    /// Through: a deep boom falling away, the rush of air dropping behind it as the atom shoots
    /// off into the depth, and a bright D-major glass chord ringing out over it.
    /// </summary>
    static AudioClip BreachLaunch()
    {
        var air = new Svf();
        var rng = new System.Random(223);
        int[] chord = { 74, 78, 81, 86, 90 };   // D5 F#5 A5 D6 F#6
        return Design("breachLaunch", 1.1f, 0.9f, 0.45f, 0.6f, t =>
        {
            float boom = Mathf.Sin(Tau * Glide(t, 150f, 32f, 8f)) * Env(t, 0.002f, 3.5f);
            air.Run(Noise(rng), 400f + 6000f * Mathf.Exp(-t * 4f), 1.3f);
            float rush = air.Band * Env(t, 0.01f, 3f) * 1.3f;
            float c = 0f;
            for (int i = 0; i < chord.Length; i++) c += Glass(t - 0.04f - i * 0.03f, Note(chord[i]), 2.6f) * 0.32f;
            return boom * 0.9f + rush + c;
        });
    }

    /// <summary>
    /// A failed breach hitting its furthest point and bouncing back: a firm, round knock with a
    /// springy "boing" rising off it, and a dull glassy tick (the wall that didn't give). Short.
    /// </summary>
    static AudioClip BreachBounce()
    {
        return Design("breachBounce", 0.32f, 0.25f, 0.2f, 0.6f, t =>
        {
            float knock = Mathf.Sin(Tau * Glide(t, 210f, 70f, 30f)) * Env(t, 0.001f, 22f);
            float boing = Mathf.Sin(Tau * Glide(t, 160f, 430f, 16f)) * Env(t, 0.004f, 11f)
                          * (1f + 0.25f * Mathf.Sin(Tau * 28f * t)) * 0.55f;
            float tick = Glass(t, Note(76), 26f) * 0.3f;
            return knock + boing + tick;
        });
    }

    /// <summary>Dropping into a new sector: a soft, round landing thump, a breath of air and one clear ping.</summary>
    static AudioClip Arrive()
    {
        var air = new Svf();
        var rng = new System.Random(229);
        return Design("arrive", 0.55f, 0.6f, 0.4f, 0.45f, t =>
        {
            float thump = Mathf.Sin(Tau * Glide(t, 120f, 52f, 16f)) * Env(t, 0.003f, 8f) * 0.8f;
            air.Run(Noise(rng), 2500f * Mathf.Exp(-t * 5f) + 300f, 1f);
            float breath = air.Band * Env(t, 0.005f, 9f) * 0.6f;
            float ping = Glass(t - 0.02f, Note(86), 6f) * 0.25f;
            return thump + breath + ping;
        });
    }
}
