namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private sealed record WarArmyDetour(long War, int ExpectedTile, long Expires, Queue<int> Steps);
    private readonly Dictionary<int, WarArmyDetour> _warArmyDetours = [];
    private readonly Queue<(int Tile, int Depth)> _armyDetourSearch = new(512);
    private readonly Dictionary<int, int> _armyDetourPrevious = new(512);
    private readonly Stack<int> _armyDetourPath = new(16);
    private readonly Dictionary<int, (long War, int Tile, int Baseline, long Revision, long Retry)> _failedArmyDetours = [];

    // Same order and diagonal/teleporter rules as WarTravelNeighbors, without
    // allocating three iterator objects for every visited search tile.
    private struct ArmyDetourNeighbors(SimulationWorld world, int tile)
    {
        private int _direction;
        private int _teleporter;
        public int Current { get; private set; }
        public ArmyDetourNeighbors GetEnumerator() => this;
        public bool MoveNext()
        {
            var position = world.GetPosition(tile);
            while (_direction < MovementDirections.Length)
            {
                var direction = MovementDirections[_direction++];
                if (world.IsMovementDiagonalClear(position, direction) &&
                    world.TryGetPathNeighbor(position, direction, out var next))
                {
                    Current = next;
                    return true;
                }
            }
            if (!world.IsLandRouteTeleporter(tile)) return false;
            var destinations = world.LandTeleporterRouteTiles;
            while (_teleporter < destinations.Length)
            {
                var next = destinations[_teleporter++];
                if (next == tile || !world.IsLandRouteTeleporter(next)) continue;
                Current = next;
                return true;
            }
            return false;
        }
    }

    private bool TryFollowWarArmyDetour(int index, ApeWar war, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        if (!_warArmyDetours.TryGetValue(id, out var detour)) return false;
        var current = GetIndex(_positions[index]);
        if (detour.War != war.Id || detour.ExpectedTile != current || Tick >= detour.Expires ||
            !detour.Steps.TryPeek(out var next) || !(ArePathNeighbors(current, next) || IsLandTeleportHop(current, next)) ||
            !CanCritterLiveOn(index, next) || _occupancy[next] >= 0 ||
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
        var id = _critterIds[index].Value;
        if (_failedArmyDetours.TryGetValue(id, out var failed) && failed.War == war.Id &&
            failed.Tile == current && failed.Baseline == baseline && failed.Revision == _transportRevision && Tick < failed.Retry)
            return false;
        // Traffic is dynamic: search a bounded local area of vacant tiles and
        // allow a temporary retreat, but require a route that actually advances.
        var queue = _armyDetourSearch;
        var previous = _armyDetourPrevious;
        queue.Clear();
        previous.Clear();
        previous[current] = -1;
        queue.Enqueue((current, 0));
        while (queue.TryDequeue(out var route))
        {
            if (route.Depth >= 12) continue;
            foreach (var next in new ArmyDetourNeighbors(this, route.Tile))
            {
                if (previous.ContainsKey(next) || !CanCritterLiveOn(index, next) ||
                    _occupancy[next] >= 0 || reserved?.Contains(GetPosition(next)) is true ||
                    (long)distance(next) > (long)baseline + 4) continue;
                previous[next] = route.Tile;
                if (distance(next) < baseline)
                {
                    var path = _armyDetourPath;
                    path.Clear();
                    for (var tile = next; tile != current; tile = previous[tile]) path.Push(tile);
                    _warArmyDetours[_critterIds[index].Value] = new(war.Id, current,
                        Tick + 60 * TicksPerSecond, new Queue<int>(path));
                    _failedArmyDetours.Remove(id);
                    return TryFollowWarArmyDetour(index, war, reserved);
                }
                if (previous.Count >= 512) return Failed();
                queue.Enqueue((next, route.Depth + 1));
            }
        }
        return Failed();

        bool Failed()
        {
            // Ordinary movement/attacks are still tried every turn; only a failed detour waits.
            _failedArmyDetours[id] = (war.Id, current, baseline, _transportRevision, Tick + Math.Max(1, TicksPerSecond / 4));
            return false;
        }
    }
}
