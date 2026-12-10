namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int ApeVillageWealthCapacity = 100;
    public const int ApeWealthIntervalTicks = 60 * TicksPerSecond;
    public const int ApeResidentialDistrictTax = 1;
    public const int ApeMarketIncomePerMinute = 2;
    private readonly Dictionary<int, int> _apeVillageWealth = [];
    private readonly HashSet<int> _barracksWarriors = [];

    public int GetApeVillageWealth(GridPosition village) =>
        _apeVillageWealth.GetValueOrDefault(GetIndex(village));

    public int GetApeVillageTaxIncome(GridPosition village) =>
        GetApeStructureCount(GetIndex(village), ApeStructureKind.ResidentialDistrict) * ApeResidentialDistrictTax;

    public int GetApeVillageMarketIncome(GridPosition village) =>
        GetApeStructureCount(GetIndex(village), ApeStructureKind.Market) * ApeMarketIncomePerMinute;

    public int GetApeVillageWealthIncome(GridPosition village) =>
        GetApeVillageTaxIncome(village) + GetApeVillageMarketIncome(village);

    public IReadOnlyList<GridPosition> GetApeVillageResidentialDistricts(GridPosition village)
    {
        var owner = GetIndex(village);
        return _apeAuxiliaryVillages.Where(pair => pair.Value == owner &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.ResidentialDistrict)
            .Select(pair => GetPosition(pair.Key)).ToArray();
    }

    public int GetApeVillageWages(GridPosition village) => _apeVillageHomes
        .Where(pair => pair.Value == GetIndex(village) && _critterIndicesById.ContainsKey(pair.Key))
        .Sum(pair => ApeWage(_critterIndicesById[pair.Key]));

    public int GetCritterWealthUpkeep(CritterId id) =>
        _apeVillageHomes.ContainsKey(id.Value) && _critterIndicesById.TryGetValue(id.Value, out var index)
            ? ApeWage(index) : 0;

    public const int ApeLibraryUpkeepPerMinute = 4;
    public int GetApeVillageWealthUpkeep(GridPosition village) => GetApeVillageWages(village) +
        ApeLibraryUpkeepPerMinute * GetApeStructureCount(GetIndex(village), ApeStructureKind.Library);

    private int ApeWage(int index)
    {
        var wage = _species[index] is CritterSpecies.ApeLumberjack ? 1 :
            _barracksWarriors.Contains(_critterIds[index].Value) &&
            (IsApeMilitary(_species[index]) || _species[index] is CritterSpecies.ApeSailor)
                ? (_species[index] is CritterSpecies.ApeRoyalGuard ? 2 : 1) : 0;
        return wage == 0 ? 0 : wage +
            (_warriorCombatKills.GetValueOrDefault(_critterIds[index].Value) >= WarriorVeteranKillThreshold ? 1 : 0);
    }

    internal void AddApeVillageWealth(int village, int amount)
    {
        if (!HasResourceStorage(village)) return;
        _apeVillageWealth[village] = (int)Math.Clamp((long)_apeVillageWealth.GetValueOrDefault(village) + amount,
            0, WealthCapacity(village));
    }

    internal void AdvanceApeWealth()
    {
        if (!LifeEnabled || Tick % ApeWealthIntervalTicks != 0) return;
        var villages = _apeVillageFood.Keys.Order().ToArray();
        // Own income fills an overlord's treasury before tribute is offered.
        // All upkeep follows income, independent of village creation order.
        foreach (var village in villages.Where(village => !_apeOverlords.ContainsKey(village)))
            CreditVillageIncome(village, GetApeVillageWealthIncome(GetPosition(village)), VillageIncomeResource.Wealth);
        foreach (var village in villages.Where(_apeOverlords.ContainsKey))
            DepositVillageIncome(village, GetApeVillageWealthIncome(GetPosition(village)), VillageIncomeResource.Wealth);
        foreach (var village in villages)
        {
            // Missed wages neither remove units nor create debt.
            AddApeVillageWealth(village, -GetApeVillageWealthUpkeep(GetPosition(village)));
        }
    }

    private void CompleteApeTrade(TraderJourney journey)
    {
        if (journey.TradeCompleted) return;
        journey.TradeCompleted = true;
        if (!_apeAuxiliaryVillages.TryGetValue(journey.Market, out var home)) return;
        if (journey.Destination == home)
        {
            var deposited = Math.Min(journey.CarriedWealth, VillageIncomeRoom(home, VillageIncomeResource.Wealth));
            DepositVillageIncome(home, deposited, VillageIncomeResource.Wealth);
            journey.CarriedWealth -= deposited;
            journey.DeliveredWealth += deposited;
        }
        else
            // Trade creates new wealth; the visited village never pays this reward.
            journey.CarriedWealth = (int)Math.Min(int.MaxValue,
                (long)journey.CarriedWealth + GetApeTradeWealthReward(GetApeVillageResidentCountByTile(journey.Destination)));
    }

    internal static int GetApeTradeWealthReward(int population) => 1 + Math.Clamp(population / 50, 0, 2);
}
