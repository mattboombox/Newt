namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal bool TryStartBarbarianRaid(int camp)
    {
        if (!LifeEnabled || !_barbarianVillageTiles.Contains(camp) ||
            GetApeVillageResidentCountByTile(camp) < BarbarianWarPopulationThreshold ||
            _apeWars.ContainsKey(camp) || Tick < _villageWarCooldowns.GetValueOrDefault(camp)) return false;
        foreach (var target in _apeStructures.Where(pair => pair.Value is ApeStructureKind.Village &&
                pair.Key != camp && !_apeWars.ContainsKey(pair.Key) &&
                Tick >= _villageWarCooldowns.GetValueOrDefault(pair.Key))
            .Select(pair => pair.Key)
            .Concat(_necropolisOwners.Where(pair => !_lichWars.ContainsKey(pair.Value) &&
                Tick >= _villageWarCooldowns.GetValueOrDefault(-pair.Value)).Select(pair => pair.Key))
            .Where(tile => WrappedManhattanDistance(GetPosition(camp), GetPosition(tile)) <= 60)
            .OrderBy(tile => WrappedManhattanDistance(GetPosition(camp), GetPosition(tile))))
        {
            if (!TryStartApeWar(GetPosition(camp), GetPosition(target), bloodWar: true)) continue;
            return true;
        }
        return false;
    }

    internal bool TryStartRaidRetaliation(int village, int camp, int originalRaidSize)
    {
        if (!LifeEnabled || originalRaidSize <= 0 || !IsWarVillage(village) || !IsWarVillage(camp) ||
            _barbarianVillageTiles.Contains(village) || !_barbarianVillageTiles.Contains(camp) ||
            _apeWars.ContainsKey(village) || _apeWars.ContainsKey(camp)) return false;
        var recruits = _apeVillageHomes.Count(pair => pair.Value == village &&
            _critterIndicesById.TryGetValue(pair.Key, out var index) && _species[index] is CritterSpecies.Ape &&
            CanRecruitApe(index) && !_apeWorkplaces.ContainsKey(pair.Key) && !_apeSettlerTargets.ContainsKey(pair.Key));
        if (recruits < 2L * originalRaidSize || NextInt(5) != 0) return false;
        // This one post-victory response intentionally bypasses the fresh peace
        // cooldown. Ordinary random wars and raid launches still respect it.
        return TryStartApeWar(GetPosition(village), GetPosition(camp), bloodWar: true);
    }
}
