namespace Newt.Simulation;

public sealed record VillageResourceTargets(int FoodReserve, int GrowthFoodTarget, int FoodSaleReserve,
    int WoodTarget, int WoodSaleReserve, int WealthReserve, ApeStructureKind? PlannedBuilding);

public sealed partial class SimulationWorld
{
    public const int VillageFoodPerResident = 2;
    public const int VillageWageReserveMinutes = 2;
    private const int VillageWoodBuffer = 2;

    private int VillageFoodPopulation(int village)
    {
        var population = GetCachedApePopulation(village);
        return population.Residents + population.Dogs;
    }

    public int GetVillageFoodReserve(GridPosition village) => VillageFoodReserve(GetIndex(village));

    private int VillageFoodReserve(int village) => (int)Math.Min(GetApeVillageFoodCapacityByTile(village),
        (long)VillageFoodPerResident * VillageFoodPopulation(village));

    public VillageResourceTargets GetVillageResourceTargets(GridPosition village)
    {
        var tile = GetIndex(village);
        var building = PlannedVillageBuilding(tile);
        var food = VillageFoodReserve(tile);
        var foodCapacity = GetApeVillageFoodCapacityByTile(tile);
        var constructionFood = building is { } kind ? GetApeStructureFoodCost(kind) : 0;
        var protectedFood = Math.Min(foodCapacity, food + constructionFood);
        var growthTarget = Math.Min(foodCapacity, protectedFood + NextVillageGrowthMeal(tile));
        var wood = building is { } planned ? GetApeStructureWoodCost(planned) : 0;
        return new(protectedFood,
            growthTarget,
            Math.Max(growthTarget, (int)Math.Min(foodCapacity, 3L * VillageFoodPopulation(tile))),
            Math.Min(GetApeVillageWoodCapacityByTile(tile), wood),
            Math.Min(GetApeVillageWoodCapacityByTile(tile), wood + VillageWoodBuffer),
            (int)Math.Min(WealthCapacity(tile), (long)VillageWageReserveMinutes * GetApeVillageWages(village)), building);
    }

    // Select without looking at current stocks: trade and construction must save
    // for the same project rather than substituting a cheaper one each delivery.
    private ApeStructureKind? PlannedVillageBuilding(int village)
    {
        if (!IsRoadVillage(village) || _barbarianVillageTiles.Contains(village) ||
            _apeConstructionJobs.ContainsKey(village)) return null;
        var population = GetApeVillageResidentCountByTile(village);
        foreach (var kind in Candidates())
        {
            if (!IsApeBuildingTechnologyUnlocked(village, kind) ||
                ConstructionNeedsLumberjack(village, kind) && !HasVillageLumberjack(village)) continue;
            if (_apeBuildingRebuilds.TryGetValue((village, kind), out var pending) && Tick < pending.Due) continue;
            if (kind is ApeStructureKind.ResidentialDistrict && HasApeStructure(village, ApeStructureKind.Shanty) ||
                GetApeConstructionCandidates(village, kind).Count > 0) return kind;
        }
        return null;

        IEnumerable<ApeStructureKind> Candidates()
        {
            if (NeedsEmergencyApeFarm(village))
                foreach (var kind in FoodDistricts()) yield return kind;
            foreach (var kind in RecoverableApeBuildings)
                if (_apeBuildingRebuilds.TryGetValue((village, kind), out var pending) &&
                    pending.VillageId == _apeVillageIds.GetValueOrDefault(village) && !HasApeStructure(village, kind) &&
                    (kind is not ApeStructureKind.Market || CanBuildApeMarket(GetPosition(village)))) yield return kind;
            if (GetApeStructureCount(village, ApeStructureKind.MilitaryDistrict) < GetApeMilitaryDistrictLimitForPopulation(population))
                yield return ApeStructureKind.MilitaryDistrict;
            if (HasApeStructure(village, ApeStructureKind.Shanty)) yield return ApeStructureKind.ResidentialDistrict;
            if (population >= ApeLibraryPopulationThreshold && !HasApeStructure(village, ApeStructureKind.Library))
                yield return ApeStructureKind.Library;
            if (population >= 2 && !HasApeFoodDistrict(village))
            {
                foreach (var kind in FoodDistricts()) yield return kind;
                if (!HasApeStructure(village, ApeStructureKind.NavalDistrict)) yield return ApeStructureKind.NavalDistrict;
            }
            if (population >= ApeFoodDistrictPopulationThreshold &&
                GetApeStructureCount(village, ApeStructureKind.LumberCamp) < GetApeLumberCampLimitForPopulation(population))
                yield return ApeStructureKind.LumberCamp;
            if (CanBuildApeMarket(GetPosition(village))) yield return ApeStructureKind.Market;
            if (population >= ApeFoodDistrictPopulationThreshold && !HasApeStructure(village, ApeStructureKind.NavalDistrict))
                yield return ApeStructureKind.NavalDistrict;
            if (population >= GetApeVillagePopulationCapacityByTile(village))
                foreach (var kind in GetApeVillageExpansionCandidates(village)) yield return kind;
        }
    }

    private static IEnumerable<ApeStructureKind> FoodDistricts() =>
        [ApeStructureKind.Farm, ApeStructureKind.RicePaddy, ApeStructureKind.Orchard, ApeStructureKind.Aquaculture];

    private int NextVillageGrowthMeal(int village)
    {
        var dogsCanGrow = GetCachedApePopulation(village).Dogs < GetVillageDogLimit(village);
        return _apeVillageHomes.Where(pair => pair.Value == village &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                IsVillageGrowthFeedingCandidate(index, dogsCanGrow))
            .Select(pair => _critterIndicesById[pair.Key])
            .Select(index => CritterNutritions.Get(_species[index]).ReproductionThreshold - _energy[index])
            .Where(needed => needed > 0).DefaultIfEmpty(0).Min();
    }

    private bool IsVillageGrowthFeedingCandidate(int index, bool dogsCanGrow) =>
        (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog && dogsCanGrow) &&
        !IsCritterHeld(_critterIds[index]) && CanSpeciesReproduce(_species[index]) && HasCritterBirthsRemaining(index) &&
        !_plagues.ContainsKey(_critterIds[index].Value) && !_apeSettlerTargets.ContainsKey(_critterIds[index].Value) &&
        !IsApeFeedingBlocked(index) && CanCritterRemainOnTile(index, GetIndex(_positions[index]));
}
