using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class GrazerDietTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(CritterSpecies.Deer, Biome.Savannah)]
    [InlineData(CritterSpecies.Gazelle, Biome.Savannah)]
    [InlineData(CritterSpecies.Gazelle, Biome.Arid)]
    public void GrazersEatTheNewlySupportedBiomes(CritterSpecies species, Biome biome)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        GridPosition tile = new(0, 0);
        world.SetBiome(tile, biome);
        world.AddCritter(species, tile);
        var energy = world.GetCritter(0).Energy;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryFeedFromTerrain", Private)!.Invoke(world, [0])!);
        Assert.Equal(energy + 1, world.GetCritter(0).Energy);
    }

    [Fact]
    public void ElkOnlyEatGrasslandTundraAndTaigaEvenWhenOtherTilesContainFood()
    {
        foreach (var biome in Enum.GetValues<Biome>())
        {
            var world = new SimulationWorld(1, 1, Terrain.Plains);
            GridPosition tile = new(0, 0);
            world.SetBiome(tile, biome);
            typeof(SimulationWorld).GetMethod("DepositTileNutrition", Private)!.Invoke(world, [0]);
            var before = world.GetTileNutrition(tile);
            Assert.True(before > 0);
            var allowed = biome is Biome.Grassland or Biome.Tundra or Biome.Taiga;
            var ate = (bool)typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition", Private)!
                .Invoke(world, [CritterSpecies.Elk, 0])!;
            Assert.Equal(allowed, ate);
            Assert.Equal(before - (allowed ? 1 : 0), world.GetTileNutrition(tile));
        }
    }
}
