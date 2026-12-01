using System.Collections.Generic;
using UnityEngine;

/// <summary>Sfx (partial): the designed (synthesized) sounds, one function each.</summary>
public static partial class Sfx
{
    // ============================================================ designs
    //
    // Tuned to D minor (the music's key): D E F G A Bb C. Each is rendered dry, then given the
    // same short stereo room so they sit in the music's space (see Design, Room).

    /// <summary>
    /// Something gained (an electron, stability, a menu opening): the old rising chirp, made
    /// rounder. One tone sweeping up an octave, D5 to D6, fast at first and settling on the D
    /// (instead of a straight-line sweep that never lands), with a soft overtone and the room.
    /// </summary>
    static AudioClip Orb() => Design("orb", 0.22f, 0.4f, 0.25f, 0.38f, t =>
    {
        float p = Tau * Glide(t, Note(74), Note(86), 22f);
        float tone = Mathf.Sin(p) + 0.18f * Mathf.Sin(2f * p) * Mathf.Exp(-t * 14f);
        return tone * Env(t, 0.004f, 9f);
    });

    /// <summary>
    /// Stability restored (a heart, Regeneration, the Health Recycler): a warm breath in. A soft
    /// F major chord (F4 A4 C5, each a slightly detuned pair) swelling up, air rising through
    /// it, and a small glass ping (F6) blooming on top as it settles. The opposite of the hit.
    /// </summary>
    static AudioClip Heal()
    {
        var air = new Svf();
        var rng = new System.Random(131);
        int[] chord = { 65, 69, 72 };
        return Design("heal", 0.6f, 0.75f, 0.4f, 0.42f, t =>
        {
            float swell = Mathf.Clamp01(t / 0.12f);
            swell = swell * swell * (3f - 2f * swell) * Mathf.Exp(-Mathf.Max(0f, t - 0.12f) * 4.5f);
            float pad = 0f;
            for (int i = 0; i < chord.Length; i++)
            {
                float f = Note(chord[i]);
                pad += Mathf.Sin(Tau * f * t) + 0.7f * Mathf.Sin(Tau * f * 1.004f * t + i);
            }
            air.Run(Noise(rng), 900f + 3500f * Mathf.Min(1f, t * 3f), 1.6f);
            float breath = air.Band * swell * 0.6f;
            return pad * swell * 0.18f + breath + Glass(t - 0.1f, Note(89), 5f) * 0.45f;
        });
    }

    /// <summary>
    /// An upgrade card chosen: a confident strum of three plucked notes (A4 D5 F5, 15 ms apart)
    /// with a short lift of air under it.
    /// </summary>
    static AudioClip Pick()
    {
        var air = new Svf();
        var rng = new System.Random(137);
        return Design("pick", 0.4f, 0.5f, 0.3f, 0.42f, t =>
        {
            float strum = Pluck(t, Note(69), 7f) * 0.8f + Pluck(t - 0.015f, Note(74), 6.5f) * 0.8f
                        + Pluck(t - 0.03f, Note(77), 6f);
            air.Run(Noise(rng), 700f + 2500f * Mathf.Min(1f, t * 7f), 1.8f);
            return strum * 0.5f + air.Band * Env(t, 0.03f, 12f) * 0.7f;
        });
    }

    /// <summary>
    /// A neutrino arriving on a locked petal: a short swell of air drawing in, landing in a
    /// glass tap (D6 and A6 together) with a soft low D4 under it, like something settling in.
    /// </summary>
    static AudioClip NeutrinoLand()
    {
        var air = new Svf();
        var rng = new System.Random(139);
        const float Land = 0.09f;
        return Design("neutrinoLand", 0.55f, 0.7f, 0.4f, 0.42f, t =>
        {
            float rise = t < Land ? Mathf.Pow(t / Land, 2f) : Mathf.Exp(-(t - Land) * 40f);
            air.Run(Noise(rng), 1500f + 4000f * Mathf.Min(1f, t / Land), 2f);
            float tap = Glass(t - Land, Note(86), 6f) + Glass(t - Land, Note(93), 7f) * 0.6f;
            float low = Mathf.Sin(Tau * Note(62) * t) * Env(t - Land, 0.003f, 10f) * 0.4f;
            return air.Band * rise * 0.6f + tap * 0.6f + low;
        });
    }

    /// <summary>
    /// A menu opening (Index, Lab, character chooser): a soft two-part click, press then a
    /// lighter release 25 ms later, each a tiny filtered tick with a wooden "tock" in it.
    /// 'confirm' (buying research) adds a small A5 ping after it: the same click, but it took.
    /// </summary>
    static AudioClip UiClick(string name, bool confirm)
    {
        var tick = new Svf();
        var rng = new System.Random(149);
        return Design(name, confirm ? 0.3f : 0.09f, confirm ? 0.45f : 0.15f, confirm ? 0.25f : 0.12f, confirm ? 0.36f : 0.32f, t =>
        {
            tick.Run(Noise(rng), 3200f, 1.4f);
            float click = tick.Band * (Env(t, 0.0004f, 220f) + Env(t - 0.025f, 0.0004f, 300f) * 0.5f) * 1.6f;
            float tock = Mathf.Sin(Tau * 1150f * t) * Env(t, 0.0008f, 90f) * 0.5f
                       + Mathf.Sin(Tau * 1500f * t) * Env(t - 0.025f, 0.0008f, 120f) * 0.25f;
            float ping = confirm ? Ping(t - 0.035f, Note(81), 12f) * 0.45f : 0f;
            return click + tock + ping;
        });
    }

    /// <summary>
    /// Losing stability: the first version (a tone dropping from 220 Hz, half noise, 0.35 s),
    /// kept as it was but rounded: the noise filtered so it thuds instead of hissing, and a
    /// touch of the room.
    /// </summary>
    static AudioClip Hit()
    {
        var body = new Svf();
        var rng = new System.Random(127);
        return Design("hit", 0.35f, 0.3f, 0.2f, 0.75f, t =>
        {
            float tone = Mathf.Sin(Tau * 220f * (1f - Mathf.Exp(-t * 6f)) / 6f);   // 220 Hz falling, as before
            body.Run(Noise(rng), 2500f - 1500f * Mathf.Min(1f, t * 4f), 0.7f);
            return (tone * 0.5f + body.Low * 0.9f) * Env(t, 0.0025f, 9f);
        });
    }

    /// <summary>
    /// A positron and an electron spiralling into each other (exactly EnemyMover.PositroniumTime
    /// long, ending as they annihilate): a tone winding up an octave, warbling faster and faster
    /// like something spinning, cut off at the end for the flash.
    /// </summary>
    static AudioClip Positronium()
    {
        float dur = EnemyMover.PositroniumTime, p = 0f, spin = 0f;
        return Design("positronium", dur, 0.08f, 0.15f, 0.35f, t =>
        {
            float k = Mathf.Clamp01(t / dur);
            p += Note(74) * Mathf.Pow(2f, k * k) / Rate;          // D5 up to D6, speeding up
            spin += (6f + 40f * k * k) / Rate;                     // the spiral tightening
            float warble = 0.55f + 0.45f * Mathf.Sin(Tau * spin);
            float tone = Mathf.Sin(Tau * p + 0.6f * Mathf.Sin(Tau * p * 2f)) * warble;
            return tone * (0.3f + 0.7f * k) * Mathf.Clamp01(t * 60f);
        });
    }

    /// <summary>
    /// Annihilation: a white flash of a sound (a sharp burst of bright noise) with two high
    /// glass tings for the gamma photons flying apart. Short, so it's over with the flash.
    /// </summary>
    static AudioClip Annihilate()
    {
        var flash = new Svf();
        var rng = new System.Random(151);
        return Design("annihilate", 0.3f, 0.2f, 0.2f, 0.5f, t =>
        {
            flash.Run(Noise(rng), 6000f - 4000f * Mathf.Min(1f, t * 15f), 0.9f);
            float burst = flash.Low * Env(t, 0.0005f, 30f) * 1.4f;
            float photons = Glass(t, Note(98), 14f) + Glass(t - 0.02f, Note(105), 16f) * 0.7f;
            float thump = Mathf.Sin(Tau * Glide(t, 300f, 90f, 30f)) * Env(t, 0.001f, 25f) * 0.5f;
            return burst + photons * 0.5f + thump;
        });
    }

    /// <summary>
    /// A quantum: two struck glass bells a fifth apart (D6, A6), brighter than the orb, with
    /// a glint of high noise on the second.
    /// </summary>
    static AudioClip Coin()
    {
        var air = new Svf();
        var rng = new System.Random(31);
        return Design("coin", 0.45f, 0.6f, 0.3f, 0.4f, t =>
        {
            float v = Glass(t, Note(86), 9f) * 0.7f + Glass(t - 0.07f, Note(93), 6.5f);
            air.Run(Noise(rng), 9000f, 0.8f);
            return v + air.Band * Env(t - 0.07f, 0.002f, 40f) * 0.35f;
        });
    }

    /// <summary>
    /// A photon (the level goal): a quick rising chime arpeggio, F6 A6 D7, over a soft D5 body
    /// and a breath of shimmer. The biggest of the pickups.
    /// </summary>
    static AudioClip Star()
    {
        var shimmer = new Svf();
        var rng = new System.Random(37);
        return Design("star", 0.6f, 0.8f, 0.4f, 0.45f, t =>
        {
            float v = Glass(t, Note(89), 7f) * 0.6f + Glass(t - 0.035f, Note(93), 6f) * 0.7f
                    + Glass(t - 0.07f, Note(98), 5f) * 0.8f;
            float body = Mathf.Sin(Tau * Note(74) * t) * Env(t, 0.004f, 7f) * 0.35f;
            shimmer.Run(Noise(rng), 7000f + 2000f * Mathf.Sin(t * 30f), 1.5f);
            float sh = shimmer.Band * Env(t, 0.03f, 6f) * 0.3f;
            return v + body + sh;
        });
    }

    /// <summary>
    /// An orb recycled: a soft falling swish (noise swept down from 3 kHz) with a faint
    /// glide from D6 down to A5, like something dissolving.
    /// </summary>
    static AudioClip Recycle()
    {
        var swish = new Svf();
        var rng = new System.Random(41);
        return Design("recycle", 0.24f, 0.4f, 0.25f, 0.32f, t =>
        {
            float hz = 600f + 2400f * Mathf.Exp(-t * 14f);
            swish.Run(Noise(rng), hz, 3f);
            float glide = Mathf.Sin(Tau * Glide(t, Note(86), Note(81), 18f)) * 0.35f;
            return (swish.Band * 1.4f + glide) * Env(t, 0.008f, 13f);
        });
    }

    /// <summary>
    /// Not possible (full, not ready, can't afford): two muted low notes falling a third,
    /// A3 then F3, rounded and slightly thick, instead of a harsh buzz.
    /// </summary>
    static AudioClip Full()
    {
        var click = new Svf();
        var rng = new System.Random(43);
        return Design("full", 0.3f, 0.3f, 0.15f, 0.4f, t =>
        {
            float v = Muted(t, Note(57), 24f) + Muted(t - 0.1f, Note(53), 18f) * 0.9f;
            click.Run(Noise(rng), 1800f, 0.7f);
            return v + click.Low * Env(t, 0.001f, 300f) * 0.5f;
        });
    }

    /// <summary>
    /// Something destroyed (an enemy, an electron lost, a pickup bursting): a round little pop,
    /// a tone that drops an octave fast (D5 to D4) inside a puff of filtered noise.
    /// </summary>
    static AudioClip Pop()
    {
        var puff = new Svf();
        var rng = new System.Random(47);
        return Design("pop", 0.16f, 0.35f, 0.25f, 0.45f, t =>
        {
            float tone = Mathf.Sin(Tau * Glide(t, Note(74), Note(62), 35f)) * Env(t, 0.002f, 22f);
            puff.Run(Noise(rng), 1400f - 900f * Mathf.Min(1f, t * 12f), 1.2f);
            return tone * 0.8f + puff.Band * Env(t, 0.001f, 45f) * 0.9f;
        });
    }

    /// <summary>
    /// A bond breaking: a crisp crack (bright noise, a couple of milliseconds) with a tiny
    /// resonant ring after it and a dull tick underneath.
    /// </summary>
    static AudioClip Snap()
    {
        var crack = new Svf();
        var ring = new Svf();
        var rng = new System.Random(53);
        return Design("snap", 0.1f, 0.3f, 0.2f, 0.4f, t =>
        {
            float n = Noise(rng);
            crack.Run(n, 4500f, 0.7f);
            ring.Run(n * Env(t, 0.0005f, 400f), 3150f, 14f);   // excited by the crack, then rings on its own
            float tick = Mathf.Sin(Tau * Glide(t, 420f, 160f, 80f)) * Env(t, 0.001f, 70f);
            return crack.High * Env(t, 0.0005f, 140f) + ring.Band * 2.5f * Env(t, 0f, 35f) + tick * 0.5f;
        });
    }

    /// <summary>
    /// Electricity: a gritty tone falling fast (FM for the buzz) wrapped in crackling arcs
    /// (noise that flickers on and off every few milliseconds).
    /// </summary>
    static AudioClip Zap()
    {
        var arc = new Svf();
        var rng = new System.Random(59);
        float gate = 1f;
        int gateLeft = 0;
        return Design("zap", 0.32f, 0.4f, 0.25f, 0.5f, t =>
        {
            float p = Tau * Glide(t, 2200f, 170f, 9f);
            float buzz = Mathf.Sin(p + 2.2f * Mathf.Sin(p * 3.7f)) * Env(t, 0.001f, 9f);
            if (--gateLeft <= 0)
            {
                gateLeft = Rate / 1000 * (2 + (int)(rng.NextDouble() * 4));   // 2..5 ms chunks
                gate = rng.NextDouble() < 0.6 ? 1f : 0.15f;
            }
            arc.Run(Noise(rng), 3200f - 1800f * Mathf.Min(1f, t * 4f), 1.8f);
            return buzz * 0.55f + arc.Band * gate * Env(t, 0.001f, 7f) * 1.3f;
        });
    }

    /// <summary>
    /// A burst of speed: air rushing upward (noise swept from 400 Hz to 3.5 kHz) over a soft
    /// rising D4 to A4 underneath.
    /// </summary>
    static AudioClip Boost()
    {
        var air = new Svf();
        var rng = new System.Random(61);
        return Design("boost", 0.45f, 0.45f, 0.3f, 0.42f, t =>
        {
            float sweep = 1f - Mathf.Exp(-t * 7f);
            air.Run(Noise(rng), 400f + 3100f * sweep, 2.2f);
            float rise = Mathf.Sin(Tau * Glide(t, Note(62), Note(69), 8f)) * 0.25f;
            return (air.Band * 1.6f + rise) * Env(t, 0.06f, 5.5f);
        });
    }

    /// <summary>
    /// A shockwave pushing outward: a deep thump (sine dropping 160 to 45 Hz) and a whump of
    /// low noise whose filter closes as the wave spreads.
    /// </summary>
    static AudioClip Repel()
    {
        var whump = new Svf();
        var rng = new System.Random(67);
        return Design("repel", 0.55f, 0.6f, 0.35f, 0.55f, t =>
        {
            float thump = Mathf.Sin(Tau * Glide(t, 160f, 45f, 12f)) * Env(t, 0.003f, 6.5f);
            whump.Run(Noise(rng), 200f + 1800f * Mathf.Exp(-t * 9f), 0.9f);
            return thump + whump.Low * Env(t, 0.004f, 5f) * 1.2f;
        });
    }

    /// <summary>
    /// Energy building up (a gamma ray aiming, an ability armed, overcharge...): a detuned,
    /// slightly gritty tone climbing two octaves (D3 to D5) on a curve, trembling faster and
    /// faster, over a hiss that rises with it. 1.3 s, loudest at the end.
    /// </summary>
    static AudioClip Charge()
    {
        var hiss = new Svf();
        var rng = new System.Random(71);
        float pa = 0f, pb = 0f, trem = 0f;
        return Design("charge", 1.3f, 0.45f, 0.3f, 0.42f, t =>
        {
            float k = Mathf.Clamp01(t / 1.3f);
            float f = Note(50) * Mathf.Pow(4f, k * k * (3f - 2f * k));   // eased, two octaves up
            pa += f / Rate;
            pb += f * 1.007f / Rate;
            trem += (5f + 25f * k) / Rate;
            float tone = Mathf.Sin(Tau * pa + 0.8f * Mathf.Sin(Tau * pa * 2f)) + Mathf.Sin(Tau * pb);
            float tr = 0.65f + 0.35f * Mathf.Sin(Tau * trem);
            hiss.Run(Noise(rng), 800f + 4000f * k, 1.5f);
            float swell = 0.15f + 0.85f * k * k;
            return (tone * 0.4f * tr + hiss.Band * 0.6f * k) * swell * Mathf.Clamp01(t * 30f);
        });
    }

    /// <summary>The atom's turret: a short, soft "pew", a tone diving 1.8 kHz to 500 Hz with a click in front.</summary>
    static AudioClip Shoot()
    {
        var click = new Svf();
        var rng = new System.Random(73);
        return Design("shoot", 0.12f, 0.3f, 0.2f, 0.32f, t =>
        {
            float p = Tau * Glide(t, 1800f, 500f, 30f);
            float pew = Mathf.Sin(p + 0.9f * Mathf.Exp(-t * 40f) * Mathf.Sin(p * 2f)) * Env(t, 0.001f, 26f);
            click.Run(Noise(rng), 5000f, 0.8f);
            return pew + click.Band * Env(t, 0.0005f, 300f) * 0.6f;
        });
    }

    /// <summary>
    /// The unstable isotope's push: an engine coughing, low filtered noise chugging unevenly
    /// (about 30 times a second) over a thump that drops 95 to 50 Hz, a rattle of crackle in
    /// the cough, and smoke: a dark hiss that hangs on after it and thins out.
    /// </summary>
    static AudioClip Sputter()
    {
        var body = new Svf();
        var rattle = new Svf();
        var smoke = new Svf();
        var rng = new System.Random(79);
        float chug = 0f, chugRate = 30f;
        return Design("sputter", 0.55f, 0.55f, 0.32f, 0.55f, t =>
        {
            chug += chugRate / Rate;
            if (chug >= 1f) { chug -= 1f; chugRate = 22f + (float)rng.NextDouble() * 16f; }
            float pulse = Mathf.Pow(1f - chug, 3f);   // a burst at the start of every cycle
            float cough = Env(t, 0.004f, 7f);
            body.Run(Noise(rng), 750f - 350f * Mathf.Min(1f, t * 4f), 1.1f);
            float chugs = body.Low * 1.6f * (0.25f + 0.75f * pulse) * cough;
            float thump = Mathf.Sin(Tau * Glide(t, 95f, 45f, 10f)) * Env(t, 0.002f, 8f);
            rattle.Run(Noise(rng) * pulse, 2200f, 2.5f);
            float rat = rattle.Band * cough * 1.2f;
            smoke.Run(Noise(rng), 1400f - 800f * Mathf.Min(1f, t * 2f), 0.8f);
            float sm = smoke.Low * Mathf.Clamp01((t - 0.05f) / 0.15f) * Mathf.Exp(-t * 4.5f) * 0.7f;
            return chugs + thump * 0.8f + rat + sm;
        });
    }

    /// <summary>
    /// A heartbeat, lub-dub, timed to the Stability icons' animation (beats at 0 and 0.24 s):
    /// two soft, low thumps (a sine dropping 90 to 48 Hz with a muffled knock in it), the
    /// second one quicker and a little lighter.
    /// </summary>
    /// <summary>
    /// How long the upgrade animations take compared with how they're written (GameUI.UpgradeAnim
    /// runs them 1 / this faster). The sounds timed to one are built at the same pace.
    /// </summary>
    public const float UpgradeAnimPace = 0.75f;
    const float P = UpgradeAnimPace;

    static AudioClip Heartbeat()
    {
        var knock = new Svf();
        var rng = new System.Random(163);
        return Design("heartbeat", 0.55f * P, 0.3f, 0.2f, 0.55f, t =>
        {
            float v = 0f;
            for (int i = 0; i < 2; i++)
            {
                float at = i == 0 ? 0f : 0.24f * P, tt = t - at;
                if (tt < 0f) continue;
                float level = i == 0 ? 1f : 0.7f;
                float thump = Mathf.Sin(Tau * Glide(tt, 90f + 10f * i, 48f, 22f)) * Env(tt, 0.004f, i == 0 ? 14f : 17f);
                float body = Mathf.Sin(Tau * (140f + 20f * i) * tt) * Env(tt, 0.002f, 40f) * 0.3f;
                v += (thump + body) * level;
            }
            knock.Run(Noise(rng), 420f, 0.8f);
            float k = knock.Low * (Env(t, 0.001f, 60f) + 0.7f * Env(t - 0.24f * P, 0.001f, 70f)) * 1.4f;
            return v + k;
        });
    }

    /// <summary>
    /// A spin flung off and winding down (Torque, Angular Momentum, Lonely Ion): air whirring
    /// past in pulses, quick at first and slowing (like a spun top or a fan coasting to a stop),
    /// its pitch falling, with a faint hum under it.
    /// </summary>
    static AudioClip Whirr()
    {
        var air = new Svf();
        var rng = new System.Random(167);
        float phase = 0f;
        const float Dur = 0.85f * P;
        return Design("whirr", Dur, 0.3f, 0.25f, 0.4f, t =>
        {
            float k = Mathf.Clamp01(t / Dur), slow = Mathf.Pow(1f - k, 3f);
            phase += (4f + 30f * slow) / (Rate * P);                          // the pulses slow down with the spin
            float pulse = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Mathf.PI * phase));
            air.Run(Noise(rng), 500f + 1700f * slow, 2.2f);
            float hum = Mathf.Sin(Tau * Glide(t, 420f, 140f, 4f)) * 0.18f;
            return (air.Band * 1.5f * pulse + hum) * Env(t, 0.01f, 3.2f);
        });
    }

    /// <summary>
    /// Quick Recovery's timer: a tick each time the long hand passes a sixth of the face. The
    /// hand is flung round and slows (a quartic ease-out over 0.9 s, as in the animation), so the
    /// ticks come in a rush and space out; the last is a small bright "ding" as it stops.
    /// </summary>
    static AudioClip ClockTicks()
    {
        const float Sweep = 0.9f * P;
        const int Ticks = 6;
        var at = new float[Ticks];
        for (int i = 0; i < Ticks; i++)   // when the hand reaches (i + 1) sixths of a turn
            at[i] = Sweep * (1f - Mathf.Pow(1f - (i + 1f) / Ticks, 0.25f));
        at[Ticks - 1] = Sweep - 0.02f;    // the last one exactly as it lands
        var click = new Svf();
        var rng = new System.Random(173);
        return Design("clockTicks", Sweep + 0.1f, 0.5f, 0.25f, 0.4f, t =>
        {
            float v = 0f, hit = 0f;
            for (int i = 0; i < Ticks - 1; i++)
            {
                float tt = t - at[i];
                if (tt < 0f || tt > 0.06f) continue;
                hit += Env(tt, 0.0004f, 260f);
                // A small, dry "tick": a woody knock with a hint of metal.
                v += (Mathf.Sin(Tau * 2300f * tt) * 0.5f + Mathf.Sin(Tau * 3700f * tt) * 0.25f) * Env(tt, 0.0005f, 180f);
            }
            click.Run(Noise(rng), 3000f, 1.6f);
            v += click.Band * hit * 1.6f;
            float ding = Glass(t - at[Ticks - 1], Note(93), 9f) * 0.9f;   // A6: done
            return v * 0.8f + ding;
        });
    }

    /// <summary>
    /// A reach changing size. Growing: an airy rush rising through a widening filter with a tone
    /// lifting a fourth (A4 to D5), easing off as the ring settles back. Shrinking (Ground State):
    /// the mirror, a soft rush falling and a tone sinking (D5 to A4), drawn inward.
    /// </summary>
    static AudioClip Swell(bool grow)
    {
        var air = new Svf();
        var rng = new System.Random(grow ? 179 : 181);
        const float Dur = 0.7f * P;
        return Design(grow ? "swell" : "shrink", Dur, 0.45f, 0.3f, 0.38f, t =>
        {
            float k = Mathf.Clamp01(t / (0.32f * P)), q = k * k * (3f - 2f * k);   // the change takes about a third of the animation
            float hz = grow ? 500f + 2800f * q : 3300f - 2800f * q;
            air.Run(Noise(rng), hz, 2.4f);
            float f0 = grow ? Note(69) : Note(74), f1 = grow ? Note(74) : Note(69);
            float tone = Mathf.Sin(Tau * Glide(t, f0, f1, 9f)) * 0.3f;
            float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-Mathf.Max(0f, t - 0.2f * P) * 4.5f / P);
            return (air.Band * 1.4f + tone) * env;
        });
    }

    /// <summary>
    /// Something lighting up (Photoelectric, Excited, Noble Atom's gleam, Insight seeing through):
    /// a soft glassy shimmer that swells in and fades with the glow. Bells on D6, F6 and A6,
    /// each struck a moment apart and trembling slightly, over a breath of bright air.
    /// </summary>
    static AudioClip Shimmer()
    {
        var air = new Svf();
        var rng = new System.Random(191);
        int[] notes = { 86, 89, 93, 98 };
        return Design("shimmer", 0.9f * P, 0.7f, 0.4f, 0.35f, t =>
        {
            float swell = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / (0.9f * P)));   // in and out, like the glow
            float bells = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float tt = t - i * 0.07f * P;
                if (tt < 0f) continue;
                float wob = 1f + 0.003f * Mathf.Sin(tt * (9f + 2f * i));
                bells += Mathf.Sin(Tau * Note(notes[i]) * wob * tt) * Mathf.Clamp01(tt * 60f) * Mathf.Exp(-tt * 2.5f) * (1f - 0.15f * i);
            }
            air.Run(Noise(rng), 6500f + 2500f * Mathf.Sin(t * 7f), 1.8f);
            return bells * 0.35f * (0.4f + 0.6f * swell) + air.Band * 0.35f * swell;
        });
    }

    /// <summary>
    /// An electron coming apart (split = true: two tones starting together on D5 and pulling apart,
    /// one up to F5 and one down to A4, like it divides) or coming back together (two tones closing
    /// in on D5 from either side, landing with a soft pop and a small D6 ping).
    /// </summary>
    /// <summary>
    /// New Orbital's and Electron Binding's pair: two crisp, satisfying clicks like a latch. Each
    /// is a sharp snap (a contact, and a second one a few ms after, as real switches do), a short
    /// tonal body and a soft thump. The first is high and light (A6); the second, as it locks in,
    /// lower and fuller (D6).
    /// </summary>
    static AudioClip LatchClick(bool first)
    {
        var snap = new Svf();
        var rng = new System.Random(first ? 211 : 223);
        float f = first ? Note(93) : Note(86);
        float thump = first ? 0.35f : 0.7f;
        return Design(first ? "clickOpen" : "clickLock", 0.09f, 0.18f, 0.12f, 0.42f, t =>
        {
            snap.Run(Noise(rng), first ? 4200f : 3400f, 1.6f);
            float contact = Env(t, 0.0003f, 420f) + 0.55f * Env(t - 0.006f, 0.0003f, 480f);   // "cl-ick"
            float body = Mathf.Sin(Tau * f * t) * Env(t, 0.0008f, 70f) * 0.55f
                       + Mathf.Sin(Tau * f * 2.76f * t) * Env(t, 0.0008f, 140f) * 0.2f;
            float low = Mathf.Sin(Tau * Glide(t, f * 0.25f, f * 0.16f, 60f)) * Env(t, 0.001f, 55f) * thump;
            return snap.Band * 2.2f * contact + body + low;
        });
    }

    static AudioClip ElectronPart(bool split)
    {
        var puff = new Svf();
        var rng = new System.Random(split ? 193 : 197);
        float dur = split ? 0.22f : 0.3f;
        return Design(split ? "electronSplit" : "electronMerge", dur, 0.4f, 0.3f, 0.38f, t =>
        {
            float up = split ? Glide(t, Note(74), Note(77), 22f) : Glide(t, Note(77), Note(74), 26f);
            float down = split ? Glide(t, Note(74), Note(69), 22f) : Glide(t, Note(69), Note(74), 26f);
            float pair = (Mathf.Sin(Tau * up) + Mathf.Sin(Tau * down)) * Env(t, 0.006f, split ? 12f : 10f) * 0.45f;
            puff.Run(Noise(rng), split ? 1800f : 1200f, 1.2f);
            float air = puff.Band * Env(t, 0.002f, 35f) * 0.5f;
            float pop = split ? 0f : Mathf.Sin(Tau * Glide(t - 0.08f, Note(74), Note(62), 30f)) * Env(t - 0.08f, 0.002f, 28f) * 0.6f
                                   + Glass(t - 0.09f, Note(86), 10f) * 0.4f;
            return pair + air + pop;
        });
    }

    /// <summary>
    /// The Recyclers' electrons bursting out: one small rising blip for each (D5 F5 A5 C6 D6...),
    /// at the moments the animation sends them out. Built for the count asked (cached), since
    /// that comes from the game's settings. Returns the sound's name.
    /// </summary>
    public static string RecycleOutKey(int count, float animLength)
    {
        count = Mathf.Clamp(count, 1, 10);
        string key = "recycleOut" + count;
        if (clips.ContainsKey(key)) return key;
        int[] scale = { 74, 77, 81, 84, 86, 89, 93, 96, 98, 101 };
        var at = new float[count];
        for (int i = 0; i < count; i++)   // matches GameUI.UpgradeAnim's Recycle: staggered over 0.04..0.16 of it
            at[i] = (0.04f + 0.12f * i / Mathf.Max(1, count - 1)) * animLength;
        var puff = new Svf();
        var rng = new System.Random(199);
        clips[key] = Design(key, at[count - 1] + 0.25f, 0.4f, 0.3f, 0.36f, t =>
        {
            float v = 0f;
            for (int i = 0; i < count; i++) v += Ping(t - at[i], Note(scale[i]), 22f) * 0.6f;
            puff.Run(Noise(rng), 2000f, 1.2f);
            return v + puff.Band * Env(t - at[0], 0.01f, 9f) * 0.35f;
        });
        return key;
    }

    /// <summary>
    /// The Recyclers' electrons merging back: a swirl of air rushing in, landing on a bright
    /// glass glint (quanta: D6 with A6, like a coin) or a warm chord with a soft thump under it
    /// (stability: F5 A5 C6, like the heal).
    /// </summary>
    static AudioClip RecycleMerge(bool quanta)
    {
        var swirl = new Svf();
        var rng = new System.Random(quanta ? 211 : 223);
        const float Land = 0.12f;
        return Design(quanta ? "recycleQuanta" : "recycleStability", 0.7f, 0.7f, 0.35f, 0.42f, t =>
        {
            float rush = t < Land ? (t / Land) * (t / Land) : Mathf.Exp(-(t - Land) * 30f);
            swirl.Run(Noise(rng), 800f + 3200f * Mathf.Clamp01(t / Land), 2f);
            float v = swirl.Band * rush * 0.8f;
            if (quanta)
                v += Glass(t - Land, Note(86), 6.5f) * 0.8f + Glass(t - Land - 0.04f, Note(93), 6f);
            else
            {
                v += (Glass(t - Land, Note(77), 4f) + Glass(t - Land, Note(81), 4.5f) * 0.8f + Glass(t - Land, Note(84), 5f) * 0.7f) * 0.6f;
                v += Mathf.Sin(Tau * Glide(t - Land, 95f, 55f, 20f)) * Env(t - Land, 0.003f, 14f) * 0.5f;   // the soft thump
            }
            return v;
        });
    }

    /// <summary>
    /// Something moving fast past you (Speed, Longer Throw, Stronger Pull): a short whoosh of air,
    /// its pitch rising as it comes and dropping as it goes (a little Doppler), with a faint tone.
    /// </summary>
    static AudioClip Whoosh()
    {
        var air = new Svf();
        var rng = new System.Random(227);
        const float Dur = 0.28f, Mid = 0.1f;
        return Design("whoosh", Dur, 0.3f, 0.25f, 0.38f, t =>
        {
            float hz = t < Mid ? Mathf.Lerp(700f, 2600f, Smooth01(t / Mid)) : Mathf.Lerp(2600f, 800f, Smooth01((t - Mid) / (Dur - Mid)));
            air.Run(Noise(rng), hz, 2.5f);
            float env = Mathf.Clamp01(t / 0.05f) * Mathf.Exp(-Mathf.Max(0f, t - Mid) * 11f);
            float tone = Mathf.Sin(Tau * Glide(t, Note(69), Note(62), 12f)) * 0.12f;
            return (air.Band * 1.6f + tone) * env;
        });
    }

    /// <summary>
    /// Lonely Ion: three particles racing round their orbits, flung fast and slowing (the same
    /// ease as the animation, 1.1 s). Three small glass tones (D6, F6, A6), one per particle,
    /// each brightening as its particle swings past the front, faster at first and then lazily,
    /// over a faint swish that thins out as they slow.
    /// </summary>
    static AudioClip IonWhirl()
    {
        var air = new Svf();
        var rng = new System.Random(229);
        const float Dur = 1.1f * P;
        int[] notes = { 86, 89, 93 };
        return Design("ionWhirl", Dur, 0.6f, 0.35f, 0.38f, t =>
        {
            float k = Mathf.Clamp01(t / Dur);
            float travel = Mathf.PI * 2.5f * (1f - Mathf.Pow(1f - k, 4f));   // as GameUI.UpgradeAnim's Orbits
            float speed = Mathf.Pow(1f - k, 3f);
            float fade = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((Dur - t) / 0.25f);
            float v = 0f;
            for (int i = 0; i < 3; i++)
            {
                float pass = 0.5f + 0.5f * Mathf.Cos(travel + i * Mathf.PI * 2f / 3f);   // nearest the front at 1
                pass *= pass;
                v += Mathf.Sin(Tau * Note(notes[i]) * t + 0.4f * Mathf.Sin(Tau * Note(notes[i]) * 2f * t)) * (0.15f + 0.85f * pass) * (1f - 0.15f * i);
            }
            air.Run(Noise(rng), 1500f + 2500f * speed, 1.8f);
            return (v * 0.3f + air.Band * 0.9f * speed) * fade;
        });
    }

    /// <summary>
    /// A panel switching on like a neon tube: a mains hum on D3 (in the music's key) with its
    /// buzzy harmonics, flickering on and off a couple of times before it holds, a fizz of bright
    /// noise on each strike, and a gentle fade.
    /// </summary>
    static AudioClip NeonBuzz()
    {
        var fizz = new Svf();
        var rng = new System.Random(233);
        float[] strikes = { 0f, 0.04f };                // a quick blink, then it holds
        float[] lengths = { 0.02f, 1f };
        return Design("buzz", 0.2f, 0.12f, 0.12f, 0.22f, t =>
        {
            float on = 0f, strike = 0f;
            for (int i = 0; i < strikes.Length; i++)
            {
                float tt = t - strikes[i];
                if (tt < 0f || tt > lengths[i]) continue;
                on = Mathf.Max(on, Mathf.Clamp01(tt / 0.004f));
                strike = Mathf.Max(strike, Mathf.Exp(-tt * 90f));
            }
            float f = Note(50) * (1f + 0.01f * Mathf.Min(1f, t * 8f));   // D3, settling a hair sharp
            float hum = 0f;
            for (int k = 1; k <= 4; k++) hum += Mathf.Sin(Tau * f * k * t) / k * (k % 2 == 0 ? 0.5f : 1f);   // fewer, softer harmonics
            float tail = Mathf.Exp(-Mathf.Max(0f, t - 0.04f) * 16f);
            fizz.Run(Noise(rng), 4200f, 1.4f);
            return (hum * 0.3f * tail + fizz.Band * (strike * 0.6f + 0.08f * on * tail)) * on;
        });
    }

    static float Smooth01(float k)
    {
        k = Mathf.Clamp01(k);
        return k * k * (3f - 2f * k);
    }

    /// <summary>
    /// An ability armed (time stops to aim): a quick, short wind-up. A tone flicking up an
    /// octave (D4 to D5) through a rising hiss, done in a fifth of a second, so even a fast
    /// aim-and-fire doesn't leave it hanging over the shot.
    /// </summary>
    static AudioClip Aim()
    {
        var hiss = new Svf();
        var rng = new System.Random(157);
        return Design("aim", 0.2f, 0.15f, 0.15f, 0.36f, t =>
        {
            float p = Tau * Glide(t, Note(62), Note(74), 20f);
            float tone = Mathf.Sin(p + 0.7f * Mathf.Sin(2f * p)) * Env(t, 0.01f, 9f);
            hiss.Run(Noise(rng), 1000f + 4000f * Mathf.Min(1f, t * 6f), 1.6f);
            return tone * 0.6f + hiss.Band * Env(t, 0.02f, 14f) * 0.8f;
        });
    }

    /// <summary>
    /// A big blast: a sub punch (120 to 35 Hz), a roar of noise whose filter closes from
    /// 3 kHz down to 150 Hz, and debris crackling as it fades, in a slightly bigger room.
    /// </summary>
    static AudioClip Explode()
    {
        var roar = new Svf();
        var debris = new Svf();
        var rng = new System.Random(83);
        float spark = 0f;
        return Design("explode", 1.6f, 0.9f, 0.4f, 0.9f, t =>
        {
            float sub = Mathf.Sin(Tau * Glide(t, 120f, 35f, 5f)) * Env(t, 0.002f, 3.2f);
            roar.Run(Noise(rng), 150f + 2850f * Mathf.Exp(-t * 4f), 0.8f);
            if (rng.NextDouble() < 0.0012) spark = 1f;   // a crackle now and then
            spark *= 0.993f;
            debris.Run(Noise(rng) * spark, 2500f, 3f);
            return sub * 0.9f + roar.Low * Env(t, 0.003f, 3f) * 1.4f + debris.Band * Env(t - 0.1f, 0.05f, 2.5f) * 1.5f;
        });
    }

    /// <summary>
    /// The core coming apart (1.2 s, then the explosion): a rumble whose filter opens, a tone
    /// rising 55 to 220 Hz with a tremble that speeds up from 6 to 30 a second, and a thin
    /// whine climbing above it all. It stops dead, for the blast to take over.
    /// </summary>
    static AudioClip Meltdown()
    {
        var rumble = new Svf();
        var rng = new System.Random(89);
        float p = 0f, w = 0f, trem = 0f;
        return Design("meltdown", 1.2f, 0.25f, 0.25f, 0.55f, t =>
        {
            float k = Mathf.Clamp01(t / 1.2f);
            p += (55f * Mathf.Pow(4f, k * k)) / Rate;
            w += (300f + 900f * k * k) / Rate;
            trem += (6f + 24f * k) / Rate;
            rumble.Run(Noise(rng), 150f + 1050f * k, 0.9f);
            float tr = 0.5f + 0.5f * Mathf.Sin(Tau * trem);
            float tone = (Mathf.Sin(Tau * p) + 0.4f * Mathf.Sin(Tau * p * 2.01f)) * tr;
            float whine = Mathf.Sin(Tau * w) * 0.12f * k * k;
            return (rumble.Low * 1.5f + tone * 0.6f + whine) * (0.3f + 0.7f * k) * Mathf.Clamp01(t * 20f);
        });
    }

    /// <summary>
    /// A positron homing in (and its spawn hint, and a pair leaving): a short electronic beep
    /// on A6, rounded square, the same every time so it reads as a radar.
    /// </summary>
    static AudioClip Lock() => Design("lock", 0.06f, 0.15f, 0.12f, 0.3f, t => Muted(t, Note(93), 45f));

    /// <summary>
    /// The interface tick (typewriter, hovering, counting, aiming, a goal reaching the HUD,
    /// a Halogen grab): a tiny soft click with a faint D6 in it.
    /// </summary>
    static AudioClip Tick()
    {
        var click = new Svf();
        var rng = new System.Random(97);
        return Design("tick", 0.04f, 0.12f, 0.1f, 0.3f, t =>
        {
            click.Run(Noise(rng), 2600f, 2f);
            return click.Band * 2f * Env(t, 0.0005f, 250f) + Mathf.Sin(Tau * Note(86) * t) * Env(t, 0.001f, 80f) * 0.4f;
        });
    }

    /// <summary>Noble Atom shrugging off a hit: a bright gold clink, two small bells (D7 over A6).</summary>
    static AudioClip Block() => Design("block", 0.28f, 0.45f, 0.3f, 0.4f, t =>
        Glass(t, Note(98), 14f) + Glass(t, Note(93), 18f) * 0.6f);

    /// <summary>
    /// Conductive charging up a step: a quick electric blip gliding up (900 Hz to 1.8 kHz),
    /// buzzing (strong FM, a little rough) and spitting a few sparks: the zap's little cousin.
    /// </summary>
    static AudioClip Conduct()
    {
        var fizz = new Svf();
        var rng = new System.Random(101);
        float gate = 1f;
        int gateLeft = 0;
        return Design("conduct", 0.11f, 0.22f, 0.15f, 0.32f, t =>
        {
            float p = Tau * Glide(t, 900f, 1800f, 45f);
            float buzz = Mathf.Sin(p + 2.4f * Mathf.Sin(p * 3.7f));      // the zap's gritty FM
            buzz = Mathf.Clamp(buzz * 1.6f, -1f, 1f);                     // driven a little: rougher edge
            if (--gateLeft <= 0)
            {
                gateLeft = Rate / 1000 * (1 + (int)(rng.NextDouble() * 3));   // 1..3 ms sparks
                gate = rng.NextDouble() < 0.55 ? 1f : 0.1f;
            }
            fizz.Run(Noise(rng), 3800f, 1.6f);
            return buzz * Env(t, 0.001f, 30f) * 0.75f + fizz.Band * gate * Env(t, 0.0005f, 28f) * 1.3f;
        });
    }

    /// <summary>A warning beep (banners without a sound of their own): a rounded A5 that tilts up a little.</summary>
    static AudioClip Warn() => Design("warn", 0.11f, 0.2f, 0.15f, 0.3f, t =>
    {
        if (t < 0f) return 0f;
        float p = Tau * Glide(t, Note(81) * 0.97f, Note(81), 40f);
        return (Mathf.Sin(p) + 0.25f * Mathf.Sin(3f * p) + 0.08f * Mathf.Sin(5f * p)) * Env(t, 0.003f, 22f);
    });

    /// <summary>Back to it (a lesson closed): a short rush of air upward into a soft A5 ping.</summary>
    static AudioClip StartSound()
    {
        var air = new Svf();
        var rng = new System.Random(103);
        return Design("start", 0.3f, 0.45f, 0.3f, 0.35f, t =>
        {
            air.Run(Noise(rng), 600f + 2400f * Mathf.Min(1f, t * 8f), 2f);
            return air.Band * Env(t, 0.05f, 14f) * 1.2f + Ping(t - 0.08f, Note(81), 10f) * 0.8f;
        });
    }

    /// <summary>
    /// A milestone (a character picked, Lab research maxed, the Noble wave): a rising glass
    /// fanfare D6 F6 A6 D7, the last one ringing, over a warm D4 + A4 swell.
    /// </summary>
    static AudioClip Level() => Design("level", 1.0f, 0.9f, 0.4f, 0.5f, t =>
    {
        float v = Glass(t, Note(86), 7f) * 0.6f + Glass(t - 0.09f, Note(89), 6.5f) * 0.65f
                + Glass(t - 0.18f, Note(93), 6f) * 0.7f + Glass(t - 0.3f, Note(98), 3f);
        float swell = (Mathf.Sin(Tau * Note(62) * t) + 0.6f * Mathf.Sin(Tau * Note(69) * t))
                    * Mathf.Clamp01(t / 0.25f) * Mathf.Exp(-t * 3f) * 0.25f;
        return v + swell;
    });

    /// <summary>
    /// A character revealed: a soft low boom, a whoosh rising out of it, and a bright glass
    /// chord blooming upward (D5 F5 A5 D6 F6) with shimmer on top. The biggest designed sound.
    /// </summary>
    static AudioClip RevealSound()
    {
        var whoosh = new Svf();
        var shimmer = new Svf();
        var rng = new System.Random(107);
        int[] chord = { 74, 77, 81, 86, 89 };
        return Design("reveal", 1.5f, 1.0f, 0.45f, 0.6f, t =>
        {
            float boom = Mathf.Sin(Tau * Glide(t, 110f, 40f, 14f)) * Env(t, 0.002f, 6f);
            whoosh.Run(Noise(rng), 500f + 4500f * (1f - Mathf.Exp(-t * 6f)), 1.4f);
            float wh = whoosh.Band * Env(t, 0.04f, 5f) * 1.1f;
            float c = 0f;
            for (int i = 0; i < chord.Length; i++) c += Glass(t - i * 0.045f, Note(chord[i]), 2.6f) * (0.6f + 0.1f * i);
            shimmer.Run(Noise(rng), 8000f, 1.5f);
            float sh = shimmer.Band * Env(t - 0.15f, 0.2f, 2.5f) * 0.35f;
            return boom * 0.7f + wh + c * 0.45f + sh;
        });
    }
}
