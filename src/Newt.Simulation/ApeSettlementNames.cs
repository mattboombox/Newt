namespace Newt.Simulation;

public static class ApeSettlementNames
{
    public static string Kind(bool barbarian, ApeCulture? culture) => barbarian ? "Barbarian Camp" : culture switch
    {
        ApeCulture.Monarchy => "Kingdom",
        ApeCulture.Luddite => "Sanctum",
        _ => "Village",
    };
}

public sealed partial class SimulationWorld
{
    public string GetApeSettlementName(GridPosition position, bool includeOverlord = true)
    {
        var center = GetApeStructureVillage(position) ?? position;
        var kind = ApeSettlementNames.Kind(IsBarbarianVillage(center), GetApeVillageCulture(center));
        if (_apeOverlords.ContainsKey(GetIndex(center)))
            kind = GetApeVillageCulture(center) is ApeCulture.Monarchy ? "Barony" : "Vassal Sanctum";
        var id = GetApeVillageId(center);
        if (includeOverlord && id is { } vassalId && _apeOverlords.TryGetValue(GetIndex(center), out var lord))
            return $"{kind} #{vassalId} (vassal of #{_apeVillageIds[lord]})";
        return id is { } number ? $"{kind} #{number}" : kind;
    }
}
