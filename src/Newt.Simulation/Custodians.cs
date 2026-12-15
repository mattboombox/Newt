namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, (int Step, int Portal, int NextPortalVisit, int NexusArm)> _custodianPatrols = [];
    private readonly Dictionary<int, (int Goal, bool StopAdjacent, int Current, Queue<int> Steps)> _nexusCustodianRoutes = [];
    private readonly Dictionary<int, long> _custodianCreatedTicks = [];
    private readonly HashSet<int> _destroyedTeleporterTiles = [];
    private int[]? _nexusArmTeleporters;
    public const long CustodianAncientAgeTicks = 100L * SeasonSystem.TicksPerYear;
    public const int CustodianRecruitmentIntervalTicks = 60 * TicksPerSecond;
    private const int CustodianPortalPatrolSteps = 15 * 60 / 5;
    private readonly List<GridPosition> _custodianFabricators = [];
    public IReadOnlyList<GridPosition> CustodianFabricators => _custodianFabricators;
    public int CustodianCapacity => 5 * _custodianFabricators.Count;
    public GridPosition? CustodianFabricator => _custodianFabricators.Count > 0 ? _custodianFabricators[0] : null;
    public bool IsCustodianFabricator(GridPosition position) => _custodianFabricators.Contains(position);

    private bool IsAncientCustodian(int index) =>
        _species[index] is CritterSpecies.Custodian &&
        (_custodianAppearanceOverrides.TryGetValue(_critterIds[index].Value,out var selected)?selected:
            _custodianCreatedTicks.TryGetValue(_critterIds[index].Value, out var created) && Tick-created>=CustodianAncientAgeTicks);

    internal void SeedRingWorldCustodians()
    {
        if (!IsRingHabitat || CustodianFabricator is not null)
            return;
        var fabricatorCount = Math.Max(1, Width / WorldPreset.Ring.Width);
        // Spread stationary fabricators along the engineered north wall.
        for (var fabricator = 0; fabricator < fabricatorCount; fabricator++)
        for (var offset = 0; offset < Width; offset++)
        {
            var position = new GridPosition(Mod(Width * (fabricator * 2 + 1) / (fabricatorCount * 2) + offset, Width), 0);
            if (_terrain[GetIndex(position)] is Terrain.MegaWall && !IsCustodianFabricator(position))
            {
                _custodianFabricators.Add(position);
                break;
            }
        }
        SeedInitialCustodians();
    }

    internal void SeedNexusCustodians(bool mega)
    {
        if (Body is not WorldBody.Nexus || CustodianFabricator is not null) return;
        foreach (var arm in mega ? new[] { 0, NexusLayout.ArmCount / 2 } : new[] { 0 })
        {
            // Place the fabricator on the Mega Wall at this arm's rounded tip.
            for (var step = 0; step < 20; step++)
            {
                var position = NexusLayout.ArmPosition(this, arm, 1f - step / NexusLayout.Radius(this));
                if (NexusLayout.Contains(this, position) && _terrain[GetIndex(position)] is Terrain.MegaWall)
                {
                    _custodianFabricators.Add(position);
                    break;
                }
            }
        }
        SeedInitialCustodians();
    }

    internal void SeedNexusTeleporters()
    {
        if (_nexusArmTeleporters is not null)
            return;

        _nexusArmTeleporters = Enumerable.Repeat(-1, NexusLayout.ArmCount).ToArray();
        RestoreNexusArmTeleporters();
    }

    private void RestoreNexusArmTeleporters()
    {
        if (_nexusArmTeleporters is not { } armTeleporters)
            return;

        for (var arm = 0; arm < armTeleporters.Length; arm++)
        {
            var previous = armTeleporters[arm];
            if (previous >= 0 && _teleporters.Contains(previous))
                continue;

            var preferred = NexusLayout.ArmPosition(this, arm);
            if (previous >= 0 && TryPlaceTeleporter(GetPosition(previous)))
                continue;

            var replacement = CanPlaceTeleporter(preferred, GetIndex(preferred))
                ? preferred : FindNexusArmTeleporterSite(arm, preferred);
            if (replacement is { } site && TryPlaceTeleporter(site))
            {
                _destroyedTeleporterTiles.Remove(previous);
                armTeleporters[arm] = GetIndex(site);
            }
        }
    }

    private GridPosition? FindNexusArmTeleporterSite(int arm, GridPosition preferred)
    {
        var center = NexusLayout.Center(this);
        var branchStart = NexusLayout.Radius(this) * 0.5f;
        GridPosition? best = null;
        var bestDistance = int.MaxValue;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var distance = Math.Max(Math.Abs(x - preferred.X), Math.Abs(y - preferred.Y));
                var dx = x - center.X;
                var dy = y - center.Y;
                var site = new GridPosition(x, y);
                if (distance >= bestDistance || dx * dx + dy * dy < branchStart * branchStart ||
                    !CanPlaceTeleporter(site, GetIndex(site)) || !NexusLayout.Contains(this, site) ||
                    NexusLayout.ArmIndex(this, site) != arm)
                    continue;

                best = site;
                bestDistance = distance;
            }
        }
        return best;
    }

    private void SeedInitialCustodians()
    {
        if (CustodianFabricator is null)
            return;
        var fabricatorCount = _custodianFabricators.Count;
        // Three old drones are already patrolling the ring before the fabricator starts.
        for (var drone = 0; drone < 3 * fabricatorCount; drone++)
        {
            var start = new GridPosition(drone * Width / (3 * fabricatorCount), Height / 2);
            for (var offset = 0; offset < Width * Height; offset++)
            {
                var tile = (GetIndex(start) + offset) % (Width * Height);
                if (_occupancy[tile] >= 0 || _teleporters.Contains(tile) ||
                    IsCustodianFabricator(GetPosition(tile)))
                    continue;
                if (!TryAddCritter(CritterSpecies.Custodian, GetPosition(tile)))
                    continue;
                var original = _critterIds[_occupancy[tile]];
                _custodianCreatedTicks[original.Value] = Tick - CustodianAncientAgeTicks;
                break;
            }
        }
        // The remaining two launch at the fabricator with modern chassis.
        foreach (var fabricator in _custodianFabricators)
            for (var drone = 0; drone < 2; drone++)
                RecruitCustodianAt(fabricator);
    }

    private CritterId? RecruitCustodian()
    {
        if (!LifeEnabled || CustodianFabricator is not { } fabricator)
            return null;
        return RecruitCustodianAt(fabricator);
    }

    private CritterId? RecruitCustodianAt(GridPosition fabricator)
    {
        if (!LifeEnabled)
            return null;
        for (var radius = 1; radius <= 2; radius++)
        {
            for (var dy = -radius; dy <= radius; dy++)
            for (var dx = -radius; dx <= radius; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    continue;
                var position = OffsetTile(fabricator, new(dx, dy));
                if (!Contains(position) || IsCustodianFabricator(position) ||
                    Body is WorldBody.Nexus && !NexusLayout.Contains(this, position))
                    continue;
                var tile = GetIndex(position);
                if (_occupancy[tile] < 0 && !_teleporters.Contains(tile))
                    return AddCritter(CritterSpecies.Custodian, position);
            }
        }
        return null;
    }

    internal void AdvanceCustodianFabricator()
    {
        if (Tick % CustodianRecruitmentIntervalTicks != 0)
            return;
        foreach (var fabricator in _custodianFabricators)
            if (GetCritterCount(CritterSpecies.Custodian) < CustodianCapacity)
                RecruitCustodianAt(fabricator);
        RestoreNexusArmTeleporters();
    }

    private bool IsCustodianTarget(int index) =>
        IsLichUndead(_species[index]) ||
        (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog or CritterSpecies.Wolf) && GetPlague(index) is not PlagueKind.None;

    private GridPosition? TryMoveCustodian(int index, IReadOnlySet<GridPosition>? reservedPrey)
    {
        var maximumEnergy = CritterNutritions.Get(CritterSpecies.Custodian).MaximumEnergy;
        if (_energy[index] * 4 <= maximumEnergy && _custodianFabricators.Count > 0)
        {
            var fabricator = _custodianFabricators.OrderBy(position =>
                WrappedManhattanDistance(_positions[index], position)).First();
            _preyTargets[index] = -1;
            var damagedPosition = _positions[index];
            if (WrappedManhattanDistance(damagedPosition, fabricator) <= 1)
            {
                _energy[index] = maximumEnergy;
                return null;
            }
            if (Body is WorldBody.Nexus or WorldBody.Planetoid)
            {
                if (NextNexusCustodianStep(index, fabricator, stopAdjacent: true, reservedPrey) is { } next)
                    MoveCritter(index, GetIndex(next), next, activateTeleporter: false);
                return null;
            }
            GridPosition? repairStep = null;
            var bestDistance = int.MaxValue;
            foreach (var direction in MovementDirections)
            {
                var candidate = OffsetTile(damagedPosition, direction);
                if (!Contains(candidate) || !CanLiveOn(CritterSpecies.Custodian, GetIndex(candidate)) || _occupancy[GetIndex(candidate)] >= 0 ||
                    reservedPrey?.Contains(candidate) is true)
                    continue;
                var distance = WrappedManhattanDistance(candidate, fabricator);
                if (distance < bestDistance)
                {
                    repairStep = candidate;
                    bestDistance = distance;
                }
            }
            if (repairStep is { } step)
                MoveCritter(index, GetIndex(step), step, activateTeleporter: false);
            return null;
        }
        var target = FindHunterPrey(index, CritterSpecies.Custodian, 8, reservedPrey);
        if (target is not null)
            return TryMoveHunter(index, 8, reservedPrey, huntWhenFull: true, preferredTarget: target);

        _preyTargets[index] = -1;
        var id = _critterIds[index].Value;
        var state = _custodianPatrols.GetValueOrDefault(id,
            (Step: 0, Portal: -1, NextPortalVisit: CustodianPortalPatrolSteps, NexusArm: -1));
        if (state.Portal >= 0 && (!_teleporters.Contains(state.Portal) ||
            _occupancy[state.Portal] >= 0 && _occupancy[state.Portal] != index))
            state.Portal = -1;

        var current = _positions[index];
        GridPosition? repairSite = null;
        var repairDistance = int.MaxValue;
        foreach (var tile in _destroyedTeleporterTiles.OrderBy(tile => tile))
        {
            // Keep damaged locations queued while disaster cover or buildings block repairs.
            if (!CanPlaceTeleporter(GetPosition(tile), tile))
                continue;
            var distance = WrappedManhattanDistance(current, GetPosition(tile));
            if (distance < repairDistance)
            {
                repairDistance = distance;
                repairSite = GetPosition(tile);
            }
        }
        if (repairSite is { } site && repairDistance <= 1 && TryPlaceTeleporter(site))
        {
            state.Step++;
            _custodianPatrols[id] = state;
            return null;
        }
        // Portal trips have a short, staggered cadence independent of ring width.
        // Keep the destination until arrival, choosing the nearest open portal.
        if (state.Portal < 0 && state.Step >= state.NextPortalVisit)
        {
            var nearestDistance = int.MaxValue;
            foreach (var tile in _teleporters.OrderBy(tile => tile))
            {
                if (_occupancy[tile] >= 0 && _occupancy[tile] != index)
                    continue;
                var distance = WrappedManhattanDistance(current, GetPosition(tile));
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    state.Portal = tile;
                }
            }
        }
        if (repairSite is null && state.Portal == GetIndex(current) && TryActivateTeleporterAt(current))
        {
            state.Portal = -1;
            state.NextPortalVisit = state.Step + CustodianPortalPatrolSteps;
            state.Step++;
            _custodianPatrols[id] = state;
            return null;
        }
        var east = id % 2 == 0 ? 1 : -1;
        if (Body is WorldBody.Nexus)
        {
            var patrolGoal = repairSite is null && state.Portal < 0;
            if (state.NexusArm < 0)
                state.NexusArm = NexusLayout.ArmIndex(this, current);
            var waypoint = NexusLayout.ArmPosition(this, state.NexusArm, 0.65f);
            if (patrolGoal && WrappedManhattanDistance(current, waypoint) <= 1)
            {
                state.NexusArm = Mod(state.NexusArm + east, NexusLayout.ArmCount);
                waypoint = NexusLayout.ArmPosition(this, state.NexusArm, 0.65f);
            }

            var nexusGoal = repairSite ?? (state.Portal >= 0 ? GetPosition(state.Portal) : waypoint);
            if (NextNexusCustodianStep(index, nexusGoal, stopAdjacent: repairSite is not null || patrolGoal,
                reservedPrey) is { } next)
            {
                MoveCritter(index, GetIndex(next), next);
                if (GetIndex(next) == state.Portal && _positions[index] != next)
                {
                    state.Portal = -1;
                    state.NextPortalVisit = state.Step + CustodianPortalPatrolSteps;
                }
            }
            else if (patrolGoal)
                state.NexusArm = Mod(state.NexusArm + east, NexusLayout.ArmCount);
            state.Step++;
            _custodianPatrols[id] = state;
            return null;
        }

        var phase = 2 * Math.PI * (state.Step / (double)Math.Max(16, Width) + id / 5.0);
        var arcY = (int)Math.Round((Height - 1) * (0.5 + 0.4 * Math.Sin(phase)));
        var goal = repairSite ?? (state.Portal >= 0 ? GetPosition(state.Portal) :
            new GridPosition(Mod(current.X + east, Width), arcY));

        if (Body == WorldBody.Planetoid)
        {
            if (NextNexusCustodianStep(index, goal, repairSite is not null, reservedPrey) is { } step)
            {
                MoveCritter(index, GetIndex(step), step);
                if (GetIndex(step) == state.Portal && _positions[index] != step)
                {
                    state.Portal = -1;
                    state.NextPortalVisit = state.Step + CustodianPortalPatrolSteps;
                }
            }
            state.Step++;
            _custodianPatrols[id] = state;
            return null;
        }

        GridPosition? best = null;
        var bestScore = int.MaxValue;
        foreach (var direction in MovementDirections)
        {
            var candidate = OffsetTile(current, direction);
            if (candidate.Y < 0 || candidate.Y >= Height ||
                !CanLiveOn(CritterSpecies.Custodian, GetIndex(candidate)) ||
                candidate == repairSite ||
                _occupancy[GetIndex(candidate)] >= 0 || reservedPrey?.Contains(candidate) is true)
                continue;
            var score = WrappedManhattanDistance(candidate, goal);
            if (score < bestScore)
            {
                best = candidate;
                bestScore = score;
            }
        }
        if (best is { } destination)
        {
            var enteringPortal = GetIndex(destination) == state.Portal;
            MoveCritter(index, GetIndex(destination), destination);
            if (enteringPortal && _positions[index] != destination)
            {
                state.Portal = -1;
                state.NextPortalVisit = state.Step + CustodianPortalPatrolSteps;
            }
        }
        state.Step++;
        _custodianPatrols[id] = state;
        return null;
    }

    private GridPosition? NextNexusCustodianStep(int index, GridPosition goal, bool stopAdjacent,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var id = _critterIds[index].Value;
        var current = GetIndex(_positions[index]);
        var target = GetIndex(goal);
        if (!_nexusCustodianRoutes.TryGetValue(id, out var route) || route.Goal != target ||
            route.StopAdjacent != stopAdjacent || route.Current != current ||
            !route.Steps.TryPeek(out var next) || !ArePathNeighbors(current, next) || IsBlocked(next))
        {
            var steps = FindApeSettlerPath(index, current, target, reservedPrey: reservedPrey,
                pathSpecies: CritterSpecies.Custodian, stopAdjacent: stopAdjacent);
            if (steps is null || !steps.TryPeek(out next))
            {
                _nexusCustodianRoutes.Remove(id);
                return null;
            }
            route = (target, stopAdjacent, current, steps);
        }

        route.Current = route.Steps.Dequeue();
        _nexusCustodianRoutes[id] = route;
        return GetPosition(route.Current);

        bool IsBlocked(int tile) => _occupancy[tile] >= 0 || reservedPrey?.Contains(GetPosition(tile)) is true;
    }
}
