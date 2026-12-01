namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private int[]? GetAttackingRoadDistances(ApeWar war)
    {
        if (war.CivilWar || war.WolfDen || war.LichId is not null) return null;
        if (war.AttackRoadRevision == _transportRevision) return war.AttackRoadDistances;
        ValidateVillageRoads();
        war.AttackRoadRevision = _transportRevision;
        war.AttackRoadDistances = null;
        if (!_roadLinks.ContainsKey(war.Attacker) || !_roadLinks.ContainsKey(war.Defender) ||
            !GetRoadComponent(war.Attacker).Contains(war.Defender)) return null;

        // Share one road-biased field across the whole attacking army. Actual
        // road edges include bridges and tunnel portals; proximity alone is not
        // enough to count as following a road.
        var distances = new int[_terrain.Length];
        Array.Fill(distances, -1);
        var pending = new PriorityQueue<int, int>();
        distances[war.Defender] = 0;
        pending.Enqueue(war.Defender, 0);
        while (pending.TryDequeue(out var tile, out var cost))
        {
            if (distances[tile] != cost) continue;
            foreach (var next in RoadNeighbors(tile))
            {
                if (!IsWarTransitTile(next)) continue;
                var road = _roadLinks.TryGetValue(next, out var links) && links.Contains(tile);
                var nextCost = cost + (road ? 1 : 8);
                if (distances[next] >= 0 && distances[next] <= nextCost) continue;
                distances[next] = nextCost;
                pending.Enqueue(next, nextCost);
            }
        }
        return war.AttackRoadDistances = distances;
    }

    private Dictionary<int, int>? GetAttackingInterceptDistances(ApeWar war, int target, int current)
    {
        var period = Tick / TicksPerSecond;
        if (war.AttackInterceptPeriod != period || war.AttackInterceptRevision != _transportRevision)
        {
            war.AttackInterceptPeriod = period;
            war.AttackInterceptRevision = _transportRevision;
            war.AttackInterceptDistances.Clear();
        }
        if (!war.AttackInterceptDistances.TryGetValue(target, out var distances))
        {
            // Interceptions are local. Sparse fields avoid a full-world array
            // for every visible enemy, especially on large planetary maps.
            distances = new Dictionary<int, int> { [target] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(target);
            while (queue.TryDequeue(out var tile))
            {
                if (distances[tile] >= 64) continue;
                foreach (var next in RoadNeighbors(tile))
                    if (!distances.ContainsKey(next) && IsWarTransitTile(next))
                    {
                        distances[next] = distances[tile] + 1;
                        queue.Enqueue(next);
                    }
            }
            war.AttackInterceptDistances[target] = distances;
        }
        // An unreachable nearby enemy must not lure an army into a mountain
        // wall. Continue its strategic route until an interception is possible.
        return distances.ContainsKey(current) ? distances : null;
    }

    private int AttackingArmyCrowding(int index, int tile)
    {
        var home = _apeVillageHomes[_critterIds[index].Value];
        var crowding = 0;
        foreach (var next in RoadNeighbors(tile))
            if (_occupants[next] is var ally && ally >= 0 && ally != index &&
                _apeVillageHomes.GetValueOrDefault(_critterIds[ally].Value, -1) == home &&
                (IsApeMilitary(_species[ally]) || IsBarbarianWarFighter(ally))) crowding++;
        return crowding;
    }
}
