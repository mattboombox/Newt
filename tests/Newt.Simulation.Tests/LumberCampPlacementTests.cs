using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LumberCampPlacementTests
{
    [Fact]
    public void BogLumberCampProducesAtSwampSpeed()
    {
        Assert.Equal(60 * SimulationWorld.TicksPerSecond,
            SimulationWorld.GetApeLumberProductionIntervalTicks(Biome.Bog));
        Assert.Equal(SimulationWorld.GetApeLumberProductionIntervalTicks(Biome.Swamp),
            SimulationWorld.GetApeLumberProductionIntervalTicks(Biome.Bog));
    }

    [Theory]
    [InlineData(Biome.Forest, Biome.Jungle)]
    [InlineData(Biome.Forest, Biome.Taiga)]
    [InlineData(Biome.Taiga, Biome.Swamp)]
    [InlineData(Biome.Swamp, Biome.Grassland)]
    [InlineData(Biome.Bog, Biome.Grassland)]
    [InlineData(Biome.Grassland, Biome.Savannah)]
    public void LumberCampPrefersFastestAvailableSiteEvenOutsideVillageCluster(Biome best, Biome other)
    {
        var world = new SimulationWorld(80, 30, Terrain.Plains, seed: 17);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", flags)!.GetValue(world)!;
        var owners = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", flags)!.GetValue(world)!;
        var center = new GridPosition(10, 10);
        var village = 10 * world.Width + 10;
        structures[village] = ApeStructureKind.Village;
        // A connected diagonal chain leads to the productive site beyond the cluster.
        for (var step = 1; step <= 12; step++)
        {
            var tile = (10 + step) * world.Width + 10 + step;
            structures[tile] = ApeStructureKind.ResidentialDistrict;
            owners[tile] = village;
        }
        foreach (var tile in Enumerable.Range(0, world.Width * world.Height))
            world.SetBiome(new(tile % world.Width, tile / world.Width), other);
        var productive = new GridPosition(23, 23);
        world.SetBiome(productive, best);
        var find = typeof(SimulationWorld).GetMethod("FindApeConstructionSite", flags)!;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var selected = (int)find.Invoke(world, [village, ApeStructureKind.LumberCamp])!;
            Assert.Equal(SimulationWorld.GetApeLumberProductionIntervalTicks(best),
                SimulationWorld.GetApeLumberProductionIntervalTicks(world.GetBiome(new(selected % world.Width, selected / world.Width))));
        }
    }
}
