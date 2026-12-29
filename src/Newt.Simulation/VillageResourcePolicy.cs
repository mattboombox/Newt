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
        wood = Math.Max(wood, PendingApeCultureWoodCost(tile));
        var traderCosts = VillageTraderRecruitmentDemand(tile);
        wood = Math.Max(wood, traderCosts.Wood);
        return new(protectedFood,
            growthTarget,
            Math.Max(growthTarget, (int)Math.Min(foodCapacity, 3L * VillageFoodPopulation(tile))),
            Math.Min(GetApeVillageWoodCapacityByTile(tile), wood),
            Math.Min(GetApeVillageWoodCapacityByTile(tile), wood + VillageWoodBuffer),
            (int)Math.Min(WealthCapacity(tile), (long)VillageWageReserveMinutes * GetApeVillageWealthUpkeep(village) +
                (building is { } next ? GetApeStructureWealthCost(next) : 0) + traderCosts.Wealth), building);
    }

    // Select without looking at current stocks: trade and construction must save
    // for the same project rather than substituting a cheaper one each delivery.
    private ApeStructureKind? PlannedVillageBuilding(int village) => PlanVillageBuilding(village, includeProduction: true);

    private ApeStructureKind? PlanVillageBuilding(int village, bool includeProduction)
    {
        if (!IsRoadVillage(village) || _barbarianVillageTiles.Contains(village)) return null;
        var population = GetApeVillageResidentCountByTile(village);
        foreach (var kind in Candidates())
        {
            if(kind is ApeStructureKind.LumberCamp && GetApeFoodDistrictCount(village)<StarterFoodDistrictCount)continue;
            if (kind is ApeStructureKind.Market or ApeStructureKind.Library or ApeStructureKind.NavalDistrict &&
                HasPendingApeConstruction(village, kind)) continue;
            if (!CanStaffNewApeBuilding(village, kind)) continue;
            if (!IsApeBuildingTechnologyUnlocked(village, kind) ||
                ConstructionNeedsLumberjack(village, kind) && !HasVillageLumberjack(village)) continue;
            if (_apeBuildingRebuilds.TryGetValue((village, kind), out var pending) && Tick < pending.Due) continue;
            if (kind is ApeStructureKind.ResidentialDistrict && HasApeStructure(village, ApeStructureKind.Shanty) ||
                GetApeConstructionCandidates(village, kind).Count > 0) return kind;
        }
        return null;

        IEnumerable<ApeStructureKind> Candidates()
        {
            if (includeProduction && NeedsEmergencyApeFarm(village))
                foreach (var kind in PreferredFoodDistricts(village)) yield return kind;
            if (includeProduction && NeedsAdditionalApeLumberCamp(village))
                yield return ApeStructureKind.LumberCamp;
            foreach (var kind in RecoverableApeBuildings)
                if ((includeProduction || kind is not ApeStructureKind.LumberCamp && !IsApeFoodDistrict(kind)) &&
                    _apeBuildingRebuilds.TryGetValue((village, kind), out var pending) &&
                    pending.VillageId == _apeVillageIds.GetValueOrDefault(village) && !HasApeStructure(village, kind) &&
                    (kind is not ApeStructureKind.Market || CanBuildApeMarket(GetPosition(village)))) yield return kind;
            // Once basic production is covered, establish trade before optional
            // military and housing projects consume each small wood delivery.
            if (CanBuildApeMarket(GetPosition(village))) yield return ApeStructureKind.Market;
            // Upgrade existing temporary housing before optional military expansion.
            if (HasApeStructure(village, ApeStructureKind.Shanty)) yield return ApeStructureKind.ResidentialDistrict;
            if (GetApeStructureCount(village, ApeStructureKind.MilitaryDistrict) +
                _apeConstructionJobs.Values.Count(job => job.Village == village && job.Kind is ApeStructureKind.MilitaryDistrict) <
                GetApeMilitaryDistrictLimitForPopulation(population))
                yield return ApeStructureKind.MilitaryDistrict;
            if (population >= ApeLibraryPopulationThreshold && !HasApeStructure(village, ApeStructureKind.Library))
                yield return ApeStructureKind.Library;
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
        (!_apeVillageHomes.TryGetValue(_critterIds[index].Value,out var home) || SettlementBirthsEnabled(home)) &&
        (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog && dogsCanGrow) &&
        !IsCritterHeld(_critterIds[index]) && CanSpeciesReproduce(_species[index]) && HasCritterBirthsRemaining(index) &&
        !_plagues.ContainsKey(_critterIds[index].Value) && !_apeSettlerTargets.ContainsKey(_critterIds[index].Value) &&
        !IsApeFeedingBlocked(index) && CanCritterRemainOnTile(index, GetIndex(_positions[index]));
}
