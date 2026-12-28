namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly HashSet<int> _apeBuildingStaffReservations = [];

    private static int BuildingStaffRequirement(ApeStructureKind kind) => kind switch
    {
        ApeStructureKind.Farm or ApeStructureKind.RicePaddy or ApeStructureKind.Orchard or
            ApeStructureKind.Aquaculture or ApeStructureKind.LumberCamp or ApeStructureKind.Market => 1,
        // These recruitment paths retain one civilian after hiring.
        ApeStructureKind.Library or ApeStructureKind.MilitaryDistrict or ApeStructureKind.NavalDistrict => 2,
        ApeStructureKind.LudditeTemple => 3,
        ApeStructureKind.Castle => 6,
        _ => 0,
    };

    private bool IsHealthyUnemployedBuildingRecruit(int id, int village) =>
        !_settlementTrainingRecruits.Contains(id) &&
        _apeVillageHomes.GetValueOrDefault(id, -1) == village &&
        _critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.Ape &&
        !IsCritterHeld(_critterIds[index]) && !_plagues.ContainsKey(id) &&
        !_apeSettlerTargets.ContainsKey(id) && !_apeCarriedFood.ContainsKey(id) && !_apeWorkplaces.ContainsKey(id);

    private int[] AvailableBuildingRecruits(int village, ApeStructureKind kind)
    {
        var needed = BuildingStaffRequirement(kind);
        if (needed == 0) return [];
        var recruits = _apeVillageHomes.Where(pair => pair.Value == village &&
                !_apeBuildingStaffReservations.Contains(pair.Key) && IsHealthyUnemployedBuildingRecruit(pair.Key, village))
            .Select(pair => pair.Key).Order().ToArray();
        // Staff existing productive buildings before buying more workplaces.
        var vacancies = _apeAuxiliaryVillages.Count(pair => pair.Value == village &&
            _apeStructures.TryGetValue(pair.Key, out var existing) &&
            (existing is ApeStructureKind.LumberCamp && !HasApeLumberjack(pair.Key) ||
             IsApeFoodDistrict(existing) && IsApeFoodDistrictActive(pair.Key, existing) && !HasApeFarmer(pair.Key)));
        return recruits.Length >= needed + vacancies ? recruits.Skip(vacancies).Take(needed).ToArray() : [];
    }

    private int AvailableBuildingRecruit(int village, ApeStructureKind kind) => AvailableBuildingRecruits(village, kind).FirstOrDefault();

    private bool CanStaffNewApeBuilding(int village, ApeStructureKind kind) =>
        BuildingStaffRequirement(kind) == 0 || AvailableBuildingRecruit(village, kind) != 0;

    private void StaffCompletedProductionBuilding(int village, int site, ApeStructureKind kind, int recruit)
    {
        if (recruit == 0 || !IsHealthyUnemployedBuildingRecruit(recruit, village)) return;
        if (IsApeFoodDistrict(kind)) AssignApeFarmer(recruit, site);
        else if (kind is ApeStructureKind.LumberCamp) AssignApeLumberjack(recruit, site);
        else if (kind is ApeStructureKind.Library) TryRecruitApeScholar(village, site);
        else if (kind is ApeStructureKind.NavalDistrict) TryRecruitApeSailor(village, site);
        else if (kind is ApeStructureKind.MilitaryDistrict) TryRecruitApeWarrior(village, site);
    }
}
