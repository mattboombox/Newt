namespace Newt.Simulation;

public sealed record WarHistoryEntry(long Id, string Attacker, string Defender, string Conflict,
    long StartYear, long? EndYear, int Casualties, string Result)
{
    public GridPosition? AttackerPosition { get; init; }
    public GridPosition? DefenderPosition { get; init; }
    public int? AttackerSettlementId { get; init; }
    public int? DefenderSettlementId { get; init; }
}

public sealed partial class SimulationWorld
{
    private readonly List<WarHistoryEntry> _warHistory = [];
    public IReadOnlyList<WarHistoryEntry> WarHistory => _warHistory.AsReadOnly();

    private void RecordWarStarted(ApeWar war)
    {
        var active = GetActiveApeWars().Single(entry => entry.Id == war.Id);
        war.History = new(war.Id, active.Attacker, active.Defender, active.WarType, Year, null, 0, "In progress")
        {
            AttackerPosition = active.AttackerPosition,
            DefenderPosition = active.DefenderPosition,
            AttackerSettlementId = active.AttackerPosition is { } attacker ? GetPopulationSettlementId(attacker) : null,
            DefenderSettlementId = active.DefenderPosition is { } defender ? GetPopulationSettlementId(defender) : null,
        };
        _warHistory.Add(war.History);
        if (_warHistory.Count > 1000)
        {
            var oldest = _warHistory.FindIndex(entry => entry.EndYear is not null);
            if (oldest >= 0) _warHistory.RemoveAt(oldest);
        }
    }

    private void RecordWarDeath(int index)
    {
        if (TryGetApeWar(index, out var war)) war.Casualties++;
        else
            foreach (var denWar in _apeWars.Values.Distinct().Where(war => war.WolfDen))
                if (WolfDenWarMembers(denWar).Contains(_critterIds[index].Value)) denWar.Casualties++;
    }

    private void RecordWarEnded(ApeWar war, string result)
    {
        if (war.History is not { } entry) return;
        var index = _warHistory.FindIndex(item => item.Id == war.Id);
        if (index >= 0) _warHistory[index] = entry with { EndYear = Year, Casualties = war.Casualties, Result = result };
    }
}
