namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private void RefreshAttackingMarchRoutes(ApeWar war)
    {
        if (war.AttackRoadRevision == _transportRevision) return;
        ValidateVillageRoads();
        war.AttackRoadRevision = _transportRevision;
        war.AttackRoadDistances = null;
        war.AttackNavalDistances = null;
        war.AttackNavalBuilt = false;
        if (!_roadLinks.ContainsKey(war.Attacker) || !_roadLinks.ContainsKey(war.Defender)) return;
        var connected = GetRoadComponent(war.Attacker);
        if (!connected.Contains(war.Defender)) return;

        // Treat two tiles of passable land beside the road as a broad marching
        // corridor. Bridges and tunnels still use their actual road edges.
        var corridor = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (var tile in connected) { corridor[tile] = 0; queue.Enqueue(tile); }
        while (queue.TryDequeue(out var tile))
        {
            if (corridor[tile] >= 2) continue;
            foreach (var next in WarTravelNeighbors(tile))
                if (!corridor.ContainsKey(next) && CanLiveOn(CritterSpecies.Ape, next))
                {
                    corridor[next] = corridor[tile] + 1;
                    queue.Enqueue(next);
                }
        }
        war.AttackRoadDistances = BuildAttackingMarchDistances(war.Defender, corridor, naval: false);
    }

    private int[]? GetAttackingRoadDistances(ApeWar war)
    {
        if (war.CivilWar || war.WolfDen || war.LichId is not null) return null;
        RefreshAttackingMarchRoutes(war);
        return war.AttackRoadDistances;
    }

    private int[]? GetAttackingMarchDistances(int index, ApeWar war)
    {
        var road = GetAttackingRoadDistances(war);
        var id = _critterIds[index].Value;
        if (!war.AttackMarchNavalGroups.TryGetValue(id, out var naval))
        {
            // Stable four-ape march groups share one of two route fields. There
            // is no per-squad global search or roster rebuild on each move.
            naval = war.AttackMarchNavalGroups.Count / 4 % 3 == 2;
            war.AttackMarchNavalGroups[id] = naval;
        }
        if (!naval) return road;
        if (!war.AttackNavalBuilt)
        {
            war.AttackNavalDistances = BuildAttackingMarchDistances(war.Defender, null, naval: true);
            war.AttackNavalBuilt = true;
        }
        return war.AttackNavalDistances;
    }

    private int[] BuildAttackingMarchDistances(int target, IReadOnlyDictionary<int, int>? corridor, bool naval)
    {
        var distances = new int[_terrain.Length];
        Array.Fill(distances, -1);
        var pending = new PriorityQueue<int, int>();
        distances[target] = 0;
        pending.Enqueue(target, 0);
        while (pending.TryDequeue(out var tile, out var cost))
        {
            if (distances[tile] != cost) continue;
            var water = naval && !CanLiveOn(CritterSpecies.Ape, tile) && CanLiveOn(CritterSpecies.ApeSailor, tile);
            var baseStepCost = naval ? water ? 1 : 3 : corridor?.ContainsKey(tile) is true ? 2 : 3;
            foreach (var next in naval ? RoadNeighbors(tile) : WarTravelNeighbors(tile))
            {
                if (!IsWarTransitTile(next)) continue;
                var stepCost = !naval && _roadLinks.TryGetValue(next, out var links) && links.Contains(tile) ? 2 : baseStepCost;
                var nextCost = cost + stepCost;
                if (distances[next] >= 0 && distances[next] <= nextCost) continue;
                distances[next] = nextCost;
                pending.Enqueue(next, nextCost);
            }
        }
        return distances;
    }

    private Dictionary<int, int> GetAttackingFrontDistances(ApeWar war)
    {
        // Keep the one-second cadence, spreading independent wars across that second.
        var period = (Tick + war.Id % TicksPerSecond) / TicksPerSecond;
        if (war.AttackFrontPeriod == period && war.AttackFrontRevision == _transportRevision)
            return war.AttackFrontDistances;
        war.AttackFrontPeriod = period;
        war.AttackFrontRevision = _transportRevision;
        // One bounded multi-source field replaces a 13x13 scan per attacker and
        // a separate radius-64 search for every visible enemy each second.
        var targets = war.BloodWar ? GetBloodWarTargets(war) : war.DefendingWarriors
            .Where(id => IsSurvivingWarrior(id) && WarDefendingVillage(war, _apeVillageHomes.GetValueOrDefault(id, -1)) &&
                !_apeSettlerTargets.ContainsKey(id))
            .Select(id => GetIndex(_positions[_critterIndicesById[id]]));
        var distances = war.AttackFrontDistances;
        distances.Clear();
        var queue = new Queue<int>();
        foreach (var tile in targets)
            if (distances.TryAdd(tile, 0)) queue.Enqueue(tile);
        while (queue.TryDequeue(out var tile))
        {
            if (distances[tile] >= 16) continue;
            foreach (var next in WarTravelNeighbors(tile))
                if (!distances.ContainsKey(next) && IsWarTransitTile(next))
                {
                    distances[next] = distances[tile] + 1;
                    queue.Enqueue(next);
                }
        }
        return distances;
    }

    private int[]? GetDefendingArmyAdvanceDistances(ApeWar war)
    {
        var period = (Tick + war.Id % TicksPerSecond) / TicksPerSecond;
        if (war.DefenderAdvancePeriod != period || war.DefenderAdvanceRevision != _transportRevision)
        {
            war.DefenderAdvancePeriod = period;
            war.DefenderAdvanceRevision = _transportRevision;
            // A shared field points each defender toward the nearest reachable
            // attacker, rather than funneling every squad into one rally tile.
            var targets = war.AttackingWarriors.Where(id =>
                    _critterIndicesById.ContainsKey(id) && IsSurvivingWarrior(id) &&
                    WarAttackingVillage(war, _apeVillageHomes.GetValueOrDefault(id, -1)) &&
                    !_apeSettlerTargets.ContainsKey(id))
                .Select(id => GetIndex(_positions[_critterIndicesById[id]])).ToArray();
            war.DefenderAdvanceDistances = targets.Length == 0 ? null : BuildWarDistances(targets);
        }
        return war.DefenderAdvanceDistances;
    }

    private int WarArmyCrowding(int index, int tile)
    {
        var home = _apeVillageHomes[_critterIds[index].Value];
        var crowding = 0;
        foreach (var next in RoadNeighbors(tile))
            if (_occupancy[next] is var ally && ally >= 0 && ally != index &&
                _apeVillageHomes.GetValueOrDefault(_critterIds[ally].Value, -1) == home &&
                (IsApeMilitary(_species[ally]) || IsBarbarianWarFighter(ally))) crowding++;
        return crowding;
    }
}
