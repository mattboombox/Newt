namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private void AdvanceVillageGrowthFeeding()
    {
        var villages = _apeVillageFood.Where(pair =>
                pair.Value > VillageFoodReserve(pair.Key))
            .Select(pair => pair.Key).ToHashSet();
        if (villages.Count == 0) return;
        // Group once rather than scanning every resident for every settlement.
        foreach (var residents in _apeVillageHomes.Where(pair => villages.Contains(pair.Value))
            .GroupBy(pair => pair.Value))
            FeedVillageForGrowth(residents.Key, residents.Select(pair => pair.Key));
    }

    internal void FeedVillageForGrowth(int village) => FeedVillageForGrowth(village,
        _apeVillageHomes.Where(pair => pair.Value == village).Select(pair => pair.Key));

    private void FeedVillageForGrowth(int village, IEnumerable<int> residents)
    {
        if (!_apeStructures.TryGetValue(village, out var structure) || structure is not ApeStructureKind.Village)
            return;
        var reserve = VillageFoodReserve(village);
        var food = _apeVillageFood.GetValueOrDefault(village);
        if (food <= reserve) return;
        var dogsCanGrow = GetCachedApePopulation(village).Dogs < GetVillageDogLimit(village);
        var candidates = residents.Where(id => _critterIndicesById.TryGetValue(id, out var index) &&
                IsVillageGrowthFeedingCandidate(index, dogsCanGrow))
            .Select(id => _critterIndicesById[id])
            .Select(index => (Index: index, Needed: CritterNutritions.Get(_species[index]).ReproductionThreshold - _energy[index]))
            .Where(candidate => candidate.Needed > 0).OrderBy(candidate => _critterIds[candidate.Index].Value).ToList();
        if (candidates.Count == 0) return;
        if (PlannedVillageBuilding(village) is { } planned)
            reserve = Math.Min(GetApeVillageFoodCapacityByTile(village), reserve + GetApeStructureFoodCost(planned));
        while (food > reserve && candidates.Count > 0)
        {
            // Growth uses only surplus; a complete meal must leave the reserve intact.
            var affordable = candidates.Where(candidate => candidate.Needed <= food - reserve).ToArray();
            if (affordable.Length == 0) break;
            var chosen = affordable[NextInt(affordable.Length)];
            _energy[chosen.Index] += chosen.Needed;
            food -= chosen.Needed;
            candidates.Remove(chosen);
        }
        _apeVillageFood[village] = food;
    }
}
