namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    // Shared tile edges form networks. Villages are terminals, not owners of routes.
    private readonly Dictionary<int, HashSet<int>> _roadLinks = [];
    private readonly HashSet<int> _roadVillages = [];
    private readonly Dictionary<int, RiverConnection> _roadConnections = [];
    private readonly Dictionary<int, int> _roadPopulationChecks = [];
    private readonly Dictionary<int, long> _roadConnectionRetryTicks = [];
    private bool _villageRoadValidationNeeded = true;
    private long _transportRevision;
    internal long VillageRoadValidationCount { get; private set; }

    private void InvalidateTransportNetwork()
    {
        _villageRoadValidationNeeded = true;
        _transportRevision++;
        _traderPathSearches.Clear();
    }

    /// <summary>Number of village-to-network links across all connected road networks.</summary>
    public int VillageRoadCount { get; private set; }

    public RiverConnection GetRoadConnections(GridPosition position) =>
        _roadConnections.GetValueOrDefault(GetIndex(position));

    public bool HasRoadBridge(GridPosition position) =>
        _apeStructures.GetValueOrDefault(GetIndex(position)) is not ApeStructureKind.NavalDistrict &&
        GetRoadConnections(position) != RiverConnection.None && IsBridgeWater(GetIndex(position));

    private bool IsRoadVillage(int tile) =>
        _apeStructures.TryGetValue(tile, out var kind) && kind is ApeStructureKind.Village &&
        !_barbarianVillageTiles.Contains(tile);

    private void CheckVillageRoadPopulation(int village, int population)
    {
        if (population < ApeTradePopulationThreshold) return;
        if (population >= ApeTradePopulationThreshold && EnsureVillageMarket(village) < 0) return;
        var milestone = population / 50;
        if (milestone <= _roadPopulationChecks.GetValueOrDefault(village))
        {
            if (Tick < _roadConnectionRetryTicks.GetValueOrDefault(village)) return;
            _roadConnectionRetryTicks[village] = Tick + 30 * TicksPerSecond;
            var anchor = VillageRoadAnchor(village);
            if (anchor >= 0 && GetRoadComponent(anchor).Any(tile => tile != anchor && IsRoadNetworkTerminal(tile))) return;
        }
        _roadConnectionRetryTicks[village] = Tick + 30 * TicksPerSecond;
        _roadPopulationChecks[village] = milestone;
        TryPlaceVillageRoad(GetPosition(village), force: false);
    }

    private bool IsRoadTerrain(int tile) => IsRoadLandTerrain(tile) || IsRoadBridge(tile);

    private bool IsRoadBridge(int tile)
    {
        if (!IsBridgeWater(tile))
            return false;
        return CardinalDirections.Any(direction =>
        {
            var waterTiles = 1;
            var first = FindBank(direction, ref waterTiles);
            var second = FindBank(new(-direction.X, -direction.Y), ref waterTiles);
            return first >= 0 && second >= 0 && first != second && RoadSlope(first, second) <= 1;
        });

        int FindBank(GridPosition direction, ref int waterTiles)
        {
            var current = tile;
            for (var step = 0; step < 2; step++)
            {
                var position = GetPosition(current);
                var next = OffsetTile(position, direction);
                var back = OffsetTile(position, new(-direction.X, -direction.Y));
                if (!Contains(next) || !Contains(back) || next == back ||
                    !_roadLinks.TryGetValue(current, out var links) || links.Count != 2 ||
                    !links.Contains(GetIndex(next)) || !links.Contains(GetIndex(back)))
                    return -1;
                current = GetIndex(next);
                if (IsRoadLandTerrain(current)) return current;
                if (current == tile || !IsBridgeWater(current) ||
                    ++waterTiles > RoadConstructionRules.MaxBridgeLength) return -1;
                direction = ContinueRoadDirection(position, next, direction);
            }
            return -1;
        }
    }

    private bool IsBridgeWater(int tile) =>
        _apeStructures.GetValueOrDefault(tile) is not ApeStructureKind.NavalDistrict &&
        _surfaceCovers[tile] is not SurfaceCover.Lava &&
        _terrain[tile] is not (Terrain.Ice or Terrain.Ocean or Terrain.DeepOcean or Terrain.MegaWall or Terrain.Mountain) &&
        (_terrain[tile] is Terrain.Shallows ||
            _surfaceWater[tile] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake);

    private bool IsRoadLandTerrain(int tile) =>
        _terrain[tile] is not (Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or
            Terrain.Ice or Terrain.Mountain or Terrain.MegaWall) &&
        _surfaceWater[tile] is not (SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake) &&
        _surfaceCovers[tile] is not SurfaceCover.Lava;

    private int RoadSlope(int first, int second) => Math.Abs(
        RoadConstructionRules.Level(_terrain[first]) - RoadConstructionRules.Level(_terrain[second]));

    private double RoadTileCost(int tile)
    {
        if (_roadLinks.ContainsKey(tile)) return RoadConstructionRules.RoadCost;
        var position = GetPosition(tile);
        var biome = _surfaceCovers[tile] is SurfaceCover.Stone
            ? ClimateSystem.ClassifyBiomeForTerrain(_terrain[tile], GetTemperature(position), GetMoisture(position)) : _biomes[tile];
        return GetRoadConstructionCost(_terrain[tile], biome, GetTemperatureBand(position));
    }

    internal static double GetRoadConstructionCost(Terrain terrain, Biome biome,
        TemperatureBand temperature = TemperatureBand.Temperate) =>
        RoadConstructionRules.TileCost(terrain, biome, temperature);

    private GridPosition ContinueRoadDirection(GridPosition from, GridPosition to, GridPosition direction)
    {
        if (Body is WorldBody.Planetoid && OffsetTile(to, new(-direction.X, -direction.Y)) != from)
            foreach (var back in CardinalDirections)
                if (OffsetTile(to, back) == from)
                    return new(-back.X, -back.Y);
        return direction;
    }

    private IEnumerable<int> RoadNeighbors(int tile) =>
        RoadNeighborSteps(tile).Select(step => step.Tile);

    private IEnumerable<(int Tile, GridPosition Direction)> RoadNeighborSteps(int tile)
    {
        var position = GetPosition(tile);
        foreach (var direction in MovementDirections)
        {
            if (!IsMovementDiagonalClear(position, direction)) continue;
            if (TryGetPathNeighbor(position, direction, out var neighbor))
                yield return (neighbor, direction);
        }
    }

    private bool IsRoadDiagonalClear(GridPosition position, GridPosition direction)
    {
        if (direction.X == 0 || direction.Y == 0) return true;
        var first = OffsetTile(position, new(direction.X, 0));
        var second = OffsetTile(position, new(0, direction.Y));
        return Contains(first) && Contains(second) && GetMovementTerrain(first) is not Terrain.Mountain &&
            GetMovementTerrain(second) is not Terrain.Mountain;
    }

    public bool TryPlaceVillageRoad(GridPosition position, bool force = true)
    {
        if (!Contains(position) || GetApeStructureVillage(position) is not { } village)
            return false;
        var start = GetIndex(village);
        if (!IsRoadVillage(start) || (!force && GetApeVillageResidentCountByTile(start) < 50))
            return false;
        RefreshSettlementTransportRoads();
        var anchor = EnsureVillageMarket(start, force);
        if (anchor < 0) return false;
        var ownNetwork = GetRoadComponent(anchor);
        if (ownNetwork.Any(tile => tile != anchor && IsRoadNetworkTerminal(tile)))
        {
            // A village founded on a through-road is already connected.
            if (_roadVillages.Add(start))
                RebuildRoadConnections();
            return false;
        }
        if (!IsRoadTerrain(anchor))
            return false;

        var targets = _roadVillages.Where(tile => tile != start).Select(VillageRoadAnchor).Where(tile => tile >= 0).SelectMany(GetRoadComponent)
            .Where(tile => !ownNetwork.Contains(tile) && IsRoadLandTerrain(tile)).ToHashSet();
        foreach (var tile in _apeStructures.Keys.ToArray())
            if (tile != start && IsRoadVillage(tile) && IsRoadTerrain(tile) &&
                (force || GetApeVillageResidentCountByTile(tile) >= 50))
            {
                var target = EnsureVillageMarket(tile, force);
                if (target >= 0) targets.Add(target);
            }
        if (targets.Count == 0)
            return false;

        targets.ExceptWith(ownNetwork);
        if (targets.Count == 0) return false;
        var path = FindRoadPath([anchor], targets);
        if (path is null)
            return false;

        _roadVillages.Add(start);
        if (GetApeStructureVillage(GetPosition(path[^1])) is { } destinationVillage)
            _roadVillages.Add(GetIndex(destinationVillage));
        AddRoadPath(path);
        RebuildRoadConnections();
        return true;
    }

    /// <summary>Connects two selected villages, reusing only networks that reach those villages.</summary>
    public bool TryConnectVillageRoad(GridPosition first, GridPosition second, out string status)
    {
        status = "Select two different non-barbarian villages";
        if (!Contains(first) || !Contains(second) ||
            GetApeStructureVillage(first) is not { } firstVillage ||
            GetApeStructureVillage(second) is not { } secondVillage)
            return false;
        var start = GetIndex(firstVillage);
        var destination = GetIndex(secondVillage);
        if (start == destination || !IsRoadVillage(start) || !IsRoadVillage(destination)) return false;

        RefreshSettlementTransportRoads();
        var startAnchor = EnsureVillageMarket(start, force: true);
        var destinationAnchor = EnsureVillageMarket(destination, force: true);
        if (startAnchor < 0 || destinationAnchor < 0)
        {
            status = "Both villages need a suitable market site";
            return false;
        }
        ValidateVillageRoads();
        var origins = GetRoadComponent(startAnchor);
        if (origins.Contains(destinationAnchor))
        {
            if (_roadVillages.Add(start) | _roadVillages.Add(destination)) RebuildRoadConnections();
            status = "These villages already share a road network";
            return false;
        }
        // Charge the discounted cost of traveling existing roads rather than
        // treating every tile in the selected networks as a free start/finish.
        var path = FindRoadPath([startAnchor], [destinationAnchor]);
        if (path is null)
        {
            status = "No valid road route between the selected villages";
            return false;
        }
        _roadVillages.Add(start);
        _roadVillages.Add(destination);
        AddRoadPath(path);
        RebuildRoadConnections();
        status = "Road connected! L select another starting village / R remove";
        return true;
    }

    private List<int>? FindRoadPath(IEnumerable<int> origins, HashSet<int> targets) =>
        FindRoadPath(origins, targets, allowBridges: true);

    private bool IsRoadConstructionDiagonalClear(GridPosition position, GridPosition direction)
    {
        if (direction.X == 0 || direction.Y == 0) return true;
        var first = OffsetTile(position, new(direction.X, 0));
        var second = OffsetTile(position, new(0, direction.Y));
        return Contains(first) && Contains(second) &&
            IsRoadLandTerrain(GetIndex(first)) && IsRoadLandTerrain(GetIndex(second));
    }

    private bool IsRoadWalkingEdge(int from, int to, GridPosition direction) =>
        IsRoadLandTerrain(from) && IsRoadLandTerrain(to) && RoadSlope(from, to) <= 1 &&
        IsRoadConstructionDiagonalClear(GetPosition(from), direction);

    private IEnumerable<(int Tile, int[] Span, double Cost)> RoadPathSteps(int tile, bool allowBridges)
    {
        if (!IsRoadLandTerrain(tile)) yield break;
        foreach (var destination in LandTeleporterDestinations(tile))
            yield return (destination, [], 1);
        var position = GetPosition(tile);
        foreach (var direction in MovementDirections)
        {
            var nextPosition = OffsetTile(position, direction);
            if (!Contains(nextPosition) || nextPosition == position) continue;
            // Keep the shared face-corner rule, but never resolve an existing
            // tunnel here: it is a priced jump edge below, not a walking step.
            if (Body is WorldBody.Planetoid && direction.X != 0 && direction.Y != 0 &&
                PlanetoidLayout.FaceAt(position.X, position.Y, PlanetoidLayout.FaceSize(Width)) !=
                PlanetoidLayout.FaceAt(nextPosition.X, nextPosition.Y, PlanetoidLayout.FaceSize(Width))) continue;
            var next = GetIndex(nextPosition);
            if (IsRoadWalkingEdge(tile, next, direction))
                yield return (next, [], RoadTileCost(next) *
                    (direction.X != 0 && direction.Y != 0 ? RoadConstructionRules.Diagonal : 1) +
                    RoadConstructionRules.SlopeCost * RoadSlope(tile, next));
        }
        if (!allowBridges) yield break;
        foreach (var startDirection in CardinalDirections)
        {
            var span = new List<int>();
            var current = position;
            var direction = startDirection;
            var mountain = false;
            for (var distance = 1; distance <= RoadConstructionRules.MaxTunnelLength + 1; distance++)
            {
                var next = OffsetTile(current, direction);
                if (!Contains(next) || next == position) break;
                var nextTile = GetIndex(next);
                if (IsRoadLandTerrain(nextTile))
                {
                    if (span.Count > 0 && RoadSlope(tile, nextTile) <= 1)
                    {
                        var crossing = span.ToArray();
                        var reused = IsExistingRoadSpan(tile, nextTile, crossing, mountain);
                        // A crossing may only touch another structure by reusing
                        // its complete span, never by joining midway through it.
                        if (reused || !span.Any(part => _roadLinks.ContainsKey(part) || _tunnelMountainTiles.Contains(part)))
                        {
                            var cost = RoadTileCost(nextTile) + RoadConstructionRules.SlopeCost * RoadSlope(tile, nextTile);
                            cost += reused ? RoadConstructionRules.RoadCost * span.Count : mountain
                                // A tunnel is one route transition, regardless of its buried
                                // length. Keep the expensive entry and tile tuning intact.
                                ? RoadConstructionRules.TunnelEntry + RoadConstructionRules.TunnelTile
                                : RoadConstructionRules.BridgeStart + span.Sum(RoadWaterCost);
                            yield return (nextTile, crossing, cost);
                        }
                    }
                    break;
                }
                if (span.Contains(nextTile)) break;
                var nextMountain = _terrain[nextTile] is Terrain.Mountain;
                if (span.Count == 0)
                {
                    mountain = nextMountain;
                }
                if (mountain)
                {
                    if (!nextMountain || _surfaceCovers[nextTile] is SurfaceCover.Lava ||
                        span.Count >= RoadConstructionRules.MaxTunnelLength) break;
                }
                else
                {
                    if (!IsBridgeWater(nextTile) || span.Count >= RoadConstructionRules.MaxBridgeLength) break;
                }
                span.Add(nextTile);
                direction = ContinueRoadDirection(current, next, direction);
                current = next;
            }
        }
    }

    private double RoadWaterCost(int tile) => _surfaceWater[tile] switch
    {
        SurfaceWaterKind.River => RoadConstructionRules.River,
        SurfaceWaterKind.FreshwaterLake => GetTemperatureBand(GetPosition(tile)) is TemperatureBand.Freezing
            ? RoadConstructionRules.FreezingLake : RoadConstructionRules.Lake,
        _ => RoadConstructionRules.Shallows,
    };

    private bool IsExistingRoadSpan(int first, int second, int[] span, bool mountain)
    {
        if (mountain)
            return _mountainTunnels.TryGetValue(TunnelKey(first, second), out var tunnel) &&
                IsTunnelUsable(tunnel) && (tunnel.Tiles.SequenceEqual(span) || tunnel.Tiles.Reverse().SequenceEqual(span));
        var previous = first;
        foreach (var tile in span.Append(second))
        {
            if (!_roadLinks.TryGetValue(previous, out var links) || !links.Contains(tile)) return false;
            previous = tile;
        }
        return span.All(IsRoadBridge);
    }

    private double RoadHeuristic(int tile, HashSet<int> targets)
    {
        // The unfolded cube map has no rectangular octile metric. Zero is a
        // conservative lower bound across its face seams.
        if (Body is WorldBody.Planetoid || LandTeleporterRouteTiles.Length >= 2) return 0;
        var position = GetPosition(tile);
        return targets.Min(target =>
        {
            var destination = GetPosition(target);
            var dx = Math.Abs(position.X - destination.X);
            dx = Math.Min(dx, Width - dx);
            var dy = Math.Abs(position.Y - destination.Y);
            return (Math.Max(dx, dy) + (RoadConstructionRules.Diagonal - 1) * Math.Min(dx, dy)) *
                RoadConstructionRules.RoadCost;
        });
    }
    private List<int>? FindRoadPath(IEnumerable<int> origins, HashSet<int> targets, bool allowBridges)
    {
        var starts = origins.Where(IsRoadLandTerrain).ToHashSet();
        if (starts.Count == 0 || targets.Count == 0)
            return null;
        // Search all destinations together so an inaccessible nearest village cannot
        // prevent a connection to a reachable road or village farther away.
        var previous = new Dictionary<int, int>();
        var crossings = new Dictionary<int, int[]>();
        var costs = new Dictionary<int, double>();
        var pending = new PriorityQueue<int, (double Estimate, double Cost, int Tile)>();
        foreach (var start in starts.Order())
        {
            previous[start] = -1;
            costs[start] = 0;
            pending.Enqueue(start, (RoadHeuristic(start, targets), 0, start));
        }
        var end = -1;
        while (pending.TryDequeue(out var current, out var priority))
        {
            if (priority.Cost != costs[current])
                continue;
            if (targets.Contains(current))
            {
                end = current;
                break;
            }
            foreach (var (next, span, stepCost) in RoadPathSteps(current, allowBridges))
            {
                var cost = costs[current] + stepCost;
                if (costs.TryGetValue(next, out var known) && known <= cost)
                    continue;
                costs[next] = cost;
                previous[next] = current;
                crossings[next] = span;
                pending.Enqueue(next, (cost + RoadHeuristic(next, targets), cost, next));
            }
        }
        if (end < 0)
            return null;

        var path = new List<int>();
        for (var tile = end; tile >= 0; tile = previous[tile])
        {
            path.Add(tile);
            if (crossings.TryGetValue(tile, out var span))
                for (var index = span.Length - 1; index >= 0; index--) path.Add(span[index]);
        }
        path.Reverse();

        return path;
    }

    private void AddRoadPath(IReadOnlyList<int> path, bool local = false)
    {
        for (var i = 1; i < path.Count; i++)
        {
            var from = path[i - 1];
            var to = path[i];
            // Teleport edges are virtual; never draw or construct a road across the gap.
            if (IsLandTeleportHop(from, to)) continue;
            if (_terrain[to] is Terrain.Mountain)
            {
                var first = i;
                while (i < path.Count && _terrain[path[i]] is Terrain.Mountain) i++;
                if (i == path.Count) break;
                to = path[i];
                RegisterMountainTunnel(from, to, path.Skip(first).Take(i - first).ToArray());
            }
            if (!_roadLinks.TryGetValue(from, out var firstLinks)) _roadLinks[from] = firstLinks = [];
            if (!_roadLinks.TryGetValue(to, out var secondLinks)) _roadLinks[to] = secondLinks = [];
            firstLinks.Add(to);
            secondLinks.Add(from);
            if (!local) _interVillageRoadEdges.Add(TunnelKey(from, to));
        }
    }
    public bool RemoveVillageRoadAt(GridPosition position)
    {
        if (!Contains(position))
            return false;
        var tunnelAtTile = _mountainTunnels.Values.FirstOrDefault(tunnel => tunnel.Tiles.Contains(GetIndex(position)));
        if (tunnelAtTile is not null)
        {
            _roadLinks[tunnelAtTile.First].Remove(tunnelAtTile.Second);
            _roadLinks[tunnelAtTile.Second].Remove(tunnelAtTile.First);
            RemoveMountainTunnel(tunnelAtTile);
            PruneUnusedRoadBranches();
            return true;
        }
        if (GetApeStructureVillage(position) is { } village)
        {
            if (!_roadVillages.Remove(GetIndex(village)))
                return false;
        }
        else if (!RemoveRoadTile(GetIndex(position)))
            return false;
        PruneUnusedRoadBranches();
        return true;
    }

    private void RemoveRoadsForVillage(int village)
    {
        _roadPopulationChecks.Remove(village);
        if (_roadVillages.Remove(village))
            PruneUnusedRoadBranches();
    }

    private bool IsValidRoadEdge(int first, int second)
    {
        foreach (var direction in MovementDirections)
        {
            var next = OffsetTile(GetPosition(first), direction);
            if (!Contains(next) || GetIndex(next) != second) continue;
            if (IsBridgeWater(first) || IsBridgeWater(second))
                return (direction.X == 0 || direction.Y == 0) &&
                    IsRoadTerrain(first) && IsRoadTerrain(second);
            return IsRoadWalkingEdge(first, second, direction);
        }
        return false;
    }

    private void ValidateVillageRoads()
    {
        if (!_villageRoadValidationNeeded)
            return;
        _villageRoadValidationNeeded = false;
        VillageRoadValidationCount++;
        if (_roadVillages.RemoveWhere(tile => !IsRoadVillage(tile)) > 0)
            PruneUnusedRoadBranches();
        var blocked = _roadLinks.Keys.Where(tile => !IsRoadTerrain(tile)).ToHashSet();
        var invalidEdges = _roadLinks.SelectMany(pair => pair.Value.Where(next => next > pair.Key)
            .Select(next => (First: pair.Key, Second: next))).Where(edge =>
                _mountainTunnels.TryGetValue(TunnelKey(edge.First, edge.Second), out var tunnel)
                    ? !IsTunnelUsable(tunnel) : !IsValidRoadEdge(edge.First, edge.Second)).ToArray();
        if (blocked.Count == 0 && invalidEdges.Length == 0)
            return;

        // Capture each affected network before cutting it; disconnected networks
        // elsewhere should not be rebuilt or gain new routes during a repair.
        var affected = new List<HashSet<int>>();
        var visited = new HashSet<int>();
        foreach (var tile in blocked.Concat(invalidEdges.Select(edge => edge.First)).Order())
        {
            if (visited.Contains(tile))
                continue;
            var component = GetRoadComponent(tile);
            visited.UnionWith(component);
            affected.Add(component);
        }
        foreach (var edge in invalidEdges)
        {
            _interVillageRoadEdges.Remove(TunnelKey(edge.First, edge.Second));
            _roadLinks[edge.First].Remove(edge.Second);
            _roadLinks[edge.Second].Remove(edge.First);
            if (_mountainTunnels.TryGetValue(TunnelKey(edge.First, edge.Second), out var tunnel)) RemoveMountainTunnel(tunnel);
        }
        foreach (var tile in blocked)
            RemoveRoadTile(tile);
        foreach (var component in affected)
            RepairRoadNetwork(component);
        PruneUnusedRoadBranches();
    }

    private HashSet<int> GetRoadComponent(int start)
    {
        var result = new HashSet<int> { start };
        var pending = new Queue<int>();
        pending.Enqueue(start);
        while (pending.TryDequeue(out var tile))
            foreach (var neighbor in ConnectedRoadNeighbors(tile))
                if (result.Add(neighbor))
                    pending.Enqueue(neighbor);
        return result;
    }

    private void RepairRoadNetwork(HashSet<int> formerNetwork)
    {
        var remaining = formerNetwork.Where(_roadLinks.ContainsKey).ToHashSet();
        var fragments = new List<HashSet<int>>();
        while (remaining.Count > 0)
        {
            var fragment = GetRoadComponent(remaining.Min());
            remaining.ExceptWith(fragment);
            // Detached stretches with no surviving village are no longer needed.
            if (fragment.Any(tile => IsRoadNetworkTerminal(tile) || IsLocalTradeRoadTerminal(tile)))
                fragments.Add(fragment);
            else
                foreach (var tile in fragment)
                    RemoveRoadTile(tile);
        }
        for (var i = 0; i < fragments.Count; i++)
        {
            while (i + 1 < fragments.Count)
            {
                var targets = fragments.Skip(i + 1).SelectMany(fragment => fragment).ToHashSet();
                var path = FindRoadPath(fragments[i], targets);
                if (path is null)
                    break; // No detour exists; keep the surviving networks separate.
                var joined = fragments.FindIndex(i + 1, fragment => fragment.Contains(path[^1]));
                AddRoadPath(path);
                fragments[i].UnionWith(fragments[joined]);
                fragments[i].UnionWith(path);
                fragments.RemoveAt(joined);
            }
        }
    }

    private bool RemoveRoadTile(int tile)
    {
        if (!_roadLinks.Remove(tile, out var neighbors))
            return false;
        foreach (var tunnel in _mountainTunnels.Values.Where(tunnel => tunnel.First == tile || tunnel.Second == tile).ToArray())
            RemoveMountainTunnel(tunnel);
        foreach (var neighbor in neighbors)
        {
            _roadLinks[neighbor].Remove(tile);
            _interVillageRoadEdges.Remove(TunnelKey(tile, neighbor));
        }
        if (_apeStructures.GetValueOrDefault(tile) is ApeStructureKind.Market &&
            _apeAuxiliaryVillages.TryGetValue(tile, out var village)) _roadVillages.Remove(village);
        return true;
    }

    private void PruneUnusedRoadBranches()
    {
        var pending = new Queue<int>(_roadLinks.Where(pair => pair.Value.Count <= 1).Select(pair => pair.Key));
        while (pending.TryDequeue(out var tile))
        {
            if (!_roadLinks.TryGetValue(tile, out var neighbors) || neighbors.Count > 1 ||
                (neighbors.Count == 1 && (IsRoadNetworkTerminal(tile) || IsLocalTradeRoadTerminal(tile))))
                continue;
            foreach (var neighbor in neighbors)
                pending.Enqueue(neighbor);
            RemoveRoadTile(tile);
        }
        RebuildRoadConnections();
    }

    private void RebuildRoadConnections()
    {
        InvalidateTransportNetwork();
        _roadConnections.Clear();
        foreach (var (tile, neighbors) in _roadLinks)
        foreach (var (neighbor, direction) in RoadNeighborSteps(tile))
        {
            if (!neighbors.Contains(neighbor) ||
                (Width == 2 && Body is not WorldBody.Planetoid && direction.X < 0)) continue;
            var connection = (direction.X, direction.Y) switch
            {
                (0, -1) => RiverConnection.North,
                (1, -1) => RiverConnection.NorthEast,
                (1, 0) => RiverConnection.East,
                (1, 1) => RiverConnection.SouthEast,
                (0, 1) => RiverConnection.South,
                (-1, 1) => RiverConnection.SouthWest,
                (-1, 0) => RiverConnection.West,
                _ => RiverConnection.NorthWest
            };
            _roadConnections[tile] = _roadConnections.GetValueOrDefault(tile) | connection;
        }

        var visited = new HashSet<int>();
        AddHarborRoadConnections();
        VillageRoadCount = 0;
        foreach (var tile in _roadLinks.Keys)
        {
            if (!visited.Add(tile))
                continue;
            var pending = new Queue<int>();
            pending.Enqueue(tile);
            var villages = 0;
            while (pending.TryDequeue(out var current))
            {
                if (IsRoadNetworkTerminal(current))
                    villages++;
                foreach (var neighbor in _roadLinks[current])
                    if (visited.Add(neighbor))
                        pending.Enqueue(neighbor);
            }
            VillageRoadCount += Math.Max(0, villages - 1);
        }
    }
}
