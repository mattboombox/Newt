namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int LichEscortRecallCooldownTicks = 60 * TicksPerSecond;
    private const int LichEscortNearbyDistance = 6;
    private readonly Dictionary<int, long> _lichEscortRecallTicks = [];

    internal void AdvanceLichEscortRecall()
    {
        if (!LifeEnabled || Tick % TicksPerSecond != 0 || GetCritterCount(CritterSpecies.Lich) == 0) return;
        for (var leader = 0; leader < _count; leader++)
        {
            if (_species[leader] is not CritterSpecies.Lich || IsCritterHeld(_critterIds[leader])) continue;
            var lich = _critterIds[leader];
            if(_commandCritter==lich)continue;
            TryRecallLichEscort(leader,requireDistant:true);
        }
    }
    private bool TryRecallLichEscort(int leader,bool requireDistant)
    {
        if(IsCritterHeld(_critterIds[leader]) || IsCritterFrozen(_critterIds[leader]))return false;
        var lich=_critterIds[leader];
        if (Tick < _lichEscortRecallTicks.GetValueOrDefault(lich.Value)) return false;
        var escorts = GetLichEscort(lich).Where(id => !IsCritterHeld(id) && _critterIndicesById.ContainsKey(id.Value))
            .Select(id => _critterIndicesById[id.Value]).ToArray();
        var origin = _positions[leader];
        if (escorts.Length == 0 || requireDistant && escorts.Any(index =>
            WrappedManhattanDistance(origin, _positions[index]) <= LichEscortNearbyDistance)) return false;
        var destinations = new List<int>();
        var seen = new HashSet<int>();
        for (var radius = 1; radius <= 3; radius++)
        for (var dy = -radius; dy <= radius; dy++)
        for (var dx = -radius; dx <= radius; dx++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
            var position = OffsetTile(origin, new(dx, dy));
            if (!Contains(position)) continue;
            var tile = GetIndex(position);
            if (seen.Add(tile) && _occupancy[tile] < 0 && !_sandwormTiles.ContainsKey(tile) && !_teleporters.Contains(tile) &&
                !_apeStructures.ContainsKey(tile) && !_necropolisOwners.ContainsKey(tile)) destinations.Add(tile);
        }
        var recalled = false;
        foreach (var escort in escorts)
        {
            var slot = destinations.FindIndex(tile => _occupancy[tile] < 0 && CanCritterLiveOn(escort, tile));
            if (slot < 0) continue;
            var destination = destinations[slot];
            destinations.RemoveAt(slot);
            _occupancy[GetIndex(_positions[escort])] = -1;
            _occupancy[destination] = escort;
            _positions[escort] = GetPosition(destination);
            _preyTargets[escort] = -1;
            _surfacePaths.Remove(_critterIds[escort].Value);
            CritterTeleported?.Invoke(_positions[escort]);
            recalled = true;
        }
        if (recalled) _lichEscortRecallTicks[lich.Value] = Tick + LichEscortRecallCooldownTicks;
        return recalled;
    }
}
