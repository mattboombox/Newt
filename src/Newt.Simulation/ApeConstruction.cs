namespace Newt.Simulation;

public readonly record struct ApeConstructionTask(GridPosition Site, ApeStructureKind Structure, int Workers, float Progress)
{
    public CritterId? Lumberjack { get; init; }
}

public sealed partial class SimulationWorld
{
    internal const int ApeConstructionWorkTicks = 10 * TicksPerSecond;
    private sealed class ApeConstruction(int village, int identity, int site, ApeStructureKind kind, ApeCulture? culture)
    {
        public int Village = village, Identity = identity, Site = site, Food, Wood, Wealth, Work;
        public int StaffRecruit;
        public int[] StaffRecruits = [];
        public ApeStructureKind Kind = kind;
        public ApeCulture? Culture = culture;
        public bool Replacement, ReplacedShanty, PlayerPlaced;
        public long LastProgressTick;
        public readonly Dictionary<int, int> Workers = [];
    }
    // Sites identify jobs; a village can own any number of paid projects.
    private readonly Dictionary<int, ApeConstruction> _apeConstructionJobs = [];
    private readonly Dictionary<int, int> _apeConstructionSites = [];
    private readonly Dictionary<int, int> _apeConstructionWorkers = [];
    private readonly Dictionary<int, List<int>> _constructionLumberjacks = [];
    private long _constructionRosterTick = -1;

    private static ApeConstructionTask ConstructionTask(ApeConstruction job, int width) =>
        new(new(job.Site % width, job.Site / width), job.Kind, job.Workers.Count, job.Work / (float)ApeConstructionWorkTicks)
            { Lumberjack = job.Workers.Count > 0 ? new CritterId(job.Workers.Keys.First()) : null };
    public ApeConstructionTask[] GetApeVillageConstructions(GridPosition village) => !Contains(village) ? [] :
        _apeConstructionJobs.Values.Where(job => job.Village == GetIndex(village)).OrderBy(job => job.Site)
            .Select(job => ConstructionTask(job, Width)).ToArray();
    public ApeConstructionTask? GetApeVillageConstruction(GridPosition village) =>
        GetApeVillageConstructions(village).Select(task => (ApeConstructionTask?)task).FirstOrDefault();
    public ApeConstructionTask? GetApeConstructionSite(GridPosition site) =>
        Contains(site) && _apeConstructionJobs.TryGetValue(GetIndex(site), out var job)
            ? ConstructionTask(job, Width) : null;
    public ApeConstructionTask? GetApeLumberjackConstruction(CritterId worker) =>
        _apeConstructionWorkers.TryGetValue(worker.Value, out var site)
            ? GetApeConstructionSite(GetPosition(site)) : null;

    private bool HasPendingApeConstruction(int village, ApeStructureKind kind) =>
        _apeConstructionJobs.Values.Any(job => job.Village == village && job.Kind == kind);

    private IEnumerable<int> VillageConstructionLumberjacks(int village)
    {
        if(village==_commandVillage)
            return GetVillageResidents(village).Where(pair=>_critterIndicesById.TryGetValue(pair.Key,out var index) &&
                _species[index] is CritterSpecies.Ape or CritterSpecies.ApeLumberjack && !_settlementOrders.ContainsKey(pair.Key))
                .OrderBy(pair=>_species[_critterIndicesById[pair.Key]] is CritterSpecies.ApeLumberjack?0:1).Select(pair=>pair.Key);
        if (GetCritterCount(CritterSpecies.ApeLumberjack) == 0) return Array.Empty<int>();
        if (_constructionRosterTick != Tick)
        {
            _constructionLumberjacks.Clear();
            foreach (var (id, home) in _apeVillageHomes)
                if (_critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.ApeLumberjack)
                {
                    if (!_constructionLumberjacks.TryGetValue(home, out var workers)) _constructionLumberjacks[home] = workers = [];
                    workers.Add(id);
                }
            _constructionRosterTick = Tick;
        }
        return _constructionLumberjacks.GetValueOrDefault(village) ?? Enumerable.Empty<int>();
    }
    private bool HasVillageLumberjack(int village) => VillageConstructionLumberjacks(village).Any(id =>
        _critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.ApeLumberjack &&
        _apeVillageHomes.GetValueOrDefault(id, -1) == village);
    private bool ConstructionNeedsLumberjack(int village, ApeStructureKind kind) =>
        kind is not ApeStructureKind.Shanty &&
        !(IsApeFoodDistrict(kind) && !HasVillageLumberjack(village)) &&
        !(kind is ApeStructureKind.LumberCamp && !HasVillageLumberjack(village));

    private bool TryStartApeConstruction(int village, int site, ApeStructureKind kind, ApeCulture? culture = null)
    {
        if (_apeConstructionSites.ContainsKey(site) ||
            !HasVillageLumberjack(village) && village!=_commandVillage) return false;
        var builders = VillageConstructionLumberjacks(village).Count(id => IsAvailableConstructionWorker(id, village));
        if (_apeConstructionJobs.Values.Count(job => job.Village == village) >= builders) return false;
        if (kind is ApeStructureKind.Market or ApeStructureKind.Library or ApeStructureKind.NavalDistrict or
            ApeStructureKind.Castle or ApeStructureKind.LudditeTemple && HasPendingApeConstruction(village, kind)) return false;
        if (!CanStaffNewApeBuilding(village, kind)) return false;
        var job = new ApeConstruction(village, _apeVillageIds[village], site, kind, culture)
        {
            LastProgressTick = Tick,
            PlayerPlaced = village==_commandVillage,
            Replacement = _apeBuildingRebuilds.ContainsKey((village, kind)),
            StaffRecruits = AvailableBuildingRecruits(village, kind),
        };
        AssignApeConstructionWorkers(job);
        if (job.Workers.Count == 0) return false;
        job.StaffRecruit = job.StaffRecruits.FirstOrDefault();
        _apeBuildingStaffReservations.UnionWith(job.StaffRecruits);
        _apeConstructionJobs[site] = job;
        _apeConstructionSites[site] = village;
        if (kind is ApeStructureKind.ResidentialDistrict &&
            _apeStructures.GetValueOrDefault(site) is ApeStructureKind.Shanty)
        {
            job.ReplacedShanty = true;
            RemoveApeStructureAt(GetPosition(site));
            // The construction site replaces the demolished shanty's rubble.
            RemoveApeStructureAt(GetPosition(site));
        }
        return true;
    }

    private void ReleaseApeConstructionWorker(ApeConstruction job, int id)
    {
        job.Workers.Remove(id);
        _apeConstructionWorkers.Remove(id);
        _apeWorkerPaths.Remove(id);
        _apeWorkerPathFailures.Remove(id);
        _apeWorkerSearches.Remove(id);
    }
    private bool IsAvailableConstructionWorker(int id, int village) =>
        _critterIndicesById.TryGetValue(id, out var index) &&
        (_species[index] is CritterSpecies.ApeLumberjack || _species[index] is CritterSpecies.Ape &&
            (village==_commandVillage || _apeConstructionWorkers.TryGetValue(id,out var site) && _apeConstructionJobs.GetValueOrDefault(site)?.PlayerPlaced is true)) &&
        _apeVillageHomes.GetValueOrDefault(id, -1) == village && !_settlementOrders.ContainsKey(id) && !IsCritterHeld(_critterIds[index]) && !_plagues.ContainsKey(id);

    private void AssignApeConstructionWorkers(ApeConstruction job)
    {
        foreach (var id in job.Workers.Keys.Where(id => !IsAvailableConstructionWorker(id, job.Village) ||
            !CanCritterLiveOn(_critterIndicesById[id], job.Workers[id])).ToArray())
            ReleaseApeConstructionWorker(job, id);
        foreach (var id in VillageConstructionLumberjacks(job.Village).Where(id =>
                !_apeConstructionWorkers.ContainsKey(id) && IsAvailableConstructionWorker(id, job.Village))
            .OrderBy(id => WrappedManhattanDistance(_positions[_critterIndicesById[id]], GetPosition(job.Site)))
            .ThenBy(id => id))
        {
            if (job.Workers.Count >= 1) break;
            var index = _critterIndicesById[id];
            var work = new[] { job.Site }.Concat(RoadNeighbors(job.Site)).Distinct()
                .Where(tile => CanCritterLiveOn(index, tile) && !job.Workers.ContainsValue(tile) &&
                    (_occupancy[tile] < 0 || _occupancy[tile] == index ||
                     tile == job.Site && CanShoveMovementBlocker(index, tile, null)))
                .OrderBy(tile => tile == job.Site ? 0 : 1)
                .ThenBy(tile => WrappedManhattanDistance(_positions[index], GetPosition(tile))).ThenBy(tile => tile)
                .FirstOrDefault(-1);
            if (work < 0) continue;
            job.Workers[id] = work;
            job.LastProgressTick = Tick;
            _apeConstructionWorkers[id] = job.Site;
            _apeWorkerPaths.Remove(id);
            _apeWorkerPathFailures.Remove(id);
            _apeWorkerSearches.Remove(id);
            _nextMovementTicks[index] = Math.Min(_nextMovementTicks[index], Tick + 1);
        }
    }

    private bool IsApeConstructionValid(ApeConstruction job)
    {
        if (job.StaffRecruits.Any(id => !IsHealthyUnemployedBuildingRecruit(id, job.Village))) return false;
        if (!IsRoadVillage(job.Village) || _apeVillageIds.GetValueOrDefault(job.Village) != job.Identity ||
            !IsValidApeAuxiliaryTile(job.Site, job.Kind) || _teleporters.Contains(job.Site) ||
            _wolfDenCharges.ContainsKey(job.Site) || _necropolisOwners.ContainsKey(job.Site) ||
            _megaSpiderWebFood.ContainsKey(job.Site)) return false;
        var existing = _apeStructures.GetValueOrDefault(job.Site);
        if (_apeStructures.ContainsKey(job.Site) && existing is not ApeStructureKind.Ruin &&
            !(job.Kind is ApeStructureKind.ResidentialDistrict && existing is ApeStructureKind.Shanty) &&
            !(job.Culture is not null && existing is ApeStructureKind.Library &&
                _apeAuxiliaryVillages.GetValueOrDefault(job.Site, -1) == job.Village)) return false;
        if (job.Culture is { } culture)
        {
            if (_apeVillageCultures.ContainsKey(job.Village) || _apeOverlords.ContainsKey(job.Village) ||
                !CultureAvailable(culture) || _apeWars.ContainsKey(job.Village) ||
                GetApeVillageResidentCountByTile(job.Village) < ApeCulturePopulationThreshold ||
                !_apeVillageCultureChoices.TryGetValue(job.Village, out var choice) || choice != culture) return false;
        }
        else if (!IsApeBuildingTechnologyUnlocked(job.Village, job.Kind)) return false;
        if (job.Kind is ApeStructureKind.Market or ApeStructureKind.NavalDistrict or ApeStructureKind.Library &&
            HasApeStructure(job.Village, job.Kind)) return false;
        return EnumerateConnectedApeStructureTiles(job.Village).Any(tile => ArePlayerBuildingsAdjacent(tile, job.Site, job.Kind));
    }

    private void CancelApeConstruction(int village, bool refund = true, bool reschedule = true)
    {
        foreach (var job in _apeConstructionJobs.Values.Where(job => job.Village == village).ToArray())
            CancelApeConstructionSite(job.Site, refund, reschedule);
    }

    private void CancelApeConstructionSite(int site, bool refund = true, bool reschedule = true)
    {
        if (!_apeConstructionJobs.Remove(site, out var job)) return;
        var village = job.Village;
        _apeBuildingStaffReservations.ExceptWith(job.StaffRecruits);
        _apeConstructionSites.Remove(job.Site);
        foreach (var id in job.Workers.Keys.ToArray()) ReleaseApeConstructionWorker(job, id);
        if (refund && job.ReplacedShanty && !_apeStructures.ContainsKey(job.Site)) AddApeRuin(job.Site);
        if (!refund || !_apeVillageFood.ContainsKey(village)) return;
        if (reschedule && job.Replacement && IsRoadVillage(village) && _apeVillageIds.GetValueOrDefault(village) == job.Identity)
            _apeBuildingRebuilds[(village, job.Kind)] = (Tick, job.Identity);
        _apeVillageFood[village] = Math.Min(GetApeVillageFoodCapacityByTile(village), _apeVillageFood[village] + job.Food);
        _apeVillageWood[village] = Math.Min(GetApeVillageWoodCapacityByTile(village), _apeVillageWood.GetValueOrDefault(village) + job.Wood);
        AddApeVillageWealth(village, job.Wealth);
    }

    private void AdvanceApeConstructionJobs()
    {
        foreach (var job in _apeConstructionJobs.Values.ToArray())
        {
            if (!IsApeConstructionValid(job)) { CancelApeConstructionSite(job.Site); continue; }
            AssignApeConstructionWorkers(job);
            foreach (var (id, work) in job.Workers)
                if (job.Work < ApeConstructionWorkTicks && _critterIndicesById.TryGetValue(id, out var index) && GetIndex(_positions[index]) == work)
                {
                    job.Work++;
                    job.LastProgressTick = Tick;
                }
            if (job.Work >= ApeConstructionWorkTicks)
            {
                var occupant = _occupancy[job.Site];
                if (occupant < 0 || job.Workers.ContainsKey(_critterIds[occupant].Value))
                {
                    CompleteApeConstruction(job);
                    continue;
                }
            }
            if (job.Workers.Count > 0 && Tick - job.LastProgressTick > 60 * TicksPerSecond) CancelApeConstructionSite(job.Site);
        }
    }

    private void CompleteApeConstruction(ApeConstruction job)
    {
        var village = job.Village;
        var site = job.Site;
        var kind = job.Kind;
        var culture = job.Culture;
        CancelApeConstructionSite(site, refund: false);
        if (culture is { } choice)
        {
            if (TryAssignApeCultureAt(GetPosition(village), choice, false, site) && NextInt(100) < 50)
                TryStartApeCivilWar(GetPosition(village), culturalRevolution: true);
        }
        else
        {
            BuildApeStructureAt(village, site, kind);
            StaffCompletedProductionBuilding(village, site, kind, job.StaffRecruit);
            if (kind is ApeStructureKind.Market) ReconnectVillageMarket(village, site);
        }
    }

    private bool TryMoveApeConstructionWorker(int index, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        if (!_apeConstructionWorkers.TryGetValue(id, out var site) || !_apeConstructionJobs.TryGetValue(site, out var job)) return false;
        if (!IsApeConstructionValid(job)) { CancelApeConstructionSite(site); return false; }
        _preyTargets[index] = -1;
        var current = GetIndex(_positions[index]);
        var target = job.Workers[id];
        if (current != job.Site &&
            ArePathNeighbors(current, job.Site) && _occupancy[job.Site] is var occupant && occupant >= 0 &&
            !job.Workers.ContainsKey(_critterIds[occupant].Value))
        {
            // Clear the foundation as soon as a builder arrives, including
            // critters that walked onto it while the crew was travelling.
            if (TryShoveMovementBlocker(index, job.Site, reserved) ||
                TrySwapPastMovementBlocker(index, job.Site, reserved))
                job.LastProgressTick = Tick;
            return true;
        }
        if (current != target)
        {
            TryMoveApeWorkerToward(index, target, reserved);
            if (GetIndex(_positions[index]) != current) job.LastProgressTick = Tick;
            else if (_apeWorkerPathFailures.TryGetValue(id, out var failure) &&
                failure.Origin == current && failure.Target == target &&
                failure.Retry - Tick > TicksPerSecond)
            {
                // A terrain-unreachable work position must not pin this worker
                // there forever. Try another side of the same construction site.
                var alternative = new[] { job.Site }.Concat(RoadNeighbors(job.Site)).Distinct()
                    .Where(tile => tile != target && CanCritterLiveOn(index, tile) &&
                        !job.Workers.ContainsValue(tile))
                    .OrderBy(tile => WrappedManhattanDistance(_positions[index], GetPosition(tile)))
                    .ThenBy(tile => tile).FirstOrDefault(-1);
                if (alternative >= 0)
                {
                    job.Workers[id] = alternative;
                    _apeWorkerPaths.Remove(id);
                    _apeWorkerSearches.Remove(id);
                    _apeWorkerPathFailures.Remove(id);
                }
            }
        }
        return true;
    }

    private bool HasConstructionSiteTrafficPriority(int mover, int blocker) =>
        _species[mover] is CritterSpecies.ApeLumberjack &&
        _apeConstructionWorkers.TryGetValue(_critterIds[mover].Value, out var site) &&
        _apeConstructionJobs.TryGetValue(site, out var job) &&
        GetIndex(_positions[blocker]) == job.Site &&
        !IsCritterHeld(_critterIds[blocker]) && !IsCaughtInMegaSpiderWeb(blocker) &&
        !AreWarEnemies(mover, blocker) && !AreRivalApeFactions(mover, blocker);

    private int FindConstructionSiteShoveTile(int mover, int blocker, IReadOnlySet<GridPosition>? reserved) =>
        RoadNeighbors(GetIndex(_positions[blocker])).FirstOrDefault(tile =>
            _occupancy[tile] < 0 && reserved?.Contains(GetPosition(tile)) is not true &&
            CanCritterOccupyTile(blocker, tile) && CanTraderRecoverFromShove(blocker, tile), -1);
}
