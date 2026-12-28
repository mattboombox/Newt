namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int ApeMarketRecruitmentIntervalTicks = 30 * TicksPerSecond;
    internal const int ApeTraderRecruitmentFoodCost = 0;
    public const int ApeTraderRecruitmentWoodCost = 2;
    public const int ApeTraderRecruitmentWealthCost = 1;

    private bool CanPayTraderRecruitment(int village) =>
        _apeVillageWood.GetValueOrDefault(village) >= ApeTraderRecruitmentWoodCost &&
        _apeVillageWealth.GetValueOrDefault(village) >= ApeTraderRecruitmentWealthCost;

    private void PayTraderRecruitment(int village)
    {
        _apeVillageWood[village] -= ApeTraderRecruitmentWoodCost;
        AddApeVillageWealth(village, -ApeTraderRecruitmentWealthCost);
    }

    private (int Wood, int Wealth) VillageTraderRecruitmentDemand(int village)
    {
        var market = _apeAuxiliaryVillages.FirstOrDefault(pair => pair.Value == village &&
            _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Market, new(-1, -1)).Key;
        if (market < 0) return (0, 0);
        var trader = _traderJourneys.FirstOrDefault(pair => pair.Value.Market == market);
        var units = trader.Value is null ? 2 : GetTraderWarrior(new(trader.Key)) is null ? 1 : 0;
        return (units * ApeTraderRecruitmentWoodCost, units * ApeTraderRecruitmentWealthCost);
    }
    internal const int ApeTraderStallTicks = 30 * TicksPerSecond;
    internal const int ApeTraderRecoveryRetryTicks = 10 * TicksPerSecond;
    internal const int ApeTraderRecoverySteps = 5;

    private sealed class TraderJourney(int market, int origin, int destination, List<int> tiles)
    {
        public int Market = market;
        public int Origin = origin;
        public int Destination = destination;
        public List<int> Tiles = tiles;
        public int Step;
        public bool TradeCompleted;
        public int CarriedWealth;
        public long DeliveredWealth;
        public bool UsesLandTeleporters;
        public int FurthestStep;
        public long LastProgressTick;
        public long NextRecoveryTick;
        public int Recoveries;
        public long ValidatedRevision = -1;
    }

    private readonly Dictionary<int, TraderJourney> _traderJourneys = [];
    private readonly Dictionary<int, HashSet<int>> _traderSettlementLinks = [];
    private long _nextMarketConstructionTick;
    private bool _traderSeaTravelEnabled;
    private readonly HashSet<int> _navalTradeVillages = [];
    private long _traderSettlementRevision = -1;
    internal long TraderSettlementBuildCount { get; private set; }
    internal long TraderPathSearchCount { get; private set; }
    internal long TraderJourneyValidationCount { get; private set; }
    private sealed record TraderPathSearch(
        Dictionary<int, List<int>> Paths, List<int> Destinations);
    private readonly Dictionary<(int Start, int Village, bool NearestOnly), TraderPathSearch> _traderPathSearches = [];
    public long ApeTraderRecoveryCount { get; private set; }

    public int GetApeTraderRecoveryCount(CritterId trader) =>
        _traderJourneys.TryGetValue(trader.Value, out var journey) ? journey.Recoveries : 0;

    private void RecordTraderProgress(TraderJourney journey)
    {
        if (journey.Step <= journey.FurthestStep) return;
        journey.FurthestStep = journey.Step;
        journey.LastProgressTick = Tick;
        journey.NextRecoveryTick = Tick + ApeTraderStallTicks;
    }

    private bool TryRecoverStalledTrader(int index, TraderJourney journey,
        IReadOnlySet<GridPosition>? reserved)
    {
        if (Tick - journey.LastProgressTick < ApeTraderStallTicks || Tick < journey.NextRecoveryTick)
            return false;
        journey.NextRecoveryTick = Tick + ApeTraderRecoveryRetryTicks;
        var current = _positions[index];
        if (IsCaughtInMegaSpiderWeb(index) || reserved?.Contains(current) is true) return false;
        for (var step = journey.Step + 1;
             step < journey.Tiles.Count && step <= journey.Step + ApeTraderRecoverySteps; step++)
        {
            var tile = journey.Tiles[step];
            // Recovery can skip road or water congestion, but must visit the
            // harbor before crossing between travel modes.
            if (!CanTraverseTraderEdge(journey.Tiles[step - 1], tile) ||
                step > journey.Step + 1 && IsTraderWater(journey.Tiles[step - 1]) != IsTraderWater(tile))
                break;
            var position = GetPosition(tile);
            var form = IsTraderWater(tile) ? CritterSpecies.ApeTraderSailor : CritterSpecies.ApeTrader;
            if (step > journey.FurthestStep && _occupancy[tile] < 0 &&
                CanTraderWarriorFollow(index, tile) &&
                reserved?.Contains(position) is not true && CanLiveOn(form, tile) &&
                GetApeSettlerPathEstimate(GetIndex(current), tile) <= ApeTraderRecoverySteps)
            {
                SetTraderTravelForm(index, tile);
                MoveCritter(index, tile, position, activateTeleporter: false);
                journey.Step = step;
                RecordTraderProgress(journey);
                journey.Recoveries++;
                ApeTraderRecoveryCount++;
                return true;
            }
            if (IsTraderHarbor(tile)) break;
        }
        return false;
    }

    private bool IsTraderWater(int tile) => IsFishTile(tile) && !IsRoadTerrain(tile);
    private bool IsTraderHarbor(int tile) =>
        _apeStructures.GetValueOrDefault(tile) is ApeStructureKind.NavalDistrict && IsTraderWater(tile) &&
        _apeAuxiliaryVillages.TryGetValue(tile, out var village) && _navalTradeVillages.Contains(village);

    // Roads connect settlements. Within a settlement traders can walk between its
    // center, market and harbor; only a harbor permits changing between land and sea.
    private void RebuildTraderSettlementLinks()
    {
        var eligible = _apeAuxiliaryVillages.Where(pair =>
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.NavalDistrict &&
                IsTraderWater(pair.Key) && IsRoadVillage(pair.Value) &&
                GetApeVillageResidentCountByTile(pair.Value) >= 50)
            .Select(pair => pair.Value).ToHashSet();
        if (!_navalTradeVillages.SetEquals(eligible))
        {
            _navalTradeVillages.Clear();
            _navalTradeVillages.UnionWith(eligible);
            InvalidateTransportNetwork();
        }
        if (_traderSettlementRevision == _transportRevision)
            return;
        RefreshSettlementTransportRoads();
        _traderSettlementRevision = _transportRevision;
        TraderSettlementBuildCount++;
        _traderSettlementLinks.Clear();
        _traderSeaTravelEnabled = _apeAuxiliaryVillages
            .Where(pair => IsTraderHarbor(pair.Key) && IsRoadVillage(pair.Value))
            .Select(pair => pair.Value).Distinct().Take(2).Count() == 2;
        foreach (var (harbor, shore) in _harborRoadAccess)
        {
            if (!IsTraderHarbor(harbor) || !IsRoadTerrain(shore)) continue;
            if (!_traderSettlementLinks.TryGetValue(harbor, out var waterLinks)) _traderSettlementLinks[harbor] = waterLinks = [];
            if (!_traderSettlementLinks.TryGetValue(shore, out var landLinks)) _traderSettlementLinks[shore] = landLinks = [];
            waterLinks.Add(shore);
            landLinks.Add(harbor);
        }
    }

    private bool CanTraverseTraderEdge(int from, int to)
    {
        if (IsLandTeleportHop(from, to)) return true;
        if (!_traderSeaTravelEnabled && (IsTraderWater(from) || IsTraderWater(to)))
            return false;
        if (_traderSettlementLinks.TryGetValue(from, out var districtLinks) && districtLinks.Contains(to))
            return (IsRoadTerrain(from) || IsTraderHarbor(from)) &&
                (IsRoadTerrain(to) || IsTraderHarbor(to));
        if (IsTraderWater(from) && IsTraderWater(to))
            return WaterTravelNeighbors(from).Contains(to);
        return IsRoadTerrain(from) && IsRoadTerrain(to) &&
            _roadLinks.TryGetValue(from, out var roadLinks) && roadLinks.Contains(to);
    }

    private IEnumerable<int> TraderNeighbors(int tile)
    {
        var neighbors = new HashSet<int>();
        neighbors.UnionWith(LandTeleporterDestinations(tile));
        if (_traderSettlementLinks.TryGetValue(tile, out var districts))
            neighbors.UnionWith(districts);
        if (_roadLinks.TryGetValue(tile, out var roads))
            neighbors.UnionWith(roads);
        if (IsTraderWater(tile))
            neighbors.UnionWith(WaterTravelNeighbors(tile).Where(IsTraderWater));
        return neighbors.Where(next => CanTraverseTraderEdge(tile, next)).Order();
    }

    private List<int>? FindTraderPath(int start, int currentVillage, int previousVillage = -1, bool random = true)
    {
        RebuildTraderSettlementLinks();
        var key = (start, currentVillage, !random);
        if (!_traderPathSearches.TryGetValue(key, out var search))
        {
            TraderPathSearchCount++;
            var previous = new Dictionary<int, int> { [start] = -1 };
            var costs = new Dictionary<int, double> { [start] = 0 };
            var pending = new PriorityQueue<int, (double Cost, int Tile)>();
            var destinations = new List<int>();
            pending.Enqueue(start, (0, start));
            while (pending.TryDequeue(out var current, out var priority))
            {
                if (priority.Cost > costs[current])
                    continue;
                var destinationVillage = _apeAuxiliaryVillages.GetValueOrDefault(current, -1);
                if (_apeStructures.GetValueOrDefault(current) is ApeStructureKind.Market &&
                    destinationVillage != currentVillage && IsRoadVillage(destinationVillage))
                {
                    var destination = destinationVillage;
                    if (!destinations.Contains(destination)) destinations.Add(destination);
                    if (!random)
                        break;
                }
                foreach (var next in TraderNeighbors(current))
                {
                    var cost = costs[current] + TraderEdgeCost(current, next);
                    if (costs.TryGetValue(next, out var best) && cost >= best)
                        continue;
                    costs[next] = cost;
                    previous[next] = current;
                    pending.Enqueue(next, (cost, next));
                }
            }
            var paths = new Dictionary<int, List<int>>();
            foreach (var village in destinations)
            {
                var endTile = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                        _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Market &&
                        costs.ContainsKey(pair.Key)).Select(pair => pair.Key).Min();
                var route = new List<int>();
                for (var tile = endTile; tile >= 0; tile = previous[tile])
                    route.Add(tile);
                route.Reverse();
                paths[village] = route;
            }
            // Retain routes, not the potentially ocean-sized search workspace. Bound
            // the number of origins retained when many settlements share the sea.
            if (_traderPathSearches.Count >= 32)
                _traderPathSearches.Clear();
            search = new TraderPathSearch(paths, destinations);
            _traderPathSearches[key] = search;
        }
        // Copy the candidates so choosing a destination never changes the cached search.
        var candidates = search.Destinations.ToList();
        if (candidates.Count == 0)
            return null;
        if (candidates.Count > 1)
            candidates.Remove(previousVillage);
        var end = candidates[random ? NextInt(candidates.Count) : 0];
        // Journeys own their lists; movement must never mutate cached routes.
        return CanonicalizeTraderSeaLegs(search.Paths[end]);
    }

    private int TraderDestinationVillage(List<int> path) =>
        _apeAuxiliaryVillages.GetValueOrDefault(path[^1], path[^1]);

    private double TraderEdgeCost(int from, int to)
    {
        if (!IsTraderWater(from) || !IsTraderWater(to))
            return 1;
        var origin = GetPosition(from);
        var destination = GetPosition(to);
        // Diagonals cover more distance, including across the world's horizontal seam.
        // A finite depth penalty permits necessary crossings without huge coastal detours.
        var distance = origin.X != destination.X && origin.Y != destination.Y ? Math.Sqrt(2) : 1;
        return distance * (GetTerrain(destination) is Terrain.DeepOcean ? 2 : 1);
    }

    public bool CanBuildApeMarket(GridPosition village)
    {
        var tile = GetIndex(village);
        return IsRoadVillage(tile) && !HasApeStructure(tile, ApeStructureKind.Market) &&
            (GetApeVillageResidentCountByTile(tile) >= ApeTradePopulationThreshold ||
             _apeBuildingRebuilds.TryGetValue((tile, ApeStructureKind.Market), out var pending) &&
                pending.VillageId == _apeVillageIds.GetValueOrDefault(tile));
    }

    public int GetApeMarketTraderCount(GridPosition market) =>
        _traderJourneys.Count(pair => pair.Value.Market == GetIndex(market) &&
            _critterIndicesById.ContainsKey(pair.Key));

    public GridPosition? GetApeTraderMarket(CritterId trader) =>
        _traderJourneys.TryGetValue(trader.Value, out var journey) ? GetPosition(journey.Market) : null;

    public int GetApeTraderCarriedWealth(CritterId trader) =>
        _traderJourneys.TryGetValue(trader.Value, out var journey) ? journey.CarriedWealth : 0;

    public long GetApeTraderDeliveredWealth(CritterId trader) =>
        _traderJourneys.TryGetValue(trader.Value, out var journey) ? journey.DeliveredWealth : 0;

    public GridPosition? GetApeTraderDestination(CritterId trader) =>
        _traderJourneys.TryGetValue(trader.Value, out var journey) ? GetPosition(journey.Tiles[^1]) : null;

    internal void AdvanceApeTraders()
    {
        if (!LifeEnabled)
            return;
        foreach (var village in _apeStructures.Keys.Where(IsRoadVillage).Where(village =>
            !HasApeStructure(village, ApeStructureKind.Market) &&
            GetApeVillageResidentCountByTile(village) >= ApeTradePopulationThreshold).ToArray())
            EnsureVillageMarket(village);
        RebuildTraderSettlementLinks();
        foreach (var (id, journey) in _traderJourneys.ToArray())
        {
            if (IsCritterHeld(new CritterId(id))) continue;
            if (!_critterIndicesById.TryGetValue(id, out var index))
            {
                _traderJourneys.Remove(id);
                continue;
            }
            if (_apeStructures.GetValueOrDefault(journey.Market) is not ApeStructureKind.Market ||
                !IsRoadVillage(journey.Destination) ||
                _apeStructures.GetValueOrDefault(journey.Tiles[^1]) is not ApeStructureKind.Market ||
                _apeAuxiliaryVillages.GetValueOrDefault(journey.Tiles[^1], -1) != journey.Destination)
                RemoveCritterAtIndex(index);
            else
            {
                if (journey.ValidatedRevision != _transportRevision && !IsTraderJourneyValid(journey))
                {
                    if (!journey.UsesLandTeleporters)
                    {
                        RemoveCritterAtIndex(index);
                        continue;
                    }
                    var current = GetIndex(_positions[index]);
                    var origin = _apeStructures.GetValueOrDefault(current) is ApeStructureKind.Market &&
                        _apeAuxiliaryVillages.TryGetValue(current, out var currentVillage) ? currentVillage : journey.Origin;
                    var path = FindTraderPath(current, origin);
                    if (path is null) continue; // Wait for a usable route without losing the trader or cargo.
                    journey.Origin = origin;
                    journey.Tiles = path;
                    journey.Destination = TraderDestinationVillage(path);
                    journey.Step = journey.FurthestStep = 0;
                    journey.TradeCompleted = false;
                    journey.UsesLandTeleporters = PathUsesLandTeleporters(path);
                    journey.LastProgressTick = Tick;
                }
                journey.ValidatedRevision = _transportRevision;
                EnsureTraderWarrior(index);
                if (Tick % TicksPerSecond == 0) FeedTraderWarriorAtSettlement(index);
            }
        }

        if (Tick >= _nextMarketConstructionTick)
        {
            _nextMarketConstructionTick = Tick + ApeMarketRecruitmentIntervalTicks;
            foreach (var village in _apeStructures.Keys.Where(IsRoadVillage).ToArray())
                EnsureVillageMarket(village);
            RebuildTraderSettlementLinks();
        }
        foreach (var market in _apeStructures.Where(p => p.Value is ApeStructureKind.Market).Select(p => p.Key).ToArray())
        {
            if (Tick < _apeStructureNextActionTicks.GetValueOrDefault(market))
                continue;
            _apeStructureNextActionTicks[market] = Tick + ApeMarketRecruitmentIntervalTicks;
            TryRecruitApeMarketTrader(market);
        }
    }

    private bool IsTraderJourneyValid(TraderJourney journey)
    {
        TraderJourneyValidationCount++;
        for (var step = journey.Step; step + 1 < journey.Tiles.Count; step++)
            if (!CanTraverseTraderEdge(journey.Tiles[step], journey.Tiles[step + 1]))
                return false;
        return true;
    }

    internal bool TryRecruitApeMarketTrader(int market)
    {
        if (!LifeEnabled || _apeStructures.GetValueOrDefault(market) is not ApeStructureKind.Market ||
            !_apeAuxiliaryVillages.TryGetValue(market, out var village) || !IsRoadVillage(village) ||
            !SettlementRecruitmentEnabled(village,SettlementRecruitKind.Trader) ||
            QueuedSettlementTraining(village,SettlementRecruitKind.Trader)>0 &&
                _traderJourneys.Count(pair=>_apeAuxiliaryVillages.GetValueOrDefault(pair.Value.Market,-1)==village && _critterIndicesById.ContainsKey(pair.Key))+
                    QueuedSettlementTraining(village,SettlementRecruitKind.Trader)>=GetApeStructureCount(village,ApeStructureKind.Market) ||
            GetApeMarketTraderCount(GetPosition(market)) >= 1 ||
            !CanPayTraderRecruitment(village) ||
            _apeVillageFood.GetValueOrDefault(village) < ApeTraderRecruitmentFoodCost)
            return false;
        RebuildTraderSettlementLinks();
        var path = FindTraderPath(market, village);
        if (path is null)
            return false;
        var spawnStep = _occupancy[market] < 0 ? 0 :
            path.Count > 1 && _occupancy[path[1]] < 0 && !IsTraderWater(path[1]) ? 1 : -1;
        if (spawnStep < 0) return false;
        var id = AddCritter(CritterSpecies.ApeTrader, GetPosition(path[spawnStep]));
        var index = _critterIndicesById[id.Value];
        _apeVillageFood[village] -= ApeTraderRecruitmentFoodCost;
        PayTraderRecruitment(village);
        _traderJourneys[id.Value] = new(market, village, TraderDestinationVillage(path), path)
        {
            UsesLandTeleporters = PathUsesLandTeleporters(path),
            Step = spawnStep,
            FurthestStep = spawnStep,
            LastProgressTick = Tick,
            NextRecoveryTick = Tick + ApeTraderStallTicks,
        };
        EnsureTraderWarrior(index);
        return true;
    }

    internal void MoveApeTrader(CritterId id)
    {
        if (_critterIndicesById.TryGetValue(id.Value, out var index))
            TryMoveApeTrader(index, null);
    }

    private void TryRejoinTraderRoute(int index, TraderJourney journey, IReadOnlySet<GridPosition>? reservedPrey)
    {
        var current = GetIndex(_positions[index]);
        // A shove is a sidestep, not a lost route. Prefer the next route tile so
        // opposing traders can pass, then fall back to the tile we were pushed from.
        for (var step = Math.Min(journey.Step + 1, journey.Tiles.Count - 1); step >= journey.Step; step--)
        {
            var tile = journey.Tiles[step];
            var position = GetPosition(tile);
            if (!RoadNeighbors(current).Contains(tile) ||
                !CanLiveOn(_species[index], tile) ||
                IsTraderWater(tile) != (_species[index] is CritterSpecies.ApeTraderSailor) ||
                reservedPrey?.Contains(position) is true)
                continue;
            var blocker = _occupancy[tile];
            // Wait for another trader to pass rather than shoving it back and forth.
            if (blocker >= 0 && _species[blocker] is (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor))
                continue;
            if (!CanEnterOrShoveMovementBlocker(index, tile, reservedPrey) &&
                !TrySwapPastMovementBlocker(index, tile, reservedPrey))
                continue;
            if (GetIndex(_positions[index]) != tile)
                MoveCritter(index, tile, position, activateTeleporter: false);
            journey.Step = step;
            return;
        }

        // Repeated shoves can leave a trader more than one tile from its route.
        // Search a bounded local area for an empty recovery path, keeping the
        // current travel form so recovery cannot board away from a harbor.
        var parents = new Dictionary<int, int> { [current] = -1 };
        var pending = new Queue<int>();
        pending.Enqueue(current);
        while (pending.TryDequeue(out var tile) && parents.Count <= 256)
        {
            foreach (var next in RoadNeighbors(tile))
            {
                if (parents.ContainsKey(next) || _occupancy[next] >= 0 ||
                    reservedPrey?.Contains(GetPosition(next)) is true ||
                    !CanLiveOn(_species[index], next) ||
                    IsTraderWater(next) != (_species[index] is CritterSpecies.ApeTraderSailor))
                    continue;
                parents[next] = tile;
                var step = next == journey.Tiles[journey.Step] ? journey.Step :
                    journey.Step + 1 < journey.Tiles.Count && next == journey.Tiles[journey.Step + 1]
                        ? journey.Step + 1 : -1;
                if (step >= 0)
                {
                    var move = next;
                    while (parents[move] != current)
                        move = parents[move];
                    MoveCritter(index, move, GetPosition(move), activateTeleporter: false);
                    if (move == next)
                        journey.Step = step;
                    return;
                }
                pending.Enqueue(next);
            }
        }
    }

    private bool CanTraderRecoverFromShove(int index, int tile)
    {
        if (!_traderJourneys.TryGetValue(_critterIds[index].Value, out var journey))
            return true;
        return RoadNeighbors(tile).Any(next =>
            (next == journey.Tiles[journey.Step] ||
                journey.Step + 1 < journey.Tiles.Count && next == journey.Tiles[journey.Step + 1]) &&
            CanLiveOn(_species[index], next) && IsTraderWater(next) == IsTraderWater(tile));
    }
    private bool TryPassTrader(int index, TraderJourney journey, int next, IReadOnlySet<GridPosition>? reservedPrey)
    {
        var other = _occupancy[next];
        var current = GetIndex(_positions[index]);
        if (other < 0 || _species[other] is not (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor) ||
            !_traderJourneys.TryGetValue(_critterIds[other].Value, out var otherJourney) ||
            IsCaughtInMegaSpiderWeb(other) || reservedPrey?.Contains(_positions[index]) is true ||
            !CanTraverseTraderEdge(next, current))
            return false;
        var otherStep = otherJourney.Step;
        if (otherStep + 1 < otherJourney.Tiles.Count && otherJourney.Tiles[otherStep + 1] == current)
            otherStep++;
        else if (otherJourney.Tiles[otherStep] != current)
            return false;

        // Exchange occupied tiles atomically. This also lets a previously shoved
        // trader reclaim its route without trapping both traders in a narrow channel.
        var origin = _positions[index];
        var destination = _positions[other];
        _positions[index] = destination;
        _positions[other] = origin;
        _occupancy[next] = index;
        _occupancy[current] = other;
        journey.Step++;
        otherJourney.Step = otherStep;
        RecordTraderProgress(journey);
        RecordTraderProgress(otherJourney);
        SetTraderTravelForm(index, next);
        SetTraderTravelForm(other, current);
        _nextMovementTicks[other] = Math.Max(_nextMovementTicks[other], Tick + GetMovementIntervalTicks(_species[other]));
        TriggerWolfDenNear(origin, destination, _species[index]);
        TriggerWolfDenNear(destination, origin, _species[other]);
        return true;
    }

    private void SetTraderTravelForm(int index, int tile)
    {
        var form = IsTraderWater(tile) ? CritterSpecies.ApeTraderSailor : CritterSpecies.ApeTrader;
        if (_species[index] == form)
            return;
        _speciesCounts[(int)_species[index]]--;
        _species[index] = form;
        _speciesCounts[(int)form]++;
        RecordCritterExistence(_critterIds[index], form);
    }
    private GridPosition? TryMoveApeTrader(int index, IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (IsCritterHeld(_critterIds[index])) return null;
        if (!_traderJourneys.TryGetValue(_critterIds[index].Value, out var journey))
            return null;
        TryMoveApeTraderNormally(index, reservedPrey);
        RecordTraderProgress(journey);
        TryRecoverStalledTrader(index, journey, reservedPrey);
        if (journey.Step == journey.Tiles.Count - 1 && GetIndex(_positions[index]) == journey.Tiles[^1])
            CompleteApeTrade(journey);
        return null;
    }

    private GridPosition? TryMoveApeTraderNormally(int index, IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (!_traderJourneys.TryGetValue(_critterIds[index].Value, out var journey))
            return null;
        if (GetIndex(_positions[index]) != journey.Tiles[journey.Step])
        {
            TryRejoinTraderRoute(index, journey, reservedPrey);
            return null;
        }
        if (journey.Step == journey.Tiles.Count - 1)
        {
            CompleteApeTrade(journey);
            RebuildTraderSettlementLinks();
            var path = FindTraderPath(journey.Tiles[^1], journey.Destination, journey.Origin);
            if (path is null)
                return null;
            journey.Origin = journey.Destination;
            journey.Destination = TraderDestinationVillage(path);
            journey.Tiles = path;
            journey.UsesLandTeleporters = PathUsesLandTeleporters(path);
            journey.Step = 0;
            journey.TradeCompleted = false;
            journey.FurthestStep = 0;
            journey.LastProgressTick = Tick;
            journey.NextRecoveryTick = Tick + ApeTraderStallTicks;
        }
        var next = journey.Tiles[journey.Step + 1];
        if (IsLandTeleportHop(journey.Tiles[journey.Step], next))
        {
            if (TryRoutedTeleport(index, next, reservedPrey)) journey.Step++;
            return null;
        }
        if (!CanTraderWarriorFollow(index, next)) return null;
        if (reservedPrey?.Contains(GetPosition(next)) is true ||
            !CanTraverseTraderEdge(journey.Tiles[journey.Step], next))
            return null;
        if (TryPassTrader(index, journey, next, reservedPrey))
            return null;
        // Change only the form and species count: identity, energy and metabolism
        // schedule survive boarding. General evolution resets too much state here.
        var form = IsTraderWater(next) ? CritterSpecies.ApeTraderSailor : CritterSpecies.ApeTrader;
        var oldForm = _species[index];
        _species[index] = form;
        if (!CanEnterOrShoveMovementBlocker(index, next, reservedPrey) &&
            !TrySwapPastMovementBlocker(index, next, reservedPrey))
        {
            _species[index] = oldForm;
            return null;
        }
        if (form != oldForm)
        {
            _speciesCounts[(int)oldForm]--;
            _speciesCounts[(int)form]++;
            RecordCritterExistence(_critterIds[index], form);
        }
        if (GetIndex(_positions[index]) != next)
            MoveCritter(index, next, GetPosition(next), activateTeleporter: false);
        journey.Step++;

        return null;
    }
}
