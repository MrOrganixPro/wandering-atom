using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

/// <summary>GameUI (partial): the game-over Research Data payout.</summary>
public partial class GameUI
{
    // ------------------------------------------------------- game over payout

    void BuildPayout(VisualElement parent)
    {
        payoutBox = Box(parent);
        payoutBox.style.marginTop = 18;
        payoutBox.style.alignItems = Align.Center;

        payoutTotalRow = Row(payoutBox);
        payoutTotalRow.style.alignItems = Align.Center;
        Icon(payoutTotalRow, ProcSprites.DataChip, 30, Lab.DataColor);
        payoutTotal = Text(payoutTotalRow, "", 30, true, Lab.DataColor);
        payoutTotal.style.marginLeft = 8;
        var word = Text(payoutTotalRow, Loc.T("DATA", "VERİ"), 15, true, Lab.DataColor);
        word.style.marginLeft = 10;
        word.style.letterSpacing = 3;

        payoutNote = Text(payoutBox, "", 14, true, Pickup.Gold);
        payoutNote.style.letterSpacing = 2;
        payoutNote.style.marginTop = 4;
    }

    void UpdatePayout()
    {
        if (payoutBox == null) return;
        GameManager.Payout p = gm.LastPayout;
        if (payoutShownVersion != gm.PayoutVersion) { payoutShownVersion = gm.PayoutVersion; payoutTicked = 0; }
        float t = gm.StateTime;

        // The total counts up into the bank.
        const float From = 0.9f;
        float k = Mathf.Clamp01((t - From) / 0.9f);
        int shown = Mathf.RoundToInt(p.gain * (1f - (1f - k) * (1f - k)));
        payoutTotalRow.style.opacity = t >= From ? 1f : 0f;
        payoutTotal.text = "+" + shown;
        if (shown > payoutTicked && t >= From)
        {
            if (shown / 3 > payoutTicked / 3 || shown == p.gain) Sfx.Play("tick", 0.5f);
            payoutTicked = shown;
            if (shown == p.gain) Sfx.Play("coin", 0.9f);
        }
        float pop = k >= 1f ? 1f + 0.25f * Mathf.Clamp01(1f - (t - From - 0.9f) / 0.3f) : 1f;
        payoutTotal.style.scale = new Scale(new Vector3(pop, pop, 1f));

        payoutNote.text = t >= From + 0.95f && p.record ? Loc.T("NEW RECORD", "YENİ REKOR") : "";
    }
}
