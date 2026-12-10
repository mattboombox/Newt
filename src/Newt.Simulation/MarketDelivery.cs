namespace Newt.Simulation;

public readonly record struct MarketDeliveryQuote(int RouteTiles, int Fee);

public sealed partial class SimulationWorld
{
    public const int MarketDeliveryTilesPerWealth = 25;
    private readonly Dictionary<int, Dictionary<int, int>> _marketDeliveryDistances = [];
    internal static int MarketDeliveryFee(int routeTiles) => Math.Max(0, routeTiles) / MarketDeliveryTilesPerWealth;

    public MarketDeliveryQuote? GetMarketDeliveryQuote(GridPosition buyerMarket, GridPosition sellerMarket)
    {
        if (!Contains(buyerMarket) || !Contains(sellerMarket)) return null;
        RefreshMarketNetworks();
        var start = GetIndex(buyerMarket); var end = GetIndex(sellerMarket);
        if (_apeStructures.GetValueOrDefault(start) is not ApeStructureKind.Market ||
            _apeStructures.GetValueOrDefault(end) is not ApeStructureKind.Market ||
            !_marketNetworks.TryGetValue(start, out var network) ||
            !_marketNetworks.TryGetValue(end, out var other) || network != other) return null;
        if (!_marketDeliveryDistances.TryGetValue(start, out var distances))
        {
            var costs = new Dictionary<int, int> { [start] = 0 };
            var previous = new Dictionary<int, int>();
            var remaining = network.Markets.Values.ToHashSet();
            var queue = new PriorityQueue<int, (int Distance, int Tile)>();
            queue.Enqueue(start, (0, start));
            while (queue.TryDequeue(out var tile, out var priority))
            {
                if (costs[tile] != priority.Distance) continue;
                remaining.Remove(tile);
                if (remaining.Count == 0) break;
                foreach (var next in TraderNeighbors(tile))
                {
                    var cost = priority.Distance + DeliveryEdgeTiles(tile, next);
                    if (costs.TryGetValue(next, out var old) && old <= cost) continue;
                    costs[next] = cost; previous[next] = tile;
                    queue.Enqueue(next, (cost, next));
                }
            }
            distances = [];
            foreach (var market in network.Markets.Values)
            {
                if (!costs.ContainsKey(market)) continue;
                var path = new List<int> { market };
                while (path[^1] != start) path.Add(previous[path[^1]]);
                path.Reverse();
                // Sea legs follow the same shared harbor routes used by traders.
                path = CanonicalizeTraderSeaLegs(path);
                var length = 0;
                for (var i = 1; i < path.Count; i++) length += DeliveryEdgeTiles(path[i - 1], path[i]);
                distances[market] = length;
            }
            if (_marketDeliveryDistances.Count >= 256) _marketDeliveryDistances.Clear();
            _marketDeliveryDistances[start] = distances;
        }
        return distances.TryGetValue(end, out var tiles) ? new(tiles, MarketDeliveryFee(tiles)) : null;
    }

    private int DeliveryEdgeTiles(int from, int to) =>
        _mountainTunnels.TryGetValue(TunnelKey(from, to), out var tunnel) ? tunnel.Tiles.Length + 1 : 1;
}
