namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int ApeSettlementRandomProbes = 128;
    internal const int ApeSettlementScanBudget = 512;
    internal const int ApeSettlementSiteBudgetPerTick = 2048;
    internal const int ApeWorkerPathSearchBudget = 1024;
    internal const int ApeMovementPathBudgetPerTick = 4096;
    internal long ApeSettlementSiteProbes { get; private set; }
    internal long ApePathExpandedTiles { get; private set; }
    private readonly Dictionary<int, int> _apeSettlementScanOffsets = [];
    private readonly Dictionary<int, (int Origin, int Target, CritterSpecies Species, long Revision, long Retry)> _apeWorkerPathFailures = [];
    private long _apeSpacingRevision = -1;
    private int _apeSpacingStructureCount = -1;
    private int[] _apeSpacingCenters = [];
    private long _apePathBudgetTick = -1;
    private int _apePathBudgetUsed;
    private long _apeSiteBudgetTick = -1;
    private int _apeSiteBudgetUsed;
    private sealed class WorkerRouteSearch(int start, int target, CritterSpecies species, long revision, bool settler, bool adjacent)
    {
        internal int Start = start, Target = target, Order;
        internal CritterSpecies Species = species;
        internal long Revision = revision, LastTick = -1;
        internal bool Settler = settler, Adjacent = adjacent;
        internal Dictionary<int, int> Parents = [], Steps = new() { [start] = 0 };
        internal PriorityQueue<(int Tile, int Steps), (int Estimate, int Order)> Frontier = new();
    }
    private readonly Dictionary<int, WorkerRouteSearch> _apeWorkerSearches = [];

    private Queue<int>? FindBudgetedApeWorkerPath(int index, int start, int target,
        IReadOnlySet<GridPosition>? reserved, out bool pending, bool settler = false, bool stopAdjacent = false)
    {
        var id = _critterIds[index].Value;
        if (!_apeWorkerSearches.TryGetValue(id, out var search) ||
            (search.Start != start && (!settler || !search.Steps.ContainsKey(start))) || search.Target != target ||
            search.Species != _species[index] ||
            search.Settler != settler || search.Adjacent != stopAdjacent)
        {
            _apeWorkerSearches[id] = search = new(start, target, _species[index], _transportRevision, settler, stopAdjacent);
            search.Frontier.Enqueue((start, 0), (Estimate(start), search.Order++));
        }
        pending = true;
        if (!settler && search.LastTick == Tick) return null;
        if (_apePathBudgetTick != Tick) { _apePathBudgetTick = Tick; _apePathBudgetUsed = 0; }
        if (!settler && _apePathBudgetUsed >= ApeMovementPathBudgetPerTick) return null;
        search.LastTick = Tick;
        var expanded = 0;
        // Reserve a share for every potential caller, rather than letting the
        // first four difficult searches monopolize each movement turn.
        var callers = Math.Max(1, _apeWorkerSearches.Count);
        var allowance = Math.Max(1, Math.Min(ApeWorkerPathSearchBudget, ApeMovementPathBudgetPerTick / callers));
        // Settlers finish their terrain route in this call. Their work neither
        // consumes nor waits for the ordinary workers' shared allowance.
        while ((settler || expanded < allowance && _apePathBudgetUsed < ApeMovementPathBudgetPerTick) &&
            search.Frontier.TryDequeue(out var node, out _))
        {
            if (search.Steps[node.Tile] != node.Steps) continue;
            if (node.Tile == target || stopAdjacent && ArePathNeighbors(node.Tile, target))
            {
                var route = BuildWorkerSearchRoute(search, start, node.Tile);
                _apeWorkerSearches.Remove(id);
                if (!settler && search.Revision != _transportRevision)
                {
                    // Changes elsewhere in the world must not restart every
                    // unfinished worker search. Validate this route locally.
                    var previous = start;
                    foreach (var step in route)
                    {
                        if (!ArePathNeighbors(previous, step) || !CanCritterOccupyTile(index, step))
                            return null; // Remain pending; start a fresh search next turn.
                        previous = step;
                    }
                }
                pending = false;
                return route;
            }
            expanded++;
            if (!settler) _apePathBudgetUsed++;
            ApePathExpandedTiles++;
            foreach (var direction in MovementDirections)
            {
                // Settlers resolve traffic while moving. Even the first step's
                // occupants must not make a terrain route appear unreachable.
                if (!TryGetPathNeighbor(GetPosition(node.Tile), direction, out var next) ||
                    _settlementOrders.ContainsKey(id) && OffsetTile(GetPosition(node.Tile),direction)!=GetPosition(next) ||
                    !(settler ? IsApeSettlerTransitTile(index, next) : CanCritterOccupyTile(index, next)) ||
                    reserved?.Contains(GetPosition(next)) is true ||
                    !settler && _occupancy[next] >= 0 && _occupancy[next] != index &&
                        !(_settlementOrders.ContainsKey(id) && (HasCommandTrafficPriority(index,_occupancy[next]) || AreFriendlyMilitary(index,_occupancy[next]))) &&
                        !CanShoveMovementBlocker(index, next, reserved) && !CanSwapPastMovementBlocker(index, next, reserved, node.Tile)) continue;
                var steps = node.Steps + 1;
                if (search.Steps.TryGetValue(next, out var known) && known <= steps) continue;
                search.Parents[next] = node.Tile;
                search.Steps[next] = steps;
                search.Frontier.Enqueue((next, steps), (steps + Estimate(next), search.Order++));
            }
        }
        pending = search.Frontier.Count > 0;
        if (!pending) _apeWorkerSearches.Remove(id);
        return null;

        int Estimate(int tile) => _mountainTunnels.Count > 0 ? 0 : Math.Max(0, (Body == WorldBody.Planetoid
            ? SurfacePathLowerBound(tile, target) : GetApeSettlerPathEstimate(tile, target)) - (stopAdjacent ? 1 : 0));
    }

    private static Queue<int> BuildWorkerSearchRoute(WorkerRouteSearch search, int start, int destination)
    {
        var ancestors = new Dictionary<int, int>();
        var backward = new List<int>();
        for (var tile = start; ; tile = search.Parents[tile])
        {
            ancestors[tile] = backward.Count;
            backward.Add(tile);
            if (tile == search.Start) break;
        }
        var forward = new Stack<int>();
        var common = destination;
        while (!ancestors.ContainsKey(common))
        {
            forward.Push(common);
            common = search.Parents[common];
        }
        var route = new Queue<int>();
        // The best route can change branches; walk back to their common ancestor
        // rather than teleporting or restarting the search at the moving settler.
        for (var i = 1; i <= ancestors[common]; i++) route.Enqueue(backward[i]);
        foreach (var tile in forward) route.Enqueue(tile);
        return route;
    }

    private bool IsFarEnoughFromCachedVillages(int candidate)
    {
        if (_apeSpacingRevision != _transportRevision || _apeSpacingStructureCount != _apeStructures.Count)
        {
            _apeSpacingCenters = _apeStructures.Where(pair => pair.Value is ApeStructureKind.Village).Select(pair => pair.Key).ToArray();
            _apeSpacingRevision = _transportRevision;
            _apeSpacingStructureCount = _apeStructures.Count;
        }
        var position = GetPosition(candidate);
        foreach (var village in _apeSpacingCenters)
            if (WrappedManhattanDistance(position, GetPosition(village)) <= ApeVillageMinimumDistance) return false;
        return true;
    }
}
