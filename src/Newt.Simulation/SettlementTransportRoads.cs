namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private const int ApeTradePopulationThreshold = 50;
    private readonly Dictionary<int, int> _harborRoadAccess = [];
    private readonly Dictionary<int, List<int>> _harborRoadPaths = [];
    private readonly HashSet<(int First, int Second)> _interVillageRoadEdges = [];
    private bool _marketRoadLayoutInitialized;

    private int VillageRoadAnchor(int village) => _apeAuxiliaryVillages
        .Where(pair => pair.Value == village && _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Market)
        .Select(pair => pair.Key).DefaultIfEmpty(-1).Min();

    private int EnsureVillageMarket(int village, bool force = false)
    {
        var market = VillageRoadAnchor(village);
        if (market >= 0 || !IsRoadVillage(village) ||
            !force && GetApeVillageResidentCountByTile(village) < ApeTradePopulationThreshold) return market;
        if (!force)
        {
            if (PlannedVillageBuilding(village) is ApeStructureKind.Market)
                TryPurchaseApeStructure(village, ApeStructureKind.Market);
            return -1;
        }
        var site = FindApeConstructionSite(village, ApeStructureKind.Market);
        if (site < 0) return -1;
        // Player road placement follows the clamped-cost rule for player buildings.
        _apeVillageWood[village] = Math.Max(0, _apeVillageWood.GetValueOrDefault(village) - GetApeStructureWoodCost(ApeStructureKind.Market));
        _apeBuildingRebuilds.Remove((village, ApeStructureKind.Market));
        BuildApeStructureAt(village, site, ApeStructureKind.Market);
        ReconnectVillageMarket(village, site);
        return site;
    }

    private void ReconnectVillageMarket(int village, int site)
    {
        if (_marketRoadLayoutInitialized && _roadVillages.Contains(village))
        {
            var own = GetRoadComponent(site);
            var targets = _roadVillages.Where(other => other != village).Select(VillageRoadAnchor)
                .Where(anchor => anchor >= 0).SelectMany(GetRoadComponent).Where(tile => !own.Contains(tile)).ToHashSet();
            if (!own.Any(tile => tile != site && IsRoadNetworkTerminal(tile)) && targets.Count > 0 &&
                FindRoadPath([site], targets) is { } path) AddRoadPath(path);
            PruneUnusedRoadBranches();
        }
    }

    private bool IsRoadNetworkTerminal(int tile) =>
        _apeStructures.GetValueOrDefault(tile) is ApeStructureKind.Market &&
        _apeAuxiliaryVillages.TryGetValue(tile, out var village) && _roadVillages.Contains(village) && IsRoadVillage(village);

    private bool IsLocalTradeRoadTerminal(int tile) =>
        _apeStructures.GetValueOrDefault(tile) is ApeStructureKind.Market &&
            _apeAuxiliaryVillages.TryGetValue(tile, out var owner) && IsRoadVillage(owner) &&
            _harborRoadPaths.Values.Any(path => path[0] == tile) ||
        _harborRoadAccess.Any(pair => pair.Value == tile &&
            _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.NavalDistrict &&
            _apeAuxiliaryVillages.TryGetValue(pair.Key, out var village) && IsRoadVillage(village));

    private void EnforceSingleVillageHarbor(int village)
    {
        var harbors = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.NavalDistrict)
            .Select(pair => pair.Key).Order().ToArray();
        foreach (var harbor in harbors.Skip(1)) RemoveApeStructureAt(GetPosition(harbor));
    }

    private void EnforceSingleVillageMarket(int village)
    {
        var markets = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Market)
            .Select(pair => pair.Key).Order().ToArray();
        foreach (var market in markets.Skip(1)) ConvertMergedBuildingToHousing(market, village);
        if (markets.Length > 1) _marketRoadLayoutInitialized = false;
    }

    private bool RemoveHarborRoadPath(int harbor)
    {
        var changed = _harborRoadAccess.Remove(harbor);
        if (!_harborRoadPaths.Remove(harbor, out var path)) return changed;
        for (var i = 1; i < path.Count; i++)
        {
            var from = path[i - 1];
            var to = path[i];
            var edge = TunnelKey(from, to);
            if (_interVillageRoadEdges.Contains(edge) || _harborRoadPaths.Values.Any(other =>
                Enumerable.Range(1, other.Count - 1).Any(step => TunnelKey(other[step - 1], other[step]) == edge))) continue;
            if (_roadLinks.TryGetValue(from, out var first))
            {
                changed |= first.Remove(to);
                if (first.Count == 0) _roadLinks.Remove(from);
            }
            if (_roadLinks.TryGetValue(to, out var second))
            {
                changed |= second.Remove(from);
                if (second.Count == 0) _roadLinks.Remove(to);
            }
        }
        return changed;
    }

    // A harbor has one persistent access path rooted at its market. New district
    // shortcuts must not append alternate roads on each construction update.
    private bool EnsureVillageTransportRoads(int village)
    {
        var changed = false;
        var market = VillageRoadAnchor(village);
        foreach (var harbor in _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
            _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.NavalDistrict).Select(pair => pair.Key).Order().ToArray())
        {
            if (market < 0) { changed |= RemoveHarborRoadPath(harbor); continue; }
            if (_harborRoadPaths.TryGetValue(harbor, out var old) && old[0] == market &&
                _harborRoadAccess.GetValueOrDefault(harbor, -1) == old[^1] &&
                RoadNeighbors(harbor).Contains(old[^1]) && old.All(IsRoadLandTerrain) &&
                Enumerable.Range(1, old.Count - 1).All(step =>
                    _roadLinks.TryGetValue(old[step - 1], out var links) && links.Contains(old[step]) &&
                    IsValidRoadEdge(old[step - 1], old[step]))) continue;
            changed |= RemoveHarborRoadPath(harbor);
            var tiles = GetPlayerConnectedVillageTiles(village);
            var previous = new Dictionary<int, int> { [market] = -1 };
            var pending = new Queue<int>();
            pending.Enqueue(market);
            var approaches = RoadNeighbors(harbor).Where(IsRoadLandTerrain).ToHashSet();
            var end = -1;
            while (pending.TryDequeue(out var current))
            {
                if (approaches.Contains(current)) { end = current; break; }
                foreach (var (next, direction) in RoadNeighborSteps(current).OrderBy(step => step.Tile))
                    if (tiles.Contains(next) && !previous.ContainsKey(next) && IsRoadWalkingEdge(current, next, direction))
                    {
                        previous[next] = current;
                        pending.Enqueue(next);
                    }
            }
            if (end < 0) continue;
            var path = new List<int>();
            for (var current = end; current >= 0; current = previous[current]) path.Add(current);
            path.Reverse();
            _harborRoadPaths[harbor] = path;
            _harborRoadAccess[harbor] = end;
            AddRoadPath(path, local: true);
            changed = true;
        }
        return changed;
    }

    // Normalize older center-based networks once, retaining their settlement
    // connectivity while replacing their accumulated city branches with market roads.
    private void InitializeMarketRoadLayout()
    {
        if (_marketRoadLayoutInitialized) return;
        _marketRoadLayoutInitialized = true;
        if (_roadLinks.Count == 0) return;
        var groups = new List<int[]>();
        var visited = new HashSet<int>();
        foreach (var tile in _roadLinks.Keys)
        {
            if (visited.Contains(tile)) continue;
            var component = GetRoadComponent(tile);
            visited.UnionWith(component);
            groups.Add(_roadVillages.Where(village => component.Contains(village) ||
                component.Contains(VillageRoadAnchor(village))).Order().ToArray());
        }
        foreach (var tunnel in _mountainTunnels.Values.ToArray()) RemoveMountainTunnel(tunnel);
        _roadLinks.Clear();
        _roadConnections.Clear();
        _interVillageRoadEdges.Clear();
        _harborRoadAccess.Clear();
        _harborRoadPaths.Clear();
        _roadVillages.RemoveWhere(village => !IsRoadVillage(village) || VillageRoadAnchor(village) < 0);
        foreach (var group in groups)
        {
            var connected = new HashSet<int>();
            foreach (var village in group)
            {
                var anchor = VillageRoadAnchor(village);
                if (anchor < 0 || !IsRoadLandTerrain(anchor)) continue;
                if (connected.Count > 0 && FindRoadPath([anchor], connected) is { } path)
                {
                    AddRoadPath(path);
                    connected.UnionWith(path);
                }
                connected.Add(anchor);
            }
        }
        RebuildRoadConnections();
    }

    private void RefreshSettlementTransportRoads()
    {
        foreach (var village in _apeStructures.Keys.Where(IsRoadVillage).ToArray())
        {
            EnforceSingleVillageMarket(village);
            EnsureVillageMarket(village);
        }
        InitializeMarketRoadLayout();
        var changed = false;
        foreach (var harbor in _harborRoadAccess.Keys.Where(tile =>
            _apeStructures.GetValueOrDefault(tile) is not ApeStructureKind.NavalDistrict ||
            !_apeAuxiliaryVillages.ContainsKey(tile)).ToArray()) changed |= RemoveHarborRoadPath(harbor);
        foreach (var village in _apeStructures.Keys.Where(IsRoadVillage).ToArray()) changed |= EnsureVillageTransportRoads(village);
        if (changed) PruneUnusedRoadBranches();
    }

    private void AddHarborRoadConnections()
    {
        foreach (var (harbor, shore) in _harborRoadAccess)
        {
            if (_apeStructures.GetValueOrDefault(harbor) is not ApeStructureKind.NavalDistrict) continue;
            foreach (var (from, to) in new[] { (harbor, shore), (shore, harbor) })
                foreach (var (neighbor, direction) in RoadNeighborSteps(from))
                    if (neighbor == to)
                        _roadConnections[from] = _roadConnections.GetValueOrDefault(from) | ((direction.X, direction.Y) switch
                        {
                            (0, -1) => RiverConnection.North, (1, -1) => RiverConnection.NorthEast,
                            (1, 0) => RiverConnection.East, (1, 1) => RiverConnection.SouthEast,
                            (0, 1) => RiverConnection.South, (-1, 1) => RiverConnection.SouthWest,
                            (-1, 0) => RiverConnection.West, _ => RiverConnection.NorthWest,
                        });
        }
    }
}
