namespace Newt.Simulation;

public readonly record struct InfrastructureConnections(RiverConnection Sea, RiverConnection Tunnel);

public sealed partial class SimulationWorld
{
    public long TransportRevision => _transportRevision;

    /// <summary>One known water-only route per harbor pair and usable tunnel paths, without new route searches.</summary>
    public IReadOnlyDictionary<GridPosition, InfrastructureConnections> GetInfrastructureConnections()
    {
        var result = new Dictionary<GridPosition, InfrastructureConnections>();
        RebuildTraderSettlementLinks();
        RefreshNavalTradeRoutes();
        foreach (var path in _traderPathSearches.Values.SelectMany(search => search.Paths.Values)
            .Concat(_traderJourneys.Values.Select(journey => journey.Tiles)))
            foreach (var (start, count) in NavalTradeLegs(path, IsTraderWater))
                RegisterNavalTradeLeg(path, start, count);
        foreach (var route in _navalTradeRoutes.Values)
            for (var i = 1; i < route.Length; i++) Connect(route[i - 1], route[i], false);
        foreach (var tunnel in _mountainTunnels.Values.Where(IsTunnelUsable))
        {
            var previous = tunnel.First;
            foreach (var tile in tunnel.Tiles)
            {
                Connect(previous, tile, true);
                previous = tile;
            }
            Connect(previous, tunnel.Second, true);
        }
        return result;

        void Connect(int first, int second, bool tunnel)
        {
            Add(first, second, tunnel);
            Add(second, first, tunnel);
        }

        void Add(int first, int second, bool tunnel)
        {
            var tile = GetPosition(first);
            var connections = RiverConnection.None;
            // Resolve each side separately, including rotated planetoid seams.
            foreach (var direction in MovementDirections)
                if (OffsetTile(tile, direction) == GetPosition(second))
                    connections |= direction switch
                    {
                        { X: 0, Y: -1 } => RiverConnection.North,
                        { X: 1, Y: -1 } => RiverConnection.NorthEast,
                        { X: 1, Y: 0 } => RiverConnection.East,
                        { X: 1, Y: 1 } => RiverConnection.SouthEast,
                        { X: 0, Y: 1 } => RiverConnection.South,
                        { X: -1, Y: 1 } => RiverConnection.SouthWest,
                        { X: -1, Y: 0 } => RiverConnection.West,
                        _ => RiverConnection.NorthWest,
                    };
            var current = result.GetValueOrDefault(tile);
            result[tile] = tunnel ? current with { Tunnel = current.Tunnel | connections }
                : current with { Sea = current.Sea | connections };
        }
    }
}
