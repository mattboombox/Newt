using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class HarborPlacementTests
{
    [Theory]
    [InlineData(SurfaceWaterKind.River, false)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, false)]
    [InlineData(SurfaceWaterKind.River, true)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, true)]
    public void HarborPrefersAvailableSaltwaterShallowsAndFallsBackToFreshwater(SurfaceWaterKind freshwater, bool coastOccupied)
    {
        var world = new SimulationWorld(40, 40, Terrain.Plains, seed: 17)
            { ApeVillageMergingEnabled = false, SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition village = new(20, 20), coast = new(21, 20), inland = new(19, 20);
        Assert.True(world.TrySpawnTestApeVillage(village));
        foreach (var tile in new[] { coast, inland })
        {
            world.RemoveCritterAt(tile);
            world.RemoveApeStructureAt(tile);
            world.SetTerrain(tile, Terrain.Shallows);
        }
        // Freshwater over a shallows bed must still rank below saltwater shallows.
        world.SetSurfaceWater(inland, freshwater);
        if (coastOccupied) world.AddCritter(CritterSpecies.Fish, coast);
        Assert.True(world.TryBuildApeStructure(village.Y * world.Width + village.X, ApeStructureKind.NavalDistrict));
        Assert.Equal(ApeStructureKind.NavalDistrict, world.GetApeStructure(coastOccupied ? inland : coast));
        Assert.NotEqual(ApeStructureKind.NavalDistrict, world.GetApeStructure(coastOccupied ? coast : inland));
    }
}
