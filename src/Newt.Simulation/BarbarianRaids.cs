namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal bool TryStartBarbarianRaid(int camp)
    {
        if (!LifeEnabled || !_barbarianVillageTiles.Contains(camp) || _anarchyCampTiles.Contains(camp) ||
            GetApeVillageResidentCountByTile(camp) <= 4 ||
            _apeWars.ContainsKey(camp) || Tick < _villageWarCooldowns.GetValueOrDefault(camp)) return false;
        foreach (var target in _apeStructures.Where(pair => pair.Value is ApeStructureKind.Village &&
                pair.Key != camp && !_apeWars.ContainsKey(pair.Key) &&
                Tick >= _villageWarCooldowns.GetValueOrDefault(pair.Key))
            .Select(pair => pair.Key)
            .Where(tile => WrappedManhattanDistance(GetPosition(camp), GetPosition(tile)) <= 60)
            .OrderBy(tile => WrappedManhattanDistance(GetPosition(camp), GetPosition(tile))))
        {
            if (!TryStartApeWar(GetPosition(camp), GetPosition(target), bloodWar: true)) continue;
            var war = _apeWars[camp];
            var residents = _apeVillageHomes.Where(pair => pair.Value == camp &&
                _critterIndicesById.ContainsKey(pair.Key)).Select(pair => pair.Key).ToArray();
            war.AttackingParticipants = residents.OrderByDescending(id =>
                    _species[_critterIndicesById[id]] is CritterSpecies.ApeChieftain)
                .ThenBy(id => id).Take(Math.Max(0, residents.Length - 4)).ToHashSet();
            war.AttackingWarriors.IntersectWith(war.AttackingParticipants);
            return true;
        }
        return false;
    }
}
