namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<(int First, int Second), int[]> _navalTradeRoutes = [];
    private long _navalTradeRoutesRevision = -1;

    private bool IsNavalTradeLegUsable(IReadOnlyList<int> path, int start, int count)
    {
        if (count < 2 || path[start] == path[start + count - 1] ||
            !IsTraderHarbor(path[start]) || !IsTraderHarbor(path[start + count - 1])) return false;
        for (var i = start; i < start + count; i++)
            if (!IsTraderWater(path[i]) || i > start && !CanTraverseTraderEdge(path[i - 1], path[i])) return false;
        return true;
    }

    private void RefreshNavalTradeRoutes()
    {
        if (_navalTradeRoutesRevision == _transportRevision) return;
        _navalTradeRoutesRevision = _transportRevision;
        foreach (var key in _navalTradeRoutes.Where(pair =>
            !IsNavalTradeLegUsable(pair.Value, 0, pair.Value.Length)).Select(pair => pair.Key).ToArray())
            _navalTradeRoutes.Remove(key);
    }

    private int[] MergeParallelNavalCorridors(int[] route, IEnumerable<int[]> corridors)
    {
        foreach (var corridor in corridors)
        {
            var positions = corridor.Select((tile, index) => (tile, index)).ToDictionary(pair => pair.tile, pair => pair.index);
            for (var i = 0; i + 3 < route.Length; i++)
            {
                foreach (var neighbor in WaterTravelNeighbors(route[i]).Append(route[i]))
                {
                    if (!positions.TryGetValue(neighbor, out var j)) continue;
                    foreach (var direction in new[] { 1, -1 })
                    {
                        var length = 0;
                        while (i + length < route.Length && j + length * direction >= 0 &&
                            j + length * direction < corridor.Length &&
                            (route[i + length] == corridor[j + length * direction] ||
                             WaterTravelNeighbors(route[i + length]).Contains(corridor[j + length * direction]))) length++;
                        if (length < 4) continue;
                        var candidate = route.ToArray();
                        for (var offset = 1; offset < length - 1; offset++) candidate[i + offset] = corridor[j + offset * direction];
                        // Keep both harbor endpoints and every branch. Only join
                        // stretches that already run alongside one another.
                        if (candidate.Distinct().Count() != candidate.Length ||
                            !IsNavalTradeLegUsable(candidate, 0, candidate.Length)) continue;
                        route = candidate;
                        i += length - 2;
                        goto NextStretch;
                    }
                }
                NextStretch:;
            }
        }
        return route;
    }

    private static IEnumerable<(int Start, int Count)> NavalTradeLegs(IReadOnlyList<int> path, Func<int, bool> isWater)
    {
        for (var i = 0; i < path.Count;)
        {
            if (!isWater(path[i])) { i++; continue; }
            var start = i++;
            while (i < path.Count && isWater(path[i])) i++;
            yield return (start, i - start);
        }
    }

    // Both directions and all market origins share one water path per harbor pair.
    // Keep it across unrelated map changes, replacing it only when unusable.
    private int[]? RegisterNavalTradeLeg(IReadOnlyList<int> path, int start, int count)
    {
        if (count < 2 || !IsTraderHarbor(path[start]) || !IsTraderHarbor(path[start + count - 1])) return null;
        var key = TunnelKey(path[start], path[start + count - 1]);
        if (_navalTradeRoutes.TryGetValue(key, out var known)) return known;
        if (!IsNavalTradeLegUsable(path, start, count)) return null;
        var route = new int[count];
        var forward = path[start] == key.First;
        for (var i = 0; i < count; i++) route[i] = path[start + (forward ? i : count - 1 - i)];
        route = MergeParallelNavalCorridors(route, _navalTradeRoutes.Values);
        _navalTradeRoutes[key] = route;
        return route;
    }

    private List<int> CanonicalizeTraderSeaLegs(IReadOnlyList<int> path)
    {
        RefreshNavalTradeRoutes();
        var result = new List<int>(path.Count);
        var copied = 0;
        foreach (var (start, count) in NavalTradeLegs(path, IsTraderWater))
        {
            while (copied < start) result.Add(path[copied++]);
            if (RegisterNavalTradeLeg(path, start, count) is { } route)
            {
                if (route[0] == path[start]) result.AddRange(route);
                else for (var i = route.Length - 1; i >= 0; i--) result.Add(route[i]);
            }
            else for (var i = start; i < start + count; i++) result.Add(path[i]);
            copied = start + count;
        }
        while (copied < path.Count) result.Add(path[copied++]);
        return result;
    }
}
