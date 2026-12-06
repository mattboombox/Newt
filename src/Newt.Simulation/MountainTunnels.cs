namespace Newt.Simulation;

public readonly record struct RoadTunnelEntrance(GridPosition Mountain, GridPosition Road, GridPosition Exit, int Length);

public sealed partial class SimulationWorld
{
    private sealed record MountainTunnel(int First, int Second, int[] Tiles);
    private readonly Dictionary<(int First, int Second), MountainTunnel> _mountainTunnels = [];
    private readonly Dictionary<(int Road, int Mountain), int> _tunnelPortals = [];
    private readonly Dictionary<int, List<RoadTunnelEntrance>> _tunnelMouths = [];
    private readonly HashSet<int> _tunnelMountainTiles = [];
    private readonly Dictionary<int, RoadTunnelEntrance[]> _tunnelPathEntrances = [];

    public int RoadTunnelCount => _mountainTunnels.Count;

    public IReadOnlyList<RoadTunnelEntrance> GetRoadTunnelEntrances(GridPosition mountain) =>
        _tunnelMouths.TryGetValue(GetIndex(mountain), out var mouths) ? mouths : [];

    public IReadOnlyList<RoadTunnelEntrance> GetRoadTunnelPathEntrances(GridPosition mountain) =>
        _tunnelPathEntrances.TryGetValue(GetIndex(mountain), out var mouths) ? mouths : [];

    public GridPosition? GetRoadTunnelExit(GridPosition road, GridPosition mountain) =>
        Contains(road) && Contains(mountain) && TryGetTunnelExit(GetIndex(road), GetIndex(mountain), out var exit)
            ? GetPosition(exit) : null;

    private static (int First, int Second) TunnelKey(int first, int second) =>
        first < second ? (first, second) : (second, first);

    private bool IsTunnelUsable(MountainTunnel tunnel) =>
        tunnel.Tiles.Length is >= 1 and <= RoadConstructionRules.MaxTunnelLength &&
        IsRoadLandTerrain(tunnel.First) && IsRoadLandTerrain(tunnel.Second) && RoadSlope(tunnel.First, tunnel.Second) <= 1 &&
        tunnel.Tiles.All(tile => _terrain[tile] is Terrain.Mountain && _surfaceCovers[tile] is not SurfaceCover.Lava) &&
        _roadLinks.TryGetValue(tunnel.First, out var links) && links.Contains(tunnel.Second);

    private bool TryGetTunnelExit(int road, int mountain, out int exit)
    {
        exit = -1;
        if (!_tunnelPortals.TryGetValue((road, mountain), out var target) ||
            !_mountainTunnels.TryGetValue(TunnelKey(road, target), out var tunnel) || !IsTunnelUsable(tunnel)) return false;
        exit = target;
        return true;
    }

    private void RegisterMountainTunnel(int first, int second, int[] tiles)
    {
        var key = TunnelKey(first, second);
        if (_mountainTunnels.ContainsKey(key)) return;
        _mountainTunnels[key] = new(first, second, tiles);
        _tunnelMountainTiles.UnionWith(tiles);
        InvalidateMountainTunnelRoutes();
        AddMouth(first, second, tiles[0]);
        AddMouth(second, first, tiles[^1]);
        RoadTunnelEntrance[] entrances =
        [new(GetPosition(tiles[0]), GetPosition(first), GetPosition(second), tiles.Length),
            new(GetPosition(tiles[^1]), GetPosition(second), GetPosition(first), tiles.Length)];
        foreach (var tile in tiles)
        {
            _tunnelPathEntrances[tile] = entrances;
            TerrainGeometryChanged?.Invoke(GetPosition(tile));
        }

        void AddMouth(int road, int exit, int mountain)
        {
            _tunnelPortals[(road, mountain)] = exit;
            if (!_tunnelMouths.TryGetValue(mountain, out var mouths)) _tunnelMouths[mountain] = mouths = [];
            mouths.Add(new(GetPosition(mountain), GetPosition(road), GetPosition(exit), tiles.Length));
            TerrainGeometryChanged?.Invoke(GetPosition(mountain));
        }
    }

    private void RemoveMountainTunnel(MountainTunnel tunnel)
    {
        _mountainTunnels.Remove(TunnelKey(tunnel.First, tunnel.Second));
        _tunnelMountainTiles.ExceptWith(tunnel.Tiles);
        foreach (var tile in tunnel.Tiles)
        {
            _tunnelPathEntrances.Remove(tile);
            TerrainGeometryChanged?.Invoke(GetPosition(tile));
        }
        InvalidateMountainTunnelRoutes();
        _tunnelPortals.Remove((tunnel.First, tunnel.Tiles[0]));
        _tunnelPortals.Remove((tunnel.Second, tunnel.Tiles[^1]));
        foreach (var mountain in new[] { tunnel.Tiles[0], tunnel.Tiles[^1] }.Distinct())
        {
            if (_tunnelMouths.TryGetValue(mountain, out var mouths))
            {
                mouths.RemoveAll(mouth => mouth.Road == GetPosition(tunnel.First) || mouth.Road == GetPosition(tunnel.Second));
                if (mouths.Count == 0) _tunnelMouths.Remove(mountain);
            }
            TerrainGeometryChanged?.Invoke(GetPosition(mountain));
        }
    }

    private void InvalidateMountainTunnelRoutes()
    {
        _surfacePaths.Clear();
        _apeSettlerPaths.Clear();
        _apeWorkerSearches.Clear();
        _traderPathSearches.Clear();
    }

    private IEnumerable<int> WaterTravelNeighbors(int tile)
    {
        foreach (var direction in MovementDirections)
            if (TryGetPathNeighbor(GetPosition(tile), direction, out var next)) yield return next;
    }
}
