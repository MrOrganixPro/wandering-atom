using UnityEngine;

/// <summary>Sfx (partial): the temporary upgrades' and the Mutated rares' own sounds.</summary>
public static partial class Sfx
{
    /// <summary>Adds these sounds (called from Init with the other designs).</summary>
    static void DesignUpgradeSounds()
    {
        clips["mutate"] = Mutate();
        clips["electronShower"] = ElectronShower();
    }

    /// <summary>
    /// Mutation (the Mutated Quantum / Electron rares: their cards, and catching a mutated one):
    /// a quick Geiger-counter crackle, speeding up, into a bright two-note glass chime (A5, E6)
    /// over a low hum that wavers a little.
    /// </summary>
    static AudioClip Mutate()
    {
        var click = new Svf();
        var rng = new System.Random(331);
        float clickT = 1f;
        return Design("mutate", 0.75f, 0.6f, 0.35f, 0.55f, t =>
        {
            float rate = t < 0.2f ? 0.003f + 0.02f * (t / 0.2f) : 0f;   // clicks, faster and faster
            if (rng.NextDouble() < rate) clickT = 0f;
            clickT += 1f / Rate;
            click.Run(Noise(rng), 4200f, 1.5f);
            float geiger = click.Band * Mathf.Exp(-clickT * 900f) * 2.4f;
            float chime = Glass(t - 0.2f, Note(81), 7f) * 0.6f + Glass(t - 0.3f, Note(88), 6f) * 0.65f;
            float hum = Mathf.Sin(Tau * Note(57) * t * (1f + 0.01f * Mathf.Sin(Tau * 7f * t))) * Env(t - 0.2f, 0.02f, 5f) * 0.15f;
            return geiger + chime + hum;
        });
    }

    /// <summary>Electron Shower's card: the electron pickup's chirp twice, the second a step higher.</summary>
    static AudioClip ElectronShower() => Design("electronShower", 0.36f, 0.4f, 0.25f, 0.42f, t =>
    {
        float Chirp(float u, int from, int to)
        {
            if (u < 0f) return 0f;
            float p = Tau * Glide(u, Note(from), Note(to), 22f);
            return (Mathf.Sin(p) + 0.18f * Mathf.Sin(2f * p) * Mathf.Exp(-u * 14f)) * Env(u, 0.004f, 9f);
        }
        return Chirp(t, 74, 86) + Chirp(t - 0.13f, 76, 88);
    });
}
