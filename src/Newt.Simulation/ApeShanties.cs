namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private bool TryUpgradeApeShanty(int village) =>
        !_barbarianVillageTiles.Contains(village) &&
        HasApeStructure(village, ApeStructureKind.Shanty) &&
        TryPurchaseApeStructure(village, ApeStructureKind.ResidentialDistrict);

    private void EnsureApeShantyHousing(int village)
    {
        if(!SettlementAutomaticBuildingEnabled(village))return;
        while (GetApeVillageResidentCountByTile(village) > GetApeVillagePopulationCapacityByTile(village))
        {
            if (_barbarianVillageTiles.Contains(village) &&
                GetApeStructureCount(village, ApeStructureKind.Shanty) >= BarbarianCampShantyLimit) break;
            // Crowded geography must never reject a birth or a new resident.
            var site = FindApeConstructionSite(village, ApeStructureKind.Shanty);
            if (site < 0) break;
            BuildApeStructureAt(village, site, ApeStructureKind.Shanty);
        }
    }

    private void RemoveUnneededApeShanties(int village, int population)
    {
        if(!SettlementAutomaticBuildingEnabled(village))return;
        var spareHousing = GetApeVillagePopulationCapacityByTile(village) - population;
        var shantyCapacity = GetApeShantyCapacity(village);
        if (spareHousing < shantyCapacity) return;
        var shanties = _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Shanty)
            .Select(pair => pair.Key)
            .OrderByDescending(tile => WrappedManhattanDistance(GetPosition(tile), GetPosition(village)))
            .ThenBy(tile => tile).ToArray();
        foreach (var tile in shanties)
        {
            if (spareHousing < shantyCapacity) break;
            RemoveApeStructureAt(GetPosition(tile));
            spareHousing -= shantyCapacity;
        }
    }
}
