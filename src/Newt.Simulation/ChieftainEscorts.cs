namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int ChieftainEscortSize = 4;
    private const int ChieftainEscortDistance = 2;
    private readonly Dictionary<int, (int Target, long Until)> _chieftainAttackTargets = [];

    private void RememberChieftainTarget(int chief, int target)
    {
        if (_species[chief] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen)
            _chieftainAttackTargets[_critterIds[chief].Value] =
                (_critterIds[target].Value, Tick + 2 * GetMovementIntervalTicks(CritterSpecies.ApeChieftain));
    }

    private bool IsChieftainEscortTarget(int index, int target) =>
        CanFollowVillageChieftain(index) &&
        _apeVillageHomes.TryGetValue(_critterIds[index].Value, out var village) &&
        TryGetVillageChieftain(village, out var chief) &&
        _chieftainAttackTargets.TryGetValue(_critterIds[chief].Value, out var attack) &&
        Tick < attack.Until && attack.Target == _critterIds[target].Value &&
        GetChieftainEscort(GetPosition(village)).Contains(_critterIds[index]) &&
        CanEatInCurrentContext(chief, target);

    internal CritterId[] GetChieftainEscort(GridPosition village)
    {
        var tile = GetIndex(village);
        if (!TryGetVillageChieftain(tile, out _))
            return [];
        if (GetApeCultureDefinition(tile) is { Culture: ApeCulture.Monarchy, ReplacesChieftain: true })
            return _apeVillageHomes.Where(pair => pair.Value == tile &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                _species[index] is CritterSpecies.ApeRoyalGuard).OrderBy(pair => pair.Key)
                .Take(ChieftainEscortSize).Select(pair => new CritterId(pair.Key)).ToArray();
        var warriors = new Queue<int>();
        var dogs = new Queue<int>();
        foreach (var pair in _apeVillageHomes.Where(pair => pair.Value == tile).OrderBy(pair => pair.Key))
        {
            if (!_critterIndicesById.TryGetValue(pair.Key, out var index))
                continue;
            if (_species[index] is not CritterSpecies.Dog && CanFollowVillageChieftain(index))
                warriors.Enqueue(pair.Key);
            else if (_species[index] is CritterSpecies.Dog && !IsReservedVillageDog(index))
                dogs.Enqueue(pair.Key);
        }
        var escortSize = _barbarianVillageTiles.Contains(tile) ? (warriors.Count + 1) / 2 : ChieftainEscortSize;
        return warriors.Take(escortSize).Concat(dogs.Take(2))
            .Select(id => new CritterId(id)).ToArray();
    }

    private bool CanFollowVillageChieftain(int index) =>
        _species[index] is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.Dog ||
        (IsBarbarianApe(index) && IsLivingApe(_species[index]) &&
            _species[index] is not (CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen));

    private bool TryGetVillageChieftain(int village, out int chiefIndex)
    {
        chiefIndex = -1;
        var chiefId = int.MaxValue;
        foreach (var pair in _apeVillageHomes)
            if (pair.Value == village && pair.Key < chiefId &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                _species[index] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen)
            {
                chiefId = pair.Key;
                chiefIndex = index;
            }
        return chiefIndex >= 0;
    }

    internal bool TryFollowVillageChieftain(int index, IReadOnlySet<GridPosition>? reservedPrey,
        out GridPosition? prey)
    {
        prey = null;
        if (IsBarbarianApe(index) && _apeVillageHomes.TryGetValue(_critterIds[index].Value, out var camp) &&
            _apeWars.TryGetValue(camp, out var campWar) &&
            (camp == campWar.Defender || campWar.AttackingParticipants is { } raiders &&
                !raiders.Contains(_critterIds[index].Value))) return false;
        if (!CanFollowVillageChieftain(index) ||
            !_apeVillageHomes.TryGetValue(_critterIds[index].Value, out var village) ||
            !TryGetVillageChieftain(village, out var chief) ||
            !GetChieftainEscort(GetPosition(village)).Contains(_critterIds[index]))
            return false;

        // Escorts that arrive first wait at home while their chief finishes returning.
        if (_postwarReturningApes.Contains(_critterIds[chief].Value) && !TryGetApeWar(index, out _))
        {
            if (!IsAtOrAdjacentToConnectedApeStructure(index, village))
            {
                var home = FindNearestConnectedApeStructure(index, village);
                if (home >= 0) TryMoveAlongSurfacePath(index, home, reservedPrey, stopAdjacent: true);
            }
            return true;
        }

        _preyTargets[index] = -1;
        if (_chieftainAttackTargets.TryGetValue(_critterIds[chief].Value, out var attack) &&
            Tick < attack.Until && _critterIndicesById.TryGetValue(attack.Target, out var target) &&
            CanPursuePrey(index, target))
        {
            var position = _positions[target];
            _preyTargets[index] = GetIndex(position);
            if (ArePathNeighbors(GetIndex(_positions[index]), GetIndex(position)))
            {
                if (reservedPrey?.Contains(position) is not true)
                    prey = position;
            }
            else
                TryMoveTowardApeStructure(index, GetIndex(position), reservedPrey);
            return true;
        }
        // Fight adjacent enemies, but do not abandon the chief to chase distant prey.
        prey = FindHunterPrey(index, _species[index], 1, reservedPrey);
        if (prey is not null)
            return true;
        if (IsBarbarianApe(index) && IsLivingApe(_species[index]) && TryFeedApeFoliage(index))
            return true;
        if (WrappedManhattanDistance(_positions[index], _positions[chief]) > ChieftainEscortDistance)
            TryMoveAlongSurfacePath(index, GetIndex(_positions[chief]), reservedPrey, stopAdjacent: true);
        return true;
    }

    private bool TryFollowMonarchDuringWar(int index, IReadOnlySet<GridPosition>? reserved,
        out GridPosition? prey)
    {
        prey = null;
        if (_species[index] is not CritterSpecies.ApeRoyalGuard ||
            !_apeVillageHomes.TryGetValue(_critterIds[index].Value, out var village) ||
            !TryGetVillageChieftain(village, out var monarch) ||
            _species[monarch] is not (CritterSpecies.ApeKing or CritterSpecies.ApeQueen) ||
            AreWarEnemies(index, monarch) || AreLichWarEnemies(index, monarch))
            return false;
        return TryFollowVillageChieftain(index, reserved, out prey);
    }
}
