namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    // Paused until routed arrivals have queueing and a reliable way to clear exits.
    // Ordinary building teleportation is independent of these virtual route edges.
    private static bool LandTeleporterRoutingEnabled => false;
    private long _landTeleporterRouteRevision = -1;
    private int[] _landTeleporterRouteTiles = [];

    private int[] LandTeleporterRouteTiles
    {
        get
        {
            if (_landTeleporterRouteRevision != _transportRevision)
            {
                _landTeleporterRouteTiles = _teleporters.Where(IsLandRouteTeleporter).Order().ToArray();
                _landTeleporterRouteRevision = _transportRevision;
            }
            return _landTeleporterRouteTiles;
        }
    }
    private bool IsLandRouteTeleporter(int tile) => LandTeleporterRoutingEnabled && _teleporters.Contains(tile) && IsRoadLandTerrain(tile) &&
        _surfaceWater[tile] is SurfaceWaterKind.None &&
        _terrain[tile] is not (Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice);

    private IEnumerable<int> LandTeleporterDestinations(int tile) => IsLandRouteTeleporter(tile)
        ? LandTeleporterRouteTiles.Where(next => next != tile && IsLandRouteTeleporter(next))
        : Enumerable.Empty<int>();

    private bool IsLandTeleportHop(int from, int to) => from != to &&
        IsLandRouteTeleporter(from) && IsLandRouteTeleporter(to);

    private IEnumerable<int> WarTravelNeighbors(int tile) =>
        RoadNeighbors(tile).Concat(LandTeleporterDestinations(tile));

    private bool PathUsesLandTeleporters(IReadOnlyList<int> path) =>
        Enumerable.Range(1, path.Count - 1).Any(step => IsLandTeleportHop(path[step - 1], path[step]));

    private IEnumerable<int> ConnectedRoadNeighbors(int tile) =>
        (_roadLinks.TryGetValue(tile, out var links) ? links : Enumerable.Empty<int>())
            .Concat(LandTeleporterDestinations(tile));

    private bool TryRoutedTeleport(int index, int destination, IReadOnlySet<GridPosition>? reserved = null)
    {
        if (IsCritterHeld(_critterIds[index]) || !IsLandTeleportHop(GetIndex(_positions[index]), destination) ||
            _occupants[destination] >= 0 || _sandwormTiles.ContainsKey(destination) || !CanCritterLiveOn(index, destination) ||
            reserved?.Contains(GetPosition(destination)) is true) return false;
        var guard = -1;
        var guardDestination = -1;
        if (_traderWarriors.TryGetValue(_critterIds[index].Value, out var guardId) &&
            _critterIndicesById.TryGetValue(guardId, out var guardIndex))
        {
            guard = guardIndex;
            if (IsCritterHeld(new CritterId(guardId))) return false;
            var portal = GetPosition(destination);
            foreach (var direction in MovementDirections)
            {
                var tile = OffsetTile(portal, direction);
                if (!Contains(tile) || !IsMovementDiagonalClear(portal, direction)) continue;
                var next = GetIndex(tile);
                if (_occupants[next] < 0 && !_teleporters.Contains(next) && !_sandwormTiles.ContainsKey(next) &&
                    IsRoadLandTerrain(next) && CanCritterLiveOn(guard, next) && reserved?.Contains(tile) is not true)
                { guardDestination = next; break; }
            }
            if (guardDestination < 0) return false;
        }
        Relocate(index, destination);
        if (guard >= 0) Relocate(guard, guardDestination);
        return true;

        void Relocate(int traveler, int tile)
        {
            _occupants[GetIndex(_positions[traveler])] = -1;
            _occupants[tile] = traveler;
            _positions[traveler] = GetPosition(tile);
            _preyTargets[traveler] = -1;
            _surfacePaths.Remove(_critterIds[traveler].Value);
            CritterTeleported?.Invoke(_positions[traveler]);
        }
    }

    private void RefreshWarTransportRoutes(ApeWar war)
    {
        if (war.RouteTransportRevision == _transportRevision) return;
        war.RouteTransportRevision = _transportRevision;
        if (war.CivilWar) RefreshCivilWarRoutes(war);
        else if (war.LichId is not null) RefreshLichWarRoutes(war);
        else war.Distances = BuildWarDistances(war.WolfDen ? WolfDenWarTargets(war) :
            war.BloodWar ? GetBloodWarTargets(war) : GetWarMarchTargets(war));
    }
}
