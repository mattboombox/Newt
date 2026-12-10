namespace Newt.Simulation;

public readonly record struct VillageTributeRates(double Food, double Wood, double Wealth);

public sealed partial class SimulationWorld
{
    public const int VassalIncomeTributeDivisor = 3;
    // Project regular production and taxes; actual deposits also cover hunting
    // and trader deliveries, and always recheck capacity when income arrives.
    public VillageTributeRates GetApeVillageTributePerMinute(GridPosition village)
    {
        var tile = GetIndex(village);
        double food = 0, wood = 0, wealth = 0;
        foreach (var group in _apeOverlords.OrderBy(pair => pair.Key).GroupBy(pair => pair.Value))
        {
            var lord = group.Key;
            if (!IsRoadVillage(lord) || lord != tile && !group.Any(pair => pair.Key == tile)) continue;
            double foodRoom = VillageIncomeRoom(lord, VillageIncomeResource.Food);
            double woodRoom = VillageIncomeRoom(lord, VillageIncomeResource.Wood);
            double wealthRoom = Math.Max(0, VillageIncomeRoom(lord, VillageIncomeResource.Wealth) - GetApeVillageWealthIncome(GetPosition(lord)));
            foreach (var pair in group)
            {
                var source = GetPosition(pair.Key);
                var f = Math.Min(foodRoom, GetApeVillageFoodPerMinute(source) / VassalIncomeTributeDivisor);
                var w = Math.Min(woodRoom, GetApeVillageWoodPerMinute(source) / VassalIncomeTributeDivisor);
                var money = Math.Min(wealthRoom, GetApeVillageWealthIncome(source) / (double)VassalIncomeTributeDivisor);
                foodRoom -= f; woodRoom -= w; wealthRoom -= money;
                var sign = lord == tile ? 1 : pair.Key == tile ? -1 : 0;
                food += sign * f; wood += sign * w; wealth += sign * money;
            }
        }
        return new(food, wood, wealth);
    }

    private enum VillageIncomeResource { Food, Wood, Wealth }
    private readonly Dictionary<(int Vassal, int Lord, VillageIncomeResource Resource), int> _vassalIncomeRemainders = [];

    private void ClearVassalIncomeRemainders(int village)
    {
        foreach (var key in _vassalIncomeRemainders.Keys.Where(key => key.Vassal == village || key.Lord == village).ToArray())
            _vassalIncomeRemainders.Remove(key);
    }

    private int VillageIncomeRoom(int village, VillageIncomeResource resource) => Math.Max(0, resource switch
    {
        VillageIncomeResource.Food => GetApeVillageFoodCapacityByTile(village) - _apeVillageFood.GetValueOrDefault(village),
        VillageIncomeResource.Wood => GetApeVillageWoodCapacityByTile(village) - _apeVillageWood.GetValueOrDefault(village),
        _ => WealthCapacity(village) - _apeVillageWealth.GetValueOrDefault(village),
    });

    private void CreditVillageIncome(int village, int amount, VillageIncomeResource resource)
    {
        if (amount <= 0) return;
        switch (resource)
        {
            case VillageIncomeResource.Food: AddApeVillageFood(village, amount); break;
            case VillageIncomeResource.Wood:
                _apeVillageWood[village] = Math.Min(GetApeVillageWoodCapacityByTile(village),
                    _apeVillageWood.GetValueOrDefault(village) + amount);
                break;
            default: AddApeVillageWealth(village, amount); break;
        }
    }

    private void DepositVillageIncome(int village, int amount, VillageIncomeResource resource)
    {
        if (amount <= 0) return;
        if (_apeOverlords.TryGetValue(village, out var lord) && lord != village && IsRoadVillage(lord))
        {
            var key = (village, lord, resource);
            var room = VillageIncomeRoom(lord, resource);
            if (room > 0)
            {
                var split = amount + _vassalIncomeRemainders.GetValueOrDefault(key);
                var due = split / VassalIncomeTributeDivisor;
                var tribute = Math.Min(room, due);
                _vassalIncomeRemainders[key] = tribute < due ? 0 : split % VassalIncomeTributeDivisor;
                CreditVillageIncome(lord, tribute, resource);
                amount -= tribute;
            }
            else _vassalIncomeRemainders.Remove(key);
        }
        // Credit overflow back to the producer, subject to its own storage.
        // Tribute is not taxed again and an unaccepted share never becomes debt.
        CreditVillageIncome(village, amount, resource);
    }
}
