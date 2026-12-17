using System;
using System.Globalization;
using UnityEngine;

namespace ReputationInterfaceRemake;

internal sealed class BoardPage
{
    internal static readonly BoardPage Factions = new BoardPage("factions", 200);
    internal static readonly BoardPage Lighthouse = new BoardPage("lighthouse", 200);
    internal static readonly BoardPage People = new BoardPage("people", 200);

    internal readonly string Key;
    internal readonly int Limit;
    internal readonly Func<ReputationElement, bool> Includes;
    internal readonly object Identity;

    internal BoardPage(string key, int limit, Func<ReputationElement, bool> includes = null, object identity = null)
    {
        Key = key;
        Limit = limit;
        Includes = includes;
        Identity = identity ?? this;
    }

    internal void Normalize(BoardEntry row)
    {
        if (Limit == 200)
        {
            return;
        }
        float scale = Limit / 200f;
        row.Value *= scale;
        if (row.Rep != null)
        {
            row.Number = row.Value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
        }
        foreach (BoardMarker marker in row.Markers)
        {
            marker.Threshold = Mathf.RoundToInt(marker.Threshold * scale);
        }
    }
}
