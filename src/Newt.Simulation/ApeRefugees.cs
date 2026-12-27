namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int ApeRefugeeScatterTicks = 30 * TicksPerSecond;
    private readonly Dictionary<int, (GridPosition Origin, GridPosition Direction, long Until)> _apeRefugees = [];

    private bool IsScatteringApeRefugee(int id) =>
        _apeRefugees.TryGetValue(id, out var refugee) && Tick < refugee.Until;

    private Dictionary<int, int> PrepareApeRefugeeSettlers(int village, IReadOnlyList<int> displaced)
    {
        var candidates = displaced.Where(id => _critterIndicesById.TryGetValue(id, out var index) &&
            (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor))
            .ToList();
        var food = _apeVillageFood.GetValueOrDefault(village);
        var count = Math.Min(Math.Max(1, candidates.Count / 10), food / ApeSettlerFoodCost);
        count = Math.Min(count, candidates.Count);
        var settlers = new Dictionary<int, int>();
        for (var i = 0; i < count; i++)
        {
            var choice = NextInt(candidates.Count);
            var id = candidates[choice];
            candidates.RemoveAt(choice);
            RememberApeColonistTechnologies(id, village);
            // Funding is reserved even if geography temporarily blocks a site.
            // After scattering, the ordinary settler search can retry that journey.
            settlers[id] = FindDistantApeVillageSite(village);
        }
        _apeVillageFood[village] = food - settlers.Count * ApeSettlerFoodCost;
        return settlers;
    }

    private void BeginApeRefugee(int index, int formerVillage, IReadOnlyDictionary<int, int> settlers)
    {
        var id = _critterIds[index].Value;
        _apeRefugees[id] = (GetPosition(formerVillage), MovementDirections[NextInt(MovementDirections.Length)],
            Tick + ApeRefugeeScatterTicks);
        _postwarReturningApes.Remove(id);
        _preyTargets[index] = -1;
        if (settlers.TryGetValue(id, out var target))
        {
            _apeSettlerTargets[id] = (formerVillage, target);
            _energy[index] = ApeSettlerInitialEnergy;
        }
    }

    private bool TryScatterApeRefugee(int index, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        if (!_apeRefugees.TryGetValue(id, out var refugee)) return false;
        if (Tick >= refugee.Until)
        {
            _apeRefugees.Remove(id);
            return false;
        }
        var current = _positions[index];
        var bestScore = int.MinValue;
        GridPosition? best = null;
        var start = NextInt(MovementDirections.Length);
        for (var i = 0; i < MovementDirections.Length; i++)
        {
            var direction = MovementDirections[(start + i) % MovementDirections.Length];
            var next = OffsetTile(current, direction);
            if (!Contains(next) || !IsMovementDiagonalClear(current, direction) || reserved?.Contains(next) is true) continue;
            var tile = GetIndex(next);
            if (_occupancy[tile] >= 0 || _sandwormTiles.ContainsKey(tile) ||
                !(_apeSettlerTargets.ContainsKey(id) ? IsApeSettlerTransitTile(index, tile) : CanCritterLiveOn(index, tile))) continue;
            var score = WrappedManhattanDistance(refugee.Origin, next) * 4 +
                direction.X * refugee.Direction.X + direction.Y * refugee.Direction.Y;
            if (score <= bestScore) continue;
            bestScore = score;
            best = next;
        }
        if (best is { } destination)
            MoveCritter(index, GetIndex(destination), destination, activateTeleporter: false);
        return true;
    }

    private bool TrySurrenderWarDefender(ApeWar war)
    {
        if(_commandVillage==war.Defender)return false;
        if (war.CivilWar || !IsWarVillage(war.Attacker) || !IsWarVillage(war.Defender)) return false;
        var attackers = war.AttackingWarriors.Count(IsSurvivingWarrior);
        if (attackers == 0) return false;
        if (war.DefendingVassals.Count > 0 && war.DefendingWarriors.Any(IsSurvivingWarrior)) return false;
        var residents = _apeVillageHomes.Where(pair => pair.Value == war.Defender &&
            _critterIndicesById.ContainsKey(pair.Key)).Select(pair => _critterIndicesById[pair.Key]).ToArray();
        // Camp residents fight in their existing roles, including newborn apes,
        // chiefs, sailors, and dogs. Use the same classification as the army roster.
        if (residents.Any(index => IsApeMilitary(_species[index]) || IsBarbarianWarFighter(index))) return false;
        var population = residents.Count(index => IsLivingApe(_species[index]) ||
            _species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor);
        if (population == 0 || attackers <= population) return false;
        if (war.MergeOnEnd)
        {
            SeizeWarResources(war, war.Attacker, war.Defender);
            EndApeWar(war, mergeWinner: war.Attacker, result: "Attackers won");
            return true;
        }
        EndApeWar(war, result: "Attackers won");
        if (!war.BarbarianRaid && TryEstablishVassalage(EmpireRoot(war.Attacker), war.Defender, conquered: true))
        {
            SeizeWarResources(war, war.Attacker, war.Defender);
            return true;
        }
        return RemoveApeStructureWithRefugees(GetPosition(war.Defender), war.Attacker, war);
    }
}

