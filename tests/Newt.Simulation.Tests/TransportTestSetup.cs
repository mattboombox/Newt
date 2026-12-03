using Newt.Simulation;

namespace Newt.Simulation.Tests;

internal static class TransportTestSetup
{
    internal static void PlaceMarket(SimulationWorld world, GridPosition village, GridPosition market)
    {
        world.RemoveCritterAt(market);
        world.RemoveApeStructureAt(market);
        Assert.True(world.TryPlaceApeBuilding(market, ApeStructureKind.Market));
        Assert.Equal(village, world.GetApeStructureVillage(market));
    }

    internal static void SpawnMarketVillage(SimulationWorld world, GridPosition market, GridPosition center)
    {
        Assert.True(world.TrySpawnTestApeVillage(center));
        PlaceMarket(world, center, market);
    }
}
