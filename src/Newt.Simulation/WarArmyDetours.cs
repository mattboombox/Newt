namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private sealed record WarArmyDetour(long War, int ExpectedTile, long Expires, Queue<int> Steps);
    private readonly Dictionary<int, WarArmyDetour> _warArmyDetours = [];

    private bool TryFollowWarArmyDetour(int index, ApeWar war, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        if (!_warArmyDetours.TryGetValue(id, out var detour)) return false;
        var current = GetIndex(_positions[index]);
        if (detour.War != war.Id || detour.ExpectedTile != current || Tick >= detour.Expires ||
            !detour.Steps.TryPeek(out var next) || !(ArePathNeighbors(current, next) || IsLandTeleportHop(current, next)) ||
            !CanCritterLiveOn(index, next) || _occupants[next] >= 0 ||
            reserved?.Contains(GetPosition(next)) is true)
        {
            _warArmyDetours.Remove(id);
            return false;
        }
        detour.Steps.Dequeue();
        MoveCritter(index, next, GetPosition(next), activateTeleporter: false);
        if (detour.Steps.Count == 0) _warArmyDetours.Remove(id);
        else _warArmyDetours[id] = detour with { ExpectedTile = GetIndex(_positions[index]) };
        return true;
    }

    private bool TryStartWarArmyDetour(int index, ApeWar war, Func<int, int> distance,
        IReadOnlySet<GridPosition>? reserved)
    {
        var current = GetIndex(_positions[index]);
        var baseline = distance(current);
        if (baseline == int.MaxValue || baseline == 0) return false;
        // Traffic is dynamic: search a bounded local area of vacant tiles and
        // allow a temporary retreat, but require a route that actually advances.
        var queue = new Queue<(int Tile, int Depth)>();
        var previous = new Dictionary<int, int> { [current] = -1 };
        queue.Enqueue((current, 0));
        while (queue.TryDequeue(out var route))
        {
            if (route.Depth >= 12) continue;
            foreach (var next in WarTravelNeighbors(route.Tile))
            {
                if (previous.ContainsKey(next) || !CanCritterLiveOn(index, next) ||
                    _occupants[next] >= 0 || reserved?.Contains(GetPosition(next)) is true ||
                    (long)distance(next) > (long)baseline + 4) continue;
                previous[next] = route.Tile;
                if (distance(next) < baseline)
                {
                    var path = new Stack<int>();
                    for (var tile = next; tile != current; tile = previous[tile]) path.Push(tile);
                    _warArmyDetours[_critterIds[index].Value] = new(war.Id, current,
                        Tick + 60 * TicksPerSecond, new Queue<int>(path));
                    return TryFollowWarArmyDetour(index, war, reserved);
                }
                if (previous.Count >= 512) return false;
                queue.Enqueue((next, route.Depth + 1));
            }
        }
        return false;
    }
}
