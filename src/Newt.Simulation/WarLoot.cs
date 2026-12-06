namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private bool HasResourceStorage(int tile) => _necropolisOwners.ContainsKey(tile) ||
        _apeStructures.TryGetValue(tile, out var structure) && structure is ApeStructureKind.Village;

    public int GetApeVillageWealthCapacity(GridPosition position) =>
        HasResourceStorage(GetIndex(position)) ? WealthCapacity(GetIndex(position)) : 0;

    private int WealthCapacity(int tile) =>
        (_barbarianVillageTiles.Contains(tile) || _necropolisOwners.ContainsKey(tile) ? 50 : ApeVillageWealthCapacity) +
        100 * (GetApeStructureCount(tile, ApeStructureKind.LudditeTemple) + GetApeStructureCount(tile, ApeStructureKind.Castle));

    private void LootWarResources(int winner, int defender)
    {
        if (winner == defender || !HasResourceStorage(winner)) return;
        Transfer(_apeVillageFood, GetApeVillageFoodCapacityByTile(winner));
        Transfer(_apeVillageWood, GetApeVillageWoodCapacityByTile(winner));
        Transfer(_apeVillageWealth, WealthCapacity(winner));

        void Transfer(Dictionary<int, int> stores, int capacity)
        {
            var available = stores.GetValueOrDefault(defender);
            var current = stores.GetValueOrDefault(winner);
            var taken = Math.Min(available, Math.Max(0, capacity - current));
            if (taken == 0) return;
            stores[winner] = current + taken;
            stores[defender] = available - taken;
        }
    }

    private void ClearNecropolisResources(int tile)
    {
        _apeVillageFood.Remove(tile);
        _apeVillageWood.Remove(tile);
        _apeVillageWealth.Remove(tile);
    }
}
