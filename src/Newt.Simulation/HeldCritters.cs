namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private sealed record HeldCritter(int Energy, long MoveDelay, long MetabolismDelay, long? PlagueDelay);
    private readonly Dictionary<int, HeldCritter> _heldCritters = [];

    public bool IsCritterHeld(CritterId id) => _heldCritters.ContainsKey(id.Value);

    public bool TryPickUpCritter(GridPosition position, out CritterId id)
    {
        id = default;
        if (!Contains(position)) return false;
        var tile = GetIndex(position);
        var index = _occupancy[tile];
        if (index < 0 && _sandwormTiles.TryGetValue(tile, out var wormId)) index = _critterIndicesById[wormId];
        if (index < 0) return false;
        id = _critterIds[index];
        if (IsCritterHeld(id) || IsCritterFrozen(id)) return false;
        _heldCritters[id.Value] = new(_energy[index],
            _nextMovementTicks[index] == long.MaxValue ? long.MaxValue : Math.Max(1, _nextMovementTicks[index] - Tick),
            _nextMetabolismTicks[index] == long.MaxValue ? long.MaxValue : Math.Max(1, _nextMetabolismTicks[index] - Tick),
            _plagues.TryGetValue(id.Value, out var infection) ? Math.Max(1, infection.DrainTick - Tick) : null);
        var head = GetIndex(_positions[index]);
        if (_occupancy[head] == index) _occupancy[head] = -1;
        if (_sandworms.TryGetValue(id.Value, out var worm))
            foreach (var segment in worm.Tiles) _sandwormTiles.Remove(segment);
        _preyTargets[index] = -1;
        return true;
    }

    public bool TryPlaceHeldCritter(CritterId id, GridPosition position, bool ignoreEnvironment = false)
    {
        if ((!ignoreEnvironment && !LifeEnabled && !IsGasGiant) || !Contains(position) || !_heldCritters.TryGetValue(id.Value, out var held) ||
            !_critterIndicesById.TryGetValue(id.Value, out var index)) return false;
        var tile = GetIndex(position);
        if (_occupancy[tile] >= 0 || _sandwormTiles.ContainsKey(tile) || !ignoreEnvironment && !CanCritterOccupyTile(index, tile)) return false;
        if (_sandworms.TryGetValue(id.Value, out var worm))
        {
            List<int>? body = null;
            foreach (var direction in CardinalDirections)
            {
                var candidate = new List<int> { tile };
                var next = position;
                for (var part = 1; part < worm.Tiles.Count; part++)
                {
                    next = OffsetSandwormTile(next, direction);
                    if (!Contains(next)) break;
                    var segment = GetIndex(next);
                    if (!ignoreEnvironment && !IsSandwormHabitat(next) || _occupancy[segment] >= 0 ||
                        _sandwormTiles.ContainsKey(segment) || candidate.Contains(segment)) break;
                    candidate.Add(segment);
                }
                if (candidate.Count == worm.Tiles.Count && (ignoreEnvironment || IsSandwormHabitat(position))) { body = candidate; break; }
            }
            if (body is null) return false;
            worm.Tiles.Clear();
            worm.Tiles.AddRange(body);
            foreach (var segment in body) _sandwormTiles[segment] = id.Value;
        }
        _positions[index] = position;
        _occupancy[tile] = index;
        _energy[index] = held.Energy;
        _nextMovementTicks[index] = held.MoveDelay == long.MaxValue ? long.MaxValue : Tick + held.MoveDelay;
        _nextMetabolismTicks[index] = held.MetabolismDelay == long.MaxValue ? long.MaxValue : Tick + held.MetabolismDelay;
        if (held.PlagueDelay is { } delay && _plagues.TryGetValue(id.Value, out var infection))
            _plagues[id.Value] = (infection.Kind, infection.InfectedTick, Tick + delay);
        _heldCritters.Remove(id.Value);
        _surfacePaths.Remove(id.Value);
        _apeWorkerPaths.Remove(id.Value);
        _apeSettlerPaths.Remove(id.Value);
        _warArmyDetours.Remove(id.Value);
        _preyTargets[index] = -1;
        return true;
    }

    private void RestoreHeldCritterEnergy()
    {
        foreach (var (id, held) in _heldCritters)
            if (_critterIndicesById.TryGetValue(id, out var index)) _energy[index] = held.Energy;
    }

    internal void ClearHeldCrittersForLifeShutdown()
    {
        var ids = _heldCritters.Keys.ToArray();
        _heldCritters.Clear();
        foreach (var id in ids) RemoveCritter(new CritterId(id));
    }
}
