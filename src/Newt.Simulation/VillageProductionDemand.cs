namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, long> _apeLumberExpansionTicks = [];

    private int VillageProductionTradeBudget(int village, bool wood)
    {
        if (!HasApeStructure(village, ApeStructureKind.Market)) return 0;
        var project = PlanVillageBuilding(village, includeProduction: false);
        var reserve = (long)VillageWageReserveMinutes * GetApeVillageWealthUpkeep(GetPosition(village)) +
            (project is { } kind ? GetApeStructureWealthCost(kind) : 0) + VillageTraderRecruitmentDemand(village).Wealth;
        var budget = (int)Math.Clamp(_apeVillageWealth.GetValueOrDefault(village) - reserve, 0, MarketSpendingPerCycle);
        // Match trading: maintenance food is bought before construction wood.
        if (wood) budget = Math.Max(0, budget - Math.Max(0, VillageFoodReserve(village) - _apeVillageFood.GetValueOrDefault(village)));
        return budget;
    }

    private bool NeedsAdditionalApeLumberCamp(int village)
    {
        if (GetApeVillageResidentCountByTile(village) < 2 ||
            GetApeFoodDistrictCount(village)<StarterFoodDistrictCount) return false;
        var camps = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
            _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.LumberCamp).Select(pair => pair.Key).ToArray();
        // Keep one starter supply so losing access to trade cannot strand a village.
        if (camps.Length == 0) return CanStaffNewApeBuilding(village, ApeStructureKind.LumberCamp);
        if (Tick < _apeLumberExpansionTicks.GetValueOrDefault(village) || camps.Any(tile => !HasApeLumberjack(tile)) ||
            FindVillageLumberRecruit(village, village) == 0) return false;
        var project = PlanVillageBuilding(village, includeProduction: false);
        var target = project is { } kind ? GetApeStructureWoodCost(kind) : 0;
        target = Math.Max(target, PendingApeCultureWoodCost(village));
        target = Math.Max(target, VillageTraderRecruitmentDemand(village).Wood);
        if (NeedsEmergencyApeFarm(village)) target = Math.Max(target, ApeFoodDistrictWoodCost);
        var shortage = target - _apeVillageWood.GetValueOrDefault(village);
        return shortage > VillageProductionTradeBudget(village, wood: true);
    }
}
