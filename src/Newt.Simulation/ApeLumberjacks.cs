namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, int> _apeLumberjacks = [];
    private readonly Dictionary<int, long> _apeLumberjackRecruitmentTicks = [];

    private void TryRecoverMissingApeLumberCamp(int village, int population)
    {
        if (population < 2) return;
        var camps = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.LumberCamp)
            .Select(pair => pair.Key).Order().ToArray();
        var woodShortage = _apeVillageWood.GetValueOrDefault(village) < GetApeStructureWoodCost(ApeStructureKind.Market);
        // Bootstrap supply without wood, but pay the camp's food cost.
        if (NeedsAdditionalApeLumberCamp(village) &&
            CanStaffNewApeBuilding(village, ApeStructureKind.LumberCamp) &&
            !HasPendingApeConstruction(village, ApeStructureKind.LumberCamp) &&
            _apeVillageFood.GetValueOrDefault(village) >= GetApeStructureFoodCost(ApeStructureKind.LumberCamp) &&
            TryBuildApeStructure(village, ApeStructureKind.LumberCamp))
        {
            _apeVillageFood[village] -= GetApeStructureFoodCost(ApeStructureKind.LumberCamp);
            camps = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                    _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.LumberCamp)
                .Select(pair => pair.Key).Order().ToArray();
        }
        if (camps.Length == 0 || camps.All(HasApeLumberjack) || !woodShortage && camps.Any(HasApeLumberjack)) return;
        var camp = camps.First(tile => !HasApeLumberjack(tile));
        // A first lumberjack must not lose the last civilian to other recruitment
        // while waiting for the usual replacement-worker cooldown.
        var recruit = FindVillageLumberRecruit(village, camp);
        if (recruit == 0 && !_apeWars.ContainsKey(village) && woodShortage)
        {
            var farmers = _apeFarmers.Where(pair => _apeAuxiliaryVillages.GetValueOrDefault(pair.Key, -1) == village &&
                HasApeFarmer(pair.Key)).Select(pair => pair.Value).ToHashSet();
            recruit = _apeVillageHomes.Where(pair => pair.Value == village &&
                    _critterIndicesById.TryGetValue(pair.Key, out var index) && CanRecruitApeForRole(index,CritterSpecies.ApeLumberjack) &&
                    !IsCritterHeld(_critterIds[index]) && !_apeSettlerTargets.ContainsKey(pair.Key) &&
                    !_apeCarriedFood.ContainsKey(pair.Key) &&
                    (_species[index] is CritterSpecies.ApeWarrior && !IsVeteranWarrior(index) ||
                     farmers.Count > 1 && farmers.Contains(pair.Key)))
                .OrderBy(pair => _species[_critterIndicesById[pair.Key]] is CritterSpecies.ApeWarrior ? 0 : 1)
                .ThenBy(pair => pair.Key).Select(pair => pair.Key).FirstOrDefault();
        }
        if (recruit != 0) AssignApeLumberjack(recruit, camp);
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
        var recruitId = FindVillageLumberRecruit(villageTile, campTile);
        if (recruitId != 0) AssignApeLumberjack(recruitId, campTile);
    }

    private int FindVillageLumberRecruit(int villageTile, int campTile) =>
        _apeVillageHomes.Where(pair => pair.Value == villageTile &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                !IsCritterHeld(_critterIds[index]) && _species[index] is CritterSpecies.Ape && !_plagues.ContainsKey(pair.Key) &&
                CanRecruitApeForRole(index,CritterSpecies.ApeLumberjack) && !_apeWorkplaces.ContainsKey(pair.Key) &&
                !_apeSettlerTargets.ContainsKey(pair.Key) && !_apeCarriedFood.ContainsKey(pair.Key))
            .OrderBy(pair => WrappedManhattanDistance(
                _positions[_critterIndicesById[pair.Key]], GetPosition(campTile)))
            .ThenBy(pair => pair.Key).Select(pair => pair.Key).FirstOrDefault();

    private void AssignApeLumberjack(int recruitId, int campTile)
    {
        DetachApeWorker(recruitId);
        ChangeCritterSpecies(_critterIndicesById[recruitId], CritterSpecies.ApeLumberjack,
            preserveEnergy: true, preserveApeVillage: true);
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
