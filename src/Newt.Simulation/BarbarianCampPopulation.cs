namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int BarbarianCampPopulationLimit = 15;
    private const int BarbarianCampShantyLimit = 2;
    private const int BarbarianCampShantyCapacity = 5;
    private int GetApeVillageDisplayedPopulationCapacityByTile(int village) =>
        _barbarianVillageTiles.Contains(village) ? BarbarianCampPopulationLimit :
            GetApeVillagePermanentPopulationCapacityByTile(village);

    // Store settlement identity rather than its tile, so a later replacement
    // settlement on the same ground is not mistaken for the birth camp.
    private readonly Dictionary<int, int> _barbarianOverflowOrigins = [];

    private int GetApeShantyCapacity(int village) =>
        _barbarianVillageTiles.Contains(village) ? BarbarianCampShantyCapacity : ApeResidentialPopulationCapacity;

    private bool CanJoinApeVillage(int id, int village)
    {
        if (_barbarianOverflowOrigins.TryGetValue(id, out var origin) &&
            _apeVillageIds.GetValueOrDefault(village, -1) == origin) return false;
        return !_barbarianVillageTiles.Contains(village) ||
            _apeVillageHomes.GetValueOrDefault(id, -1) == village ||
            _critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.Dog ||
            GetApeVillageResidentCountByTile(village) < BarbarianCampPopulationLimit;
    }

    private bool HandleBarbarianCampOverflow(int index, int camp, bool allowRaid)
    {
        var id = _critterIds[index].Value;
        _barbarianOverflowOrigins[id] = _apeVillageIds[camp];
        DetachApeFromVillage(id, countedAsResident: true);
        if (_species[index] is not CritterSpecies.Ape)
            ChangeCritterSpecies(index, CritterSpecies.Ape, preserveEnergy: true);
        if (TryFundNewbornApeSettler(index, camp)) return true;
        BeginApeRefugee(index, camp, new Dictionary<int, int>());
        if (allowRaid) TryStartBarbarianRaid(camp);
        return false;
    }

    private void EnforceBarbarianCampPopulation(int camp)
    {
        if (GetApeVillageResidentCountByTile(camp) <= BarbarianCampPopulationLimit) return;
        var overflow = _apeVillageHomes.Where(pair => pair.Value == camp &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) && _species[index] is not CritterSpecies.Dog)
            .OrderByDescending(pair => _species[_critterIndicesById[pair.Key]] is CritterSpecies.ApeChieftain)
            .ThenBy(pair => pair.Key).Skip(BarbarianCampPopulationLimit).Select(pair => pair.Key).ToArray();
        if (_apeWars.TryGetValue(camp, out var war))
        {
            // Releasing an oversized camp's excess residents is not a battle
            // casualty and must not immediately trip its 90% army-loss rule.
            foreach (var id in overflow)
            {
                war.AttackingWarriors.Remove(id);
                war.DefendingWarriors.Remove(id);
                war.AttackingParticipants?.Remove(id);
                war.Levies.Remove(id);
                war.OriginalRoles.Remove(id);
                war.Bombers.Remove(id);
                _warArmyDetours.Remove(id);
            }
            if (war.Attacker == camp) war.OriginalAttackingArmySize = war.AttackingWarriors.Count;
            if (war.Defender == camp || war.LichId is not null)
                war.StartingTargetPopulation = Math.Max(0, war.StartingTargetPopulation - overflow.Length);
        }
        var hasFleeingApes = false;
        foreach (var id in overflow)
        {
            hasFleeingApes |= !HandleBarbarianCampOverflow(_critterIndicesById[id], camp, allowRaid: false);
        }
        // Mobilize only after excess residents leave, so they are not recorded
        // as instant army casualties when an oversized old camp is capped.
        if (hasFleeingApes) TryStartBarbarianRaid(camp);
    }

    private bool IsProtectedCampOverflow(int first, int second) =>
        !_apeVillageHomes.ContainsKey(_critterIds[first].Value) &&
        _barbarianOverflowOrigins.TryGetValue(_critterIds[first].Value, out var origin) &&
        _apeVillageHomes.TryGetValue(_critterIds[second].Value, out var home) &&
        _apeVillageIds.GetValueOrDefault(home, -1) == origin;
}
