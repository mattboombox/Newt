namespace Newt.Simulation;

public sealed record WarVillageHistory(string Name, GridPosition? Position, int? SettlementId, bool Attacking,
    int Participants, int Casualties, int RecruitmentWood, int RecruitmentWealth)
{
    public int GainedFood { get; init; }
    public int GainedWood { get; init; }
    public int GainedWealth { get; init; }
}

public sealed record WarHistoryEntry(long Id, string Attacker, string Defender, string Conflict,
    long StartYear, long? EndYear, int Casualties, string Result)
{
    public GridPosition? AttackerPosition { get; init; }
    public GridPosition? DefenderPosition { get; init; }
    public int? AttackerSettlementId { get; init; }
    public int? DefenderSettlementId { get; init; }
    public IReadOnlyList<WarVillageHistory> Villages { get; init; } = [];
}

public sealed partial class SimulationWorld
{
    private readonly List<WarHistoryEntry> _warHistory = [];
    public long WarDeathToll { get; private set; }
    public IReadOnlyList<WarHistoryEntry> WarHistory
    {
        get
        {
            foreach (var war in _apeWars.Values.Distinct()) RefreshWarHistory(war);
            return _warHistory.AsReadOnly();
        }
    }

    private sealed class WarVillageLedger(string name, GridPosition? position, int? identity, bool attacking)
    {
        public string Name = name;
        public GridPosition? Position = position;
        public int? Identity = identity;
        public bool Attacking = attacking;
        public int Participants, Casualties, Wood, Wealth, GainedFood, GainedWood, GainedWealth;
        public WarVillageHistory Snapshot() => new(Name, Position, Identity, Attacking, Participants, Casualties, Wood, Wealth)
            { GainedFood = GainedFood, GainedWood = GainedWood, GainedWealth = GainedWealth };
    }

    private void RecordWarSpoils(ApeWar war, int winner, int food, int wood, int wealth)
    {
        if (war.MergeOnEnd) return;
        if (food == 0 && wood == 0 && wealth == 0) return;
        var attacking = WarAttackingVillage(war, winner);
        if (war.LichAttacking) attacking = !attacking;
        var necropolis = _necropolisOwners.TryGetValue(winner, out var lich);
        var key = necropolis ? -lich : winner;
        if (!war.HistoryVillages.TryGetValue((key, attacking), out var member))
        {
            var position = GetPosition(winner);
            member = new(necropolis ? $"Lich #{lich}" : WarSettlementName(winner), position,
                necropolis ? null : GetPopulationSettlementId(position), attacking);
            war.HistoryVillages[(key, attacking)] = member;
        }
        member.GainedFood += food;
        member.GainedWood += wood;
        member.GainedWealth += wealth;
        // Surrender can seize stores after the war has already been archived.
        var archived = _warHistory.FirstOrDefault(entry => entry.Id == war.Id);
        if (archived?.EndYear is not null)
        {
            var index = _warHistory.FindIndex(entry => entry.Id == war.Id);
            _warHistory[index] = archived with { Villages = SnapshotWarVillages(war) };
        }
        else RefreshWarHistory(war);
    }

    private static WarVillageHistory[] SnapshotWarVillages(ApeWar war) =>
        war.HistoryVillages.Values.OrderByDescending(member => member.Attacking)
            .ThenBy(member => member.Identity).Select(member => member.Snapshot()).ToArray();

    private WarVillageLedger RecordWarParticipant(ApeWar war, int id, bool attacking)
    {
        if (war.HistoryMembers.TryGetValue(id, out var member)) return member;
        var index = _critterIndicesById[id];
        var village = _apeVillageHomes.GetValueOrDefault(id, -1);
        var undead = war.LichId is { } lich && IsLichArmyMember(index, lich);
        var key = undead ? -war.LichId!.Value : village >= 0 ? village : war.Defender;
        if (!war.HistoryVillages.TryGetValue((key, attacking), out member))
        {
            var position = undead ? _positions[index] : GetPosition(key);
            var name = undead ? $"Lich #{war.LichId}" : village >= 0 ? WarSettlementName(village) : PredatorCullName(war);
            member = new(name, position, village >= 0 && !undead ? GetPopulationSettlementId(position) : null, attacking);
            war.HistoryVillages[(key, attacking)] = member;
        }
        member.Participants++;
        war.HistoryMembers[id] = member;
        return member;
    }

    private void CaptureWarParticipants(ApeWar war)
    {
        foreach (var attacking in new[] { true, false })
            foreach (var critter in GetApeWarParticipants(war.Id, attacking))
                RecordWarParticipant(war, critter.Id.Value, attacking);
    }

    private void RecordWarRecruitmentCost(ApeWar war, int id, int wood, int wealth)
    {
        var home = _apeVillageHomes[id];
        var attacking = WarAttackingVillage(war, home);
        if (war.LichAttacking) attacking = !attacking;
        var member = RecordWarParticipant(war, id, attacking);
        member.Wood += wood;
        member.Wealth += wealth;
    }

    private void RefreshWarHistory(ApeWar war, string? result = null)
    {
        if (war.History is not { } entry) return;
        CaptureWarParticipants(war);
        var updated = entry with
        {
            Conflict = GetApeWarName(war),
            EndYear = result is null ? null : Year,
            Casualties = war.Casualties,
            Result = result is not null && war.MergeOnEnd ? "Unified" : result ?? "In progress",
            Villages = SnapshotWarVillages(war),
        };
        var index = _warHistory.FindIndex(item => item.Id == war.Id);
        if (index >= 0) _warHistory[index] = updated;
    }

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
        RefreshWarHistory(war);
        if (_warHistory.Count > 1000)
        {
            var oldest = _warHistory.FindIndex(entry => entry.EndYear is not null);
            if (oldest >= 0) _warHistory.RemoveAt(oldest);
        }
    }

    private void RecordWarDeath(int index)
    {
        if (TryGetApeWar(index, out var war)) Death(war);
        else
            foreach (var denWar in _apeWars.Values.Distinct().Where(war => war.WolfDen))
                if (WolfDenWarMembers(denWar).Contains(_critterIds[index].Value)) Death(denWar);

        void Death(ApeWar conflict)
        {
            var id = _critterIds[index].Value;
            if (!conflict.HistoryDeaths.Add(id)) return;
            var attacking = TryGetApeWarSide(_critterIds[index], out var side) && side;
            RecordWarParticipant(conflict, id, attacking).Casualties++;
            conflict.Casualties++;
            WarDeathToll++;
        }
    }

    private void RecordWarEnded(ApeWar war, string result)
    {
        RefreshWarHistory(war, result);
    }
}
