using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class SavannahBiomeTests
{
    [Theory]
    [InlineData(0.00f, Biome.Desert)]
    [InlineData(0.099f, Biome.Desert)]
    [InlineData(0.149f, Biome.Desert)]
    [InlineData(0.15f, Biome.Arid)]
    [InlineData(0.32f, Biome.Arid)]
    [InlineData(0.33f, Biome.Savannah)]
    [InlineData(0.66f, Biome.Savannah)]
    [InlineData(0.67f, Biome.Jungle)]
    public void HotClimateProgressesFromDesertToAridToSavannahToJungle(float moisture, Biome expected) =>
        Assert.Equal(expected, ClimateSystem.ClassifyBiome(0.85f, moisture));

    [Fact]
    public void RenamedSavannahPreservesItsExistingNumericIdentity()
    {
        Assert.Equal(9, (int)Biome.Savannah);
        Assert.Equal(8, (int)Biome.Desert);
        Assert.Equal(15, (int)Biome.Arid);
    }

    [Theory]
    [InlineData(Biome.Savannah)]
    [InlineData(Biome.Arid)]
    public void SparseHotBiomesProvideOneNaturalFoodForGazelles(Biome biome)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        GridPosition tile = new(0, 0);
        world.SetBiome(tile, biome);
        world.AddCritter(CritterSpecies.Gazelle, tile);
        var before = world.GetCritter(0).Energy;
        Assert.Equal(1, world.GetTileNutritionCapacity(tile));
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryFeedFromTerrain",
            BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(world, [0])!);
        Assert.Equal(before + 1, world.GetCritter(0).Energy);
    }
}
