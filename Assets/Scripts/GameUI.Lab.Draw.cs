using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>GameUI (partial): drawing the Lab map (rings, beams, motes, effects).</summary>
public partial class GameUI
{
    // ---------------------------------------------------------------- drawing

    void DrawLabCanvas(MeshGenerationContext mgc)
    {
        Rect r = labCanvas.contentRect;
        if (r.width <= 0f || r.height <= 0f) return;
        labC = new Vector2(r.width * 0.5f, r.height * LabCenterY);
        var p = mgc.painter2D;
        p.lineCap = LineCap.Round;
        p.lineJoin = LineJoin.Round;
        float ut = GameTime.UnscaledTime;
        float fade = Mathf.Clamp01(labReveal / 0.4f);

        // Drifting motes: they fill the screen wherever the map is, moving slower than it (depth).
        for (int i = 0; i < labMotes.Length; i++)
        {
            LabMote m = labMotes[i];
            float tw = 0.5f + 0.5f * Mathf.Sin(ut * 1.3f + m.phase);
            Vector2 sp = new Vector2(Mathf.Repeat(m.pos.x * r.width + labPan.x * 0.35f, r.width),
                                     Mathf.Repeat(m.pos.y * r.height + labPan.y * 0.35f, r.height));
            FillCircle(p, sp - labPan, m.size, new Color(0.7f, 0.9f, 1f, (0.08f + 0.22f * tw) * fade));
        }

        // Orbit rings (depth tiers).
        for (int t = 1; t < LabRings.Length; t++)
        {
            float k = Mathf.Clamp01((labReveal - LabTierStart(t)) / 0.3f);
            if (k <= 0f) continue;
            StrokeCircle(p, labC, LabRings[t] * Mathf.Lerp(0.85f, 1f, k), 1f, new Color(1f, 1f, 1f, 0.05f * k));
        }

        // Beams.
        foreach (var l in labLinks)
        {
            float grow = Mathf.Clamp01((labReveal - LabTierStart(l.to.tier)) / 0.22f);
            if (grow <= 0f) continue;
            float end = Mathf.Lerp(l.t0, l.t1, grow);
            Color bc = LabBranchColor[l.to.branch];
            bool researched = l.to.shownLevel > 0 && (l.from == null || l.from.shownLevel > 0);
            if (researched)
            {
                bool maxed = l.to.shownLevel >= Lab.MaxLevel(l.to.perk);
                StrokeLink(p, l, l.t0, end, maxed ? 10f : 8f, WithAlpha(bc, maxed ? 0.2f : 0.12f));
                StrokeLink(p, l, l.t0, end, 2.6f, WithAlpha(Color.Lerp(bc, Color.white, maxed ? 0.35f : 0.1f), 0.9f));
                if (grow >= 1f)
                    for (int k = 0; k < 3; k++)   // particles flowing outward
                    {
                        float f = Mathf.Repeat(ut * 0.45f + l.phase + k / 3f, 1f);
                        Vector2 q = LabLinkPoint(l, Mathf.Lerp(l.t0, l.t1, f));
                        float a = Mathf.Sin(f * Mathf.PI);
                        FillCircle(p, q, 5f, WithAlpha(bc, 0.18f * a));
                        FillCircle(p, q, 2.2f, WithAlpha(Color.Lerp(bc, Color.white, 0.6f), 0.95f * a));
                    }
            }
            else if (l.to.shownOpen)
                StrokeLink(p, l, l.t0, end, 2f, WithAlpha(bc, 0.38f));
            else
                DashLink(p, l, l.t0, end, 1.5f, new Color(1f, 1f, 1f, 0.13f));
        }

        // The core: tilted orbits (one per branch color) with electrons, and the progress ring.
        float coreK = LabEaseBack(labReveal / 0.25f);
        if (coreK > 0.01f)
        {
            for (int i = 0; i < 3; i++)
            {
                float tilt = (i * 60f + 15f) * Mathf.Deg2Rad;
                float rx = 46f * coreK, ry = 16f * coreK;
                Color oc = LabBranchColor[(i + 2) % 3];
                p.strokeColor = WithAlpha(oc, 0.35f);
                p.lineWidth = 1.3f;
                p.BeginPath();
                for (int sgm = 0; sgm <= 40; sgm++)
                {
                    float a = sgm / 40f * Mathf.PI * 2f;
                    Vector2 q = labC + LabEllipse(a, rx, ry, tilt);
                    if (sgm == 0) p.MoveTo(q); else p.LineTo(q);
                }
                p.Stroke();
                float ea = ut * (1.7f + 0.35f * i) + i * 2.1f;
                Vector2 e = labC + LabEllipse(ea, rx, ry, tilt);
                FillCircle(p, e, 6f, WithAlpha(oc, 0.25f));
                FillCircle(p, e, 3f, Color.Lerp(oc, Color.white, 0.4f));
            }
            StrokeCircle(p, labC, (LabCoreRadius - 4f) * coreK, 1.5f, WithAlpha(Lab.DataColor, 0.18f));
        }
    }

    void DrawLabFx(MeshGenerationContext mgc)
    {
        Rect r = labFx.contentRect;
        if (r.width <= 0f || r.height <= 0f) return;
        Vector2 c = new Vector2(r.width * 0.5f, r.height * LabCenterY);
        var p = mgc.painter2D;

        foreach (var pulse in labPulses)
        {
            if (pulse.path.Count == 0) continue;
            Color bc = LabBranchColor[pulse.target.branch];
            for (int k = 5; k >= 0; k--)   // a short fading trail behind the head
            {
                float t = pulse.t - k * 0.06f;
                if (t < 0f) continue;
                int i = Mathf.Min(pulse.path.Count - 1, Mathf.FloorToInt(t));
                float f = Mathf.Clamp01(t - i);
                LabLink l = pulse.path[i];
                Vector2 q = c + LabLinkOffset(l, Mathf.Lerp(l.t0, l.t1, f));
                float a = 1f - k / 6f;
                if (k == 0) FillCircle(p, q, 11f, WithAlpha(bc, 0.3f));
                FillCircle(p, q, 4.5f * a + 1f, WithAlpha(Color.Lerp(bc, Color.white, 0.7f), a));
            }
        }

        foreach (var s in labSparks)
        {
            float a = Mathf.Clamp01(s.life / s.maxLife);
            FillCircle(p, c + s.pos, s.size * (0.4f + 0.6f * a), WithAlpha(s.color, a));
        }
    }

    static Vector2 LabEllipse(float a, float rx, float ry, float tilt)
    {
        Vector2 e = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        float cs = Mathf.Cos(tilt), sn = Mathf.Sin(tilt);
        return new Vector2(e.x * cs - e.y * sn, e.x * sn + e.y * cs);
    }

    static void FillCircle(Painter2D p, Vector2 c, float radius, Color col)
    {
        if (col.a <= 0.003f || radius <= 0f) return;
        p.fillColor = col;
        p.BeginPath();
        p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
        p.ClosePath();
        p.Fill();
    }

    static void StrokeCircle(Painter2D p, Vector2 c, float radius, float width, Color col)
    {
        if (col.a <= 0.003f || radius <= 0f) return;
        p.strokeColor = col;
        p.lineWidth = width;
        p.BeginPath();
        p.Arc(c, radius, Angle.Degrees(0f), Angle.Degrees(360f));
        p.ClosePath();
        p.Stroke();
    }

    void StrokeLink(Painter2D p, LabLink l, float a, float b, float width, Color col)
    {
        if (b <= a) return;
        const int seg = 20;
        p.strokeColor = col;
        p.lineWidth = width;
        p.BeginPath();
        for (int i = 0; i <= seg; i++)
        {
            Vector2 q = LabLinkPoint(l, Mathf.Lerp(a, b, i / (float)seg));
            if (i == 0) p.MoveTo(q); else p.LineTo(q);
        }
        p.Stroke();
    }

    void DashLink(Painter2D p, LabLink l, float a, float b, float width, Color col)
    {
        const float dash = 0.05f, gap = 0.045f;
        for (float t = a; t < b; t += dash + gap)
            StrokeLink(p, l, t, Mathf.Min(b, t + dash), width, col);
    }
}
