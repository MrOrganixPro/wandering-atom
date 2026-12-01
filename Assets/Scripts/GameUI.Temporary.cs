using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The temporary upgrades at work (GameManager.Temporary), in the HUD under the run's resources:
/// a small icon for each, with the sectors it still works for (this one included).
/// </summary>
public partial class GameUI
{
    VisualElement tempRow;
    readonly List<(GameManager.UpgradeType u, int left)> tempShown = new List<(GameManager.UpgradeType, int)>();

    void BuildTemporaryRow(VisualElement parent)
    {
        tempRow = Row(parent);
        tempRow.style.marginTop = 6;
        tempRow.style.alignItems = Align.Center;
        tempShown.Clear();
    }

    void UpdateTemporaryRow(GameManager.State st)
    {
        if (tempRow == null) return;
        bool on = st == GameManager.State.Playing || st == GameManager.State.Paused;
        var active = gm.ActiveTemporaries;
        bool same = on && active.Count == tempShown.Count;
        for (int i = 0; same && i < active.Count; i++)
            same = tempShown[i].u == active[i] && tempShown[i].left == gm.TemporarySectorsLeft(active[i]);
        if (same || (!on && tempShown.Count == 0)) return;

        tempRow.Clear();
        tempShown.Clear();
        if (!on) return;
        foreach (var u in active)
        {
            int left = gm.TemporarySectorsLeft(u);
            tempShown.Add((u, left));
            Color c = GameManager.UpgradeColor(u);
            var item = Row(tempRow);
            item.style.alignItems = Align.Center;
            item.style.marginRight = 12;
            Icon(item, IconFor(u), 22f, c);
            var n = Text(item, left.ToString(), 16, true, c);
            n.style.marginLeft = 3;
        }
    }
}
