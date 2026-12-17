using System;

namespace ReputationInterfaceRemake;

internal static class BoardTooltip
{
    private static string Text(string key) => ModHelper.GetLocalized(ReputationInterfaceRemakeMod.ModId, key);

    internal static string Describe(string action, string source)
    {
        string description = Text("tip_" + action);
        return source == null ? description : description + "\n" +
            ModHelper.GetLocalized(ReputationInterfaceRemakeMod.ModId, "tip_source", Text("source_" + source));
    }

    internal static string Page(string name) => Describe(name switch
    {
        "Tab.20.Fingers" => "fingers",
        "Tab.21.Assoc1" => "first",
        "Tab.22.Assoc2" => "second",
        _ => "page"
    }, "city");

    internal static string Row(BoardEntry entry)
    {
        string action = entry.Preview ? "preview" : entry.TitleDetail != null ? "certificate" : "row";
        return Describe(action, entry.SourceKey ?? Source(entry));
    }

    private static string Source(BoardEntry entry)
    {
        switch (entry.Rep?.factionId)
        {
            case StoreReputation.FACTION_LOWER_LEVEL:
            case StoreReputation.FACTION_UPPER_LEVEL:
            case StoreReputation.FACTION_SECURITY:
            case StoreReputation.FACTION_BLACK_MARKET:
            case StoreReputation.FACTION_REVOLUTION:
            case StoreReputation.FACTION_TOURIST:
            case StoreReputation.FACTION_CHURCH:
            case StoreReputation.FACTION_CARTEL:
                return "vanilla";
            case "FACTION_AUGMENTED": return "expansion";
            case "DISASTERDAY_LIGHTHOUSE": return "disaster";
            case "FACTION_UPPER_BLACK_GLOVE": return "fence";
            case "FACTION_MOYOCARTEL": return "deepblue";
            case "snack_lab.sausage_grill.culinary_reputation": return "food";
            case "BE_FACTION_OUTER_RING":
                bool brewing = ModHelper.IsModRunning("brewing_expansion");
                bool tobacco = ModHelper.IsModRunning("tobacco_expansion");
                if (brewing && tobacco) return "outer";
                return brewing ? "brewing" : tobacco ? "tobacco" : null;
        }
        if (entry.Element != null)
        {
            switch (entry.Element.gameObject.name)
            {
                case "DGM_ReputationRow": return "scrap";
                case "ClinicMedicalReputation": return "clinic";
                case "snack_lab.sausage_grill.culinary_reputation": return "food";
            }
        }
        return entry.Markers.Exists(m => m.Perk?.perkId?.StartsWith("cbp_rp_", StringComparison.Ordinal) == true)
            ? "city" : null;
    }
}
