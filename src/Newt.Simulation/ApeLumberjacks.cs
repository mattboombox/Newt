namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, int> _apeLumberjacks = [];
    private readonly Dictionary<int, long> _apeLumberjackRecruitmentTicks = [];

    private void TryRecoverMissingApeLumberCamp(int village, int population)
    {
        if (population < 2 || _apeVillageWood.GetValueOrDefault(village) >= ApeFoodDistrictWoodCost ||
            HasApeStructure(village, ApeStructureKind.LumberCamp)) return;
        // A missing wood supply must not require a food surplus or five residents
        // to restart. Normal terrain, free-space, and connection rules still apply.
        TryBuildApeStructure(village, ApeStructureKind.LumberCamp);
    }

    private bool HasApeLumberjack(int campTile) =>
        _apeLumberjacks.TryGetValue(campTile, out var id) &&
        _critterIndicesById.TryGetValue(id, out var index) &&
        _species[index] is CritterSpecies.ApeLumberjack &&
        _apeAuxiliaryVillages.TryGetValue(campTile, out var village) &&
        _apeVillageHomes.TryGetValue(id, out var home) && home == village;

    private void AdvanceApeLumberjackRecruitment(int villageTile, int campTile)
    {
        if (HasApeLumberjack(campTile))
            return;
        if (_apeLumberjacks.Remove(campTile, out var previousId) &&
            _apeWorkplaces.GetValueOrDefault(previousId, -1) == campTile)
            _apeWorkplaces.Remove(previousId);
        if (!_apeLumberjackRecruitmentTicks.TryGetValue(campTile, out var due))
        {
            _apeLumberjackRecruitmentTicks[campTile] = Tick + 30 * TicksPerSecond;
            return;
        }
        if (Tick < due)
            return;
        _apeLumberjackRecruitmentTicks[campTile] = Tick + 30 * TicksPerSecond;
        var recruitId = _apeVillageHomes.Where(pair => pair.Value == villageTile &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                !IsCritterHeld(_critterIds[index]) && _species[index] is CritterSpecies.Ape && !_plagues.ContainsKey(pair.Key) &&
                !_apeSettlerTargets.ContainsKey(pair.Key) && !_apeCarriedFood.ContainsKey(pair.Key))
            .OrderBy(pair => WrappedManhattanDistance(
                _positions[_critterIndicesById[pair.Key]], GetPosition(campTile)))
            .ThenBy(pair => pair.Key).Select(pair => pair.Key).FirstOrDefault();
        if (recruitId == 0)
            return;
        var wealthCost = _villagesRecruitedLumberjack.Contains(villageTile) ? 1 : 0;
        if (_apeVillageWealth.GetValueOrDefault(villageTile) < wealthCost) return;
        ChangeCritterSpecies(_critterIndicesById[recruitId], CritterSpecies.ApeLumberjack,
            preserveEnergy: true, preserveApeVillage: true);
        AddApeVillageWealth(villageTile, -wealthCost);
        _villagesRecruitedLumberjack.Add(villageTile);
        _apeLumberjacks[campTile] = recruitId;
        _constructionRosterTick = -1;
        _apeWorkplaces[recruitId] = campTile;
        _apeLumberjackRecruitmentTicks.Remove(campTile);
    }

    private void RemoveApeLumberStaff(int campTile)
    {
        _apeLumberjackRecruitmentTicks.Remove(campTile);
        if (!_apeLumberjacks.Remove(campTile, out var id))
            return;
        if (_apeWorkplaces.GetValueOrDefault(id, -1) == campTile)
            _apeWorkplaces.Remove(id);
        if (_critterIndicesById.TryGetValue(id, out var index) &&
            _species[index] is CritterSpecies.ApeLumberjack)
            ChangeCritterSpecies(index, CritterSpecies.Ape,
                preserveEnergy: true, preserveApeVillage: true);
    }
}
