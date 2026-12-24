using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ParchedClimateTests
{
    [Theory]
    [InlineData(0.05f, Biome.Arctic)]
    [InlineData(0.25f, Biome.None)]
    [InlineData(0.50f, Biome.None)]
    [InlineData(0.85f, Biome.Desert)]
    public void ParchedLandUsesTemperatureWithoutProducingNaturalFood(float temperature, Biome expected)
    {
        Assert.Equal(expected, ClimateSystem.ClassifyBiome(temperature, 0.099f));
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        GridPosition tile = new(0, 0);
        world.SetTemperature(tile, temperature);
        world.SetMoisture(tile, 0.05f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(expected, world.GetBiome(tile));
        Assert.Equal(expected is Biome.None, LifeSystem.IsStoneBiome(world, tile));
        Assert.Equal(0, world.GetTileNutritionCapacity(tile));
    }

    [Fact]
    public void DryBandBeginsAtPointOneFiveAndGlaciersKeepTheirIce()
    {
        Assert.Equal(Biome.Grassland, ClimateSystem.ClassifyBiome(0.5f, 0.15f));
        Assert.Equal(Biome.Arid, ClimateSystem.ClassifyBiome(0.8f, 0.15f));
        var world = new SimulationWorld(1, 1, Terrain.Glacier);
        world.SetTemperature(new(0, 0), 0.1f);
        world.SetMoisture(new(0, 0), 0.01f);
        ClimateSystem.RebuildBiomeAt(world, new(0, 0));
        Assert.Equal(Biome.Arctic, world.GetBiome(new(0, 0)));
    }

}
