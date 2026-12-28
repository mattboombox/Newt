namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, int> _traderWarriors = [];
    private readonly Dictionary<int, int> _warriorTraders = [];
    private readonly Dictionary<int, int> _traderWarriorThreats = [];
    private readonly HashSet<int> _tradersPreviouslyGuarded = [];
    private long _historicalTraderWarriorCount;
    public int TraderWarriorCount => _warriorTraders.Count;
    public long HistoricalTraderWarriorCount => _historicalTraderWarriorCount;

    public bool IsTraderWarrior(CritterId warrior) => _warriorTraders.ContainsKey(warrior.Value);

    /// <summary>Living threats remembered by escorts or currently pursuing a trader or escort.</summary>
    public IReadOnlySet<CritterId> GetTraderAttackers()
    {
        var attackers = _traderWarriorThreats.Where(pair => _critterIndicesById.ContainsKey(pair.Key) &&
                _critterIndicesById.ContainsKey(pair.Value)).Select(pair => new CritterId(pair.Value)).ToHashSet();
        for (var index = 0; index < CritterCount; index++)
        {
            var target = _preyTargets[index];
            if (target < 0 || target >= _occupants.Length || _occupancy[target] < 0) continue;
            var victim = _occupancy[target];
            if (_species[victim] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor ||
                _warriorTraders.ContainsKey(_critterIds[victim].Value))
                attackers.Add(_critterIds[index]);
        }
        return attackers;
    }
    public CritterId? GetTraderWarrior(CritterId trader) => _traderWarriors.TryGetValue(trader.Value, out var warrior)
        && _critterIndicesById.ContainsKey(warrior) ? new CritterId(warrior) : null;
    public CritterId? GetWarriorTrader(CritterId warrior) => _warriorTraders.TryGetValue(warrior.Value, out var trader)
        && _critterIndicesById.ContainsKey(trader) ? new CritterId(trader) : null;

    private void EnsureTraderWarrior(int trader)
    {
        var traderId = _critterIds[trader].Value;
        if (_traderWarriors.ContainsKey(traderId)) return;
        if (!_traderJourneys.TryGetValue(traderId, out var journey) ||
            !_apeAuxiliaryVillages.TryGetValue(journey.Market, out var home) || !CanPayTraderRecruitment(home)) return;
        if(!SettlementRecruitmentEnabled(home,SettlementRecruitKind.TraderGuard))return;
        if(home!=_commandVillage && QueuedSettlementTraining(home,SettlementRecruitKind.TraderGuard)>0)return;
        var position = _positions[trader];
        if (_tradersPreviouslyGuarded.Contains(traderId) && GetApeStructureVillage(position) is null) return;
        foreach (var direction in MovementDirections)
        {
            var tile = OffsetTile(position, direction);
            if (!Contains(tile)) continue;
            var index = GetIndex(tile);
            if (_occupancy[index] >= 0 || _apeStructures.ContainsKey(index) ||
                !(CanLiveOn(CritterSpecies.Ape, index) || CanLiveOn(CritterSpecies.ApeSailor, index))) continue;
            // Military movement supports both land and sailor habitat. The checks
            // above validate that union, including lakes on hills and mountains.
            var id = AddCritterUnchecked(CritterSpecies.ApeWarrior, tile, index);
            PayTraderRecruitment(home);
            _energy[_critterIndicesById[id.Value]] = CritterNutritions.Get(CritterSpecies.ApeWarrior).MaximumEnergy;
            _traderWarriors[traderId] = id.Value;
            _warriorTraders[id.Value] = traderId;
            _historicalTraderWarriorCount++;
            _tradersPreviouslyGuarded.Add(traderId);
            return;
        }
    }

    private bool IsOwnTraderWarrior(int trader, int tile) =>
        _traderWarriors.TryGetValue(_critterIds[trader].Value, out var warrior) && _occupancy[tile] >= 0 &&
        _critterIds[_occupancy[tile]].Value == warrior;

    private int TraderWarriorFollowTile(int trader, int destination, int previous)
    {
        if (!_traderJourneys.TryGetValue(_critterIds[trader].Value, out var journey)) return previous;
        if (journey.Step + 1 < journey.Tiles.Count && journey.Tiles[journey.Step + 1] == destination) return previous;
        var step = journey.Tiles.IndexOf(destination);
        if (step > 0)
        {
            var candidate = journey.Tiles[step - 1];
            if (_occupancy[candidate] < 0 || _occupancy[candidate] == trader || IsOwnTraderWarrior(trader, candidate))
                return candidate;
        }
        return previous;
    }

    private bool CanTraderWarriorFollow(int trader, int destination)
    {
        if (!_traderWarriors.TryGetValue(_critterIds[trader].Value, out var warriorId) ||
            IsCritterHeld(new CritterId(warriorId)) || !_critterIndicesById.TryGetValue(warriorId, out var warrior)) return true;
        var follow = TraderWarriorFollowTile(trader, destination, GetIndex(_positions[trader]));
        return (_occupancy[follow] < 0 || _occupancy[follow] == trader || _occupancy[follow] == warrior) &&
            CanCritterOccupyTile(warrior, follow);
    }

    private void MoveTraderWarriorWithTrader(int trader, int previous)
    {
        if (!_traderWarriors.TryGetValue(_critterIds[trader].Value, out var id) ||
            IsCritterHeld(new CritterId(id)) || !_critterIndicesById.TryGetValue(id, out var warrior)) return;
        var destination = TraderWarriorFollowTile(trader, GetIndex(_positions[trader]), previous);
        if (_occupancy[destination] >= 0 && _occupancy[destination] != warrior || !CanCritterOccupyTile(warrior, destination)) return;
        var old = GetIndex(_positions[warrior]);
        if (_occupancy[old] == warrior) _occupancy[old] = -1;
        _positions[warrior] = GetPosition(destination);
        _occupancy[destination] = warrior;
        _surfacePaths.Remove(id);
    }

    private void RememberTraderAttacker(int attacker, int victim)
    {
        if (_traderWarriors.TryGetValue(_critterIds[victim].Value, out var warrior) &&
            _critterIndicesById.TryGetValue(warrior, out var index))
        {
            _traderWarriorThreats[warrior] = _critterIds[attacker].Value;
            _nextMovementTicks[index] = Math.Min(_nextMovementTicks[index], Tick + 1);
        }
    }

    private bool IsTraderWarriorThreat(int warrior, int target) =>
        _traderWarriorThreats.TryGetValue(_critterIds[warrior].Value, out var threat) && threat == _critterIds[target].Value;

    private GridPosition? TryMoveTraderWarrior(int index, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        if (!_traderWarriorThreats.TryGetValue(id, out var threat)) return null;
        if (!_critterIndicesById.TryGetValue(threat, out var target))
        {
            _traderWarriorThreats.Remove(id);
            if (!_warriorTraders.TryGetValue(id, out var owner) || !_critterIndicesById.ContainsKey(owner)) _warriorTraders.Remove(id);
            return null;
        }
        if (GetPreyPursuitDistance(index, target) <= 1) return _positions[target];
        TryMoveAlongSurfacePath(index, GetIndex(_positions[target]), reserved, stopAdjacent: true);
        return null;
    }

    private void DetachTraderWarrior(int id)
    {
        if (_warriorTraders.Remove(id, out var trader)) _traderWarriors.Remove(trader);
        _traderWarriorThreats.Remove(id);
        if (_traderWarriors.Remove(id, out var warrior) && !_traderWarriorThreats.ContainsKey(warrior)) _warriorTraders.Remove(warrior);
        _tradersPreviouslyGuarded.Remove(id);
    }

    private void FeedTraderWarriorAtSettlement(int trader)
    {
        if (GetApeStructureVillage(_positions[trader]) is not { } village ||
            !_traderWarriors.TryGetValue(_critterIds[trader].Value, out var id) ||
            !_critterIndicesById.TryGetValue(id, out var warrior) || IsApeFeedingBlocked(warrior) ||
            IsCritterHeld(new CritterId(id)) || _plagues.ContainsKey(id) || _energy[warrior] >= CritterNutritions.Get(CritterSpecies.ApeWarrior).MaximumEnergy) return;
        var tile = GetIndex(village);
        if (_apeVillageFood.GetValueOrDefault(tile) <= 0) return;
        _apeVillageFood[tile]--;
        _energy[warrior]++;
    }
}
