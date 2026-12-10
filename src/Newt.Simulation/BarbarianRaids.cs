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
            if (!TryStartAutomaticApeWar(GetPosition(camp), GetPosition(target), bloodWar: true)) continue;
            return true;
        }
        return false;
    }

}
